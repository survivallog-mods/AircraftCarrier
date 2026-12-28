using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using GameCore.HotUpdate.Battle;
using HarmonyLib;
using SurvivalLog.DefenseShared;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SurvivalLog.AircraftCarrier;

/// <summary>拦截 BattleResource.LoadGameObject 供应尼米兹航母 prefab、无人机、导弹与打包特效材质。</summary>
internal static class CarrierModelSupply
{
    private const string BundleResource = "SurvivalLog.AircraftCarrier.Resources.aircraftcarrier_assets";
    private static readonly DeviceModel.Shape CarrierShape =
        new(new Vector3(6.18f, 1.68f, 1.79f), new Vector3(0f, 0.84f, 0f), 2.45f, 1.30f);

    private static AssetBundle _bundle;
    private static GameObject _carrierTpl, _droneTpl, _missileTpl, _explosionTpl;
    private static Texture2D _tUnder, _tDeck, _tPaint, _tHull, _tIsland, _tDecal, _tDoor;
    private static Texture2D _dAlbedo, _dNormal, _dAo, _dEmis;
    private static Texture2D _mRockAlb, _mRockNrm, _mBoostAlb, _mBoostNrm;
    private static readonly Dictionary<string, Material> CarrierMats = new(StringComparer.OrdinalIgnoreCase);
    private static Material _missileRocketMat, _missileBoosterMat, _droneNavLedMat;
    private static Material _fxFlash, _fxGlow, _fxSmoke, _fxBullet, _fxSelRing, _fxReticle, _fxBarBg, _fxBarCell;
    private static Material _bYellow, _bWhite, _bRed, _bBlue;
    private static bool _armed, _loaded, _contractTraced;
    private static int _spawned;

    internal static void Arm() => _armed = true;
    internal static GameObject DroneTemplate { get { EnsureLoaded(); return _droneTpl; } }
    internal static GameObject MissileTemplate { get { EnsureLoaded(); return _missileTpl; } }
    internal static GameObject MissileExplosionTemplate { get { EnsureLoaded(); return _explosionTpl; } }
    internal static Material FxFlashMat { get { EnsureLoaded(); return _fxFlash; } }
    internal static Material FxGlowMat { get { EnsureLoaded(); return _fxGlow; } }
    internal static Material FxSmokeMat { get { EnsureLoaded(); return _fxSmoke; } }
    internal static Material FxBulletMat { get { EnsureLoaded(); return _fxBullet; } }
    internal static Material FxSelRingMat { get { EnsureLoaded(); return _fxSelRing; } }
    internal static Material FxReticleMat { get { EnsureLoaded(); return _fxReticle; } }
    internal static Material FxBarBgMat { get { EnsureLoaded(); return _fxBarBg; } }
    internal static Material FxBarCellMat { get { EnsureLoaded(); return _fxBarCell; } }
    internal static Material DroneNavLedMat { get { EnsureLoaded(); return _droneNavLedMat; } }

    internal static Material CreateDroneInstanceMaterial()
    {
        EnsureLoaded();
        return CarrierMaterials.CreatePbr("DroneUnitMat", _dAlbedo, _dNormal, null, _dAo,
            metallic: 0.14f, smooth: 0.22f,
            baseColor: new Color(1.18f, 1.15f, 1.08f), occlusionStrength: 0.42f,
            useMetGlossMap: false,
            emission: _dEmis, emissionColor: new Color(0.22f, 0.90f, 1.0f) * 2.2f);
    }

    internal static void ApplyMissileMaterials(GameObject missile)
    {
        if (missile == null) return;
        EnsureLoaded();
        _missileRocketMat ??= CarrierMaterials.CreatePbr("AC_NeptuneRocket", _mRockAlb, _mRockNrm, null, null, 0.24f, 0.44f, Color.white, 0f, false);
        _missileBoosterMat ??= CarrierMaterials.CreatePbr("AC_NeptuneBooster", _mBoostAlb, _mBoostNrm, null, null, 0.28f, 0.42f, Color.white, 0f, false);
        foreach (var mr in missile.GetComponentsInChildren<MeshRenderer>(true))
        {
            var src = mr.sharedMaterials;
            var dst = new Material[src.Length];
            for (var i = 0; i < src.Length; i++)
            {
                var n = src[i] != null ? src[i].name : "";
                var isBooster = n.IndexOf("Booster", StringComparison.OrdinalIgnoreCase) >= 0;
                dst[i] = (isBooster ? _missileBoosterMat : _missileRocketMat) ?? _missileRocketMat;
            }
            mr.sharedMaterials = dst;
        }
    }

    internal static GameObject Supply(string path, GameObject fallback, GameObject root, bool worldStays,
        Vector3? localPos, Vector3? localEuler, Vector3? localScale)
    {
        try
        {
            if (!_armed || fallback != null || path == null) return fallback;
            if (AircraftCarrierPlugin.Enabled != null && !AircraftCarrierPlugin.Enabled.Value) return fallback;
            if (path.IndexOf(CarrierConfig.ResName, StringComparison.Ordinal) < 0) return fallback;

            EnsureLoaded();
            if (_carrierTpl == null) return fallback;

            var inst = Object.Instantiate(_carrierTpl)?.TryCast<GameObject>();
            if (inst == null) return fallback;
            inst.name = "AircraftCarrier";

            if (root != null)
            {
                inst.transform.SetParent(root.transform, worldStays);
                if (localPos.HasValue) inst.transform.localPosition = localPos.Value;
                if (localEuler.HasValue) inst.transform.localEulerAngles = localEuler.Value;
                if (localScale.HasValue) inst.transform.localScale = localScale.Value;
            }
            else
            {
                if (localPos.HasValue) inst.transform.position = localPos.Value;
                if (localEuler.HasValue) inst.transform.eulerAngles = localEuler.Value;
                if (localScale.HasValue) inst.transform.localScale = localScale.Value;
            }

            ApplyCarrierMaterials(inst);
            var contract = DeviceModel.Finalize(inst, CarrierShape, "carrier", out _);
            if (!_contractTraced) { _contractTraced = true; AircraftCarrierPlugin.Trace("[AC] contract: " + contract); }
            if (inst.GetComponent<CarrierController>() == null) inst.AddComponent<CarrierController>().Initialize();
            _spawned++;
            AircraftCarrierPlugin.Trace($"[AC] Nimitz supplied #{_spawned} pos={inst.transform.position}");
            return inst;
        }
        catch (Exception e) { AircraftCarrierPlugin.Trace("[AC] Supply: " + e.Message); return fallback; }
    }

    private static void EnsureCarrierMaterials()
    {
        if (CarrierMats.Count > 0) return;
        Material LitTex(string name, Texture alb, Color c, float met, float sm) =>
            CarrierMaterials.CreatePbr(name, alb, null, null, null, met, sm, c, 0f, false);
        Material LitCol(string name, Color c, float met, float sm) =>
            CarrierMaterials.CreateSimpleLit(name, c, met, sm);

        var paint = LitTex("AC_Paint", _tPaint, new Color(1.04f, 1.04f, 1.02f), 0.04f, 0.22f);
        if (paint != null)
        {
            paint.SetFloat("_AlphaClip", 1f);
            paint.SetFloat("_Cutoff", 0.08f);
            paint.EnableKeyword("_ALPHATEST_ON");
            paint.renderQueue = 2450;
        }

        void Reg(string k1, string k2, Material m)
        {
            if (m == null) return;
            CarrierMats[k1] = m;
            if (!string.IsNullOrEmpty(k2)) CarrierMats[k2] = m;
        }

        Reg("underbody_material", "NM_Underbody", LitTex("AC_Underbody", _tUnder, Color.white, 0.16f, 0.30f));
        Reg("concrete_baked",     "NM_Deck",      LitTex("AC_Deck",      _tDeck,  Color.white, 0.08f, 0.26f));
        Reg("paint_bump",         "NM_Paint",     paint);
        Reg("hull_texture",       "NM_Hull",      LitTex("AC_Hull",      _tHull,  Color.white, 0.16f, 0.32f));
        Reg("island_material",    "NM_Island",    LitTex("AC_Island",    _tIsland,Color.white, 0.16f, 0.32f));
        Reg("decal_texture",      "NM_Decal",     LitTex("AC_Decal",     _tDecal, Color.white, 0.10f, 0.28f));
        Reg("door",               "NM_Door",      LitTex("AC_Door",      _tDoor,  Color.white, 0.18f, 0.34f));
        Reg("metallic",           "NM_Metallic",  LitCol("AC_Metallic",  new Color(0.56f, 0.58f, 0.62f), 0.42f, 0.50f));
        Reg("lighter_gray",       "NM_LightGray", LitCol("AC_LightGray", new Color(0.48f, 0.51f, 0.54f), 0.16f, 0.32f));
        Reg("darker_gray",        "NM_DarkGray",  LitCol("AC_DarkGray",  new Color(0.20f, 0.22f, 0.25f), 0.18f, 0.30f));
        Reg("black",              "NM_Black",     LitCol("AC_Black",     new Color(0.10f, 0.11f, 0.13f), 0.18f, 0.28f));
        Reg("white",              "NM_White",     LitCol("AC_White",     new Color(0.76f, 0.78f, 0.78f), 0.06f, 0.26f));
        Reg("material",           "NM_Accent",    LitCol("AC_Accent",    new Color(0.46f, 0.16f, 0.13f), 0.10f, 0.30f));
        Reg("yellow_light",       "NM_YellowLight", _bYellow ?? LitCol("AC_YL", new Color(1f, 0.80f, 0.36f), 0f, 0.5f));
        Reg("white_light",        "NM_WhiteLight",  _bWhite  ?? LitCol("AC_WL", new Color(0.96f, 0.96f, 0.92f), 0f, 0.5f));
        Reg("red_light",          "NM_RedLight",    _bRed    ?? LitCol("AC_RL", new Color(0.95f, 0.24f, 0.14f), 0f, 0.5f));
        Reg("blue_light",         "NM_BlueLight",   _bBlue   ?? LitCol("AC_BL", new Color(0.32f, 0.88f, 1f), 0f, 0.5f));
        Reg("mk41_frame",         "NM_VlsFrame",    LitCol("AC_VlsFrame", new Color(0.45f, 0.46f, 0.47f), 0.20f, 0.30f));
        Reg("mk41_lid",           "NM_VlsLid",      LitCol("AC_VlsLid",   new Color(0.54f, 0.55f, 0.56f), 0.24f, 0.34f));
        Reg("mk41_inner",         "NM_VlsInner",    LitCol("AC_VlsInner", new Color(0.28f, 0.29f, 0.31f), 0.18f, 0.24f));
    }

    private static void ApplyCarrierMaterials(GameObject inst)
    {
        EnsureCarrierMaterials();
        if (CarrierMats.Count == 0 || !CarrierMats.TryGetValue("lighter_gray", out var fallbackMat) || fallbackMat == null) return;
        foreach (var mr in inst.GetComponentsInChildren<MeshRenderer>(true))
        {
            var src = mr.sharedMaterials;
            var dst = new Material[src.Length];
            Material mk41Override = null;
            var gName = mr.gameObject.name;
            if (gName.StartsWith("Mk41_", StringComparison.OrdinalIgnoreCase))
            {
                if (gName.StartsWith("Mk41_Lid", StringComparison.OrdinalIgnoreCase))
                    CarrierMats.TryGetValue("mk41_lid", out mk41Override);
                else if (gName.StartsWith("Mk41_Collar", StringComparison.OrdinalIgnoreCase)
                         || gName.Equals("Mk41_Floor", StringComparison.OrdinalIgnoreCase))
                    CarrierMats.TryGetValue("mk41_inner", out mk41Override);
                else
                    CarrierMats.TryGetValue("mk41_frame", out mk41Override);
            }
            for (var i = 0; i < src.Length; i++)
            {
                if (mk41Override != null) { dst[i] = mk41Override; continue; }
                var n = src[i] != null ? src[i].name : "";
                Material hit = null;
                if (CarrierMats.TryGetValue(n, out var exact)) hit = exact;
                else
                {
                    foreach (var kv in CarrierMats)
                        if (n.IndexOf(kv.Key, StringComparison.OrdinalIgnoreCase) >= 0) { hit = kv.Value; break; }
                }
                dst[i] = hit ?? fallbackMat;
            }
            mr.sharedMaterials = dst;
        }
    }

    private static void EnsureLoaded()
    {
        if (_loaded)
        {
            if (_carrierTpl != null && _droneTpl != null) return;
            if (_bundle != null) LoadAssets();
            return;
        }
        _loaded = true;
        try
        {
            var dst = Path.Combine(Paths.PluginPath, "AircraftCarrier", "assets", "aircraftcarrier_assets");
            ExtractEmbeddedBundle(dst);
            if (!File.Exists(dst)) { AircraftCarrierPlugin.Trace("[AC] bundle missing: " + dst); return; }
            _bundle = AssetBundle.LoadFromFile(dst);
            if (_bundle == null) { AircraftCarrierPlugin.Trace("[AC] LoadFromFile null"); return; }
            LoadAssets();
            AircraftCarrierPlugin.Trace($"[AC] Nimitz bundle loaded carrier={_carrierTpl != null} drone={_droneTpl != null} fxFlash={_fxFlash != null} fxSmoke={_fxSmoke != null}");
        }
        catch (Exception e) { AircraftCarrierPlugin.Trace("[AC] EnsureLoaded: " + e.Message); }
    }

    private static void LoadAssets()
    {
        CarrierMats.Clear(); _missileRocketMat = null; _missileBoosterMat = null;
        var names = _bundle.GetAllAssetNames();
        for (var i = 0; i < names.Length; i++)
        {
            var nl = names[i].ToLowerInvariant();
            if (nl.EndsWith(".prefab"))
            {
                var go = _bundle.LoadAsset(names[i])?.TryCast<GameObject>();
                if (nl.Contains("carrierprefab")) _carrierTpl = go;
                else if (nl.Contains("droneprefab")) _droneTpl = go;
                else if (nl.Contains("missileexplosionprefab")) _explosionTpl = go;
                else if (nl.Contains("missileprefab")) _missileTpl = go;
            }
            else if (nl.EndsWith(".mat"))
            {
                var mat = _bundle.LoadAsset(names[i])?.TryCast<Material>();
                if (mat == null) continue;
                if (nl.EndsWith("/fx_flash.mat")) _fxFlash = mat;
                else if (nl.EndsWith("/fx_glow.mat")) _fxGlow = mat;
                else if (nl.EndsWith("/fx_smoke.mat")) _fxSmoke = mat;
                else if (nl.EndsWith("/fx_bullet.mat")) _fxBullet = mat;
                else if (nl.EndsWith("/fx_selring.mat")) _fxSelRing = mat;
                else if (nl.EndsWith("/fx_reticle.mat")) _fxReticle = mat;
                else if (nl.EndsWith("/fx_barbg.mat")) _fxBarBg = mat;
                else if (nl.EndsWith("/fx_barcell.mat")) _fxBarCell = mat;
                else if (nl.EndsWith("/dronenavledmat.mat")) _droneNavLedMat = mat;
                else if (nl.EndsWith("/nm_yellowlight.mat")) _bYellow = mat;
                else if (nl.EndsWith("/nm_whitelight.mat")) _bWhite = mat;
                else if (nl.EndsWith("/nm_redlight.mat")) _bRed = mat;
                else if (nl.EndsWith("/nm_bluelight.mat")) _bBlue = mat;
            }
        }
        _tUnder  = LoadTex("image_0_dark.png") ?? LoadTex("image_0.png");
        _tDeck   = LoadTex("image_1_lit.png");
        _tPaint  = LoadTex("image_3_alpha.png");
        _tHull   = LoadTex("image_4_lit.png");
        _tIsland = LoadTex("image_6_lit.png");
        _tDecal  = LoadTex("image_7.png");
        _tDoor   = LoadTex("image_9.png");
        _dAlbedo = LoadTex("drone_albedo.png"); _dNormal = LoadTex("drone_normal.png");
        _dAo = LoadTex("drone_ao.png"); _dEmis = LoadTex("drone_emission.png");
        _mRockAlb = LoadTex("rocket_basecolor.png"); _mRockNrm = LoadTex("rocket_normal.png");
        _mBoostAlb = LoadTex("booster_001_basecolor.png"); _mBoostNrm = LoadTex("booster_001_normal.png");
    }

    private static Texture2D LoadTex(string suffix)
    {
        var names = _bundle.GetAllAssetNames();
        for (var i = 0; i < names.Length; i++)
            if (names[i].ToLowerInvariant().EndsWith(suffix, StringComparison.Ordinal))
                return _bundle.LoadAsset(names[i])?.TryCast<Texture2D>();
        return null;
    }

    private static void ExtractEmbeddedBundle(string dst)
    {
        using var src = Assembly.GetExecutingAssembly().GetManifestResourceStream(BundleResource);
        if (src == null) return;
        Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
        if (File.Exists(dst) && new FileInfo(dst).Length == src.Length) return;
        using var fs = new FileStream(dst, FileMode.Create, FileAccess.Write, FileShare.Read);
        src.CopyTo(fs);
        AircraftCarrierPlugin.Trace($"[AC] bundle extracted -> {dst} ({src.Length} bytes)");
    }

    [HarmonyPatch]
    private static class LoadGo1 { private static MethodBase TargetMethod() => AccessTools.Method(typeof(BattleResource), "LoadGameObject", new[] { typeof(string) }); private static void Postfix(string __0, ref GameObject __result) => __result = Supply(__0, __result, null, false, null, null, null); }
    [HarmonyPatch]
    private static class LoadGo2 { private static MethodBase TargetMethod() => AccessTools.Method(typeof(BattleResource), "LoadGameObject", new[] { typeof(string), typeof(GameObject), typeof(bool) }); private static void Postfix(string __0, GameObject __1, bool __2, ref GameObject __result) => __result = Supply(__0, __result, __1, __2, null, null, null); }
    [HarmonyPatch]
    private static class LoadGo3 { private static MethodBase TargetMethod() => AccessTools.Method(typeof(BattleResource), "LoadGameObject", new[] { typeof(string), typeof(GameObject), typeof(Vector3), typeof(Vector3), typeof(Vector3) }); private static void Postfix(string __0, GameObject __1, Vector3 __2, Vector3 __3, Vector3 __4, ref GameObject __result) => __result = Supply(__0, __result, __1, false, __2, __3, __4); }
}
