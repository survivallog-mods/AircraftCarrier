using System;
using System.Collections.Generic;
using GameCore.HotUpdate.Battle.Logic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SurvivalLog.AircraftCarrier;

/// <summary>
/// R-360 海王星巡航导弹垂发弹道（纯托管列表驱动，零动态 IL2CPP MonoBehaviour 注入，彻底根除发射卡死/闪退）：
/// Mk-41 井口冷发射+官方浓烟 → 高空点火压头 → 地面军用十字瞄准圈平稳收紧锁定 → 官方重型爆破。
/// </summary>
internal static class VlsMissileFx
{
    private const float ColdLaunchDur = 1.05f;
    private const float ColdClimbHeight = 3.2f;
    private const float IgniteEndDur = 1.65f;
    private const int MaxActiveMissiles = 6;

    private sealed class MissileInstance
    {
        public GameObject Go;
        public Transform Tr, ExhaustFlare, ReticleTr;
        public MeshRenderer ReticleMr;
        public Zombie Target;
        public Vector3 StartPos, IgnitePos, LastTargetPos, ReticlePos;
        public float Elapsed, CruiseDur, ArcHeight, Radius, SmokeAcc;
        public int Damage;
        public bool Ignited;
    }

    private static readonly List<MissileInstance> Active = new();

    internal static void Launch(Vector3 muzzlePos, Zombie target, Vector3 targetPos, int damage, float radius)
    {
        try
        {
            if (Active.Count >= MaxActiveMissiles)
            {
                CleanupMissile(Active[0]);
                Active.RemoveAt(0);
            }

            var tpl = CarrierModelSupply.MissileTemplate;
            GameObject go;
            if (tpl != null)
            {
                go = Object.Instantiate(tpl)?.TryCast<GameObject>();
                if (go != null) CarrierModelSupply.ApplyMissileMaterials(go);
            }
            else go = null;

            if (go == null)
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                var col = go.GetComponent<Collider>();
                if (col != null) Object.Destroy(col);
                go.transform.localScale = new Vector3(0.14f, 0.35f, 0.14f);
            }
            go.name = "AC_VlsMissile";
            go.transform.position = muzzlePos;
            go.transform.rotation = Quaternion.LookRotation(Vector3.up);

            Transform nozzle = null;
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                if (t != null && t.name == "Tail_Nozzle") { nozzle = t; break; }

            var flare = GameObject.CreatePrimitive(PrimitiveType.Quad);
            flare.name = "AC_TailFlare";
            var fc = flare.GetComponent<Collider>();
            if (fc != null) Object.Destroy(fc);
            flare.transform.SetParent(nozzle != null ? nozzle : go.transform, false);
            flare.transform.localPosition = nozzle != null ? Vector3.zero : new Vector3(0f, 0f, -0.46f);
            flare.transform.localScale = Vector3.one * 0.26f;
            var fmr = flare.GetComponent<MeshRenderer>();
            if (CarrierModelSupply.FxGlowMat != null)
            {
                fmr.sharedMaterial = CarrierModelSupply.FxGlowMat;
                DroneWeaponFx.SetTint(fmr, new Color(1.0f, 0.80f, 0.30f, 0.95f));
            }
            DroneWeaponFx.RegisterBillboard(flare.transform);

            var dist = Vector3.Distance(muzzlePos, targetPos);
            var reticlePos = new Vector3(targetPos.x, targetPos.y + 0.08f, targetPos.z);
            var m = new MissileInstance
            {
                Go = go,
                Tr = go.transform,
                ExhaustFlare = flare.transform,
                Target = target,
                StartPos = muzzlePos,
                IgnitePos = muzzlePos + Vector3.up * ColdClimbHeight,
                LastTargetPos = targetPos,
                ReticlePos = reticlePos,
                Damage = damage,
                Radius = Mathf.Max(1.0f, radius),
                CruiseDur = Mathf.Clamp(dist / 9.2f + 0.90f, 1.40f, 2.50f),
                ArcHeight = Mathf.Clamp(5.8f + dist * 0.24f, 6.2f, 10.8f)
            };

            SpawnTacticalReticle(m, reticlePos);
            CarrierAudio.PlayVlsLaunch(muzzlePos);
            DroneWeaponFx.SpawnMuzzleFlash(muzzlePos + Vector3.up * 0.08f, Vector3.up, new Color(1f, 0.80f, 0.36f, 0.95f), 0.72f);
            DroneWeaponFx.SpawnLaunchSmoke(muzzlePos);

            Active.Add(m);
            AircraftCarrierPlugin.Trace($"[AC] VLS launch dist={dist:F1}m dmg={damage} rad={m.Radius:F1}");
        }
        catch (Exception e) { AircraftCarrierPlugin.Trace("[AC] VLS launch err: " + e.Message); }
    }

    private static void SpawnTacticalReticle(MissileInstance m, Vector3 groundPos)
    {
        try
        {
            var mat = CarrierModelSupply.FxReticleMat;
            if (mat == null) return;
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "AC_TargetReticle";
            var col = go.GetComponent<Collider>(); if (col != null) Object.Destroy(col);
            go.transform.position = groundPos;
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = Vector3.one * (m.Radius * 1.15f);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            DroneWeaponFx.SetTint(mr, new Color(1f, 0.42f, 0.22f, 0.88f));
            m.ReticleTr = go.transform;
            m.ReticleMr = mr;
        }
        catch { }
    }

    internal static void Tick(float rawDt)
    {
        if (Active.Count == 0) return;
        var dt = Mathf.Clamp(rawDt, 0f, 0.1f);
        if (dt <= 0f) return;

        for (var i = Active.Count - 1; i >= 0; i--)
        {
            var m = Active[i];
            if (m == null || m.Go == null || m.Tr == null)
            {
                CleanupMissile(m);
                Active.RemoveAt(i);
                continue;
            }
            try
            {
                if (StepMissile(m, dt))
                {
                    Active.RemoveAt(i);
                    Detonate(m);
                }
            }
            catch (Exception e)
            {
                AircraftCarrierPlugin.Trace("[AC] VLS tick err: " + e.Message);
                Active.RemoveAt(i);
                CleanupMissile(m);
            }
        }
    }

    private static bool StepMissile(MissileInstance m, float dt)
    {
        m.Elapsed += dt;

        if (m.Target != null && CarrierWorldCache.TryGetPosition(m.Target, out var livePos))
            m.LastTargetPos = livePos;

        var totalProg = Mathf.Clamp01(m.Elapsed / (ColdLaunchDur + m.CruiseDur));
        UpdateReticle(m, dt, totalProg);

        if (m.Elapsed <= ColdLaunchDur)
        {
            var s = m.Elapsed / ColdLaunchDur;
            var ease = 1f - (1f - s) * (1f - s);
            m.Tr.position = new Vector3(m.StartPos.x, m.StartPos.y + ColdClimbHeight * ease, m.StartPos.z);
            m.Tr.rotation = Quaternion.LookRotation(Vector3.up);
            if (m.ExhaustFlare != null) m.ExhaustFlare.localScale = Vector3.one * (0.20f + 0.16f * s);

            m.SmokeAcc += dt;
            if (m.SmokeAcc >= 0.065f)
            {
                m.SmokeAcc = 0f;
                DroneWeaponFx.SpawnSoftSmoke(m.StartPos + new Vector3(UnityEngine.Random.Range(-0.18f, 0.18f), 0.14f, UnityEngine.Random.Range(-0.18f, 0.18f)),
                    0.26f, 0.95f, 1.10f, new Color(0.90f, 0.89f, 0.86f, 0.48f), riseSpeed: 0.45f);
                DroneWeaponFx.SpawnSoftSmoke(m.Tr.position - Vector3.up * 0.42f,
                    0.18f, 0.68f, 0.95f, new Color(0.92f, 0.90f, 0.88f, 0.48f), riseSpeed: 0.30f);
            }
            return false;
        }

        if (!m.Ignited)
        {
            m.Ignited = true;
            DroneWeaponFx.SpawnIgnitionFlash(m.IgnitePos - Vector3.up * 0.32f);
            DroneWeaponFx.SpawnSoftSmoke(m.IgnitePos - Vector3.up * 0.32f, 0.34f, 1.25f, 1.15f,
                new Color(0.94f, 0.92f, 0.88f, 0.60f), riseSpeed: 0.22f);
            AircraftCarrierPlugin.Trace("[AC] VLS ignite ok");
        }

        var totalCruise = m.Elapsed - ColdLaunchDur;
        var t = Mathf.Clamp01(totalCruise / m.CruiseDur);
        var accelT = Mathf.Pow(t, 1.55f);
        var p0 = m.IgnitePos;
        var p1 = m.IgnitePos + Vector3.up * (m.ArcHeight * 0.55f);
        var p2 = new Vector3(m.LastTargetPos.x, m.LastTargetPos.y + m.ArcHeight * 0.72f, m.LastTargetPos.z);
        var p3 = m.LastTargetPos;

        var u = 1f - accelT;
        var pos = u * u * u * p0 + 3f * u * u * accelT * p1 + 3f * u * accelT * accelT * p2 + accelT * accelT * accelT * p3;
        var dir = pos - m.Tr.position;
        if (dir.sqrMagnitude > 0.0004f)
            m.Tr.rotation = Quaternion.Slerp(m.Tr.rotation, Quaternion.LookRotation(dir.normalized), Mathf.Clamp01(dt * (m.Elapsed < IgniteEndDur ? 5.5f : 12f)));
        m.Tr.position = pos;

        if (m.ExhaustFlare != null)
        {
            var pulse = 0.92f + 0.36f * Mathf.Sin(m.Elapsed * 42f);
            m.ExhaustFlare.localScale = Vector3.one * (0.48f * pulse);
        }

        m.SmokeAcc += dt;
        if (m.SmokeAcc >= 0.036f)
        {
            m.SmokeAcc = 0f;
            DroneWeaponFx.SpawnSoftSmoke(pos - m.Tr.forward * 0.48f, 0.16f, 0.64f, 1.10f,
                new Color(0.92f, 0.90f, 0.88f, 0.50f), riseSpeed: 0.18f);
        }

        return t >= 1f;
    }

    private static void UpdateReticle(MissileInstance m, float dt, float progress)
    {
        if (m.ReticleTr == null) return;
        var want = new Vector3(m.LastTargetPos.x, m.LastTargetPos.y + 0.08f, m.LastTargetPos.z);
        m.ReticlePos = Vector3.Lerp(m.ReticlePos, want, Mathf.Clamp01(dt * 5.2f));
        m.ReticleTr.position = m.ReticlePos;
        m.ReticleTr.rotation = Quaternion.Euler(90f, m.Elapsed * 32f, 0f);
        var scaleMul = Mathf.Lerp(1.18f, 0.78f, progress);
        m.ReticleTr.localScale = Vector3.one * (m.Radius * scaleMul);
        if (m.ReticleMr != null)
        {
            var pulse = 0.78f + 0.20f * Mathf.Sin(m.Elapsed * 7.5f);
            DroneWeaponFx.SetTint(m.ReticleMr, new Color(1f, Mathf.Lerp(0.38f, 0.72f, progress), 0.22f, pulse));
        }
    }

    private static void Detonate(MissileInstance m)
    {
        try
        {
            CleanupMissile(m);
            var hits = CarrierCombatHelper.DamageArea(m.LastTargetPos, m.Radius, m.Damage, 0.60f);
            CarrierAudio.PlayVlsBoom(m.LastTargetPos);
            DroneWeaponFx.SpawnExplosion(m.LastTargetPos, m.Radius, large: true);
            AircraftCarrierPlugin.Trace($"[AC] VLS detonate hits={hits} dmg={m.Damage}");
        }
        catch (Exception e) { AircraftCarrierPlugin.Trace("[AC] VLS detonate err: " + e.Message); }
    }

    private static void CleanupMissile(MissileInstance m)
    {
        if (m == null) return;
        if (m.ExhaustFlare != null) DroneWeaponFx.UnregisterBillboard(m.ExhaustFlare);
        if (m.ReticleTr != null) { Object.Destroy(m.ReticleTr.gameObject); m.ReticleTr = null; }
        if (m.Go != null) { Object.Destroy(m.Go); m.Go = null; }
    }

    internal static void ClearAll()
    {
        for (var i = Active.Count - 1; i >= 0; i--) CleanupMissile(Active[i]);
        Active.Clear();
    }
}
