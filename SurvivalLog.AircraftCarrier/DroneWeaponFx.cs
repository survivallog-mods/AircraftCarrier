using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SurvivalLog.AircraftCarrier;

/// <summary>零泄漏战斗特效工厂：全部共享基础材质 + MaterialPropertyBlock（无 r.material 克隆泄漏）。</summary>
internal static class DroneWeaponFx
{
    private static Material _tracerMat, _flashMat, _blastOuterMat, _blastCoreMat, _ringMat, _smokeMat, _burnOuterMat, _burnCoreMat;
    private static MaterialPropertyBlock _mpb;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private static void SetColor(Renderer r, Color color)
    {
        if (r == null) return;
        _mpb ??= new MaterialPropertyBlock();
        _mpb.Clear();
        _mpb.SetColor(BaseColorId, color);
        r.SetPropertyBlock(_mpb);
    }

    internal static void SpawnMuzzleFlash(Vector3 pos, Color color, float size = 0.22f)
    {
        try
        {
            _flashMat ??= CarrierMaterials.CreateUnlit("AC_FlashMat", new Color(1f, 0.94f, 0.65f, 0.95f), transparent: true);
            SpawnSphere(pos, size * 0.45f, size * 1.45f, 0.09f, _flashMat, color, riseSpeed: 0f);
        }
        catch { }
    }

    internal static void SpawnTracer(Vector3 start, Vector3 end, Color color, float duration = 0.11f, float width = 0.05f)
    {
        try
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "AC_Tracer";
            var col = go.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            var delta = end - start;
            var len = Mathf.Max(0.18f, delta.magnitude);
            go.transform.position = (start + end) * 0.5f;
            go.transform.rotation = Quaternion.LookRotation(delta.normalized);
            go.transform.localScale = new Vector3(width, width, len);
            _tracerMat ??= CarrierMaterials.CreateUnlit("AC_BulletMat", new Color(1f, 0.90f, 0.42f));
            var r = go.GetComponent<MeshRenderer>();
            if (_tracerMat != null) { r.sharedMaterial = _tracerMat; SetColor(r, color); }
            go.AddComponent<DroneTracerFx>().Init(duration);
        }
        catch { }
    }

    internal static void SpawnImpactSparks(Vector3 pos, Color color, int count = 3)
    {
        try
        {
            _flashMat ??= CarrierMaterials.CreateUnlit("AC_FlashMat", new Color(1f, 0.90f, 0.48f, 0.95f), transparent: true);
            for (var i = 0; i < count; i++)
            {
                var off = new Vector3(UnityEngine.Random.Range(-0.22f, 0.22f), UnityEngine.Random.Range(0.05f, 0.35f), UnityEngine.Random.Range(-0.22f, 0.22f));
                SpawnSphere(pos + off, 0.06f, 0.16f, 0.16f, _flashMat, color, riseSpeed: 1.4f);
            }
        }
        catch { }
    }

    internal static void SpawnProjectile(Vector3 start, Vector3 end, float speed, Color color, float size, Action onArrive)
    {
        try
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "AC_Shell";
            var col = go.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            go.transform.position = start;
            go.transform.localScale = new Vector3(size, size, size * 2.2f);
            var delta = end - start;
            if (delta.sqrMagnitude > 0.001f) go.transform.rotation = Quaternion.LookRotation(delta.normalized);
            _tracerMat ??= CarrierMaterials.CreateUnlit("AC_BulletMat", color);
            var r = go.GetComponent<MeshRenderer>();
            if (_tracerMat != null) { r.sharedMaterial = _tracerMat; SetColor(r, color); }
            go.AddComponent<DroneProjectileFx>().Init(start, end, speed, onArrive);
        }
        catch { onArrive?.Invoke(); }
    }

    internal static void SpawnExplosion(Vector3 center, float radius, Color outerColor, bool large = false)
    {
        try
        {
            _blastOuterMat ??= CarrierMaterials.CreateUnlit("AC_BlastOuter", new Color(1f, 0.44f, 0.10f, 0.65f), transparent: true);
            _blastCoreMat ??= CarrierMaterials.CreateUnlit("AC_BlastCore", new Color(1f, 0.96f, 0.72f, 0.95f), transparent: true);
            _ringMat ??= CarrierMaterials.CreateUnlit("AC_ShockRing", new Color(1f, 0.72f, 0.34f, 0.65f), transparent: true);
            _smokeMat ??= CarrierMaterials.CreateUnlit("AC_SmokeMat", new Color(0.28f, 0.27f, 0.26f, 0.56f), transparent: true);

            SpawnSphere(center + Vector3.up * 0.42f, radius * 0.20f, radius * (large ? 1.15f : 0.85f), 0.20f,
                _blastCoreMat, new Color(1f, 0.97f, 0.76f, 0.95f), riseSpeed: 0.4f);
            SpawnSphere(center + Vector3.up * 0.35f, radius * 0.32f, radius * (large ? 1.65f : 1.32f), large ? 0.48f : 0.36f,
                _blastOuterMat, outerColor, riseSpeed: 0.7f);
            SpawnShockRing(center + Vector3.up * 0.12f, radius * 0.45f, radius * (large ? 2.45f : 1.95f), large ? 0.42f : 0.32f,
                new Color(1f, 0.74f, 0.36f, 0.62f));
            SpawnSphere(center + Vector3.up * 0.55f, radius * 0.28f, radius * (large ? 1.55f : 1.15f), large ? 1.05f : 0.72f,
                _smokeMat, new Color(0.28f, 0.26f, 0.25f, 0.52f), riseSpeed: large ? 1.85f : 1.25f);
        }
        catch { }
    }

    internal static GameObject SpawnBurnRing(Vector3 center, float radius, float duration)
    {
        try
        {
            var root = new GameObject("AC_BurnZone");
            root.transform.position = new Vector3(center.x, center.y + 0.08f, center.z);

            _burnOuterMat ??= CarrierMaterials.CreateUnlit("AC_BurnOuter", new Color(1.0f, 0.26f, 0.04f, 0.44f), transparent: true);
            _burnCoreMat ??= CarrierMaterials.CreateUnlit("AC_BurnCore", new Color(1.0f, 0.74f, 0.16f, 0.58f), transparent: true);

            var outer = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            var c1 = outer.GetComponent<Collider>(); if (c1 != null) Object.Destroy(c1);
            outer.transform.SetParent(root.transform, false);
            outer.transform.localScale = new Vector3(radius * 1.95f, 0.05f, radius * 1.95f);
            if (_burnOuterMat != null) outer.GetComponent<MeshRenderer>().sharedMaterial = _burnOuterMat;

            var core = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            var c2 = core.GetComponent<Collider>(); if (c2 != null) Object.Destroy(c2);
            core.transform.SetParent(root.transform, false);
            core.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            core.transform.localScale = new Vector3(radius * 1.15f, 0.09f, radius * 1.15f);
            if (_burnCoreMat != null) core.GetComponent<MeshRenderer>().sharedMaterial = _burnCoreMat;

            root.AddComponent<BurnFlameFx>().Init(duration, radius, outer.transform, core.transform);
            return root;
        }
        catch { return null; }
    }

    internal static void SpawnSmokePuff(Vector3 pos, float startSize = 0.14f, float endSize = 0.48f, float duration = 0.45f)
    {
        try
        {
            _smokeMat ??= CarrierMaterials.CreateUnlit("AC_SmokeMat", new Color(0.84f, 0.83f, 0.80f, 0.44f), transparent: true);
            SpawnSphere(pos, startSize, endSize, duration, _smokeMat, new Color(0.88f, 0.85f, 0.80f, 0.42f), riseSpeed: 0.35f);
        }
        catch { }
    }

    private static void SpawnShockRing(Vector3 pos, float s0, float s1, float duration, Color tint)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = "AC_ShockRing";
        var col = go.GetComponent<Collider>(); if (col != null) Object.Destroy(col);
        go.transform.position = pos;
        go.transform.localScale = new Vector3(s0, 0.025f, s0);
        var r = go.GetComponent<MeshRenderer>();
        if (_ringMat != null) { r.sharedMaterial = _ringMat; SetColor(r, tint); }
        go.AddComponent<ShockwaveRingFx>().Init(s0, s1, duration, tint);
    }

    private static void SpawnSphere(Vector3 pos, float s0, float s1, float duration, Material mat, Color tint, float riseSpeed)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "AC_FxSphere";
        var col = go.GetComponent<Collider>(); if (col != null) Object.Destroy(col);
        go.transform.position = pos;
        go.transform.localScale = Vector3.one * s0;
        var r = go.GetComponent<MeshRenderer>();
        if (mat != null) { r.sharedMaterial = mat; SetColor(r, tint); }
        go.AddComponent<TransientSphereFx>().Init(s0, s1, duration, tint, riseSpeed);
    }

    internal static void ApplyFade(MeshRenderer mr, Color tint, float alphaMul)
    {
        var c = tint; c.a *= alphaMul;
        SetColor(mr, c);
    }
}

internal sealed class DroneTracerFx : MonoBehaviour
{
    private float _life;
    public DroneTracerFx(IntPtr p) : base(p) { }
    public DroneTracerFx() { }
    internal void Init(float duration) => _life = duration;
    public void Update() { _life -= Time.deltaTime; if (_life <= 0f) Object.Destroy(gameObject); }
}

internal sealed class DroneProjectileFx : MonoBehaviour
{
    private Vector3 _start, _end;
    private float _elapsed, _duration;
    private Action _onArrive;
    private bool _init;

    public DroneProjectileFx(IntPtr p) : base(p) { }
    public DroneProjectileFx() { }

    internal void Init(Vector3 start, Vector3 end, float speed, Action onArrive)
    {
        _start = start; _end = end; _onArrive = onArrive;
        _duration = Mathf.Clamp(Vector3.Distance(start, end) / Mathf.Max(4f, speed), 0.12f, 0.55f);
        _init = true;
    }

    public void Update()
    {
        if (!_init) return;
        _elapsed += Time.deltaTime;
        var t = Mathf.Clamp01(_elapsed / _duration);
        var pos = Vector3.Lerp(_start, _end, t);
        pos.y += Mathf.Sin(t * Mathf.PI) * 0.35f;
        transform.position = pos;
        if (t >= 1f) { _init = false; var cb = _onArrive; _onArrive = null; cb?.Invoke(); Object.Destroy(gameObject); }
    }
}

internal sealed class TransientSphereFx : MonoBehaviour
{
    private float _elapsed, _duration, _s0, _s1, _rise;
    private Color _tint;
    private MeshRenderer _mr;

    public TransientSphereFx(IntPtr p) : base(p) { }
    public TransientSphereFx() { }

    internal void Init(float s0, float s1, float duration, Color tint, float riseSpeed = 0f)
    {
        _s0 = s0; _s1 = s1; _duration = Mathf.Max(0.05f, duration); _tint = tint; _rise = riseSpeed;
        _mr = GetComponent<MeshRenderer>();
    }

    public void Update()
    {
        var dt = Time.deltaTime;
        _elapsed += dt;
        var t = Mathf.Clamp01(_elapsed / _duration);
        transform.localScale = Vector3.one * Mathf.Lerp(_s0, _s1, 1f - (1f - t) * (1f - t));
        if (_rise > 0f) transform.position += Vector3.up * (_rise * dt);
        if (_mr != null) DroneWeaponFx.ApplyFade(_mr, _tint, 1f - t);
        if (t >= 1f) Object.Destroy(gameObject);
    }
}

internal sealed class ShockwaveRingFx : MonoBehaviour
{
    private float _elapsed, _duration, _s0, _s1;
    private Color _tint;
    private MeshRenderer _mr;

    public ShockwaveRingFx(IntPtr p) : base(p) { }
    public ShockwaveRingFx() { }

    internal void Init(float s0, float s1, float duration, Color tint)
    {
        _s0 = s0; _s1 = s1; _duration = Mathf.Max(0.05f, duration); _tint = tint;
        _mr = GetComponent<MeshRenderer>();
    }

    public void Update()
    {
        _elapsed += Time.deltaTime;
        var t = Mathf.Clamp01(_elapsed / _duration);
        var s = Mathf.Lerp(_s0, _s1, 1f - (1f - t) * (1f - t));
        transform.localScale = new Vector3(s, 0.025f, s);
        if (_mr != null) DroneWeaponFx.ApplyFade(_mr, _tint, 1f - t);
        if (t >= 1f) Object.Destroy(gameObject);
    }
}

internal sealed class BurnFlameFx : MonoBehaviour
{
    private float _elapsed, _duration, _radius;
    private Transform _outer, _core;
    private bool _init;

    public BurnFlameFx(IntPtr p) : base(p) { }
    public BurnFlameFx() { }

    internal void Init(float duration, float radius, Transform outer, Transform core)
    {
        _duration = Mathf.Max(0.5f, duration); _radius = radius; _outer = outer; _core = core; _init = true;
    }

    public void Update()
    {
        if (!_init) return;
        _elapsed += Time.deltaTime;
        var fade = Mathf.Clamp01(1f - Mathf.Max(0f, (_elapsed - (_duration - 0.8f)) / 0.8f));
        var pulse = 0.90f + 0.14f * Mathf.Sin(_elapsed * 11f);
        var corePulse = 0.86f + 0.22f * Mathf.Cos(_elapsed * 15f);
        if (_outer != null) _outer.localScale = new Vector3(_radius * 1.95f * pulse * fade, 0.05f, _radius * 1.95f * pulse * fade);
        if (_core != null) _core.localScale = new Vector3(_radius * 1.15f * corePulse * fade, 0.09f + 0.03f * Mathf.Sin(_elapsed * 19f), _radius * 1.15f * corePulse * fade);
    }
}
