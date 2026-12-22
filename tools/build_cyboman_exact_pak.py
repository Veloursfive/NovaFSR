#!/usr/bin/env python3
"""
Build `cyboman_exact.pak` (Deflate ZIP) for NovaFSR P5 (Cyboman FSR 4.1.2 Exact).
Rewrites AMD driver `amdxcffx64.dll` (2.4.0.4541) FSR 4.1.2 shaders for:
  - rx6000 (FSR4-i8-2, SM 6.4, RDNA 2 INT8)
  - rx7000 (FSR4-i8,   SM 6.6, RDNA 3 INT8)
  - rx9000 (FSR4,      SM 6.4, RDNA 4 FP8 Exact — Cyboman PR #57 load reorder)
Strictly excludes Lite (FSR4L-i8) and debug visualization shaders.
Every output DXIL container is assembled and validated via Microsoft DXC (S_OK + signed).
"""
import concurrent.futures
import datetime
import hashlib
import json
import os
import re
import struct
import subprocess
import sys
import tempfile
import zipfile
from collections import Counter, defaultdict

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, "tools"))
from dxil_asm import DxcSession

DEFAULT_DLL = r"C:\ProgramData\VeloursOS\NovaFSR\backups\amdxcffx64.2.4.0.4541.3F5B6386D0A3AB80.orig.dll"
DXC_DIR = os.path.join(ROOT, "vendor", "dxc", "bin", "x64")
DXC_EXE = os.path.join(DXC_DIR, "dxc.exe")
REF_DXIL = os.path.join(ROOT, "vendor", "cyboman-2026-11-22", "ref", "dxil")
PATCHED_DXIL = os.path.join(ROOT, "tools", "dxil_patches")
RDNA4_PATCHES = os.path.join(ROOT, "tools", "rdna4_patches")
OUT_PAK = os.path.join(ROOT, "cyboman_exact.pak")
PY = sys.executable

EXACT_NAME_RE = re.compile(rb"fsr4_model_v07_fp8_no_scale_(postpass|prepass|pass[0-9]+)\x00")
DOT4_RE = re.compile(r"call i32 @dx\.op\.dot4AddPacked\.i32\(i32 \d+, i32 ([^,]+), i32 ([^,]+), i32 ([^)]+)\)")

# Verified .data RVA boundary separating FP8/FSR4L-i8 (< 0x4FF5000) from FSR4-i8-2 (RX 6000 Full, >= 0x4FF5000)
RX6000_DATA_RVA_MIN = 0x4FF5000

# Cyboman PR #57 default exact FP8 load-reorder pipeline (PREPASS_HOIST=0 for cross-driver exactness)
RDNA4_STEPS = {
    "pass9": [("groupmove.py", "4")],
    "pass11": [("groupmove.py", "4")],
    "pass4": [("dedupg.py", None), ("groupmove.py", "2")],
    "pass5": [("dedupg.py", None), ("groupmove.py", "2")],
    "pass10": [("dedupg.py", None), ("groupmove.py", "2")],
    "pass6": [("m2r.py", None), ("dedupg.py", None), ("groupmove.py", "4")],
    "postpass": [("taphoist.py", None), ("unname.py", None), ("groupmove_postpass.py", "4")],
    "prepass": [("dedupe.py", None)],
}


def script_path(name: str) -> str:
    p = os.path.join(PATCHED_DXIL, name)
    if os.path.isfile(p):
        return p
    return os.path.join(REF_DXIL, name)


def parse_pe(d: bytes):
    pe = struct.unpack_from("<I", d, 0x3C)[0]
    nsec = struct.unpack_from("<H", d, pe + 6)[0]
    osz = struct.unpack_from("<H", d, pe + 20)[0]
    opt = pe + 24
    image_base = struct.unpack_from("<Q", d, opt + 24)[0]
    sec_table = opt + osz
    sections = []
    for k in range(nsec):
        o = sec_table + 40 * k
        name = d[o : o + 8].rstrip(b"\0").decode("ascii", errors="replace")
        vsize, va, rsize, roff = struct.unpack_from("<IIII", d, o + 8)
        sections.append((name, va, vsize, roff, rsize))
    return image_base, sections


def va_to_file(va_addr, image_base, sections):
    rva = va_addr - image_base
    for name, va, vsize, roff, rsize in sections:
        if va <= rva < va + rsize:
            return roff + (rva - va)
    return None


def parse_sm(blob: bytes) -> str:
    nchunks = struct.unpack_from("<I", blob, 28)[0]
    for i in range(nchunks):
        coff = struct.unpack_from("<I", blob, 32 + 4 * i)[0]
        if coff + 16 <= len(blob) and blob[coff : coff + 4] == b"DXIL":
            ver = struct.unpack_from("<I", blob, coff + 8)[0]
            return f"{(ver >> 4) & 0xF}.{ver & 0xF}"
    return "?"


def dot4_stats(ll: str):
    c_a = c_b = v_v = 0
    for m in DOT4_RE.finditer(ll):
        a, b = m.group(2).strip(), m.group(3).strip()
        a_const = a.lstrip("-").isdigit()
        b_const = b.lstrip("-").isdigit()
        if a_const and not b_const:
            c_a += 1
        elif b_const and not a_const:
            c_b += 1
        elif not a_const and not b_const:
            v_v += 1
    return c_a, c_b, v_v


def run_filter(name: str, ll_text: str):
    proc = subprocess.run(
        [PY, script_path(name)],
        input=ll_text,
        capture_output=True,
        text=True,
        encoding="utf-8",
        errors="replace",
    )
    return proc.returncode, proc.stdout, proc.stderr.strip()


def dump_and_rewrite(job):
    """Worker: dumpbin -> apply Cyboman IR rewrites -> return (arch, pass_name, orig_hash, orig_size, new_ll, steps, err)."""
    arch, pass_name, orig_hash, blob, tmpdir = job
    p = os.path.join(tmpdir, f"{arch}_{orig_hash}.dxil")
    with open(p, "wb") as f:
        f.write(blob)
    proc = subprocess.run(
        [DXC_EXE, "-dumpbin", p],
        capture_output=True,
        text=True,
        encoding="utf-8",
        errors="replace",
    )
    try:
        os.remove(p)
    except OSError:
        pass
    if proc.returncode != 0:
        return (arch, pass_name, orig_hash, len(blob), None, [], f"dumpbin failed: {proc.stderr[:120]}")

    ll = proc.stdout
    if arch == "rx9000":
        if "@dx.op.atomicCompareExchange" not in ll or "rw_debug_visualization" in ll:
            return (arch, pass_name, orig_hash, len(blob), None, [], "SKIP_FILTER")
        pcur = os.path.join(tmpdir, f"{arch}_{orig_hash}.0.ll")
        with open(pcur, "w", encoding="utf-8") as f:
            f.write(ll)
        utf8_env = dict(os.environ, PYTHONUTF8="1")
        steps = []
        changed = False
        temp_files = [pcur]
        try:
            for k, (tool, arg) in enumerate(RDNA4_STEPS[pass_name], 1):
                pnxt = os.path.join(tmpdir, f"{arch}_{orig_hash}.{k}.ll")
                temp_files.append(pnxt)
                cmd = [PY, "-I", os.path.join(RDNA4_PATCHES, tool), pcur, pnxt]
                if arg is not None:
                    cmd.append(arg)
                pr = subprocess.run(
                    cmd,
                    capture_output=True,
                    text=True,
                    encoding="utf-8",
                    errors="replace",
                    env=utf8_env,
                )
                if pr.returncode != 0:
                    err_msg = (pr.stderr or pr.stdout or "").strip()[:160]
                    return (arch, pass_name, orig_hash, len(blob), None, steps, f"{tool} failed: {err_msg}")
                out_line = (pr.stdout or "").strip()
                steps.append(tool.replace(".py", "") + (f":{arg}" if arg else ""))
                if tool == "dedupe.py":
                    pairs = re.findall(r"\((\d+),\s*(\d+)\)", out_line)
                    if sum(int(b) for _, b in pairs) > 0:
                        changed = True
                elif tool in ("groupmove.py", "groupmove_postpass.py"):
                    if "groups moved:" in out_line and not out_line.endswith(" 0"):
                        changed = True
                elif tool == "dedupg.py":
                    if "removed " in out_line and not out_line.endswith("removed 0"):
                        changed = True
                elif tool == "m2r.py":
                    if "forwarded " in out_line and "forwarded 0 " not in out_line:
                        changed = True
                elif tool == "taphoist.py":
                    if "taps," in out_line and " 0 taps," not in out_line:
                        changed = True
                pcur = pnxt
            if not changed:
                return (arch, pass_name, orig_hash, len(blob), None, steps, "SKIP_UNCHANGED")
            with open(pcur, "r", encoding="utf-8") as f:
                out_ll = f.read()
        finally:
            for tf in temp_files:
                try:
                    os.remove(tf)
                except OSError:
                    pass
        return (arch, pass_name, orig_hash, len(blob), out_ll, steps, None)

    if "dot4AddPacked" not in ll or "rw_debug_visualization" in ll:
        return (arch, pass_name, orig_hash, len(blob), None, [], "SKIP_FILTER")

    cur = ll
    steps = []

    if pass_name == "postpass":
        # 1. model_tail (output scaling in integers)
        rc, out, err = run_filter("model_tail_dxil.py", cur)
        if rc == 0 and out and out != cur:
            cur = out
            steps.append("model_tail")
        # 2. postpass_taps (branchless 3x3 taps)
        rc, out, err = run_filter("postpass_taps_dxil.py", cur)
        if rc == 0 and out and out != cur:
            cur = out
            steps.append("taps")
        else:
            return (arch, pass_name, orig_hash, len(blob), None, steps, f"taps failed: {err[:120]}")
        # 3. postpass_lds (groupshared coalesced stores; SM 6.4 & 6.6 compatible)
        rc, out, err = run_filter("postpass_lds_dxil.py", cur)
        if rc == 0 and out:
            cur = out
            steps.append("lds")
        else:
            return (arch, pass_name, orig_hash, len(blob), None, steps, f"lds failed: {err[:120]}")
        # 4. postpass_sharetaps (4x4 shared color tap conversion; SM 6.4 & 6.6 compatible)
        rc, out, err = run_filter("postpass_sharetaps_dxil.py", cur)
        if rc == 0 and out:
            cur = out
            steps.append("sharetaps")
        else:
            return (arch, pass_name, orig_hash, len(blob), None, steps, f"sharetaps failed: {err[:120]}")
        # 5. For rx6000, enforce DOT4=swap invariant (const in second operand, never first)
        if arch == "rx6000":
            c_a, c_b, _ = dot4_stats(cur)
            if c_a > 0:
                rc, out, err = run_filter("dotswap_dxil.py", cur)
                if rc == 0 and out:
                    cur = out
                    steps.append("dotswap")
                c_a, c_b, _ = dot4_stats(cur)
            if c_a != 0 or c_b == 0:
                return (arch, pass_name, orig_hash, len(blob), None, steps, f"DOT4=swap check failed: c_a={c_a}, c_b={c_b}")
        # 6. dce
        rc, out, err = run_filter("dce_dxil.py", cur)
        if rc == 0 and out:
            cur = out
            steps.append("dce")
        else:
            return (arch, pass_name, orig_hash, len(blob), None, steps, f"dce failed: {err[:120]}")

    elif pass_name == "pass11":
        if arch == "rx7000":
            rc, out, err = run_filter("zconst_dxil.py", cur)
            if rc != 0 or not out:
                return (arch, pass_name, orig_hash, len(blob), None, steps, f"zconst failed: {err[:120]}")
            cur = out
            steps.append("zconst")
            rc, out, err = run_filter("pass11_stores_dxil.py", cur)
            if rc == 0 and out:
                cur = out
                steps.append("pass11_stores")
            rc, out, err = run_filter("model_tail_dxil.py", cur)
            if rc == 0 and out and out != cur:
                cur = out
                steps.append("model_tail")
            rc, out, err = run_filter("dce_dxil.py", cur)
            if rc != 0 or not out:
                return (arch, pass_name, orig_hash, len(blob), None, steps, f"dce failed: {err[:120]}")
            cur = out
            steps.append("dce")
        else:
            # rx6000 4.1.2 pass11 is already AMD's updated 70KB pass11; apply model_tail + dce
            rc, out, err = run_filter("model_tail_dxil.py", cur)
            if rc != 0 or not out or out == cur:
                return (arch, pass_name, orig_hash, len(blob), None, steps, "SKIP_UNCHANGED")
            cur = out
            steps.append("model_tail")
            rc, out, err = run_filter("dce_dxil.py", cur)
            if rc != 0 or not out:
                return (arch, pass_name, orig_hash, len(blob), None, steps, f"dce failed: {err[:120]}")
            cur = out
            steps.append("dce")

    else:
        # pass1..10, pass12: model_tail + dce (if matched)
        rc, out, err = run_filter("model_tail_dxil.py", cur)
        if rc != 0 or not out or out == cur:
            return (arch, pass_name, orig_hash, len(blob), None, steps, "SKIP_UNCHANGED")
        cur = out
        steps.append("model_tail")
        rc, out, err = run_filter("dce_dxil.py", cur)
        if rc != 0 or not out:
            return (arch, pass_name, orig_hash, len(blob), None, steps, f"dce failed: {err[:120]}")
        cur = out
        steps.append("dce")

    return (arch, pass_name, orig_hash, len(blob), cur, steps, None)


def main():
    dll_path = sys.argv[1] if len(sys.argv) > 1 else DEFAULT_DLL
    out_pak = sys.argv[2] if len(sys.argv) > 2 else OUT_PAK

    raw = open(dll_path, "rb").read()
    src_sha256 = hashlib.sha256(raw).hexdigest().upper()
    print(f"Source DLL: {dll_path}")
    print(f"Size: {len(raw):,} bytes | SHA256: {src_sha256}")

    image_base, sections = parse_pe(raw)
    data_sec = next(s for s in sections if s[0] == ".data")
    dlo, dhi = data_sec[3], data_sec[3] + data_sec[4]

    # Collect unique candidate shaders for rx6000, rx7000, and rx9000
    jobs_map = {}  # (arch, orig_hash) -> (arch, pass_name, orig_hash, blob)
    ref_counts = Counter()

    for off in range(dlo, dhi - 16, 8):
        sz, ptr = struct.unpack_from("<QQ", raw, off)
        if not (256 <= sz <= 2_000_000) or ptr < image_base or ptr >= image_base + 0x10000000:
            continue
        foff = va_to_file(ptr, image_base, sections)
        if foff is None or foff + sz > len(raw) or raw[foff : foff + 4] != b"DXBC":
            continue
        if struct.unpack_from("<I", raw, foff + 24)[0] != sz:
            continue
        blob = raw[foff : foff + sz]
        m = EXACT_NAME_RE.search(blob)
        if not m:
            continue
        pass_name = m.group(1).decode()
        sm = parse_sm(blob)
        data_rva = data_sec[1] + (off - dlo)
        h = blob[4:20].hex()

        if pass_name == "prepass":
            if sm == "6.4" and data_rva < RX6000_DATA_RVA_MIN:
                arch = "rx9000"
            else:
                continue
        elif sm == "6.6":
            arch = "rx7000"
        elif sm == "6.4" and data_rva >= RX6000_DATA_RVA_MIN:
            arch = "rx6000"
        elif sm == "6.4" and data_rva < RX6000_DATA_RVA_MIN and pass_name in RDNA4_STEPS:
            arch = "rx9000"
        else:
            continue

        ref_counts[(arch, h)] += 1
        if (arch, h) not in jobs_map:
            jobs_map[(arch, h)] = (arch, pass_name, h, blob)

    print(
        f"Candidate shaders: rx6000={sum(1 for k in jobs_map if k[0]=='rx6000')}, "
        f"rx7000={sum(1 for k in jobs_map if k[0]=='rx7000')}, "
        f"rx9000={sum(1 for k in jobs_map if k[0]=='rx9000')}"
    )

    rewritten_ll = []
    skipped = Counter()
    failed = []

    with tempfile.TemporaryDirectory() as td:
        jobs = [(*v, td) for v in jobs_map.values()]
        with concurrent.futures.ThreadPoolExecutor(max_workers=10) as ex:
            for res in ex.map(dump_and_rewrite, jobs):
                arch, pass_name, orig_hash, orig_size, new_ll, steps, err = res
                if err in ("SKIP_FILTER", "SKIP_UNCHANGED"):
                    skipped[(arch, pass_name, err)] += 1
                elif err:
                    failed.append((arch, pass_name, orig_hash, err))
                else:
                    rewritten_ll.append((arch, pass_name, orig_hash, orig_size, new_ll, steps))

    print(f"IR rewrites complete: ready={len(rewritten_ll)}, failed={len(failed)}")
    if failed:
        for f in failed[:20]:
            print("  FAIL:", f)
        sys.exit(1)

    # Assemble & validate all rewritten shaders via Microsoft DXC (main thread COM session)
    manifest = {
        "format_version": 1,
        "pack_id": "cyboman-exact-fsr4.1.2",
        "built_utc": datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ"),
        "target_driver_file_version": "2.4.0.4541",
        "created_from_sha256": src_sha256,
        "targets": {
            "rx6000": {
                "arch_name": "Radeon RX 6000 (RDNA 2 / FSR4-i8-2)",
                "shader_model": "6.4",
                "shader_count": 0,
                "data_ref_count": 0,
                "in_place_count": 0,
                "section_append_count": 0,
                "entries": [],
            },
            "rx7000": {
                "arch_name": "Radeon RX 7000 (RDNA 3 / FSR4-i8)",
                "shader_model": "6.6",
                "shader_count": 0,
                "data_ref_count": 0,
                "in_place_count": 0,
                "section_append_count": 0,
                "entries": [],
            },
            "rx9000": {
                "arch_name": "Radeon RX 9000 (RDNA 4 / FP8 Exact)",
                "shader_model": "6.4",
                "shader_count": 0,
                "data_ref_count": 0,
                "in_place_count": 0,
                "section_append_count": 0,
                "entries": [],
            },
        },
    }

    compiled_blobs = {}  # zip_entry_path -> bytes
    pass_stats = Counter()

    with DxcSession(DXC_DIR) as dxc:
        for arch, pass_name, orig_hash, orig_size, new_ll, steps in sorted(rewritten_ll):
            new_blob = dxc.assemble_and_validate(new_ll)
            new_hash = new_blob[4:20].hex()
            new_sha256 = hashlib.sha256(new_blob).hexdigest().upper()
            entry_path = f"{arch}/{orig_hash}.dxil"
            compiled_blobs[entry_path] = new_blob

            t = manifest["targets"][arch]
            t["shader_count"] += 1
            t["data_ref_count"] += ref_counts[(arch, orig_hash)]
            if len(new_blob) <= orig_size:
                t["in_place_count"] += 1
            else:
                t["section_append_count"] += 1
            t["entries"].append(
                {
                    "orig_hash": orig_hash,
                    "pass_name": pass_name,
                    "orig_size": orig_size,
                    "new_size": len(new_blob),
                    "new_hash": new_hash,
                    "new_sha256": new_sha256,
                    "steps": steps,
                    "entry_path": entry_path,
                }
            )
            pass_stats[(arch, pass_name)] += 1

    # Write compressed pak (ZIP_DEFLATED, level 9)
    with zipfile.ZipFile(out_pak, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=9) as zf:
        zf.writestr("manifest.json", json.dumps(manifest, indent=2, ensure_ascii=False))
        for entry_path, blob in sorted(compiled_blobs.items()):
            zf.writestr(entry_path, blob)

    pak_size = os.path.getsize(out_pak)
    pak_sha256 = hashlib.sha256(open(out_pak, "rb").read()).hexdigest().upper()
    print(f"\n=== BUILT {out_pak} ===")
    print(f"Pak size: {pak_size:,} bytes ({pak_size / 1024 / 1024:.2f} MB) | SHA256: {pak_sha256}")
    for arch in ("rx6000", "rx7000", "rx9000"):
        t = manifest["targets"][arch]
        print(
            f"  [{arch}] shaders={t['shader_count']} (data_refs={t['data_ref_count']}) "
            f"in_place={t['in_place_count']} section_append={t['section_append_count']}"
        )
        per_pass = {k[1]: v for k, v in sorted(pass_stats.items()) if k[0] == arch}
        print(f"    by pass: {per_pass}")


if __name__ == "__main__":
    main()
