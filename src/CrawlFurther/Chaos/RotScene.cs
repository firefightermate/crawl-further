#if CHAOS_NEXT && ROT_GARDENS
// Rot Gardens (held back behind ROT_GARDENS until it ships).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace CrawlFurther.Content.Chaos
{
    using CrawlFurther.Compat;
    using CrawlFurther.Game;
    using CrawlFurther.Util;

    /// <summary>
    /// Rot Gardens rooms as designed scenes (the fourth design, 2026-12-19; the preview is tools/concepts/rot_scene.py and
    /// this is a port of it, so the two should match). The place: an old underground kitchen garden the dungeon
    /// swallowed. Each room gets a plan from its floor's shape: paved paths across it (and round a middle bed in big
    /// rooms), dark soil and moss between them, raised beds edged in cobbles, giant caps against the back wall. The floor
    /// picture is painted from the plan: flagstones and kerbs, loam in the beds, pale mycelium threads in the soil, roots
    /// from the wall into the back beds, the glowing clumps' light on the ground, shade at the edges. When the room first
    /// fills, the plan's caps, puffballs and glowing clumps are placed in their beds and the beds reserved, so the game's
    /// own statues, monsters and traps keep to the paths and soil.
    /// Picture coordinates here run x right and y DOWN from the picture's top row (as the preview's); the game's pixel
    /// arrays run bottom-up, so <see cref="I"/> turns one into the other.
    /// </summary>
    public static class RotScene
    {
        // ------------------------------------------------------------------ palette (rot_scene.py's PAL)
        static Color32 C(byte r, byte g, byte b) { return new Color32(r, g, b, 255); }
        static readonly Color32[] Soil = { C(34, 30, 28), C(44, 38, 33), C(55, 47, 39), C(66, 57, 46) };
        static readonly Color32[] Path = { C(78, 75, 66), C(94, 90, 78), C(110, 105, 90), C(126, 120, 102), C(142, 135, 114) };
        static readonly Color32[] Kerb = { C(60, 57, 50), C(88, 84, 72), C(120, 114, 97), C(146, 139, 117) };
        static readonly Color32[] Loam = { C(40, 32, 29), C(52, 41, 35), C(64, 51, 42), C(78, 62, 49) };
        static readonly Color32[] Cobble = { C(72, 70, 61), C(98, 95, 80), C(122, 117, 98), C(142, 136, 113) };
        internal static readonly Color32[] Moss = { C(50, 58, 40), C(64, 74, 47), C(80, 91, 56), C(98, 108, 66) };
        static readonly Color32[] Root = { C(46, 36, 33), C(68, 53, 43), C(92, 73, 56) };
        static readonly Color32[] Thread = { C(118, 116, 104), C(150, 148, 132) };
        internal static readonly Color32[] GlowTones = { C(86, 128, 110), C(122, 178, 148), C(168, 220, 184), C(210, 244, 212) };
        internal static readonly Color32 GlowLight = C(120, 226, 186);

        // ------------------------------------------------------------------ the plan
        public enum PlantKind { Caps, Puff, Glow, Giant }

        public struct Plant
        {
            public PlantKind kind;
            public float x, y;          // picture coordinates (y down), the feet
            public int colour;          // 0 mauve, 1 ochre
            public float size;          // caps: height class; puffs: radius
        }

        public struct Bed
        {
            public float x, y, rx, ry;
            public int kind;            // 0 back, 1 front, 2 centre
        }

        public class Plan
        {
            public int W, H;
            public float left, bottom;  // the picture's bottom-left corner in room space
            public bool big;
            public int top, bot, lft, rgt;
            public float hw;
            public readonly List<Vector4> segs = new List<Vector4>();
            public bool hasRing;
            public Vector4 ring;        // cx, cy, rx, ry
            public readonly List<Bed> beds = new List<Bed>();
            public readonly List<Plant> plants = new List<Plant>();
            public readonly List<Vector2> glows = new List<Vector2>();
            public bool[] path;         // y-down, W*H
            public bool[] mask;

            /// <summary>Picture point (y down) to room space.</summary>
            public Vector2 ToRoom(float x, float y) { return new Vector2(left + x, bottom + (H - y)); }
        }

        static int I(int x, int yDown, int W, int H) { return (H - 1 - yDown) * W + x; }

        // ------------------------------------------------------------------ fields (the same maths as the preview)
        static float H01(int ix, int iy, int seed)
        {
            unchecked
            {
                uint h = (uint)ix * 374761393u + (uint)iy * 668265263u + (uint)seed * 2147483647u;
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
            }
        }

        /// <summary>Value noise over one picture with its lattice worked out once (a room's floor samples each field
        /// at every pixel, and hashing four corners per sample was most of the painting time).</summary>
        sealed class Field
        {
            readonly float[] lat;
            readonly int gw;
            readonly float scale;

            public Field(int W, int H, float scale, int seed)
            {
                this.scale = scale;
                gw = (int)(W / scale) + 3;
                int gh = (int)(H / scale) + 3;
                lat = new float[gw * gh];
                for (int y = 0; y < gh; y++)
                    for (int x = 0; x < gw; x++) lat[y * gw + x] = H01(x, y, seed);
            }

            public float this[int x, int y]
            {
                get
                {
                    float fx = x / scale, fy = y / scale;
                    int ix = (int)fx, iy = (int)fy;
                    float tx = fx - ix, ty = fy - iy;
                    tx = tx * tx * (3 - 2 * tx); ty = ty * ty * (3 - 2 * ty);
                    int i = iy * gw + ix;
                    float a = lat[i], b = lat[i + 1], c = lat[i + gw], d = lat[i + gw + 1];
                    float top = a + (b - a) * tx, bot = c + (d - c) * tx;
                    return top + (bot - top) * ty;
                }
            }
        }

        /// <summary>Fields for one picture, made as they are first asked for.</summary>
        sealed class Fields
        {
            readonly int W, H;
            readonly Dictionary<long, Field> made = new Dictionary<long, Field>();
            public Fields(int w, int h) { W = w; H = h; }

            public Field Get(float scale, int seed)
            {
                long k = ((long)seed << 20) ^ (long)(scale * 1000f);
                Field f;
                if (!made.TryGetValue(k, out f)) made[k] = f = new Field(W, H, Mathf.Max(1f, scale), seed);
                return f;
            }

            /// <summary>Octaves of value noise (each half the scale and half the weight of the last), as one field.</summary>
            public Field[] Fbm(float scale, int seed, int oct = 3)
            {
                var o = new Field[oct];
                for (int k = 0; k < oct; k++) o[k] = Get(Mathf.Max(1f, scale / (1 << k)), seed + k * 101);
                return o;
            }
        }

        static float Sample(Field[] f, int x, int y)
        {
            float o = 0f, amp = 1f, tot = 0f;
            for (int k = 0; k < f.Length; k++) { o += f[k][x, y] * amp; tot += amp; amp *= 0.5f; }
            return o / tot;
        }

        /// <summary>3-4 chamfer distance (pixels) from each pixel in <paramref name="m"/> to the nearest pixel outside it.</summary>
        static float[] Chamfer(bool[] m, int W, int H)
        {
            const int INF = 1 << 28;
            var d = new int[W * H];
            for (int i = 0; i < d.Length; i++) d[i] = m[i] ? INF : 0;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    if (d[i] == 0) continue;
                    int v = d[i];
                    if (x > 0) v = Math.Min(v, d[i - 1] + 3);
                    if (y > 0)
                    {
                        v = Math.Min(v, d[i - W] + 3);
                        if (x > 0) v = Math.Min(v, d[i - W - 1] + 4);
                        if (x < W - 1) v = Math.Min(v, d[i - W + 1] + 4);
                    }
                    d[i] = v;
                }
            for (int y = H - 1; y >= 0; y--)
                for (int x = W - 1; x >= 0; x--)
                {
                    int i = y * W + x;
                    int v = d[i];
                    if (x < W - 1) v = Math.Min(v, d[i + 1] + 3);
                    if (y < H - 1)
                    {
                        v = Math.Min(v, d[i + W] + 3);
                        if (x < W - 1) v = Math.Min(v, d[i + W + 1] + 4);
                        if (x > 0) v = Math.Min(v, d[i + W - 1] + 4);
                    }
                    d[i] = v;
                }
            var o = new float[d.Length];
            for (int i = 0; i < d.Length; i++) o[i] = d[i] / 3f;
            return o;
        }

        static Color32 Ramp(Color32[] r, float v)
        {
            int k = Mathf.Clamp(Mathf.RoundToInt(v * (r.Length - 1)), 0, r.Length - 1);
            return r[k];
        }

        static Color32 Mix(Color32 a, Color32 b, float k)
        {
            return new Color32((byte)Mathf.Clamp(a.r + (b.r - a.r) * k, 0, 255), (byte)Mathf.Clamp(a.g + (b.g - a.g) * k, 0, 255),
                               (byte)Mathf.Clamp(a.b + (b.b - a.b) * k, 0, 255), a.a);
        }

        static float U(System.Random r, float a, float b) { return a + (float)r.NextDouble() * (b - a); }
        static int RI(System.Random r, int a, int b) { return r.Next(a, b + 1); }

        // ------------------------------------------------------------------ planning
        static Plan MakePlan(bool[] m, int W, int H, FloorShot shot, Fields nf)
        {
            var rnd = new System.Random(shot.seed);
            var p = new Plan { W = W, H = H, left = shot.left, bottom = shot.bottom, mask = m };
            int top = H, bot = -1, lft = W, rgt = -1;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    if (m[y * W + x]) { top = Math.Min(top, y); bot = Math.Max(bot, y); lft = Math.Min(lft, x); rgt = Math.Max(rgt, x); }
            if (bot < 0) return null;
            p.top = top; p.bot = bot; p.lft = lft; p.rgt = rgt;
            p.big = W > 260;
            float fh = bot - top, fw = rgt - lft;
            float ymid = top + fh * (p.big ? 0.58f : 0.6f);
            float xmid = lft + fw * 0.5f + U(rnd, -6f, 6f);
            p.hw = p.big ? 10f : 8.5f;
            bool narrow = fw < 90f || fh < 56f;
            if (narrow)
            {
                // corridors and small rooms: one path along their length
                if (fw >= fh) p.segs.Add(new Vector4(lft - 4, top + fh * 0.55f, rgt + 4, top + fh * 0.55f));
                else p.segs.Add(new Vector4(lft + fw * 0.5f, top - 4, lft + fw * 0.5f, bot + 4));
            }
            else
            {
                p.segs.Add(new Vector4(lft - 4, ymid, rgt + 4, ymid));
                p.segs.Add(new Vector4(xmid, top - 4, xmid, bot + 4));
            }
            if (p.big && fh > 110 && !shot.start && !narrow) { p.hasRing = true; p.ring = new Vector4(xmid, ymid, 46f, 24f); }
            p.path = PathMask(p, m, W, H, shot.seed, nf);
            if (narrow || shot.bare) return p;

            // the floor's top edge at a column (cave rooms are not rectangles)
            Func<float, int> topAt = fx =>
            {
                int x = Mathf.Clamp(Mathf.RoundToInt(fx), 0, W - 1);
                for (int y = 0; y < H; y++) if (m[y * W + x]) return y;
                return top;
            };
            float bx1 = lft + fw * 0.2f + U(rnd, -5, 5), bx2 = lft + fw * 0.8f + U(rnd, -5, 5);
            float ry1 = U(rnd, 8.5f, 10f), ry2 = U(rnd, 8.5f, 10f);
            TryBed(p, m, bx1, topAt(bx1) + 13 + U(rnd, 0, 2), U(rnd, 20, 26), ry1, 0);
            TryBed(p, m, bx2, topAt(bx2) + 13 + U(rnd, 0, 2), U(rnd, 20, 26), ry2, 0);
            float fronty = bot - 15;
            if (p.big)
            {
                float a = lft + fw * 0.37f, b = lft + fw * 0.63f;
                TryBed(p, m, a, topAt(a) + 12, U(rnd, 13, 16), 7, 0);
                TryBed(p, m, b, topAt(b) + 12, U(rnd, 13, 16), 7, 0);
                TryBed(p, m, lft + fw * 0.16f, fronty, U(rnd, 18, 22), U(rnd, 8, 9), 1);
                TryBed(p, m, lft + fw * 0.84f, fronty, U(rnd, 18, 22), U(rnd, 8, 9), 1);
                if (p.hasRing) TryBed(p, m, xmid, ymid, 24, 11, 2);
            }
            else
            {
                float side = rnd.Next(2) == 0 ? 0.16f : 0.84f;
                TryBed(p, m, lft + fw * side, fronty, U(rnd, 17, 21), U(rnd, 7.5f, 9f), 1);
            }
            // giant caps: against the back wall, in its corners
            float[] corners = { lft + fw * 0.08f, rgt - fw * 0.08f };
            int giants = 0;
            for (int i = 0; i < corners.Length; i++)
            {
                if (!p.big && i == 1 && giants == 1 && rnd.Next(2) == 0) continue;
                float gx = corners[i] + U(rnd, -3, 3);
                int gt = topAt(gx);
                // its foot and the ground either side of it on the floor (cave walls curve away at the ends)
                int gy = Mathf.Clamp(gt + 7, 0, H - 1);
                if (!m[gy * W + Mathf.Clamp((int)gx, 0, W - 1)] || !m[gy * W + Mathf.Clamp((int)gx - 8, 0, W - 1)]
                    || !m[gy * W + Mathf.Clamp((int)gx + 8, 0, W - 1)]) continue;
                p.plants.Add(new Plant { kind = PlantKind.Giant, x = gx, y = gt + 7 + U(rnd, 0, 3), colour = rnd.Next(2) });
                giants++;
            }
            if (p.big)
            {
                float gx = xmid + (rnd.Next(2) == 0 ? -1 : 1) * U(rnd, 28, 40);
                p.plants.Add(new Plant { kind = PlantKind.Giant, x = gx, y = topAt(gx) + 6, colour = rnd.Next(2) });
            }
            // what grows in each bed, and the glowing clumps that light it
            string last = null;
            var plans = new[] { "tall", "puffs", "low" };
            for (int i = 0; i < p.beds.Count; i++)
            {
                var b = p.beds[i];
                string plan;
                if (b.kind == 2) plan = "centre";
                else
                {
                    var pick = new List<string>();
                    foreach (var q in plans) if (q != last) pick.Add(q);
                    plan = pick[rnd.Next(pick.Count)];
                }
                last = plan;
                int c1 = i % 2, c2 = (i + 1) % 2;
                float side = rnd.Next(2) == 0 ? -1f : 1f;
                float k = b.kind != 1 ? 1f : 0.8f;
                if (plan == "tall" || plan == "centre")
                {
                    Caps(p, b.x + U(rnd, -b.rx, b.rx) * 0.15f, b.y - b.ry * 0.25f, c1, (plan == "centre" ? 22 : RI(rnd, 14, 18)) * k);
                    Caps(p, b.x - side * b.rx * 0.45f, b.y + b.ry * 0.05f, c2, RI(rnd, 6, 8));
                    Puff(p, b.x + side * b.rx * 0.2f, b.y + b.ry * 0.45f, U(rnd, 3.4f, 4.2f));
                }
                else if (plan == "puffs")
                {
                    Caps(p, b.x - side * b.rx * 0.35f, b.y - b.ry * 0.3f, c1, RI(rnd, 9, 11) * k);
                    int n = b.kind == 0 ? 3 : 2;
                    for (int j = 0; j < n; j++)
                        Puff(p, b.x + side * b.rx * (0.05f + 0.25f * j) + U(rnd, -2, 2), b.y + b.ry * U(rnd, -0.2f, 0.4f), U(rnd, 3.0f, 4.6f));
                }
                else
                {
                    int n = b.kind == 0 ? 3 : 2;
                    for (int j = 0; j < n; j++)
                        Caps(p, b.x + (j - 1) * b.rx * 0.5f + U(rnd, -3, 3), b.y + b.ry * U(rnd, -0.35f, 0.2f), (i + j) % 2, RI(rnd, 7, 10));
                }
                var sides = b.kind == 2 ? new[] { side, -side } : new[] { side };
                foreach (var sd in sides)
                {
                    float gx = b.x + sd * b.rx * 0.66f, gy = b.y + U(rnd, -b.ry * 0.2f, b.ry * 0.2f);
                    p.plants.Add(new Plant { kind = PlantKind.Glow, x = gx, y = gy });
                    p.glows.Add(new Vector2(gx, gy));
                }
            }
            return p;
        }

        /// <summary>A bed, if the whole of it (and its rim) is on the floor and clear of the paths.</summary>
        static bool TryBed(Plan p, bool[] m, float cx, float cy, float rx, float ry, int kind)
        {
            int W = p.W, H = p.H, inside = 0, all = 0, onPath = 0;
            for (int y = (int)(cy - ry - 2); y <= (int)(cy + ry + 2); y++)
                for (int x = (int)(cx - rx - 2); x <= (int)(cx + rx + 2); x++)
                {
                    float dx = (x + 0.5f - cx) / (rx + 2), dy = (y + 0.5f - cy) / (ry + 2);
                    if (dx * dx + dy * dy > 1f) continue;
                    all++;
                    if (x < 0 || y < 0 || x >= W || y >= H || !m[y * W + x]) continue;
                    inside++;
                    if (p.path[y * W + x]) onPath++;
                }
            // the middle bed stands in the paved plaza: paths round it are the point
            if (all == 0 || inside < all * 0.97f || (kind != 2 && onPath > all * 0.03f)) return false;
            p.beds.Add(new Bed { x = cx, y = cy, rx = rx, ry = ry, kind = kind });
            return true;
        }

        static void Caps(Plan p, float x, float y, int colour, float size)
        {
            p.plants.Add(new Plant { kind = PlantKind.Caps, x = x, y = y, colour = colour, size = size });
        }

        static void Puff(Plan p, float x, float y, float r)
        {
            p.plants.Add(new Plant { kind = PlantKind.Puff, x = x, y = y, size = r });
        }

        static bool[] PathMask(Plan p, bool[] m, int W, int H, int seed, Fields nf)
        {
            var path = new bool[W * H];
            var fEdge = nf.Get(4f, seed + 5);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    if (!m[i]) continue;
                    float best = 1e9f;
                    foreach (var s in p.segs)
                    {
                        float vx = s.z - s.x, vy = s.w - s.y, L2 = vx * vx + vy * vy;
                        if (L2 <= 0f) L2 = 1f;
                        float t = Mathf.Clamp01(((x - s.x) * vx + (y - s.y) * vy) / L2);
                        float dx = x - (s.x + t * vx), dy = (y - (s.y + t * vy)) * 1.4f;
                        best = Mathf.Min(best, Mathf.Sqrt(dx * dx + dy * dy));
                    }
                    if (p.hasRing)
                    {
                        float ex = (x - p.ring.x) / p.ring.z, ey = (y - p.ring.y) / p.ring.w;
                        float e = Mathf.Sqrt(ex * ex + ey * ey);
                        best = Mathf.Min(best, e < 1f ? 0f : (e - 1f) * (p.ring.z + p.ring.w) * 0.45f);   // a paved plaza
                    }
                    float edge = (fEdge[x, y] - 0.5f) * 4f;
                    path[i] = best < p.hw + edge;
                }
            return path;
        }

        // ------------------------------------------------------------------ the floor
        /// <summary>The biome's floor scene: plans the room from its floor's shape and paints the whole picture.</summary>
        public static object Paint(FloorShot shot)
        {
            int W = shot.w, H = shot.h, seed = shot.seed;
            var px = shot.px;
            var m = new bool[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    var c = px[I(x, y, W, H)];
                    m[y * W + x] = c.a > 0 && c.r + c.g + c.b > 60;
                }
            var nf = new Fields(W, H);
            var p = MakePlan(m, W, H, shot, nf);
            if (p == null) return null;
            var col = new Color32[W * H];          // y-down working picture
            var path = p.path;

            // ground: dark soil, moss in patches, a little leaf litter
            var fSoil = nf.Fbm(18f, seed + 1); var fGrain = nf.Fbm(5f, seed + 2, 2); var fMoss = nf.Fbm(2.5f, seed + 3, 1);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    float n1 = Sample(fSoil, x, y), n2 = Sample(fGrain, x, y);
                    float soil = 0.35f + (n1 - 0.5f) * 0.5f + (n2 - 0.5f) * 0.45f;
                    var c = Ramp(Soil, Mathf.Clamp01(soil));
                    bool mossy = n1 + (n2 - 0.5f) * 0.6f > 0.62f;
                    if (mossy) c = Ramp(Moss, Mathf.Clamp01(0.18f + (n2 - 0.5f) * 1.0f + (Sample(fMoss, x, y) - 0.5f) * 0.6f));
                    else if (H01(x, y, seed + 4) > 0.94f) c = Root[1];
                    col[i] = c;
                }

            // paths: flagstones in staggered rows, worn joints, the edge below a joint catching the light
            const float CW = 12f, CH = 7.5f;
            var fWorn = nf.Get(6f, seed + 7); var fMott = nf.Fbm(4f, seed + 8, 2); var fCreep = nf.Get(2f, seed + 9);
            var joint = new bool[W * H];
            var tone = new float[W * H];
            // each flagstone's centre (staggered rows, jittered) and tone, worked out once
            int gx0s = -3, gy0s = -2, gws = (int)(W / CW) + 7, ghs = (int)(H / CH) + 6;
            var csx = new float[gws * ghs]; var csy = new float[gws * ghs]; var cst = new float[gws * ghs];
            for (int j = 0; j < ghs; j++)
                for (int k = 0; k < gws; k++)
                {
                    int gx = gx0s + k, gy = gy0s + j, c = j * gws + k;
                    float off = (((gy % 2) + 2) % 2) * CW / 2f;
                    csx[c] = gx * CW + off + (H01(gx, gy, seed + 60) * 7f - 3.5f);
                    csy[c] = gy * CH + (H01(gx, gy, seed + 61) * 4f - 2f);
                    cst[c] = (H01(gx, gy, seed + 62) - 0.5f) * 2.5f;
                }
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    if (!path[i]) continue;
                    float d1 = 1e9f, d2 = 1e9f, t1 = 0f;
                    int gy0 = Mathf.FloorToInt(y / CH), gx0 = Mathf.FloorToInt(x / CW);
                    for (int gy = gy0 - 1; gy <= gy0 + 2; gy++)
                        for (int gx = gx0 - 2; gx <= gx0 + 2; gx++)
                        {
                            int c = (gy - gy0s) * gws + (gx - gx0s);
                            float dx = x + 0.5f - csx[c], dy = (y + 0.5f - csy[c]) * 1.5f;
                            float d = dx * dx + dy * dy;
                            if (d < d1) { d2 = d1; d1 = d; t1 = cst[c]; }
                            else if (d < d2) d2 = d;
                        }
                    joint[i] = Mathf.Sqrt(d2) - Mathf.Sqrt(d1) < 1.05f && fWorn[x, y] > 0.15f;
                    tone[i] = t1;
                }
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    if (!path[i]) continue;
                    if (joint[i]) { var j = Path[0]; col[i] = new Color32((byte)(j.r * 0.82f), (byte)(j.g * 0.82f), (byte)(j.b * 0.82f), 255); continue; }
                    float v = 0.52f + tone[i] * 0.11f + (Sample(fMott, x, y) - 0.5f) * 0.25f;
                    if (y > 0 && joint[i - W]) v += 0.08f;
                    col[i] = Ramp(Path, Mathf.Clamp01(v));
                }
            // the kerb: edging stones round the path, a dark face toward the soil below; moss creeping onto the edge
            var dp = Chamfer(path, W, H);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    if (path[i])
                    {
                        if (dp[i] <= 1.5f) col[i] = Ramp(Kerb, ((x / 3 + y / 2) % 2) == 0 ? 0.7f : 0.55f);
                        if (dp[i] < 4f && fCreep[x, y] > 0.62f) col[i] = Ramp(Moss, 0.45f);
                    }
                    else if (m[i] && y > 0 && path[i - W]) col[i] = Kerb[0];
                }

            // beds: loam in clods, a ring of cobbles with gaps, its face dark on the soil below
            var bedm = new bool[W * H];
            foreach (var b in p.beds)
            {
                var fBed = nf.Get(3f, seed + (int)b.x);
                for (int y = Math.Max(0, (int)(b.y - b.ry - 2)); y <= Math.Min(H - 1, (int)(b.y + b.ry + 2)); y++)
                    for (int x = Math.Max(0, (int)(b.x - b.rx - 2)); x <= Math.Min(W - 1, (int)(b.x + b.rx + 2)); x++)
                    {
                        float dx = (x + 0.5f - b.x) / b.rx, dy = (y + 0.5f - b.y) / b.ry;
                        float e = dx * dx + dy * dy + (fBed[x, y] - 0.5f) * 0.25f;
                        if (e < 1f && m[y * W + x]) bedm[y * W + x] = true;
                    }
            }
            var fClod = nf.Get(1.3f, seed + 10);
            var ring = new bool[W * H];
            var grow = new bool[W * H];
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < grow.Length; i++) grow[i] = ring[i] || bedm[i];
                var next = new bool[W * H];
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        int i = y * W + x;
                        bool g = grow[i] || (y > 0 && grow[i - W]) || (y < H - 1 && grow[i + W]) || (x > 0 && grow[i - 1]) || (x < W - 1 && grow[i + 1]);
                        next[i] = g && !bedm[i] && m[i];
                    }
                ring = next;
            }
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    if (bedm[i])
                    {
                        float clod = fClod[x, y];
                        float prev = x > 0 && y > 0 ? fClod[x - 1, y - 1] : clod;
                        col[i] = Ramp(Loam, Mathf.Clamp01(0.45f + (clod - 0.5f) * 0.7f + (clod - prev) * 0.6f));
                    }
                    else if (ring[i])
                    {
                        bool inner = (y > 0 && bedm[i - W]) || (y < H - 1 && bedm[i + W]) || (x > 0 && bedm[i - 1]) || (x < W - 1 && bedm[i + 1]);
                        float cv = (inner ? 0.8f : 0.5f) + (((x + (y / 2) * 2) / 3) % 2 == 0 ? 0.08f : -0.06f);
                        col[i] = Ramp(Cobble, Mathf.Clamp01(cv));
                        if ((x + (y / 2) * 2) % 4 == 0 && H01(x, y, seed + 11) < 0.6f) col[i] = Cobble[0];
                    }
                    else if (m[i] && y > 0 && ring[i - W]) col[i] = Soil[0];
                }

            // mycelium: pale threads wandering through the soil from bed to bed
            var rnd = new System.Random(seed + 12);
            foreach (var b in p.beds)
                for (int t = 0; t < 2; t++)
                {
                    float x = b.x + U(rnd, -b.rx, b.rx) * 0.8f, y = b.y + b.ry * (rnd.Next(2) == 0 ? -1 : 1);
                    float a = U(rnd, 0f, Mathf.PI * 2f);
                    int steps = RI(rnd, 18, 36);
                    for (int s = 0; s < steps; s++)
                    {
                        a += U(rnd, -0.5f, 0.5f);
                        x += Mathf.Cos(a); y += Mathf.Sin(a) * 0.6f;
                        int xi = (int)x, yi = (int)y;
                        if (xi < 0 || yi < 0 || xi >= W || yi >= H) continue;
                        int i = yi * W + xi;
                        if (m[i] && !path[i] && !bedm[i] && !ring[i]) col[i] = Mix(col[i], Thread[s % 2], 0.5f);
                    }
                }
            // roots from the back wall down into the back beds
            foreach (var b in p.beds)
            {
                if (b.kind != 0) continue;
                int n = RI(rnd, 2, 3);
                for (int r = 0; r < n; r++)
                {
                    float x = b.x + U(rnd, -b.rx, b.rx) * 0.8f, y = p.top;
                    float dx = U(rnd, -0.4f, 0.4f);
                    int steps = (int)(b.y - p.top + 2);
                    for (int s = 0; s < steps; s++)
                    {
                        int xi = Mathf.RoundToInt(x), yi = Mathf.RoundToInt(y);
                        if (xi >= 0 && yi >= 0 && xi < W && yi < H && m[yi * W + xi] && !bedm[yi * W + xi])
                        {
                            col[yi * W + xi] = Root[1];
                            if (yi > 0 && !bedm[(yi - 1) * W + xi]) col[(yi - 1) * W + xi] = Root[2];
                            if (yi < H - 1 && !bedm[(yi + 1) * W + xi]) col[(yi + 1) * W + xi] = Root[0];
                        }
                        y += 0.8f;
                        x += dx + U(rnd, -0.5f, 0.5f);
                    }
                }
            }

            // the glowing clumps' light on the ground, and spore dust round them
            foreach (var g in p.glows)
            {
                int sn = seed + (int)(g.x * 7f);
                for (int y = Math.Max(0, (int)(g.y - 24)); y <= Math.Min(H - 1, (int)(g.y + 24)); y++)
                    for (int x = Math.Max(0, (int)(g.x - 35)); x <= Math.Min(W - 1, (int)(g.x + 35)); x++)
                    {
                        int i = y * W + x;
                        float dx = x - g.x, dy = (y - g.y) * 1.6f, d = Mathf.Sqrt(dx * dx + dy * dy);
                        float k = Mathf.Pow(Mathf.Clamp01(1f - d / 34f), 1.6f) * 0.42f;
                        if (k > 0f) col[i] = Mix(col[i], GlowLight, k * 0.55f);
                        if (d < 22f && m[i] && H01(x, y, sn) > 0.965f) col[i] = Mix(col[i], GlowTones[2], 0.6f);
                    }
            }

            // shade: the floor darkens toward its edges, most under the back wall; then into the game's picture
            var de = Chamfer(m, W, H);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x, o = I(x, y, W, H);
                    if (!m[i])
                    {
                        // the picture's own dark rim stays, in the soil's darkest
                        if (px[o].a > 0) px[o] = new Color32(20, 18, 17, px[o].a);
                        continue;
                    }
                    float sh = Mathf.Pow(Mathf.Clamp01(1f - de[i] / 12f), 1.5f) * 0.35f + Mathf.Pow(Mathf.Clamp01(1f - (y - p.top) / 22f), 1.4f) * 0.3f;
                    var c = col[i];
                    px[o] = new Color32((byte)(c.r * (1f - sh)), (byte)(c.g * (1f - sh)), (byte)(c.b * (1f - sh)), px[o].a);
                }
            p.path = null;          // the plan keeps only what planting needs
            p.mask = null;
            return p;
        }

        // ------------------------------------------------------------------ the wall
        /// <summary>Moss hanging from a wall frame's top edge in ragged drips, moss at its foot, now and then a glowing
        /// speck. Hashes only (no random state), so the same frame comes out the same every time.</summary>
        public static void WallMoss(Color32[] px, int w, int h)
        {
            const int seed = 71;
            for (int x = 0; x < w; x++)
            {
                int topRow = -1, botRow = -1;            // bottom-up rows of the column's highest and lowest solid pixel
                for (int y = h - 1; y >= 0; y--) if (px[y * w + x].a > 0) { topRow = y; break; }
                for (int y = 0; y < h; y++) if (px[y * w + x].a > 0) { botRow = y; break; }
                if (topRow < 0) continue;
                float r = H01(x, 0, seed);
                int drip = (x % 5) != 0 ? 3 + (int)(r * 7) : 2 + (int)(r * 3);
                int foot = 3 + (int)(H01(x / 3, 1, seed) * 4);
                for (int y = botRow; y <= topRow; y++)
                {
                    int i = y * w + x;
                    if (px[i].a == 0) continue;
                    int fromTop = topRow - y, fromBot = y - botRow;
                    float hh = H01(x, y, seed + 1);
                    if (fromTop < drip)
                    {
                        if (fromTop == drip - 1 && hh < 0.5f) continue;
                        int k = fromTop < 2 ? 3 : fromTop < drip - 1 ? 2 : 1;
                        px[i] = new Color32(Moss[k].r, Moss[k].g, Moss[k].b, px[i].a);
                    }
                    else if (fromBot < foot)
                    {
                        var c = Moss[hh < 0.6f ? 1 : 0];
                        px[i] = new Color32(c.r, c.g, c.b, px[i].a);
                    }
                    else if (hh > 0.996f) px[i] = new Color32(GlowTones[2].r, GlowTones[2].g, GlowTones[2].b, px[i].a);
                }
            }
        }

        // ------------------------------------------------------------------ planting
        /// <summary>Places a room's plan as it first fills: each bed reserved, its plants and glowing clumps placed,
        /// the giant caps at the wall's foot. Anything that would land on something the room already holds (a door,
        /// the stairs) is left out.</summary>
        public static void Place(Room room, object o)
        {
            var p = o as Plan;
            if (room == null || p == null) return;
            if (CompatBosses.IsBossArena(room)) return;
            Vector2 at = room.transform.position;
            List<Rect> rects = null;
            try { rects = R.Get<List<Rect>>(room, "m_propRects"); } catch { }
            var taken = rects != null ? new List<Rect>(rects) : new List<Rect>();
            Func<Rect, bool> clear = rr => { foreach (var t in taken) if (t.Overlaps(rr)) return false; return true; };
            // the beds: whole ones kept for their plants, or left empty if a door or the stairs is on them
            var bedOk = new bool[p.beds.Count];
            for (int i = 0; i < p.beds.Count; i++)
            {
                var b = p.beds[i];
                var c = p.ToRoom(b.x, b.y) + at;
                var rr = new Rect(c.x - b.rx - 2f, c.y - b.ry - 2f, (b.rx + 2f) * 2f, (b.ry + 2f) * 2f);
                bedOk[i] = clear(rr);
            }
            for (int i = 0; i < p.beds.Count; i++)
            {
                if (!bedOk[i]) continue;
                var b = p.beds[i];
                var c = p.ToRoom(b.x, b.y) + at;
                var rr = new Rect(c.x - b.rx - 2f, c.y - b.ry - 2f, (b.rx + 2f) * 2f, (b.ry + 2f) * 2f);
                try { room.AddPropRect(rr); } catch { }
            }
            int placed = 0;
            foreach (var pl in p.plants)
            {
                var w = p.ToRoom(pl.x, pl.y) + at;
                bool inBed = false, bedBlocked = false;
                for (int i = 0; i < p.beds.Count; i++)
                {
                    var b = p.beds[i];
                    float dx = (pl.x - b.x) / (b.rx + 3f), dy = (pl.y - b.y) / (b.ry + 3f);
                    if (dx * dx + dy * dy > 1f) continue;
                    inBed = true;
                    if (!bedOk[i]) bedBlocked = true;
                }
                if (bedBlocked) continue;
                var prefab = RotGardens.PrefabFor(pl, (int)(pl.x * 13 + pl.y * 7));
                if (prefab == null) continue;
                if (!inBed)
                {
                    // a giant cap at the wall: its own footprint must be clear
                    var foot = new Rect(w.x - 7f, w.y - 3f, 14f, 8f);
                    if (!clear(foot)) continue;
                    taken.Add(foot);
                }
                try
                {
                    if (room.SpawnInRoom(prefab, new Vector3(w.x, w.y, 0f)) != null) placed++;
                }
                catch (Exception e) { Plugin.Log.LogWarning("Rot Gardens: placing " + prefab.name + ": " + e.Message); }
            }
            if (placed < p.plants.Count) Plugin.Log.LogInfo("Rot Gardens: " + room.name + " planted " + placed + " of " + p.plants.Count + " (the rest were in the way)");
        }
    }
}
#endif
