"""Pack the original Moonshine Tiny checkpoints. Requires Python 3 and NumPy.
Weights stay outside the SDK and game repositories. See docs/speech.md.
"""
import argparse
import hashlib
import io
import json
from pathlib import Path
import struct
import urllib.request

import numpy as np

SOURCES = {
    "en": ("moonshine-tiny", "390624ed33d594443aa4aa221f5b9f283b545b5a",
           "867cd2215804859c55aa972d740bd5002be149b4e7526328c895d2408848c736"),
    "ko": ("moonshine-tiny-ko", "80995f09a256c86c52dea435ba787dc6dfc0ee61",
           "3040b2317956691c7440997b38aef4f96e4c4a8c6a3c581487c9b8363d8099c6"),
}
VOCAB = "6579793438bc4fbafffacf699169ff53e3769c5a0a0f5e71cdee8853e8130deb"
KO_LICENSE = "af5b7213e07135d1dcd2c745612fa6b074b1f982879f6d52158062f9245b5964"
MIT_SOURCE = "fa7d1174dd8af6a7cd280be20b80d10095ed4c19b5b20b61a7715c3ad790dc5f"


def obtain(url, path, sha):
    if path.exists():
        data = path.read_bytes()
    else:
        with urllib.request.urlopen(url, timeout=120) as response:
            data = response.read(110_000_000)
    if hashlib.sha256(data).hexdigest() != sha:
        raise ValueError(f"Unrecognized input for {path.name}")
    if not path.exists():
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(data)
    return data


def convert(checkpoint):
    # Only consume the verified F32 safetensors files. No Python model code.
    start = 8 + int.from_bytes(checkpoint[:8], "little")
    headers = json.loads(checkpoint[8:start])
    headers.pop("__metadata__", None)
    output = io.BytesIO()

    def read(name):
        t = headers.pop("model." + name)
        a, b = t["data_offsets"]
        if t["dtype"] != "F32":
            raise ValueError(name)
        return np.frombuffer(checkpoint, "<f4", (b - a) // 4, start + a).reshape(t["shape"])

    def affine(name, bias=False):
        output.write(read(name + ".weight").tobytes())
        if bias:
            output.write(read(name + ".bias").tobytes())

    def matrix(name, bias=False):
        w = read(name + ".weight")
        if w.ndim == 3:
            # Operate directly on interleaved windows of time-major audio.
            w = w.transpose(0, 2, 1).reshape(len(w), -1)
            if w.shape[1] == 127:
                w = np.pad(w, ((0, 0), (0, 1)))
        if name == "decoder.embed_tokens":
            w = w[:32000]  # no output IDs exist for the alignment padding
        scale = np.max(np.abs(w), axis=1).astype("<f4") / np.float32(127)
        scale[scale == 0] = 1
        output.write(scale.tobytes())
        output.write(read(name + ".bias").tobytes() if bias else bytes(len(w) * 4))
        output.write(np.rint(w / scale[:, None]).astype("int8").tobytes())

    matrix("encoder.conv1")
    affine("encoder.groupnorm", True)
    matrix("encoder.conv2", True)
    matrix("encoder.conv3", True)
    for side in ("encoder", "decoder"):
        if side == "decoder":
            matrix("decoder.embed_tokens")
        for layer in range(6):
            prefix = f"{side}.layers.{layer}."
            affine(prefix + "input_layernorm")
            for attention in ("self_attn", "encoder_attn"):
                for projection in "qkvo":
                    matrix(prefix + attention + "." + projection + "_proj")
                if attention == "self_attn":
                    affine(prefix + "post_attention_layernorm")
                if side == "encoder":
                    break
            if side == "decoder":
                affine(prefix + "final_layernorm")
            matrix(prefix + "mlp.fc1", True)
            matrix(prefix + "mlp.fc2", True)
        affine("encoder.layer_norm" if side == "encoder" else "decoder.norm")
    if headers:
        raise ValueError(f"Unconsumed tensors: {list(headers)}")
    return output.getvalue()


def pack(code, origin, output):
    name, revision, sha = SOURCES[code]
    root = f"https://huggingface.co/moonshine-ai/{name}/resolve/{revision}/"
    source = origin / code
    table = json.loads(obtain(root + "tokenizer.json", source / "tokenizer.json", VOCAB))["model"]["vocab"]
    if sorted(table.values()) != list(range(32000)):
        raise ValueError("Unexpected vocabulary")
    vocab = b"\0".join(s.replace("▁", " ").encode() for s in sorted(table, key=table.get))
    if code == "ko":
        license_text = obtain(root + "LICENSE.txt", source / "LICENSE.txt", KO_LICENSE)
        attribution = ("This Moonshine AI Model is licensed under the Moonshine AI Community License, "
                       "Copyright © Moonshine AI Ltd. All Rights Reserved")
    else:
        text = obtain("https://raw.githubusercontent.com/moonshine-ai/moonshine/main/LICENSE",
                      source / "LICENSE", MIT_SOURCE).decode().replace("\r\n", "\n")
        license_text = text[text.index("MIT License\n\nCopyright"):text.index("\nSECTION 2 ")].strip().encode() + b"\n"
        attribution = "Moonshine Tiny English. Copyright (c) 2025 Useful Sensors, Inc. (dba Moonshine AI)"
    notice = (f"{attribution}\n\nSource: https://huggingface.co/moonshine-ai/{name}/tree/{revision}\n"
              "Duxel changed these Moonshine AI Materials by quantizing the matrices to signed 8-bit rows, "
              "repacking convolution weights, removing unused padding IDs and packing the decoding vocabulary.\n").encode()
    weights = convert(obtain(root + "model.safetensors", source / "model.safetensors", sha))
    metadata = vocab + b"\0Notice.txt\n" + notice + b"\nLICENSE.txt\n" + license_text
    metadata += bytes(-len(metadata) % 4)
    blob = struct.pack("<4sIII", b"DMS1", 16 + len(metadata), len(vocab), len(weights)) + metadata + weights
    files = {"tiny.dat": blob, "Notice.txt": notice, "LICENSE.txt": license_text}
    target = output / code
    target.mkdir(parents=True, exist_ok=True)
    for file, data in files.items():
        (target / file).write_bytes(data)
        print(code, file, len(data), hashlib.sha256(data).hexdigest())


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("--origin", type=Path, required=True, help="Cache of pinned upstream files")
    cli.add_argument("--output", type=Path, required=True, help="Directory to serve as speech/v1/")
    cli.add_argument("--language", choices=tuple(SOURCES), action="append")
    args = cli.parse_args()
    if args.origin.resolve() == args.output.resolve():
        cli.error("Keep upstream weights outside the distribution")
    for language in args.language or SOURCES:
        pack(language, args.origin, args.output)
