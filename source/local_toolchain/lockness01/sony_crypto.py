#!/usr/bin/env python3

from pathlib import Path
import subprocess
import argparse
import hashlib
import re
import sys

parser = argparse.ArgumentParser(
    description="Sony MSB19 AES-OFB utility"
)
parser.add_argument("--key-file", required=True)
parser.add_argument("source")
parser.add_argument("output")
parser.add_argument(
    "--mode",
    choices=["encrypt", "decrypt"],
    required=True
)

try:
    args = parser.parse_args()
except SystemExit:
    print("The authorised firmware key resource was not supplied.", file=sys.stderr)
    raise

keyfile = Path(args.key_file)
if not keyfile.is_file():
    raise SystemExit("The authorised firmware key resource was not found.")

match = re.search(
    r'"MSB19-23"\s*:\s*\{x"([0-9A-Fa-f]+)",\s*x"([0-9A-Fa-f]+)"\}',
    keyfile.read_text(encoding="utf-8", errors="replace")
)

if not match:
    raise SystemExit("MSB19-23 was not found in the authorised firmware key resource.")

key, iv = match.groups()

source = Path(args.source)
output = Path(args.output)

if source.resolve() == output.resolve():
    raise SystemExit("Source and output must differ.")

try:
    subprocess.run([
        "openssl", "enc", "-aes-128-ofb",
        "-d" if args.mode == "decrypt" else "-e",
        "-K", key,
        "-iv", iv,
        "-nosalt",
        "-in", str(source),
        "-out", str(output)
    ], check=True)
except FileNotFoundError:
    raise SystemExit("OpenSSL was not found beside the Builder.")
except subprocess.CalledProcessError:
    raise SystemExit("OpenSSL could not process the firmware member.")

data = output.read_bytes()

print("Operation:", args.mode)
print("Output:", output.name)
print("Size:", len(data))
print("SHA256:", hashlib.sha256(data).hexdigest())

if args.mode == "decrypt":
    if not data.startswith((b"MSB", b"BDPP")):
        raise SystemExit("Unexpected Sony header")

    print("Sony header detected")
