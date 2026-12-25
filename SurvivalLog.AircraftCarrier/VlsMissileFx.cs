using System;
using GameCore.HotUpdate.Battle.Logic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SurvivalLog.AircraftCarrier;

/// <summary>VLS 垂发追踪导弹：发射井烟柱点火 → 尾焰高空追踪 → 多层重型爆炸。</summary>
internal sealed class VlsMissileFx : MonoBehaviour
{
    private Zombie _target;
    private Vector3 _startPos, _lastTargetPos;
    private float _elapsed, _duration, _arcHeight, _radius, _smokeAcc;
    private int _damage;
    private bool _launched, _detonated;
    private Transform _exhaustFlare;

    public VlsMissileFx(IntPtr p) : base(p) { }
    public VlsMissileFx() { }

    internal static void Launch(Vector3 muzzlePos, Zombie target, Vector3 targetPos, int damage, float radius)
    {
        try
        {
            var tpl = CarrierModelSupply.MissileTemplate;
            GameObject go;
            if (tpl != null)
            {
                go = Object.Instantiate(tpl)?.TryCast<GameObject>();
                CarrierModelSupply.ApplyMissileMaterials(go);
            }
            else
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                var col = go.GetComponent<Collider>();
                if (col != null) Object.Destroy(col);
                go.transform.localScale = new Vector3(0.14f, 0.35f, 0.14f);
            }
            go.name = "AC_VlsMissile";
            go.transform.position = muzzlePos;
            go.transform.rotation = Quaternion.LookRotation(Vector3.up);
            go.transform.localScale *= 1.55f;

            // 尾焰高亮光核
            var flare = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flare.name = "AC_TailFlare";
            var fc = flare.GetComponent<Collider>();
            if (fc != null) Object.Destroy(fc);
            flare.transform.SetParent(go.transform, false);
            flare.transform.localPosition = new Vector3(0f, 0f, -0.28f);
            flare.transform.localScale = new Vector3(0.11f, 0.11f, 0.24f);
            var fm = CarrierMaterials.CreateUnlit("AC_TailFlareMat", new Color(1.0f, 0.78f, 0.25f));
            if (fm != null) flare.GetComponent<MeshRenderer>().sharedMaterial = fm;

            var m = go.AddComponent<VlsMissileFx>();
            m._exhaustFlare = flare.transform;
            m.Init(muzzlePos, target, targetPos, damage, radius);
        }
        catch (Exception e)
        {
            AircraftCarrierPlugin.Trace("[AC] VLS launch: " + e.Message);
        }
    }

    internal void Init(Vector3 startPos, Zombie target, Vector3 targetPos, int damage, float radius)
    {
        _startPos = startPos;
        _target = target;
        _lastTargetPos = targetPos;
        _damage = damage;
        _radius = radius;
        var dist = Vector3.Distance(startPos, targetPos);
        _duration = Mathf.Clamp(dist / 10.5f + 0.55f, 1.0f, 2.2f);
        _arcHeight = Mathf.Clamp(5.0f + dist * 0.25f, 5.4f, 9.8f);
        _launched = true;

        // 垂发井点火白烟柱与火光
        DroneWeaponFx.SpawnMuzzleFlash(startPos + Vector3.up * 0.12f, new Color(1f, 0.80f, 0.36f, 0.95f), 0.55f);
        DroneWeaponFx.SpawnSmokePuff(startPos + Vector3.up * 0.16f, 0.22f, 0.85f, 0.75f);
        DroneWeaponFx.SpawnSmokePuff(startPos + Vector3.up * 0.55f, 0.18f, 0.65f, 0.60f);
    }

    public void Update()
    {
        if (!_launched || _detonated) return;
        var dt = Time.deltaTime;
        _elapsed += dt;

        if (_target != null && CarrierWorldCache.TryGetPosition(_target, out var livePos))
            _lastTargetPos = livePos;

        var t = Mathf.Clamp01(_elapsed / _duration);
        var p0 = _startPos;
        var p1 = _startPos + Vector3.up * _arcHeight;
        var p2 = new Vector3(_lastTargetPos.x, _lastTargetPos.y + _arcHeight * 0.65f, _lastTargetPos.z);
        var p3 = _lastTargetPos;

        var u = 1f - t;
        var pos = u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3;
        var dir = pos - transform.position;
        if (dir.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(dir.normalized);
        transform.position = pos;

        if (_exhaustFlare != null)
        {
            var p = 0.85f + 0.35f * Mathf.Sin(_elapsed * 42f);
            _exhaustFlare.localScale = new Vector3(0.11f * p, 0.11f * p, 0.26f * p);
        }

        _smokeAcc += dt;
        if (_smokeAcc >= 0.032f)
        {
            _smokeAcc = 0f;
            DroneWeaponFx.SpawnSmokePuff(pos - transform.forward * 0.28f, 0.11f, 0.42f, 0.45f);
        }

        if (t >= 1f) Detonate();
    }

    private void Detonate()
    {
        _detonated = true;
        CarrierCombatHelper.DamageArea(_lastTargetPos, _radius, _damage, 0.55f);
        DroneWeaponFx.SpawnExplosion(_lastTargetPos, _radius, new Color(1.0f, 0.40f, 0.06f, 0.72f), large: true);
        Object.Destroy(gameObject);
    }
}
