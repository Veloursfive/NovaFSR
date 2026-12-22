#!/usr/bin/env python3
"""
Phase 2 Step 2: Offline PE injection & structural verification for cyboman_exact.pak.
Tests both rx6000 and rx7000 on temporary copies of original amdxcffx64.dll:
  - In-place overwrite & .fsr4 section append
  - All .data [size, ptr] references updated (including multi-ref hashes like pass9)
  - .reloc coverage check for every modified pointer RVA
  - SecurityDir cleared & PE CheckSum verified via Windows imagehlp!CheckSumMappedFile
  - Windows loader verification via LoadLibraryExW(..., DONT_RESOLVE_DLL_REFERENCES)
  - Original backup SHA256 verification
"""
import ctypes
import hashlib
import json
import os
import shutil
import struct
import sys
import tempfile
import zipfile

ORIG_DLL = r"C:\ProgramData\VeloursOS\NovaFSR\backups\amdxcffx64.2.4.0.4541.3F5B6386D0A3AB80.orig.dll"
ORIG_SHA256 = "3F5B6386D0A3AB8076B25DECE387A022728A81349466C66A6E945A1A8479B56B"
PAK_PATH = r"C:\FSR Ultra\cyboman_exact.pak"

DONT_RESOLVE_DLL_REFERENCES = 0x00000001


def parse_pe(d: bytes):
    assert d[:2] == b"MZ"
    pe = struct.unpack_from("<I", d, 0x3C)[0]
    assert d[pe : pe + 4] == b"PE\0\0"
    nsec = struct.unpack_from("<H", d, pe + 6)[0]
    osz = struct.unpack_from("<H", d, pe + 20)[0]
    opt = pe + 24
    assert struct.unpack_from("<H", d, opt)[0] == 0x20B
    image_base = struct.unpack_from("<Q", d, opt + 24)[0]
    sect_align, file_align = struct.unpack_from("<II", d, opt + 32)
    size_of_headers = struct.unpack_from("<I", d, opt + 60)[0]
    dirs = opt + 112
    sec_table = opt + osz
    sections = []
    for k in range(nsec):
        o = sec_table + 40 * k
        name = bytes(d[o : o + 8]).rstrip(b"\0").decode("ascii", errors="replace")
        vsize, va, rsize, roff = struct.unpack_from("<IIII", d, o + 8)
        sections.append((name, va, vsize, roff, rsize))
    return pe, nsec, opt, image_base, sect_align, file_align, size_of_headers, dirs, sec_table, sections


def collect_reloc_rvas(d: bytes, dirs: int, sections):
    reloc_rva, reloc_sz = struct.unpack_from("<II", d, dirs + 8 * 5)
    assert reloc_rva and reloc_sz
    sec = next(s for s in sections if s[1] <= reloc_rva < s[1] + s[4])
    off = sec[3] + (reloc_rva - sec[1])
    end = off + reloc_sz
    rvas = set()
    while off + 8 <= end:
        page_rva, blk_sz = struct.unpack_from("<II", d, off)
        if blk_sz < 8:
            break
        n = (blk_sz - 8) // 2
        for i in range(n):
            entry = struct.unpack_from("<H", d, off + 8 + 2 * i)[0]
            rtype = entry >> 12
            if rtype == 10:  # IMAGE_REL_BASED_DIR64
                rvas.add(page_rva + (entry & 0xFFF))
        off += blk_sz
    return rvas


def compute_pe_checksum(d: bytes, opt: int) -> int:
    # Standard PE checksum algorithm
    buf = bytearray(d)
    struct.pack_into("<I", buf, opt + 64, 0)
    if len(buf) % 2:
        buf.append(0)
    s = 0
    for (w,) in struct.iter_unpack("<H", buf):
        s += w
        s = (s & 0xFFFF) + (s >> 16)
    return ((s & 0xFFFF) + (s >> 16) & 0xFFFF) + len(d)


def verify_win32_checksum_and_load(dll_path: str):
    data = open(dll_path, "rb").read()
    imagehlp = ctypes.WinDLL("imagehlp.dll")
    imagehlp.CheckSumMappedFile.argtypes = [
        ctypes.c_void_p,
        ctypes.c_uint32,
        ctypes.POINTER(ctypes.c_uint32),
        ctypes.POINTER(ctypes.c_uint32),
    ]
    imagehlp.CheckSumMappedFile.restype = ctypes.c_void_p
    hdr_sum = ctypes.c_uint32(0)
    chk_sum = ctypes.c_uint32(0)
    buf = ctypes.create_string_buffer(data, len(data))
    res = imagehlp.CheckSumMappedFile(buf, len(data), ctypes.byref(hdr_sum), ctypes.byref(chk_sum))
    assert res, "CheckSumMappedFile returned NULL"
    assert hdr_sum.value == chk_sum.value, f"CheckSum mismatch: header=0x{hdr_sum.value:X} calc=0x{chk_sum.value:X}"

    kernel32 = ctypes.WinDLL("kernel32.dll", use_last_error=True)
    kernel32.LoadLibraryExW.argtypes = [ctypes.c_wchar_p, ctypes.c_void_p, ctypes.c_uint32]
    kernel32.LoadLibraryExW.restype = ctypes.c_void_p
    kernel32.FreeLibrary.argtypes = [ctypes.c_void_p]
    kernel32.FreeLibrary.restype = ctypes.c_int

    hmod = kernel32.LoadLibraryExW(dll_path, None, DONT_RESOLVE_DLL_REFERENCES)
    if not hmod:
        err = ctypes.get_last_error()
        raise RuntimeError(f"LoadLibraryExW failed: Win32 error {err}")
    kernel32.FreeLibrary(hmod)
    return hdr_sum.value


def test_arch(orig_bytes: bytes, zf: zipfile.ZipFile, manifest: dict, arch: str, tmpdir: str):
    print(f"\n=== Verifying offline injection for [{arch}] ===")
    d = bytearray(orig_bytes)
    pe, nsec, opt, image_base, sect_align, file_align, size_of_headers, dirs, sec_table, sections = parse_pe(d)
    reloc_rvas = collect_reloc_rvas(d, dirs, sections)
    data_sec = next(s for s in sections if s[0] == ".data")
    dlo, dhi = data_sec[3], data_sec[3] + data_sec[4]

    def va_to_file(va_addr):
        rva = va_addr - image_base
        for _, va, _, roff, rsize in sections:
            if va <= rva < va + rsize:
                return roff + (rva - va)
        return None

    target_entries = manifest["targets"][arch]["entries"]
    repl = {}
    for e in target_entries:
        blob = zf.read(e["entry_path"])
        assert len(blob) == e["new_size"]
        assert blob[:4] == b"DXBC" and struct.unpack_from("<I", blob, 24)[0] == len(blob)
        assert blob[4:20].hex() == e["new_hash"]
        assert hashlib.sha256(blob).hexdigest().upper() == e["new_sha256"]
        repl[e["orig_hash"]] = (e, blob)

    # Scan .data for ALL references to each orig_hash
    refs_by_hash = {}  # orig_hash -> list of (data_off, blob_off, orig_size)
    for off in range(dlo, dhi - 16, 8):
        sz, ptr = struct.unpack_from("<QQ", d, off)
        if not (256 <= sz <= 2_000_000) or ptr < image_base or ptr >= image_base + 0x10000000:
            continue
        foff = va_to_file(ptr)
        if foff is None or foff + sz > len(d) or d[foff : foff + 4] != b"DXBC":
            continue
        if struct.unpack_from("<I", d, foff + 24)[0] != sz:
            continue
        h = bytes(d[foff + 4 : foff + 20]).hex()
        if h in repl:
            refs_by_hash.setdefault(h, []).append((off, foff, sz))

    assert len(refs_by_hash) == len(repl), f"Matched {len(refs_by_hash)}/{len(repl)} shaders"

    # Verify .reloc covers every ptr field in .data that we may update
    total_refs = 0
    for h, rlist in refs_by_hash.items():
        for data_off, _, _ in rlist:
            ptr_rva = data_sec[1] + (data_off + 8 - dlo)
            assert ptr_rva in reloc_rvas, f"Pointer RVA 0x{ptr_rva:X} for {h} not covered by .reloc!"
            total_refs += 1
    print(f"  .reloc coverage verified for all {total_refs} .data pointer refs")

    # Apply in-place or stage into .fsr4
    appended = bytearray()
    moved = []  # (h, refs, off_in_fsr4, new_blob)
    in_place_cnt = 0
    for h, (meta, new_blob) in repl.items():
        rlist = refs_by_hash[h]
        orig_sz = rlist[0][2]
        assert all(x[2] == orig_sz for x in rlist)
        if len(new_blob) <= orig_sz:
            # In-place overwrite on all unique blob_offs + update all .data sizes
            for blob_off in {x[1] for x in rlist}:
                d[blob_off : blob_off + orig_sz] = new_blob + bytes(orig_sz - len(new_blob))
            for data_off, _, _ in rlist:
                struct.pack_into("<Q", d, data_off, len(new_blob))
            in_place_cnt += 1
        else:
            while len(appended) % 16:
                appended.append(0)
            off_in_fsr4 = len(appended)
            appended += new_blob
            moved.append((h, rlist, off_in_fsr4, new_blob))

    # Strip Authenticode Security Directory
    sec_off, sec_size = struct.unpack_from("<II", d, dirs + 8 * 4)
    if sec_off:
        assert sec_off + sec_size == len(d), "SecurityDir is not at EOF"
        del d[sec_off:]
        struct.pack_into("<II", d, dirs + 8 * 4, 0, 0)

    # Append .fsr4 section
    assert appended, "Expected .fsr4 section to be non-empty"
    assert sec_table + 40 * (nsec + 1) <= size_of_headers, "No room for .fsr4 section header"
    last = max(sections, key=lambda s: s[1])
    va = -(-(last[1] + last[2]) // sect_align) * sect_align
    raw_end = max(s[3] + s[4] for s in sections)
    roff = -(-max(raw_end, len(d)) // file_align) * file_align
    rsize = -(-len(appended) // file_align) * file_align
    d += bytes(roff - len(d)) + appended + bytes(rsize - len(appended))
    o = sec_table + 40 * nsec
    d[o : o + 40] = struct.pack("<8sIIIIIIHHI", b".fsr4", len(appended), va, rsize, roff, 0, 0, 0, 0, 0x40000040)
    struct.pack_into("<H", d, pe + 6, nsec + 1)
    struct.pack_into("<I", d, opt + 56, -(-(va + len(appended)) // sect_align) * sect_align)
    struct.pack_into("<I", d, opt + 8, struct.unpack_from("<I", d, opt + 8)[0] + rsize)
    for h, rlist, off_in_fsr4, new_blob in moved:
        new_ptr = image_base + va + off_in_fsr4
        for data_off, _, _ in rlist:
            struct.pack_into("<Q", d, data_off, len(new_blob))
            struct.pack_into("<Q", d, data_off + 8, new_ptr)

    # Recompute PE checksum
    chk = compute_pe_checksum(d, opt)
    struct.pack_into("<I", d, opt + 64, chk)

    out_dll = os.path.join(tmpdir, f"amdxcffx64_{arch}.dll")
    open(out_dll, "wb").write(d)

    # Post-verification: re-parse PE, verify SecurityDir == (0,0), verify every .data ref points to expected new_hash/new_sha256
    d2 = open(out_dll, "rb").read()
    _, nsec2, opt2, ib2, _, _, _, dirs2, _, secs2 = parse_pe(d2)
    assert struct.unpack_from("<II", d2, dirs2 + 8 * 4) == (0, 0), "SecurityDir not cleared"
    assert any(s[0] == ".fsr4" for s in secs2), ".fsr4 missing"

    def va_to_file2(va_addr):
        rva = va_addr - ib2
        for _, sva, _, sroff, srsize in secs2:
            if sva <= rva < sva + srsize:
                return sroff + (rva - sva)
        return None

    verified_refs = 0
    for h, (meta, _) in repl.items():
        for data_off, _, _ in refs_by_hash[h]:
            sz2, ptr2 = struct.unpack_from("<QQ", d2, data_off)
            assert sz2 == meta["new_size"], f"Size mismatch for {h}"
            fo2 = va_to_file2(ptr2)
            assert fo2 is not None
            blob2 = d2[fo2 : fo2 + sz2]
            assert blob2[:4] == b"DXBC" and struct.unpack_from("<I", blob2, 24)[0] == sz2
            assert blob2[4:20].hex() == meta["new_hash"]
            assert hashlib.sha256(blob2).hexdigest().upper() == meta["new_sha256"]
            verified_refs += 1

    win_sum = verify_win32_checksum_and_load(out_dll)
    print(f"  Patched size={len(d2):,} bytes | in_place={in_place_cnt} | moved(.fsr4)={len(moved)} | verified_refs={verified_refs}")
    print(f"  CheckSumMappedFile=0x{win_sum:08X} | LoadLibraryExW(DONT_RESOLVE_DLL_REFERENCES)=OK")


def main():
    orig_bytes = open(ORIG_DLL, "rb").read()
    orig_sha = hashlib.sha256(orig_bytes).hexdigest().upper()
    assert orig_sha == ORIG_SHA256, f"Original backup SHA256 mismatch: {orig_sha}"
    print(f"Original backup SHA256 verified: {orig_sha}")

    with zipfile.ZipFile(PAK_PATH, "r") as zf:
        manifest = json.loads(zf.read("manifest.json").decode("utf-8"))
        with tempfile.TemporaryDirectory() as td:
            for arch in ("rx6000", "rx7000", "rx9000"):
                test_arch(orig_bytes, zf, manifest, arch, td)

            # Verify backup restore copy matches ORIG_SHA256 byte-for-byte
            restored = os.path.join(td, "restored.dll")
            shutil.copyfile(ORIG_DLL, restored)
            assert hashlib.sha256(open(restored, "rb").read()).hexdigest().upper() == ORIG_SHA256
            print("\nRestore SHA256 round-trip verified: OK")


if __name__ == "__main__":
    main()
