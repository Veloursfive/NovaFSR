#!/usr/bin/env python3
"""
Probe all fsr4_model_v07_fp8_no_scale_* DXBC shaders in amdxcffx64.dll,
map them to model tables / SM versions / INT8 vs FP8 / Lite vs Full,
and test Cyboman's ref/dxil/*.py rewrites against each class.
"""
import concurrent.futures
import os
import re
import struct
import subprocess
import sys
import tempfile
from collections import Counter, defaultdict

DLL_PATH = r"C:\ProgramData\VeloursOS\NovaFSR\backups\amdxcffx64.2.4.0.4541.3F5B6386D0A3AB80.orig.dll"
DXC_EXE = r"C:\FSR Ultra\vendor\dxc\bin\x64\dxc.exe"
REF_DXIL = r"C:\FSR Ultra\vendor\cyboman-2026-11-22\ref\dxil"
NAME_RE = re.compile(rb"fsr4_model_v07_fp8_no_scale_(postpass|prepass|pass[0-9]+)(?:_post)?\x00")
EXACT_NAME_RE = re.compile(rb"fsr4_model_v07_fp8_no_scale_(postpass|prepass|pass[0-9]+)\x00")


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


def file_to_va(off, image_base, sections):
    for name, va, vsize, roff, rsize in sections:
        if roff <= off < roff + rsize:
            return image_base + va + (off - roff)
    return None


def va_to_file(va_addr, image_base, sections):
    rva = va_addr - image_base
    for name, va, vsize, roff, rsize in sections:
        if va <= rva < va + rsize:
            return roff + (rva - va)
    return None


def parse_sm(blob: bytes) -> str:
    # Look for DXIL or SHEX chunk
    if len(blob) < 32 or blob[:4] != b"DXBC":
        return "?"
    nchunks = struct.unpack_from("<I", blob, 28)[0]
    for i in range(nchunks):
        coff = struct.unpack_from("<I", blob, 32 + 4 * i)[0]
        if coff + 16 > len(blob):
            continue
        tag = blob[coff : coff + 4]
        if tag == b"DXIL":
            # ProgramHeader: Version (u32) = (type<<16) | (major<<4) | minor
            ver = struct.unpack_from("<I", blob, coff + 8)[0]
            maj = (ver >> 4) & 0xF
            minor = ver & 0xF
            return f"{maj}.{minor}"
    return "?"


def dump_ll(args):
    h, blob, tmpdir = args
    p = os.path.join(tmpdir, f"{h}.dxil")
    with open(p, "wb") as f:
        f.write(blob)
    proc = subprocess.run(
        [DXC_EXE, "-dumpbin", p],
        capture_output=True,
        text=True,
        encoding="utf-8",
        errors="replace",
    )
    os.remove(p)
    if proc.returncode != 0:
        return h, None
    return h, proc.stdout


def main():
    d = open(DLL_PATH, "rb").read()
    image_base, sections = parse_pe(d)
    data_sec = next(s for s in sections if s[0] == ".data")
    dlo, dhi = data_sec[3], data_sec[3] + data_sec[4]

    # 1. Scan all .data [uint64 size, uint64 ptr] pointing to DXBC
    entries_by_hash = defaultdict(list)
    blobs_by_hash = {}
    sm_by_hash = {}
    name_by_hash = {}
    all_entries = []  # (data_off, size, blob_off, h, name, sm)

    for off in range(dlo, dhi - 16, 8):
        sz, ptr = struct.unpack_from("<QQ", d, off)
        if not (256 <= sz <= 2_000_000):
            continue
        if ptr < image_base or ptr >= image_base + 0x10000000:
            continue
        foff = va_to_file(ptr, image_base, sections)
        if foff is None or foff + sz > len(d):
            continue
        if d[foff : foff + 4] != b"DXBC":
            continue
        if struct.unpack_from("<I", d, foff + 24)[0] != sz:
            continue
        h = d[foff + 4 : foff + 20].hex()
        blob = d[foff : foff + sz]
        m = EXACT_NAME_RE.search(blob)
        sname = m.group(0)[:-1].decode() if m else ""
        sm = parse_sm(blob)
        entries_by_hash[h].append((off, foff, sz))
        blobs_by_hash[h] = blob
        sm_by_hash[h] = sm
        name_by_hash[h] = sname
        all_entries.append((off, sz, foff, h, sname, sm))

    print(f"Total .data DXBC table entries: {len(all_entries)}, unique hashes: {len(blobs_by_hash)}")

    # Group contiguous .data blocks of entries to see how models are laid out in .data!
    named = [e for e in all_entries if e[4]]
    print(f"Named exact (postpass/prepass/passN) .data entries: {len(named)}, unique: {len({e[3] for e in named})}")

    # Dumpbin all unique named shaders in parallel
    unique_named_hashes = sorted({e[3] for e in named})
    print(f"Running dxc -dumpbin on {len(unique_named_hashes)} unique named shaders...")
    ll_map = {}
    with tempfile.TemporaryDirectory() as td:
        tasks = [(h, blobs_by_hash[h], td) for h in unique_named_hashes]
        with concurrent.futures.ThreadPoolExecutor(max_workers=12) as ex:
            for h, ll in ex.map(dump_ll, tasks):
                ll_map[h] = ll

    # Classify each unique named shader
    stats = Counter()
    dot4_order = Counter()
    dot4_re = re.compile(r"call i32 @dx\.op\.dot4AddPacked\.i32\(i32 \d+, i32 ([^,]+), i32 ([^,]+), i32 ([^)]+)\)")
    # Check Lite vs Full indicators: in FSR4 Lite, channel counts or tensor dims or model passes differ!
    # Also check .data address ranges of each group!
    pass_groups = defaultdict(list)
    for h in unique_named_hashes:
        ll = ll_map[h] or ""
        sname = name_by_hash[h].replace("fsr4_model_v07_fp8_no_scale_", "")
        sm = sm_by_hash[h]
        has_dot4 = "dot4AddPacked" in ll
        has_dbg = "rw_debug_visualization" in ll
        has_fp8 = "fp8" in ll.lower()
        # Check dot4 operand order (const first vs const second)
        c1 = c2 = 0
        for m in dot4_re.finditer(ll):
            a, b = m.group(1).strip(), m.group(2).strip()
            if a.lstrip("-").isdigit():
                c1 += 1
            if b.lstrip("-").isdigit():
                c2 += 1
        order_tag = "none"
        if c1 and not c2:
            order_tag = "const1"
        elif c2 and not c1:
            order_tag = "const2"
        elif c1 and c2:
            order_tag = f"mixed({c1}/{c2})"
        elif has_dot4:
            order_tag = "var-var"

        key = (sname, sm, "INT8" if has_dot4 else "NO_DOT4", "DBG" if has_dbg else "OK", order_tag)
        stats[key] += 1
        if has_dot4 and not has_dbg:
            pass_groups[(sname, sm)].append(h)

    print("\n=== Classification of unique named shaders ===")
    for k, cnt in sorted(stats.items()):
        print(f"  {k[0]:10s} SM={k[1]} {k[2]:7s} {k[3]:3s} dot4={k[4]:10s} : {cnt:4d}")

    # Check .data offset ranges for INT8 shaders to see if FSR4-i8, FSR4-i8-2, FSR4L-i8 occupy distinct .data regions
    print("\n=== .data RVA distribution of INT8 non-debug shaders ===")
    by_pass_sm = defaultdict(list)
    for off, sz, foff, h, sname, sm in named:
        ll = ll_map.get(h) or ""
        if "dot4AddPacked" in ll and "rw_debug_visualization" not in ll:
            short = sname.replace("fsr4_model_v07_fp8_no_scale_", "")
            data_rva = data_sec[1] + (off - dlo)
            by_pass_sm[(short, sm)].append((data_rva, h, sz))
    for (short, sm), items in sorted(by_pass_sm.items()):
        items.sort()
        rvas = [x[0] for x in items]
        uniq = len({x[1] for x in items})
        szs = sorted({x[2] for x in items})
        print(f"  {short:10s} SM={sm} entries={len(items):3d} uniq={uniq:3d} dataRVA=[0x{min(rvas):X}..0x{max(rvas):X}] sizes={szs[:4]}..{szs[-2:]}")


if __name__ == "__main__":
    main()
