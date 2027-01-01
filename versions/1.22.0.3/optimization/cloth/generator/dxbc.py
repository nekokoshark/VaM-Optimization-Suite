"""Small checked DXBC container/token helpers for exact original programs."""
from __future__ import annotations

import math
import struct

MASK=0xffffffff
T=[int(abs(math.sin(i+1))*2**32)&MASK for i in range(64)]
S=[7,12,17,22]*4+[5,9,14,20]*4+[4,11,16,23]*4+[6,10,15,21]*4


def retail_hash(data: bytes) -> bytes:
    # DXBC's public Microsoft ComputeHashRetail uses MD5 compression with
    # its own final-block layout, not cryptographic/integrity authentication.
    size=len(data);full=size//64;tail=data[full*64:];pad=56-len(tail) if len(tail)<56 else 120-len(tail)
    blocks=[data[i*64:(i+1)*64] for i in range(full)]
    if len(tail)<56:
        blocks.append(struct.pack("<I",(size<<3)&MASK)+tail+b"\x80"+bytes(pad-1)+struct.pack("<I",1|((size<<1)&MASK)))
    else:
        blocks.append(tail+b"\x80"+bytes(63-len(tail)))
        blocks.append(struct.pack("<I",(size<<3)&MASK)+bytes(56)+struct.pack("<I",1|((size<<1)&MASK)))
    state=[0x67452301,0xefcdab89,0x98badcfe,0x10325476]
    for block in blocks:
        if len(block)!=64:
            raise ValueError("DXBC hash block length differs")
        x=struct.unpack("<16I",block);a,b,c,d=state
        for i in range(64):
            if i<16:f=(b&c)|(~b&d);g=i
            elif i<32:f=(d&b)|(~d&c);g=(5*i+1)%16
            elif i<48:f=b^c^d;g=(3*i+5)%16
            else:f=c^(b|~d);g=(7*i)%16
            v=(a+f+T[i]+x[g])&MASK;v=((v<<S[i])|(v>>(32-S[i])))&MASK
            a,d,c,b=d,c,b,(b+v)&MASK
        state=[(state[0]+a)&MASK,(state[1]+b)&MASK,(state[2]+c)&MASK,(state[3]+d)&MASK]
    return struct.pack("<4I",*state)


def chunks(raw: bytes) -> list[tuple[bytes,bytes]]:
    if raw[:4]!=b"DXBC" or struct.unpack_from("<I",raw,24)[0]!=len(raw):
        raise ValueError("DXBC size/header differs")
    n=struct.unpack_from("<I",raw,28)[0]
    result=[]
    for i in range(n):
        offset=struct.unpack_from("<I",raw,32+i*4)[0];size=struct.unpack_from("<I",raw,offset+4)[0]
        if offset<32+4*n or offset+8+size>len(raw):
            raise ValueError("DXBC chunk boundary differs")
        result.append((raw[offset:offset+4],raw[offset+8:offset+8+size]))
    if raw[4:20]!=retail_hash(raw[20:]):
        raise ValueError("Original DXBC checksum differs")
    return result


def pack_chunks(parts: list[tuple[bytes,bytes]]) -> bytes:
    offsets=[];body=bytearray();start=32+4*len(parts)
    for name,payload in parts:
        offsets.append(start+len(body));body+=name+struct.pack("<I",len(payload))+payload
    raw=bytearray(b"DXBC"+bytes(16)+struct.pack("<III",1,start+len(body),len(parts))+struct.pack("<"+"I"*len(parts),*offsets)+body)
    raw[4:20]=retail_hash(raw[20:])
    return bytes(raw)


def instructions(payload: bytes) -> tuple[list[int],list[list[int]]]:
    words=list(struct.unpack("<"+"I"*(len(payload)//4),payload))
    if words[1]!=len(words):
        raise ValueError("Shader token count differs")
    result=[];p=2
    while p<len(words):
        token=words[p];n=(token>>24)&127
        if token&2047==53:
            n=words[p+1]
        if n<1 or p+n>len(words):
            raise ValueError("Shader instruction token bounds differ")
        result.append(words[p:p+n]);p+=n
    return words[:2],result


def pack_program(header: list[int],ops: list[list[int]]) -> bytes:
    words=[header[0],2+sum(len(op) for op in ops)]+[word for op in ops for word in op]
    return struct.pack("<"+"I"*len(words),*words)


def op(code: int,*args: list[int],saturate: bool=False) -> list[int]:
    body=[n for a in args for n in a]
    if len(body)+1>127:
        raise ValueError("Instruction too long")
    return [code|((len(body)+1)<<24)|(0x2000 if saturate else 0),*body]


def dest(index: int,mask: int=1,kind: int=0) -> list[int]:
    return [2|(mask<<4)|(kind<<12)|(1<<20),index]


def scalar(index: int,component: int=0,kind: int=0,negate: bool=False) -> list[int]:
    token=2|8|(component<<4)|(kind<<12)|(1<<20)
    return [token|0x80000000,0x41,index] if negate else [token,index]


def vec(index: int,swizzle: int=0xe4,kind: int=0) -> list[int]:
    return [2|4|(swizzle<<4)|(kind<<12)|(1<<20),index]


def imm(value: float) -> list[int]:
    return [0x4001,struct.unpack("<I",struct.pack("<f",value))[0]]


def cb(slot: int,index: int,component: int=0) -> list[int]:
    return [2|8|(component<<4)|(8<<12)|(2<<20),slot,index]
