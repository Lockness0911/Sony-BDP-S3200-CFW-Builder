#!/usr/bin/env python3

from pathlib import Path
import struct
import hashlib
import argparse

PITIT_MAGIC = b"iTIPiTIP"
PIT_MAGIC = bytes.fromhex("dc ea 30 85") * 2
BIT_MAGIC = bytes.fromhex("cd ab 30 85") * 5

PITIT_END = 0x69544950
BIT_END = 0x8530EFEF

def require(condition, message):
    if not condition:
        raise ValueError(message)

class MediaTekContainer:

    def __init__(self, path):
        self.path = Path(path)
        self.data = bytearray(self.path.read_bytes())
        self.tables = []

        self.pitit = self.data.find(
            PITIT_MAGIC,
            len(self.data) - len(self.data) // 20
        )

        require(self.pitit >= 0, "PITIT not found")
        self.parse()

    def parse(self):
        self.tables.clear()

        pos = self.pitit + 8

        require(
            self.data[pos:pos+8] != PITIT_MAGIC,
            "Legacy PITIT is not supported"
        )

        pos += 8

        while True:
            nand, pit, psz, tid = struct.unpack_from(
                "<4I", self.data, pos
            )

            if nand == PITIT_END:
                break

            bit, bsz, private1, private2 = struct.unpack_from(
                "<4I", self.data, pos + 16
            )

            require(
                self.data[pit:pit+8] == PIT_MAGIC,
                f"Invalid PIT at {pit:#x}"
            )

            require(
                self.data[bit:bit+20] == BIT_MAGIC,
                f"Invalid BIT at {bit:#x}"
            )

            version, first, stride, count = struct.unpack_from(
                "<4I", self.data, pit + 8
            )

            partitions = {}

            for i in range(count):
                p = pit + first + i * stride

                name = bytes(self.data[p:p+16])
                name = name.split(b"\0", 1)[0].decode(
                    "ascii", errors="replace"
                )

                pid, info, offset, size, enc, plain = \
                    struct.unpack_from("<6I", self.data, p+16)

                partitions[pid] = {
                    "name": name,
                    "offset": offset,
                    "size": size,
                    "entry": p
                }

            entries = []
            b = bit + 20

            while b + 20 <= bit + bsz:
                pid, offset, size, target, info = \
                    struct.unpack_from("<5I", self.data, b)

                if pid == BIT_END:
                    break

                require(
                    offset + size <= len(self.data),
                    "BIT payload exceeds container size"
                )

                entries.append({
                    "id": pid,
                    "name": partitions.get(
                        pid, {}
                    ).get("name", f"unknown_{pid:02x}"),
                    "offset": offset,
                    "size": size,
                    "target": target,
                    "info": info,
                    "entry": b
                })

                b += 20

            require(
                b + 4 <= bit + bsz and
                struct.unpack_from("<I", self.data, b)[0] == BIT_END,
                "Missing BIT end marker"
            )

            self.tables.append({
                "nand": nand,
                "pit": pit,
                "bit": bit,
                "partitions": partitions,
                "entries": entries
            })

            pos += 32

    def show(self):
        print(f"Container: {self.path}")
        print(f"Size: {len(self.data):,}")
        print(f"PITIT: {self.pitit:#x}")

        for table in self.tables:
            print(f"\nNAND: {table['nand'] // 1048576} MiB")
            print(f"PIT: {table['pit']:#x}")
            print(f"BIT: {table['bit']:#x}")

            for e in table["entries"]:
                print(
                    f"{e['id']:02x} "
                    f"{e['name']:24s} "
                    f"offset={e['offset']:#010x} "
                    f"size={e['size']:10d} "
                    f"target={e['target']:#x}"
                )

    def replace(self, name, replacement):
        new = Path(replacement).read_bytes()

        matches = [
            e for table in self.tables
            for e in table["entries"]
            if e["name"] == name
        ]

        require(matches, f"Partition not found: {name}")

        regions = {
            (e["offset"], e["size"])
            for e in matches
        }

        require(
            len(regions) == 1,
            "Partition has multiple distinct payload regions"
        )

        offset, capacity = regions.pop()

        require(
            all(e["target"] == 0 for e in matches),
            "Partition uses nonzero target offsets"
        )

        require(
            len(new) <= capacity,
            "Replacement exceeds existing payload capacity"
        )

        require(
            self.data[offset:offset+4] == b"hsqs",
            "Original payload is not SquashFS"
        )

        require(
            new[:4] == b"hsqs",
            "Replacement is not SquashFS"
        )

        original = bytes(self.data[offset:offset+capacity])

        padded = new.ljust(capacity, b"\0")

        self.data[offset:offset+capacity] = padded

        print(f"\nReplacing: {name}")
        print(f"Payload offset: {offset:#x}")
        print(f"Original size: {capacity:,}")
        print(f"Replacement size: {len(new):,}")
        print(f"Added padding: {capacity-len(new):,}")
        print(f"Matching BIT entries: {len(matches)}")
        print(f"Original SHA256: {hashlib.sha256(original).hexdigest()}")
        print(f"Modified SHA256: {hashlib.sha256(padded).hexdigest()}")

        require(
            self.data[offset:offset+len(new)] == new,
            "Replacement verification failed"
        )

        self.parse()

    def save(self, output):
        output = Path(output)

        require(
            output.resolve() != self.path.resolve(),
            "Refusing to overwrite source container"
        )

        marker = self.data.rfind(b"XoRS")

        require(marker >= 0, "XOR trailer not found")
        require(marker % 4 == 0, "Unaligned XOR trailer")
        require(
            self.data[marker+8:marker+12] == b"SRoX",
            "Invalid XOR trailer"
        )

        from functools import reduce
        from operator import xor

        previous = struct.unpack_from(
            "<I", self.data, marker+4
        )[0]

        calculated = reduce(
            xor,
            (w[0] for w in struct.iter_unpack(
                "<I", self.data[:marker]
            )),
            0
        )

        struct.pack_into(
            "<I", self.data, marker+4, calculated
        )

        print(f"Previous MediaTek XOR: {previous:#010x}")
        print(f"Updated MediaTek XOR:  {calculated:#010x}")

        output.write_bytes(self.data)

        print(f"\nCreated: {output}")
        print(f"Container size: {len(self.data):,}")
        print(f"SHA256: {hashlib.sha256(self.data).hexdigest()}")
        print("Status: EXPERIMENTAL / NOT FLASH READY")

parser = argparse.ArgumentParser(
    description="MSB19 MediaTek container toolkit"
)

parser.add_argument("source")
parser.add_argument("--list", action="store_true")
parser.add_argument("--replace", nargs=2,
                    metavar=("PARTITION", "FILE"))
parser.add_argument("--output")

args = parser.parse_args()

container = MediaTekContainer(args.source)

if args.list:
    container.show()

if args.replace:
    require(args.output, "--output is required")
    container.replace(*args.replace)
    container.save(args.output)
