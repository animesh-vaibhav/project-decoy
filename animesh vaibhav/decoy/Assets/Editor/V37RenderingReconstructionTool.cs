using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// V3.7 Rendering Reconstruction & Forensic Audit Editor utility.
/// Rebuilds/verifies clean URP pipeline configuration, RenderingV37 material library,
/// URP_Rendering_Diagnostic.unity, and audits every material/renderer across all scenes.
/// </summary>
public static class V37RenderingReconstructionTool
{
    private const string DiagnosticScenePath = "Assets/Scenes/Diagnostics/URP_Rendering_Diagnostic.unity";

    [MenuItem("MarineDigitalTwin/V3.7 Reconstruct Rendering & Diagnostics")]
    public static void ReconstructRenderingAndDiagnostics()
    {
        EnsureUrpActive();
        V33PresentationBuilder.BuildAllV33Assets();
        RefreshDiagnosticSceneWiring();
        AuditAllRenderersAndShaders();
        EditorSceneManager.OpenScene(DiagnosticScenePath, OpenSceneMode.Single);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[V3.7] Completed Rendering Reconstruction & opened URP_Rendering_Diagnostic.unity.");
    }

    [MenuItem("MarineDigitalTwin/V3.7 Audit All Renderers & Shaders")]
    public static void AuditAllRenderersAndShaders()
    {
        int brokenMaterials = 0;
        string[] matGuids = AssetDatabase.FindAssets("t:Material", new[] { "Assets" });
        foreach (string guid in matGuids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) continue;
            Shader s = mat.shader;
            if (s == null || !s.isSupported || s.name == "Hidden/InternalErrorShader")
            {
                brokenMaterials++;
                Debug.LogError($"[V3.7 Audit] Broken/unsupported shader on material '{path}' (shader='{(s != null ? s.name : "NULL")}')");
            }
        }

        string[] customShaders = { "Custom/LightweightOcean", "Custom/SandySeabedCaustics", "Universal Render Pipeline/Lit", "Universal Render Pipeline/Simple Lit", "Universal Render Pipeline/Unlit", "Universal Render Pipeline/Particles/Unlit" };
        foreach (string shaderName in customShaders)
        {
            Shader s = Shader.Find(shaderName);
            bool ok = s != null && s.isSupported && s.name != "Hidden/InternalErrorShader";
            if (!ok)
            {
                Debug.LogError($"[V3.7 Audit] Shader check FAILED: {shaderName}");
            }
            else
            {
                Debug.Log($"[V3.7 Audit] Shader OK: {shaderName} (passCount={s.passCount})");
            }
        }

        string activeRp = GraphicsSettings.currentRenderPipeline != null
            ? GraphicsSettings.currentRenderPipeline.GetType().Name + " (" + GraphicsSettings.currentRenderPipeline.name + ")"
            : "NULL (Built-in)";
        Debug.Log($"[V3.7 Audit] Active Pipeline: {activeRp}, QualityLevel: {QualitySettings.names[QualitySettings.GetQualityLevel()]}, Total Materials: {matGuids.Length}, Broken Materials: {brokenMaterials}");
    }

    private static void EnsureUrpActive()
    {
        UniversalRenderPipelineAsset pcRp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
        if (pcRp != null && GraphicsSettings.defaultRenderPipeline != pcRp)
        {
            GraphicsSettings.defaultRenderPipeline = pcRp;
            EditorUtility.SetDirty(pcRp);
        }
    }

    private static void RefreshDiagnosticSceneWiring()
    {
        if (!File.Exists(DiagnosticScenePath)) return;
        Scene diag = EditorSceneManager.OpenScene(DiagnosticScenePath, OpenSceneMode.Single);
        OceanWaveSurface ows = Object.FindAnyObjectByType<OceanWaveSurface>();
        if (ows != null)
        {
            Material oceanMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/RenderingV37/Ocean/Ocean_V37_Lightweight.mat");
            Material fbMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/RenderingV37/Ocean/Ocean_URP_TransparentFallback.mat");
            if (oceanMat != null)
            {
                ows.oceanSurfaceMaterial = oceanMat;
                ows.GetComponent<MeshRenderer>().sharedMaterial = oceanMat;
            }
            if (fbMat != null) ows.fallbackOceanMaterial = fbMat;
            EditorUtility.SetDirty(ows);
        }
        EditorSceneManager.SaveScene(diag, DiagnosticScenePath);
    }
}
