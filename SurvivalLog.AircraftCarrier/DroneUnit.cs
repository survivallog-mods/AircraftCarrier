using System;
using System.Collections.Generic;
using GameCore.HotUpdate.Battle.Logic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SurvivalLog.AircraftCarrier;

internal enum DroneState
{
    Parked = 0,
    Takeoff = 1,
    Combat = 2,
    RTB = 3,
    Landing = 4,
    Reloading = 5
}

/// <summary>独立根节点的舰载武装无人机：4 旋翼自转（local Z 轴）、自主起降作战、背部 LED 余弹指示、支持直接点击。</summary>
internal sealed class DroneUnit : MonoBehaviour
{
    internal static readonly List<DroneUnit> ActiveUnits = new();

    internal CarrierController Owner { get; private set; }
    internal int PadIndex { get; private set; }
    internal DroneState State { get; private set; } = DroneState.Parked;
    internal int AmmoLeft { get; private set; }
    internal int MaxAmmo { get; private set; }
    internal float ReloadProgress { get; private set; }

    private Vector3 _homePos;
    private Quaternion _homeRot = Quaternion.identity;
    private Zombie _target;
    private float _fireCd, _orbitAngle, _reloadTimer;
    private Material _unitMat;
    private readonly List<Transform> _rotors = new();
    private Color _lastEmis;
    private bool _init;

    public DroneUnit(IntPtr p) : base(p) { }
    public DroneUnit() { }

    internal DroneSaveData SaveData => Owner != null ? Owner.SaveData.GetDrone(PadIndex) : new DroneSaveData();
    internal AmmoType CurrentAmmo => SaveData.CurrentAmmo;
    internal int CurrentAmmoLevel => SaveData.GetLevel(CurrentAmmo);
    internal AmmoLevelSpec CurrentSpec => CarrierRules.GetAmmoSpec(CurrentAmmo, CurrentAmmoLevel);

    internal static string StateText(DroneState s) => s switch
    {
        DroneState.Takeoff => "垂直起飞",
        DroneState.Combat => "交战中",
        DroneState.RTB => "返航中",
        DroneState.Landing => "降落中",
        DroneState.Reloading => "自动补弹",
        _ => "甲板待命"
    };

    internal void Init(CarrierController owner, int padIndex, Vector3 homePos, Quaternion homeRot)
    {
        Owner = owner;
        PadIndex = padIndex;
        _homePos = homePos;
        _homeRot = homeRot;
        _orbitAngle = padIndex * 1.05f;
        transform.position = homePos;
        transform.rotation = homeRot;

        // 独立点击碰撞体（不在 Furniture 层，防止干扰航母选中）
        var col = gameObject.GetComponent<SphereCollider>();
        if (col == null) col = gameObject.AddComponent<SphereCollider>();
        col.radius = 0.38f;
        col.center = new Vector3(0f, 0.14f, 0f);

        _unitMat = CarrierModelSupply.CreateDroneInstanceMaterial();
        if (_unitMat != null)
        {
            foreach (var mr in GetComponentsInChildren<MeshRenderer>(true))
            {
                var mf = mr.GetComponent<MeshFilter>();
                var sub = mf != null && mf.sharedMesh != null ? Math.Max(1, mf.sharedMesh.subMeshCount) : 1;
                var arr = new Material[sub];
                for (var i = 0; i < sub; i++) arr[i] = _unitMat;
                mr.sharedMaterials = arr;
            }
        }

        _rotors.Clear();
        foreach (var t in GetComponentsInChildren<Transform>(true))
            if (t.name.StartsWith("Rotor_")) _rotors.Add(t);

        RefreshAmmoStats(refill: true);
        if (!ActiveUnits.Contains(this)) ActiveUnits.Add(this);
        _init = true;
    }

    internal void SyncHome(Vector3 homePos, Quaternion homeRot)
    {
        _homePos = homePos;
        _homeRot = homeRot;
        if (State == DroneState.Parked || State == DroneState.Reloading)
        {
            transform.position = _homePos;
            transform.rotation = _homeRot;
        }
    }

    internal void RefreshAmmoStats(bool refill)
    {
        var spec = CurrentSpec;
        MaxAmmo = spec.MaxAmmo;
        if (refill) AmmoLeft = MaxAmmo;
        else AmmoLeft = Mathf.Clamp(AmmoLeft, 0, MaxAmmo);
        UpdateLed();
    }

    public void OnDestroy()
    {
        ActiveUnits.Remove(this);
        if (_unitMat != null) Object.Destroy(_unitMat);
    }

    public void Update()
    {
        if (!_init || Owner == null) return;
        if (AircraftCarrierPlugin.Enabled != null && !AircraftCarrierPlugin.Enabled.Value) return;

        var scale = AircraftCarrierPlugin.DroneScale != null ? AircraftCarrierPlugin.DroneScale.Value : 1f;
        transform.localScale = Vector3.one * scale;

        var dt = Time.deltaTime;
        var cruiseY = _homePos.y + 1.85f + PadIndex * 0.16f;
        var spinDeg = (State == DroneState.Parked || State == DroneState.Reloading) ? 140f : 1850f;
        for (var i = 0; i < _rotors.Count; i++)
        {
            var r = _rotors[i];
            if (r == null) continue;
            var sign = (i % 2 == 0) ? 1f : -1f;
            r.Rotate(0f, 0f, sign * spinDeg * dt, Space.Self); // Unity 实测 Rotor local Z == world Up
        }

        _fireCd = Mathf.Max(0f, _fireCd - dt);
        var detRange = AircraftCarrierPlugin.DetectionRange != null ? AircraftCarrierPlugin.DetectionRange.Value : 16f;

        switch (State)
        {
            case DroneState.Parked:
                transform.position = _homePos;
                transform.rotation = _homeRot;
                ReloadProgress = 1f;
                if (CarrierWorldCache.FindNearest(_homePos, detRange, out _) != null && AmmoLeft > 0)
                    State = DroneState.Takeoff;
                break;

            case DroneState.Takeoff:
                var liftPos = new Vector3(_homePos.x, cruiseY, _homePos.z);
                transform.position = Vector3.MoveTowards(transform.position, liftPos, 2.8f * dt);
                if (Vector3.Distance(transform.position, liftPos) < 0.08f)
                    State = DroneState.Combat;
                break;

            case DroneState.Combat:
                TickCombat(dt, detRange, cruiseY);
                break;

            case DroneState.RTB:
                var approach = new Vector3(_homePos.x, cruiseY, _homePos.z);
                MoveTowardsFacing(approach, 5.2f * dt);
                if (Vector3.Distance(transform.position, approach) < 0.18f)
                    State = DroneState.Landing;
                break;

            case DroneState.Landing:
                transform.position = Vector3.MoveTowards(transform.position, _homePos, 2.4f * dt);
                transform.rotation = Quaternion.Slerp(transform.rotation, _homeRot, dt * 6f);
                if (Vector3.Distance(transform.position, _homePos) < 0.05f)
                {
                    if (AmmoLeft < MaxAmmo)
                    {
                        State = DroneState.Reloading;
                        _reloadTimer = 0f;
                    }
                    else State = DroneState.Parked;
                }
                break;

            case DroneState.Reloading:
                transform.position = _homePos;
                transform.rotation = _homeRot;
                var reloadDur = Mathf.Max(0.4f, CurrentSpec.ReloadSeconds);
                _reloadTimer += dt;
                ReloadProgress = Mathf.Clamp01(_reloadTimer / reloadDur);
                if (_reloadTimer >= reloadDur)
                {
                    AmmoLeft = MaxAmmo;
                    ReloadProgress = 1f;
                    State = DroneState.Parked;
                }
                break;
        }

        UpdateLed();
    }

    private void TickCombat(float dt, float detRange, float cruiseY)
    {
        if (AmmoLeft <= 0 && (AircraftCarrierPlugin.AmmoConsumeEnabled == null || AircraftCarrierPlugin.AmmoConsumeEnabled.Value))
        {
            State = DroneState.RTB;
            return;
        }

        Vector3 targetPos;
        if (_target == null || !CarrierWorldCache.TryGetPosition(_target, out targetPos)
            || Vector3.Distance(_homePos, targetPos) > detRange + 3f)
        {
            _target = CarrierWorldCache.FindNearest(_homePos, detRange, out targetPos);
            if (_target == null)
            {
                State = DroneState.RTB;
                return;
            }
        }

        _orbitAngle += dt * 1.15f;
        var desired = new Vector3(
            targetPos.x + Mathf.Cos(_orbitAngle) * 2.5f,
            cruiseY,
            targetPos.z + Mathf.Sin(_orbitAngle) * 2.5f);
        transform.position = Vector3.MoveTowards(transform.position, desired, 5.4f * dt);

        var look = targetPos - transform.position;
        look.y = 0f;
        if (look.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look.normalized), dt * 8f);

        if (_fireCd <= 0f && Vector3.Distance(transform.position, targetPos) <= 7.5f)
            FireAt(_target, targetPos);
    }

    private void MoveTowardsFacing(Vector3 dest, float step)
    {
        var dir = dest - transform.position;
        transform.position = Vector3.MoveTowards(transform.position, dest, step);
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir.normalized), Time.deltaTime * 7f);
    }

    private void FireAt(Zombie target, Vector3 targetPos)
    {
        var spec = CurrentSpec;
        var muzzle = transform.position + transform.forward * 0.16f + Vector3.down * 0.06f;
        var aim = targetPos + Vector3.up * 0.7f;
        var ammo = CurrentAmmo;

        if (ammo == AmmoType.Normal)
        {
            CarrierCombatHelper.DamageSingle(target, spec.Damage);
            DroneWeaponFx.SpawnTracer(muzzle, aim, new Color(1.0f, 0.88f, 0.34f), 0.11f, 0.045f);
        }
        else if (ammo == AmmoType.Explosive)
        {
            CarrierCombatHelper.DamageArea(targetPos, spec.Radius, spec.Damage, 0.65f);
            DroneWeaponFx.SpawnTracer(muzzle, aim, new Color(1.0f, 0.56f, 0.18f), 0.16f, 0.085f);
            DroneWeaponFx.SpawnExplosion(targetPos, spec.Radius * 0.85f, new Color(1.0f, 0.48f, 0.12f, 0.62f));
        }
        else
        {
            CarrierCombatHelper.DamageArea(targetPos, spec.Radius, spec.Damage, 0.75f);
            CarrierCombatHelper.SpawnBurnZone(targetPos, spec.Radius, spec.BurnDps, spec.BurnSeconds);
            DroneWeaponFx.SpawnTracer(muzzle, aim, new Color(1.0f, 0.32f, 0.08f), 0.18f, 0.085f);
            DroneWeaponFx.SpawnExplosion(targetPos, spec.Radius * 0.70f, new Color(1.0f, 0.34f, 0.06f, 0.55f));
        }

        _fireCd = spec.FireInterval;
        if (AircraftCarrierPlugin.AmmoConsumeEnabled == null || AircraftCarrierPlugin.AmmoConsumeEnabled.Value)
            AmmoLeft = Mathf.Max(0, AmmoLeft - 1);
    }

    private void UpdateLed()
    {
        if (_unitMat == null) return;
        Color c;
        if (State == DroneState.Reloading)
        {
            var pulse = 0.7f + 0.9f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4.2f));
            c = new Color(0.22f, 0.92f, 1.0f) * pulse;
        }
        else
        {
            var frac = MaxAmmo > 0 ? (float)AmmoLeft / MaxAmmo : 0f;
            if (frac > 0.6f) c = new Color(0.22f, 0.92f, 1.0f) * 1.4f;
            else if (frac > 0.2f) c = new Color(1.0f, 0.72f, 0.18f) * 1.4f;
            else
            {
                var warn = 0.6f + 1.2f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 7.5f));
                c = new Color(1.0f, 0.20f, 0.16f) * warn;
            }
        }
        if (Vector4.Distance(c, _lastEmis) < 0.02f) return;
        _lastEmis = c;
        _unitMat.SetColor("_EmissionColor", c);
    }
}
