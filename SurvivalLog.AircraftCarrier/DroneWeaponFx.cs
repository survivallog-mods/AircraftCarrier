using System;
using System.Collections.Generic;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SurvivalLog.AircraftCarrier;

/// <summary>
/// 纯托管驱动的战斗特效工厂（零动态 IL2CPP MonoBehaviour 注入/销毁，杜绝 CoreCLR 0xc0000005）：
/// 官方粒子 Prefab 统一用 BattleResource.StorePrefab 归还对象池，所有飞弹/烟雾/公告板由 AcTicker 单点驱动。
/// </summary>
internal static class DroneWeaponFx
{
    private const string FxExplodeSmall = "Assets/RuntimeAssets/Prefabs/FX/FX_TD_TrapExplode_01";
    private const string FxExplodeBig   = "Assets/RuntimeAssets/Prefabs/FX/FX_TD_TrapExplode_03";
    private const string FxGrenadeBoom  = "Assets/RuntimeAssets/Prefabs/FX/FX_Grenade_Explosive_Toss_01";
    private const string FxMolotovBurn  = "Assets/RuntimeAssets/Prefabs/FX/FX_Molotov_Burn";
    private const string FxMolotovFly   = "Assets/RuntimeAssets/Prefabs/FX/FX_Molotov_Fly";
    private const string FxFireCluster  = "Assets/RuntimeAssets/Prefabs/FX/FX_FireCluster_01";
    private const string FxSparks       = "Assets/RuntimeAssets/Prefabs/FX/Sparks_VFX_Parent";
    private const string FxHit          = "Assets/RuntimeAssets/Prefabs/FX/HitEffect";

    private const int MaxTimedFx = 36;
    private const int MaxFadePuffs = 44;
    private const int MaxFlights = 48;

    private sealed class TimedFxItem { public GameObject Go; public float Remaining; public bool Pooled; public Vector3 OrigScale; }
    private sealed class FadePuffItem { public GameObject Go; public Transform Tr; public MeshRenderer Mr; public float Elapsed, Duration, S0, S1, Rise, Roll; public Color Tint; }
    private sealed class FlightItem { public GameObject Go; public Transform Tr; public Vector3 Start, End; public float Elapsed, Duration, Arc, SmokeAcc; public bool SmokeTrail; public Action OnArrive; }

    private static readonly HashSet<string> TracedPaths = new();
    private static readonly List<TimedFxItem> TimedList = new();
    private static readonly List<FadePuffItem> FadeList = new();
    private static readonly List<FlightItem> FlightList = new();
    private static readonly List<Transform> BillboardList = new();
    private static MaterialPropertyBlock _mpb;
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static float _lastSparkTime = -9f, _lastMuzzleSmokeTime = -9f, _lastSmallExplodeTime = -9f;

    internal static void SetTint(Renderer r, Color color)
    {
        if (r == null) return;
        _mpb ??= new MaterialPropertyBlock();
        _mpb.Clear();
        _mpb.SetColor(ColorId, color);
        r.SetPropertyBlock(_mpb);
    }

    internal static void RegisterBillboard(Transform tr) { if (tr != null && !BillboardList.Contains(tr)) BillboardList.Add(tr); }
    internal static void UnregisterBillboard(Transform tr) { if (tr != null) BillboardList.Remove(tr); }

    internal static GameObject SpawnNativeFx(string path, Vector3 pos, float scale = 1f, float recycleAfter = 2.6f, Transform parent = null)
    {
        try
        {
            if (!BaseSingleton<BattleResource>.IsInstanceCreated) return null;
            var res = BaseSingleton<BattleResource>.Instance;
            if (res == null) return null;
            var go = res.LoadGameObject(path);
            if (go == null)
            {
                if (TracedPaths.Add("MISS:" + path)) AircraftCarrierPlugin.Trace("[AC] native FX miss: " + path);
                return null;
            }
            if (TracedPaths.Add("OK:" + path)) AircraftCarrierPlugin.Trace("[AC] native FX ok: " + path);

            var origScale = go.transform.localScale;
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
                go.transform.localPosition = Vector3.zero;
            }
            else
            {
                go.transform.SetParent(null, false);
                go.transform.position = pos;
            }
            if (Mathf.Abs(scale - 1f) > 0.01f) go.transform.localScale = origScale * scale;
            // 切换激活状态以重播对象池复用出来的 playOnAwake 粒子系统
            go.SetActive(false);
            go.SetActive(true);

            if (recycleAfter > 0f)
                TrackTimed(go, recycleAfter, pooled: true, origScale);
            return go;
        }
        catch (Exception e)
        {
            if (TracedPaths.Add("ERR:" + path)) AircraftCarrierPlugin.Trace("[AC] native FX err " + path + ": " + e.Message);
            return null;
        }
    }

    private static void TrackTimed(GameObject go, float seconds, bool pooled, Vector3 origScale)
    {
        if (TimedList.Count >= MaxTimedFx)
        {
            ReleaseTimed(TimedList[0]);
            TimedList.RemoveAt(0);
        }
        TimedList.Add(new TimedFxItem
        {
            Go = go,
            Remaining = Mathf.Max(0.05f, seconds),
            Pooled = pooled,
            OrigScale = origScale
        });
    }

    private static void ReleaseTimed(TimedFxItem item)
    {
        if (item == null || item.Go == null) return;
        try
        {
            if (item.Pooled)
            {
                item.Go.transform.SetParent(null, false);
                item.Go.transform.localScale = item.OrigScale;
                if (BaseSingleton<BattleResource>.IsInstanceCreated && BaseSingleton<BattleResource>.Instance != null)
                    BaseSingleton<BattleResource>.Instance.StorePrefab(item.Go);
                else
                    item.Go.SetActive(false);
            }
            else
            {
                Object.Destroy(item.Go);
            }
        }
        catch { }
    }

    /// <summary>枪口星状加色火光（两片交叉贴片 + 微量枪口烟），短促 0.065s。</summary>
    internal static void SpawnMuzzleFlash(Vector3 pos, Vector3 forward, Color tint, float size = 0.34f)
    {
        try
        {
            var flashMat = CarrierModelSupply.FxFlashMat;
            if (flashMat != null)
            {
                var root = new GameObject("AC_MuzzleFlash");
                root.transform.position = pos;
                var fwd = forward.sqrMagnitude > 0.001f ? forward.normalized : Vector3.forward;
                root.transform.rotation = Quaternion.LookRotation(fwd) * Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 180f));
                for (var i = 0; i < 2; i++)
                {
                    var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    var col = q.GetComponent<Collider>(); if (col != null) Object.Destroy(col);
                    q.transform.SetParent(root.transform, false);
                    q.transform.localRotation = Quaternion.Euler(0f, i == 0 ? 0f : 90f, 0f);
                    q.transform.localScale = Vector3.one * size;
                    var mr = q.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = flashMat;
                    SetTint(mr, tint);
                }
                TrackTimed(root, 0.065f, pooled: false, Vector3.one);
            }
            var now = Time.unscaledTime;
            if (now - _lastMuzzleSmokeTime >= 0.10f)
            {
                _lastMuzzleSmokeTime = now;
                SpawnSoftSmoke(pos + forward * 0.08f, 0.08f, 0.24f, 0.22f, new Color(0.85f, 0.84f, 0.80f, 0.30f), riseSpeed: 0.45f);
            }
        }
        catch { }
    }

    /// <summary>真实高速飞行弹头（非整条激光棒）：亮金短弹头飞向目标，命中触发官方受击火花。</summary>
    internal static void SpawnBulletFlight(Vector3 start, Vector3 end, float speed, Color color, Action onArrive)
    {
        try
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "AC_BulletSlug";
            var col = go.GetComponent<Collider>(); if (col != null) Object.Destroy(col);
            go.transform.position = start;
            var dir = end - start;
            if (dir.sqrMagnitude > 0.001f) go.transform.rotation = Quaternion.LookRotation(dir.normalized);
            go.transform.localScale = new Vector3(0.032f, 0.032f, 0.34f);
            var mr = go.GetComponent<MeshRenderer>();
            var mat = CarrierModelSupply.FxBulletMat;
            if (mat != null) { mr.sharedMaterial = mat; SetTint(mr, color); }
            AddFlight(go, start, end, speed, arcHeight: 0f, smokeTrail: false, onArrive);
        }
        catch { onArrive?.Invoke(); }
    }

    internal static void SpawnImpactSparks(Vector3 pos, Color color)
    {
        var now = Time.unscaledTime;
        if (now - _lastSparkTime < 0.12f) return;
        _lastSparkTime = now;
        var hit = SpawnNativeFx(FxSparks, pos, 0.72f, 1.1f);
        SpawnNativeFx(FxHit, pos, 0.85f, 0.9f);
        if (hit == null) SpawnAdditiveBurst(pos, 0.14f, 0.42f, 0.14f, color);
    }

    /// <summary>爆炸弹抛物飞行弹头（带柔光拖烟），落地触发官方真爆炸粒子。</summary>
    internal static void SpawnExplosiveShell(Vector3 start, Vector3 end, float speed, Action onArrive)
    {
        try
        {
            var root = new GameObject("AC_ExpShell");
            root.transform.position = start;
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            var col = q.GetComponent<Collider>(); if (col != null) Object.Destroy(col);
            q.transform.SetParent(root.transform, false);
            q.transform.localScale = Vector3.one * 0.28f;
            var mr = q.GetComponent<MeshRenderer>();
            if (CarrierModelSupply.FxGlowMat != null) { mr.sharedMaterial = CarrierModelSupply.FxGlowMat; SetTint(mr, new Color(1f, 0.62f, 0.16f, 0.95f)); }
            RegisterBillboard(q.transform);
            AddFlight(root, start, end, speed, arcHeight: 0.42f, smokeTrail: true, onArrive);
        }
        catch { onArrive?.Invoke(); }
    }

    /// <summary>燃烧弹抛物飞行弹头（挂载官方 FX_Molotov_Fly 火焰尾迹），落地引燃官方真火。</summary>
    internal static void SpawnIncendiaryShell(Vector3 start, Vector3 end, float speed, Action onArrive)
    {
        try
        {
            var root = new GameObject("AC_IncShell");
            root.transform.position = start;
            var fly = SpawnNativeFx(FxMolotovFly, start, 0.72f, 0.65f, parent: root.transform);
            if (fly == null)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                var col = q.GetComponent<Collider>(); if (col != null) Object.Destroy(col);
                q.transform.SetParent(root.transform, false);
                q.transform.localScale = Vector3.one * 0.30f;
                var mr = q.GetComponent<MeshRenderer>();
                if (CarrierModelSupply.FxGlowMat != null) { mr.sharedMaterial = CarrierModelSupply.FxGlowMat; SetTint(mr, new Color(1f, 0.36f, 0.06f, 0.95f)); }
                RegisterBillboard(q.transform);
            }
            AddFlight(root, start, end, speed, arcHeight: 0.55f, smokeTrail: true, onArrive);
        }
        catch { onArrive?.Invoke(); }
    }

    /// <summary>真实官方爆炸特效：调用 FX_TD_TrapExplode + FX_Grenade_Explosive + 加色核心闪光。</summary>
    internal static void SpawnExplosion(Vector3 center, float radius, bool large = false)
    {
        var now = Time.unscaledTime;
        var spawnNative = large || (now - _lastSmallExplodeTime >= 0.14f);
        if (!large && spawnNative) _lastSmallExplodeTime = now;
        var scale = Mathf.Clamp(radius * (large ? 0.52f : 0.44f), 0.72f, large ? 2.15f : 1.35f);
        GameObject p1 = null, p2 = null;
        if (spawnNative)
        {
            p1 = SpawnNativeFx(large ? FxExplodeBig : FxExplodeSmall, center + Vector3.up * 0.12f, scale, 3.0f);
            p2 = SpawnNativeFx(FxGrenadeBoom, center + Vector3.up * 0.15f, scale * 0.95f, 2.8f);
            SpawnNativeFx(FxSparks, center + Vector3.up * 0.35f, scale * 0.9f, 1.6f);
        }
        SpawnAdditiveBurst(center + Vector3.up * 0.45f, 0.35f, radius * (large ? 1.05f : 0.75f), 0.22f, new Color(1f, 0.72f, 0.26f, 0.92f));
        if (p1 == null && p2 == null)
            SpawnSoftSmoke(center + Vector3.up * 0.5f, 0.4f, radius * 1.1f, 1.1f, new Color(0.24f, 0.23f, 0.22f, 0.65f), riseSpeed: 1.4f);
    }

    /// <summary>燃烧弹真实地面火焰区：调用官方 FX_Molotov_Burn + FX_FireCluster。</summary>
    internal static GameObject SpawnBurnFlames(Vector3 center, float radius, float duration)
    {
        try
        {
            var root = new GameObject("AC_BurnFlames");
            root.transform.position = center + Vector3.up * 0.05f;
            var burnScale = Mathf.Clamp(radius * 0.58f, 0.75f, 1.65f);
            SpawnNativeFx(FxMolotovBurn, root.transform.position, burnScale, duration + 0.15f, parent: root.transform);
            for (var i = 0; i < 3; i++)
            {
                var ang = i * (Mathf.PI * 2f / 3f) + UnityEngine.Random.Range(-0.35f, 0.35f);
                var r = radius * UnityEngine.Random.Range(0.28f, 0.52f);
                var off = new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r);
                var sub = SpawnNativeFx(FxFireCluster, root.transform.position + off, burnScale * 0.78f, duration + 0.10f, parent: root.transform);
                if (sub != null) sub.transform.localPosition = off;
            }
            TrackTimed(root, duration + 0.35f, pooled: false, Vector3.one);
            return root;
        }
        catch { return null; }
    }

    internal static void SpawnLaunchSmoke(Vector3 pos)
    {
        // 零主线程同步读盘（弃用未预加载的 FX_Grenade_Smoke_01），用常驻内存柔烟组合出井口排焰环+上升白烟
        SpawnSoftSmoke(pos + Vector3.up * 0.12f, 0.28f, 1.15f, 1.35f, new Color(0.92f, 0.90f, 0.86f, 0.62f), riseSpeed: 0.52f);
        for (var i = 0; i < 4; i++)
        {
            var a = i * (Mathf.PI * 0.5f) + UnityEngine.Random.Range(-0.25f, 0.25f);
            var off = new Vector3(Mathf.Cos(a) * 0.20f, 0.08f, Mathf.Sin(a) * 0.20f);
            SpawnSoftSmoke(pos + off, 0.20f, 0.85f, 1.05f, new Color(0.88f, 0.86f, 0.82f, 0.52f), riseSpeed: 0.36f);
        }
    }

    internal static void SpawnIgnitionFlash(Vector3 pos)
    {
        // 仅用已预加载的 Sparks_VFX_Parent + 常驻内存加色核心闪光（弃用未预加载的 FX_Grenade_Flash_01）
        SpawnNativeFx(FxSparks, pos, 0.85f, 1.2f);
        SpawnAdditiveBurst(pos, 0.32f, 1.35f, 0.26f, new Color(1f, 0.82f, 0.34f, 0.96f));
        SpawnAdditiveBurst(pos, 0.18f, 0.78f, 0.16f, new Color(1f, 0.96f, 0.78f, 0.98f));
    }

    internal static void SpawnSoftSmoke(Vector3 pos, float s0, float s1, float duration, Color tint, float riseSpeed = 0.35f) =>
        SpawnFadeQuad("AC_SmokePuff", CarrierModelSupply.FxSmokeMat, pos, s0, s1, duration, tint, riseSpeed);

    internal static void SpawnAdditiveBurst(Vector3 pos, float s0, float s1, float duration, Color tint) =>
        SpawnFadeQuad("AC_GlowBurst", CarrierModelSupply.FxGlowMat, pos, s0, s1, duration, tint, 0.25f);

    private static void SpawnFadeQuad(string name, Material mat, Vector3 pos, float s0, float s1, float duration, Color tint, float riseSpeed)
    {
        try
        {
            if (mat == null) return;
            if (FadeList.Count >= MaxFadePuffs)
            {
                var old = FadeList[0];
                if (old.Go != null) Object.Destroy(old.Go);
                FadeList.RemoveAt(0);
            }
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            var col = go.GetComponent<Collider>(); if (col != null) Object.Destroy(col);
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * s0;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            SetTint(mr, tint);
            FadeList.Add(new FadePuffItem
            {
                Go = go,
                Tr = go.transform,
                Mr = mr,
                Duration = Mathf.Max(0.06f, duration),
                S0 = s0,
                S1 = s1,
                Rise = riseSpeed,
                Roll = UnityEngine.Random.Range(0f, 360f),
                Tint = tint
            });
        }
        catch { }
    }

    private static void AddFlight(GameObject go, Vector3 start, Vector3 end, float speed, float arcHeight, bool smokeTrail, Action onArrive)
    {
        if (FlightList.Count >= MaxFlights)
        {
            var old = FlightList[0];
            if (old.Go != null) Object.Destroy(old.Go);
            FlightList.RemoveAt(0);
        }
        FlightList.Add(new FlightItem
        {
            Go = go,
            Tr = go.transform,
            Start = start,
            End = end,
            Duration = Mathf.Clamp(Vector3.Distance(start, end) / Mathf.Max(6f, speed), 0.055f, 0.55f),
            Arc = arcHeight,
            SmokeTrail = smokeTrail,
            OnArrive = onArrive
        });
    }

    internal static void Tick(float rawDt)
    {
        var dt = Mathf.Clamp(rawDt, 0f, 0.1f);
        if (dt <= 0f) return;

        for (var i = TimedList.Count - 1; i >= 0; i--)
        {
            var it = TimedList[i];
            it.Remaining -= dt;
            if (it.Remaining <= 0f || it.Go == null)
            {
                ReleaseTimed(it);
                TimedList.RemoveAt(i);
            }
        }

        var cam = Camera.main;
        var camRot = cam != null ? cam.transform.rotation : Quaternion.identity;

        for (var i = FadeList.Count - 1; i >= 0; i--)
        {
            var f = FadeList[i];
            if (f.Go == null || f.Tr == null) { FadeList.RemoveAt(i); continue; }
            try
            {
                f.Elapsed += dt;
                var t = Mathf.Clamp01(f.Elapsed / f.Duration);
                var s = Mathf.Lerp(f.S0, f.S1, 1f - (1f - t) * (1f - t));
                f.Tr.localScale = Vector3.one * s;
                if (f.Rise != 0f) f.Tr.position += Vector3.up * (f.Rise * dt);
                if (cam != null) f.Tr.rotation = camRot * Quaternion.Euler(0f, 0f, f.Roll + f.Elapsed * 22f);
                if (f.Mr != null)
                {
                    var c = f.Tint;
                    c.a *= (1f - t);
                    SetTint(f.Mr, c);
                }
                if (t >= 1f)
                {
                    Object.Destroy(f.Go);
                    FadeList.RemoveAt(i);
                }
            }
            catch
            {
                if (f.Go != null) Object.Destroy(f.Go);
                FadeList.RemoveAt(i);
            }
        }

        for (var i = FlightList.Count - 1; i >= 0; i--)
        {
            var fl = FlightList[i];
            if (fl.Go == null || fl.Tr == null) { FlightList.RemoveAt(i); continue; }
            try
            {
                fl.Elapsed += dt;
                var t = Mathf.Clamp01(fl.Elapsed / fl.Duration);
                var pos = Vector3.Lerp(fl.Start, fl.End, t);
                if (fl.Arc > 0f) pos.y += Mathf.Sin(t * Mathf.PI) * fl.Arc;
                var delta = pos - fl.Tr.position;
                if (delta.sqrMagnitude > 0.0001f) fl.Tr.rotation = Quaternion.LookRotation(delta.normalized);
                fl.Tr.position = pos;

                if (fl.SmokeTrail)
                {
                    fl.SmokeAcc += dt;
                    if (fl.SmokeAcc >= 0.036f)
                    {
                        fl.SmokeAcc = 0f;
                        SpawnSoftSmoke(pos, 0.09f, 0.26f, 0.34f, new Color(0.86f, 0.84f, 0.80f, 0.42f), riseSpeed: 0.22f);
                    }
                }
                if (t >= 1f)
                {
                    var cb = fl.OnArrive;
                    fl.OnArrive = null;
                    FlightList.RemoveAt(i);
                    Object.Destroy(fl.Go);
                    try { cb?.Invoke(); } catch { }
                }
            }
            catch
            {
                FlightList.RemoveAt(i);
                if (fl.Go != null) Object.Destroy(fl.Go);
            }
        }
    }

    internal static void LateTick()
    {
        if (BillboardList.Count == 0) return;
        var cam = Camera.main;
        if (cam == null) return;
        var rot = cam.transform.rotation;
        for (var i = BillboardList.Count - 1; i >= 0; i--)
        {
            var tr = BillboardList[i];
            if (tr == null) { BillboardList.RemoveAt(i); continue; }
            try { tr.rotation = rot; }
            catch { BillboardList.RemoveAt(i); }
        }
    }

    internal static void ClearAll()
    {
        for (var i = TimedList.Count - 1; i >= 0; i--) ReleaseTimed(TimedList[i]);
        TimedList.Clear();
        for (var i = FadeList.Count - 1; i >= 0; i--)
            if (FadeList[i].Go != null) Object.Destroy(FadeList[i].Go);
        FadeList.Clear();
        for (var i = FlightList.Count - 1; i >= 0; i--)
            if (FlightList[i].Go != null) Object.Destroy(FlightList[i].Go);
        FlightList.Clear();
        BillboardList.Clear();
        _lastSparkTime = -9f; _lastMuzzleSmokeTime = -9f; _lastSmallExplodeTime = -9f;
    }
}
