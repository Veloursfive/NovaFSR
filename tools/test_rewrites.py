#!/usr/bin/env python3
"""
Phase 1 prototype:
1. Verify exact .data RVA separation of rx7000 (FSR4-i8), lite (FSR4L-i8), rx6000 (FSR4-i8-2).
2. Inspect dot4AddPacked(op, acc, a, b) operand order on postpass for rx6000 & rx7000.
3. Test Cyboman ref/dxil/*.py scripts on each shader class and verify DXC assembly + validation.
"""
import concurrent.futures
import os
import re
import struct
import subprocess
import sys
import tempfile
from collections import Counter, defaultdict

sys.path.insert(0, r"C:\FSR Ultra\tools")
from dxil_asm import DxcSession

DLL_PATH = r"C:\ProgramData\VeloursOS\NovaFSR\backups\amdxcffx64.2.4.0.4541.3F5B6386D0A3AB80.orig.dll"
DXC_DIR = r"C:\FSR Ultra\vendor\dxc\bin\x64"
DXC_EXE = os.path.join(DXC_DIR, "dxc.exe")
REF_DXIL = r"C:\FSR Ultra\vendor\cyboman-2026-11-22\ref\dxil"
PY = sys.executable

EXACT_NAME_RE = re.compile(rb"fsr4_model_v07_fp8_no_scale_(postpass|prepass|pass[0-9]+)\x00")
DOT4_RE = re.compile(r"call i32 @dx\.op\.dot4AddPacked\.i32\(i32 \d+, i32 ([^,]+), i32 ([^,]+), i32 ([^)]+)\)")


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


def run_py_filter(script_name: str, ll_text: str, extra_args=None, extra_env=None):
    cmd = [PY, os.path.join(REF_DXIL, script_name)]
    if extra_args:
        cmd.extend(extra_args)
    env = os.environ.copy()
    if extra_env:
        env.update(extra_env)
    p = subprocess.run(
        cmd,
        input=ll_text,
        capture_output=True,
        text=True,
        encoding="utf-8",
        errors="replace",
        env=env,
    )
    return p.returncode, p.stdout, p.stderr.strip()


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


def dump_ll(args):
    h, blob, td = args
    p = os.path.join(td, f"{h}.dxil")
    with open(p, "wb") as f:
        f.write(blob)
    proc = subprocess.run([DXC_EXE, "-dumpbin", p], capture_output=True, text=True, encoding="utf-8", errors="replace")
    os.remove(p)
    return h, (proc.stdout if proc.returncode == 0 else None)


def main():
    d = open(DLL_PATH, "rb").read()
    image_base, sections = parse_pe(d)
    data_sec = next(s for s in sections if s[0] == ".data")
    dlo, dhi = data_sec[3], data_sec[3] + data_sec[4]

    # Collect all named .data entries
    entries = []
    blobs = {}
    for off in range(dlo, dhi - 16, 8):
        sz, ptr = struct.unpack_from("<QQ", d, off)
        if not (256 <= sz <= 2_000_000) or ptr < image_base or ptr >= image_base + 0x10000000:
            continue
        foff = va_to_file(ptr, image_base, sections)
        if foff is None or foff + sz > len(d) or d[foff : foff + 4] != b"DXBC":
            continue
        if struct.unpack_from("<I", d, foff + 24)[0] != sz:
            continue
        blob = d[foff : foff + sz]
        m = EXACT_NAME_RE.search(blob)
        if not m:
            continue
        sname = m.group(1).decode()
        h = blob[4:20].hex()
        sm = parse_sm(blob)
        data_rva = data_sec[1] + (off - dlo)
        entries.append((data_rva, h, sname, sm, sz))
        blobs[h] = blob

    # Inspect SM=6.4 postpass & pass1..3 data_rva clusters to find exact Lite vs RX6000 split
    sm64_post = sorted(e for e in entries if e[3] == "6.4" and e[2] == "postpass")
    # Print gaps > 0x1000 in sorted SM=6.4 entries
    sm64_all = sorted(e for e in entries if e[3] == "6.4")
    print("=== SM 6.4 .data RVA clusters (gap > 0x1000) ===")
    cluster_start = sm64_all[0][0]
    cluster_items = [sm64_all[0]]
    clusters = []
    for e in sm64_all[1:]:
        if e[0] - cluster_items[-1][0] > 0x1000:
            clusters.append((cluster_start, cluster_items[-1][0], cluster_items))
            cluster_start = e[0]
            cluster_items = [e]
        else:
            cluster_items.append(e)
    clusters.append((cluster_start, cluster_items[-1][0], cluster_items))
    for lo, hi, items in clusters:
        c = Counter(x[2] for x in items)
        print(f"  [0x{lo:X} .. 0x{hi:X}] count={len(items)} passes={dict(sorted(c.items()))}")

    # Now dumpbin all non-prepass SM 6.4 and SM 6.6 shaders (only ~320 unique, very fast)
    target_hashes = sorted({e[1] for e in entries if e[2] != "prepass"})
    print(f"\nDumping LL for {len(target_hashes)} non-prepass shaders...")
    ll_map = {}
    with tempfile.TemporaryDirectory() as td:
        with concurrent.futures.ThreadPoolExecutor(max_workers=12) as ex:
            for h, ll in ex.map(dump_ll, [(h, blobs[h], td) for h in target_hashes]):
                ll_map[h] = ll

    # Map each unique hash to its model cluster
    # Find boundary between Lite and RX6000 from clusters
    # Check each cluster's INT8 status
    print("\n=== Cluster INT8 / non-debug breakdown ===")
    for idx, (lo, hi, items) in enumerate(clusters):
        uniq = {x[1]: x[2] for x in items if x[2] != "prepass"}
        int8_ok = Counter()
        nodot4 = Counter()
        for h, sname in uniq.items():
            ll = ll_map.get(h) or ""
            if "rw_debug_visualization" in ll:
                continue
            if "dot4AddPacked" in ll:
                int8_ok[sname] += 1
            else:
                nodot4[sname] += 1
        print(f"  Cluster {idx} [0x{lo:X}..0x{hi:X}]: INT8_OK={dict(sorted(int8_ok.items()))} NO_DOT4={dict(sorted(nodot4.items()))}")

    # Collect RX7000 (SM 6.6) and RX6000 (last SM 6.4 cluster with pass1..12) INT8 non-debug shaders
    rx6000_cluster = next(c for c in clusters if any(x[2] == "pass11" for x in c[2]) and any("dot4AddPacked" in (ll_map.get(x[1]) or "") for x in c[2] if x[2] == "pass11"))
    rx6000_lo, rx6000_hi = rx6000_cluster[0], rx6000_cluster[1]
    print(f"\nIdentified RX 6000 (FSR4-i8-2) .data RVA range: [0x{rx6000_lo:X} .. 0x{rx6000_hi:X}]")

    models = {"rx6000": defaultdict(list), "rx7000": defaultdict(list)}
    seen = {"rx6000": set(), "rx7000": set()}
    for data_rva, h, sname, sm, sz in entries:
        if sname == "prepass":
            continue
        ll = ll_map.get(h) or ""
        if "dot4AddPacked" not in ll or "rw_debug_visualization" in ll:
            continue
        if sm == "6.6":
            if h not in seen["rx7000"]:
                seen["rx7000"].add(h)
                models["rx7000"][sname].append(h)
        elif sm == "6.4" and rx6000_lo <= data_rva <= rx6000_hi:
            if h not in seen["rx6000"]:
                seen["rx6000"].add(h)
                models["rx6000"][sname].append(h)

    # Check dot4 operand order on postpass
    for mname in ("rx6000", "rx7000"):
        pp = models[mname]["postpass"]
        orders = Counter(dot4_stats(ll_map[h]) for h in pp)
        print(f"\n[{mname}] postpass count={len(pp)}, dot4 (const_a, const_b, var_var) distribution: {dict(orders)}")

    # Prototype-test scripts on 1-2 representative shaders per pass per model
    with DxcSession(DXC_DIR) as dxc:
        for mname in ("rx6000", "rx7000"):
            print(f"\n================ PROTOTYPE TEST: {mname} ================")
            # 1) Test postpass (test first 3 + any distinct size classes)
            pp_hashes = models[mname]["postpass"]
            pp_ok = pp_fail = 0
            pp_steps = Counter()
            pp_fail_msgs = Counter()
            for h in pp_hashes[:6]:
                ll = ll_map[h]
                cur = ll
                # model_tail
                rc, out, err = run_py_filter("model_tail_dxil.py", cur)
                if rc == 0 and out != cur:
                    cur = out
                    pp_steps["model_tail"] += 1
                # postpass_taps
                rc, out, err = run_py_filter("postpass_taps_dxil.py", cur)
                if rc == 0 and out:
                    cur = out
                    pp_steps["taps"] += 1
                else:
                    pp_fail_msgs[f"taps:{err[:80]}"] += 1
                # postpass_lds
                rc, out, err = run_py_filter("postpass_lds_dxil.py", cur)
                if rc == 0 and out:
                    cur = out
                    pp_steps["lds"] += 1
                else:
                    pp_fail_msgs[f"lds:{err[:80]}"] += 1
                    pp_fail += 1
                    continue
                # postpass_sharetaps
                rc, out, err = run_py_filter("postpass_sharetaps_dxil.py", cur)
                if rc == 0 and out:
                    cur = out
                    pp_steps["sharetaps"] += 1
                else:
                    pp_fail_msgs[f"sharetaps:{err[:80]}"] += 1
                    pp_fail += 1
                    continue
                # For rx6000, check dot4 order before/after dotswap
                if mname == "rx6000":
                    before_d4 = dot4_stats(cur)
                    rc, out, err = run_py_filter("dotswap_dxil.py", cur)
                    if rc == 0 and out:
                        cur = out
                        pp_steps["dotswap"] += 1
                    after_d4 = dot4_stats(cur)
                    pp_steps[f"d4_after={after_d4}"] += 1
                # dce
                rc, out, err = run_py_filter("dce_dxil.py", cur)
                if rc == 0 and out:
                    cur = out
                    pp_steps["dce"] += 1
                else:
                    pp_fail_msgs[f"dce:{err[:80]}"] += 1
                    pp_fail += 1
                    continue
                # assemble + validate
                try:
                    new_blob = dxc.assemble_and_validate(cur)
                    pp_ok += 1
                except Exception as ex:
                    pp_fail += 1
                    pp_fail_msgs[f"asm:{str(ex)[:100]}"] += 1
            print(f"  postpass (6 sample): ok={pp_ok}, fail={pp_fail}, steps={dict(pp_steps)}, fails={dict(pp_fail_msgs)}")

            # 2) Test pass11
            p11_hashes = models[mname]["pass11"]
            for h in p11_hashes[:2]:
                ll = ll_map[h]
                rc_z, out_z, err_z = run_py_filter("zconst_dxil.py", ll)
                rc_s, out_s, err_s = run_py_filter("pass11_stores_dxil.py", out_z if rc_z == 0 else ll)
                rc_mt, out_mt, err_mt = run_py_filter("model_tail_dxil.py", out_s if rc_s == 0 else (out_z if rc_z == 0 else ll))
                print(f"  pass11 {h[:10]} (sz={len(blobs[h])}): zconst={rc_z}({err_z[:50]}) stores={rc_s}({err_s[:50]}) model_tail={rc_mt}({err_mt[:50]})")

            # 3) Test model_tail & i32conv on pass1..12 (excluding pass11)
            for pnum in [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 12]:
                pname = f"pass{pnum}"
                hs = models[mname][pname]
                if not hs:
                    continue
                mt_hits = icv_hits = 0
                for h in hs[:2]:
                    ll = ll_map[h]
                    rc1, out1, _ = run_py_filter("model_tail_dxil.py", ll)
                    if rc1 == 0 and out1 != ll:
                        mt_hits += 1
                    rc2, out2, _ = run_py_filter("i32conv_dxil.py", ll)
                    if rc2 == 0 and out2 != ll:
                        icv_hits += 1
                print(f"  {pname:6s} (tested {min(2,len(hs))}/{len(hs)}): model_tail={mt_hits}, i32conv={icv_hits}")


if __name__ == "__main__":
    main()
