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
    private const int BarSegments = 12;
    private static readonly Color BarBlue  = new(0.35f, 0.78f, 0.98f, 1f);
    private static readonly Color BarAmber = new(0.96f, 0.70f, 0.24f, 1f);
    private static readonly Color BarRed   = new(0.94f, 0.28f, 0.24f, 1f);
    private static readonly Color BarEmpty = new(0.14f, 0.18f, 0.23f, 1f);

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

    private readonly List<Transform> _rotors = new();
    private readonly MeshRenderer[] _barCells = new MeshRenderer[BarSegments];
    private Transform _barRoot;
    private Material _unitMat, _ringMat;
    private GameObject _selRingGo;
    private Vector3 _homePos;
    private Quaternion _homeRot;
    private Zombie _target;
    private float _fireCd, _reloadTimer, _orbitAngle;
    private int _reloadStartAmmo, _reloadTargetAmmo, _lastLitCells = -1, _lastColorTier = -1;
    private Vector4 _lastEmis;
    private bool _init;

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
        if (State == DroneState.Parked && AmmoLeft <= 0 && Owner != null && !Owner.IsUnlimitedAmmo
            && CarrierArmory.GetStock(Owner, CurrentAmmo) <= 0)
            return "弹药耗尽";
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

        BuildSelectionRing();
        BuildAmmoBar();
        MaxAmmo = CurrentSpec.MaxAmmo;
        AmmoLeft = Owner.IsUnlimitedAmmo ? MaxAmmo : Mathf.Clamp(SaveData.AmmoLeft, 0, MaxAmmo);
        _reloadTargetAmmo = AmmoLeft;
        RefreshAmmoStats(refill: false);
        if (!ActiveUnits.Contains(this)) ActiveUnits.Add(this);
        _init = true;
    }

    private void BuildSelectionRing()
    {
        _selRingGo = new GameObject("AC_SelectRing");
        _selRingGo.transform.SetParent(transform, false);
        _selRingGo.transform.localPosition = new Vector3(0f, 0.05f, 0f);
        _ringMat = CarrierModelSupply.FxSelRingMat ?? CarrierMaterials.CreateUnlit("AC_SelRingMat", new Color(0.95f, 0.72f, 0.30f, 0.88f), transparent: true);
        const int segs = 18;
        const float radius = 0.36f;
        for (var i = 0; i < segs; i++)
        {
            var a = i * (Mathf.PI * 2f / segs);
            var seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var c = seg.GetComponent<Collider>();
            if (c != null) Object.Destroy(c);
            seg.transform.SetParent(_selRingGo.transform, false);
            seg.transform.localPosition = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
            seg.transform.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f);
            seg.transform.localScale = new Vector3(0.028f, 0.012f, 0.115f);
            if (_ringMat != null) seg.GetComponent<MeshRenderer>().sharedMaterial = _ringMat;
        }
        _selRingGo.SetActive(false);
    }

    /// <summary>1:1 复刻官方机器人头顶 12 格分段细长进度条（深色底框 + 独立分格 + 三段变色）。</summary>
    private void BuildAmmoBar()
    {
        var bgMat = CarrierModelSupply.FxBarBgMat;
        var cellMat = CarrierModelSupply.FxBarCellMat;
        if (bgMat == null || cellMat == null) return;

        var root = new GameObject("AC_AmmoBar");
        root.transform.SetParent(transform, false);
        root.transform.localPosition = new Vector3(0f, 0.38f, 0f);
        _barRoot = root.transform;

        // 1:1 对齐官方机器人纤细电量条比例（横向 0.44 × 纵向纤细 0.026，约 17:1）
        const float totalW = 0.44f;
        const float totalH = 0.026f;
        const float padX = 0.008f;
        const float padY = 0.0045f;
        const float gap = 0.005f;

        var bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
        var bgc = bg.GetComponent<Collider>(); if (bgc != null) Object.Destroy(bgc);
        bg.transform.SetParent(_barRoot, false);
        bg.transform.localPosition = Vector3.zero;
        bg.transform.localScale = new Vector3(totalW, totalH, 1f);
        bg.GetComponent<MeshRenderer>().sharedMaterial = bgMat;

        var innerW = totalW - padX * 2f;
        var cellW = (innerW - gap * (BarSegments - 1)) / BarSegments;
        var cellH = totalH - padY * 2f;
        var startX = -innerW * 0.5f + cellW * 0.5f;

        for (var i = 0; i < BarSegments; i++)
        {
            var cell = GameObject.CreatePrimitive(PrimitiveType.Quad);
            var cc = cell.GetComponent<Collider>(); if (cc != null) Object.Destroy(cc);
            cell.transform.SetParent(_barRoot, false);
            cell.transform.localPosition = new Vector3(startX + i * (cellW + gap), 0f, -0.003f);
            cell.transform.localScale = new Vector3(cellW, cellH, 1f);
            var mr = cell.GetComponent<MeshRenderer>();
            mr.sharedMaterial = cellMat;
            _barCells[i] = mr;
        }
    }

    internal void SetSelected(bool selected)
    {
        IsSelected = selected;
        if (_selRingGo != null) _selRingGo.SetActive(selected);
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
        _lastLitCells = -1;
        UpdateAmmoBar(force: true);
        return Math.Max(0, total);
    }

    internal void RefreshAmmoStats(bool refill)
    {
        var spec = CurrentSpec;
        MaxAmmo = spec.MaxAmmo;
        if (refill || (Owner != null && Owner.IsUnlimitedAmmo)) { AmmoLeft = MaxAmmo; ReloadProgress = 1f; }
        else AmmoLeft = Mathf.Clamp(AmmoLeft, 0, MaxAmmo);
        SaveData.AmmoLeft = AmmoLeft;
        _lastLitCells = -1;
        UpdateAmmoBar(force: true);
    }

    public void OnDestroy()
    {
        ActiveUnits.Remove(this);
        if (_unitMat != null) Object.Destroy(_unitMat);
        if (_ringMat != null && _ringMat != CarrierModelSupply.FxSelRingMat) Object.Destroy(_ringMat);
    }

    public void Update()
    {
        if (!_init || Owner == null) return;
        if (AircraftCarrierPlugin.Enabled != null && !AircraftCarrierPlugin.Enabled.Value) return;

        var scale = AircraftCarrierPlugin.DroneScale != null ? AircraftCarrierPlugin.DroneScale.Value : 1f;
        transform.localScale = Vector3.one * scale;

        if (IsSelected && _selRingGo != null)
        {
            var pulse = 1.0f + 0.07f * Mathf.Sin(Time.unscaledTime * 5.2f);
            _selRingGo.transform.localScale = new Vector3(pulse, 1f, pulse);
            _selRingGo.transform.Rotate(0f, 38f * Time.unscaledDeltaTime, 0f, Space.Self);
        }

        var dt = Time.deltaTime;
        var cruiseY = _homePos.y + 1.85f + (PadIndex % 4) * 0.18f;
        var spinDeg = (State == DroneState.Parked || State == DroneState.Reloading) ? 140f : 1850f;
        for (var i = 0; i < _rotors.Count; i++)
        {
            var r = _rotors[i];
            if (r == null) continue;
            r.Rotate(0f, 0f, ((i % 2 == 0) ? 1f : -1f) * spinDeg * dt, Space.Self);
        }

        _fireCd = Mathf.Max(0f, _fireCd - dt);
        var detRange = AircraftCarrierPlugin.DetectionRange != null ? AircraftCarrierPlugin.DetectionRange.Value : 16f;

        switch (State)
        {
            case DroneState.Parked:
                transform.position = _homePos;
                transform.rotation = _homeRot;
                ReloadProgress = 1f;
                if (AmmoLeft < MaxAmmo && TryStartReloadFromArmory())
                    break;
                if (AmmoLeft > 0 && CarrierWorldCache.FindNearest(_homePos, detRange, out _) != null)
                    State = DroneState.Takeoff;
                break;
            case DroneState.Takeoff:
                var liftPos = new Vector3(_homePos.x, cruiseY, _homePos.z);
                transform.position = Vector3.MoveTowards(transform.position, liftPos, 2.2f * dt);
                if (Vector3.Distance(transform.position, liftPos) < 0.08f) State = DroneState.Combat;
                break;
            case DroneState.Combat:
                TickCombat(dt, detRange, cruiseY);
                break;
            case DroneState.RTB:
                var approach = new Vector3(_homePos.x, cruiseY, _homePos.z);
                MoveTowardsFacing(approach, 3.8f * dt);
                if (Vector3.Distance(transform.position, approach) < 0.18f) State = DroneState.Landing;
                break;
            case DroneState.Landing:
                transform.position = Vector3.MoveTowards(transform.position, _homePos, 2.0f * dt);
                transform.rotation = Quaternion.Slerp(transform.rotation, _homeRot, dt * 6f);
                if (Vector3.Distance(transform.position, _homePos) < 0.05f)
                {
                    if (AmmoLeft < MaxAmmo && TryStartReloadFromArmory()) break;
                    State = DroneState.Parked;
                }
                break;
            case DroneState.Reloading:
                transform.position = _homePos;
                transform.rotation = _homeRot;
                var gained = Math.Max(1, _reloadTargetAmmo - _reloadStartAmmo);
                var ratioGain = (float)gained / Math.Max(1, MaxAmmo);
                var reloadDur = Mathf.Max(1.0f, CurrentSpec.ReloadSeconds * Mathf.Clamp(ratioGain, 0.20f, 1f));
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

        UpdateLed();
        UpdateAmmoBar(force: false);
    }

    public void LateUpdate()
    {
        if (_barRoot == null) return;
        var cam = Camera.main;
        if (cam != null) _barRoot.rotation = cam.transform.rotation;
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
        return true;
    }

    private void UpdateAmmoBar(bool force)
    {
        if (_barRoot == null || _barCells[0] == null) return;
        var frac = MaxAmmo > 0 ? Mathf.Clamp01((float)AmmoLeft / MaxAmmo) : 0f;
        if (State == DroneState.Reloading && MaxAmmo > 0)
        {
            var gained = Math.Max(1, _reloadTargetAmmo - _reloadStartAmmo);
            frac = Mathf.Clamp01((_reloadStartAmmo + ReloadProgress * gained) / MaxAmmo);
        }

        var lit = Mathf.Clamp(Mathf.CeilToInt(frac * BarSegments - 0.001f), 0, BarSegments);
        var tier = frac > 0.60f ? 2 : (frac > 0.25f ? 1 : 0);
        if (!force && lit == _lastLitCells && tier == _lastColorTier && State != DroneState.Reloading) return;
        _lastLitCells = lit;
        _lastColorTier = tier;

        var activeCol = tier == 2 ? BarBlue : (tier == 1 ? BarAmber : BarRed);
        for (var i = 0; i < BarSegments; i++)
        {
            var mr = _barCells[i];
            if (mr == null) continue;
            if (i < lit)
            {
                var c = activeCol;
                if (State == DroneState.Reloading && i == lit - 1)
                {
                    var p = 0.72f + 0.28f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 6f));
                    c = new Color(c.r * p, c.g * p, c.b * p, 1f);
                }
                DroneWeaponFx.SetTint(mr, c);
            }
            else DroneWeaponFx.SetTint(mr, BarEmpty);
        }
    }

    private void TickCombat(float dt, float detRange, float cruiseY)
    {
        if (AmmoLeft <= 0 && (AircraftCarrierPlugin.AmmoConsumeEnabled == null || AircraftCarrierPlugin.AmmoConsumeEnabled.Value))
        { State = DroneState.RTB; return; }

        Vector3 targetPos;
        if (_target == null || !CarrierWorldCache.TryGetPosition(_target, out targetPos)
            || Vector3.Distance(_homePos, targetPos) > detRange + 3f)
        {
            _target = CarrierWorldCache.FindNearest(_homePos, detRange, out targetPos);
            if (_target == null) { State = DroneState.RTB; return; }
        }

        _orbitAngle += dt * 0.75f;
        var desired = new Vector3(targetPos.x + Mathf.Cos(_orbitAngle) * 2.5f, cruiseY, targetPos.z + Mathf.Sin(_orbitAngle) * 2.5f);
        transform.position = Vector3.MoveTowards(transform.position, desired, 3.8f * dt);
        var look = targetPos - transform.position; look.y = 0f;
        if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look.normalized), dt * 8f);
        if (_fireCd <= 0f && Vector3.Distance(transform.position, targetPos) <= 7.8f) FireAt(_target, targetPos);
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
            var dmg = spec.Damage;
            DroneWeaponFx.SpawnMuzzleFlash(muzzle, transform.forward, new Color(1f, 0.92f, 0.55f, 0.95f), 0.34f);
            DroneWeaponFx.SpawnBulletFlight(muzzle, aim, 38f, new Color(1f, 0.90f, 0.42f, 1f), () =>
            {
                CarrierCombatHelper.DamageSingle(target, dmg);
                DroneWeaponFx.SpawnImpactSparks(aim, new Color(1f, 0.85f, 0.35f, 0.95f));
            });
        }
        else if (ammo == AmmoType.Explosive)
        {
            DroneWeaponFx.SpawnMuzzleFlash(muzzle, transform.forward, new Color(1f, 0.70f, 0.24f, 0.95f), 0.42f);
            var hitP = targetPos; var rad = spec.Radius; var dmg = spec.Damage;
            DroneWeaponFx.SpawnExplosiveShell(muzzle, aim, 17f, () =>
            {
                CarrierCombatHelper.DamageArea(hitP, rad, dmg, 0.65f);
                DroneWeaponFx.SpawnExplosion(hitP, rad, large: false);
            });
        }
        else
        {
            DroneWeaponFx.SpawnMuzzleFlash(muzzle, transform.forward, new Color(1f, 0.46f, 0.14f, 0.95f), 0.40f);
            var hitP = targetPos; var rad = spec.Radius; var dmg = spec.Damage; var dps = spec.BurnDps; var dur = spec.BurnSeconds;
            DroneWeaponFx.SpawnIncendiaryShell(muzzle, aim, 15f, () =>
            {
                CarrierCombatHelper.DamageArea(hitP, rad, dmg, 0.75f);
                CarrierCombatHelper.SpawnBurnZone(hitP, rad, dps, dur);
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

    private void UpdateLed()
    {
        if (_unitMat == null) return;
        Color c;
        if (State == DroneState.Reloading)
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
