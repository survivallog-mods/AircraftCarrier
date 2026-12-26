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

/// <summary>单架舰载武装无人机：起降作战、逐步补弹、12 格仿官方机器人分格电量/弹药条、三弹种升级。</summary>
internal sealed class DroneUnit : MonoBehaviour
{
    internal static readonly List<DroneUnit> ActiveUnits = new();

    internal CarrierController Owner { get; private set; }
    internal int PadIndex { get; private set; }
    internal DroneState State { get; private set; } = DroneState.Parked;
    internal int AmmoLeft { get; private set; }
    internal int MaxAmmo { get; private set; } = 60;
    internal float ReloadProgress { get; private set; } = 1f;
    internal bool IsSelected { get; private set; }

    internal DroneSaveData SaveData => Owner.SaveData.GetDrone(PadIndex);
    internal AmmoType CurrentAmmo => SaveData.CurrentAmmo;
    internal int CurrentAmmoLevel => SaveData.GetLevel(CurrentAmmo);
    internal AmmoLevelSpec CurrentSpec => CarrierRules.GetAmmoSpec(CurrentAmmo, CurrentAmmoLevel);
    internal int FireTechLv => Owner != null ? Owner.FirepowerTechLv : 0;
    internal int EffectiveDamage => CarrierRules.ComputeDroneDamage(CurrentSpec.Damage, FireTechLv);
    internal float EffectiveBurnDps => CarrierRules.ComputeDroneBurnDps(CurrentSpec.BurnDps, FireTechLv);
    internal int EffectiveMaxAmmo => CarrierRules.ComputeDroneMaxAmmo(CurrentSpec.MaxAmmo, FireTechLv);
    internal float EffectiveReloadSeconds => CarrierRules.ComputeDroneReloadSeconds(CurrentSpec.ReloadSeconds, FireTechLv);
    private Vector3 CarrierCenter => Owner != null ? Owner.transform.position : _homePos;

    private readonly List<Transform> _rotors = new();
    private readonly DroneHudVisuals _hud = new();
    private Material _unitMat;
    private Vector3 _homePos;
    private Quaternion _homeRot;
    private Zombie _target;
    private float _fireCd, _reloadTimer, _orbitAngle, _loiterTimer, _rescanCd;
    private int _reloadStartAmmo, _reloadTargetAmmo;
    private Vector4 _lastEmis;
    private bool _init, _rtbForReload;

    public DroneUnit(IntPtr p) : base(p) { }
    public DroneUnit() { }

    internal static string StateText(DroneState s) => s switch
    {
        DroneState.Parked => "甲板待命",
        DroneState.Takeoff => "垂直起飞",
        DroneState.Combat => "交战中",
        DroneState.RTB => "返航中",
        DroneState.Landing => "降落中",
        DroneState.Reloading => "补弹充能",
        _ => "待命"
    };

    internal string GetDisplayState()
    {
        if (Owner != null && !Owner.IsPowered && State == DroneState.Parked)
            return "停电待机";
        if (State == DroneState.Parked && AmmoLeft <= 0 && Owner != null && !Owner.IsUnlimitedAmmo
            && CarrierArmory.GetStock(Owner, CurrentAmmo) <= 0)
            return "弹药耗尽";
        if (State == DroneState.Combat && _target == null && _loiterTimer > 0f)
            return "空中巡逻";
        return StateText(State);
    }

    internal void Init(CarrierController owner, int padIndex, Vector3 homePos, Quaternion homeRot)
    {
        Owner = owner;
        PadIndex = padIndex;
        _homePos = homePos;
        _homeRot = homeRot;
        _orbitAngle = padIndex * (Mathf.PI * 2f / CarrierRules.MaxDronePads);

        transform.position = homePos;
        transform.rotation = homeRot;

        var col = gameObject.GetComponent<SphereCollider>();
        if (col == null) col = gameObject.AddComponent<SphereCollider>();
        col.radius = 0.40f;
        col.center = new Vector3(0f, 0.14f, 0f);

        _unitMat = CarrierModelSupply.CreateDroneInstanceMaterial();
        var navLedMat = CarrierModelSupply.DroneNavLedMat ?? CarrierMaterials.CreateUnlit("AC_DroneNavLed", new Color(0.22f, 0.94f, 1.0f));
        if (_unitMat != null)
        {
            foreach (var mr in GetComponentsInChildren<MeshRenderer>(true))
            {
                if (mr.gameObject.name.StartsWith("DroneNavLed"))
                {
                    if (navLedMat != null) mr.sharedMaterial = navLedMat;
                    continue;
                }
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

        _hud.Build(transform);
        MaxAmmo = EffectiveMaxAmmo;
        AmmoLeft = Owner.IsUnlimitedAmmo ? MaxAmmo : Mathf.Clamp(SaveData.AmmoLeft, 0, MaxAmmo);
        _reloadTargetAmmo = AmmoLeft;
        RefreshAmmoStats(refill: false);
        if (!ActiveUnits.Contains(this)) ActiveUnits.Add(this);
        _init = true;
    }

    internal void SetSelected(bool selected)
    {
        IsSelected = selected;
        _hud.SetSelected(selected);
    }

    internal void SyncHome(Vector3 homePos, Quaternion homeRot)
    {
        _homePos = homePos;
        _homeRot = homeRot;
        if (State == DroneState.Parked || State == DroneState.Reloading)
        {
            transform.position = homePos;
            transform.rotation = homeRot;
        }
    }

    internal int UnloadAllAmmo()
    {
        var total = State == DroneState.Reloading ? Math.Max(AmmoLeft, _reloadTargetAmmo) : AmmoLeft;
        AmmoLeft = 0;
        _reloadStartAmmo = 0;
        _reloadTargetAmmo = 0;
        ReloadProgress = 1f;
        if (State == DroneState.Reloading) State = DroneState.Parked;
        SaveData.AmmoLeft = 0;
        _hud.InvalidateAmmoBar();
        UpdateAmmoBar(force: true);
        return Math.Max(0, total);
    }

    internal void RefreshAmmoStats(bool refill)
    {
        MaxAmmo = EffectiveMaxAmmo;
        if (refill || (Owner != null && Owner.IsUnlimitedAmmo)) { AmmoLeft = MaxAmmo; ReloadProgress = 1f; }
        else AmmoLeft = Mathf.Clamp(AmmoLeft, 0, MaxAmmo);
        SaveData.AmmoLeft = AmmoLeft;
        _hud.InvalidateAmmoBar();
        UpdateAmmoBar(force: true);
    }

    public void OnDestroy()
    {
        ActiveUnits.Remove(this);
        if (_unitMat != null) Object.Destroy(_unitMat);
        _hud.Dispose();
    }

    public void Update()
    {
        if (!_init || Owner == null) return;
        if (AircraftCarrierPlugin.Enabled != null && !AircraftCarrierPlugin.Enabled.Value) return;

        var scale = AircraftCarrierPlugin.DroneScale != null ? AircraftCarrierPlugin.DroneScale.Value : 1f;
        transform.localScale = Vector3.one * scale;
        _hud.TickSelectionRing(IsSelected);

        var dt = Time.deltaTime;
        var powered = Owner == null || Owner.IsPowered;
        var cruiseY = _homePos.y + 1.85f + (PadIndex % 4) * 0.18f;
        var spinDeg = !powered ? 0f : ((State == DroneState.Parked || State == DroneState.Reloading) ? 140f : 1850f);
        for (var i = 0; i < _rotors.Count; i++)
        {
            var r = _rotors[i];
            if (r == null) continue;
            r.Rotate(0f, 0f, ((i % 2 == 0) ? 1f : -1f) * spinDeg * dt, Space.Self);
        }

        _fireCd = Mathf.Max(0f, _fireCd - dt);
        _rescanCd = Mathf.Max(0f, _rescanCd - dt);
        var detRange = Owner != null ? Owner.EffectiveDetectionRange : CarrierRules.BaseDetectionRange;
        var airborneRange = CarrierRules.ComputeAirborneSearchRange(detRange);
        var carrierCenter = CarrierCenter;

        switch (State)
        {
            case DroneState.Parked:
                transform.position = _homePos;
                transform.rotation = _homeRot;
                ReloadProgress = 1f;
                _rtbForReload = false;
                _loiterTimer = 0f;
                _target = null;
                if (!powered) break;
                var hasThreat = CarrierWorldCache.FindNearest(carrierCenter, detRange, out _) != null;
                if (hasThreat)
                {
                    if (AmmoLeft >= CarrierRules.ComputeDroneScrambleMinAmmo(MaxAmmo))
                    {
                        State = DroneState.Takeoff;
                        break;
                    }
                    if (AmmoLeft < MaxAmmo && TryStartReloadFromArmory()) break;
                    if (AmmoLeft > 0) State = DroneState.Takeoff;
                }
                else if (AmmoLeft < MaxAmmo) TryStartReloadFromArmory();
                break;
            case DroneState.Takeoff:
                if (!powered) { EnterRtb(forReload: false); break; }
                var liftPos = new Vector3(_homePos.x, cruiseY, _homePos.z);
                transform.position = Vector3.MoveTowards(transform.position, liftPos, 2.2f * dt);
                if (Vector3.Distance(transform.position, liftPos) < 0.08f)
                {
                    _loiterTimer = 0f;
                    _rescanCd = 0f;
                    State = DroneState.Combat;
                }
                break;
            case DroneState.Combat:
                if (!powered) { EnterRtb(forReload: false); break; }
                TickCombat(dt, carrierCenter, airborneRange, cruiseY);
                break;
            case DroneState.RTB:
                if (powered && TryResumeAirborneCombat(carrierCenter, airborneRange)) break;
                var approach = new Vector3(_homePos.x, cruiseY, _homePos.z);
                MoveTowardsFacing(approach, 3.8f * dt);
                if (Vector3.Distance(transform.position, approach) < 0.18f) State = DroneState.Landing;
                break;
            case DroneState.Landing:
                if (powered && TryResumeAirborneCombat(carrierCenter, airborneRange)) break;
                transform.position = Vector3.MoveTowards(transform.position, _homePos, 2.0f * dt);
                transform.rotation = Quaternion.Slerp(transform.rotation, _homeRot, dt * 6f);
                if (Vector3.Distance(transform.position, _homePos) < 0.05f)
                {
                    _rtbForReload = false;
                    if (powered && AmmoLeft < MaxAmmo && TryStartReloadFromArmory()) break;
                    State = DroneState.Parked;
                }
                break;
            case DroneState.Reloading:
                transform.position = _homePos;
                transform.rotation = _homeRot;
                if (!powered) break;
                var gained = Math.Max(1, _reloadTargetAmmo - _reloadStartAmmo);
                var ratioGain = (float)gained / Math.Max(1, MaxAmmo);
                var reloadDur = Mathf.Max(0.8f, EffectiveReloadSeconds * Mathf.Clamp(ratioGain, 0.20f, 1f));
                _reloadTimer += dt;
                ReloadProgress = Mathf.Clamp01(_reloadTimer / reloadDur);
                AmmoLeft = Mathf.Clamp(_reloadStartAmmo + Mathf.FloorToInt(ReloadProgress * gained), 0, _reloadTargetAmmo);
                if (ReloadProgress >= 1f)
                {
                    AmmoLeft = _reloadTargetAmmo;
                    SaveData.AmmoLeft = AmmoLeft;
                    ReloadProgress = 1f;
                    State = DroneState.Parked;
                }
                break;
        }

        UpdateLed(powered);
        UpdateAmmoBar(force: false);
    }

    public void LateUpdate() => _hud.FaceCamera(Camera.main);

    private void EnterRtb(bool forReload)
    {
        _rtbForReload = forReload;
        _target = null;
        _loiterTimer = 0f;
        _rescanCd = 0.25f;
        State = DroneState.RTB;
    }

    private bool TryResumeAirborneCombat(Vector3 carrierCenter, float airborneRange)
    {
        if (_rtbForReload || AmmoLeft <= 0 || _rescanCd > 0f) return false;
        _rescanCd = 0.25f;
        var found = CarrierWorldCache.FindBestAirborneTarget(carrierCenter, transform.position, airborneRange, out _);
        if (found == null) return false;
        _target = found;
        _loiterTimer = 0f;
        State = DroneState.Combat;
        return true;
    }

    private static float HorizontalSqrDist(Vector3 a, Vector3 b)
    {
        var dx = a.x - b.x;
        var dz = a.z - b.z;
        return dx * dx + dz * dz;
    }

    private bool TryStartReloadFromArmory()
    {
        var need = MaxAmmo - AmmoLeft;
        if (need <= 0) return false;
        int take;
        if (Owner != null && Owner.IsUnlimitedAmmo) take = need;
        else take = CarrierArmory.TakeForDrone(Owner, CurrentAmmo, need);
        if (take <= 0) return false;
        State = DroneState.Reloading;
        _reloadStartAmmo = AmmoLeft;
        _reloadTargetAmmo = Mathf.Clamp(AmmoLeft + take, 0, MaxAmmo);
        // 已从弹药库实扣，立即写入目标余弹防止中途退档吞弹
        SaveData.AmmoLeft = _reloadTargetAmmo;
        Owner?.MarkSaveDirty();
        _reloadTimer = 0f;
        ReloadProgress = 0f;
        CarrierAudio.PlayDroneReload(_homePos);
        return true;
    }

    private void UpdateAmmoBar(bool force) =>
        _hud.UpdateAmmoBar(AmmoLeft, MaxAmmo, State, _reloadStartAmmo, _reloadTargetAmmo, ReloadProgress, force);

    private void TickCombat(float dt, Vector3 carrierCenter, float airborneRange, float cruiseY)
    {
        if (AmmoLeft <= 0 && (AircraftCarrierPlugin.AmmoConsumeEnabled == null || AircraftCarrierPlugin.AmmoConsumeEnabled.Value))
        { EnterRtb(forReload: true); return; }

        var leash = airborneRange + 3f;
        var targetPos = Vector3.zero;
        var valid = _target != null
            && CarrierWorldCache.TryGetPosition(_target, out targetPos)
            && HorizontalSqrDist(carrierCenter, targetPos) <= leash * leash;
        if (!valid)
        {
            if (_target != null || _rescanCd <= 0f)
            {
                _rescanCd = 0.20f;
                _target = CarrierWorldCache.FindBestAirborneTarget(carrierCenter, transform.position, airborneRange, out targetPos);
            }
            if (_target == null)
            {
                _loiterTimer += dt;
                var overwatch = new Vector3(carrierCenter.x, cruiseY, carrierCenter.z);
                MoveTowardsFacing(overwatch, 2.4f * dt);
                if (_loiterTimer >= CarrierRules.DroneAirborneLoiterSeconds) EnterRtb(forReload: false);
                return;
            }
        }

        _loiterTimer = 0f;
        _orbitAngle += dt * 0.75f;
        var desired = new Vector3(targetPos.x + Mathf.Cos(_orbitAngle) * 2.5f, cruiseY, targetPos.z + Mathf.Sin(_orbitAngle) * 2.5f);
        transform.position = Vector3.MoveTowards(transform.position, desired, 3.8f * dt);
        var look = targetPos - transform.position; look.y = 0f;
        if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look.normalized), dt * 8f);
        var engageRange = Owner != null ? Owner.EffectiveDroneEngageRange : CarrierRules.BaseDroneEngageRange;
        if (_fireCd <= 0f && Vector3.Distance(transform.position, targetPos) <= engageRange) FireAt(_target, targetPos);
    }

    private void MoveTowardsFacing(Vector3 dest, float step)
    {
        var dir = dest - transform.position;
        transform.position = Vector3.MoveTowards(transform.position, dest, step);
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir.normalized), Time.deltaTime * 7f);
    }

    private void FireAt(Zombie target, Vector3 targetPos)
    {
        var spec = CurrentSpec;
        var muzzle = transform.position + transform.forward * 0.22f + Vector3.down * 0.06f;
        var aim = targetPos + Vector3.up * 0.65f;
        var ammo = CurrentAmmo;

        if (ammo == AmmoType.Normal)
        {
            var dmg = EffectiveDamage;
            CarrierAudio.PlayBulletFire(muzzle);
            DroneWeaponFx.SpawnMuzzleFlash(muzzle, transform.forward, new Color(1f, 0.92f, 0.55f, 0.95f), 0.34f);
            DroneWeaponFx.SpawnBulletFlight(muzzle, aim, 38f, new Color(1f, 0.90f, 0.42f, 1f), () =>
            {
                CarrierCombatHelper.DamageSingle(target, dmg);
                CarrierAudio.PlayBulletHit(aim);
                DroneWeaponFx.SpawnImpactSparks(aim, new Color(1f, 0.85f, 0.35f, 0.95f));
            });
        }
        else if (ammo == AmmoType.Explosive)
        {
            CarrierAudio.PlayExplosiveFire(muzzle);
            DroneWeaponFx.SpawnMuzzleFlash(muzzle, transform.forward, new Color(1f, 0.70f, 0.24f, 0.95f), 0.42f);
            var hitP = targetPos; var rad = spec.Radius; var dmg = EffectiveDamage;
            DroneWeaponFx.SpawnExplosiveShell(muzzle, aim, 17f, () =>
            {
                CarrierCombatHelper.DamageArea(hitP, rad, dmg, 0.65f);
                CarrierAudio.PlayExplosiveBoom(hitP);
                DroneWeaponFx.SpawnExplosion(hitP, rad, large: false);
            });
        }
        else
        {
            CarrierAudio.PlayIncendiaryFire(muzzle);
            DroneWeaponFx.SpawnMuzzleFlash(muzzle, transform.forward, new Color(1f, 0.46f, 0.14f, 0.95f), 0.40f);
            var hitP = targetPos; var rad = spec.Radius; var dmg = EffectiveDamage; var dps = EffectiveBurnDps; var dur = spec.BurnSeconds;
            DroneWeaponFx.SpawnIncendiaryShell(muzzle, aim, 15f, () =>
            {
                CarrierCombatHelper.DamageArea(hitP, rad, dmg, 0.75f);
                CarrierCombatHelper.SpawnBurnZone(hitP, rad, dps, dur);
                CarrierAudio.PlayIncendiaryBoom(hitP);
                DroneWeaponFx.SpawnImpactSparks(hitP + Vector3.up * 0.35f, new Color(1f, 0.48f, 0.10f, 0.95f));
            });
        }

        _fireCd = spec.FireInterval;
        if (Owner == null || !Owner.IsUnlimitedAmmo)
        {
            AmmoLeft = Mathf.Max(0, AmmoLeft - 1);
            SaveData.AmmoLeft = AmmoLeft;
            Owner?.MarkSaveDirty();
        }
    }

    private void UpdateLed(bool powered)
    {
        if (_unitMat == null) return;
        Color c;
        if (!powered) c = Color.black;
        else if (State == DroneState.Reloading)
            c = new Color(0.22f, 0.92f, 1.0f) * (0.7f + 0.9f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4.2f)));
        else
        {
            var frac = MaxAmmo > 0 ? (float)AmmoLeft / MaxAmmo : 0f;
            if (frac > 0.6f) c = new Color(0.22f, 0.92f, 1.0f) * 1.4f;
            else if (frac > 0.25f) c = new Color(1.0f, 0.72f, 0.18f) * 1.4f;
            else c = new Color(1.0f, 0.20f, 0.16f) * (0.6f + 1.2f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 7.5f)));
        }
        if (Vector4.Distance(c, _lastEmis) < 0.02f) return;
        _lastEmis = c;
        _unitMat.SetColor("_EmissionColor", c);
    }
}
