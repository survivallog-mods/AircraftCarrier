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
    private const string SrcDir = "Assets/CarrierV2";
    private const string OutPrefabDir = "Assets/CarrierBundle";
    private const string PipelinePath = "Assets/EGUrpAsset.asset";
    private const string BundleName = "aircraftcarrier_assets";
    private const string BundleOutDir = "BundleOutput";
    private const string IconSrcPath = @"E:\Game\Mod\survivallog-mods\AircraftCarrier\work\v2\icon_src.png";
    private const string ReviewDir = @"E:\Game\Mod\survivallog-mods\AircraftCarrier\work\v2\review";

    private static void EnsureUrp()
    {
        var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
        if (pipeline == null) throw new Exception("Missing EGUrpAsset.asset at " + PipelinePath);
        GraphicsSettings.defaultRenderPipeline = pipeline;
        QualitySettings.renderPipeline = pipeline;
    }

    public static void BuildAll()
    {
        ShaderUtil.allowAsyncCompilation = false;
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        EnsureUrp();

        ConfigureTexturesForBundle();
        ConfigureModelsForBundle();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        if (!AssetDatabase.IsValidFolder(OutPrefabDir))
            AssetDatabase.CreateFolder("Assets", "CarrierBundle");

        // Match exact runtime low-metallic parameters so preview == in-game!
        var carrierMat = BuildRuntimeLikeMat("CarrierBundleMat", "carrier", 0.16f, 0.44f, new Color(1.06f, 1.08f, 1.12f), 0.38f, false);
        var droneMat = BuildRuntimeLikeMat("DroneBundleMat", "drone", 0.18f, 0.48f, new Color(1.16f, 1.20f, 1.26f), 0.35f, true);
        var missileMat = BuildSimpleLitMat("MissileBundleMat", new Color(0.56f, 0.59f, 0.63f), 0.50f, 0.48f);
        var missileTipMat = BuildSimpleLitMat("MissileTipMat", new Color(0.84f, 0.20f, 0.16f), 0.20f, 0.55f);

        var carrierPrefab = BuildCarrierPrefab(carrierMat);
        var dronePrefab = BuildDronePrefab(droneMat);
        var missilePrefab = BuildMissilePrefab(missileMat, missileTipMat);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        MarkBundleAssets(carrierPrefab, dronePrefab, missilePrefab);

        var outFull = Path.GetFullPath(BundleOutDir);
        Directory.CreateDirectory(outFull);
        var manifest = BuildPipeline.BuildAssetBundles(
            outFull,
            BuildAssetBundleOptions.ChunkBasedCompression,
            BuildTarget.StandaloneWindows64);
        if (manifest == null) throw new Exception("BuildAssetBundles returned null");

        var bundlePath = Path.Combine(outFull, BundleName);
        if (!File.Exists(bundlePath)) throw new Exception("Bundle missing: " + bundlePath);
        var sizeMb = new FileInfo(bundlePath).Length / (1024.0 * 1024.0);
        Debug.Log($"[ACBundle] Built {bundlePath} size={sizeMb:F2} MB");

        RenderIcon(carrierPrefab, dronePrefab, carrierMat, droneMat);
        RenderDayNightReview(carrierPrefab, dronePrefab, carrierMat, droneMat);
    }

    private static void ConfigureTexturesForBundle()
    {
        // NO crunch compression anywhere -> razor-sharp steel plating & deck markings!
        var specs = new[]
        {
            ("carrier_albedo.png", 4096, false, true),
            ("carrier_normal.png", 2048, true, false),
            ("carrier_ao.png", 1024, false, true),
            ("drone_albedo.png", 1024, false, true),
            ("drone_normal.png", 1024, true, false),
            ("drone_ao.png", 512, false, true),
            ("drone_emission.png", 1024, false, true),
        };
        foreach (var (file, maxSize, isNormal, srgb) in specs)
        {
            var path = $"{SrcDir}/{file}";
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) throw new Exception("Missing texture importer: " + path);
            ti.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = srgb;
            ti.maxTextureSize = maxSize;
            ti.textureCompression = TextureImporterCompression.Compressed;
            ti.crunchedCompression = false;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.mipmapEnabled = true;
            ti.anisoLevel = 8;
            ti.SaveAndReimport();
        }
    }

    private static void ConfigureModelsForBundle()
    {
        foreach (var file in new[] { "carrier_v3_9x3.fbx", "drone_v2.fbx" })
        {
            var path = $"{SrcDir}/{file}";
            var mi = AssetImporter.GetAtPath(path) as ModelImporter;
            if (mi == null) throw new Exception("Missing model importer: " + path);
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.CalculateMikk;
            mi.meshCompression = ModelImporterMeshCompression.High;
            mi.isReadable = false;
            mi.SaveAndReimport();
        }
    }

    private static Material BuildRuntimeLikeMat(string name, string prefix, float metallic, float smooth,
        Color baseColor, float aoStrength, bool withEmission)
    {
        var path = $"{OutPrefabDir}/{name}.mat";
        AssetDatabase.DeleteAsset(path);
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        m.SetTexture("_BaseMap", LoadTex($"{prefix}_albedo.png"));
        m.SetTexture("_BumpMap", LoadTex($"{prefix}_normal.png"));
        m.EnableKeyword("_NORMALMAP");
        m.SetTexture("_OcclusionMap", LoadTex($"{prefix}_ao.png"));
        m.EnableKeyword("_OCCLUSIONMAP");
        m.SetColor("_BaseColor", baseColor);
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_BumpScale", 1.0f);
        m.SetFloat("_OcclusionStrength", aoStrength);
        if (withEmission)
        {
            m.SetTexture("_EmissionMap", LoadTex($"{prefix}_emission.png"));
            m.SetColor("_EmissionColor", new Color(0.25f, 0.92f, 1.0f) * 1.4f);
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

    private static GameObject BuildCarrierPrefab(Material carrierMat)
    {
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{SrcDir}/carrier_v3_9x3.fbx");
        if (fbx == null) throw new Exception("Missing carrier_v3_9x3.fbx");

        var root = new GameObject("CarrierRoot");
        var mesh = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
        PrefabUtility.UnpackPrefabInstance(mesh, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        mesh.name = "CarrierMesh";
        mesh.transform.SetParent(root.transform, false);
        ApplyMaterial(mesh, carrierMat);

        var b = GetWorldBounds(root);
        if (b.size.z > b.size.y)
        {
            mesh.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            b = GetWorldBounds(root);
        }
        mesh.transform.localPosition -= new Vector3(0f, b.min.y, 0f);

        var srcPads = new List<Transform>();
        Transform srcMast = null;
        foreach (var t in mesh.GetComponentsInChildren<Transform>(true))
        {
            if (t.name.StartsWith("Pad_")) srcPads.Add(t);
            else if (t.name == "Mast_Tip") srcMast = t;
        }
        srcPads.Sort((a, b2) => string.CompareOrdinal(a.name, b2.name));

        if (srcMast != null && srcMast.position.z < 0f)
        {
            mesh.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * mesh.transform.localRotation;
            var p = mesh.transform.localPosition;
            mesh.transform.localPosition = new Vector3(-p.x, p.y, -p.z);
        }

        b = GetWorldBounds(root);
        mesh.transform.localPosition -= new Vector3(b.center.x, b.min.y, b.center.z);
        b = GetWorldBounds(root);

        float deckY = 0.8419f;
        for (int i = 0; i < srcPads.Count; i++)
        {
            var anchor = new GameObject(srcPads[i].name);
            anchor.transform.SetParent(root.transform, false);
            anchor.transform.localPosition = srcPads[i].position;
            deckY = anchor.transform.localPosition.y;
            Debug.Log($"[ACBundle] Carrier {anchor.name} localPos={anchor.transform.localPosition}");
        }

        Vector3 mastLocal = srcMast != null ? srcMast.position : new Vector3(1.90f, 1.94f, 0.54f);
        var mastAnchor = new GameObject("Mast_Tip");
        mastAnchor.transform.SetParent(root.transform, false);
        mastAnchor.transform.localPosition = mastLocal;

        // 4 VLS vertical launch cells ahead of island on front deck
        float vlsBaseX = mastLocal.x + 0.05f;
        float vlsBaseZ = -0.18f;
        var vlsOffsets = new[]
        {
            new Vector3(-0.14f, 0.04f, -0.14f),
            new Vector3(+0.14f, 0.04f, -0.14f),
            new Vector3(-0.14f, 0.04f, +0.14f),
            new Vector3(+0.14f, 0.04f, +0.14f),
        };
        for (int i = 0; i < vlsOffsets.Length; i++)
        {
            var m = new GameObject($"VlsMuzzle_{i + 1:00}");
            m.transform.SetParent(root.transform, false);
            m.transform.localPosition = new Vector3(vlsBaseX, deckY, vlsBaseZ) + vlsOffsets[i];
        }

        Debug.Log($"[ACBundle] CarrierPrefab bounds center={b.center} size={b.size} min={b.min} max={b.max} pads={srcPads.Count} mast={mastLocal}");

        var path = $"{OutPrefabDir}/CarrierPrefab.prefab";
        AssetDatabase.DeleteAsset(path);
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static GameObject BuildDronePrefab(Material droneMat)
    {
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{SrcDir}/drone_v2.fbx");
        if (fbx == null) throw new Exception("Missing drone_v2.fbx");

        var root = new GameObject("DroneRoot");
        var mesh = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
        PrefabUtility.UnpackPrefabInstance(mesh, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        mesh.name = "DroneMesh";
        mesh.transform.SetParent(root.transform, false);
        ApplyMaterial(mesh, droneMat);

        var dbRaw = GetWorldBounds(root);
        if (dbRaw.size.x < dbRaw.size.y && dbRaw.size.x < dbRaw.size.z)
            mesh.transform.localRotation = Quaternion.Euler(0f, 0f, -90f);
        else if (dbRaw.size.z < dbRaw.size.y)
            mesh.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

        var dbUp = GetWorldBounds(root);
        mesh.transform.localPosition -= new Vector3(dbUp.center.x, dbUp.min.y, dbUp.center.z);
        mesh.transform.localScale *= 0.94f;
        mesh.transform.localPosition *= 0.94f;

        var path = $"{OutPrefabDir}/DronePrefab.prefab";
        AssetDatabase.DeleteAsset(path);
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static GameObject BuildMissilePrefab(Material bodyMat, Material tipMat)
    {
        var root = new GameObject("MissileRoot");
        var body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        body.name = "Body";
        Object.DestroyImmediate(body.GetComponent<Collider>());
        body.transform.SetParent(root.transform, false);
        body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        body.transform.localScale = new Vector3(0.08f, 0.22f, 0.08f);
        body.GetComponent<MeshRenderer>().sharedMaterial = bodyMat;

        var nose = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        nose.name = "Nose";
        Object.DestroyImmediate(nose.GetComponent<Collider>());
        nose.transform.SetParent(root.transform, false);
        nose.transform.localPosition = new Vector3(0f, 0f, 0.23f);
        nose.transform.localScale = new Vector3(0.08f, 0.08f, 0.14f);
        nose.GetComponent<MeshRenderer>().sharedMaterial = tipMat;

        for (int i = 0; i < 4; i++)
        {
            var fin = GameObject.CreatePrimitive(PrimitiveType.Cube);
            fin.name = $"Fin_{i}";
            Object.DestroyImmediate(fin.GetComponent<Collider>());
            fin.transform.SetParent(root.transform, false);
            var ang = i * 90f;
            fin.transform.localRotation = Quaternion.Euler(0f, 0f, ang);
            fin.transform.localPosition = Quaternion.Euler(0f, 0f, ang) * new Vector3(0f, 0.075f, -0.17f);
            fin.transform.localScale = new Vector3(0.015f, 0.085f, 0.09f);
            fin.GetComponent<MeshRenderer>().sharedMaterial = tipMat;
        }

        var exhaust = new GameObject("Exhaust");
        exhaust.transform.SetParent(root.transform, false);
        exhaust.transform.localPosition = new Vector3(0f, 0f, -0.25f);

        var path = $"{OutPrefabDir}/MissilePrefab.prefab";
        AssetDatabase.DeleteAsset(path);
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static void MarkBundleAssets(GameObject carrierPrefab, GameObject dronePrefab, GameObject missilePrefab)
    {
        var paths = new List<string>
        {
            AssetDatabase.GetAssetPath(carrierPrefab),
            AssetDatabase.GetAssetPath(dronePrefab),
            AssetDatabase.GetAssetPath(missilePrefab),
            $"{OutPrefabDir}/CarrierBundleMat.mat",
            $"{OutPrefabDir}/DroneBundleMat.mat",
            $"{OutPrefabDir}/MissileBundleMat.mat",
            $"{OutPrefabDir}/MissileTipMat.mat",
        };
        foreach (var f in new[]
        {
            "carrier_albedo.png", "carrier_normal.png", "carrier_ao.png",
            "drone_albedo.png", "drone_normal.png", "drone_ao.png", "drone_emission.png"
        })
            paths.Add($"{SrcDir}/{f}");

        foreach (var p in paths)
        {
            var ai = AssetImporter.GetAtPath(p);
            if (ai == null) throw new Exception("No importer for bundle asset: " + p);
            ai.assetBundleName = BundleName;
            ai.SaveAndReimport();
        }
    }

    private static void RenderIcon(GameObject carrierPrefab, GameObject dronePrefab, Material carrierMat, Material droneMat)
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SetupEnv(isNight: false);
        var carrier = SpawnCarrierWithDrones(carrierPrefab, dronePrefab, carrierMat, droneMat, Quaternion.Euler(0f, -24f, 0f), false);

        var cam = new GameObject("IconCam").AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
        cam.orthographic = true;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 100f;
        cam.allowHDR = false;
        cam.transform.rotation = Quaternion.Euler(34f, 0f, 0f);

        var b = GetWorldBounds(carrier);
        b.Encapsulate(b.max + Vector3.up * 0.45f);
        cam.transform.position = b.center - cam.transform.forward * 24f;
        var ext = Vector2.zero;
        for (int i = 0; i < 8; i++)
        {
            var c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
            var lp = cam.transform.InverseTransformPoint(c);
            ext.x = Mathf.Max(ext.x, Mathf.Abs(lp.x));
            ext.y = Mathf.Max(ext.y, Mathf.Abs(lp.y));
        }
        cam.orthographicSize = Mathf.Max(ext.x, ext.y) * 1.06f;
        SaveCamPng(cam, 1024, 1024, IconSrcPath);
        Debug.Log($"[ACBundle] Icon source rendered -> {IconSrcPath}");
    }

    private static void RenderDayNightReview(GameObject carrierPrefab, GameObject dronePrefab, Material carrierMat, Material droneMat)
    {
        Directory.CreateDirectory(ReviewDir);
        RenderSingleShot(carrierPrefab, dronePrefab, carrierMat, droneMat, false, Path.Combine(ReviewDir, "v3_9x3_day.png"));
        RenderSingleShot(carrierPrefab, dronePrefab, carrierMat, droneMat, true, Path.Combine(ReviewDir, "v3_9x3_night.png"));
    }

    private static void RenderSingleShot(GameObject carrierPrefab, GameObject dronePrefab, Material carrierMat, Material droneMat, bool isNight, string outPath)
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SetupEnv(isNight);
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.transform.localScale = new Vector3(3f, 1f, 3f);
        var gMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        gMat.SetColor("_BaseColor", isNight ? new Color(0.11f, 0.12f, 0.14f) : new Color(0.32f, 0.34f, 0.31f));
        gMat.SetFloat("_Smoothness", 0.12f);
        ground.GetComponent<MeshRenderer>().sharedMaterial = gMat;

        SpawnCarrierWithDrones(carrierPrefab, dronePrefab, carrierMat, droneMat, Quaternion.identity, true);

        var cam = new GameObject("ReviewCam").AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = isNight ? new Color(0.05f, 0.06f, 0.09f) : new Color(0.45f, 0.50f, 0.56f);
        cam.fieldOfView = 38f;
        cam.transform.position = new Vector3(-2.6f, 5.2f, -6.4f);
        cam.transform.LookAt(new Vector3(0.0f, 0.72f, 0.0f));
        SaveCamPng(cam, 1280, 720, outPath);
        Debug.Log($"[ACBundle] Review shot -> {outPath}");
    }

    private static void SetupEnv(bool isNight)
    {
        var dayCube = AssetDatabase.LoadAssetAtPath<Cubemap>($"{SrcDir}/DaySkyCube.asset");
        if (dayCube != null && !isNight)
        {
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = dayCube;
            RenderSettings.reflectionIntensity = 1.0f;
        }
        else RenderSettings.reflectionIntensity = 0f;

        RenderSettings.ambientMode = AmbientMode.Trilight;
        if (isNight)
        {
            RenderSettings.ambientSkyColor = new Color(0.14f, 0.18f, 0.28f);
            RenderSettings.ambientEquatorColor = new Color(0.10f, 0.12f, 0.16f);
            RenderSettings.ambientGroundColor = new Color(0.06f, 0.06f, 0.08f);
        }
        else
        {
            RenderSettings.ambientSkyColor = new Color(0.68f, 0.72f, 0.78f);
            RenderSettings.ambientEquatorColor = new Color(0.50f, 0.52f, 0.55f);
            RenderSettings.ambientGroundColor = new Color(0.28f, 0.28f, 0.30f);
        }
        RenderSettings.fog = false;

        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = isNight ? 0.32f : 1.95f;
        sun.color = isNight ? new Color(0.58f, 0.70f, 0.96f) : new Color(1f, 0.97f, 0.92f);
        sun.shadows = LightShadows.None;
        sun.transform.rotation = Quaternion.Euler(46f, -32f, 0f);

        if (!isNight)
        {
            var fill = new GameObject("Fill").AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.intensity = 0.72f;
            fill.color = new Color(0.76f, 0.85f, 1f);
            fill.shadows = LightShadows.None;
            fill.transform.rotation = Quaternion.Euler(28f, 140f, 0f);
        }
    }

    private static GameObject SpawnCarrierWithDrones(GameObject carrierPrefab, GameObject dronePrefab,
        Material carrierMat, Material droneMat, Quaternion rot, bool withDeckLights)
    {
        var carrier = Object.Instantiate(carrierPrefab);
        carrier.transform.position = Vector3.zero;
        carrier.transform.rotation = rot;
        ApplyMaterial(carrier, carrierMat);

        foreach (var t in carrier.GetComponentsInChildren<Transform>(true))
        {
            if (!t.name.StartsWith("Pad_")) continue;
            var d = Object.Instantiate(dronePrefab);
            d.transform.position = t.position;
            d.transform.rotation = rot * Quaternion.Euler(0f, -90f, 0f);
            ApplyMaterial(d, droneMat);
        }

        if (withDeckLights)
        {
            var rig = new[]
            {
                (new Vector3(-1.45f, 2.05f, 0.85f), new Vector3(-1.45f, 0.85f, -0.05f)),
                (new Vector3(0.0f, 2.05f, 0.85f), new Vector3(-0.05f, 0.85f, -0.05f)),
                (new Vector3(1.55f, 2.15f, 0.48f), new Vector3(1.30f, 0.85f, -0.05f)),
            };
            foreach (var (pos, look) in rig)
            {
                var lgo = new GameObject("DeckSpot");
                lgo.transform.SetParent(carrier.transform, false);
                lgo.transform.localPosition = pos;
                lgo.transform.LookAt(carrier.transform.TransformPoint(look));
                var l = lgo.AddComponent<Light>();
                l.type = LightType.Spot;
                l.spotAngle = 116f;
                l.innerSpotAngle = 66f;
                l.range = 6.5f;
                l.intensity = 5.2f;
                l.color = new Color(0.90f, 0.95f, 1.0f);
                l.shadows = LightShadows.None;
            }
            var mast = carrier.transform.Find("Mast_Tip");
            if (mast != null)
            {
                var dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.DestroyImmediate(dot.GetComponent<Collider>());
                dot.transform.SetParent(mast, false);
                dot.transform.localPosition = new Vector3(0f, 0.03f, 0f);
                dot.transform.localScale = Vector3.one * 0.042f;
                var bm = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                bm.SetColor("_BaseColor", new Color(1.0f, 0.22f, 0.16f));
                dot.GetComponent<MeshRenderer>().sharedMaterial = bm;
            }
        }
        return carrier;
    }

    private static void SaveCamPng(Camera cam, int w, int h, string outPath)
    {
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
        rt.Create();
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        Directory.CreateDirectory(Path.GetDirectoryName(outPath));
        File.WriteAllBytes(outPath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        cam.targetTexture = null;
        rt.Release();
        Object.DestroyImmediate(rt);
    }

    private static Texture2D LoadTex(string name)
    {
        var t = AssetDatabase.LoadAssetAtPath<Texture2D>($"{SrcDir}/{name}");
        if (t == null) throw new Exception("Missing texture: " + name);
        return t;
    }

    private static void ApplyMaterial(GameObject go, Material mat)
    {
        foreach (var mr in go.GetComponentsInChildren<MeshRenderer>(true))
        {
            var mf = mr.GetComponent<MeshFilter>();
            int sub = mf != null && mf.sharedMesh != null ? Math.Max(1, mf.sharedMesh.subMeshCount) : 1;
            var arr = new Material[sub];
            for (int i = 0; i < sub; i++) arr[i] = mat;
            mr.sharedMaterials = arr;
        }
    }

    private static Bounds GetWorldBounds(GameObject root)
    {
        var rs = root.GetComponentsInChildren<MeshRenderer>(true);
        if (rs.Length == 0) return new Bounds(root.transform.position, Vector3.one);
        var b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }
}
