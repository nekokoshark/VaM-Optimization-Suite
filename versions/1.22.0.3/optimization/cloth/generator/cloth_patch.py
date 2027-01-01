from __future__ import annotations
import struct
from dxbc import chunks, instructions, pack_chunks, pack_program, op, dest, scalar, vec
from inspect_shader import disassemble

def bits(value: int) -> list[int]:
    return [0x4001, value]


def neg(value: list[int]) -> list[int]:
    return [value[0] | 0x80000000, 0x41, *value[1:]]


def patch(raw: bytes, capsule: bool) -> bytes:
    parts = []
    for name, body in chunks(raw):
        if name not in (b"SHEX", b"SHDR"):
            parts.append((name, body))
            continue
        header, original = instructions(body)
        temps = next(word[1] for word in original if word[0] & 2047 == 104)
        index = scalar(5, 3) if capsule else scalar(0, 3)
        pos = vec(8, 0x24) if capsule else vec(3, 0x38)
        low, high, test = temps, temps + 1, temps + 2
        load = next(word for word in original if word[0] & 2047 == 167 and len(word) == 11)
        ext = [0x80010302, load[2]]
        injection = [op(1, dest(test), index, bits(15)), op(31, scalar(test)),
                     op(85, dest(test), index, bits(4)),
                     [0x8B0000A7, *ext, *dest(low, 15), *scalar(test), *bits(0), *vec(2, 0xE4, 30)],
                     [0x8B0000A7, *ext, *dest(high, 7), *scalar(test), *bits(16), *vec(2, 0x24, 30)],
                     op(31 | 0x40000, scalar(low, 3)),
                     op(24, dest(test, 7), pos, pos),
                     op(1, dest(test), scalar(test), scalar(test, 1)),
                     op(1, dest(test), scalar(test), scalar(test, 2)),
                     op(49, dest(test, 2), [0x8010000A, 0x81, 1], [0x4001, struct.unpack("<I",struct.pack("<f",1e12))[0]]),
                     op(1, dest(test), scalar(test), scalar(test, 1)),
                     op(31 | 0x40000, scalar(test)),
                     op(54, dest(test, 7), [0x80100006, 0x81, 1]),
                     op(0, dest(low, 7), vec(low, 0x24), neg(vec(test, 0x24))),
                     op(0, dest(high, 7), vec(high, 0x24), vec(test, 0x24)),
                     op(49, dest(low, 7), pos, vec(low, 0x24)),
                     op(49, dest(high, 7), vec(high, 0x24), pos),
                     op(60, dest(test, 7), vec(low, 0x24), vec(high, 0x24)),
                     op(60, dest(test), scalar(test), scalar(test, 1)),
                     op(60, dest(test), scalar(test), scalar(test, 2)),
                     op(31 | 0x40000, scalar(test)),
                     op(30, dest(5, 8) if capsule else dest(0, 8), index, bits(16)), op(7),
                     op(21), op(21), op(21), op(21)]
        changed = []
        inserted = 0
        loop_seen = False
        for word in original:
            if word[0] & 2047 == 104:
                changed.append([word[0], temps + 3])
            elif word[0] & 2047 == 155:
                changed.append([0x0400009E, 0x0011E000, 2, 32])
                changed.append(word)
            else:
                changed.append(word)
            if word[0] & 2047 == 48:
                loop_seen = True
            if loop_seen and word[0] & 2047 == 3 and not inserted:
                changed.extend(injection)
                inserted += 1
        if inserted != 1:
            raise ValueError("Original collider loop anchor differs")
        parts.append((name, pack_program(header, changed)))
    candidate = pack_chunks(parts)
    listing = disassemble(candidate)
    if "dcl_uav_structured u2, 32" not in listing or "continue" not in listing:
        raise ValueError("Candidate declarations/flow differ")
    return candidate


