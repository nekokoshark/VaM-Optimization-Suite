from __future__ import annotations
import ctypes
from pathlib import Path
HERE=Path(__file__).resolve().parent

def compile_shader(entry: str) -> bytes:
    source = (HERE / "bounds.hlsl").read_bytes()
    dll = ctypes.WinDLL("d3dcompiler_47.dll")
    dll.D3DCompile.argtypes = [ctypes.c_void_p, ctypes.c_size_t, ctypes.c_char_p, ctypes.c_void_p, ctypes.c_void_p,
                              ctypes.c_char_p, ctypes.c_char_p, ctypes.c_uint, ctypes.c_uint, ctypes.POINTER(ctypes.c_void_p), ctypes.POINTER(ctypes.c_void_p)]
    dll.D3DCompile.restype = ctypes.c_long
    data = ctypes.create_string_buffer(source)
    blob, error = ctypes.c_void_p(), ctypes.c_void_p()
    hr = dll.D3DCompile(data, len(source), b"bounds.hlsl", None, None, entry.encode(), b"cs_5_0", 1 << 15, 0, ctypes.byref(blob), ctypes.byref(error))

    def read(pointer) -> bytes:
        table = ctypes.cast(pointer, ctypes.POINTER(ctypes.POINTER(ctypes.c_void_p))).contents
        start = ctypes.WINFUNCTYPE(ctypes.c_void_p, ctypes.c_void_p)(table[3])(pointer)
        size = ctypes.WINFUNCTYPE(ctypes.c_size_t, ctypes.c_void_p)(table[4])(pointer)
        return ctypes.string_at(start, size)

    try:
        if hr < 0:
            raise ValueError(read(error).decode() if error else str(hr))
        return read(blob)
    finally:
        for pointer in (blob, error):
            if pointer:
                table = ctypes.cast(pointer, ctypes.POINTER(ctypes.POINTER(ctypes.c_void_p))).contents
                ctypes.WINFUNCTYPE(ctypes.c_ulong, ctypes.c_void_p)(table[2])(pointer)


