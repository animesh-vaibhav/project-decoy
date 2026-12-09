using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class V42LiveVerify
{
    public static async Task<string> SwitchAndSettle(string sceneName, bool patrol, bool sonarUp, bool searchLight, int tabIdx, int delayMs)
    {
        var mgr = SimulationSessionManager.Instance;
        if (mgr == null) return "ERR: No SimulationSessionManager";

        if (SceneManager.GetActiveScene().name != sceneName)
        {
            mgr.SwitchEnvironmentScene(sceneName);
            await Task.Delay(1400);
        }

        var client = UnityEngine.Object.FindAnyObjectByType<AUV_Telemetry_Client>();
        var hud = UnityEngine.Object.FindAnyObjectByType<AUVDashboardController>();
        var rig = UnityEngine.Object.FindAnyObjectByType<AUVVisualRig>();

        if (hud != null)
        {
            hud.SelectTab(tabIdx);
            if (patrol) hud.SetPathMode("patrol");
            else hud.SetPathMode("waypoint");
        }
        if (client != null)
        {
            client.SetControllerMode("pinn");
            client.SetVerticalSonarMode(sonarUp);
        }
        if (rig != null)
        {
            rig.SetLightingToggles(true, true, true, searchLight, 1.0f);
        }

        await Task.Delay(delayMs);

        var snap = client != null ? client.GetSnapshot() : default;
        float fps = 1f / Mathf.Max(0.001f, Time.unscaledDeltaTime);
        GameObject biome = GameObject.Find("V42_Coastal_Biome") ?? GameObject.Find("V42_NormalSea_Biome") ?? GameObject.Find("V42_Deep_Biome");
        int bCount = biome != null ? biome.transform.childCount : 0;
        int obsCount = biome != null ? biome.GetComponentsInChildren<Collider>(true).Length : 0;
        return $"scene={SceneManager.GetActiveScene().name} conn={snap.connected} path={snap.pathMode} wp={snap.pathWaypointIndex}/{snap.pathWaypointCount} tgt=({snap.targetNedPosition.x:F1},{snap.targetNedPosition.y:F1},{snap.targetNedPosition.z:F1}) pos=({snap.nedPosition.x:F2},{snap.nedPosition.y:F2},{snap.nedPosition.z:F2}) pitch={snap.nedEulerRad.y * Mathf.Rad2Deg:F1}deg vert={snap.verticalSonarMode} onnx={snap.onnxInferenceMs:F2}ms biome={bCount}(obsCol={obsCount}) fps={fps:F0}";
    }

    public static Task<string> RunCoastal() => SwitchAndSettle("CoastalShowcase", true, false, true, 0, 4500);
    public static Task<string> RunNormalBiome() => SwitchAndSettle("SampleScene", true, false, true, 0, 4500);
    public static Task<string> RunNormalSonarUp() => SwitchAndSettle("SampleScene", false, true, true, 2, 5000);
    public static Task<string> RunDeep() => SwitchAndSettle("DeepUnderwater", false, false, true, 1, 3500);
    public static Task<string> RunInspection() => SwitchAndSettle("EngineeringInspection", false, false, false, 3, 2500);

    public static async Task<string> InspectCoastalObjects()
    {
        var mgr = SimulationSessionManager.Instance;
        if (mgr != null && SceneManager.GetActiveScene().name != "CoastalShowcase")
        {
            mgr.SwitchEnvironmentScene("CoastalShowcase");
            await Task.Delay(1500);
        }
        var sb = new System.Text.StringBuilder();
        foreach (var g in UnityEngine.Object.FindObjectsByType<GameObject>())
        {
            if (g.transform.parent == null) sb.Append($"[Root:{g.name} p={g.transform.position}] ");
        }
        foreach (var l in UnityEngine.Object.FindObjectsByType<Light>())
            sb.Append($"[L:{l.name} t={l.type} i={l.intensity:F1} fl={l.flare?.name}] ");
        foreach (var ps in UnityEngine.Object.FindObjectsByType<ParticleSystem>())
            sb.Append($"[PS:{ps.name} cnt={ps.particleCount} sz={ps.main.startSize.constantMax:F2} sh={ps.GetComponent<Renderer>()?.sharedMaterial?.shader?.name}] ");
        foreach (var vol in UnityEngine.Object.FindObjectsByType<UnityEngine.Rendering.Volume>())
            sb.Append($"[Vol:{vol.name} prof={vol.sharedProfile?.name}] ");
        return sb.ToString();
    }

    public static string RefreshAssets()
    {
        UnityEditor.AssetDatabase.ImportAsset("Assets/Shaders/SandySeabedCaustics.shader", UnityEditor.ImportAssetOptions.ForceUpdate);
        UnityEditor.AssetDatabase.ImportAsset("Assets/Shaders/LightweightOcean.shader", UnityEditor.ImportAssetOptions.ForceUpdate);
        UnityEditor.AssetDatabase.ImportAsset("Assets/Settings/SampleSceneProfile.asset", UnityEditor.ImportAssetOptions.ForceUpdate);
        UnityEditor.AssetDatabase.Refresh(UnityEditor.ImportAssetOptions.ForceUpdate);
        return "Refreshed shaders, volume profile, and assets cleanly.";
    }
}
