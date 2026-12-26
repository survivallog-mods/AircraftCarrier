using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SurvivalLog.AircraftCarrier;

/// <summary>无人机 3D 选中环与头顶 12 格分段弹药条视觉辅助模块。</summary>
internal sealed class DroneHudVisuals
{
    private const int BarSegments = 12;
    private static readonly Color BarBlue  = new(0.35f, 0.78f, 0.98f, 1f);
    private static readonly Color BarAmber = new(0.96f, 0.70f, 0.24f, 1f);
    private static readonly Color BarRed   = new(0.94f, 0.28f, 0.24f, 1f);
    private static readonly Color BarEmpty = new(0.14f, 0.18f, 0.23f, 1f);

    private readonly MeshRenderer[] _barCells = new MeshRenderer[BarSegments];
    private Transform _barRoot;
    private Material _ringMat;
    private GameObject _selRingGo;
    private int _lastLitCells = -1, _lastColorTier = -1;

    internal void Build(Transform parent)
    {
        BuildSelectionRing(parent);
        BuildAmmoBar(parent);
    }

    internal void SetSelected(bool selected)
    {
        if (_selRingGo != null) _selRingGo.SetActive(selected);
    }

    internal void TickSelectionRing(bool isSelected)
    {
        if (!isSelected || _selRingGo == null) return;
        var pulse = 1.0f + 0.07f * Mathf.Sin(Time.unscaledTime * 5.2f);
        _selRingGo.transform.localScale = new Vector3(pulse, 1f, pulse);
        _selRingGo.transform.Rotate(0f, 38f * Time.unscaledDeltaTime, 0f, Space.Self);
    }

    internal void FaceCamera(Camera cam)
    {
        if (_barRoot != null && cam != null) _barRoot.rotation = cam.transform.rotation;
    }

    internal void InvalidateAmmoBar() => _lastLitCells = -1;

    internal void UpdateAmmoBar(int ammoLeft, int maxAmmo, DroneState state, int reloadStartAmmo, int reloadTargetAmmo, float reloadProgress, bool force)
    {
        if (_barRoot == null || _barCells[0] == null) return;
        var frac = maxAmmo > 0 ? Mathf.Clamp01((float)ammoLeft / maxAmmo) : 0f;
        if (state == DroneState.Reloading && maxAmmo > 0)
        {
            var gained = Math.Max(1, reloadTargetAmmo - reloadStartAmmo);
            frac = Mathf.Clamp01((reloadStartAmmo + reloadProgress * gained) / maxAmmo);
        }

        var lit = Mathf.Clamp(Mathf.CeilToInt(frac * BarSegments - 0.001f), 0, BarSegments);
        var tier = frac > 0.60f ? 2 : (frac > 0.25f ? 1 : 0);
        if (!force && lit == _lastLitCells && tier == _lastColorTier && state != DroneState.Reloading) return;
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
                if (state == DroneState.Reloading && i == lit - 1)
                {
                    var p = 0.72f + 0.28f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 6f));
                    c = new Color(c.r * p, c.g * p, c.b * p, 1f);
                }
                DroneWeaponFx.SetTint(mr, c);
            }
            else DroneWeaponFx.SetTint(mr, BarEmpty);
        }
    }

    internal void Dispose()
    {
        if (_ringMat != null && _ringMat != CarrierModelSupply.FxSelRingMat) Object.Destroy(_ringMat);
        _ringMat = null;
    }

    private void BuildSelectionRing(Transform parent)
    {
        _selRingGo = new GameObject("AC_SelectRing");
        _selRingGo.transform.SetParent(parent, false);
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

    private void BuildAmmoBar(Transform parent)
    {
        var bgMat = CarrierModelSupply.FxBarBgMat;
        var cellMat = CarrierModelSupply.FxBarCellMat;
        if (bgMat == null || cellMat == null) return;

        var root = new GameObject("AC_AmmoBar");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = new Vector3(0f, 0.38f, 0f);
        _barRoot = root.transform;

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
}
