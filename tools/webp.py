"""Turns the exported PNGs into the smaller WebP files the website loads, several at a time."""
import io
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

from PIL import Image


def convert(job):
    png, out = job
    out.parent.mkdir(parents=True, exist_ok=True)
    image = Image.open(png).convert("RGBA")
    # Icons and window pictures stay PNG: they are small, and the pointer needs it.
    if "img" in out.parts:
        image.save(out, optimize=True)
        return
    # Flat colours are far smaller lossless, shaggy coats far smaller lossy: keep whichever wins.
    choices = []
    for options in ({"lossless": True}, {"quality": 75, "alpha_quality": 70}):
        buffer = io.BytesIO()
        image.save(buffer, "WEBP", method=4, **options)
        choices.append(buffer.getvalue())
    out.with_suffix(".webp").write_bytes(min(choices, key=len))


if __name__ == "__main__":
    source, target = Path(sys.argv[1]), Path(sys.argv[2])
    jobs = [(png, target / png.relative_to(source)) for png in sorted(source.rglob("*.png"))]
    with ProcessPoolExecutor() as pool:
        list(pool.map(convert, jobs, chunksize=4))
