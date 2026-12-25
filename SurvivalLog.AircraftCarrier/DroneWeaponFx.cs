using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SurvivalLog.AircraftCarrier;

/// <summary>轻量化弹道、爆炸冲击波与燃烧圈视觉效果工厂。</summary>
internal static class DroneWeaponFx
{
    private static Material _bulletMat, _blastMat, _blastCoreMat, _burnMat, _smokeMat;

    internal static void SpawnTracer(Vector3 start, Vector3 end, Color color, float duration = 0.12f, float width = 0.055f)
    {
        try
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "AC_Tracer";
            var col = go.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            var delta = end - start;
            var len = Mathf.Max(0.15f, delta.magnitude);
            go.transform.position = (start + end) * 0.5f;
            go.transform.rotation = Quaternion.LookRotation(delta.normalized);
            go.transform.localScale = new Vector3(width, width, len);
            _bulletMat ??= CarrierMaterials.CreateUnlit("AC_BulletMat", new Color(1.0f, 0.86f, 0.32f));
            var r = go.GetComponent<MeshRenderer>();
            if (_bulletMat != null)
            {
                r.sharedMaterial = _bulletMat;
                if (color != default) r.material.SetColor("_BaseColor", color);
            }
            var fx = go.AddComponent<DroneTracerFx>();
            fx.Init(duration);
        }
        catch { }
    }

    internal static void SpawnExplosion(Vector3 center, float radius, Color outerColor)
    {
        try
        {
            _blastMat ??= CarrierMaterials.CreateUnlit("AC_BlastOuter", new Color(1f, 0.45f, 0.12f, 0.58f), transparent: true);
            _blastCoreMat ??= CarrierMaterials.CreateUnlit("AC_BlastCore", new Color(1f, 0.92f, 0.55f, 0.85f), transparent: true);

            SpawnSphere(center + Vector3.up * 0.35f, radius * 0.35f, radius * 1.45f, 0.38f, _blastMat, outerColor);
            SpawnSphere(center + Vector3.up * 0.45f, radius * 0.18f, radius * 0.80f, 0.22f, _blastCoreMat, new Color(1f, 0.95f, 0.65f, 0.90f));
        }
        catch { }
    }

    internal static GameObject SpawnBurnRing(Vector3 center, float radius, float duration)
    {
        try
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "AC_BurnZone";
            var col = go.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            go.transform.position = new Vector3(center.x, center.y + 0.08f, center.z);
            go.transform.localScale = new Vector3(radius * 1.9f, 0.06f, radius * 1.9f);
            _burnMat ??= CarrierMaterials.CreateUnlit("AC_BurnMat", new Color(1.0f, 0.30f, 0.06f, 0.42f), transparent: true);
            if (_burnMat != null) go.GetComponent<MeshRenderer>().sharedMaterial = _burnMat;
            return go;
        }
        catch { return null; }
    }

    internal static void SpawnSmokePuff(Vector3 pos, float startSize = 0.14f, float endSize = 0.48f, float duration = 0.45f)
    {
        try
        {
            _smokeMat ??= CarrierMaterials.CreateUnlit("AC_SmokeMat", new Color(0.85f, 0.84f, 0.82f, 0.45f), transparent: true);
            SpawnSphere(pos, startSize, endSize, duration, _smokeMat, new Color(0.9f, 0.82f, 0.72f, 0.48f));
        }
        catch { }
    }

    private static void SpawnSphere(Vector3 pos, float s0, float s1, float duration, Material mat, Color tint)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "AC_FxSphere";
        var col = go.GetComponent<Collider>();
        if (col != null) Object.Destroy(col);
        go.transform.position = pos;
        go.transform.localScale = Vector3.one * s0;
        var r = go.GetComponent<MeshRenderer>();
        if (mat != null)
        {
            r.sharedMaterial = mat;
            r.material.SetColor("_BaseColor", tint);
        }
        var fx = go.AddComponent<TransientSphereFx>();
        fx.Init(s0, s1, duration, tint);
    }
}

internal sealed class DroneTracerFx : MonoBehaviour
{
    private float _life;
    public DroneTracerFx(IntPtr p) : base(p) { }
    public DroneTracerFx() { }

    internal void Init(float duration) => _life = duration;

    public void Update()
    {
        _life -= Time.deltaTime;
        if (_life <= 0f) Object.Destroy(gameObject);
    }
}

internal sealed class TransientSphereFx : MonoBehaviour
{
    private float _elapsed, _duration, _s0, _s1;
    private Color _tint;
    private MeshRenderer _mr;

    public TransientSphereFx(IntPtr p) : base(p) { }
    public TransientSphereFx() { }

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
        transform.localScale = Vector3.one * s;
        if (_mr != null && _mr.material != null)
        {
            var c = _tint;
            c.a *= 1f - t;
            _mr.material.SetColor("_BaseColor", c);
        }
        if (t >= 1f) Object.Destroy(gameObject);
    }
}
