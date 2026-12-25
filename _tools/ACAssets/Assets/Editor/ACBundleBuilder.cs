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

    private static void EnsureUrp()
    {
        var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
        if (pipeline == null)
            throw new Exception("Missing EGUrpAsset.asset at " + PipelinePath);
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

        var carrierMat = BuildPlaceholderMat("CarrierBundleMat", "carrier", 0.78f, 0.94f, false);
        var droneMat = BuildPlaceholderMat("DroneBundleMat", "drone", 0.72f, 0.96f, true);
        var missileMat = BuildSimpleLitMat("MissileBundleMat", new Color(0.55f, 0.58f, 0.62f), 0.55f, 0.48f);
        var missileTipMat = BuildSimpleLitMat("MissileTipMat", new Color(0.78f, 0.20f, 0.16f), 0.20f, 0.55f);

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
        if (manifest == null)
            throw new Exception("BuildAssetBundles returned null");

        var bundlePath = Path.Combine(outFull, BundleName);
        if (!File.Exists(bundlePath))
            throw new Exception("Bundle missing: " + bundlePath);
        var sizeMb = new FileInfo(bundlePath).Length / (1024.0 * 1024.0);
        Debug.Log($"[ACBundle] Built {bundlePath} size={sizeMb:F2} MB");

        RenderIcon(carrierPrefab, dronePrefab, carrierMat, droneMat);
    }

    private static void ConfigureTexturesForBundle()
    {
        var specs = new[]
        {
            ("carrier_albedo.png", 2048, false, true, true),
            ("carrier_normal.png", 2048, true, false, false),
            ("carrier_metgloss.png", 2048, false, false, true),
            ("carrier_ao.png", 1024, false, false, true),
            ("drone_albedo.png", 1024, false, true, true),
            ("drone_normal.png", 1024, true, false, false),
            ("drone_metgloss.png", 1024, false, false, true),
            ("drone_ao.png", 512, false, false, true),
            ("drone_emission.png", 1024, false, true, true),
        };
        foreach (var (file, maxSize, isNormal, srgb, crunch) in specs)
        {
            var path = $"{SrcDir}/{file}";
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) throw new Exception("Missing texture importer: " + path);
            ti.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = srgb;
            ti.maxTextureSize = maxSize;
            ti.textureCompression = TextureImporterCompression.Compressed;
            ti.crunchedCompression = crunch;
            if (crunch) ti.compressionQuality = 85;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.mipmapEnabled = true;
            ti.SaveAndReimport();
        }
    }

    private static void ConfigureModelsForBundle()
    {
        foreach (var file in new[] { "carrier_v2.fbx", "drone_v2.fbx" })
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

    private static Material BuildPlaceholderMat(string name, string prefix, float metallic, float smooth, bool withEmission)
    {
        var path = $"{OutPrefabDir}/{name}.mat";
        AssetDatabase.DeleteAsset(path);
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        m.SetTexture("_BaseMap", LoadTex($"{prefix}_albedo.png"));
        m.SetTexture("_BumpMap", LoadTex($"{prefix}_normal.png"));
        m.EnableKeyword("_NORMALMAP");
        m.SetTexture("_MetallicGlossMap", LoadTex($"{prefix}_metgloss.png"));
        m.EnableKeyword("_METALLICSPECGLOSSMAP");
        m.SetTexture("_OcclusionMap", LoadTex($"{prefix}_ao.png"));
        m.EnableKeyword("_OCCLUSIONMAP");
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_BumpScale", 1.0f);
        m.SetFloat("_OcclusionStrength", 0.65f);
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
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{SrcDir}/carrier_v2.fbx");
        if (fbx == null) throw new Exception("Missing carrier_v2.fbx");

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

        // Bake 180° flip onto mesh so CarrierRoot stays identity with island on +Z far side!
        if (srcMast != null && srcMast.position.z < 0f)
        {
            mesh.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * mesh.transform.localRotation;
            var p = mesh.transform.localPosition;
            mesh.transform.localPosition = new Vector3(-p.x, p.y, -p.z);
        }

        b = GetWorldBounds(root);
        // Re-center X/Z and ground min.y == 0 cleanly
        mesh.transform.localPosition -= new Vector3(b.center.x, b.min.y, b.center.z);
        b = GetWorldBounds(root);

        // Create clean Y-up direct children anchors
        float deckY = 0.8419f;
        for (int i = 0; i < srcPads.Count; i++)
        {
            var anchor = new GameObject(srcPads[i].name);
            anchor.transform.SetParent(root.transform, false);
            anchor.transform.localPosition = srcPads[i].position;
            deckY = anchor.transform.localPosition.y;
            Debug.Log($"[ACBundle] Carrier {anchor.name} localPos={anchor.transform.localPosition}");
        }

        Vector3 mastLocal = srcMast != null ? srcMast.position : new Vector3(0.92f, 1.94f, 0.54f);
        var mastAnchor = new GameObject("Mast_Tip");
        mastAnchor.transform.SetParent(root.transform, false);
        mastAnchor.transform.localPosition = mastLocal;

        // 4 VLS vertical launch cells in front deck ahead of pads (toward +X bow, opposite island Z edge)
        float vlsBaseX = 0.86f;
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
            var m = new GameObject($"VlsMuzzle_{i + 1:02d}");
            m.transform.SetParent(root.transform, false);
            m.transform.localPosition = new Vector3(vlsBaseX, deckY, vlsBaseZ) + vlsOffsets[i];
        }

        Debug.Log($"[ACBundle] CarrierPrefab bounds center={b.center} size={b.size} min={b.min} max={b.max} mast={mastLocal}");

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
        // Bake 0.88f scale onto mesh so DroneRoot stays identity scale=1
        mesh.transform.localScale *= 0.88f;
        mesh.transform.localPosition *= 0.88f;

        var db = GetWorldBounds(root);
        Debug.Log($"[ACBundle] DronePrefab bounds center={db.center} size={db.size} min={db.min} max={db.max}");

        // Log rotor spin axis (in rotor local space, the thinnest axis of local mesh bounds is the motor shaft axis!)
        foreach (var ch in mesh.GetComponentsInChildren<Transform>(true))
        {
            if (!ch.name.StartsWith("Rotor_")) continue;
            var mf = ch.GetComponent<MeshFilter>();
            var ms = mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds.size : Vector3.zero;
            var worldUpInLocal = ch.InverseTransformDirection(Vector3.up);
            Debug.Log($"[ACBundle] {ch.name} meshSize={ms} worldUpInLocal={worldUpInLocal} localRot={ch.localEulerAngles}");
        }

        var path = $"{OutPrefabDir}/DronePrefab.prefab";
        AssetDatabase.DeleteAsset(path);
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static GameObject BuildMissilePrefab(Material bodyMat, Material tipMat)
    {
        var root = new GameObject("MissileRoot");
        // Body cylinder pointing along +Z (rotate X=90)
        var body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        body.name = "Body";
        Object.DestroyImmediate(body.GetComponent<Collider>());
        body.transform.SetParent(root.transform, false);
        body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        body.transform.localScale = new Vector3(0.08f, 0.22f, 0.08f);
        body.GetComponent<MeshRenderer>().sharedMaterial = bodyMat;

        // Nose cone approximated with tapered sphere cap
        var nose = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        nose.name = "Nose";
        Object.DestroyImmediate(nose.GetComponent<Collider>());
        nose.transform.SetParent(root.transform, false);
        nose.transform.localPosition = new Vector3(0f, 0f, 0.23f);
        nose.transform.localScale = new Vector3(0.08f, 0.08f, 0.14f);
        nose.GetComponent<MeshRenderer>().sharedMaterial = tipMat;

        // 4 rear fins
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
            "carrier_albedo.png", "carrier_normal.png", "carrier_metgloss.png", "carrier_ao.png",
            "drone_albedo.png", "drone_normal.png", "drone_metgloss.png", "drone_ao.png", "drone_emission.png"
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
        var dayCube = AssetDatabase.LoadAssetAtPath<Cubemap>($"{SrcDir}/DaySkyCube.asset");
        if (dayCube != null)
        {
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = dayCube;
            RenderSettings.reflectionIntensity = 1.25f;
        }
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.68f, 0.72f, 0.78f);
        RenderSettings.ambientEquatorColor = new Color(0.50f, 0.52f, 0.55f);
        RenderSettings.ambientGroundColor = new Color(0.28f, 0.28f, 0.30f);
        RenderSettings.fog = false;

        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 2.0f;
        sun.color = new Color(1f, 0.97f, 0.92f);
        sun.shadows = LightShadows.None;
        sun.transform.rotation = Quaternion.Euler(46f, -32f, 0f);

        var fill = new GameObject("Fill").AddComponent<Light>();
        fill.type = LightType.Directional;
        fill.intensity = 0.75f;
        fill.color = new Color(0.76f, 0.85f, 1f);
        fill.shadows = LightShadows.None;
        fill.transform.rotation = Quaternion.Euler(28f, 140f, 0f);

        var carrier = (GameObject)Object.Instantiate(carrierPrefab);
        carrier.transform.position = Vector3.zero;
        carrier.transform.rotation = Quaternion.Euler(0f, -24f, 0f);
        ApplyMaterial(carrier, carrierMat);

        foreach (var t in carrier.GetComponentsInChildren<Transform>(true))
        {
            if (!t.name.StartsWith("Pad_")) continue;
            var d = (GameObject)Object.Instantiate(dronePrefab);
            d.transform.position = t.position + (t.name == "Pad_05" ? Vector3.up * 0.28f : Vector3.zero);
            d.transform.rotation = Quaternion.Euler(0f, -114f, 0f);
            ApplyMaterial(d, droneMat);
        }

        var cam = new GameObject("IconCam").AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
        cam.orthographic = true;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 100f;
        cam.allowHDR = false;
        cam.transform.rotation = Quaternion.Euler(34f, 0f, 0f);

        var b = GetWorldBounds(carrier);
        b.Encapsulate(b.max + Vector3.up * 0.35f);
        cam.transform.position = b.center - cam.transform.forward * 20f;
        var ext = Vector2.zero;
        for (int i = 0; i < 8; i++)
        {
            var c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
            var lp = cam.transform.InverseTransformPoint(c);
            ext.x = Mathf.Max(ext.x, Mathf.Abs(lp.x));
            ext.y = Mathf.Max(ext.y, Mathf.Abs(lp.y));
        }
        cam.orthographicSize = Mathf.Max(ext.x, ext.y) * 1.06f;

        const int size = 1024;
        var rt = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
        rt.Create();
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        Directory.CreateDirectory(Path.GetDirectoryName(IconSrcPath));
        File.WriteAllBytes(IconSrcPath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        cam.targetTexture = null;
        rt.Release();
        Object.DestroyImmediate(rt);
        Debug.Log($"[ACBundle] Icon source rendered -> {IconSrcPath}");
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
