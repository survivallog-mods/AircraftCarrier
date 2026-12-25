using System;
using System.IO;
using System.Reflection;
using BepInEx;
using GameCore.HotUpdate.Battle;
using HarmonyLib;
using SurvivalLog.DefenseShared;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SurvivalLog.AircraftCarrier;

/// <summary>拦截 BattleResource.LoadGameObject 供应航母 prefab，同时向运行时提供无人机/导弹模板。</summary>
internal static class CarrierModelSupply
{
    private const string BundleResource = "SurvivalLog.AircraftCarrier.Resources.aircraftcarrier_assets";
    private static readonly DeviceModel.Shape CarrierShape =
        new(new Vector3(6.08f, 1.95f, 1.90f), new Vector3(0f, 0.975f, 0f), 2.38f, 0.95f);

    private static AssetBundle _bundle;
    private static GameObject _carrierTpl, _droneTpl, _missileTpl;
    private static Texture2D _cAlbedo, _cNormal, _cMet, _cAo;
    private static Texture2D _dAlbedo, _dNormal, _dMet, _dAo, _dEmis;
    private static Material _carrierMat, _missileBodyMat, _missileTipMat;
    private static bool _armed, _loaded, _contractTraced;
    private static int _spawned;

    internal static void Arm() => _armed = true;

    internal static GameObject DroneTemplate { get { EnsureLoaded(); return _droneTpl; } }
    internal static GameObject MissileTemplate { get { EnsureLoaded(); return _missileTpl; } }

    internal static Material CreateDroneInstanceMaterial()
    {
        EnsureLoaded();
        return CarrierMaterials.CreatePbr("DroneUnitMat", _dAlbedo, _dNormal, _dMet, _dAo,
            metallic: 0.18f, smooth: 0.48f,
            baseColor: new Color(1.16f, 1.20f, 1.26f), occlusionStrength: 0.35f,
            useMetGlossMap: false,
            emission: _dEmis, emissionColor: new Color(0.25f, 0.92f, 1.0f) * 1.4f);
    }

    internal static void ApplyMissileMaterials(GameObject missile)
    {
        if (missile == null) return;
        _missileBodyMat ??= CarrierMaterials.CreateSimpleLit("MissileBody", new Color(0.56f, 0.59f, 0.63f), 0.55f, 0.50f);
        _missileTipMat ??= CarrierMaterials.CreateSimpleLit("MissileTip", new Color(0.84f, 0.20f, 0.16f), 0.20f, 0.55f);
        foreach (var r in missile.GetComponentsInChildren<MeshRenderer>(true))
        {
            var isBody = r.gameObject.name == "Body";
            var mat = isBody ? _missileBodyMat : _missileTipMat;
            if (mat != null) r.sharedMaterial = mat;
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

            ApplyCarrierMaterial(inst);
            var contract = DeviceModel.Finalize(inst, CarrierShape, "carrier", out _);
            if (!_contractTraced)
            {
                _contractTraced = true;
                AircraftCarrierPlugin.Trace("[AC] contract: " + contract);
            }

            if (inst.GetComponent<CarrierController>() == null)
            {
                var ctrl = inst.AddComponent<CarrierController>();
                ctrl.Initialize();
            }
            _spawned++;
            AircraftCarrierPlugin.Trace($"[AC] carrier supplied #{_spawned} pos={inst.transform.position}");
            return inst;
        }
        catch (Exception e)
        {
            AircraftCarrierPlugin.Trace("[AC] Supply: " + e.Message);
            return fallback;
        }
    }

    private static void ApplyCarrierMaterial(GameObject inst)
    {
        _carrierMat ??= CarrierMaterials.CreatePbr("CarrierRuntimeMat", _cAlbedo, _cNormal, _cMet, _cAo,
            metallic: 0.16f, smooth: 0.44f,
            baseColor: new Color(1.06f, 1.08f, 1.12f), occlusionStrength: 0.38f,
            useMetGlossMap: false);
        if (_carrierMat == null) return;
        foreach (var mr in inst.GetComponentsInChildren<MeshRenderer>(true))
        {
            var mf = mr.GetComponent<MeshFilter>();
            var sub = mf != null && mf.sharedMesh != null ? Math.Max(1, mf.sharedMesh.subMeshCount) : 1;
            var arr = new Material[sub];
            for (var i = 0; i < sub; i++) arr[i] = _carrierMat;
            mr.sharedMaterials = arr;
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
            if (!File.Exists(dst))
            {
                AircraftCarrierPlugin.Trace("[AC] bundle missing: " + dst);
                return;
            }
            _bundle = AssetBundle.LoadFromFile(dst);
            if (_bundle == null)
            {
                AircraftCarrierPlugin.Trace("[AC] AssetBundle.LoadFromFile returned null");
                return;
            }
            LoadAssets();
            AircraftCarrierPlugin.Trace($"[AC] bundle loaded carrier={_carrierTpl != null} drone={_droneTpl != null} missile={_missileTpl != null}");
        }
        catch (Exception e)
        {
            AircraftCarrierPlugin.Trace("[AC] EnsureLoaded: " + e.Message);
        }
    }

    private static void LoadAssets()
    {
        _carrierMat = null; _missileBodyMat = null; _missileTipMat = null;
        var names = _bundle.GetAllAssetNames();
        for (var i = 0; i < names.Length; i++)
        {
            var n = names[i];
            var nl = n.ToLowerInvariant();
            if (!nl.EndsWith(".prefab")) continue;
            var go = _bundle.LoadAsset(n)?.TryCast<GameObject>();
            if (nl.Contains("carrierprefab")) _carrierTpl = go;
            else if (nl.Contains("droneprefab")) _droneTpl = go;
            else if (nl.Contains("missileprefab")) _missileTpl = go;
        }
        _cAlbedo = LoadTex("carrier_albedo.png");
        _cNormal = LoadTex("carrier_normal.png");
        _cMet = LoadTex("carrier_metgloss.png");
        _cAo = LoadTex("carrier_ao.png");
        _dAlbedo = LoadTex("drone_albedo.png");
        _dNormal = LoadTex("drone_normal.png");
        _dMet = LoadTex("drone_metgloss.png");
        _dAo = LoadTex("drone_ao.png");
        _dEmis = LoadTex("drone_emission.png");
    }

    private static Texture2D LoadTex(string suffix)
    {
        if (_bundle == null) return null;
        var names = _bundle.GetAllAssetNames();
        for (var i = 0; i < names.Length; i++)
        {
            if (names[i].EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                return _bundle.LoadAsset(names[i])?.TryCast<Texture2D>();
        }
        return null;
    }

    private static void ExtractEmbeddedBundle(string dstPath)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(BundleResource);
        if (stream == null)
        {
            AircraftCarrierPlugin.Trace("[AC] embedded bundle stream null: " + BundleResource);
            return;
        }
        var fi = new FileInfo(dstPath);
        if (fi.Exists && fi.Length == stream.Length) return;
        Directory.CreateDirectory(fi.DirectoryName);
        var tmp = dstPath + ".tmp";
        using (var fs = File.Create(tmp)) stream.CopyTo(fs);
        File.Move(tmp, dstPath, true);
        AircraftCarrierPlugin.Trace($"[AC] bundle extracted -> {dstPath} ({stream.Length} bytes)");
    }

    [HarmonyPatch]
    private sealed class LoadGameObject_String
    {
        private static MethodBase TargetMethod() =>
            AccessTools.Method(typeof(BattleResource), "LoadGameObject", new[] { typeof(string) });
        private static void Postfix(string __0, ref GameObject __result) =>
            __result = Supply(__0, __result, null, false, null, null, null);
    }

    [HarmonyPatch]
    private sealed class LoadGameObject_Root_Bool
    {
        private static MethodBase TargetMethod() =>
            AccessTools.Method(typeof(BattleResource), "LoadGameObject", new[] { typeof(string), typeof(GameObject), typeof(bool) });
        private static void Postfix(string __0, GameObject __1, bool __2, ref GameObject __result) =>
            __result = Supply(__0, __result, __1, __2, null, null, null);
    }

    [HarmonyPatch]
    private sealed class LoadGameObject_Root_PosEulerScale
    {
        private static MethodBase TargetMethod() =>
            AccessTools.Method(typeof(BattleResource), "LoadGameObject",
                new[] { typeof(string), typeof(GameObject), typeof(Vector3), typeof(Vector3), typeof(Vector3) });
        private static void Postfix(string __0, GameObject __1, Vector3 __2, Vector3 __3, Vector3 __4, ref GameObject __result) =>
            __result = Supply(__0, __result, __1, false, __2, __3, __4);
    }
}
