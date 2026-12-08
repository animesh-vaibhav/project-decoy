using UnityEngine;

/// <summary>
/// GPU-driven Gerstner ocean surface controller. Builds a clean subdivided planar mesh
/// and streams Python wave parameters (_WaveHeight, _WavePeriod, _WaveDirRad, _SimTime)
/// plus Quality Tier controls to Custom/LightweightOcean or an explicit fallback URP material.
/// </summary>
[RequireComponent(typeof(MeshFilter))]
[RequireComponent(typeof(MeshRenderer))]
public class OceanWaveSurface : MonoBehaviour
{
    public AUV_Telemetry_Client telemetryClient;
    public float surfaceSize = 260f;
    public int gridResolution = 32;
    public float seabedY = -75f;
    public bool coastalMode = false;

    [Header("Materials (V3.7 Safe Binding)")]
    public Material oceanSurfaceMaterial;
    public Material fallbackOceanMaterial;

    private Mesh waveMesh;
    private Material oceanMaterial;
    private bool ownsMaterialInstance;
    private bool usesCustomOceanShader;

    private static readonly int PropWaveHeight = Shader.PropertyToID("_WaveHeight");
    private static readonly int PropWavePeriod = Shader.PropertyToID("_WavePeriod");
    private static readonly int PropWaveDirRad = Shader.PropertyToID("_WaveDirRad");
    private static readonly int PropSimTime = Shader.PropertyToID("_SimTime");
    private static readonly int PropGlobalOceanTime = Shader.PropertyToID("_GlobalOceanTime");
    private static readonly int PropSeabedY = Shader.PropertyToID("_SeabedY");
    private static readonly int PropCaustics = Shader.PropertyToID("_CausticsStrength");
    private static readonly int PropShallowCol = Shader.PropertyToID("_ShallowColor");
    private static readonly int PropDeepCol = Shader.PropertyToID("_DeepColor");
    private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");

    void Start()
    {
        BuildGridMesh();
        ApplyOceanMaterial();
    }

    void OnDestroy()
    {
        if (ownsMaterialInstance && oceanMaterial != null)
        {
            Destroy(oceanMaterial);
            oceanMaterial = null;
        }
        if (waveMesh != null)
        {
            Destroy(waveMesh);
            waveMesh = null;
        }
    }

    public void SetQualityTier(int tier)
    {
        // 0 = Low (iGPU fast default), 1 = Medium, 2 = High
        int targetRes = tier == 0 ? 32 : (tier == 1 ? 56 : 76);
        if (targetRes != gridResolution)
        {
            gridResolution = targetRes;
            BuildGridMesh();
        }
        if (oceanMaterial != null && usesCustomOceanShader)
        {
            oceanMaterial.SetFloat(PropCaustics, tier == 0 ? 0.25f : (tier == 1 ? 0.55f : 0.85f));
        }
    }

    private void BuildGridMesh()
    {
        if (waveMesh != null)
        {
            Destroy(waveMesh);
        }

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
        if (ownsMaterialInstance && oceanMaterial != null)
        {
            Destroy(oceanMaterial);
            oceanMaterial = null;
            ownsMaterialInstance = false;
        }

        Material sourceMat = oceanSurfaceMaterial != null ? oceanSurfaceMaterial : mr.sharedMaterial;
        Shader customShader = Shader.Find("Custom/LightweightOcean");

        if (sourceMat != null && sourceMat.shader != null && sourceMat.shader.isSupported &&
            sourceMat.shader.name == "Custom/LightweightOcean")
        {
            oceanMaterial = new Material(sourceMat) { name = sourceMat.name + "_Runtime" };
            ownsMaterialInstance = true;
            usesCustomOceanShader = true;
        }
        else if (customShader != null && customShader.isSupported)
        {
            oceanMaterial = new Material(customShader) { name = "LightweightOcean_Runtime" };
            ownsMaterialInstance = true;
            usesCustomOceanShader = true;
        }
        else if (fallbackOceanMaterial != null && fallbackOceanMaterial.shader != null && fallbackOceanMaterial.shader.isSupported)
        {
            oceanMaterial = new Material(fallbackOceanMaterial) { name = fallbackOceanMaterial.name + "_Runtime" };
            ownsMaterialInstance = true;
            usesCustomOceanShader = false;
        }
        else if (sourceMat != null && sourceMat.shader != null && sourceMat.shader.isSupported)
        {
            oceanMaterial = new Material(sourceMat) { name = sourceMat.name + "_Runtime" };
            ownsMaterialInstance = true;
            usesCustomOceanShader = false;
        }
        else
        {
            Shader urpFallback = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
            if (urpFallback != null && urpFallback.isSupported)
            {
                oceanMaterial = new Material(urpFallback) { name = "Ocean_URP_Fallback_Runtime" };
                ownsMaterialInstance = true;
                usesCustomOceanShader = false;
                if (oceanMaterial.HasProperty(PropBaseColor))
                {
                    oceanMaterial.SetColor(PropBaseColor, coastalMode
                        ? new Color(0.12f, 0.56f, 0.64f, 0.80f)
                        : new Color(0.05f, 0.28f, 0.42f, 0.88f));
                }
                mr.sharedMaterial = oceanMaterial;
            }
            return;
        }

        if (usesCustomOceanShader)
        {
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
        }

        mr.sharedMaterial = oceanMaterial;
    }

    void Update()
    {
        if (oceanMaterial == null) return;

        Shader.SetGlobalFloat(PropGlobalOceanTime, Time.time);
        if (!usesCustomOceanShader) return;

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
