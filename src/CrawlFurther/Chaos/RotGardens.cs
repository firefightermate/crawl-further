#if CHAOS_NEXT && ROT_GARDENS
// Rot Gardens (held back behind ROT_GARDENS until it ships).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace CrawlFurther.Content.Chaos
{
    using CrawlFurther.Art;
    using CrawlFurther.Game;
    using CrawlFurther.Gods;
    using CrawlFurther.Monsters;
    using CrawlFurther.Objects;
    using CrawlFurther.Util;

    /// <summary>
    /// Rot Gardens, the first chaos biome: an old underground kitchen garden the dungeon swallowed, built on the Caves'
    /// rooms (and their big copies). Each room is a designed scene (<see cref="RotScene"/>): paved paths, soil and moss,
    /// cobble-edged beds of caps and puffballs lit by glowing clumps, giant caps against a moss-hung wall. There are no
    /// random props: the plan is the room's whole dressing. Hazard: puffballs burst at a hit (anyone's) into a spore cloud
    /// that dazes the hero, and while a fight is on, spore drifts float across the room.
    /// </summary>
    public static class RotGardens
    {
        public const string Id = "Rot";
        public const float CloudLife = 3.2f, CloudRx = 20f, CloudRy = 11f;
        public const float DriftEvery = 7f, DriftJitter = 4f, DriftSpeed = 16f, DriftLife = 9f, DriftRx = 24f, DriftRy = 11f;
        /// <summary>After a daze from spores, the hero is safe from spores this long.</summary>
        public const float DazeGap = 2.2f;

        public static BiomeDef Def;
        internal static GameObject Burst, Cloud, Drift;

        // the plan's props, by family: [colour][size class][variant], giants [colour][variant], glows, puffs (by size)
        static readonly GameObject[][][] s_caps = new GameObject[2][][];
        static readonly GameObject[][] s_giants = new GameObject[2][];
        static readonly List<GameObject> s_glows = new List<GameObject>(), s_puffs = new List<GameObject>();
        static readonly string[] Colour = { "M", "O" }, SizeClass = { "S", "M", "L", "X" };

        public static void Register()
        {
            Cloud = FxKit.Visual("BiomeRotCloudFx", "BiomeRotCloud", "Loop", loop: true, lifetime: CloudLife);
            Burst = FxKit.Visual("BiomeRotBurstFx", "BiomeRotBurst", "Burst");
            Drift = FxKit.Visual("BiomeRotDriftFx", "BiomeRotDrift", "Loop", loop: true, lifetime: DriftLife);
            if (Burst != null && Cloud != null) FxFactory.SetEffect(Burst, destroyOnAnimEnd: true, spawnOnDestroy: Cloud, canFlip: false, freeRotate: false);
            // the game spawns what a prop leaves turned to the hit's direction: spores stay upright
            if (Burst != null) FxFactory.OnSpawn[Burst] = go => go.transform.rotation = Quaternion.identity;
            if (Cloud != null) FxFactory.OnSpawn[Cloud] = go =>
            {
                go.transform.rotation = Quaternion.identity;
                (go.GetComponent<SporeCloud>() ?? go.AddComponent<SporeCloud>()).Begin(Vector2.zero, CloudRx, CloudRy);
            };
            if (Drift != null) FxFactory.OnSpawn[Drift] = go => (go.GetComponent<SporeCloud>() ?? go.AddComponent<SporeCloud>()).Begin(Vector2.zero, DriftRx, DriftRy);

            // the plan's props (tools/sprites/biome_rot.py)
            for (int c = 0; c < 2; c++)
            {
                s_caps[c] = new GameObject[4][];
                for (int k = 0; k < 4; k++)
                {
                    var list = new List<GameObject>();
                    for (int v = 1; v <= (k == 3 ? 1 : 2); v++)
                    {
                        string n = "BiomeRotCaps" + Colour[c] + SizeClass[k] + v;
                        float foot = new[] { 7f, 9f, 13f, 16f }[k];
                        var g = PropKit.Still(n, n, foot, 4f);
                        if (g != null) list.Add(g);
                    }
                    s_caps[c][k] = list.ToArray();
                }
                var gl = new List<GameObject>();
                for (int v = 1; v <= 2; v++)
                {
                    string n = "BiomeRotGiant" + Colour[c] + v;
                    var g = PropKit.Still(n, n, 12f, 6f);
                    if (g != null) gl.Add(g);
                }
                s_giants[c] = gl.ToArray();
            }
            Recolour.Fn teal = c =>
            {
                float l = Mathf.Max(c.r, Mathf.Max(c.g, c.b)) / 255f;
                return new Color32((byte)(RotScene.GlowLight.r * l), (byte)(RotScene.GlowLight.g * l), (byte)(RotScene.GlowLight.b * l), (byte)(c.a * 0.6f));
            };
            for (int v = 1; v <= 3; v++)
            {
                var g = PropKit.Glow("BiomeRotGlow" + v, "BiomeRotGlow" + v, teal, 3f, 0.9f);
                if (g != null) s_glows.Add(g);
            }
            for (int v = 1; v <= 3; v++)
            {
                var g = PropKit.Breakable("BiomeRotPuff" + v, "BiomeRotPuff" + v, 6f + v * 1.5f, 4f, 1f, Burst);
                if (g != null) s_puffs.Add(g);
            }

            var d = new BiomeDef
            {
                id = Id, name = "Rot Gardens", baseEnvironment = "Caves", chance = 0.35f,
                // the fallbacks (a floor picture that can't be read, the colour props fade toward): soil
                floor = Recolour.GradientMap(Recolour.Stop(0f, 26, 23, 21), Recolour.Stop(0.3f, 44, 38, 33),
                                             Recolour.Stop(0.6f, 60, 52, 43), Recolour.Stop(1f, 80, 70, 56)),
                // the wall: damp grey-brown stone, its shading kept, moss along its top and foot
                wall = Recolour.GradientMap(Recolour.Stop(0f, 45, 44, 40), Recolour.Stop(0.1f, 60, 58, 50), Recolour.Stop(0.22f, 76, 73, 61),
                                            Recolour.Stop(0.36f, 92, 88, 73), Recolour.Stop(0.55f, 98, 94, 78), Recolour.Stop(0.8f, 114, 108, 90)),
                wallDetail = RotScene.WallMoss,
                floorScene = RotScene.Paint,
                plant = RotScene.Place,
                planOnly = true,
                floorNames = new[] { "The Rot Gardens", "Mouldering Beds", "The Spore Beds", "Capwood", "The Soft Rot", "Glowcap Hollow",
                                     "The Mycelium Deep", "Puffball Rows", "The Damp Garden", "Gills and Stalks" },
                roomSpawned = go => { var r = go.GetComponent<RotRoom>() ?? go.AddComponent<RotRoom>(); r.Reset(); },
            };
            Def = d;
            Biomes.Register(d);
            VaultRegistry.Add("Places", "BiomeRot", "Rot Gardens",
                "Chaos floors. An old garden gone to fungus. Puffballs burst into spores that daze the hero. Spores drift through fights",
                "BiomeRotGiantM1");
        }

        /// <summary>The prop a plan's plant is drawn with (<paramref name="pick"/> chooses among variants), or null.</summary>
        internal static GameObject PrefabFor(RotScene.Plant p, int pick)
        {
            pick = Mathf.Abs(pick);
            GameObject[] from = null;
            switch (p.kind)
            {
                case RotScene.PlantKind.Caps:
                    int k = p.size <= 8.5f ? 0 : p.size <= 12.5f ? 1 : p.size <= 19f ? 2 : 3;
                    from = s_caps[p.colour & 1] != null ? s_caps[p.colour & 1][k] : null;
                    break;
                case RotScene.PlantKind.Giant: from = s_giants[p.colour & 1]; break;
                case RotScene.PlantKind.Glow: from = s_glows.ToArray(); break;
                case RotScene.PlantKind.Puff:
                    if (s_puffs.Count == 0) return null;
                    return s_puffs[Mathf.Clamp(p.size < 3.7f ? 0 : p.size < 4.3f ? 1 : 2, 0, s_puffs.Count - 1)];
            }
            return from != null && from.Length > 0 ? from[pick % from.Length] : null;
        }

        /// <summary>Self-test: every prop of the plan was built.</summary>
        public static void SelfCheck(Action<string> bad)
        {
            for (int c = 0; c < 2; c++)
                for (int k = 0; k < 4; k++)
                    if (s_caps[c] == null || s_caps[c][k] == null || s_caps[c][k].Length == 0) bad("Rot Gardens: no caps " + Colour[c] + SizeClass[k]);
            for (int c = 0; c < 2; c++) if (s_giants[c] == null || s_giants[c].Length == 0) bad("Rot Gardens: no giant caps " + Colour[c]);
            if (s_glows.Count < 3) bad("Rot Gardens: glowing clumps missing");
            if (s_puffs.Count < 3) bad("Rot Gardens: puffballs missing");
            if (Burst == null || Cloud == null || Drift == null) bad("Rot Gardens: spore effects missing");
        }

        /// <summary>Spores: is the hero inside this ellipse (centred a little above the effect's feet)?</summary>
        internal static bool HeroIn(Vector2 c, float rx, float ry, out Player hero)
        {
            hero = null;
            var h = ModUtil.Hero();
            if (h == null) return false;
            hero = h.GetComponent<Player>();
            if (hero == null) return false;
            var d = (Vector2)h.transform.position - c;
            return (d.x * d.x) / (rx * rx) + (d.y * d.y) / (ry * ry) <= 1f;
        }

        static float s_lastDaze = -99f;

        internal static void Daze(GameObject from, Player hero)
        {
            if (hero == null || ModStatus.Daze == null || Time.time - s_lastDaze < DazeGap) return;
            var hp = hero.GetComponent<Health>();
            if (hp != null && !hp.IsAlive()) return;
            s_lastDaze = Time.time;
            try { hero.AddStatus(ModStatus.Daze, new DamageSource(from, from, null), "rotspore"); }
            catch (Exception e) { Plugin.Log.LogWarning("Rot spores: " + e.Message); }
        }
    }

    /// <summary>A spore cloud or drift: dazes the hero it touches (once per <see cref="RotGardens.DazeGap"/>);
    /// a drift also floats along its <see cref="vel"/>.</summary>
    public class SporeCloud : MonoBehaviour
    {
        public Vector2 vel;
        float rx = 20f, ry = 10f, born;

        public void Begin(Vector2 velocity, float radiusX, float radiusY)
        {
            vel = velocity; rx = radiusX; ry = radiusY; born = Time.time;
        }

        void Update()
        {
            if (vel != Vector2.zero) transform.position += (Vector3)(vel * Time.deltaTime);
            if (Time.time - born < 0.25f) return;   // the burst gets a beat before it bites
            Player hero;
            if (RotGardens.HeroIn((Vector2)transform.position + new Vector2(0f, 6f), rx, ry, out hero)) RotGardens.Daze(gameObject, hero);
        }
    }

    /// <summary>On every Rot Gardens room: while a fight is on in it, spore drifts float across it now and then.</summary>
    public class RotRoom : MonoBehaviour
    {
        float next;

        public void Reset() { next = 0f; }

        void Update()
        {
            if (RotGardens.Drift == null || !ModUtil.DoorsLocked()) { next = 0f; return; }
            Room room = null;
            try { room = SystemLevel.GetCurrentRoom(); } catch { }
            if (room == null || room.gameObject != gameObject) return;
            if (next <= 0f) { next = Time.time + RotGardens.DriftEvery * 0.5f; return; }
            if (Time.time < next) return;
            next = Time.time + RotGardens.DriftEvery + UnityEngine.Random.value * RotGardens.DriftJitter;
            SendDrift(room);
        }

        static void SendDrift(Room room)
        {
            List<Vector2> pts = null;
            try { pts = room.GetRoomBounds(); } catch { }
            if (pts == null || pts.Count < 3) return;
            float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue;
            foreach (var p in pts) { x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x); y0 = Mathf.Min(y0, p.y); y1 = Mathf.Max(y1, p.y); }
            bool fromLeft = UnityEngine.Random.value < 0.5f;
            for (int i = 0; i < 10; i++)
            {
                var at = new Vector2(fromLeft ? x0 + 14f : x1 - 14f, Mathf.Lerp(y0 + 12f, y1 - 12f, UnityEngine.Random.value));
                bool inside = true;
                try { inside = room.IsPointInRoom(at); } catch { }
                if (!inside) continue;
                var g = SystemPool.Spawn(RotGardens.Drift, at);
                if (g == null) return;
                var c = g.GetComponent<SporeCloud>() ?? g.AddComponent<SporeCloud>();
                c.Begin(new Vector2((fromLeft ? 1f : -1f) * RotGardens.DriftSpeed, (UnityEngine.Random.value - 0.5f) * 4f), RotGardens.DriftRx, RotGardens.DriftRy);
                return;
            }
        }
    }
}
#endif
