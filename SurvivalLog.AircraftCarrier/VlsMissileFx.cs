using System;
using GameCore.HotUpdate.Battle.Logic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SurvivalLog.AircraftCarrier;

/// <summary>VLS 垂发追踪导弹：垂直点火爬升 → 高空弯弧追踪目标 → 俯冲范围爆炸。</summary>
internal sealed class VlsMissileFx : MonoBehaviour
{
    private Zombie _target;
    private Vector3 _startPos, _lastTargetPos;
    private float _elapsed, _duration, _arcHeight, _radius, _smokeAcc;
    private int _damage;
    private bool _launched, _detonated;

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
            go.transform.localScale *= 1.45f;

            var m = go.AddComponent<VlsMissileFx>();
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
        _arcHeight = Mathf.Clamp(4.8f + dist * 0.25f, 5.2f, 9.5f);
        _launched = true;
        DroneWeaponFx.SpawnSmokePuff(startPos + Vector3.up * 0.1f, 0.18f, 0.65f, 0.55f);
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

        _smokeAcc += dt;
        if (_smokeAcc >= 0.04f)
        {
            _smokeAcc = 0f;
            DroneWeaponFx.SpawnSmokePuff(pos - transform.forward * 0.25f, 0.10f, 0.36f, 0.35f);
        }

        if (t >= 1f) Detonate();
    }

    private void Detonate()
    {
        _detonated = true;
        CarrierCombatHelper.DamageArea(_lastTargetPos, _radius, _damage, 0.55f);
        DroneWeaponFx.SpawnExplosion(_lastTargetPos, _radius, new Color(1.0f, 0.42f, 0.08f, 0.68f));
        Object.Destroy(gameObject);
    }
}
