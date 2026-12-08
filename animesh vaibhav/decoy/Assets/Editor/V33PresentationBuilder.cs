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

        // 3. Build CoastalShowcase.unity from SampleScene baseline
        BuildCoastalShowcaseScene();

        // 4. Build/Refresh VehicleComparison.unity & BubbleWakeLab.unity
        BuildVehicleComparisonScene();
        BuildBubbleWakeLabScene();

        // 5. Register open-ocean + coastal scenes in Build Settings so scene switch works in Play mode
        RegisterBuildScenes();

        // Restore SampleScene open & ready
        EditorSceneManager.OpenScene(SampleScenePath, OpenSceneMode.Single);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[V3.3] Built persistent Masterwork prefabs, lighting, BubbleWakeLab, VehicleComparison, and CoastalShowcase cleanly.");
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
            ows.gridResolution = 56;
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

        foreach (var mf in rootGo.GetComponentsInChildren<MeshFilter>(true))
        {
            Mesh m = mf.sharedMesh;
            if (m == null || AssetDatabase.Contains(m)) continue;
            if (!savedMeshes.TryGetValue(m, out Mesh persisted))
            {
                string safeName = SanitizeAssetName(string.IsNullOrEmpty(m.name) ? $"Mesh_{meshIdx}" : m.name);
                string path = $"{GeneratedRoot}/Meshes/{safeName}_{meshIdx++}.asset";
                AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(m, path);
                persisted = m;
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
                        AssetDatabase.DeleteAsset(tPath);
                        AssetDatabase.CreateAsset(tex, tPath);
                        pTex = tex;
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
                AssetDatabase.DeleteAsset(mPath);
                AssetDatabase.CreateAsset(mat, mPath);
                persistedMat = mat;
                savedMats[mat] = persistedMat;
            }
            r.sharedMaterial = persistedMat;
        }
        AssetDatabase.SaveAssets();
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

        // Disable deep -75m grid plane & build sunlit sandy bay seabed at y = -11 m
        GameObject deepPlane = GameObject.Find("Plane");
        if (deepPlane != null) deepPlane.SetActive(false);

        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material sandMat = new Material(lit);
        sandMat.SetColor("_BaseColor", new Color(0.76f, 0.69f, 0.52f));
        sandMat.SetFloat("_Smoothness", 0.22f);
        AssetDatabase.CreateAsset(sandMat, $"{GeneratedRoot}/Materials/CoastalSand.mat");

        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.name = "Sandy_Coastal_Seabed";
        floor.transform.position = new Vector3(0f, -11.0f, 0f);
        floor.transform.localScale = new Vector3(26f, 1f, 26f);
        floor.GetComponent<MeshRenderer>().sharedMaterial = sandMat;

        Material rockMat = new Material(lit);
        rockMat.SetColor("_BaseColor", new Color(0.32f, 0.36f, 0.38f));
        rockMat.SetFloat("_Smoothness", 0.30f);
        AssetDatabase.CreateAsset(rockMat, $"{GeneratedRoot}/Materials/CoastalReefRock.mat");

        GameObject reefGroup = new GameObject("Coastal_Reef_Rocks");
        Vector3[] rockCoords = {
            new Vector3(-7f, -10.4f, 6f), new Vector3(8f, -10.2f, 9f),
            new Vector3(-11f, -9.8f, -5f), new Vector3(6f, -10.3f, -8f),
            new Vector3(14f, -10.1f, 3f), new Vector3(-4f, -10.5f, 15f)
        };
        for (int i = 0; i < rockCoords.Length; i++)
        {
            GameObject rk = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            rk.name = $"Reef_Boulder_{i + 1}";
            rk.transform.SetParent(reefGroup.transform, false);
            rk.transform.position = rockCoords[i];
            rk.transform.localScale = new Vector3(2.8f + (i % 3) * 0.9f, 1.4f + (i % 2) * 0.6f, 2.4f);
            rk.GetComponent<MeshRenderer>().sharedMaterial = rockMat;
        }

        OceanWaveSurface ows = Object.FindAnyObjectByType<OceanWaveSurface>();
        if (ows != null)
        {
            ows.coastalMode = true;
            ows.seabedY = -11.0f;
            ows.gridResolution = 56;
            Shader oceanShader = Shader.Find("Custom/LightweightOcean");
            if (oceanShader != null)
            {
                Material cMat = new Material(oceanShader);
                cMat.SetFloat("_SeabedY", -11.0f);
                cMat.SetColor("_ShallowColor", new Color(0.14f, 0.72f, 0.76f, 0.76f));
                cMat.SetColor("_DeepColor", new Color(0.05f, 0.34f, 0.48f, 0.86f));
                AssetDatabase.CreateAsset(cMat, $"{GeneratedRoot}/Materials/CoastalOceanSurface.mat");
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
        RenderSettings.ambientSkyColor = new Color(0.28f, 0.64f, 0.76f);
        RenderSettings.ambientEquatorColor = new Color(0.14f, 0.44f, 0.56f);
        RenderSettings.ambientGroundColor = new Color(0.18f, 0.22f, 0.18f);
        RenderSettings.fogColor = new Color(0.06f, 0.38f, 0.50f);
        RenderSettings.fogDensity = 0.015f;

        EditorSceneManager.SaveScene(coastal, CoastalScenePath);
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
            new EditorBuildSettingsScene(CoastalScenePath, true)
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
