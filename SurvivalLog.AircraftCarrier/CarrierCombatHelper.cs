using System;
using System.Collections.Generic;
using GameCore.HotUpdate.Battle.Logic;
using UnityEngine;

namespace SurvivalLog.AircraftCarrier;

/// <summary>统一伤害结算（全部走官方 Zombie.TakeHpDamage 确保死亡与波次击杀记账）+ 燃烧弹地面灼烧 DoT。</summary>
internal static class CarrierCombatHelper
{
    private sealed class BurnZone
    {
        public Vector3 Center;
        public float Radius;
        public float Dps;
        public float Remaining;
        public float TickAcc;
        public GameObject Visual;
    }

    private static readonly List<BurnZone> Zones = new();
    private const float BurnTickInterval = 0.5f;

    internal static void DamageSingle(Zombie z, int damage)
    {
        if (z == null || damage <= 0) return;
        try
        {
            if (z.IsDead) return;
            z.TakeHpDamage(damage, 1f);
        }
        catch { }
    }

    internal static int DamageArea(Vector3 center, float radius, int damage, float edgeRatio = 0.65f)
    {
        if (damage <= 0 || radius <= 0.01f) return 0;
        CarrierWorldCache.EnsureFresh(0.05f);
        var r2 = radius * radius;
        var hits = 0;
        for (var i = 0; i < CarrierWorldCache.LiveZombies.Count; i++)
        {
            var z = CarrierWorldCache.LiveZombies[i];
            if (z == null) continue;
            try
            {
                if (z.IsDead) continue;
                var p = CarrierWorldCache.ZombiePos[i];
                var dx = p.x - center.x;
                var dz = p.z - center.z;
                var d2 = dx * dx + dz * dz;
                if (d2 > r2) continue;
                var t = Mathf.Clamp01(Mathf.Sqrt(d2) / radius);
                var dmg = Mathf.Max(1, Mathf.RoundToInt(damage * Mathf.Lerp(1f, edgeRatio, t)));
                z.TakeHpDamage(dmg, 1f);
                hits++;
            }
            catch { }
        }
        return hits;
    }

    internal static void SpawnBurnZone(Vector3 center, float radius, float dps, float duration)
    {
        if (duration <= 0f || dps <= 0f) return;
        if (Zones.Count >= 18)
        {
            var old = Zones[0];
            if (old.Visual != null) UnityEngine.Object.Destroy(old.Visual);
            Zones.RemoveAt(0);
        }
        var vis = DroneWeaponFx.SpawnBurnFlames(center, radius, duration);
        Zones.Add(new BurnZone
        {
            Center = center,
            Radius = radius,
            Dps = dps,
            Remaining = duration,
            TickAcc = 0.1f,
            Visual = vis
        });
    }

    internal static void TickBurns(float dt)
    {
        if (Zones.Count == 0 || dt <= 0f) return;
        for (var i = Zones.Count - 1; i >= 0; i--)
        {
            var z = Zones[i];
            z.Remaining -= dt;
            z.TickAcc -= dt;
            if (z.TickAcc <= 0f)
            {
                z.TickAcc = BurnTickInterval;
                var tickDmg = Mathf.Max(1, Mathf.RoundToInt(z.Dps * BurnTickInterval));
                DamageArea(z.Center, z.Radius, tickDmg, 1f);
            }
            if (z.Remaining <= 0f)
            {
                if (z.Visual != null) UnityEngine.Object.Destroy(z.Visual);
                Zones.RemoveAt(i);
            }
        }
    }

    internal static void ClearAll()
    {
        for (var i = 0; i < Zones.Count; i++)
            if (Zones[i].Visual != null) UnityEngine.Object.Destroy(Zones[i].Visual);
        Zones.Clear();
    }
}
