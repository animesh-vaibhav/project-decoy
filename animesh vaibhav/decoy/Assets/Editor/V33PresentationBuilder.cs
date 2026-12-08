using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// V3.3 Presentation Builder: configures lighting, OnAwake ReflectionProbe,
/// persists procedural V3.3 meshes/materials/textures cleanly into Assets/Generated/V33_AUV/,
/// bakes bespoke Masterwork prefabs (preserving AUV_Original.prefab), builds
/// VehicleComparison.unity, BubbleWakeLab.unity, and CoastalShowcase.unity,
/// and updates SampleScene.unity + EditorBuildSettings.
/// </summary>
public static class V33PresentationBuilder
{
    private const string SampleScenePath = "Assets/Scenes/SampleScene.unity";
    private const string CoastalScenePath = "Assets/Scenes/CoastalShowcase.unity";
    private const string DeepScenePath = "Assets/Scenes/DeepUnderwater.unity";
    private const string InspectionScenePath = "Assets/Scenes/EngineeringInspection.unity";
    private const string ComparisonScenePath = "Assets/Scenes/VisualLab/VehicleComparison.unity";
    private const string BubbleLabScenePath = "Assets/Scenes/VisualLab/BubbleWakeLab.unity";

    private const string GeneratedRoot = "Assets/Generated/V33_AUV";
    private const string MasterworkSideFansPrefab = "Assets/Prefabs/Enhanced/AUV_Masterwork_4SideFans.prefab";
    private const string MasterworkBasePrefab = "Assets/Prefabs/Enhanced/AUV_Masterwork_Base.prefab";

    [MenuItem("MarineDigitalTwin/V3.3 Build All Presentation Assets")]
    public static void BuildAllV33Assets()
    {
        EnsureFolder("Assets/Prefabs/Enhanced");
        EnsureFolder("Assets/Scenes/VisualLab");
        EnsureFolder(GeneratedRoot);
        EnsureFolder(GeneratedRoot + "/Meshes");
        EnsureFolder(GeneratedRoot + "/Materials");

        // 1. Open and upgrade SampleScene.unity
        Scene sample = EditorSceneManager.OpenScene(SampleScenePath, OpenSceneMode.Single);
        UpgradeSampleSceneLightingAndAuv();
        GameObject auvGo = GameObject.Find("AUV_Digital_Twin");
        if (auvGo != null)
        {
            PersistRigAssetsToDatabase(auvGo);
        }
        EditorSceneManager.SaveScene(sample, SampleScenePath);

        // 2. Bake Masterwork Prefabs from AUV_Digital_Twin (AUV_Original untouched)
        BakeMasterworkPrefabs();

        // 3. Build CoastalShowcase, DeepUnderwater & EngineeringInspection scenes from SampleScene baseline
        BuildCoastalShowcaseScene();
        BuildDeepUnderwaterScene();
        BuildEngineeringInspectionScene();

        // 4. Build/Refresh VehicleComparison.unity & BubbleWakeLab.unity
        BuildVehicleComparisonScene();
        BuildBubbleWakeLabScene();

        // 5. Register all 4 interactive operational scenes in Build Settings
        RegisterBuildScenes();

        // Restore SampleScene open & ready
        EditorSceneManager.OpenScene(SampleScenePath, OpenSceneMode.Single);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[V3.5] Built Masterwork prefabs, persistent rig wiring, SampleScene, CoastalShowcase, DeepUnderwater, EngineeringInspection, and VisualLab scenes.");
    }

    private static void UpgradeSampleSceneLightingAndAuv()
    {
        GameObject auvGo = GameObject.Find("AUV_Digital_Twin");
        if (auvGo != null)
        {
            AUVVisualRig rig = auvGo.GetComponent<AUVVisualRig>();
            if (rig != null)
            {
                rig.activeVariant = AUVVisualRig.VisualVariant.EnhancedRestored;
                rig.sideDuctFansEnabled = true;
                // Force clean rebuild so newly compiled hull/prop/fan/zone meshes & materials are active
                Transform old = auvGo.transform.Find("AUV_Enhanced_Overlay");
                if (old != null) Object.DestroyImmediate(old.gameObject);
                rig.EnsureRigBuilt();
                rig.ApplyVariantState();
            }

            if (auvGo.GetComponent<SimulationSessionManager>() == null)
                auvGo.AddComponent<SimulationSessionManager>();
            if (auvGo.GetComponent<AUVManualInputController>() == null)
                auvGo.AddComponent<AUVManualInputController>();

            // Lightweight OnAwake ReflectionProbe for crisp bronze/glass PBR highlights (zero per-frame cost)
            Transform existingProbe = auvGo.transform.Find("AUV_Reflection_Probe");
            if (existingProbe == null)
            {
                GameObject probeGo = new GameObject("AUV_Reflection_Probe");
                probeGo.transform.SetParent(auvGo.transform, false);
                probeGo.transform.localPosition = new Vector3(-0.4f, 0.35f, 0f);
                ReflectionProbe probe = probeGo.AddComponent<ReflectionProbe>();
                probe.mode = ReflectionProbeMode.Realtime;
                probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
                probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
                probe.resolution = 128;
                probe.size = new Vector3(12f, 12f, 12f);
                probe.intensity = 1.15f;
            }
        }

        // Refined open-ocean underwater lighting shining obliquely into Port (-X) cutaway
        GameObject sunGo = GameObject.Find("Directional Light");
        if (sunGo != null)
        {
            sunGo.transform.rotation = Quaternion.Euler(42f, 218f, 0f);
            Light sun = sunGo.GetComponent<Light>();
            if (sun != null)
            {
                sun.color = new Color(0.80f, 0.94f, 1.0f);
                sun.intensity = 1.65f;
            }
        }

        GameObject camGo = GameObject.Find("Main Camera");
        if (camGo != null)
        {
            camGo.transform.position = new Vector3(-2.75f, -49.35f, 1.45f);
            camGo.transform.LookAt(new Vector3(0f, -50f, 0f));
            CameraOrbit orbit = camGo.GetComponent<CameraOrbit>();
            if (orbit != null) orbit.distance = 3.15f;
        }

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.22f, 0.46f, 0.60f);
        RenderSettings.ambientEquatorColor = new Color(0.08f, 0.25f, 0.36f);
        RenderSettings.ambientGroundColor = new Color(0.03f, 0.09f, 0.16f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.02f, 0.13f, 0.22f);
        RenderSettings.fogDensity = 0.011f;

        OceanWaveSurface ows = Object.FindAnyObjectByType<OceanWaveSurface>();
        if (ows != null)
        {
            ows.coastalMode = false;
            ows.seabedY = -75f;
            ows.gridResolution = 32;
            Material openOceanMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Environment/OceanSurfaceMat.mat")
                                 ?? AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/RenderingV37/Ocean/Ocean_V37_Lightweight.mat");
            Material fallbackMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/RenderingV37/Ocean/Ocean_URP_TransparentFallback.mat");
            if (openOceanMat != null)
            {
                ows.oceanSurfaceMaterial = openOceanMat;
                ows.GetComponent<MeshRenderer>().sharedMaterial = openOceanMat;
            }
            if (fallbackMat != null) ows.fallbackOceanMaterial = fallbackMat;
        }
    }

    /// <summary>
    /// Persists procedural in-memory Meshes, Materials, and Textures inside the rig
    /// to AssetDatabase so prefabs and cross-scene instances retain every asset cleanly.
    /// </summary>
    private static void PersistRigAssetsToDatabase(GameObject rootGo)
    {
        var savedMeshes = new Dictionary<Mesh, Mesh>();
        var savedMats = new Dictionary<Material, Material>();
        var savedTex = new Dictionary<Texture2D, Texture2D>();
        int meshIdx = 0;
        int matIdx = 0;
        int texIdx = 0;

        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (var mf in rootGo.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh m = mf.sharedMesh;
                if (m == null || AssetDatabase.Contains(m)) continue;
                if (!savedMeshes.TryGetValue(m, out Mesh persisted))
                {
                    string safeName = SanitizeAssetName(string.IsNullOrEmpty(m.name) ? $"Mesh_{meshIdx}" : m.name);
                    string path = $"{GeneratedRoot}/Meshes/{safeName}_{meshIdx++}.asset";
                    persisted = CreateOrUpdateAsset(m, path);
                    savedMeshes[m] = persisted;
                }
                mf.sharedMesh = persisted;
            }

            foreach (var r in rootGo.GetComponentsInChildren<Renderer>(true))
            {
                Material mat = r.sharedMaterial;
                if (mat == null || AssetDatabase.Contains(mat)) continue;
                if (!savedMats.TryGetValue(mat, out Material persistedMat))
                {
                    if (mat.HasProperty("_BaseMap") && mat.GetTexture("_BaseMap") is Texture2D tex && !AssetDatabase.Contains(tex))
                    {
                        if (!savedTex.TryGetValue(tex, out Texture2D pTex))
                        {
                            string tPath = $"{GeneratedRoot}/Texture_{texIdx++}.asset";
                            pTex = CreateOrUpdateAsset(tex, tPath);
                            savedTex[tex] = pTex;
                        }
                        mat.SetTexture("_BaseMap", pTex);
                    }

                    if (mat.HasProperty("_BumpMap") && mat.GetTexture("_BumpMap") is Texture2D normTex && !AssetDatabase.Contains(normTex))
                    {
                        if (!savedTex.TryGetValue(normTex, out Texture2D pNorm))
                        {
                            string nPath = $"{GeneratedRoot}/HullNormal_{texIdx++}.png";
                            System.IO.File.WriteAllBytes(nPath, normTex.EncodeToPNG());
                            AssetDatabase.ImportAsset(nPath);
                            if (AssetImporter.GetAtPath(nPath) is TextureImporter ti)
                            {
                                ti.textureType = TextureImporterType.NormalMap;
                                ti.wrapMode = TextureWrapMode.Repeat;
                                ti.SaveAndReimport();
                            }
                            pNorm = AssetDatabase.LoadAssetAtPath<Texture2D>(nPath);
                            savedTex[normTex] = pNorm;
                        }
                        mat.SetTexture("_BumpMap", pNorm);
                    }

                    string safeName = SanitizeAssetName($"{r.gameObject.name}_{matIdx}");
                    string mPath = $"{GeneratedRoot}/Materials/{safeName}.mat";
                    matIdx++;
                    persistedMat = CreateOrUpdateAsset(mat, mPath);
                    savedMats[mat] = persistedMat;
                }
                r.sharedMaterial = persistedMat;
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }
        AssetDatabase.SaveAssets();
    }

    private static T CreateOrUpdateAsset<T>(T instance, string assetPath) where T : Object
    {
        T existing = AssetDatabase.LoadAssetAtPath<T>(assetPath);
        if (existing != null)
        {
            EditorUtility.CopySerialized(instance, existing);
            EditorUtility.SetDirty(existing);
            return existing;
        }
        AssetDatabase.CreateAsset(instance, assetPath);
        return instance;
    }

    private static string SanitizeAssetName(string raw)
    {
        foreach (char c in System.IO.Path.GetInvalidFileNameChars())
        {
            raw = raw.Replace(c, '_');
        }
        return raw.Replace(' ', '_');
    }

    private static void BakeMasterworkPrefabs()
    {
        GameObject auvGo = GameObject.Find("AUV_Digital_Twin");
        if (auvGo == null) return;

        GameObject temp = Object.Instantiate(auvGo);
        temp.name = "AUV_Masterwork_4SideFans";
        // Strip legacy Tripo child from standalone Masterwork prefabs (AUV_Original.prefab preserves it)
        Transform tripo = temp.transform.Find("tripo_convert_21af0ac5-6492-4268-8e22-a1067bda597a");
        if (tripo != null) Object.DestroyImmediate(tripo.gameObject);

        AUVVisualRig rig = temp.GetComponent<AUVVisualRig>();
        if (rig != null)
        {
            rig.originalTripoObject = null;
            rig.activeVariant = AUVVisualRig.VisualVariant.EnhancedRestored;
            rig.sideDuctFansEnabled = true;
            rig.EnsureRigBuilt();
            rig.ApplyVariantState();
        }
        PrefabUtility.SaveAsPrefabAsset(temp, MasterworkSideFansPrefab);

        temp.name = "AUV_Masterwork_Base";
        if (rig != null)
        {
            rig.sideDuctFansEnabled = false;
            rig.ApplyVariantState();
        }
        PrefabUtility.SaveAsPrefabAsset(temp, MasterworkBasePrefab);
        Object.DestroyImmediate(temp);
    }

    private static void BuildCoastalShowcaseScene()
    {
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), SampleScenePath);
        Scene coastal = EditorSceneManager.OpenScene(SampleScenePath, OpenSceneMode.Single);

        // Reposition AUV, Target, and Camera into shallow sunlit sandy bay (4.5 m depth over -11 m seabed)
        GameObject auvGo = GameObject.Find("AUV_Digital_Twin");
        if (auvGo != null)
        {
            auvGo.transform.position = new Vector3(0f, -4.5f, 0f);
            auvGo.transform.rotation = Quaternion.identity;
        }
        GameObject wpGo = GameObject.Find("Target_Waypoint");
        if (wpGo != null) wpGo.transform.position = new Vector3(4f, -4.5f, 6f);

        GameObject camGo = GameObject.Find("Main Camera");
        if (camGo != null)
        {
            Camera cam = camGo.GetComponent<Camera>();
            if (cam != null)
            {
                cam.backgroundColor = new Color(0.06f, 0.42f, 0.56f);
                cam.clearFlags = CameraClearFlags.SolidColor;
            }
            camGo.transform.position = new Vector3(-2.85f, -3.75f, 1.55f);
            camGo.transform.LookAt(new Vector3(0f, -4.4f, 0f));
            CameraOrbit orbit = camGo.GetComponent<CameraOrbit>();
            if (orbit != null) orbit.distance = 3.25f;
        }

        // Disable deep -75m grid plane & build sunlit sandy bay seabed at y = -11 m with organic caustics
        GameObject deepPlane = GameObject.Find("Plane");
        if (deepPlane != null) deepPlane.SetActive(false);

        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Shader sandShader = Shader.Find("Custom/SandySeabedCaustics") ?? lit;
        Material sandMat = new Material(sandShader);
        if (sandShader.name == "Custom/SandySeabedCaustics")
        {
            sandMat.SetFloat("_CausticsIntensity", 0.52f);
        }
        else
        {
            sandMat.SetColor("_BaseColor", new Color(0.76f, 0.69f, 0.52f));
            sandMat.SetFloat("_Smoothness", 0.22f);
        }
        sandMat = CreateOrUpdateAsset(sandMat, $"{GeneratedRoot}/Materials/CoastalSand.mat");

        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.name = "Sandy_Coastal_Seabed";
        floor.transform.position = new Vector3(0f, -11.0f, 0f);
        floor.transform.localScale = new Vector3(26f, 1f, 26f);
        floor.GetComponent<MeshRenderer>().sharedMaterial = sandMat;

        Material rockMat = new Material(lit);
        rockMat.SetColor("_BaseColor", new Color(0.38f, 0.37f, 0.33f));
        rockMat.SetFloat("_Metallic", 0.04f);
        rockMat.SetFloat("_Smoothness", 0.18f);
        rockMat = CreateOrUpdateAsset(rockMat, $"{GeneratedRoot}/Materials/CoastalReefRock.mat");

        GameObject reefGroup = new GameObject("Coastal_Reef_Rocks");
        Vector3[] rockCoords = {
            new Vector3(-6.2f, -10.55f, 5.4f), new Vector3(7.4f, -10.45f, 8.2f),
            new Vector3(-10.5f, -10.15f, -4.8f), new Vector3(5.8f, -10.50f, -7.2f),
            new Vector3(13.2f, -10.30f, 2.8f), new Vector3(-3.8f, -10.60f, 13.5f)
        };
        for (int i = 0; i < rockCoords.Length; i++)
        {
            Mesh rockMesh = AUVMasterworkMeshes.BuildOrganicRockMesh(
                $"Coastal_Rock_{i + 1}", 17 + i * 11,
                new Vector3(1.5f + (i % 3) * 0.55f, 0.75f + (i % 2) * 0.35f, 1.35f + ((i + 1) % 2) * 0.4f));
            string rPath = $"{GeneratedRoot}/Meshes/Coastal_Rock_{i + 1}.asset";
            rockMesh = CreateOrUpdateAsset(rockMesh, rPath);

            GameObject rk = new GameObject($"Reef_Boulder_{i + 1}");
            rk.transform.SetParent(reefGroup.transform, false);
            rk.transform.position = rockCoords[i];
            rk.transform.rotation = Quaternion.Euler(0f, i * 47f, 0f);
            rk.AddComponent<MeshFilter>().sharedMesh = rockMesh;
            rk.AddComponent<MeshRenderer>().sharedMaterial = rockMat;
        }

        OceanWaveSurface ows = Object.FindAnyObjectByType<OceanWaveSurface>();
        if (ows != null)
        {
            ows.coastalMode = true;
            ows.seabedY = -11.0f;
            ows.gridResolution = 32;
            Material fallbackMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/RenderingV37/Ocean/Ocean_URP_TransparentFallback.mat");
            if (fallbackMat != null) ows.fallbackOceanMaterial = fallbackMat;
            Shader oceanShader = Shader.Find("Custom/LightweightOcean");
            if (oceanShader != null)
            {
                Material cMat = new Material(oceanShader);
                cMat.SetFloat("_SeabedY", -11.0f);
                cMat.SetColor("_ShallowColor", new Color(0.14f, 0.72f, 0.76f, 0.76f));
                cMat.SetColor("_DeepColor", new Color(0.05f, 0.34f, 0.48f, 0.86f));
                cMat = CreateOrUpdateAsset(cMat, $"{GeneratedRoot}/Materials/CoastalOceanSurface.mat");
                ows.oceanSurfaceMaterial = cMat;
                ows.GetComponent<MeshRenderer>().sharedMaterial = cMat;
            }
        }

        GameObject sunGo = GameObject.Find("Directional Light");
        if (sunGo != null)
        {
            sunGo.transform.rotation = Quaternion.Euler(54f, 212f, 0f);
            Light sun = sunGo.GetComponent<Light>();
            if (sun != null)
            {
                sun.color = new Color(1.0f, 0.96f, 0.88f);
                sun.intensity = 1.95f;
            }
        }
        // Also drive SandySeabedCaustics global _SimTime from OceanWaveSurface Update or here cleanly
        RenderSettings.ambientSkyColor = new Color(0.24f, 0.58f, 0.70f);
        RenderSettings.ambientEquatorColor = new Color(0.12f, 0.40f, 0.52f);
        RenderSettings.ambientGroundColor = new Color(0.22f, 0.24f, 0.18f);
        RenderSettings.fogColor = new Color(0.05f, 0.34f, 0.46f);
        RenderSettings.fogDensity = 0.014f;

        EditorSceneManager.SaveScene(coastal, CoastalScenePath);
    }

    private static void BuildDeepUnderwaterScene()
    {
        Scene deep = EditorSceneManager.OpenScene(SampleScenePath, OpenSceneMode.Single);

        GameObject auvGo = GameObject.Find("AUV_Digital_Twin");
        if (auvGo != null)
        {
            auvGo.transform.position = new Vector3(0f, -68f, 0f);
            auvGo.transform.rotation = Quaternion.identity;
        }
        GameObject wpGo = GameObject.Find("Target_Waypoint");
        if (wpGo != null) wpGo.transform.position = new Vector3(8f, -68f, 10f);

        GameObject camGo = GameObject.Find("Main Camera");
        if (camGo != null)
        {
            Camera cam = camGo.GetComponent<Camera>();
            if (cam != null)
            {
                cam.backgroundColor = new Color(0.008f, 0.045f, 0.095f);
                cam.clearFlags = CameraClearFlags.SolidColor;
            }
            camGo.transform.position = new Vector3(-2.75f, -67.35f, 1.45f);
            camGo.transform.LookAt(new Vector3(0f, -68f, 0f));
        }

        // Abyssal seabed at y = -120m with volcanic ridges
        GameObject deepPlane = GameObject.Find("Plane");
        if (deepPlane != null) deepPlane.transform.position = new Vector3(0f, -120f, 0f);

        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material abyssalRockMat = new Material(lit);
        abyssalRockMat.SetColor("_BaseColor", new Color(0.11f, 0.14f, 0.18f));
        abyssalRockMat.SetFloat("_Smoothness", 0.12f);
        abyssalRockMat = CreateOrUpdateAsset(abyssalRockMat, $"{GeneratedRoot}/Materials/AbyssalRock.mat");

        GameObject ridgeRoot = new GameObject("Abyssal_Seabed_Features");
        Vector3[] basaltPos = {
            new Vector3(-11f, -118f, 9f), new Vector3(13f, -117f, -6f),
            new Vector3(4f, -119f, 16f), new Vector3(-8f, -118f, -14f)
        };
        for (int i = 0; i < basaltPos.Length; i++)
        {
            Mesh m = AUVMasterworkMeshes.BuildOrganicRockMesh($"Abyssal_Rock_{i + 1}", 41 + i * 19,
                new Vector3(2.8f, 2.2f, 2.6f));
            string mPath = $"{GeneratedRoot}/Meshes/Abyssal_Rock_{i + 1}.asset";
            m = CreateOrUpdateAsset(m, mPath);
            GameObject r = new GameObject($"Abyssal_Outcrop_{i + 1}");
            r.transform.SetParent(ridgeRoot.transform, false);
            r.transform.position = basaltPos[i];
            r.AddComponent<MeshFilter>().sharedMesh = m;
            r.AddComponent<MeshRenderer>().sharedMaterial = abyssalRockMat;
        }

        // Lightweight drifting marine-snow particle field around operational depth
        GameObject snowGo = new GameObject("Abyssal_Marine_Snow");
        snowGo.transform.position = new Vector3(0f, -68f, 0f);
        ParticleSystem ps = snowGo.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startLifetime = 8f;
        main.startSpeed = 0.08f;
        main.startSize = 0.025f;
        main.maxParticles = 180;
        main.startColor = new Color(0.65f, 0.88f, 1.0f, 0.35f);
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(18f, 10f, 18f);
        var em = ps.emission;
        em.rateOverTime = 22f;
        ParticleSystemRenderer psRend = snowGo.GetComponent<ParticleSystemRenderer>();
        Material snowMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Environment/MarineSnowMat.mat");
        if (snowMat != null)
        {
            psRend.sharedMaterial = snowMat;
        }
        else
        {
            Shader pShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            if (pShader != null)
            {
                Material m = new Material(pShader);
                m.SetColor("_BaseColor", new Color(0.70f, 0.90f, 1.0f, 0.42f));
                AssetDatabase.CreateAsset(m, $"{GeneratedRoot}/Materials/AbyssalSnow.mat");
                psRend.sharedMaterial = m;
            }
        }

        OceanWaveSurface ows = Object.FindAnyObjectByType<OceanWaveSurface>();
        if (ows != null) ows.seabedY = -120f;

        GameObject sunGo = GameObject.Find("Directional Light");
        if (sunGo != null)
        {
            sunGo.transform.rotation = Quaternion.Euler(65f, 210f, 0f);
            Light sun = sunGo.GetComponent<Light>();
            if (sun != null)
            {
                sun.color = new Color(0.32f, 0.56f, 0.82f);
                sun.intensity = 0.72f;
            }
        }
        RenderSettings.ambientSkyColor = new Color(0.06f, 0.14f, 0.24f);
        RenderSettings.ambientEquatorColor = new Color(0.03f, 0.08f, 0.14f);
        RenderSettings.ambientGroundColor = new Color(0.01f, 0.03f, 0.05f);
        RenderSettings.fogColor = new Color(0.008f, 0.045f, 0.095f);
        RenderSettings.fogDensity = 0.022f;

        EditorSceneManager.SaveScene(deep, DeepScenePath);
    }

    private static void BuildEngineeringInspectionScene()
    {
        Scene insp = EditorSceneManager.OpenScene(SampleScenePath, OpenSceneMode.Single);

        GameObject auvGo = GameObject.Find("AUV_Digital_Twin");
        if (auvGo != null)
        {
            auvGo.transform.position = new Vector3(0f, -2.2f, 0f);
            auvGo.transform.rotation = Quaternion.identity;
        }
        GameObject wpGo = GameObject.Find("Target_Waypoint");
        if (wpGo != null) wpGo.transform.position = new Vector3(0f, -2.2f, 0f);

        GameObject deepPlane = GameObject.Find("Plane");
        if (deepPlane != null) deepPlane.SetActive(false);

        // Studio dry-dock calibration deck at y = -4.0m
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material deckMat = new Material(lit);
        deckMat.SetColor("_BaseColor", new Color(0.14f, 0.18f, 0.24f));
        deckMat.SetFloat("_Metallic", 0.25f);
        deckMat.SetFloat("_Smoothness", 0.42f);
        deckMat = CreateOrUpdateAsset(deckMat, $"{GeneratedRoot}/Materials/InspectionDeck.mat");

        GameObject deck = GameObject.CreatePrimitive(PrimitiveType.Plane);
        deck.name = "Inspection_Calibration_Deck";
        deck.transform.position = new Vector3(0f, -4.0f, 0f);
        deck.transform.localScale = new Vector3(4f, 1f, 4f);
        deck.GetComponent<MeshRenderer>().sharedMaterial = deckMat;

        // Three-point inspection fill light illuminating Port cutaway clearly
        GameObject fillGo = new GameObject("Inspection_Cutaway_KeyLight");
        fillGo.transform.position = new Vector3(-3.2f, -0.8f, 1.2f);
        Light fillLight = fillGo.AddComponent<Light>();
        fillLight.type = LightType.Point;
        fillLight.range = 10f;
        fillLight.intensity = 2.6f;
        fillLight.color = new Color(0.95f, 0.98f, 1.0f);

        OceanWaveSurface ows = Object.FindAnyObjectByType<OceanWaveSurface>();
        if (ows != null) ows.gameObject.SetActive(false);

        GameObject camGo = GameObject.Find("Main Camera");
        if (camGo != null)
        {
            Camera cam = camGo.GetComponent<Camera>();
            if (cam != null)
            {
                cam.backgroundColor = new Color(0.07f, 0.11f, 0.16f);
                cam.clearFlags = CameraClearFlags.SolidColor;
            }
            camGo.transform.position = new Vector3(-2.35f, -1.75f, 1.15f);
            camGo.transform.LookAt(new Vector3(0f, -2.2f, 0f));
        }

        RenderSettings.ambientSkyColor = new Color(0.45f, 0.56f, 0.68f);
        RenderSettings.ambientEquatorColor = new Color(0.24f, 0.30f, 0.38f);
        RenderSettings.ambientGroundColor = new Color(0.12f, 0.14f, 0.18f);
        RenderSettings.fogDensity = 0.002f;

        EditorSceneManager.SaveScene(insp, InspectionScenePath);
    }

    private static void BuildVehicleComparisonScene()
    {
        Scene comp = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.32f, 0.58f, 0.70f);
        RenderSettings.ambientEquatorColor = new Color(0.16f, 0.34f, 0.45f);
        RenderSettings.ambientGroundColor = new Color(0.08f, 0.15f, 0.22f);

        GameObject sunGo = GameObject.Find("Directional Light");
        if (sunGo != null)
        {
            sunGo.transform.rotation = Quaternion.Euler(40f, 220f, 0f); // Shine directly into -X Port cutaway!
            var sun = sunGo.GetComponent<Light>();
            if (sun != null) sun.intensity = 1.85f;
        }

        // Line up parallel along Z so Port (-X) faces Camera positioned at (-3.8, 1.35, 1.8)
        GameObject origAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Original/AUV_Original.prefab");
        if (origAsset != null)
        {
            GameObject o = (GameObject)PrefabUtility.InstantiatePrefab(origAsset);
            o.name = "AUV_Original_Tripo";
            o.transform.position = new Vector3(0.4f, -0.75f, 1.8f);
            o.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            o.transform.localScale = Vector3.one * 2.5f;
        }

        GameObject masterAsset = AssetDatabase.LoadAssetAtPath<GameObject>(MasterworkSideFansPrefab);
        if (masterAsset != null)
        {
            GameObject mCut = (GameObject)PrefabUtility.InstantiatePrefab(masterAsset);
            mCut.name = "AUV_Masterwork_Cutaway";
            mCut.transform.position = new Vector3(0f, 0.0f, 0f);
            mCut.transform.rotation = Quaternion.identity; // +Z bow, -X Port Cutaway facing camera
            var tc1 = mCut.GetComponent<AUV_Telemetry_Client>();
            if (tc1 != null) Object.DestroyImmediate(tc1);
            var rigCut = mCut.GetComponent<AUVVisualRig>();
            if (rigCut != null)
            {
                rigCut.activeVariant = AUVVisualRig.VisualVariant.EnhancedRestored;
                rigCut.EnsureRigBuilt();
                rigCut.ApplyVariantState();
            }

            GameObject mClosed = (GameObject)PrefabUtility.InstantiatePrefab(masterAsset);
            mClosed.name = "AUV_Masterwork_Closed";
            mClosed.transform.position = new Vector3(-0.4f, 0.85f, -1.6f);
            mClosed.transform.rotation = Quaternion.identity;
            var tc2 = mClosed.GetComponent<AUV_Telemetry_Client>();
            if (tc2 != null) Object.DestroyImmediate(tc2);
            var rigClosed = mClosed.GetComponent<AUVVisualRig>();
            if (rigClosed != null)
            {
                rigClosed.activeVariant = AUVVisualRig.VisualVariant.SimplifiedHull;
                rigClosed.EnsureRigBuilt();
                rigClosed.ApplyVariantState();
            }
        }

        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.backgroundColor = new Color(0.03f, 0.14f, 0.24f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.transform.position = new Vector3(-3.35f, 1.10f, 1.85f);
            cam.transform.LookAt(new Vector3(0.0f, 0.0f, 0.05f));
        }

        EditorSceneManager.SaveScene(comp, ComparisonScenePath);
    }

    private static void BuildBubbleWakeLabScene()
    {
        Scene lab = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.02f, 0.13f, 0.22f);
        RenderSettings.fogDensity = 0.012f;

        GameObject masterAsset = AssetDatabase.LoadAssetAtPath<GameObject>(MasterworkSideFansPrefab);
        if (masterAsset != null)
        {
            GameObject auv = (GameObject)PrefabUtility.InstantiatePrefab(masterAsset);
            auv.name = "AUV_Wake_Lab_Subject";
            var tc = auv.GetComponent<AUV_Telemetry_Client>();
            if (tc != null) Object.DestroyImmediate(tc);
            var rig = auv.GetComponent<AUVVisualRig>();
            if (rig != null)
            {
                rig.EnsureRigBuilt();
                rig.SetTelemetryActuators(1050f, new Vector4(900f, -900f, 900f, -900f), new Vector4(0.15f, -0.15f, 0.1f, -0.1f), 0.0012f);
            }
        }

        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.backgroundColor = new Color(0.02f, 0.13f, 0.22f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.transform.position = new Vector3(-2.4f, 0.65f, -2.0f);
            cam.transform.LookAt(new Vector3(0f, 0f, -0.25f));
        }

        EditorSceneManager.SaveScene(lab, BubbleLabScenePath);
    }

    private static void RegisterBuildScenes()
    {
        var list = new List<EditorBuildSettingsScene>
        {
            new EditorBuildSettingsScene(SampleScenePath, true),
            new EditorBuildSettingsScene(CoastalScenePath, true),
            new EditorBuildSettingsScene(DeepScenePath, true),
            new EditorBuildSettingsScene(InspectionScenePath, true)
        };
        EditorBuildSettings.scenes = list.ToArray();
    }

    private static void EnsureFolder(string assetPath)
    {
        string[] parts = assetPath.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = $"{current}/{parts[i]}";
            if (!AssetDatabase.IsValidFolder(next))
            {
                AssetDatabase.CreateFolder(current, parts[i]);
            }
            current = next;
        }
    }
}
