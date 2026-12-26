using System.Collections.Generic;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using Il2CppInterop.Runtime;
using UnityEngine;

namespace SurvivalLog.AircraftCarrier;

/// <summary>0.15s 节流缓存全场活丧尸位置，供航母 VLS 与 8 架无人机共享。</summary>
internal static class CarrierWorldCache
{
    internal static readonly List<Zombie> LiveZombies = new();
    internal static readonly List<Vector3> ZombiePos = new();

    private static string _worldKey;
    private static int _lastFrame = -1;
    private static float _lastTime = -999f;

    internal static void EnsureFresh(float maxAge = 0.15f)
    {
        if (!BaseSingleton<BattleLogicWorld>.IsInstanceCreated) { Clear(); return; }
        var wk = WorldGeneration.Key;
        if (wk != _worldKey) { _worldKey = wk; _lastFrame = -1; _lastTime = -999f; Clear(); }
        var frame = Time.frameCount;
        var now = Time.unscaledTime;
        if (frame == _lastFrame || now - _lastTime < maxAge) return;
        _lastFrame = frame;
        _lastTime = now;
        Clear();

        var all = BaseSingleton<BattleLogicWorld>.Instance?._AgentManager?.GetAllAgent();
        if (all == null) return;
        var tcType = Il2CppType.From(typeof(TransformComponent));
        for (var i = 0; i < all.Count; i++)
        {
            try
            {
                var a = all[i];
                if (a == null || a.IsDead) continue;
                var z = a.TryCast<Zombie>();
                if (z == null) continue;
                var dict = z.agentComponentDictionary;
                if (dict == null) continue;
                var tc = dict.TryGetValue(tcType, out var raw) ? raw?.TryCast<TransformComponent>() : null;
                if (tc == null) continue;
                LiveZombies.Add(z);
                ZombiePos.Add(tc.Position);
            }
            catch { }
        }
    }

    internal static Zombie FindNearest(Vector3 origin, float maxRange, out Vector3 hitPos)
    {
        EnsureFresh();
        var best = ScanNearest(origin, maxRange, out hitPos);
        if (best == null && Time.frameCount != _lastFrame)
        {
            EnsureFresh(0f);
            best = ScanNearest(origin, maxRange, out hitPos);
        }
        return best;
    }

    internal static Zombie FindBestAirborneTarget(Vector3 carrierCenter, Vector3 dronePos, float maxCarrierRange, out Vector3 hitPos)
    {
        EnsureFresh();
        var best = ScanBestAirborne(carrierCenter, dronePos, maxCarrierRange, out hitPos);
        if (best == null && Time.frameCount != _lastFrame)
        {
            EnsureFresh(0f);
            best = ScanBestAirborne(carrierCenter, dronePos, maxCarrierRange, out hitPos);
        }
        return best;
    }

    private static Zombie ScanNearest(Vector3 origin, float maxRange, out Vector3 hitPos)
    {
        hitPos = Vector3.zero;
        var bestD2 = maxRange * maxRange;
        Zombie best = null;
        for (var i = 0; i < LiveZombies.Count; i++)
        {
            var z = LiveZombies[i];
            if (z == null || z.IsDead) continue;
            var p = ZombiePos[i];
            var dx = p.x - origin.x;
            var dz = p.z - origin.z;
            var d2 = dx * dx + dz * dz;
            if (d2 <= bestD2)
            {
                bestD2 = d2;
                best = z;
                hitPos = p;
            }
        }
        return best;
    }

    private static Zombie ScanBestAirborne(Vector3 carrierCenter, Vector3 dronePos, float maxCarrierRange, out Vector3 hitPos)
    {
        hitPos = Vector3.zero;
        var maxCarrierD2 = maxCarrierRange * maxCarrierRange;
        var bestDroneD2 = float.MaxValue;
        Zombie best = null;
        for (var i = 0; i < LiveZombies.Count; i++)
        {
            var z = LiveZombies[i];
            if (z == null || z.IsDead) continue;
            var p = ZombiePos[i];
            var cdx = p.x - carrierCenter.x;
            var cdz = p.z - carrierCenter.z;
            if (cdx * cdx + cdz * cdz > maxCarrierD2) continue;
            var ddx = p.x - dronePos.x;
            var ddz = p.z - dronePos.z;
            var dd2 = ddx * ddx + ddz * ddz;
            if (dd2 < bestDroneD2)
            {
                bestDroneD2 = dd2;
                best = z;
                hitPos = p;
            }
        }
        return best;
    }

    internal static bool TryGetPosition(Zombie z, out Vector3 pos)
    {
        pos = Vector3.zero;
        if (z == null || z.IsDead) return false;
        try
        {
            var dict = z.agentComponentDictionary;
            if (dict == null) return false;
            var tc = dict.TryGetValue(Il2CppType.From(typeof(TransformComponent)), out var raw)
                ? raw?.TryCast<TransformComponent>() : null;
            if (tc == null) return false;
            pos = tc.Position;
            return true;
        }
        catch { return false; }
    }

    private static void Clear()
    {
        LiveZombies.Clear();
        ZombiePos.Clear();
    }
}
