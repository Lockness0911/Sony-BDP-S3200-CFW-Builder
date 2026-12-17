#!/usr/bin/env python3

from pathlib import Path
import struct
import hashlib
import argparse

parser = argparse.ArgumentParser(
    description="Sony MSB19 offline container builder"
)

parser.add_argument("source")
parser.add_argument("component")
parser.add_argument("output")

args = parser.parse_args()

source = Path(args.source)
replacement = Path(args.component)
output = Path(args.output)

data = bytearray(source.read_bytes())
component = replacement.read_bytes()

if not data.startswith(b"MSB19"):
    raise ValueError("Invalid decrypted MSB19 container")

if output.resolve() == source.resolve():
    raise ValueError("Refusing to overwrite original")

declared_size = struct.unpack_from("<I", data, 92)[0]

if declared_size != len(data):
    raise ValueError("Container size mismatch")

entries = []
pos = 160
limit = len(data)

while pos + 8 <= limit:
    offset, size = struct.unpack_from("<II", data, pos)
    pos += 8

    if not size:
        continue

    if not entries:
        limit = offset

    if offset < limit or offset + size > len(data):
        raise ValueError("Invalid component bounds")

    entries.append((offset, size))

if not entries:
    raise ValueError("No components found")

offset, size = entries[-1]

if len(component) != size:
    raise ValueError("Replacement size mismatch")

data[offset:offset+size] = component

output.write_bytes(data)

print("Firmware:", data[:8].rstrip(b"\0").decode())
print("Version:", data[16:32].rstrip(b"\0").decode())
print("Components:", len(entries))
print("Replaced component:", len(entries))
print("Component offset:", hex(offset))
print("Component size:", size)
print("Container size:", len(data))
print("SHA256:", hashlib.sha256(data).hexdigest())
print("Output:", output)
print("Status: OFFLINE DEVELOPMENT IMAGE")
