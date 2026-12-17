from pathlib import Path
from functools import reduce
from operator import xor

base = Path("../../Analysis")

def checksum(data):
    lanes = [
        data[i::8]
        for i in range(8)
    ]

    return bytes(
        reduce(xor, lane, 0)
        for lane in lanes
    )

matches = []

for version in ("0116", "0181"):
    for stem in ("MSB19-FW", "MSB19-FW_MB"):

        folder = base / "Sony_Decrypted" / version

        plain = (folder / f"{stem}.BIN.dec").read_bytes()
        ident = (folder / f"{stem}.ID.dec").read_bytes()

        encrypted = (
            base / f"M19R{version}" /
            "UPDATE" / f"{stem}.BIN"
        ).read_bytes()

        expected = ident[84:92]

        print(f"\n=== {version} / {stem} ===")
        print("Expected:", expected.hex())

        found = set()

        for name, data in (
            ("plaintext_full", plain),
            ("plaintext_after_160", plain[160:]),
            ("plaintext_after_240", plain[240:]),
            ("encrypted_full", encrypted),
            ("encrypted_after_160", encrypted[160:]),
            ("encrypted_after_240", encrypted[240:])
        ):
            result = checksum(data)
            match = result == expected

            print(
                f"{name:24s}: {result.hex()} "
                f"{'MATCH!' if match else ''}"
            )

            if match:
                found.add(name)

        matches.append(found)

common = set.intersection(*matches)

print("\n=== FINAL RESULT ===")

if common:
    print("CONFIRMED ALGORITHM: Rolling XOR")
    print("Matching regions:", ", ".join(sorted(common)))
else:
    print("No consistent match")
    print("Check caller arguments and remainder function")
