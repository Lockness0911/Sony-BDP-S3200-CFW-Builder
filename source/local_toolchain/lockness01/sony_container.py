#!/usr/bin/env python3

from pathlib import Path
import struct
import hashlib
import argparse
import zlib

HEADER_SIZE = 160

def text(data):
    return data.split(b"\0", 1)[0].decode(
        "ascii", errors="replace"
    )

def inspect(path):
    data = path.read_bytes()

    if len(data) < HEADER_SIZE:
        raise ValueError("Incomplete header")

    if not data.startswith(b"MSB19"):
        raise ValueError("Invalid MSB19 header")

    print(f"\n===== {path.name} =====")
    print("Firmware:", text(data[0:8]))
    print("Version:", text(data[16:32]))
    print("Date:", text(data[32:48]))
    print("Actual size:", len(data))
    print("Declared size:", struct.unpack_from("<I", data, 92)[0])
    print("Checksum bytes:", data[84:92].hex(" "))
    print("Checksum LE:", hex(struct.unpack_from("<Q", data, 84)[0]))

    print("\nRaw header:")

    for offset in range(0, HEADER_SIZE, 16):
        block = data[offset:offset+16]
        print(f"{offset:04x}: {block.hex(' ')}")

    if len(data) == HEADER_SIZE:
        return

    pos = HEADER_SIZE
    limit = len(data)
    entries = []

    while pos + 8 <= limit:
        offset, size = struct.unpack_from("<II", data, pos)
        pos += 8

        if size == 0:
            continue

        if not entries:
            limit = offset

        if offset < limit or offset + size > len(data):
            raise ValueError("Invalid component bounds")

        entries.append((offset, size))

    for i, (offset, size) in enumerate(entries, 1):
        payload = data[offset:offset+size]

        print(f"\nComponent {i}")
        print("Offset:", offset)
        print("Size:", size)
        print("CRC32:", f"{zlib.crc32(payload):08x}")
        print("SHA256:", hashlib.sha256(payload).hexdigest())

    id_path = path.with_name(
        path.name.replace(".BIN.dec", ".ID.dec")
    )

    if id_path.exists():
        ident = id_path.read_bytes()
        print("\nBIN header / ID comparison")
        print("Identical:", data[:160] == ident)

        for i, (a, b) in enumerate(zip(data[:160], ident)):
            if a != b:
                print(f"Offset {i:#04x}: BIN={a:02x} ID={b:02x}")

if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("source", nargs="+")
    args = parser.parse_args()

    for source in args.source:
        inspect(Path(source))
