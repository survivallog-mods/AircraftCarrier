using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SurvivalLog.AircraftCarrier;

/// <summary>纯托管驱动的物理导弹/高爆爆炸特效控制器（原生 8 层 ParticleSystem Prefab + 指数衰减爆闪点光源）。</summary>
internal static class MissileExplosionFx
{
    private const int MaxActiveExplosions = 12;

    private sealed class ExplosionItem
    {
        public GameObject Go;
        public Light BlastLight;
        public float Elapsed;
        public float LightDuration;
        public float TotalDuration;
        public float PeakIntensity;
    }

    private static readonly List<ExplosionItem> Active = new();

    internal static bool Spawn(Vector3 center, float radius, bool large)
    {
        var tpl = CarrierModelSupply.MissileExplosionTemplate;
        if (tpl == null) return false;

        try
        {
            if (Active.Count >= MaxActiveExplosions)
            {
                DestroyItem(Active[0]);
                Active.RemoveAt(0);
            }

            var go = Object.Instantiate(tpl)?.TryCast<GameObject>();
            if (go == null) return false;
            go.name = large ? "AC_MissileExplosion" : "AC_ShellExplosion";
            go.transform.position = center + Vector3.up * 0.04f;
            go.transform.rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);

            var scale = large
                ? Mathf.Clamp(radius / 4.6f, 0.88f, 1.45f)
                : Mathf.Clamp(radius / 4.2f, 0.42f, 0.78f);
            go.transform.localScale = Vector3.one * scale;

            // 确保全部子 ParticleSystem 从 0 帧可靠播放
            var systems = go.GetComponentsInChildren<ParticleSystem>(true);
            for (var i = 0; i < systems.Length; i++)
            {
                var ps = systems[i];
                if (ps == null) continue;
                ps.Clear(false);
                ps.Play(false);
            }

            Light light = null;
            try
            {
                var lightGo = new GameObject("AC_BlastLight");
                lightGo.transform.SetParent(go.transform, false);
                lightGo.transform.localPosition = new Vector3(0f, 0.95f, 0f);
                light = lightGo.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(1.0f, 0.74f, 0.36f);
                light.range = Mathf.Max(6f, radius * 2.8f);
                light.intensity = large ? 14f : 7.5f;
                light.shadows = LightShadows.None;
            }
            catch { }

            Active.Add(new ExplosionItem
            {
                Go = go,
                BlastLight = light,
                Elapsed = 0f,
                LightDuration = large ? 0.40f : 0.28f,
                TotalDuration = large ? 5.8f : 4.2f,
                PeakIntensity = large ? 14f : 7.5f
            });
            return true;
        }
        catch (Exception e)
        {
            AircraftCarrierPlugin.Trace("[AC] MissileExplosionFx.Spawn: " + e.Message);
            return false;
        }
    }

    internal static void Tick(float rawDt)
    {
        if (Active.Count == 0) return;
        var dt = Mathf.Clamp(rawDt, 0f, 0.1f);
        if (dt <= 0f) return;

        for (var i = Active.Count - 1; i >= 0; i--)
        {
            var it = Active[i];
            if (it == null || it.Go == null)
            {
                Active.RemoveAt(i);
                continue;
            }
            it.Elapsed += dt;
            if (it.BlastLight != null)
            {
                if (it.Elapsed < it.LightDuration)
                {
                    var t = Mathf.Clamp01(it.Elapsed / it.LightDuration);
                    it.BlastLight.intensity = it.PeakIntensity * Mathf.Pow(1f - t, 2.4f);
                }
                else
                {
                    it.BlastLight.intensity = 0f;
                    it.BlastLight.enabled = false;
                    it.BlastLight = null;
                }
            }
            if (it.Elapsed >= it.TotalDuration)
            {
                DestroyItem(it);
                Active.RemoveAt(i);
            }
        }
    }

    internal static void ClearAll()
    {
        for (var i = Active.Count - 1; i >= 0; i--) DestroyItem(Active[i]);
        Active.Clear();
    }

    private static void DestroyItem(ExplosionItem it)
    {
        if (it?.Go != null) Object.Destroy(it.Go);
    }
}
