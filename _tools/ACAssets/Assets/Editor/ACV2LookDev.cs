using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class ACV2LookDev
{
    private const string RootDir = "Assets/CarrierV2";
    private const string OutDir = @"E:\Game\Mod\survivallog-mods\AircraftCarrier\work\v2\review";
    private const string PipelinePath = "Assets/EGUrpAsset.asset";
    private const string RendererPath = "Assets/EGUrpRenderer.asset";

    private static void EnsureUrp()
    {
        var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
        if (pipeline == null)
        {
            var rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(rendererData, RendererPath);
            pipeline = UniversalRenderPipelineAsset.Create(rendererData);
            AssetDatabase.CreateAsset(pipeline, PipelinePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[ACV2] created URP asset");
        }
        GraphicsSettings.defaultRenderPipeline = pipeline;
        QualitySettings.renderPipeline = pipeline;
        Debug.Log($"[ACV2] URP active: {pipeline.name}");
    }

    public static void Run()
    {
        ShaderUtil.allowAsyncCompilation = false;
        Directory.CreateDirectory(OutDir);
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        EnsureUrp();

        ConfigureTextures();
        ConfigureModels();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        var carrierMat = BuildUrpLitMat("CarrierV2Mat", "carrier", 0.78f, 0.94f);
        var droneMat = BuildUrpLitMat("DroneV2Mat", "drone", 0.72f, 0.96f, withEmission: true);

        var carrierPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{RootDir}/carrier_v2.fbx");
        var dronePrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{RootDir}/drone_v2.fbx");
        if (carrierPrefab == null || dronePrefab == null)
            throw new Exception($"Missing FBX: carrier={carrierPrefab != null}, drone={dronePrefab != null}");

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Build clean procedural outdoor sky/horizon/earth HDR-like Cubemap for authentic satin metal reflections!
        var dayCube = BuildSkyCubemap(isNight: false);
        var nightCube = BuildSkyCubemap(isNight: true);

        // Instantiate carrier inside a clean Y-up wrapper so Blender FBX's -90° X conversion is preserved!
        var carrierRoot = new GameObject("CarrierRoot");
        var carrier = (GameObject)PrefabUtility.InstantiatePrefab(carrierPrefab);
        carrier.name = "CarrierMesh";
        carrier.transform.SetParent(carrierRoot.transform, worldPositionStays: false);
        ApplyMaterial(carrier, carrierMat);

        var cBounds = GetWorldBounds(carrierRoot);
        if (cBounds.size.z > cBounds.size.y)
        {
            carrier.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            cBounds = GetWorldBounds(carrierRoot);
        }
        // Ground min.y == 0
        carrier.transform.localPosition -= new Vector3(0f, cBounds.min.y, 0f);

        // Find real Pad_01..Pad_06 anchor transforms exported from Blender!
        var pads = new List<Transform>();
        Transform mastTip = null;
        foreach (var t in carrier.GetComponentsInChildren<Transform>(true))
        {
            if (t.name.StartsWith("Pad_")) pads.Add(t);
            else if (t.name == "Mast_Tip") mastTip = t;
        }
        pads.Sort((a, b) => string.CompareOrdinal(a.name, b.name));

        // Ensure island (mastTip) sits on the FAR side (+Z) away from the 40° camera!
        if (mastTip != null && mastTip.position.z < 0f)
        {
            carrierRoot.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        }

        cBounds = GetWorldBounds(carrierRoot);
        Debug.Log($"[ACV2] CarrierRoot bounds center={cBounds.center} size={cBounds.size} min={cBounds.min} max={cBounds.max}");
        Debug.Log($"[ACV2] Found {pads.Count} pads, mastTip={(mastTip ? mastTip.position.ToString() : "null")}, Pad_01={(pads.Count > 0 ? pads[0].position.ToString() : "none")}, Pad_06={(pads.Count > 5 ? pads[5].position.ToString() : "none")}");

        // Instantiate 6 drones directly on the 6 measured pads (1 hovering mid-takeoff for dynamic look-dev!)
        var drones = new List<GameObject>();
        var nightLights = new List<GameObject>();
        for (int i = 0; i < pads.Count; i++)
        {
            var dRoot = new GameObject($"Drone_{i + 1:02d}");
            var d = (GameObject)PrefabUtility.InstantiatePrefab(dronePrefab);
            d.name = "DroneMesh";
            d.transform.SetParent(dRoot.transform, worldPositionStays: false);
            ApplyMaterial(d, droneMat);

            var dbRaw = GetWorldBounds(dRoot);
            if (dbRaw.size.x < dbRaw.size.y && dbRaw.size.x < dbRaw.size.z)
                d.transform.localRotation = Quaternion.Euler(0f, 0f, -90f);
            else if (dbRaw.size.z < dbRaw.size.y)
                d.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            var dbUp = GetWorldBounds(dRoot);
            d.transform.localPosition -= new Vector3(dbUp.center.x, dbUp.min.y, dbUp.center.z);
            dRoot.transform.localScale = Vector3.one * 0.88f; // ~0.49m span: zero rotor overlap inside 0.535m pad spacing!

            Vector3 p = pads[i].position;
            if (i == 4) p += Vector3.up * 0.42f; // 1 drone hovering in vertical takeoff
            dRoot.transform.position = p;
            dRoot.transform.rotation = Quaternion.Euler(0f, -90f, 0f);

            var db = GetWorldBounds(dRoot);
            if (i == 0)
            {
                var rCount = 0;
                foreach (var ch in d.GetComponentsInChildren<Transform>(true))
                    if (ch.name.StartsWith("Rotor_")) rCount++;
                Debug.Log($"[ACV2] Drone_01 bounds size={db.size} min={db.min} max={db.max} rotors={rCount}");
            }

            // ZERO point light on drone — illumination comes purely from crisp _EmissionMap on the 5 dorsal micro-LED bars!
            drones.Add(dRoot);
        }

        // Restrained mast beacon (night only, tiny halo — NO giant red ball!)
        var unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
        if (unlitShader == null) throw new Exception("URP Unlit shader not found!");

        if (mastTip != null)
        {
            var mb = new GameObject("MastBeacon");
            mb.transform.position = mastTip.position + Vector3.up * 0.03f;
            var mbl = mb.AddComponent<Light>();
            mbl.type = LightType.Point;
            mbl.color = new Color(1.0f, 0.22f, 0.16f);
            mbl.intensity = 0.08f;
            mbl.range = 0.35f;
            var dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dot.transform.SetParent(mb.transform, false);
            dot.transform.localScale = Vector3.one * 0.028f;
            UnityEngine.Object.DestroyImmediate(dot.GetComponent<Collider>());
            var unlit = new Material(unlitShader);
            unlit.SetColor("_BaseColor", new Color(1.0f, 0.20f, 0.14f) * 2.2f);
            dot.GetComponent<MeshRenderer>().sharedMaterial = unlit;
            mb.SetActive(false);
            nightLights.Add(mb);
        }

        // Ground plane (muted outdoor yard olive-concrete tone matching Survival Log!) + subtle 6x3 footprint lines
        var litShader = Shader.Find("Universal Render Pipeline/Lit");
        if (litShader == null) throw new Exception("URP Lit shader not found!");
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "YardGround";
        ground.transform.localScale = new Vector3(4f, 1f, 4f);
        ground.transform.position = Vector3.zero;
        var gMat = new Material(litShader);
        gMat.SetColor("_BaseColor", new Color(0.32f, 0.34f, 0.30f));
        gMat.SetFloat("_Smoothness", 0.12f);
        gMat.SetFloat("_Metallic", 0.0f);
        ground.GetComponent<MeshRenderer>().sharedMaterial = gMat;

        var gridObj = BuildFootprintGrid(4.2f, 2.1f, 6, 3);

        // Lighting rig
        var sunGo = new GameObject("Sun");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.65f;
        sun.shadowNormalBias = 0.35f;

        var fillGo = new GameObject("Fill");
        var fill = fillGo.AddComponent<Light>();
        fill.type = LightType.Directional;
        fill.shadows = LightShadows.None;

        var camGo = new GameObject("Cam");
        var cam = camGo.AddComponent<Camera>();
        cam.allowHDR = true;
        cam.allowMSAA = true;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 120f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
        camData.renderShadows = true;
        camData.antialiasing = AntialiasingMode.None;

        // 1. CARRIER CLOSE-UP (clean daylight studio + real sky cubemap reflection, drones hidden for unobstructed deck check)
        foreach (var d in drones) d.SetActive(false);
        SetDayLighting(sun, fill, cam, dayCube, gMat, new Color(0.92f, 0.94f, 0.96f), groundVisible: false, gridObj, nightLights, false, droneMat);
        ground.SetActive(false);
        cam.fieldOfView = 34f;
        Vector3 cTarget = new Vector3(0.0f, 0.72f, 0.0f);
        cam.transform.position = cTarget + new Vector3(-3.6f, 2.95f, -4.4f);
        cam.transform.LookAt(cTarget);
        RenderToPng(cam, 1600, 1200, Path.Combine(OutDir, "v2_carrier_closeup.png"));

        // 1b. BOW/ARMOR/CIWS AUDIT CLOSE-UP (exact corner the user circled!)
        Vector3 bowTarget = new Vector3(-1.38f, 0.58f, -0.52f);
        cam.fieldOfView = 28f;
        cam.transform.position = bowTarget + new Vector3(-1.65f, 1.05f, -1.75f);
        cam.transform.LookAt(bowTarget);
        RenderToPng(cam, 1400, 1050, Path.Combine(OutDir, "v2_bow_audit.png"));

        // 2. DRONE CLOSE-UP (front-left 3/4 view showcasing gimbal, minigun, side missiles, light-gray shell & flush cyan LED!)
        carrierRoot.SetActive(false);
        drones[0].SetActive(true);
        drones[0].transform.position = Vector3.zero;
        drones[0].transform.rotation = Quaternion.Euler(0f, -40f, 0f);
        var d0b = GetWorldBounds(drones[0]);
        Vector3 dTarget = d0b.center;
        cam.fieldOfView = 32f;
        cam.transform.position = dTarget + new Vector3(-0.50f, 0.38f, -0.58f);
        cam.transform.LookAt(dTarget);
        RenderToPng(cam, 1600, 1200, Path.Combine(OutDir, "v2_drone_closeup.png"));

        // Restore full carrier + 6 drones on pads
        carrierRoot.SetActive(true);
        for (int i = 0; i < drones.Count; i++)
        {
            drones[i].SetActive(true);
            Vector3 p = pads[i].position;
            if (i == 4) p += Vector3.up * 0.42f;
            drones[i].transform.position = p;
            drones[i].transform.rotation = Quaternion.Euler(0f, -90f, 0f);
        }

        // 3. REAL 40° GAME VIEW — DAY (calibrated Survival Log camera: pitch=40°, FOV=43°)
        Vector3 gTarget = new Vector3(0f, 0.50f, 0f);
        Quaternion gRot = Quaternion.Euler(40f, 0f, 0f);
        cam.fieldOfView = 43f;
        cam.transform.rotation = gRot;
        cam.transform.position = gTarget - (gRot * Vector3.forward) * 7.2f;
        SetDayLighting(sun, fill, cam, dayCube, gMat, new Color(0.50f, 0.54f, 0.58f), groundVisible: true, gridObj, nightLights, false, droneMat);
        ground.SetActive(true);
        RenderToPng(cam, 1600, 1200, Path.Combine(OutDir, "v2_game_40deg_day.png"));

        // 4. REAL 40° GAME VIEW — NIGHT (crisp emission bars ONLY, zero scatter!)
        SetNightLighting(sun, fill, cam, nightCube, gMat, gridObj, nightLights, droneMat);
        ground.SetActive(true);
        RenderToPng(cam, 1600, 1200, Path.Combine(OutDir, "v2_game_40deg_night.png"));

        Debug.Log("[ACV2] ALL 4 LOOKDEV RENDERS COMPLETED.");
    }

    public static void SavePreviewScene()
    {
        ShaderUtil.allowAsyncCompilation = false;
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        EnsureUrp();

        var carrierMat = BuildUrpLitMat("CarrierV2Mat", "carrier", 0.78f, 0.94f);
        var droneMat = BuildUrpLitMat("DroneV2Mat", "drone", 0.72f, 0.96f, withEmission: true);
        var carrierPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{RootDir}/carrier_v2.fbx");
        var dronePrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{RootDir}/drone_v2.fbx");
        if (carrierPrefab == null || dronePrefab == null)
            throw new Exception("Missing carrier_v2.fbx or drone_v2.fbx");

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Persist sky cubemap asset so reflections survive GUI reopen
        const string cubePath = RootDir + "/DaySkyCube.asset";
        var dayCube = BuildSkyCubemap(isNight: false);
        AssetDatabase.DeleteAsset(cubePath);
        AssetDatabase.CreateAsset(dayCube, cubePath);
        dayCube = AssetDatabase.LoadAssetAtPath<Cubemap>(cubePath);

        // Persist ground and grid materials
        const string gMatPath = RootDir + "/YardGroundMat.mat";
        var gMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        gMat.SetColor("_BaseColor", new Color(0.34f, 0.36f, 0.32f));
        gMat.SetFloat("_Smoothness", 0.12f);
        gMat.SetFloat("_Metallic", 0.0f);
        AssetDatabase.DeleteAsset(gMatPath);
        AssetDatabase.CreateAsset(gMat, gMatPath);
        gMat = AssetDatabase.LoadAssetAtPath<Material>(gMatPath);

        const string gridMatPath = RootDir + "/FootprintGridMat.mat";
        var gridMat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        gridMat.SetColor("_BaseColor", new Color(0.92f, 0.82f, 0.32f, 0.6f));
        AssetDatabase.DeleteAsset(gridMatPath);
        AssetDatabase.CreateAsset(gridMat, gridMatPath);
        gridMat = AssetDatabase.LoadAssetAtPath<Material>(gridMatPath);
        AssetDatabase.SaveAssets();

        // Carrier wrapper preserving Blender Y-up orientation
        var carrierRoot = new GameObject("CarrierRoot");
        var carrier = (GameObject)PrefabUtility.InstantiatePrefab(carrierPrefab);
        carrier.name = "CarrierMesh";
        carrier.transform.SetParent(carrierRoot.transform, worldPositionStays: false);
        ApplyMaterial(carrier, carrierMat);
        var cBounds = GetWorldBounds(carrierRoot);
        if (cBounds.size.z > cBounds.size.y)
        {
            carrier.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            cBounds = GetWorldBounds(carrierRoot);
        }
        carrier.transform.localPosition -= new Vector3(0f, cBounds.min.y, 0f);

        var pads = new List<Transform>();
        Transform mastTip = null;
        foreach (var t in carrier.GetComponentsInChildren<Transform>(true))
        {
            if (t.name.StartsWith("Pad_")) pads.Add(t);
            else if (t.name == "Mast_Tip") mastTip = t;
        }
        pads.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        if (mastTip != null && mastTip.position.z < 0f)
            carrierRoot.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

        // 6 upright drones on centered pads (1 hovering mid-takeoff)
        for (int i = 0; i < pads.Count; i++)
        {
            var dRoot = new GameObject($"Drone_{i + 1:02d}");
            var d = (GameObject)PrefabUtility.InstantiatePrefab(dronePrefab);
            d.name = "DroneMesh";
            d.transform.SetParent(dRoot.transform, worldPositionStays: false);
            ApplyMaterial(d, droneMat);
            var dbRaw = GetWorldBounds(dRoot);
            if (dbRaw.size.x < dbRaw.size.y && dbRaw.size.x < dbRaw.size.z)
                d.transform.localRotation = Quaternion.Euler(0f, 0f, -90f);
            else if (dbRaw.size.z < dbRaw.size.y)
                d.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var dbUp = GetWorldBounds(dRoot);
            d.transform.localPosition -= new Vector3(dbUp.center.x, dbUp.min.y, dbUp.center.z);
            dRoot.transform.localScale = Vector3.one * 0.88f;
            Vector3 p = pads[i].position;
            if (i == 4) p += Vector3.up * 0.42f;
            dRoot.transform.position = p;
            dRoot.transform.rotation = Quaternion.Euler(0f, -90f, 0f);
        }

        // Ground & 6x3 footprint grid
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "YardGround";
        ground.transform.localScale = new Vector3(4f, 1f, 4f);
        ground.GetComponent<MeshRenderer>().sharedMaterial = gMat;

        var gridObj = BuildFootprintGrid(4.2f, 2.1f, 6, 3);
        foreach (var mr in gridObj.GetComponentsInChildren<MeshRenderer>(true))
            mr.sharedMaterial = gridMat;

        // Lighting + sky reflections
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.72f, 0.78f, 0.88f);
        RenderSettings.ambientEquatorColor = new Color(0.60f, 0.62f, 0.65f);
        RenderSettings.ambientGroundColor = new Color(0.36f, 0.35f, 0.32f);
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture = dayCube;
        RenderSettings.reflectionIntensity = 1.15f;

        var sunGo = new GameObject("Sun");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1.0f, 0.96f, 0.90f);
        sun.intensity = 2.0f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.65f;
        sun.shadowNormalBias = 0.35f;
        sun.transform.rotation = Quaternion.Euler(46f, -38f, 0f);

        var fillGo = new GameObject("Fill");
        var fill = fillGo.AddComponent<Light>();
        fill.type = LightType.Directional;
        fill.color = new Color(0.76f, 0.84f, 0.98f);
        fill.intensity = 0.65f;
        fill.shadows = LightShadows.None;
        fill.transform.rotation = Quaternion.Euler(26f, 145f, 0f);

        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.allowHDR = true;
        cam.allowMSAA = true;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 120f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.50f, 0.54f, 0.58f);
        cam.fieldOfView = 43f;
        var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
        camData.renderShadows = true;
        Quaternion gRot = Quaternion.Euler(40f, 0f, 0f);
        cam.transform.rotation = gRot;
        cam.transform.position = new Vector3(0f, 0.50f, 0f) - (gRot * Vector3.forward) * 7.2f;

        const string scenePath = RootDir + "/LookDevPreview.unity";
        EditorSceneManager.SaveScene(scene, scenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(scenePath, true) };
        AssetDatabase.SaveAssets();
        Debug.Log($"[ACV2] SAVED PREVIEW SCENE: {scenePath}");
    }

    private static void ConfigureTextures()
    {
        string[] files = Directory.GetFiles(RootDir, "*.png");
        foreach (var path in files)
        {
            string unityPath = path.Replace("\\", "/");
            string name = Path.GetFileName(unityPath).ToLowerInvariant();
            var imp = AssetImporter.GetAtPath(unityPath) as TextureImporter;
            if (imp == null) continue;
            imp.anisoLevel = 8;
            imp.mipmapEnabled = true;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            if (name.Contains("_normal"))
            {
                imp.textureType = TextureImporterType.NormalMap;
                imp.sRGBTexture = false;
                imp.maxTextureSize = 4096;
            }
            else if (name.Contains("_metgloss"))
            {
                imp.textureType = TextureImporterType.Default;
                imp.sRGBTexture = false;
                imp.alphaSource = TextureImporterAlphaSource.FromInput;
                imp.maxTextureSize = 4096;
            }
            else if (name.Contains("_ao"))
            {
                imp.textureType = TextureImporterType.Default;
                imp.sRGBTexture = false;
                imp.maxTextureSize = 2048;
            }
            else if (name.Contains("_emission"))
            {
                imp.textureType = TextureImporterType.Default;
                imp.sRGBTexture = true;
                imp.maxTextureSize = 4096;
            }
            else
            {
                imp.textureType = TextureImporterType.Default;
                imp.sRGBTexture = true;
                imp.maxTextureSize = 4096;
            }
            imp.SaveAndReimport();
        }
    }

    private static void ConfigureModels()
    {
        foreach (var fn in new[] { "carrier_v2.fbx", "drone_v2.fbx" })
        {
            var imp = AssetImporter.GetAtPath($"{RootDir}/{fn}") as ModelImporter;
            if (imp == null) continue;
            imp.globalScale = 1f;
            imp.importNormals = ModelImporterNormals.Import;
            imp.importTangents = ModelImporterTangents.CalculateMikk;
            imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            imp.SaveAndReimport();
        }
    }

    private static Material BuildUrpLitMat(string matName, string prefix, float aoStrength, float smoothScale, bool withEmission = false)
    {
        var sh = Shader.Find("Universal Render Pipeline/Lit");
        var mat = new Material(sh) { name = matName };
        var bc = AssetDatabase.LoadAssetAtPath<Texture2D>($"{RootDir}/{prefix}_albedo.png");
        var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{RootDir}/{prefix}_normal.png");
        var mg = AssetDatabase.LoadAssetAtPath<Texture2D>($"{RootDir}/{prefix}_metgloss.png");
        var ao = AssetDatabase.LoadAssetAtPath<Texture2D>($"{RootDir}/{prefix}_ao.png");

        mat.SetTexture("_BaseMap", bc);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetTexture("_BumpMap", nrm);
        mat.SetFloat("_BumpScale", 1.0f);
        mat.EnableKeyword("_NORMALMAP");
        mat.SetTexture("_MetallicGlossMap", mg);
        mat.SetFloat("_SmoothnessTextureChannel", 0f);
        mat.SetFloat("_Metallic", 1.0f);
        mat.SetFloat("_Smoothness", smoothScale);
        mat.EnableKeyword("_METALLICSPECGLOSSMAP");
        mat.SetTexture("_OcclusionMap", ao);
        mat.SetFloat("_OcclusionStrength", aoStrength);
        mat.EnableKeyword("_OCCLUSIONMAP");
        mat.SetFloat("_EnvironmentReflections", 1.0f);
        if (withEmission)
        {
            var em = AssetDatabase.LoadAssetAtPath<Texture2D>($"{RootDir}/{prefix}_emission.png");
            if (em != null)
            {
                mat.SetTexture("_EmissionMap", em);
                mat.SetColor("_EmissionColor", new Color(0.28f, 0.95f, 0.85f) * 0.6f);
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
        }
        string matPath = $"{RootDir}/{matName}.mat";
        AssetDatabase.DeleteAsset(matPath);
        AssetDatabase.CreateAsset(mat, matPath);
        AssetDatabase.SaveAssets();
        var loaded = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        Debug.Log($"[ACV2] Material {matName}: shader={(loaded.shader ? loaded.shader.name : "null")} msgs={ShaderUtil.GetShaderMessageCount(loaded.shader)} bc={bc != null} nrm={nrm != null} mg={mg != null} ao={ao != null}");
        return loaded;
    }

    private static Cubemap BuildSkyCubemap(bool isNight)
    {
        int res = 128;
        var cube = new Cubemap(res, TextureFormat.RGBAHalf, true);
        Color zenith = isNight ? new Color(0.06f, 0.10f, 0.20f) : new Color(0.46f, 0.62f, 0.88f);
        Color horizon = isNight ? new Color(0.14f, 0.19f, 0.30f) : new Color(0.95f, 0.93f, 0.88f);
        Color ground = isNight ? new Color(0.04f, 0.05f, 0.07f) : new Color(0.32f, 0.31f, 0.27f);
        Vector3 sunDir = new Vector3(-0.55f, 0.72f, -0.42f).normalized;

        foreach (CubemapFace face in Enum.GetValues(typeof(CubemapFace)))
        {
            if (face == CubemapFace.Unknown) continue;
            var cols = new Color[res * res];
            for (int y = 0; y < res; y++)
            {
                float v = (y + 0.5f) / res * 2f - 1f;
                for (int x = 0; x < res; x++)
                {
                    float u = (x + 0.5f) / res * 2f - 1f;
                    Vector3 d = FaceDir(face, u, v).normalized;
                    Color c;
                    if (d.y >= 0f)
                        c = Color.Lerp(horizon, zenith, Mathf.Pow(d.y, 0.55f));
                    else
                        c = Color.Lerp(horizon * 0.75f, ground, Mathf.Pow(-d.y, 0.50f));
                    float lobe = Mathf.Pow(Mathf.Max(0f, Vector3.Dot(d, sunDir)), isNight ? 24f : 14f);
                    c += (isNight ? new Color(0.35f, 0.45f, 0.70f) * 0.5f : new Color(1.0f, 0.96f, 0.88f) * 1.4f) * lobe;
                    cols[y * res + x] = c;
                }
            }
            cube.SetPixels(cols, face);
        }
        cube.Apply(updateMipmaps: true, makeNoLongerReadable: false);
        return cube;
    }

    private static Vector3 FaceDir(CubemapFace f, float u, float v)
    {
        switch (f)
        {
            case CubemapFace.PositiveX: return new Vector3(1f, -v, -u);
            case CubemapFace.NegativeX: return new Vector3(-1f, -v, u);
            case CubemapFace.PositiveY: return new Vector3(u, 1f, v);
            case CubemapFace.NegativeY: return new Vector3(u, -1f, -v);
            case CubemapFace.PositiveZ: return new Vector3(u, -v, 1f);
            default: return new Vector3(-u, -v, -1f);
        }
    }

    private static void SetDayLighting(Light sun, Light fill, Camera cam, Cubemap cube, Material gMat, Color bg, bool groundVisible, GameObject grid, List<GameObject> nightLights, bool night, Material droneMat)
    {
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.72f, 0.78f, 0.88f);
        RenderSettings.ambientEquatorColor = new Color(0.60f, 0.62f, 0.65f);
        RenderSettings.ambientGroundColor = new Color(0.36f, 0.35f, 0.32f);
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture = cube;
        RenderSettings.reflectionIntensity = 1.15f;

        sun.color = new Color(1.0f, 0.96f, 0.90f);
        sun.intensity = 2.0f;
        sun.transform.rotation = Quaternion.Euler(46f, -38f, 0f);
        fill.color = new Color(0.76f, 0.84f, 0.98f);
        fill.intensity = 0.65f;
        fill.transform.rotation = Quaternion.Euler(26f, 145f, 0f);
        cam.backgroundColor = bg;
        gMat.SetColor("_BaseColor", new Color(0.34f, 0.36f, 0.32f));
        grid.SetActive(groundVisible);
        foreach (var nl in nightLights) nl.SetActive(night);
        if (droneMat != null) droneMat.SetColor("_EmissionColor", new Color(0.28f, 0.95f, 0.85f) * 0.45f);
    }

    private static void SetNightLighting(Light sun, Light fill, Camera cam, Cubemap cube, Material gMat, GameObject grid, List<GameObject> nightLights, Material droneMat)
    {
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.18f, 0.24f, 0.38f);
        RenderSettings.ambientEquatorColor = new Color(0.12f, 0.16f, 0.24f);
        RenderSettings.ambientGroundColor = new Color(0.06f, 0.08f, 0.12f);
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture = cube;
        RenderSettings.reflectionIntensity = 0.85f;

        sun.color = new Color(0.68f, 0.80f, 1.0f);
        sun.intensity = 0.95f;
        sun.transform.rotation = Quaternion.Euler(42f, -45f, 0f);
        fill.color = new Color(0.32f, 0.42f, 0.62f);
        fill.intensity = 0.38f;
        fill.transform.rotation = Quaternion.Euler(20f, 140f, 0f);
        cam.backgroundColor = new Color(0.07f, 0.09f, 0.14f);
        gMat.SetColor("_BaseColor", new Color(0.11f, 0.13f, 0.15f));
        grid.SetActive(true);
        foreach (var nl in nightLights) nl.SetActive(true);
        if (droneMat != null) droneMat.SetColor("_EmissionColor", new Color(0.25f, 1.0f, 0.88f) * 1.65f);
    }

    private static GameObject BuildFootprintGrid(float w, float d, int cols, int rows)
    {
        var root = new GameObject("FootprintGrid");
        var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        mat.SetColor("_BaseColor", new Color(0.92f, 0.82f, 0.32f, 0.6f));
        float y = 0.008f, lw = 0.018f;
        for (int i = 0; i <= cols; i++)
        {
            float x = -w * 0.5f + w * i / cols;
            var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bar.transform.SetParent(root.transform, false);
            bar.transform.position = new Vector3(x, y, 0f);
            bar.transform.localScale = new Vector3(lw, 0.004f, d);
            bar.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }
        for (int j = 0; j <= rows; j++)
        {
            float z = -d * 0.5f + d * j / rows;
            var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bar.transform.SetParent(root.transform, false);
            bar.transform.position = new Vector3(0f, y, z);
            bar.transform.localScale = new Vector3(w, 0.004f, lw);
            bar.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }
        return root;
    }

    private static void ApplyMaterial(GameObject root, Material mat)
    {
        foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            var mf = mr.GetComponent<MeshFilter>();
            int subCount = (mf != null && mf.sharedMesh != null) ? Mathf.Max(1, mf.sharedMesh.subMeshCount) : 1;
            var mats = new Material[subCount];
            for (int i = 0; i < subCount; i++) mats[i] = mat;
            mr.sharedMaterials = mats;
            var m0 = mr.sharedMaterials.Length > 0 ? mr.sharedMaterials[0] : null;
            Debug.Log($"[ACV2] ApplyMaterial {mr.name}: submeshes={subCount}, mat={(m0 ? m0.name : "null")}, shader={(m0 && m0.shader ? m0.shader.name : "null")}, bc={(m0 && m0.GetTexture("_BaseMap") != null)}, nrm={(m0 && m0.GetTexture("_BumpMap") != null)}");
        }
    }

    private static Bounds GetWorldBounds(GameObject root)
    {
        var mrs = root.GetComponentsInChildren<MeshRenderer>(true);
        var b = mrs[0].bounds;
        for (int i = 1; i < mrs.Length; i++) b.Encapsulate(mrs[i].bounds);
        return b;
    }

    private static void RenderToPng(Camera cam, int w, int h, string path)
    {
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        cam.targetTexture = null;
        RenderTexture.active = null;
        UnityEngine.Object.DestroyImmediate(rt);
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        Debug.Log($"[ACV2] SAVED: {path}");
    }
}
