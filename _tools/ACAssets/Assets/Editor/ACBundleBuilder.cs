using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class ACBundleBuilder
{
    private const string NimitzDir = "Assets/CarrierNimitz";
    private const string NimitzTexDir = "Assets/CarrierNimitz/tex";
    private const string NimitzMissileTexDir = "Assets/CarrierNimitz/missile_tex";
    private const string NimitzFxDir = "Assets/CarrierNimitz/fx";
    private const string V2Dir = "Assets/CarrierV2";
    private const string OutPrefabDir = "Assets/CarrierBundle";
    private const string PipelinePath = "Assets/EGUrpAsset.asset";
    private const string BundleName = "aircraftcarrier_assets";
    private const string BundleOutDir = "BundleOutput";
    private const string IconSrcPath = @"E:\Game\Mod\survivallog-mods\AircraftCarrier\work\nimitz\icon_src.png";
    private const string MissileIconSrcPath = @"E:\Game\Mod\survivallog-mods\AircraftCarrier\work\nimitz\missile_icon_src.png";
    private const string ReviewDir = @"E:\Game\Mod\survivallog-mods\AircraftCarrier\work\nimitz\review";

    private static void EnsureUrp()
    {
        var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
        if (pipeline == null) throw new Exception("Missing EGUrpAsset.asset");
        GraphicsSettings.defaultRenderPipeline = pipeline;
        QualitySettings.renderPipeline = pipeline;
    }

    public static void BuildAll()
    {
        ShaderUtil.allowAsyncCompilation = false;
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        EnsureUrp();

        ConfigureTextures();
        ConfigureModels();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        if (!AssetDatabase.IsValidFolder(OutPrefabDir))
            AssetDatabase.CreateFolder("Assets", "CarrierBundle");

        var carrierMats = BuildCarrierMaterials();
        var fxMats = BuildFxMaterials();
        var droneMat = BuildDroneMat();
        var missileMats = BuildMissileMaterials();

        var carrierPrefab = BuildCarrierPrefab(carrierMats);
        var dronePrefab = BuildDronePrefab(droneMat);
        var missilePrefab = BuildMissilePrefab(missileMats);
        var (expPrefab, expMats, expTexPaths) = ACExplosionBuilder.Build();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        MarkBundleAssets(carrierPrefab, dronePrefab, missilePrefab, expPrefab, carrierMats, missileMats, fxMats, expMats, expTexPaths);

        var outFull = Path.GetFullPath(BundleOutDir);
        Directory.CreateDirectory(outFull);
        var manifest = BuildPipeline.BuildAssetBundles(
            outFull,
            BuildAssetBundleOptions.None,
            BuildTarget.StandaloneWindows64);
        if (manifest == null) throw new Exception("BuildAssetBundles returned null");

        var bundlePath = Path.Combine(outFull, BundleName);
        if (!File.Exists(bundlePath)) throw new Exception("Bundle missing: " + bundlePath);
        Debug.Log($"[ACBundle] Built {bundlePath} size={new FileInfo(bundlePath).Length / (1024.0 * 1024.0):F2} MB");

        RenderIcon(carrierPrefab, dronePrefab, carrierMats, droneMat);
        RenderMissileIcon(missilePrefab);
        RenderReviewShots(carrierPrefab, dronePrefab, carrierMats, droneMat);
        ACExplosionPreview.RenderAll(expPrefab);
    }

    private static void ConfigureTextures()
    {
        var specs = new[]
        {
            ($"{NimitzTexDir}/Image_0_dark.png", 1024, false, true, TextureWrapMode.Repeat),
            ($"{NimitzTexDir}/Image_1_lit.png", 2048, false, true, TextureWrapMode.Repeat),
            ($"{NimitzTexDir}/Image_3_alpha.png", 2048, false, true, TextureWrapMode.Repeat),
            ($"{NimitzTexDir}/Image_4_lit.png", 2048, false, true, TextureWrapMode.Repeat),
            ($"{NimitzTexDir}/Image_6_lit.png", 2048, false, true, TextureWrapMode.Repeat),
            ($"{NimitzTexDir}/Image_7.png", 1024, false, true, TextureWrapMode.Repeat),
            ($"{NimitzTexDir}/Image_9.png", 1024, false, true, TextureWrapMode.Repeat),
            ($"{NimitzFxDir}/fx_flash.png", 128, false, true, TextureWrapMode.Clamp),
            ($"{NimitzFxDir}/fx_glow.png", 128, false, true, TextureWrapMode.Clamp),
            ($"{NimitzFxDir}/fx_smoke.png", 128, false, true, TextureWrapMode.Clamp),
            ($"{NimitzFxDir}/fx_reticle.png", 512, false, true, TextureWrapMode.Clamp),
            ($"{NimitzMissileTexDir}/Rocket_BaseColor.png", 1024, false, true, TextureWrapMode.Clamp),
            ($"{NimitzMissileTexDir}/Rocket_Normal.png", 1024, true, false, TextureWrapMode.Clamp),
            ($"{NimitzMissileTexDir}/Booster_001_BaseColor.png", 1024, false, true, TextureWrapMode.Clamp),
            ($"{NimitzMissileTexDir}/Booster_001_Normal.png", 1024, true, false, TextureWrapMode.Clamp),
            ($"{V2Dir}/drone_albedo.png", 1024, false, true, TextureWrapMode.Clamp),
            ($"{V2Dir}/drone_normal.png", 1024, true, false, TextureWrapMode.Clamp),
            ($"{V2Dir}/drone_ao.png", 512, false, true, TextureWrapMode.Clamp),
            ($"{V2Dir}/drone_emission.png", 1024, false, true, TextureWrapMode.Clamp),
        };
        foreach (var (path, maxSize, isNormal, srgb, wrap) in specs)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) throw new Exception("Missing texture importer: " + path);
            ti.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = srgb;
            ti.alphaIsTransparency = !isNormal;
            ti.maxTextureSize = maxSize;
            ti.textureCompression = TextureImporterCompression.Compressed;
            ti.crunchedCompression = false;
            ti.wrapMode = wrap;
            ti.mipmapEnabled = true;
            ti.anisoLevel = 8;
            ti.SaveAndReimport();
        }
    }

    private static void ConfigureModels()
    {
        var cmi = AssetImporter.GetAtPath($"{NimitzDir}/nimitz_carrier.fbx") as ModelImporter;
        if (cmi == null) throw new Exception("Missing nimitz_carrier.fbx");
        cmi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        cmi.importNormals = ModelImporterNormals.Import;
        cmi.importTangents = ModelImporterTangents.CalculateMikk;
        cmi.meshCompression = ModelImporterMeshCompression.Medium;
        cmi.isReadable = false;
        cmi.SaveAndReimport();

        var mmi = AssetImporter.GetAtPath($"{NimitzDir}/neptune_missile.fbx") as ModelImporter;
        if (mmi == null) throw new Exception("Missing neptune_missile.fbx");
        mmi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        mmi.importNormals = ModelImporterNormals.Import;
        mmi.importTangents = ModelImporterTangents.CalculateMikk;
        mmi.meshCompression = ModelImporterMeshCompression.Medium;
        mmi.isReadable = false;
        mmi.SaveAndReimport();

        var dmi = AssetImporter.GetAtPath($"{V2Dir}/drone_v2.fbx") as ModelImporter;
        if (dmi == null) throw new Exception("Missing drone_v2.fbx");
        dmi.materialImportMode = ModelImporterMaterialImportMode.None;
        dmi.importNormals = ModelImporterNormals.Import;
        dmi.importTangents = ModelImporterTangents.CalculateMikk;
        dmi.meshCompression = ModelImporterMeshCompression.High;
        dmi.isReadable = false;
        dmi.SaveAndReimport();
    }

    private static Dictionary<string, Material> BuildCarrierMaterials()
    {
        var paintMat = BuildTexLit("NM_Paint", "Image_3_alpha.png", new Color(1.04f, 1.04f, 1.02f), 0.04f, 0.22f);
        paintMat.SetFloat("_AlphaClip", 1f);
        paintMat.SetFloat("_Cutoff", 0.08f);
        paintMat.EnableKeyword("_ALPHATEST_ON");
        paintMat.renderQueue = 2450;

        var map = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase)
        {
            ["underbody_material"] = BuildTexLit("NM_Underbody", "Image_0_dark.png", Color.white, 0.16f, 0.30f),
            ["concrete_baked"]     = BuildTexLit("NM_Deck",      "Image_1_lit.png",  Color.white, 0.08f, 0.26f),
            ["paint_bump"]         = paintMat,
            ["hull_texture"]       = BuildTexLit("NM_Hull",      "Image_4_lit.png",  Color.white, 0.16f, 0.32f),
            ["island_material"]    = BuildTexLit("NM_Island",    "Image_6_lit.png",  Color.white, 0.16f, 0.32f),
            ["decal_texture"]      = BuildTexLit("NM_Decal",     "Image_7.png",      Color.white, 0.10f, 0.28f),
            ["door"]               = BuildTexLit("NM_Door",      "Image_9.png",      Color.white, 0.18f, 0.34f),
            ["metallic"]           = BuildSimpleLitMat("NM_Metallic",    new Color(0.56f, 0.58f, 0.62f), 0.42f, 0.50f),
            ["lighter_gray"]       = BuildSimpleLitMat("NM_LightGray",   new Color(0.48f, 0.51f, 0.54f), 0.16f, 0.32f),
            ["darker_gray"]        = BuildSimpleLitMat("NM_DarkGray",    new Color(0.20f, 0.22f, 0.25f), 0.18f, 0.30f),
            ["black"]              = BuildSimpleLitMat("NM_Black",       new Color(0.10f, 0.11f, 0.13f), 0.18f, 0.28f),
            ["white"]              = BuildSimpleLitMat("NM_White",       new Color(0.76f, 0.78f, 0.78f), 0.06f, 0.26f),
            ["material"]           = BuildSimpleLitMat("NM_Accent",      new Color(0.46f, 0.16f, 0.13f), 0.10f, 0.30f),
            ["yellow_light"]       = BuildCustomUnlit("NM_YellowLight",  new Color(1.00f, 0.80f, 0.36f)),
            ["white_light"]        = BuildCustomUnlit("NM_WhiteLight",   new Color(0.96f, 0.96f, 0.92f)),
            ["red_light"]          = BuildCustomUnlit("NM_RedLight",     new Color(0.95f, 0.24f, 0.14f)),
            ["blue_light"]         = BuildCustomUnlit("NM_BlueLight",    new Color(0.32f, 0.88f, 1.00f)),
            ["mk41_frame"]         = BuildSimpleLitMat("NM_VlsFrame",    new Color(0.45f, 0.46f, 0.47f), 0.20f, 0.30f),
            ["mk41_lid"]           = BuildSimpleLitMat("NM_VlsLid",      new Color(0.54f, 0.55f, 0.56f), 0.24f, 0.34f),
            ["mk41_inner"]         = BuildSimpleLitMat("NM_VlsInner",    new Color(0.28f, 0.29f, 0.31f), 0.18f, 0.24f),
        };
        return map;
    }

    private static List<Material> BuildFxMaterials()
    {
        var shAdd = Shader.Find("AC/FxAdditive");
        var shAlp = Shader.Find("AC/FxAlpha");
        var shUnl = Shader.Find("AC/FxUnlit");
        if (shAdd == null || shAlp == null || shUnl == null)
            throw new Exception($"Missing custom FX shaders add={shAdd!=null} alp={shAlp!=null} unl={shUnl!=null}");

        var list = new List<Material>();
        Material Make(string name, Shader sh, string texFile, Color col, float intensity = -1f)
        {
            var path = $"{OutPrefabDir}/{name}.mat";
            AssetDatabase.DeleteAsset(path);
            var m = new Material(sh) { name = name };
            if (!string.IsNullOrEmpty(texFile))
                m.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>($"{NimitzFxDir}/{texFile}"));
            m.SetColor("_Color", col);
            if (intensity >= 0f) m.SetFloat("_Intensity", intensity);
            AssetDatabase.CreateAsset(m, path);
            list.Add(m);
            return m;
        }

        Make("Fx_Flash",   shAdd, "fx_flash.png",   Color.white, 2.2f);
        Make("Fx_Glow",    shAdd, "fx_glow.png",    Color.white, 1.9f);
        Make("Fx_Smoke",   shAlp, "fx_smoke.png",   new Color(0.85f, 0.84f, 0.82f, 0.65f));
        Make("Fx_Reticle", shAdd, "fx_reticle.png", Color.white, 1.65f);
        Make("Fx_Bullet",  shUnl, null,             new Color(1.00f, 0.88f, 0.42f, 1f));
        Make("Fx_SelRing", shAdd, null,             new Color(0.96f, 0.74f, 0.28f, 0.85f), 1.4f);
        Make("Fx_BarBg",   shUnl, null,             new Color(0.08f, 0.11f, 0.15f, 1f));
        Make("Fx_BarCell", shUnl, null,             Color.white);
        return list;
    }

    private static Dictionary<string, Material> BuildMissileMaterials()
    {
        Material MakePbr(string name, string albFile, string nrmFile, float met, float sm)
        {
            var path = $"{OutPrefabDir}/{name}.mat";
            AssetDatabase.DeleteAsset(path);
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{NimitzMissileTexDir}/{albFile}"));
            m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{NimitzMissileTexDir}/{nrmFile}"));
            m.EnableKeyword("_NORMALMAP");
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Metallic", met);
            m.SetFloat("_Smoothness", sm);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }
        return new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase)
        {
            ["Rocket"] = MakePbr("Neptune_Rocket", "Rocket_BaseColor.png", "Rocket_Normal.png", 0.24f, 0.44f),
            ["Booster.001"] = MakePbr("Neptune_Booster", "Booster_001_BaseColor.png", "Booster_001_Normal.png", 0.28f, 0.42f),
        };
    }

    private static Material BuildTexLit(string name, string albedoFile, Color color, float metallic, float smooth, Color? nightFloor = null)
    {
        var path = $"{OutPrefabDir}/{name}.mat";
        AssetDatabase.DeleteAsset(path);
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{NimitzTexDir}/{albedoFile}");
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Smoothness", smooth);
        if (nightFloor.HasValue && tex != null)
        {
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.SetTexture("_EmissionMap", tex);
            m.SetColor("_EmissionColor", nightFloor.Value);
            m.EnableKeyword("_EMISSION");
        }
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    private static Material BuildSimpleLitMat(string name, Color color, float metallic, float smooth)
    {
        var path = $"{OutPrefabDir}/{name}.mat";
        AssetDatabase.DeleteAsset(path);
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Smoothness", smooth);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    private static Material BuildCustomUnlit(string name, Color color)
    {
        var path = $"{OutPrefabDir}/{name}.mat";
        AssetDatabase.DeleteAsset(path);
        var sh = Shader.Find("AC/FxUnlit") ?? Shader.Find("Universal Render Pipeline/Unlit");
        var m = new Material(sh) { name = name };
        m.SetColor("_Color", color);
        m.SetColor("_BaseColor", color);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    private static Material BuildDroneMat()
    {
        var path = $"{OutPrefabDir}/DroneBundleMat.mat";
        AssetDatabase.DeleteAsset(path);
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "DroneBundleMat" };
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{V2Dir}/drone_albedo.png"));
        m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{V2Dir}/drone_normal.png"));
        m.EnableKeyword("_NORMALMAP");
        m.SetTexture("_OcclusionMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{V2Dir}/drone_ao.png"));
        m.EnableKeyword("_OCCLUSIONMAP");
        m.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{V2Dir}/drone_emission.png"));
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        m.SetColor("_EmissionColor", new Color(0.22f, 0.90f, 1.0f) * 2.2f);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_BaseColor", new Color(1.18f, 1.15f, 1.08f));
        m.SetFloat("_Metallic", 0.14f);
        m.SetFloat("_Smoothness", 0.22f);
        m.SetFloat("_OcclusionStrength", 0.42f);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    private static GameObject BuildCarrierPrefab(Dictionary<string, Material> mats)
    {
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{NimitzDir}/nimitz_carrier.fbx");
        if (fbx == null) throw new Exception("Missing nimitz_carrier.fbx");

        var root = new GameObject("CarrierRoot");
        var mesh = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
        PrefabUtility.UnpackPrefabInstance(mesh, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        mesh.name = "CarrierMesh";
        mesh.transform.SetParent(root.transform, false);
        ApplyCarrierMaterialsByName(mesh, mats);

        var b = GetWorldBounds(root);
        mesh.transform.localPosition -= new Vector3(b.center.x, b.min.y, b.center.z);
        b = GetWorldBounds(root);

        var srcPads = new List<Transform>();
        var srcVls = new List<Transform>();
        var srcLights = new List<Transform>();
        Transform srcMast = null;
        foreach (var t in mesh.GetComponentsInChildren<Transform>(true))
        {
            if (t.name.StartsWith("Pad_")) srcPads.Add(t);
            else if (t.name.StartsWith("VlsMuzzle_")) srcVls.Add(t);
            else if (t.name.StartsWith("Light_")) srcLights.Add(t);
            else if (t.name == "Mast_Tip") srcMast = t;
        }
        srcPads.Sort((a, b2) => string.CompareOrdinal(a.name, b2.name));
        srcVls.Sort((a, b2) => string.CompareOrdinal(a.name, b2.name));

        for (int i = 0; i < srcPads.Count; i++)
        {
            var anchor = new GameObject(srcPads[i].name);
            anchor.transform.SetParent(root.transform, false);
            anchor.transform.localPosition = srcPads[i].position;
        }
        for (int i = 0; i < srcVls.Count; i++)
        {
            var anchor = new GameObject(srcVls[i].name);
            anchor.transform.SetParent(root.transform, false);
            anchor.transform.localPosition = srcVls[i].position;
        }
        for (int i = 0; i < srcLights.Count; i++)
        {
            var anchor = new GameObject(srcLights[i].name);
            anchor.transform.SetParent(root.transform, false);
            anchor.transform.localPosition = srcLights[i].position;
        }
        if (srcMast != null)
        {
            var mast = new GameObject("Mast_Tip");
            mast.transform.SetParent(root.transform, false);
            mast.transform.localPosition = srcMast.position;
        }

        Debug.Log($"[ACBundle] Nimitz CarrierPrefab size={b.size} min={b.min} max={b.max} pads={srcPads.Count} vls={srcVls.Count}");
        var path = $"{OutPrefabDir}/CarrierPrefab.prefab";
        AssetDatabase.DeleteAsset(path);
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static GameObject BuildDronePrefab(Material droneMat)
    {
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{V2Dir}/drone_v2.fbx");
        var root = new GameObject("DroneRoot");
        var mesh = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
        PrefabUtility.UnpackPrefabInstance(mesh, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        mesh.name = "DroneMesh";
        mesh.transform.SetParent(root.transform, false);
        foreach (var mr in mesh.GetComponentsInChildren<MeshRenderer>(true))
        {
            var mf = mr.GetComponent<MeshFilter>();
            int sub = mf != null && mf.sharedMesh != null ? Math.Max(1, mf.sharedMesh.subMeshCount) : 1;
            var arr = new Material[sub];
            for (int i = 0; i < sub; i++) arr[i] = droneMat;
            mr.sharedMaterials = arr;
        }

        var dbRaw = GetWorldBounds(root);
        if (dbRaw.size.x < dbRaw.size.y && dbRaw.size.x < dbRaw.size.z)
            mesh.transform.localRotation = Quaternion.Euler(0f, 0f, -90f);
        else if (dbRaw.size.z < dbRaw.size.y)
            mesh.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

        var dbUp = GetWorldBounds(root);
        mesh.transform.localPosition -= new Vector3(dbUp.center.x, dbUp.min.y, dbUp.center.z);
        mesh.transform.localScale *= 0.80f;
        mesh.transform.localPosition *= 0.80f;

        var ledMat = BuildCustomUnlit("DroneNavLedMat", new Color(0.22f, 0.94f, 1.0f));
        var dbFinal = GetWorldBounds(root);
        float ly = dbFinal.center.y + dbFinal.extents.y * 0.48f;
        foreach (var lx in new[] { -0.048f, 0.048f })
        {
            var dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dot.name = "DroneNavLed";
            Object.DestroyImmediate(dot.GetComponent<Collider>());
            dot.transform.SetParent(root.transform, false);
            dot.transform.localPosition = new Vector3(lx, ly, -0.018f);
            dot.transform.localScale = new Vector3(0.022f, 0.016f, 0.032f);
            dot.GetComponent<MeshRenderer>().sharedMaterial = ledMat;
        }

        var path = $"{OutPrefabDir}/DronePrefab.prefab";
        AssetDatabase.DeleteAsset(path);
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static GameObject BuildMissilePrefab(Dictionary<string, Material> missileMats)
    {
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{NimitzDir}/neptune_missile.fbx");
        if (fbx == null) throw new Exception("Missing neptune_missile.fbx");
        var root = new GameObject("MissileRoot");
        var mesh = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
        PrefabUtility.UnpackPrefabInstance(mesh, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        mesh.name = "NeptuneMesh";
        mesh.transform.SetParent(root.transform, false);
        ApplyCarrierMaterialsByName(mesh, missileMats);
        var b = GetWorldBounds(root);
        Debug.Log($"[ACBundle] Neptune MissilePrefab size={b.size} min={b.min} max={b.max}");
        var path = $"{OutPrefabDir}/MissilePrefab.prefab";
        AssetDatabase.DeleteAsset(path);
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static void ApplyCarrierMaterialsByName(GameObject go, Dictionary<string, Material> map)
    {
        // Also fix ApplyCarrierMaterialsByName fallback for missile dictionary
        Material fallback = map.TryGetValue("lighter_gray", out var lg) ? lg : null;
        if (fallback == null) { foreach (var v in map.Values) { fallback = v; break; } }
        foreach (var mr in go.GetComponentsInChildren<MeshRenderer>(true))
        {
            var src = mr.sharedMaterials;
            var dst = new Material[src.Length];
            Material mk41Override = null;
            var gName = mr.gameObject.name;
            if (gName.StartsWith("Mk41_", StringComparison.OrdinalIgnoreCase))
            {
                if (gName.StartsWith("Mk41_Lid", StringComparison.OrdinalIgnoreCase))
                    map.TryGetValue("mk41_lid", out mk41Override);
                else if (gName.StartsWith("Mk41_Collar", StringComparison.OrdinalIgnoreCase)
                         || gName.Equals("Mk41_Floor", StringComparison.OrdinalIgnoreCase))
                    map.TryGetValue("mk41_inner", out mk41Override);
                else
                    map.TryGetValue("mk41_frame", out mk41Override);
            }
            for (int i = 0; i < src.Length; i++)
            {
                if (mk41Override != null) { dst[i] = mk41Override; continue; }
                var n = src[i] != null ? src[i].name : "";
                Material matched = null;
                if (map.TryGetValue(n, out var exact)) matched = exact;
                else
                {
                    foreach (var kv in map)
                        if (n.IndexOf(kv.Key, StringComparison.OrdinalIgnoreCase) >= 0) { matched = kv.Value; break; }
                }
                dst[i] = matched ?? fallback;
            }
            mr.sharedMaterials = dst;
        }
    }

    private static void MarkBundleAssets(GameObject carrierPrefab, GameObject dronePrefab, GameObject missilePrefab, GameObject expPrefab,
        Dictionary<string, Material> carrierMats, Dictionary<string, Material> missileMats, List<Material> fxMats, List<Material> expMats, List<string> expTexPaths)
    {
        var paths = new List<string>
        {
            AssetDatabase.GetAssetPath(carrierPrefab),
            AssetDatabase.GetAssetPath(dronePrefab),
            AssetDatabase.GetAssetPath(missilePrefab),
            AssetDatabase.GetAssetPath(expPrefab),
            $"{OutPrefabDir}/DroneBundleMat.mat",
            $"{OutPrefabDir}/DroneNavLedMat.mat",
            $"{NimitzTexDir}/Image_0_dark.png", $"{NimitzTexDir}/Image_1_lit.png", $"{NimitzTexDir}/Image_3_alpha.png",
            $"{NimitzTexDir}/Image_4_lit.png", $"{NimitzTexDir}/Image_6_lit.png", $"{NimitzTexDir}/Image_7.png", $"{NimitzTexDir}/Image_9.png",
            $"{NimitzMissileTexDir}/Rocket_BaseColor.png", $"{NimitzMissileTexDir}/Rocket_Normal.png",
            $"{NimitzMissileTexDir}/Booster_001_BaseColor.png", $"{NimitzMissileTexDir}/Booster_001_Normal.png",
            $"{NimitzFxDir}/fx_flash.png", $"{NimitzFxDir}/fx_glow.png", $"{NimitzFxDir}/fx_smoke.png", $"{NimitzFxDir}/fx_reticle.png",
            $"{V2Dir}/drone_albedo.png", $"{V2Dir}/drone_normal.png", $"{V2Dir}/drone_ao.png", $"{V2Dir}/drone_emission.png",
        };
        foreach (var p in expTexPaths) paths.Add(p);
        foreach (var m in carrierMats.Values) paths.Add(AssetDatabase.GetAssetPath(m));
        foreach (var m in missileMats.Values) paths.Add(AssetDatabase.GetAssetPath(m));
        foreach (var m in fxMats) paths.Add(AssetDatabase.GetAssetPath(m));
        foreach (var m in expMats) paths.Add(AssetDatabase.GetAssetPath(m));

        var keep = new HashSet<string>(paths, StringComparer.OrdinalIgnoreCase);
        foreach (var bn in AssetDatabase.GetAllAssetBundleNames())
        {
            foreach (var oldPath in AssetDatabase.GetAssetPathsFromAssetBundle(bn))
            {
                if (keep.Contains(oldPath)) continue;
                var ai = AssetImporter.GetAtPath(oldPath);
                if (ai != null && !string.IsNullOrEmpty(ai.assetBundleName))
                {
                    ai.assetBundleName = "";
                    ai.SaveAndReimport();
                }
            }
        }

        foreach (var p in paths)
        {
            var ai = AssetImporter.GetAtPath(p);
            if (ai == null) throw new Exception("No importer: " + p);
            if (!string.Equals(ai.assetBundleName, BundleName, StringComparison.OrdinalIgnoreCase))
            {
                ai.assetBundleName = BundleName;
                ai.SaveAndReimport();
            }
        }
        AssetDatabase.RemoveUnusedAssetBundleNames();
    }

    private static void RenderIcon(GameObject carrierPrefab, GameObject dronePrefab, Dictionary<string, Material> carrierMats, Material droneMat)
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SetupEnv(isNight: false);
        RenderSettings.ambientSkyColor = new Color(0.64f, 0.68f, 0.75f);
        RenderSettings.ambientEquatorColor = new Color(0.46f, 0.48f, 0.52f);
        var lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
        foreach (var l in lights)
        {
            if (l.shadows != LightShadows.None) { l.intensity = 2.15f; l.transform.rotation = Quaternion.Euler(42f, -20f, 0f); }
            else { l.intensity = 0.95f; l.transform.rotation = Quaternion.Euler(30f, 155f, 0f); }
        }
        var carrier = SpawnCarrier(carrierPrefab, dronePrefab, carrierMats, droneMat, Quaternion.Euler(0f, -24f, 0f));
        var cam = new GameObject("IconCam").AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
        cam.orthographic = true; cam.nearClipPlane = 0.1f; cam.farClipPlane = 100f; cam.allowHDR = false;
        cam.transform.rotation = Quaternion.Euler(34f, 0f, 0f);
        var b = GetWorldBounds(carrier);
        cam.transform.position = b.center - cam.transform.forward * 24f;
        var ext = Vector2.zero;
        for (int i = 0; i < 8; i++)
        {
            var c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
            var lp = cam.transform.InverseTransformPoint(c);
            ext.x = Mathf.Max(ext.x, Mathf.Abs(lp.x)); ext.y = Mathf.Max(ext.y, Mathf.Abs(lp.y));
        }
        cam.orthographicSize = Mathf.Max(ext.x, ext.y) * 1.00f;
        SaveCamPng(cam, 1024, 1024, IconSrcPath);
    }

    private static void RenderMissileIcon(GameObject missilePrefab)
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SetupEnv(isNight: false);
        RenderSettings.ambientSkyColor = new Color(0.68f, 0.72f, 0.78f);
        RenderSettings.ambientEquatorColor = new Color(0.48f, 0.50f, 0.54f);
        var m = Object.Instantiate(missilePrefab);
        m.transform.position = Vector3.zero;
        m.transform.rotation = Quaternion.Euler(-28f, -38f, 24f);
        var cam = new GameObject("MissileIconCam").AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
        cam.orthographic = true; cam.nearClipPlane = 0.05f; cam.farClipPlane = 50f; cam.allowHDR = false;
        cam.transform.rotation = Quaternion.Euler(22f, 0f, 0f);
        var b = GetWorldBounds(m);
        cam.transform.position = b.center - cam.transform.forward * 6f;
        var ext = Vector2.zero;
        for (int i = 0; i < 8; i++)
        {
            var c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
            var lp = cam.transform.InverseTransformPoint(c);
            ext.x = Mathf.Max(ext.x, Mathf.Abs(lp.x)); ext.y = Mathf.Max(ext.y, Mathf.Abs(lp.y));
        }
        cam.orthographicSize = Mathf.Max(ext.x, ext.y) * 1.08f;
        SaveCamPng(cam, 512, 512, MissileIconSrcPath);
    }

    private static void RenderReviewShots(GameObject carrierPrefab, GameObject dronePrefab, Dictionary<string, Material> carrierMats, Material droneMat)
    {
        Directory.CreateDirectory(ReviewDir);
        RenderShot(carrierPrefab, dronePrefab, carrierMats, droneMat, false, new Vector3(-2.6f, 4.9f, -5.9f), new Vector3(0.0f, 0.45f, 0.0f), Path.Combine(ReviewDir, "nimitz_day.png"));
        RenderShot(carrierPrefab, dronePrefab, carrierMats, droneMat, true, new Vector3(-2.6f, 4.9f, -5.9f), new Vector3(0.0f, 0.45f, 0.0f), Path.Combine(ReviewDir, "nimitz_night.png"));
        RenderShot(carrierPrefab, dronePrefab, carrierMats, droneMat, false, new Vector3(-1.35f, 2.05f, -2.95f), new Vector3(-0.75f, 0.65f, 0.35f), Path.Combine(ReviewDir, "nimitz_closeup.png"));
    }

    private static void RenderShot(GameObject carrierPrefab, GameObject dronePrefab, Dictionary<string, Material> carrierMats, Material droneMat,
        bool isNight, Vector3 camPos, Vector3 lookAt, string outPath)
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SetupEnv(isNight);
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.transform.localScale = new Vector3(3f, 1f, 3f);
        var gMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        gMat.SetColor("_BaseColor", isNight ? new Color(0.08f, 0.086f, 0.098f) : new Color(0.28f, 0.30f, 0.28f));
        gMat.SetFloat("_Smoothness", isNight ? 0.50f : 0.14f);
        ground.GetComponent<MeshRenderer>().sharedMaterial = gMat;

        var carrier = SpawnCarrier(carrierPrefab, dronePrefab, carrierMats, droneMat, Quaternion.identity, addNightSpots: isNight);

        var cam = new GameObject("ReviewCam").AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = isNight ? new Color(0.035f, 0.042f, 0.055f) : new Color(0.45f, 0.50f, 0.56f);
        cam.fieldOfView = 38f;
        cam.transform.position = camPos;
        cam.transform.LookAt(lookAt);
        SaveCamPng(cam, 1280, 720, outPath);
        Debug.Log($"[ACBundle] Shot -> {outPath}");
    }

    private static void SetupEnv(bool isNight)
    {
        var dayCube = AssetDatabase.LoadAssetAtPath<Cubemap>($"{V2Dir}/DaySkyCube.asset");
        if (dayCube != null && !isNight)
        {
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = dayCube;
            RenderSettings.reflectionIntensity = 1.0f;
        }
        else RenderSettings.reflectionIntensity = 0.25f;

        RenderSettings.ambientMode = AmbientMode.Trilight;
        if (isNight)
        {
            // 贴近生存日志黑夜真实氛围：冷蓝月光环境 + 暗湿沥青 + 航母自身暖金窗光/微米轮廓LED/VLS微红光
            RenderSettings.ambientSkyColor = new Color(0.11f, 0.14f, 0.20f);
            RenderSettings.ambientEquatorColor = new Color(0.07f, 0.085f, 0.115f);
            RenderSettings.ambientGroundColor = new Color(0.035f, 0.040f, 0.050f);
        }
        else
        {
            RenderSettings.ambientSkyColor = new Color(0.70f, 0.74f, 0.80f);
            RenderSettings.ambientEquatorColor = new Color(0.52f, 0.54f, 0.58f);
            RenderSettings.ambientGroundColor = new Color(0.30f, 0.30f, 0.32f);
        }
        RenderSettings.fog = false;

        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = isNight ? 0.26f : 2.05f;
        sun.color = isNight ? new Color(0.56f, 0.68f, 0.90f) : new Color(1f, 0.97f, 0.92f);
        sun.shadows = LightShadows.Soft;
        sun.transform.rotation = Quaternion.Euler(46f, -32f, 0f);

        if (!isNight)
        {
            var fill = new GameObject("Fill").AddComponent<Light>();
            fill.type = LightType.Directional; fill.intensity = 0.78f;
            fill.color = new Color(0.76f, 0.85f, 1f); fill.shadows = LightShadows.None;
            fill.transform.rotation = Quaternion.Euler(28f, 140f, 0f);
        }
    }

    private static GameObject SpawnCarrier(GameObject carrierPrefab, GameObject dronePrefab, Dictionary<string, Material> carrierMats, Material droneMat, Quaternion rot, bool addNightSpots = false)
    {
        var carrier = Object.Instantiate(carrierPrefab);
        carrier.transform.position = Vector3.zero;
        carrier.transform.rotation = rot;
        Transform spotFwd = null, spotFwdT = null, spotAft = null, spotAftT = null;
        foreach (var t in carrier.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "Light_DeckSpotFwd") spotFwd = t;
            else if (t.name == "Light_DeckSpotFwd_Target") spotFwdT = t;
            else if (t.name == "Light_DeckSpotAft") spotAft = t;
            else if (t.name == "Light_DeckSpotAft_Target") spotAftT = t;
            if (!t.name.StartsWith("Pad_")) continue;
            var d = Object.Instantiate(dronePrefab);
            d.transform.position = t.position;
            d.transform.rotation = rot * Quaternion.Euler(0f, -90f, 0f);
            foreach (var mr in d.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (mr.gameObject.name.StartsWith("DroneNavLed")) continue;
                var mf = mr.GetComponent<MeshFilter>();
                int sub = mf != null && mf.sharedMesh != null ? Math.Max(1, mf.sharedMesh.subMeshCount) : 1;
                var arr = new Material[sub];
                for (int i = 0; i < sub; i++) arr[i] = droneMat;
                mr.sharedMaterials = arr;
            }
        }
        if (addNightSpots)
        {
            if (spotFwd != null && spotFwdT != null)
            {
                spotFwd.LookAt(spotFwdT.position);
                var l = spotFwd.gameObject.AddComponent<Light>();
                l.type = LightType.Spot; l.color = new Color(1.0f, 0.96f, 0.90f);
                l.spotAngle = 92f; l.innerSpotAngle = 46f; l.range = 6.8f; l.intensity = 3.8f; l.shadows = LightShadows.Soft;
            }
            if (spotAft != null && spotAftT != null)
            {
                spotAft.LookAt(spotAftT.position);
                var l = spotAft.gameObject.AddComponent<Light>();
                l.type = LightType.Spot; l.color = new Color(1.0f, 0.92f, 0.80f);
                l.spotAngle = 86f; l.innerSpotAngle = 42f; l.range = 5.6f; l.intensity = 3.0f; l.shadows = LightShadows.Soft;
            }
        }
        return carrier;
    }

    private static void SaveCamPng(Camera cam, int w, int h, string outPath)
    {
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
        rt.Create(); cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply(); RenderTexture.active = null;
        Directory.CreateDirectory(Path.GetDirectoryName(outPath));
        File.WriteAllBytes(outPath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex); cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt);
    }

    private static Bounds GetWorldBounds(GameObject root)
    {
        var rs = root.GetComponentsInChildren<MeshRenderer>(true);
        var b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }
}
