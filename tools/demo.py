"""Makes the README's demo.gif from the website's pictures, which the app's own art code draws.

Run `bash tools/export-site.sh` first if the art has changed, then `python3 tools/demo.py`. Needs Pillow.
"""
import json
import re
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parent.parent
DOCS = ROOT / "docs"

PAPER, SKY, INK = (255, 248, 239), (236, 241, 247), (58, 42, 34)
TILE_W, TILE_H, GAP, ACROSS = 272, 214, 10, 5
FRAME_MS, SECONDS = 100, 7.2
WIDTH = 1140  # README pages show it narrower still, and a smaller file loads sooner.

# What each tile shows: caption, movement, pet.
TILES = [
    ("Stand", "stand", "orange-tabby"),
    ("Sit", "sit", "sadgorl-putol"),
    ("Walk", "walk", "shiba-inu"),
    ("Run", "run", "husky"),
    ("Click: smack", "pounce", "sadgorl-putol"),
    ("Scroll: roll", "roll", "orange-tabby"),
    ("Circles: dizzy", "dizzy", "beagle"),
    ("Lick", "lick", "black"),
    ("Scratch", "scratch", "golden-retriever"),
    ("Stretch", "stretch", "shih-tzu-chocoliver"),
    ("Play", "play", "pug"),
    ("Knock it over", "knock", "orange-white"),
    ("Drowsy", "lie", "siamese"),
    ("Sleep", "sleep", "calico"),
    ("Meow", "meow", "nyetnyet-liit"),
]


def moves():
    """Frame counts and timings, read from the list the exporter writes."""
    text = (DOCS / "pets.js").read_text(encoding="utf-8")
    found = re.findall(r"(\w+): \{ frames: (\d+), step: ([\d.]+), loop: (-?[\d.]+) \}", text)
    frame = json.loads(re.search(r"frame: (\[[^\]]*\])", text).group(1))
    columns = int(re.search(r"columns: (\d+)", text).group(1))
    return {name: (int(n), float(step), float(loop)) for name, n, step, loop in found}, frame, columns


def frame_at(t, count, step, loop):
    length = count * step
    if loop >= 0:  # Goes round: after the first pass, from the loop point.
        if t >= length:
            t = loop + (t - loop) % max(step, length - loop)
    else:  # Plays once, holds its last picture a moment, then starts again.
        t %= length + 0.9
    return min(count - 1, int(t / step))


def shared_palette(samples):
    """One palette for every frame, so colours do not flicker.

    Most of the 256 colours go to what covers the most. The rest are kept for what that gets wrong, such as
    the leaf, tongues and paw pads, which are too small to earn colours of their own.
    """
    w, h = samples[0].size
    sheet = Image.new("RGB", (w, h * len(samples)))
    for k, frame in enumerate(samples):
        sheet.paste(frame, (0, k * h))
    common = sheet.quantize(216, method=Image.Quantize.MEDIANCUT)
    close = sheet.quantize(palette=common, dither=Image.Dither.NONE).convert("RGB")
    error = ImageChops.difference(sheet, close).getdata()
    missed = [colour for colour, off in zip(sheet.getdata(), error) if max(off) > 20]
    rare = Image.new("RGB", (len(missed), 1))
    rare.putdata(missed)
    rare = rare.quantize(37, method=Image.Quantize.MEDIANCUT)
    palette = Image.new("P", (1, 1))
    palette.putpalette(common.getpalette()[: 216 * 3] + rare.getpalette()[: 37 * 3] + list(PAPER + SKY + INK))
    return palette


def main():
    timing, (w, h), columns = moves()
    try:
        font = ImageFont.truetype("/mnt/c/Windows/Fonts/segoeuib.ttf", 17)
    except OSError:
        font = ImageFont.truetype("DejaVuSans-Bold.ttf", 16)
    sheets = [Image.open(DOCS / "pets" / slug / f"{move}.webp").convert("RGBA") for _, move, slug in TILES]
    catnip = Image.open(DOCS / "img" / "catnip-32.png").convert("RGBA")

    rows = (len(TILES) + ACROSS - 1) // ACROSS
    size = (ACROSS * TILE_W + (ACROSS + 1) * GAP, rows * TILE_H + (rows + 1) * GAP)
    frames = []
    for number in range(round(SECONDS * 1000 / FRAME_MS)):
        t = number * FRAME_MS / 1000
        picture = Image.new("RGBA", size, PAPER + (255,))
        draw = ImageDraw.Draw(picture)
        for i, ((caption, move, _), sheet) in enumerate(zip(TILES, sheets)):
            x, y = GAP + i % ACROSS * (TILE_W + GAP), GAP + i // ACROSS * (TILE_H + GAP)
            draw.rounded_rectangle((x, y, x + TILE_W - 1, y + TILE_H - 1), 22, fill=SKY)
            draw.text((x + 14, y + 8), caption, font=font, fill=INK)
            index = frame_at(t, *timing[move])
            left, top = index % columns * w, index // columns * h
            at = (x + (TILE_W - w) // 2, y + TILE_H - h - 8)
            picture.alpha_composite(sheet.crop((left, top, left + w, top + h)), at)
            if move == "pounce":  # The pointer being smacked.
                picture.alpha_composite(catnip, (at[0] + 181, at[1] + 136))
        frames.append(picture.convert("RGB"))

    size = (WIDTH, round(size[1] * WIDTH / size[0]))
    frames = [f.resize(size, Image.Resampling.LANCZOS) for f in frames]

    palette = shared_palette([frames[k * len(frames) // 8] for k in range(8)])
    frames = [f.quantize(palette=palette, dither=Image.Dither.NONE) for f in frames]
    # The two backgrounds cover the most, so give them their exact colours.
    colours = frames[0].getpalette()
    for spot, colour in (((2, 2), PAPER), ((120, 30), SKY)):
        index = frames[0].getpixel(spot)
        colours[index * 3 : index * 3 + 3] = colour
    for f in frames:
        f.putpalette(colours)
    out = ROOT / "demo.gif"
    frames[0].save(out, save_all=True, append_images=frames[1:], duration=FRAME_MS, loop=0, optimize=True, disposal=1)
    print(f"{out.name}: {size[0]}x{size[1]}, {len(frames)} frames, {out.stat().st_size / 1e6:.1f} MB")


if __name__ == "__main__":
    main()
