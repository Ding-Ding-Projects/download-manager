#!/usr/bin/env python3
"""Pack the Chrome extension as a signed CRX3 file.

The CRX3 layout is Chrome's public format: the magic "Cr24", version 3, a protobuf
CrxFileHeader carrying the RSA public key and a SHA-256 signature, then the ZIP archive.

The signing key decides the extension ID. With a stable key (the EXTENSION_CRX_KEY
repository secret) every release keeps the same ID, so the native messaging host
keeps trusting it. Without one, a one-off key is generated and the ID changes.

The script also writes the public key into the staged manifest ("key"), so an
unpacked copy of the same folder gets the same ID as the CRX.

Usage:
  python pack-crx.py --source extension --out dist/DownloadManagerCapture.crx [--key key.pem]
Prints the extension ID on the last line.
"""
import argparse
import base64
import hashlib
import io
import json
import os
import struct
import sys
import zipfile

from cryptography.hazmat.primitives import hashes, serialization
from cryptography.hazmat.primitives.asymmetric import padding, rsa


def varint(value: int) -> bytes:
    out = bytearray()
    while True:
        byte = value & 0x7F
        value >>= 7
        if value:
            out.append(byte | 0x80)
        else:
            out.append(byte)
            return bytes(out)


def field(number: int, payload: bytes) -> bytes:
    """A length-delimited protobuf field."""
    return varint((number << 3) | 2) + varint(len(payload)) + payload


def extension_id(public_der: bytes) -> str:
    digest = hashlib.sha256(public_der).hexdigest()[:32]
    return "".join(chr(ord("a") + int(c, 16)) for c in digest)


def zip_folder(folder: str) -> bytes:
    buffer = io.BytesIO()
    with zipfile.ZipFile(buffer, "w", zipfile.ZIP_DEFLATED) as archive:
        for root, dirs, files in os.walk(folder):
            dirs.sort()
            for name in sorted(files):
                path = os.path.join(root, name)
                relative = os.path.relpath(path, folder).replace(os.sep, "/")
                if relative.startswith(".") or "/." in relative:
                    continue
                archive.write(path, relative)
    return buffer.getvalue()


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--source", required=True, help="extension folder; its manifest.json gets the public key")
    parser.add_argument("--out", required=True)
    parser.add_argument("--key", help="PEM private key; a one-off key is generated when omitted")
    args = parser.parse_args()

    if args.key:
        with open(args.key, "rb") as handle:
            private_key = serialization.load_pem_private_key(handle.read(), password=None)
    else:
        private_key = rsa.generate_private_key(public_exponent=65537, key_size=2048)
        print("warning: no signing key given; the extension ID will differ from other builds", file=sys.stderr)

    public_der = private_key.public_key().public_bytes(
        serialization.Encoding.DER, serialization.PublicFormat.SubjectPublicKeyInfo)
    ext_id = extension_id(public_der)

    manifest_path = os.path.join(args.source, "manifest.json")
    with open(manifest_path, "r", encoding="utf-8") as handle:
        manifest = json.load(handle)
    manifest["key"] = base64.b64encode(public_der).decode("ascii")
    with open(manifest_path, "w", encoding="utf-8") as handle:
        json.dump(manifest, handle, indent=2)
        handle.write("\n")

    archive = zip_folder(args.source)
    crx_id = bytes.fromhex(hashlib.sha256(public_der).hexdigest()[:32])
    signed_header_data = field(1, crx_id)  # SignedData { bytes crx_id = 1; }
    message = b"CRX3 SignedData\x00" + struct.pack("<I", len(signed_header_data)) + signed_header_data + archive
    signature = private_key.sign(message, padding.PKCS1v15(), hashes.SHA256())
    proof = field(1, public_der) + field(2, signature)  # AsymmetricKeyProof
    header = field(2, proof) + field(10000, signed_header_data)  # CrxFileHeader

    os.makedirs(os.path.dirname(os.path.abspath(args.out)), exist_ok=True)
    with open(args.out, "wb") as handle:
        handle.write(b"Cr24" + struct.pack("<I", 3) + struct.pack("<I", len(header)) + header + archive)
    with open(os.path.join(args.source, "extension-id.txt"), "w", encoding="ascii") as handle:
        handle.write(ext_id + "\n")
    print(ext_id)
    return 0


if __name__ == "__main__":
    sys.exit(main())
