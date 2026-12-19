#if CHAOS_NEXT
using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using CrawlFurther.Util;

namespace CrawlFurther.Game
{
    /// <summary>
    /// The shop on a chaos game's first floor, right by the start, so the head start's gold can be spent at once
    /// (the owner, 2026-11-27).
    ///
    /// How the game builds a floor (MapGenerator.CoroutineBuildMap): the start room (on the first floor, the room the
    /// players fight in to decide the first hero), then a chain of rooms from it to the stairs, then side rooms off
    /// that chain, and last of all the shop, put on a free door somewhere at least a few rooms in
    /// (CoroutineSpawnRoomRandomlyOnMap with the store prefab).
    ///
    /// On a chaos game's first floor:
    ///  - the first room built off the start room (past any corridor) is remembered as the first room;
    ///  - no side rooms grow off it, so its spare doors stay free;
    ///  - the shop goes on one of those doors (the game's own door and overlap tests). If none fits, the room after it
    ///    is tried, then the game's own placement, so a floor always gets its shop;
    ///  - the first room gets no monster statues, no monster pentagrams (enemy spawners) and no door-lock puzzle.
    ///    Traps and everything else are as usual.
    /// The chain carries on past the first room to the stairs as usual, so the floor has its other rooms and nothing
    /// leads only to the shop.
    /// </summary>
    public static class ChaosShop
    {
        public static bool Enabled = true;

        static bool s_active;
        static bool s_tried;
        static bool s_bypass;
        internal static Room s_first;

        /// <summary>The first room of this chaos first floor, or null when the rule is not on for this floor.</summary>
        public static Room FirstRoom { get { return s_active ? s_first : null; } }

        internal static void OnMapStart()
        {
            s_first = null;
            s_tried = false;
            s_active = false;
            try
            {
                s_active = Enabled && ChaosMode.Active && SystemGame.GetLevel() <= 1 && !SystemMenu.GetAttractMode();
            }
            catch { s_active = false; }
            if (s_active) FurtherCore.Log.LogInfo("Chaos shop: the first floor puts the shop by the first room");
        }

        internal static void OnRoomSpawned(MapGenerator mg, Room fromRoom, Room room)
        {
            if (!s_active || room == null || fromRoom == null) return;
            if (R.Get<Room>(mg, "m_finalRoom") != null) return;          // only while the chain to the stairs is built
            var root = mg.GetRootRoom();
            if (s_first == null && fromRoom == root) s_first = room;
            else if (s_first != null && s_first.m_corridor && fromRoom == s_first) s_first = room;  // past a corridor
        }

        internal static bool BlockBranch(MapGenerator mg)
        {
            if (!s_active || s_first == null || s_first.m_corridor) return false;
            if (R.Get<Room>(mg, "m_finalRoom") == null) return false;     // the chain itself may go on from it
            return R.Get<Room>(mg, "m_currentRoom") == s_first;
        }

        static readonly System.Reflection.MethodInfo s_rayTest = AccessTools.Method(typeof(MapGenerator), "DoorRayTest");
        static readonly System.Reflection.MethodInfo s_bodyTest = AccessTools.Method(typeof(MapGenerator), "CoroutineRoomBodyCollidedTest");
        static readonly System.Reflection.MethodInfo s_randomly = AccessTools.Method(typeof(MapGenerator), "CoroutineSpawnRoomRandomlyOnMap");

        internal static bool TakeOver(MapGenerator mg, Room prefab, int minDepth, int minFromStart, ref IEnumerator result)
        {
            if (s_bypass || !s_active || s_tried || s_first == null || s_first.m_corridor) return false;
            global::Environment env = R.Get<global::Environment>(mg, "m_environment");
            if (env == null || prefab != env.GetRoomStore()) return false;
            s_tried = true;
            result = PlaceShop(mg, prefab, minDepth, minFromStart);
            return true;
        }

        static IEnumerator PlaceShop(MapGenerator mg, Room prefab, int minDepth, int minFromStart)
        {
            var tries = new List<Room> { s_first };
            foreach (var d in s_first.m_doors)
                if (d.m_room != null && d.m_room != mg.GetRootRoom() && !d.m_room.m_isPowerupRoom && !d.m_room.m_corridor) tries.Add(d.m_room);
            Room shop = null;
            Room at = null;
            foreach (var room in tries)
            {
                if (shop != null) break;
                var doors = new List<DoorData>(room.m_doors);
                doors.Shuffle();
                foreach (var door in doors)
                {
                    if (door.m_room != null || prefab.FindDoor(door.GetOppositeDirection()) == null) continue;
                    bool blocked = false;
                    try { blocked = (bool)s_rayTest.Invoke(mg, new object[] { room, door }); }
                    catch (Exception e) { FurtherCore.Log.LogWarning("Chaos shop: door test: " + e.Message); blocked = true; }
                    if (blocked) continue;
                    IEnumerator test = null;
                    try { test = (IEnumerator)s_bodyTest.Invoke(mg, new object[] { prefab, room, door }); }
                    catch (Exception e) { FurtherCore.Log.LogWarning("Chaos shop: overlap test: " + e.Message); }
                    if (test == null) continue;
                    yield return Singleton<SystemLevel>.Get.StartCoroutine(test);
                    if (R.Get<bool>(mg, "m_bodyCollided")) continue;
                    shop = mg.SpawnFromDoor(prefab, room, door);
                    if (shop != null) { at = room; break; }
                }
            }
            if (shop != null)
            {
                bool filled = mg.GetPowerupRoomData().SpawnPowerupRoom(shop);
                R.Set(mg, "m_hasPowerupRoom", filled);
                FurtherCore.Log.LogInfo("Chaos shop: shop on " + at.name + (at == s_first ? " (the first room)" : " (the room after the first)")
                                        + (filled ? "" : ", but its stock did not fill"));
                yield break;
            }
            FurtherCore.Log.LogWarning("Chaos shop: no free door by the first room fits the shop; the game places it");
            IEnumerator game = null;
            s_bypass = true;
            try { game = (IEnumerator)s_randomly.Invoke(mg, new object[] { prefab, minDepth, minFromStart }); }
            finally { s_bypass = false; }
            if (game != null) yield return Singleton<SystemLevel>.Get.StartCoroutine(game);
        }

        public static void SelfCheck(Action<string> bad)
        {
            if (s_rayTest == null) bad("chaos shop: MapGenerator.DoorRayTest missing");
            if (s_bodyTest == null) bad("chaos shop: MapGenerator.CoroutineRoomBodyCollidedTest missing");
            if (s_randomly == null) bad("chaos shop: MapGenerator.CoroutineSpawnRoomRandomlyOnMap missing");
            foreach (var f in new[] { "m_finalRoom", "m_currentRoom", "m_bodyCollided", "m_hasPowerupRoom", "m_environment" })
                if (AccessTools.Field(typeof(MapGenerator), f) == null) bad("chaos shop: MapGenerator." + f + " missing");
            if (AccessTools.Field(typeof(SystemLevel), "m_prefabStatues") == null) bad("chaos shop: SystemLevel.m_prefabStatues missing");
            if (AccessTools.Method(typeof(Room), "SpawnProps", new[] { typeof(SpawnGroup), typeof(int) }) == null) bad("chaos shop: Room.SpawnProps missing");
        }
    }

    [HarmonyPatch(typeof(MapGenerator), "Start")]
    static class Patch_ChaosShopMapStart
    {
        static void Prefix() { try { ChaosShop.OnMapStart(); } catch (Exception e) { FurtherCore.Log.LogError("Chaos shop: " + e); } }
    }

    [HarmonyPatch(typeof(MapGenerator), "SpawnFromDoor")]
    static class Patch_ChaosShopRoomSpawned
    {
        static void Postfix(MapGenerator __instance, Room fromRoom, Room __result)
        {
            try { ChaosShop.OnRoomSpawned(__instance, fromRoom, __result); }
            catch (Exception e) { FurtherCore.Log.LogError("Chaos shop: " + e); }
        }
    }

    [HarmonyPatch(typeof(MapGenerator), "IncrementCurrentDoor")]
    static class Patch_ChaosShopNoBranches
    {
        static bool Prefix(MapGenerator __instance, ref bool __result)
        {
            try { if (ChaosShop.BlockBranch(__instance)) { __result = false; return false; } }
            catch (Exception e) { FurtherCore.Log.LogError("Chaos shop: " + e); }
            return true;
        }
    }

    [HarmonyPatch(typeof(MapGenerator), "CoroutineSpawnRoomRandomlyOnMap")]
    static class Patch_ChaosShopPlace
    {
        static bool Prefix(MapGenerator __instance, Room prefab, int minDepth, int minFromStart, ref IEnumerator __result)
        {
            try { if (ChaosShop.TakeOver(__instance, prefab, minDepth, minFromStart, ref __result)) return false; }
            catch (Exception e) { FurtherCore.Log.LogError("Chaos shop: " + e); }
            return true;
        }
    }

    [HarmonyPatch(typeof(Room), "SpawnEnemySpawners")]
    static class Patch_ChaosShopNoPentagrams
    {
        [HarmonyPriority(Priority.First)]
        static bool Prefix(Room __instance, ref int __result)
        {
            if (__instance != null && __instance == ChaosShop.FirstRoom) { __result = 0; return false; }
            return true;
        }
    }

    [HarmonyPatch(typeof(Room), "SpawnProps", new[] { typeof(SpawnGroup), typeof(int) })]
    static class Patch_ChaosShopNoStatues
    {
        static bool Prefix(Room __instance, SpawnGroup group, ref int __result)
        {
            if (__instance == null || __instance != ChaosShop.FirstRoom || group == null) return true;
            var lvl = Singleton<SystemLevel>.Get;
            if (lvl == null || R.Get<SpawnGroup>(lvl, "m_prefabStatues") != group) return true;
            __result = 0;
            return false;
        }
    }

    [HarmonyPatch(typeof(SystemLevel), "SpawnRoomContent")]
    static class Patch_ChaosShopNoLocks
    {
        // the door-lock puzzle needs a room that has gone a while without one: say the first room hasn't
        static void Prefix(Room room, ref int __state)
        {
            __state = -1;
            if (room == null || room != ChaosShop.FirstRoom || SystemGame.RoomStats == null) return;
            __state = SystemGame.RoomStats.m_roomsSinceLocks;
            SystemGame.RoomStats.m_roomsSinceLocks = 0;
        }

        static void Postfix(int __state)
        {
            if (__state >= 0 && SystemGame.RoomStats != null) SystemGame.RoomStats.m_roomsSinceLocks = __state;
        }
    }
}
#endif
