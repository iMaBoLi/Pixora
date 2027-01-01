"""Regenerates the app icon: uv run --with resvg-py --with pillow tools/make_icon.py"""
import io
import pathlib

import resvg_py
from PIL import Image

root = pathlib.Path(__file__).resolve().parent.parent
svg = (root / "assets" / "icon.svg").read_text(encoding="utf-8")
png = bytes(resvg_py.svg_to_bytes(svg_string=svg, width=1024, height=1024))
image = Image.open(io.BytesIO(png)).convert("RGBA")

image.resize((512, 512), Image.LANCZOS).save(root / "assets" / "icon.png")
sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]
image.resize((256, 256), Image.LANCZOS).save(
    root / "src" / "Pixora" / "Assets" / "pixora.ico", sizes=[(s, s) for s in sizes])
