"""Rot Gardens as one designed scene, fourth pass (2026-12-19, after the owner called the third "a little...
lackluster").

The place: an old underground kitchen garden the dungeon swallowed. Paved paths cross it; between them the ground has
gone back to dark soil and moss; raised beds edged in cobbles hold fungus where the vegetables were; giant caps have
grown up against the walls like trees; roots come down the wall and run into the beds; pale threads of mycelium join
the beds under the soil; the only light is the glowing caps, and it pools on the ground round them.

What the third pass lacked, and what this one adds:
  - structure: paths you can read at a glance (the way the Mines have tracks and the Crypt has rugs), soil and moss
    between them, so the room has a shape instead of one even field of flagstones;
  - something big: giant caps against the back wall, taller than the hero, as the room's landmarks;
  - light: each glowing clump lights the ground round it (painted into the floor, plus the game's own light sprite
    over it), and the room's edges sit in shade, so the beds read as lit islands;
  - a wall that belongs: moss hanging from its top, roots and bracket fungus on it, damp at its foot.

Everything here is drawn the way the mod will draw it in the game (the floor painter is ported to C# in
src/CrawlFurther/Chaos/RotFloor.cs; the props are the sheets tools/sprites/biome_rot.py makes), and the light is the
game's own: no darkness layer the game doesn't have.

Concept tool: nothing it makes ships. Needs the dump (build/dump/all).
    python3 tools/concepts/rot_scene.py  -> build/rot_scene/*.png
"""
import math
import os
import random
import sys

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ingame as G  # noqa: E402
import paint as P  # noqa: E402
from paint import Mat, Sculpt  # noqa: E402

OUT = os.path.join(G.ROOT, "build", "rot_scene")

# ------------------------------------------------------------------ the palette: every colour in the room
PAL = {
    "soil": [(34, 30, 28), (44, 38, 33), (55, 47, 39), (66, 57, 46)],
    "path": [(78, 75, 66), (94, 90, 78), (110, 105, 90), (126, 120, 102), (142, 135, 114)],
    "kerb": [(60, 57, 50), (88, 84, 72), (120, 114, 97), (146, 139, 117)],
    "loam": [(40, 32, 29), (52, 41, 35), (64, 51, 42), (78, 62, 49)],
    "cobble": [(72, 70, 61), (98, 95, 80), (122, 117, 98), (142, 136, 113)],
    "moss": [(50, 58, 40), (64, 74, 47), (80, 91, 56), (98, 108, 66)],
    "root": [(46, 36, 33), (68, 53, 43), (92, 73, 56)],
    "thread": [(118, 116, 104), (150, 148, 132)],
    "wall": [(30, 29, 28), (45, 44, 40), (60, 58, 50), (76, 73, 61), (92, 88, 73)],
    "mauve": [(66, 48, 58), (92, 66, 76), (118, 88, 96), (144, 112, 114), (168, 136, 132)],
    "ochre": [(80, 60, 42), (108, 83, 54), (136, 106, 68), (160, 128, 84), (180, 150, 104)],
    "stem": [(80, 72, 66), (106, 98, 86), (132, 124, 108), (156, 148, 128)],
    # puffballs share the spores' sickly yellow-green: the thing that bursts looks like what it holds
    "puff": [(88, 86, 52), (114, 112, 66), (142, 140, 84), (168, 164, 102)],
    "glow": [(86, 128, 110), (122, 178, 148), (168, 220, 184), (210, 244, 212)],
}
GLOW_LIGHT = (120, 226, 186)


def mat(name, **kw):
    kw.setdefault("dither", 0.35)
    kw.setdefault("ambient", 0.3)
    kw.setdefault("diffuse", 0.8)
    return Mat(tones=PAL[name], **kw)


# ------------------------------------------------------------------ small, portable field helpers (the C# port does the same)
def hash01(ix, iy, seed):
    h = (ix * 374761393 + iy * 668265263 + seed * 2147483647) & 0xFFFFFFFF
    h = ((h ^ (h >> 13)) * 1274126177) & 0xFFFFFFFF
    return ((h ^ (h >> 16)) & 0xFFFF) / 65535.0


def vnoise(W, H, scale, seed):
    """Value noise on a lattice of `scale` pixels, smoothstepped: an H x W array in 0..1."""
    xs, ys = np.arange(W) / scale, np.arange(H) / scale
    ix, iy = np.floor(xs).astype(int), np.floor(ys).astype(int)
    tx, ty = xs - ix, ys - iy
    tx, ty = tx * tx * (3 - 2 * tx), ty * ty * (3 - 2 * ty)
    gw, gh = ix.max() + 2, iy.max() + 2
    lat = np.array([[hash01(x, y, seed) for x in range(gw)] for y in range(gh)])
    a = lat[iy][:, ix]
    b = lat[iy][:, ix + 1]
    c = lat[iy + 1][:, ix]
    d = lat[iy + 1][:, ix + 1]
    top = a + (b - a) * tx[None, :]
    bot = c + (d - c) * tx[None, :]
    return top + (bot - top) * ty[:, None]


def fbm(W, H, scale, seed, oct=3):
    out = np.zeros((H, W))
    amp, tot = 1.0, 0.0
    for o in range(oct):
        out += vnoise(W, H, max(1.0, scale / (2 ** o)), seed + o * 101) * amp
        tot += amp
        amp *= 0.5
    return out / tot


def chamfer(mask):
    """Distance (3-4 chamfer, in pixels) from each pixel to the nearest pixel NOT in mask."""
    H, W = mask.shape
    INF = 10 ** 6
    d = np.where(mask, INF, 0).astype(np.int64)
    for y in range(H):
        for x in range(W):
            if d[y, x] == 0:
                continue
            v = d[y, x]
            if x > 0: v = min(v, d[y, x - 1] + 3)
            if y > 0:
                v = min(v, d[y - 1, x] + 3)
                if x > 0: v = min(v, d[y - 1, x - 1] + 4)
                if x < W - 1: v = min(v, d[y - 1, x + 1] + 4)
            d[y, x] = v
    for y in range(H - 1, -1, -1):
        for x in range(W - 1, -1, -1):
            v = d[y, x]
            if x < W - 1: v = min(v, d[y, x + 1] + 3)
            if y < H - 1:
                v = min(v, d[y + 1, x] + 3)
                if x < W - 1: v = min(v, d[y + 1, x + 1] + 4)
                if x > 0: v = min(v, d[y + 1, x - 1] + 4)
            d[y, x] = v
    return d / 3.0


def ramp_pick(ramp, v):
    k = np.clip(np.round(v * (len(ramp) - 1)), 0, len(ramp) - 1).astype(int)
    return np.array(ramp, float)[k]


# ------------------------------------------------------------------ the plan: where paths, beds, giants and lights go
class Plan:
    pass


def make_plan(m, seed, doors=()):
    """Everything placed, in picture coordinates (x right, y down from the back wall). `doors`: (x, y) of each door
    on the floor's edge, if known (the game knows; the preview doesn't, so it gets a cross)."""
    H, W = m.shape
    rnd = random.Random(seed)
    big = W > 260
    p = Plan()
    p.W, p.H, p.big, p.seed = W, H, big, seed
    ys = np.where(m.any(axis=1))[0]
    xs = np.where(m.any(axis=0))[0]
    top, bot, left, right = ys.min(), ys.max(), xs.min(), xs.max()
    p.top, p.bot, p.left, p.right = top, bot, left, right
    # paths: one across the room, one from the back wall's foot to the front; big rooms ring a middle bed
    ymid = top + (bot - top) * (0.58 if big else 0.6)
    xmid = left + (right - left) * 0.5 + rnd.uniform(-6, 6)
    p.hw = 10 if big else 8.5
    p.segs = [((left - 4, ymid), (right + 4, ymid)), ((xmid, top - 4), (xmid, bot + 4))]
    for (dx, dy) in doors:
        p.segs.append(((dx, dy), (xmid, ymid)))
    p.ring = None
    if big and (bot - top) > 110:
        p.ring = (xmid, ymid, 46, 24)
    # beds: in the soil between the paths
    p.beds = []
    def bed(cx, cy, rx, ry, kind):
        p.beds.append((cx, cy, rx, ry, kind))
    back = top + 13
    bed(left + (right - left) * 0.2 + rnd.uniform(-5, 5), back + rnd.uniform(0, 2), rnd.uniform(20, 26), rnd.uniform(8.5, 10), "back")
    bed(left + (right - left) * 0.8 + rnd.uniform(-5, 5), back + rnd.uniform(0, 2), rnd.uniform(20, 26), rnd.uniform(8.5, 10), "back")
    fronty = bot - 15
    if big:
        bed(left + (right - left) * 0.37, back - 1, rnd.uniform(13, 16), 7, "back")
        bed(left + (right - left) * 0.63, back - 1, rnd.uniform(13, 16), 7, "back")
        bed(left + (right - left) * 0.16, fronty, rnd.uniform(18, 22), rnd.uniform(8, 9), "front")
        bed(left + (right - left) * 0.84, fronty, rnd.uniform(18, 22), rnd.uniform(8, 9), "front")
        if p.ring:
            bed(xmid, ymid, 24, 11, "centre")
    else:
        side = rnd.choice([0.16, 0.84])
        bed(left + (right - left) * side, fronty, rnd.uniform(17, 21), rnd.uniform(7.5, 9), "front")
    # giant caps: against the back wall, in the corners the beds leave
    p.giants = []
    corners = [left + (right - left) * 0.08, right - (right - left) * 0.08]
    for i, gx in enumerate(corners):
        if not big and rnd.random() < 0.5 and i == 1 and len(p.giants) == 1:
            continue
        p.giants.append((gx + rnd.uniform(-3, 3), top + 7 + rnd.uniform(0, 3), rnd.choice(["mauve", "ochre"])))
    if big:
        p.giants.append((xmid + rnd.choice([-1, 1]) * rnd.uniform(28, 40), top + 6, rnd.choice(["mauve", "ochre"])))
    # what grows in each bed, and the glowing clumps that light it
    p.plants, p.glows = [], []
    plans = ["tall", "puffs", "low"]
    last = None
    colours = ["mauve", "ochre"]
    for i, (bx, by, RX, RY, kind) in enumerate(p.beds):
        plan = "centre" if kind == "centre" else rnd.choice([q for q in plans if q != last])
        last = plan
        c1, c2 = colours[i % 2], colours[(i + 1) % 2]
        side = rnd.choice([-1, 1])
        k = 1.0 if kind != "front" else 0.8
        if plan in ("tall", "centre"):
            p.plants.append(("caps", bx + rnd.uniform(-RX, RX) * 0.15, by - RY * 0.25, c1, int((22 if plan == "centre" else rnd.randint(14, 18)) * k), 5))
            p.plants.append(("caps", bx - side * RX * 0.45, by + RY * 0.05, c2, rnd.randint(6, 8), rnd.randint(2, 3)))
            p.plants.append(("puff", bx + side * RX * 0.2, by + RY * 0.45, rnd.uniform(3.4, 4.2)))
        elif plan == "puffs":
            p.plants.append(("caps", bx - side * RX * 0.35, by - RY * 0.3, c1, int(rnd.randint(9, 11) * k), 3))
            for j in range(3 if kind == "back" else 2):
                p.plants.append(("puff", bx + side * RX * (0.05 + 0.25 * j) + rnd.uniform(-2, 2), by + RY * rnd.uniform(-0.2, 0.4), rnd.uniform(3.0, 4.6)))
        else:
            for j in range(3 if kind == "back" else 2):
                p.plants.append(("caps", bx + (j - 1) * RX * 0.5 + rnd.uniform(-3, 3), by + RY * rnd.uniform(-0.35, 0.2), colours[(i + j) % 2], rnd.randint(7, 10), rnd.randint(2, 4)))
        for sd in ((side, -side) if kind == "centre" else (side,)):
            gx, gy = bx + sd * RX * 0.66, by + rnd.uniform(-RY * 0.2, RY * 0.2)
            p.plants.append(("glow", gx, gy))
            p.glows.append((gx, gy))
    return p


# ------------------------------------------------------------------ the floor
def paint_floor(m, p):
    """The floor picture from its shape (mask) and the plan: soil and moss, paved paths with a kerb, beds of loam
    with cobble rims, mycelium threads, roots from the back wall, the glow's light, shade at the edges."""
    H, W = m.shape
    seed = p.seed
    yy, xx = np.mgrid[0:H, 0:W].astype(float)
    # ---- ground: dark soil, moss patches
    n1 = fbm(W, H, 18, seed + 1)
    n2 = fbm(W, H, 5, seed + 2, 2)
    soil = 0.35 + (n1 - 0.5) * 0.5 + (n2 - 0.5) * 0.45
    col = ramp_pick(PAL["soil"], np.clip(soil, 0, 1))
    mossy = (n1 + (n2 - 0.5) * 0.6) > 0.62
    mv = np.clip(0.18 + (n2 - 0.5) * 1.0 + (fbm(W, H, 2.5, seed + 3, 1) - 0.5) * 0.6, 0, 1)
    col[mossy] = ramp_pick(PAL["moss"], mv[mossy])
    litter = (vnoise(W, H, 1.0, seed + 4) > 0.94) & ~mossy
    col[litter] = ramp_pick(PAL["root"], np.full(litter.sum(), 0.6))
    # ---- paths: distance to the path skeleton, with a ragged edge
    dpath = np.full((H, W), 1e9)
    for (a, b) in p.segs:
        ax, ay = a; bx, by = b
        vx, vy = bx - ax, by - ay
        L2 = vx * vx + vy * vy or 1
        t = np.clip(((xx - ax) * vx + (yy - ay) * vy) / L2, 0, 1)
        d = np.hypot(xx - (ax + t * vx), (yy - (ay + t * vy)) * 1.4)
        dpath = np.minimum(dpath, d)
    if p.ring:
        cx, cy, rx, ry = p.ring
        e = np.hypot((xx - cx) / rx, (yy - cy) / ry)
        dpath = np.minimum(dpath, np.where(e < 1, 0, (e - 1) * (rx + ry) * 0.45))   # a paved plaza
    edge = (vnoise(W, H, 4, seed + 5) - 0.5) * 4.0
    path = (dpath < p.hw + edge) & m
    # flagstones: jittered rows (wider than deep), nearest and second-nearest seed per pixel
    rnd = random.Random(seed + 6)
    cw, ch = 12.0, 7.5
    seeds = {}
    for gy in range(-1, int(H / ch) + 2):
        for gx in range(-1, int(W / cw) + 2):
            off = (gy % 2) * cw / 2
            seeds[(gx, gy)] = (gx * cw + off + rnd.uniform(-3.5, 3.5), gy * ch + rnd.uniform(-2, 2), rnd.gauss(0, 1))
    d1 = np.full((H, W), 1e9); d2 = np.full((H, W), 1e9); tone = np.zeros((H, W))
    for (gx, gy), (sx, sy, st) in seeds.items():
        x0, x1 = int(max(0, sx - cw * 2)), int(min(W, sx + cw * 2 + 1))
        y0, y1 = int(max(0, sy - ch * 2)), int(min(H, sy + ch * 2 + 1))
        if x0 >= x1 or y0 >= y1:
            continue
        d = np.hypot(xx[y0:y1, x0:x1] + 0.5 - sx, (yy[y0:y1, x0:x1] + 0.5 - sy) * 1.5)
        a1, a2, at = d1[y0:y1, x0:x1], d2[y0:y1, x0:x1], tone[y0:y1, x0:x1]
        closer = d < a1
        a2[:] = np.where(closer, a1, np.minimum(a2, d))
        at[:] = np.where(closer, st, at)
        a1[:] = np.where(closer, d, a1)
    joint = (d2 - d1) < 1.05
    worn = vnoise(W, H, 6, seed + 7) > 0.15
    joint &= worn
    mott = fbm(W, H, 4, seed + 8, 2)
    v = 0.52 + tone * 0.11 + (mott - 0.5) * 0.25
    v = v + np.where(np.roll(joint, 1, 0), 0.08, 0)          # the edge below a joint catches the light
    pc = ramp_pick(PAL["path"], np.clip(v, 0, 1))
    pc[joint] = np.array(PAL["path"][0], float) * 0.82
    col[path] = pc[path]
    # the kerb: a line of edging stones round the path, lit on top, a dark face toward the soil below it
    dp = chamfer(path)          # distance inside the path to its edge
    kerb = path & (dp <= 1.5)
    kv = np.where(((xx.astype(int) // 3 + yy.astype(int) // 2) % 2) == 0, 0.7, 0.55)
    col[kerb] = ramp_pick(PAL["kerb"], kv[kerb])
    below = np.zeros_like(path); below[1:, :] = path[:-1, :] & ~path[1:, :]
    col[below & m] = np.array(PAL["kerb"][0], float)
    # moss creeping in from the soil onto the path's edge stones and joints
    creep = path & (dp < 4) & (vnoise(W, H, 2, seed + 9) > 0.62)
    col[creep] = ramp_pick(PAL["moss"], np.full(creep.sum(), 0.45))
    # ---- beds
    bedm = np.zeros((H, W), bool)
    for (bx, by, RX, RY, kind) in p.beds:
        e = ((xx + 0.5 - bx) / RX) ** 2 + ((yy + 0.5 - by) / RY) ** 2 + (vnoise(W, H, 3, seed + int(bx)) - 0.5) * 0.25
        bedm |= (e < 1) & m
    clod = vnoise(W, H, 1.3, seed + 10)
    clv = 0.45 + (clod - 0.5) * 0.7 + (clod - np.roll(np.roll(clod, 1, 0), 1, 1)) * 0.6
    col[bedm] = ramp_pick(PAL["loam"], np.clip(clv[bedm], 0, 1))
    ring = np.zeros_like(bedm)
    for k in range(2):
        g = ring | bedm
        grown = g.copy()
        grown[1:, :] |= g[:-1, :]; grown[:-1, :] |= g[1:, :]; grown[:, 1:] |= g[:, :-1]; grown[:, :-1] |= g[:, 1:]
        ring = grown & ~bedm & m
    inner = np.zeros_like(ring)
    inner[1:, :] |= bedm[:-1, :]; inner[:-1, :] |= bedm[1:, :]; inner[:, 1:] |= bedm[:, :-1]; inner[:, :-1] |= bedm[:, 1:]
    inner &= ring
    cv = np.where(inner, 0.8, 0.5) + np.where(((xx.astype(int) + yy.astype(int) // 2 * 2) // 3) % 2 == 0, 0.08, -0.06)
    col[ring] = ramp_pick(PAL["cobble"], np.clip(cv[ring], 0, 1))
    gap = ring & (((xx.astype(int) + (yy.astype(int) // 2) * 2) % 4) == 0) & (vnoise(W, H, 1, seed + 11) < 0.6)
    col[gap] = np.array(PAL["cobble"][0], float)
    face = np.zeros_like(ring); face[1:, :] = ring[:-1, :] & ~ring[1:, :] & ~bedm[1:, :]
    col[face & m] = np.array(PAL["soil"][0], float)
    # ---- mycelium: pale threads wandering through the soil from bed to bed
    rnd = random.Random(seed + 12)
    for (bx, by, RX, RY, kind) in p.beds:
        for t in range(2):
            x, y = bx + rnd.uniform(-RX, RX) * 0.8, by + RY * rnd.choice([-1, 1])
            a = rnd.uniform(0, math.pi * 2)
            for s in range(rnd.randint(18, 36)):
                a += rnd.uniform(-0.5, 0.5)
                x += math.cos(a); y += math.sin(a) * 0.6
                xi, yi = int(x), int(y)
                if 0 <= xi < W and 0 <= yi < H and m[yi, xi] and not path[yi, xi] and not bedm[yi, xi] and not ring[yi, xi]:
                    col[yi, xi] = col[yi, xi] * 0.5 + np.array(PAL["thread"][s % 2], float) * 0.5
    # ---- roots from the back wall into the back beds
    for (bx, by, RX, RY, kind) in p.beds:
        if kind != "back":
            continue
        for r in range(rnd.randint(2, 3)):
            x, y = bx + rnd.uniform(-RX, RX) * 0.8, float(p.top)
            dx = rnd.uniform(-0.4, 0.4)
            for s in range(int(by - p.top + 2)):
                xi, yi = int(round(x)), int(round(y))
                if 0 <= xi < W and 0 <= yi < H and m[yi, xi] and not bedm[yi, xi]:
                    col[yi, xi] = PAL["root"][1]
                    if yi - 1 >= 0 and not bedm[yi - 1, xi]: col[yi - 1, xi] = PAL["root"][2]
                    if yi + 1 < H and not bedm[yi + 1, xi]: col[yi + 1, xi] = PAL["root"][0]
                y += 0.8
                x += dx + rnd.uniform(-0.5, 0.5)
    # ---- the glow's light on the ground, and spore dust round it
    for (gx, gy) in p.glows:
        d = np.hypot(xx - gx, (yy - gy) * 1.6)
        k = np.clip(1 - d / 34.0, 0, 1) ** 1.6 * 0.42
        col = col + (np.array(GLOW_LIGHT, float)[None, None, :] - col) * k[..., None] * 0.55
        speck = (d < 22) & (vnoise(W, H, 1, seed + int(gx * 7)) > 0.965) & m
        col[speck] = col[speck] * 0.4 + np.array(PAL["glow"][2], float) * 0.6
    # ---- shade: the floor darkens toward its edges, most under the back wall
    de = chamfer(m)
    shade = np.clip(1 - de / 12.0, 0, 1) ** 1.5 * 0.35 + np.clip(1 - (yy - p.top) / 22.0, 0, 1) ** 1.4 * 0.3
    col = col * (1 - shade[..., None])
    out = np.zeros((H, W, 4), np.uint8)
    out[..., :3] = np.clip(col, 0, 255).astype(np.uint8)
    out[..., 3] = np.where(m, 255, 0)
    return Image.fromarray(out, "RGBA"), path | bedm | ring


# ------------------------------------------------------------------ the wall
def wall_fn(top_y, seed):
    """Moss hanging from the wall's top edge in ragged drips, moss and damp at its foot, a few glowing specks.
    (In the game this runs on each wall frame, by its own rows.)"""
    def fn(x, y, c, span):
        b, t = span
        fromtop = t - y
        frombot = y - b
        r = hash01(int(x), 0, seed)
        drip = 3 + int(r * 7) if (int(x) % 5) else 2 + int(r * 3)
        h = hash01(int(x), int(y), seed + 1)
        if fromtop < drip:
            k = 3 if fromtop < 2 else 2 if fromtop < drip - 1 else 1
            if fromtop == drip - 1 and h < 0.5:
                return None
            return PAL["moss"][k]
        if frombot < 3 + int(hash01(int(x) // 3, 1, seed) * 4):
            return PAL["moss"][1 if h < 0.6 else 0]
        if h > 0.996:
            return PAL["glow"][2]
        return None
    return fn


def wall_recolour():
    W_ = PAL["wall"]
    stops = [(0.0, W_[1]), (0.1, W_[2]), (0.22, W_[3]), (0.36, W_[4]), (0.55, (98, 94, 78)), (0.8, (114, 108, 90))]
    return G.remap(G.gradient_map(stops))


# ------------------------------------------------------------------ props (the same art tools/sprites/biome_rot.py ships)
def tufted(im, seed, spread):
    rnd = random.Random(seed * 13 + 1)
    W = max(im.width, int(spread * 2) + 4)
    out = Image.new("RGBA", (W, im.height + 1), (0, 0, 0, 0))
    out.alpha_composite(im, ((W - im.width) // 2, 0))
    px = out.load()
    M = PAL["moss"]
    for i in range(int(spread * 1.6)):
        x = int(W / 2 + rnd.uniform(-spread, spread))
        h = rnd.choice([1, 1, 2, 2, 3])
        base = out.height - 1 - rnd.choice([0, 0, 1])
        for k in range(h):
            y = base - k
            if 0 <= x < W and y >= 0:
                px[x, y] = M[min(3, k + 1 + (1 if rnd.random() < 0.3 else 0))] + (255,)
    return out


def cap_into(sc, x, base, h, w, colour, kind="dome", lean=0.0, glow=False, spots=False):
    nz = P.Noise(int(x * 97 + base * 13 + h * 7))
    stem = mat("stem", ambient=0.2, diffuse=0.95, dither=0.25,
               tex=lambda px, py: (nz.v(px * 3.0, py * 0.5, 1.0) - 0.5) * 2, tex_amp=0.16)
    sr = max(0.8, w * 0.13)
    sc.lathe(lambda y: x + lean * (y - base) / max(1, h), base, base + h, lambda y: sr * (1.15 - 0.25 * (y - base) / max(1, h)), 0, stem)
    cx = x + lean
    top = base + h
    cm = mat(colour, emit=(lambda px, py, t: 0.9) if glow else None, ambient=0.22, diffuse=0.95, dither=0.45,
             tex=lambda px, py: (nz.fbm(px, py, 2.2) - 0.5) * 2, tex_amp=0.24)
    if kind == "dome":
        sc.ellipsoid(cx, top, 1.5, w / 2, w * 0.36, w * 0.4, cm, clip=lambda px, py: py >= top - 0.6)
    elif kind == "bell":
        sc.ellipsoid(cx, top - w * 0.1, 1.5, w / 2.4, w * 0.5, w * 0.4, cm, clip=lambda px, py: py >= top - w * 0.25)
    else:
        sc.ellipsoid(cx, top, 1.5, w / 2, w * 0.2, w * 0.4, cm, clip=lambda px, py: py >= top - 0.4)
    sc.disc(cx, top - 0.3, w / 2 - 0.6, 0.7, 1.0, mat(colour, flat=0.05), nrm=(0, -1, 0.2))
    if spots:
        rnd = random.Random(int(x * 31 + h))
        for i in range(int(w / 3)):
            a = rnd.uniform(0.3, math.pi - 0.3)
            sc.pixel(cx + math.cos(a) * w * 0.32, top + math.sin(a) * w * 0.22, 3.5, mat(colour, flat=1.0))


def cap_cluster(seed, colour="mauve", big=14, n=4):
    rnd = random.Random(seed)
    W = big * 2 + 10
    sc = Sculpt(W, big + 10, seed)
    cx = W / 2
    kinds = ["dome", "bell", "flat"]
    parts = [(cx + rnd.uniform(-2, 2), 2, big, big * 0.85, rnd.choice(kinds), rnd.uniform(-1.5, 1.5))]
    for i in range(n - 1):
        h = big * rnd.uniform(0.35, 0.65)
        parts.append((cx + rnd.choice([-1, 1]) * rnd.uniform(4, big * 0.7), 1, h, h * rnd.uniform(0.8, 1.05),
                      rnd.choice(kinds), rnd.uniform(-1.5, 1.5)))
    for (x, b, h, w, k, ln) in parts:
        cap_into(sc, x, b, h, w, colour, k, ln, spots=h > 10)
    im, em = sc.render()
    im, em = P.trim(im, em)
    return tufted(im, seed, big * 0.8)


def giant_cap(seed, colour="mauve"):
    """A cap grown as tall as a tree against the wall: a thick stem that flares into roots at its foot, a wide
    parasol cap with gills under it and pale scales on top, a second smaller cap off its side."""
    rnd = random.Random(seed)
    H = rnd.randint(36, 42)
    W = 50
    sc = Sculpt(W, H + 6, seed)
    cx = W / 2 + rnd.uniform(-2, 2)
    lean = rnd.uniform(-3, 3)
    nz = P.Noise(seed)
    stem = mat("stem", ambient=0.18, diffuse=1.0, dither=0.3,
               tex=lambda px, py: (nz.v(px * 2.5, py * 0.35, 1.0) - 0.5) * 2, tex_amp=0.2)
    hs = H - 12
    sc.lathe(lambda y: cx + lean * (y / hs) ** 1.5, 0, hs, lambda y: 3.2 + 2.6 * max(0, 1 - y / 7) ** 2 - 0.6 * (y / hs), 0, stem)
    # roots at the foot
    for s in (-1, 1):
        sc.line([(cx + s * 2, 3), (cx + s * 6, 1.2), (cx + s * 9, 0.5)], 1.3, 1, stem)
    top = hs
    ccx = cx + lean
    w = rnd.uniform(30, 38)
    cm = mat(colour, ambient=0.2, diffuse=1.0, dither=0.45, tex=lambda px, py: (nz.fbm(px, py, 3) - 0.5) * 2, tex_amp=0.22)
    sc.ellipsoid(ccx, top, 2, w / 2, 8.5, w * 0.35, cm, clip=lambda px, py: py >= top - 0.5)
    sc.disc(ccx, top - 0.4, w / 2 - 1, 1.4, 1.5, mat(colour, flat=0.08), nrm=(0, -1, 0.2))
    gm = mat("stem", flat=0.15)
    for gx in range(int(ccx - w / 2 + 3), int(ccx + w / 2 - 2), 3):
        sc.pixel(gx, top - 1, 2.2, gm)
    sr = random.Random(seed + 1)
    for i in range(14):
        a = sr.uniform(0.25, math.pi - 0.25)
        rr = sr.uniform(0.35, 0.9)
        sc.pixel(ccx + math.cos(a) * w * 0.5 * rr, top + math.sin(a) * 8 * rr, 4, mat(colour, flat=1.0))
    # a smaller cap growing off the stem
    sy = hs * rnd.uniform(0.4, 0.55)
    side = rnd.choice([-1, 1])
    sc.line([(cx + side * 2, sy), (cx + side * 7, sy + 3)], 1.1, 2, stem)
    cap_into(sc, cx + side * 8, sy + 3, 2, 9, colour, "dome", 0)
    im, em = sc.render()
    im, em = P.trim(im, em)
    return tufted(im, seed, 12)


def glow_caps(seed, frame=0, n=5):
    rnd = random.Random(seed)
    sc = Sculpt(18, 10, seed)
    for i in range(n):
        h = rnd.uniform(2.5, 5.5)
        cap_into(sc, 9 + rnd.uniform(-6, 6), 1, h, rnd.uniform(2.6, 4.0), "glow", rnd.choice(["dome", "bell"]),
                 rnd.uniform(-0.8, 0.8), glow=True)
    im, em = sc.render()
    return im, em


def puffball(seed, r=4.2):
    rnd = random.Random(seed)
    n = P.Noise(seed)
    sc = Sculpt(int(r * 2 + 6), int(r * 2 + 3), seed)
    cx = sc.w / 2
    tex = lambda x, y: (n.v(x, y, 1.6) - 0.5) * 2
    sc.ellipsoid(cx, r * 0.85 + 0.5, 0, r, r * 0.85, r, mat("puff", tex=tex, tex_amp=0.22))
    for i in range(int(r * 2)):
        a = rnd.uniform(0, math.pi * 2)
        sc.pixel(cx + math.cos(a) * r * 0.55, r * 0.85 + 0.5 + math.sin(a) * r * 0.45, r + 1, mat("puff", flat=0.0))
    sc.ellipsoid(cx, r * 1.7 + 0.5, 0.5, 1.0, 0.8, 0.6, mat("puff"))
    im, em = sc.render()
    im, em = P.trim(im, em)
    return tufted(im, seed, r * 1.1)


# ------------------------------------------------------------------ the room
def build(room, seed, big=False, R=None, hero_at=(0, -6)):
    R = R or G.Room(room, seed=seed)
    f = R.floor
    A = np.array(f.im)
    m = (A[..., 3] > 0) & (A[..., :3].sum(-1) > 60)
    p = make_plan(m, seed)
    f.im, taken = paint_floor(m, p)
    R._fpx = f.im.load()
    R.recolours.append((lambda d: d.kind == "wall", wall_recolour()))
    wfn = wall_fn(R.fy1, seed)
    R.wall_fx.append(lambda x, y, c: (wfn(x, y, c, R.wall_span(x)) if R.wall_span(x) else None))
    H = m.shape[0]
    toworld = lambda x, y: (f.left + x, f.bottom + H - y)
    rnd = random.Random(seed + 77)
    for (gx, gy, colour) in p.giants:
        im = giant_cap(rnd.randint(0, 10 ** 6), colour)
        x, y = toworld(gx, gy)
        R.stand(im, x, y, (6, 3), shadow=P.shadow(30, 9, alpha=90, colour=(14, 12, 12)), force=True, name="GiantCap")
    for pl in p.plants:
        if pl[0] == "caps":
            _, x, y, colour, size, n = pl
            im = cap_cluster(rnd.randint(0, 10 ** 6), colour, size, n)
            X, Y = toworld(x, y)
            R.stand(im, X, Y, (size * 0.45, 3), shadow=P.shadow(int(size * 1.6), 5, alpha=90, colour=(14, 12, 12)), force=True, name="RotCaps")
        elif pl[0] == "puff":
            _, x, y, r = pl
            im = puffball(rnd.randint(0, 10 ** 6), r)
            X, Y = toworld(x, y)
            R.stand(im, X, Y, (r * 0.8, 2), shadow=P.shadow(int(r * 2.2), 4, alpha=90, colour=(14, 12, 12)), force=True, name="Puffball")
        else:
            _, x, y = pl
            im, em = glow_caps(rnd.randint(0, 10 ** 6))
            im, em = P.trim(im, em)
            X, Y = toworld(x, y)
            R.stand(im, X, Y, (4, 2), emit=em, shadow=P.shadow(14, 4, alpha=80, colour=(14, 12, 12)), force=True, name="GlowCaps")
            R.light(X, Y + 4, GLOW_LIGHT, strength=0.55, size=0.9)
    if hero_at:
        R.actor(G.hero(), hero_at[0], hero_at[1], "hero")
    return R, p


def build_big(room, seed):
    sys.path.insert(0, os.path.join(HERE, "..", "chaos"))
    import rot_preview as RP
    R = RP.big_room(room, seed)
    if R is None:
        return None, None
    return build(room, seed, big=True, R=R)


def main():
    os.makedirs(OUT, exist_ok=True)
    which = sys.argv[1:] or ["RoomLarge1:big", "RoomLarge2:big", "RoomLarge1", "RoomCavesLarge1", "RoomMed1"]
    for i, w in enumerate(which):
        name, _, kind = w.partition(":")
        R, p = (build_big(name, 40 + i) if kind == "big" else build(name, 30 + i))
        if R is None:
            continue
        R.render(scale=3).save(os.path.join(OUT, name + ("_big" if kind else "") + ".png"))
        print(name, kind)


if __name__ == "__main__":
    main()
