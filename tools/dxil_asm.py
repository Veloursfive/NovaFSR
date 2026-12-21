#!/usr/bin/env python3
"""
Pure-Python ctypes COM wrapper for Microsoft DXC (dxcompiler.dll + dxil.dll).
Assembles LLVM IR text (from `dxc.exe -dumpbin`) into a validated, signed DXBC/DXIL container.
Zero C++ compiler dependency required.
"""
import ctypes
import os
import struct
import subprocess
import sys
import uuid


class GUID(ctypes.Structure):
    _fields_ = [
        ("Data1", ctypes.c_uint32),
        ("Data2", ctypes.c_uint16),
        ("Data3", ctypes.c_uint16),
        ("Data4", ctypes.c_ubyte * 8),
    ]

    @classmethod
    def from_string(cls, s: str) -> "GUID":
        u = uuid.UUID(s)
        d1, d2, d3, d4_hi, d4_lo, node = u.fields
        d4 = bytes([d4_hi, d4_lo]) + node.to_bytes(6, "big")
        return cls(d1, d2, d3, (ctypes.c_ubyte * 8)(*d4))


CLSID_DxcUtils = GUID.from_string("6245d6af-66e0-48fd-80b4-4d271796748c")
IID_IDxcUtils = GUID.from_string("4605c4cb-2019-492a-ada4-65f20bb7d67f")

CLSID_DxcAssembler = GUID.from_string("d728db68-f903-4f80-94cd-dccf76ec7151")
IID_IDxcAssembler = GUID.from_string("091f7a26-1c1f-4948-904b-e6e3a8a771d5")

CLSID_DxcValidator = GUID.from_string("8ca3e215-f728-4cf3-8cdd-88af917587a1")
IID_IDxcValidator = GUID.from_string("a6e82bd2-1fd7-4826-9811-2857e797f49a")

DXC_CP_UTF8 = 65001
DxcValidatorFlags_InPlaceEdit = 1


def _vtable_call(com_ptr, index, restype, argtypes, *args):
    vtable = ctypes.cast(com_ptr, ctypes.POINTER(ctypes.POINTER(ctypes.c_void_p)))[0]
    fn_type = ctypes.WINFUNCTYPE(restype, ctypes.c_void_p, *argtypes)
    fn = fn_type(vtable[index])
    return fn(com_ptr, *args)


def _release(com_ptr):
    if com_ptr:
        _vtable_call(com_ptr, 2, ctypes.c_uint32, [])


def _blob_bytes(blob_ptr) -> bytes:
    if not blob_ptr:
        return b""
    buf = _vtable_call(blob_ptr, 3, ctypes.c_void_p, [])
    size = _vtable_call(blob_ptr, 4, ctypes.c_size_t, [])
    if not buf or size == 0:
        return b""
    return ctypes.string_at(buf, size)


class DxcSession:
    def __init__(self, dxc_bin_dir: str):
        self.dxc_bin_dir = os.path.abspath(dxc_bin_dir)
        self.dxc_exe = os.path.join(self.dxc_bin_dir, "dxc.exe")
        dxil_dll = os.path.join(self.dxc_bin_dir, "dxil.dll")
        dxcompiler_dll = os.path.join(self.dxc_bin_dir, "dxcompiler.dll")
        if not os.path.isfile(dxcompiler_dll):
            raise FileNotFoundError(f"dxcompiler.dll not found in {self.dxc_bin_dir}")
        # Preload dxil.dll from the same directory so IDxcValidator signs containers cleanly
        if os.path.isfile(dxil_dll):
            self._dxil_lib = ctypes.WinDLL(dxil_dll)
        else:
            self._dxil_lib = None
        self._lib = ctypes.WinDLL(dxcompiler_dll)
        self._create = self._lib.DxcCreateInstance
        self._create.argtypes = [ctypes.POINTER(GUID), ctypes.POINTER(GUID), ctypes.POINTER(ctypes.c_void_p)]
        self._create.restype = ctypes.c_int32

        self._utils = self._create_instance(CLSID_DxcUtils, IID_IDxcUtils)
        self._assembler = self._create_instance(CLSID_DxcAssembler, IID_IDxcAssembler)
        self._validator = self._create_instance(CLSID_DxcValidator, IID_IDxcValidator)

    def _create_instance(self, clsid: GUID, iid: GUID) -> ctypes.c_void_p:
        out = ctypes.c_void_p()
        hr = self._create(ctypes.byref(clsid), ctypes.byref(iid), ctypes.byref(out))
        if hr < 0 or not out.value:
            raise RuntimeError(f"DxcCreateInstance failed: HRESULT=0x{hr & 0xFFFFFFFF:08X}")
        return out

    def close(self):
        _release(getattr(self, "_validator", None))
        _release(getattr(self, "_assembler", None))
        _release(getattr(self, "_utils", None))
        self._validator = self._assembler = self._utils = None

    def __enter__(self):
        return self

    def __exit__(self, *exc):
        self.close()

    def dumpbin(self, dxil_path: str) -> str:
        proc = subprocess.run(
            [self.dxc_exe, "-dumpbin", dxil_path],
            capture_output=True,
            text=True,
            encoding="utf-8",
            errors="replace",
            check=False,
        )
        if proc.returncode != 0:
            raise RuntimeError(f"dxc -dumpbin failed ({proc.returncode}): {proc.stderr.strip()}")
        return proc.stdout

    def assemble_and_validate(self, ll_text: str) -> bytes:
        data = ll_text.encode("utf-8")
        src_blob = ctypes.c_void_p()
        hr = _vtable_call(
            self._utils,
            6,  # IDxcUtils::CreateBlob
            ctypes.c_int32,
            [ctypes.c_char_p, ctypes.c_uint32, ctypes.c_uint32, ctypes.POINTER(ctypes.c_void_p)],
            data,
            len(data),
            DXC_CP_UTF8,
            ctypes.byref(src_blob),
        )
        if hr < 0:
            raise RuntimeError(f"IDxcUtils::CreateBlob failed: 0x{hr & 0xFFFFFFFF:08X}")

        asm_res = ctypes.c_void_p()
        container_blob = ctypes.c_void_p()
        val_res = ctypes.c_void_p()
        try:
            hr = _vtable_call(
                self._assembler,
                3,  # IDxcAssembler::AssembleToContainer
                ctypes.c_int32,
                [ctypes.c_void_p, ctypes.POINTER(ctypes.c_void_p)],
                src_blob,
                ctypes.byref(asm_res),
            )
            if hr < 0 or not asm_res.value:
                raise RuntimeError(f"AssembleToContainer call failed: 0x{hr & 0xFFFFFFFF:08X}")

            status = ctypes.c_int32(-1)
            _vtable_call(asm_res, 3, ctypes.c_int32, [ctypes.POINTER(ctypes.c_int32)], ctypes.byref(status))
            err_blob = ctypes.c_void_p()
            _vtable_call(asm_res, 5, ctypes.c_int32, [ctypes.POINTER(ctypes.c_void_p)], ctypes.byref(err_blob))
            err_msg = _blob_bytes(err_blob).decode("utf-8", errors="replace").strip()
            _release(err_blob)
            if status.value < 0:
                raise RuntimeError(f"Assemble failed (0x{status.value & 0xFFFFFFFF:08X}): {err_msg}")

            _vtable_call(asm_res, 4, ctypes.c_int32, [ctypes.POINTER(ctypes.c_void_p)], ctypes.byref(container_blob))
            if not container_blob.value:
                raise RuntimeError("Assemble returned null container blob")

            hr = _vtable_call(
                self._validator,
                3,  # IDxcValidator::Validate
                ctypes.c_int32,
                [ctypes.c_void_p, ctypes.c_uint32, ctypes.POINTER(ctypes.c_void_p)],
                container_blob,
                DxcValidatorFlags_InPlaceEdit,
                ctypes.byref(val_res),
            )
            if hr < 0 or not val_res.value:
                raise RuntimeError(f"Validate call failed: 0x{hr & 0xFFFFFFFF:08X}")

            vstatus = ctypes.c_int32(-1)
            _vtable_call(val_res, 3, ctypes.c_int32, [ctypes.POINTER(ctypes.c_int32)], ctypes.byref(vstatus))
            verr_blob = ctypes.c_void_p()
            _vtable_call(val_res, 5, ctypes.c_int32, [ctypes.POINTER(ctypes.c_void_p)], ctypes.byref(verr_blob))
            verr_msg = _blob_bytes(verr_blob).decode("utf-8", errors="replace").strip()
            _release(verr_blob)
            if vstatus.value < 0:
                raise RuntimeError(f"Validation failed (0x{vstatus.value & 0xFFFFFFFF:08X}): {verr_msg}")

            out = _blob_bytes(container_blob)
            if len(out) < 32 or out[:4] != b"DXBC":
                raise RuntimeError("Output is not a valid DXBC container")
            if struct.unpack_from("<I", out, 24)[0] != len(out):
                raise RuntimeError("DXBC container totalSize mismatch")
            if out[4:20] == b"\x00" * 16:
                raise RuntimeError("DXBC container digest is all-zero (dxil.dll signing failed)")
            return out
        finally:
            _release(val_res)
            _release(container_blob)
            _release(asm_res)
            _release(src_blob)


if __name__ == "__main__":
    if len(sys.argv) != 4:
        print("usage: dxil_asm.py <dxc_bin_dir> <in.ll> <out.dxil>", file=sys.stderr)
        sys.exit(2)
    with DxcSession(sys.argv[1]) as dxc:
        with open(sys.argv[2], "r", encoding="utf-8") as f:
            ll = f.read()
        blob = dxc.assemble_and_validate(ll)
    with open(sys.argv[3], "wb") as f:
        f.write(blob)
    print(f"OK: {len(blob)} bytes, hash={blob[4:20].hex()}")
