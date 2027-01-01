import ctypes
def disassemble(code: bytes) -> str:
    dll=ctypes.WinDLL("d3dcompiler_47.dll")
    dll.D3DDisassemble.argtypes=[ctypes.c_void_p,ctypes.c_size_t,ctypes.c_uint,ctypes.c_char_p,ctypes.POINTER(ctypes.c_void_p)]
    dll.D3DDisassemble.restype=ctypes.c_long
    blob=ctypes.c_void_p()
    data=ctypes.create_string_buffer(code)
    hr=dll.D3DDisassemble(data,len(code),0,None,ctypes.byref(blob))
    if hr<0:
        raise ValueError("D3DDisassemble failed: "+hex(hr&0xffffffff))
    table=ctypes.cast(blob,ctypes.POINTER(ctypes.POINTER(ctypes.c_void_p))).contents
    pointer=ctypes.WINFUNCTYPE(ctypes.c_void_p,ctypes.c_void_p)(table[3])(blob)
    size=ctypes.WINFUNCTYPE(ctypes.c_size_t,ctypes.c_void_p)(table[4])(blob)
    try:
        return ctypes.string_at(pointer,size).rstrip(b"\0").decode("utf-8")
    finally:
        ctypes.WINFUNCTYPE(ctypes.c_ulong,ctypes.c_void_p)(table[2])(blob)


