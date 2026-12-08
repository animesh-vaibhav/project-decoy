using UnityEngine;

/// <summary>
/// GPU-driven Gerstner ocean surface controller. Builds a clean subdivided planar mesh
/// and streams Python wave parameters (_WaveHeight, _WavePeriod, _WaveDirRad, _SimTime)
/// plus Quality Tier controls directly to Custom/LightweightOcean.
/// </summary>
[RequireComponent(typeof(MeshFilter))]
[RequireComponent(typeof(MeshRenderer))]
public class OceanWaveSurface : MonoBehaviour
{
    public AUV_Telemetry_Client telemetryClient;
    public float surfaceSize = 260f;
    public int gridResolution = 56;
    public float seabedY = -75f;
    public bool coastalMode = false;

    private Mesh waveMesh;
    private Material oceanMaterial;

    private static readonly int PropWaveHeight = Shader.PropertyToID("_WaveHeight");
    private static readonly int PropWavePeriod = Shader.PropertyToID("_WavePeriod");
    private static readonly int PropWaveDirRad = Shader.PropertyToID("_WaveDirRad");
    private static readonly int PropSimTime = Shader.PropertyToID("_SimTime");
    private static readonly int PropSeabedY = Shader.PropertyToID("_SeabedY");
    private static readonly int PropCaustics = Shader.PropertyToID("_CausticsStrength");
    private static readonly int PropShallowCol = Shader.PropertyToID("_ShallowColor");
    private static readonly int PropDeepCol = Shader.PropertyToID("_DeepColor");

    void Start()
    {
        BuildGridMesh();
        ApplyOceanMaterial();
    }

    public void SetQualityTier(int tier)
    {
        // 0 = Low (HP iGPU fast), 1 = Medium (default), 2 = High
        int targetRes = tier == 0 ? 32 : (tier == 1 ? 56 : 76);
        if (targetRes != gridResolution)
        {
            gridResolution = targetRes;
            BuildGridMesh();
        }
        if (oceanMaterial != null)
        {
            oceanMaterial.SetFloat(PropCaustics, tier == 0 ? 0.25f : (tier == 1 ? 0.55f : 0.85f));
        }
    }

    private void BuildGridMesh()
    {
        waveMesh = new Mesh { name = "Gerstner_Ocean_Surface" };
        int n = Mathf.Clamp(gridResolution, 24, 96);
        int vertCount = (n + 1) * (n + 1);
        Vector3[] verts = new Vector3[vertCount];
        Vector3[] norms = new Vector3[vertCount];
        Vector2[] uvs = new Vector2[vertCount];
        int[] tris = new int[n * n * 6];

        for (int iz = 0; iz <= n; iz++)
        {
            for (int ix = 0; ix <= n; ix++)
            {
                int idx = iz * (n + 1) + ix;
                float fx = (float)ix / n;
                float fz = (float)iz / n;
                verts[idx] = new Vector3((fx - 0.5f) * surfaceSize, 0f, (fz - 0.5f) * surfaceSize);
                norms[idx] = Vector3.up;
                uvs[idx] = new Vector2(fx * 8f, fz * 8f);
            }
        }

        int t = 0;
        for (int iz = 0; iz < n; iz++)
        {
            for (int ix = 0; ix < n; ix++)
            {
                int a = iz * (n + 1) + ix;
                int b = a + n + 1;
                tris[t++] = a; tris[t++] = b; tris[t++] = a + 1;
                tris[t++] = a + 1; tris[t++] = b; tris[t++] = b + 1;
            }
        }

        waveMesh.vertices = verts;
        waveMesh.normals = norms;
        waveMesh.uv = uvs;
        waveMesh.triangles = tris;
        waveMesh.bounds = new Bounds(Vector3.zero, new Vector3(surfaceSize, 12f, surfaceSize));
        GetComponent<MeshFilter>().sharedMesh = waveMesh;
        transform.localScale = Vector3.one;
    }

    private void ApplyOceanMaterial()
    {
        MeshRenderer mr = GetComponent<MeshRenderer>();
        Shader shader = Shader.Find("Custom/LightweightOcean");
        if (shader == null)
        {
            oceanMaterial = mr.sharedMaterial;
            return;
        }
        oceanMaterial = new Material(shader);
        oceanMaterial.SetFloat(PropSeabedY, seabedY);
        oceanMaterial.SetFloat(PropCaustics, coastalMode ? 0.72f : 0.45f);
        if (coastalMode)
        {
            oceanMaterial.SetColor(PropShallowCol, new Color(0.14f, 0.72f, 0.76f, 0.76f));
            oceanMaterial.SetColor(PropDeepCol, new Color(0.05f, 0.34f, 0.48f, 0.86f));
        }
        else
        {
            oceanMaterial.SetColor(PropShallowCol, new Color(0.08f, 0.54f, 0.65f, 0.84f));
            oceanMaterial.SetColor(PropDeepCol, new Color(0.02f, 0.14f, 0.28f, 0.90f));
        }
        mr.sharedMaterial = oceanMaterial;
    }

    void Update()
    {
        if (oceanMaterial == null) return;

        float waveH = telemetryClient != null ? telemetryClient.WaveHeight : 0.6f;
        float waveT = telemetryClient != null ? telemetryClient.WavePeriod : 6.5f;
        float waveDirDeg = telemetryClient != null ? telemetryClient.WaveDirectionDeg : 45f;

        oceanMaterial.SetFloat(PropWaveHeight, waveH);
        oceanMaterial.SetFloat(PropWavePeriod, Mathf.Max(1.2f, waveT));
        oceanMaterial.SetFloat(PropWaveDirRad, waveDirDeg * Mathf.Deg2Rad);
        oceanMaterial.SetFloat(PropSimTime, Time.time);
        oceanMaterial.SetFloat(PropSeabedY, seabedY);
    }
}
