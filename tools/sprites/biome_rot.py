"""Rot Gardens, the first Crawl Chaos biome: its props and spore effects, drawn at game scale.

The props come from tools/concepts/rot_scene.py (the designed rooms' own painters: small 3D shapes shaded in Crawl's
muted ramps) and are baked to sheets, each prop its own sheet with its feet at the bottom centre of the cell. Glowing
parts are baked into the colours. The floor itself (paths, beds, moss, the glow on the ground) is painted in the game
by src/CrawlFurther/Chaos/RotScene.cs.

    python3 tools/sprites/biome_rot.py          -> art/out_biomes/BiomeRot*.png + .json, and a board in build/
"""
import json
import math
import os
import random
import sys

from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, os.path.join(HERE, "..", "concepts"))
import paint as P  # noqa: E402

OUT = os.path.join(ROOT, "art", "out_biomes")

# spores: a sickly yellow-green, apart from the floor's greens so the hazard reads
SPORE = (176, 178, 96)
SPORE_LIGHT = (220, 216, 140)
SPORE_DARK = (104, 104, 58)


def bake(im, em, k=0.85):
    """Glow baked into the colours: emissive pixels pull the sprite toward their colour."""
    if em is None:
        return im
    im = im.copy()
    a, e = im.load(), em.load()
    for y in range(im.size[1]):
        for x in range(im.size[0]):
            g = e[x, y]
            if g[3] == 0:
                continue
            t = k * g[3] / 255
            p = a[x, y]
            if p[3] == 0:
                a[x, y] = g[:3] + (int(g[3] * 0.8),)
            else:
                a[x, y] = tuple(int(p[i] + (g[i] - p[i]) * t) for i in range(3)) + (p[3],)
    return im


def cell_sheet(name, frames, anims, pad=1, feet=True):
    """Frames of one size class into a sheet: cells as big as the largest frame plus padding, each frame placed with
    its bottom centre on the cell's bottom centre (feet) or centred."""
    cw = max(f.size[0] for f in frames) + pad * 2
    ch = max(f.size[1] for f in frames) + pad * 2
    cw += cw % 2
    cols = min(len(frames), 8)
    rows = (len(frames) + cols - 1) // cols
    sheet = Image.new("RGBA", (cw * cols, ch * rows), (0, 0, 0, 0))
    for i, f in enumerate(frames):
        cx, cy = (i % cols) * cw, (i // cols) * ch
        x = cx + (cw - f.size[0]) // 2
        y = cy + (ch - f.size[1] - pad) if feet else cy + (ch - f.size[1]) // 2
        sheet.alpha_composite(f, (x, y))
    os.makedirs(OUT, exist_ok=True)
    sheet.save(os.path.join(OUT, name + ".png"))
    with open(os.path.join(OUT, name + ".json"), "w") as fh:
        json.dump({"cellW": cw, "cellH": ch, "cols": cols, "anims": anims}, fh)
    return sheet, (cw, ch)


def still(name, im, extra=None):
    anims = [{"name": "Idle", "frames": [0], "durations": [1.0]}]
    frames = [im]
    if extra:
        for an, fr, du in extra:
            anims.append({"name": an, "frames": list(range(len(frames), len(frames) + len(fr))), "durations": du})
            frames += fr
    return cell_sheet(name, frames, anims)


def squash(im, k):
    """A hit wobble frame: squashed down and out from the feet."""
    w, h = im.size
    nw, nh = max(1, int(round(w * (1 + k * 0.5)))), max(1, int(round(h * (1 - k))))
    return im.resize((nw, nh), Image.NEAREST)


# ------------------------------------------------------------------ props
# The fourth design (2026-12-19): the props are the ones tools/concepts/rot_scene.py plants in its designed rooms, made
# by the same functions, so the game shows what the preview shows. Each is a family of sheets the room plan picks from:
#   BiomeRotCaps<colour><size><n>  cap clusters for the beds (colour M mauve, O ochre; size S, M, L, X)
#   BiomeRotGiant<colour><n>       caps as tall as the wall, at its foot
#   BiomeRotGlow<n>                glowing clumps that light the bed round them (a slow pulse)
#   BiomeRotPuff<n>                puffballs, which burst into spores at a hit
CAP_SIZES = {"S": (7, 3), "M": (10, 3), "L": (16, 5), "X": (21, 5)}
COLOURS = {"M": "mauve", "O": "ochre"}


def props():
    import rot_scene as S
    made = {}
    for ck, colour in COLOURS.items():
        for sk, (size, n) in CAP_SIZES.items():
            for v in ((1,) if sk == "X" else (1, 2)):
                name = "BiomeRotCaps%s%s%d" % (ck, sk, v)
                made[name] = still(name, S.cap_cluster(size * 131 + v * 17 + ord(ck), colour, size, n))
        for v in (1, 2):
            name = "BiomeRotGiant%s%d" % (ck, v)
            made[name] = still(name, S.giant_cap(900 + v * 37 + ord(ck), colour))
    for v in (1, 2, 3):
        name = "BiomeRotGlow%d" % v
        im, em = S.glow_caps(400 + v * 23)
        bb = im.getbbox()
        frames = [bake(im, em, k).crop(bb) for k in (0.55, 0.72, 0.9, 0.72)]
        made[name] = cell_sheet(name, frames, [{"name": "Idle", "frames": [0, 1, 2, 3], "durations": [0.45, 0.35, 0.5, 0.35]}])
    for v, r in ((1, 3.4), (2, 4.0), (3, 4.6)):
        name = "BiomeRotPuff%d" % v
        im = S.puffball(600 + v * 11, r)
        made[name] = still(name, im, extra=[("Hit", [squash(im, 0.18), squash(im, 0.08)], [0.05, 0.06])])
    return made


# ------------------------------------------------------------------ spores
BAYER = [[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]


def blob(w, h, parts, rnd, colour, alpha, speck, specks):
    """A cloud of spores, drawn like the game's own smoke: round puffs lit from the top left (three tones), their
    thin outer parts stippled away with an ordered dither instead of a hard edge, and spore specks drifting in it."""
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    px = im.load()
    for y in range(h):
        for x in range(w):
            best, lit = 0.0, 0.0
            for (cx, cy, r) in parts:
                dx, dy = (x + 0.5 - cx) / r, (y + 0.5 - cy) / (r * 0.75)
                d = math.hypot(dx, dy)
                if 1 - d > best:
                    best, lit = 1 - d, -dx * 0.6 - dy * 0.8      # toward the top left
            if best <= 0:
                continue
            th = BAYER[y % 4][x % 4] / 16.0
            if best < 0.35 and best / 0.35 < th:                  # the thin rim, stippled
                continue
            tone = SPORE_DARK if lit < -0.25 else SPORE_LIGHT if lit > 0.45 and best > 0.35 else colour
            a = alpha if best > 0.35 else int(alpha * 0.7)
            px[x, y] = tone + (a,)
    for _ in range(specks):
        x, y = rnd.randrange(w), rnd.randrange(h)
        if px[x, y][3] > 0:
            px[x, y] = speck + (min(255, alpha + 60),)
    return im


def spores():
    rnd = random.Random(5)
    # the burst: a puff thrown out from the cap, swelling then thinning
    frames = []
    for i, s in enumerate((0.35, 0.6, 0.85, 1.0, 1.08, 1.12, 1.15)):
        w, h = 44, 32
        parts = [(w / 2 + rnd.uniform(-3, 3) * s, h * 0.62 - s * 4 + rnd.uniform(-1, 1), 9 * s + rnd.uniform(-1, 1)) for _ in range(5)]
        parts += [(w / 2 + math.cos(a) * 11 * s, h * 0.62 + math.sin(a) * 6 * s, 6 * s) for a in (0.3, 2.0, 3.6, 5.2)]
        alpha = int(200 * (1.0 if i < 4 else 0.75 - (i - 4) * 0.18))
        frames.append(blob(w, h, parts, rnd, SPORE, alpha, SPORE_LIGHT, 18 + i * 3))
    cell_sheet("BiomeRotBurst", frames, [{"name": "Burst", "frames": list(range(7)),
                                           "durations": [0.04, 0.05, 0.06, 0.08, 0.1, 0.12, 0.14]}], feet=False)
    # the lingering cloud a burst leaves: four slow frames that loop
    frames = []
    base = [(20 + rnd.uniform(-6, 6), 12 + rnd.uniform(-2, 2), rnd.uniform(6, 9)) for _ in range(6)]
    for i in range(4):
        parts = [(x + math.sin(i * 1.57 + k) * 1.2, y + math.cos(i * 1.57 + k) * 0.6, r) for k, (x, y, r) in enumerate(base)]
        frames.append(blob(40, 24, parts, rnd, SPORE, 120, SPORE_LIGHT, 14))
    cell_sheet("BiomeRotCloud", frames, [{"name": "Loop", "frames": [0, 1, 2, 3], "durations": [0.18] * 4}], feet=False)
    # the drift: a long low bank of spores that crosses the room
    frames = []
    base = [(10 + k * 7 + rnd.uniform(-2, 2), 14 + rnd.uniform(-3, 3), rnd.uniform(6, 10)) for k in range(6)]
    for i in range(6):
        parts = [(x + math.sin(i * 1.05 + k * 1.3) * 1.5, y + math.cos(i * 1.05 + k) * 0.8, r) for k, (x, y, r) in enumerate(base)]
        frames.append(blob(58, 28, parts, rnd, SPORE, 105, SPORE_LIGHT, 22))
    cell_sheet("BiomeRotDrift", frames, [{"name": "Loop", "frames": list(range(6)), "durations": [0.16] * 6}], feet=False)


def board(made):
    """Everything on one dark board, for looking at (not shipped)."""
    names = sorted(f for f in os.listdir(OUT) if f.endswith(".png"))
    ims = [Image.open(os.path.join(OUT, f)) for f in names]
    W = 8 + sum(i.size[0] + 8 for i in ims[:10])
    rows, x, y, rowh = [], 8, 8, 0
    out = Image.new("RGBA", (420, 260), (40, 36, 44, 255))
    for im in ims:
        if x + im.size[0] > 412:
            x, y = 8, y + rowh + 8
            rowh = 0
        out.alpha_composite(im, (x, y))
        x += im.size[0] + 8
        rowh = max(rowh, im.size[1])
    out = out.crop((0, 0, 420, min(260, y + rowh + 8)))
    os.makedirs(os.path.join(ROOT, "build"), exist_ok=True)
    out.resize((out.size[0] * 3, out.size[1] * 3), Image.NEAREST).save(os.path.join(ROOT, "build", "biome_rot_board.png"))


if __name__ == "__main__":
    made = props()
    spores()
    board(made)
    print("wrote", len([f for f in os.listdir(OUT) if f.endswith(".png")]), "sheets to", OUT)
