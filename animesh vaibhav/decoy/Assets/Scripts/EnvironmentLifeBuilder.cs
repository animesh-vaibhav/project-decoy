using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// V4.2 Lightweight procedural underwater biome builder (free, GPU-instanced, Radeon 860M friendly).
/// Builds multi-frond curved kelp/seagrass, branching/dome corals, fluted shells, and faceted boulders
/// cleanly grounded on the local seabed plane across Coastal (11m), Normal (75m), and Deep (120m) scenes.
/// </summary>
public static class EnvironmentLifeBuilder
{
    public static void BuildCoastalBiome(Transform parent)
    {
        ClearChildren(parent);
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        Material matKelp = MakeInstancedMat(lit, new Color(0.20f, 0.58f, 0.34f), 0.24f, 0.0f);
        Material matSeagrass = MakeInstancedMat(lit, new Color(0.28f, 0.62f, 0.36f), 0.20f, 0.0f);
        Material matCoralWarm = MakeInstancedMat(lit, new Color(0.84f, 0.44f, 0.35f), 0.22f, 0.0f);
        Material matCoralOchre = MakeInstancedMat(lit, new Color(0.86f, 0.66f, 0.32f), 0.24f, 0.0f);
        Material matCoralTeal = MakeInstancedMat(lit, new Color(0.30f, 0.62f, 0.58f), 0.28f, 0.0f);
        Material matShell = MakeInstancedMat(lit, new Color(0.92f, 0.87f, 0.78f), 0.42f, 0.04f);
        Material matRock = MakeInstancedMat(lit, new Color(0.44f, 0.42f, 0.38f), 0.14f, 0.02f);
        Material matPebble = MakeInstancedMat(lit, new Color(0.56f, 0.52f, 0.46f), 0.20f, 0.02f);

        Mesh tuftMesh = BuildKelpTuftMesh(0.95f, 0.16f, 4);
        Mesh grassMesh = BuildKelpTuftMesh(0.46f, 0.09f, 5);
        Mesh branchCoralMesh = BuildBranchingCoralMesh();
        Mesh brainCoralMesh = BuildDomeCoralMesh();
        Mesh shellMesh = BuildScallopShellMesh();
        Mesh rockMeshA = BuildFacetedRockMesh(17);
        Mesh rockMeshB = BuildFacetedRockMesh(43);

        const float yFloor = -11.0f;

        // 1. Landmark Reef Pinnacles matching Python COASTAL_ROCKS obstacle avoidance coordinates (Unity X=East, Z=North)
        Vector3[] landmarkReefs =
        {
            new Vector3(-6.2f, yFloor, 5.4f),
            new Vector3(7.4f, yFloor, 8.2f),
            new Vector3(-10.5f, yFloor, -4.8f),
            new Vector3(5.8f, yFloor, -7.2f),
            new Vector3(13.2f, yFloor, 2.8f),
        };
        for (int r = 0; r < landmarkReefs.Length; r++)
        {
            CreateMeshObject($"Coastal_Reef_Pinnacle_{r}", parent, r % 2 == 0 ? rockMeshA : rockMeshB, matRock,
                landmarkReefs[r] + new Vector3(0f, 0.52f, 0f),
                Quaternion.Euler(0f, r * 67f, 0f),
                new Vector3(1.55f, 1.35f, 1.45f));
            // Encrust reef base with coral + swaying kelp
            CreateMeshObject($"Reef_Coral_{r}", parent, brainCoralMesh, r % 2 == 0 ? matCoralWarm : matCoralOchre,
                landmarkReefs[r] + new Vector3(0.75f, 0.04f, -0.55f),
                Quaternion.Euler(0f, r * 52f, 0f),
                Vector3.one * 0.85f);
            AddSwayingPlant($"Reef_Kelp_{r}", parent, tuftMesh, matKelp,
                landmarkReefs[r] + new Vector3(-0.75f, 0.0f, 0.65f), 0.95f, r);
        }

        // 2. Full visible seabed population (~165 golden-angle organic clusters across radius 2.5m..28m)
        const float goldenAngle = 2.3999632f;
        for (int i = 0; i < 165; i++)
        {
            float frac = (i + 0.5f) / 165f;
            float rad = 2.4f + Mathf.Sqrt(frac) * 25.5f;
            float ang = i * goldenAngle + 0.19f * Mathf.Sin(i * 1.7f);
            float x = Mathf.Cos(ang) * rad;
            float z = Mathf.Sin(ang) * rad;
            Vector3 p = new Vector3(x, yFloor, z);
            float yaw = (i * 53.7f) % 360f;
            int kind = i % 10;

            if (kind == 0 || kind == 3)
            {
                float sc = 0.72f + (i % 4) * 0.20f;
                AddSwayingPlant($"Coastal_Kelp_Tuft_{i}", parent, tuftMesh, matKelp, p, sc, i);
            }
            else if (kind == 1 || kind == 6 || kind == 8)
            {
                float sc = 0.65f + (i % 3) * 0.22f;
                AddSwayingPlant($"Coastal_Seagrass_{i}", parent, grassMesh, matSeagrass, p, sc, i);
            }
            else if (kind == 2)
            {
                Material cMat = (i % 6 == 2) ? matCoralWarm : matCoralTeal;
                CreateMeshObject($"Coastal_BranchCoral_{i}", parent, branchCoralMesh, cMat,
                    p, Quaternion.Euler(0f, yaw, 0f), Vector3.one * (0.45f + (i % 3) * 0.14f));
            }
            else if (kind == 4)
            {
                Material dMat = (i % 4 == 0) ? matCoralOchre : matCoralWarm;
                CreateMeshObject($"Coastal_DomeCoral_{i}", parent, brainCoralMesh, dMat,
                    p, Quaternion.Euler(0f, yaw, 0f), Vector3.one * (0.42f + (i % 3) * 0.16f));
            }
            else if (kind == 5 || kind == 9)
            {
                CreateMeshObject($"Coastal_Shell_{i}", parent, shellMesh, matShell,
                    p + new Vector3(0f, 0.015f, 0f),
                    Quaternion.Euler(0f, yaw, (i % 2 == 0) ? 4f : -5f),
                    Vector3.one * (0.28f + (i % 3) * 0.08f));
            }
            else
            {
                bool largeOutcrop = (i % 21 == 7);
                Vector3 scale = largeOutcrop
                    ? new Vector3(0.95f, 0.55f, 0.85f)
                    : new Vector3(0.24f + (i % 3) * 0.08f, 0.12f, 0.22f + (i % 2) * 0.06f);
                CreateMeshObject(largeOutcrop ? $"Coastal_Rock_{i}" : $"Coastal_Pebble_{i}",
                    parent, (i % 2 == 0) ? rockMeshA : rockMeshB, largeOutcrop ? matRock : matPebble,
                    p + new Vector3(0f, scale.y * 0.35f, 0f),
                    Quaternion.Euler(0f, yaw, 0f), scale);
            }
        }
    }

    public static void BuildNormalSeaBiome(Transform parent)
    {
        ClearChildren(parent);
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        Material matStone = MakeInstancedMat(lit, new Color(0.20f, 0.27f, 0.32f), 0.18f, 0.02f);
        Material matDeepKelp = MakeInstancedMat(lit, new Color(0.11f, 0.34f, 0.28f), 0.22f, 0.0f);
        Material matFanCoral = MakeInstancedMat(lit, new Color(0.32f, 0.46f, 0.58f), 0.28f, 0.0f);

        Mesh rockA = BuildFacetedRockMesh(31);
        Mesh rockB = BuildFacetedRockMesh(59);
        Mesh kelpMesh = BuildKelpTuftMesh(0.85f, 0.14f, 4);
        Mesh fanCoral = BuildBranchingCoralMesh();

        const float yFloor = -75.0f;
        const float goldenAngle = 2.3999632f;
        for (int i = 0; i < 72; i++)
        {
            float frac = (i + 0.5f) / 72f;
            float rad = 3.5f + Mathf.Sqrt(frac) * 27.5f;
            float ang = i * goldenAngle;
            Vector3 p = new Vector3(Mathf.Cos(ang) * rad, yFloor, Mathf.Sin(ang) * rad);
            float yaw = (i * 41f) % 360f;
            int kind = i % 5;

            if (kind == 0 || kind == 3)
            {
                Vector3 scale = (kind == 0) ? new Vector3(1.45f, 0.72f, 1.15f) : new Vector3(0.45f, 0.24f, 0.40f);
                CreateMeshObject($"Pelagic_Stone_{i}", parent, (i % 2 == 0) ? rockA : rockB, matStone,
                    p + new Vector3(0f, scale.y * 0.35f, 0f), Quaternion.Euler(0f, yaw, 0f), scale);
            }
            else if (kind == 1 || kind == 4)
            {
                AddSwayingPlant($"Pelagic_Kelp_{i}", parent, kelpMesh, matDeepKelp, p, 0.78f + (i % 3) * 0.15f, i);
            }
            else
            {
                CreateMeshObject($"Pelagic_SeaFan_{i}", parent, fanCoral, matFanCoral,
                    p, Quaternion.Euler(0f, yaw, 0f), Vector3.one * 0.62f);
            }
        }
    }

    public static void BuildDeepOceanBiome(Transform parent)
    {
        ClearChildren(parent);
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        Material basalt = MakeInstancedMat(lit, new Color(0.12f, 0.16f, 0.22f), 0.16f, 0.05f);
        Material chimneyMat = MakeInstancedMat(lit, new Color(0.16f, 0.19f, 0.24f), 0.22f, 0.08f);
        Material ventBioGlow = MakeInstancedMat(lit, new Color(0.14f, 0.56f, 0.62f), 0.35f, 0.0f);
        ventBioGlow.EnableKeyword("_EMISSION");
        ventBioGlow.SetColor("_EmissionColor", new Color(0.05f, 0.26f, 0.32f));

        Mesh rockA = BuildFacetedRockMesh(71);
        Mesh rockB = BuildFacetedRockMesh(89);
        Mesh spireCoral = BuildBranchingCoralMesh();

        const float yFloor = -120.0f;
        const float goldenAngle = 2.3999632f;

        // 8 hydrothermal chimney clusters + abyssal basalt ridges
        for (int v = 0; v < 8; v++)
        {
            float a = v * (Mathf.PI * 2f / 8f) + 0.25f;
            float r = 7.5f + (v % 3) * 5.2f;
            Vector3 vp = new Vector3(Mathf.Cos(a) * r, yFloor, Mathf.Sin(a) * r);
            CreateMeshObject($"Abyssal_Vent_Base_{v}", parent, rockA, basalt,
                vp + new Vector3(0f, 0.55f, 0f), Quaternion.Euler(0f, v * 48f, 0f), new Vector3(1.65f, 1.0f, 1.45f));
            var chimney = CreatePrimitive("Abyssal_Vent_Chimney_" + v, PrimitiveType.Cylinder, parent,
                vp + new Vector3(0f, 1.55f, 0f), Vector3.zero, new Vector3(0.68f, 1.45f, 0.68f), chimneyMat);
            CreatePrimitive("Abyssal_Vent_BioRim_" + v, PrimitiveType.Sphere, chimney.transform,
                new Vector3(0f, 0.94f, 0f), Vector3.zero, new Vector3(0.58f, 0.24f, 0.58f), ventBioGlow);
        }

        // Sparse abyssal rock outcrops & mineral tubes across +-30m floor (restraint preserves deep atmosphere)
        for (int i = 0; i < 42; i++)
        {
            float frac = (i + 0.5f) / 42f;
            float rad = 4.2f + Mathf.Sqrt(frac) * 26.5f;
            float ang = i * goldenAngle;
            Vector3 p = new Vector3(Mathf.Cos(ang) * rad, yFloor, Mathf.Sin(ang) * rad);
            if (i % 4 == 0)
            {
                CreateMeshObject($"Abyssal_TubeCluster_{i}", parent, spireCoral, ventBioGlow,
                    p, Quaternion.Euler(0f, i * 44f, 0f), Vector3.one * 0.52f);
            }
            else
            {
                float h = (i % 3 == 0) ? 0.65f : 0.28f;
                CreateMeshObject($"Abyssal_Basalt_{i}", parent, (i % 2 == 0) ? rockA : rockB, basalt,
                    p + new Vector3(0f, h * 0.35f, 0f), Quaternion.Euler(0f, i * 37f, 0f),
                    new Vector3(0.75f + (i % 3) * 0.35f, h, 0.68f + (i % 2) * 0.32f));
            }
        }
    }

    private static void ClearChildren(Transform parent)
    {
        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            Object.Destroy(parent.GetChild(i).gameObject);
        }
    }

    private static Material MakeInstancedMat(Shader shader, Color baseCol, float smoothness, float metallic)
    {
        Material m = new Material(shader);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseCol);
        else m.color = baseCol;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        m.enableInstancing = true;
        return m;
    }

    private static GameObject CreatePrimitive(string name, PrimitiveType pType, Transform parent, Vector3 pos, Vector3 rotDeg, Vector3 scale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(pType);
        go.name = name;
        Object.Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(rotDeg);
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    private static GameObject CreateMeshObject(string name, Transform parent, Mesh mesh, Material mat, Vector3 pos, Quaternion rot, Vector3 scale)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.transform.localScale = scale;
        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    private static void AddSwayingPlant(string name, Transform parent, Mesh mesh, Material mat, Vector3 pos, float uniformScale, int phaseSeed)
    {
        GameObject go = CreateMeshObject(name, parent, mesh, mat, pos, Quaternion.Euler(0f, (phaseSeed * 49f) % 360f, 0f), Vector3.one * uniformScale);
        var sway = go.AddComponent<KelpSwayBehaviour>();
        sway.phaseOffset = phaseSeed * 0.71f;
        sway.baseYawDeg = (phaseSeed * 49f) % 360f;
    }

    /// <summary>Multi-blade curved ribbon kelp tuft (zero straight rigid sticks; root anchored cleanly at y=0).</summary>
    private static Mesh BuildKelpTuftMesh(float height, float maxHalfWidth, int bladeCount)
    {
        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var tris = new List<int>();
        const int segs = 7;

        for (int b = 0; b < bladeCount; b++)
        {
            float az = b * (Mathf.PI * 2f / bladeCount) + 0.35f;
            float lean = 0.16f + (b % 3) * 0.08f;
            float bH = height * (0.72f + 0.28f * ((b % 3) / 2f));
            for (int face = 0; face < 2; face++)
            {
                int baseV = verts.Count;
                float nSign = face == 0 ? 1f : -1f;
                for (int s = 0; s <= segs; s++)
                {
                    float t = (float)s / segs;
                    float w = maxHalfWidth * Mathf.Sin(Mathf.Clamp01(t * 0.85f + 0.12f) * Mathf.PI) * (1f - 0.55f * t);
                    float swayOut = lean * t * t * bH + 0.045f * Mathf.Sin(t * 5.2f);
                    Vector3 center = new Vector3(Mathf.Cos(az) * swayOut, t * bH, Mathf.Sin(az) * swayOut);
                    Vector3 tan = new Vector3(-Mathf.Sin(az), 0f, Mathf.Cos(az));
                    float twist = 0.35f * t;
                    Vector3 side = Vector3.Slerp(tan, new Vector3(Mathf.Cos(az), 0f, Mathf.Sin(az)), twist * 0.4f) * w;

                    verts.Add(center - side);
                    verts.Add(center + side);
                    Vector3 nrm = Vector3.Cross(Vector3.up, side).normalized * nSign;
                    if (nrm.sqrMagnitude < 1e-4f) nrm = Vector3.forward * nSign;
                    norms.Add(nrm);
                    norms.Add(nrm);
                }

                for (int s = 0; s < segs; s++)
                {
                    int i0 = baseV + s * 2;
                    int i1 = i0 + 1;
                    int i2 = i0 + 2;
                    int i3 = i0 + 3;
                    if (face == 0)
                    {
                        tris.Add(i0); tris.Add(i2); tris.Add(i1);
                        tris.Add(i1); tris.Add(i2); tris.Add(i3);
                    }
                    else
                    {
                        tris.Add(i0); tris.Add(i1); tris.Add(i2);
                        tris.Add(i1); tris.Add(i3); tris.Add(i2);
                    }
                }
            }
        }

        Mesh m = new Mesh { name = "ProceduralKelpTuft" };
        m.SetVertices(verts);
        m.SetNormals(norms);
        m.SetTriangles(tris, 0);
        m.RecalculateBounds();
        return m;
    }

    private static Mesh BuildBranchingCoralMesh()
    {
        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var tris = new List<int>();
        // 5 organically angled forked coral branches rising from a compact basal stem
        float[] branchAngles = { 0f, 1.3f, 2.5f, 3.8f, 5.1f };
        for (int b = 0; b < branchAngles.Length; b++)
        {
            float a = branchAngles[b];
            float tilt = 0.24f + (b % 2) * 0.14f;
            float h = 0.58f + (b % 3) * 0.14f;
            AddTaperedTube(verts, norms, tris, Vector3.zero,
                new Vector3(Mathf.Cos(a) * tilt, h, Mathf.Sin(a) * tilt), 0.065f, 0.022f, 6);
            Vector3 mid = new Vector3(Mathf.Cos(a) * tilt * 0.55f, h * 0.55f, Mathf.Sin(a) * tilt * 0.55f);
            AddTaperedTube(verts, norms, tris, mid,
                mid + new Vector3(Mathf.Cos(a + 0.55f) * 0.18f, 0.22f, Mathf.Sin(a + 0.55f) * 0.18f), 0.042f, 0.016f, 5);
        }
        Mesh m = new Mesh { name = "ProceduralBranchCoral" };
        m.SetVertices(verts);
        m.SetNormals(norms);
        m.SetTriangles(tris, 0);
        m.RecalculateBounds();
        return m;
    }

    private static Mesh BuildDomeCoralMesh()
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        const int rings = 6, sectors = 12;
        for (int r = 0; r <= rings; r++)
        {
            float phi = (float)r / rings * (Mathf.PI * 0.52f);
            float y = Mathf.Sin(phi) * 0.42f;
            float ringR = Mathf.Cos(phi) * 0.55f;
            for (int s = 0; s <= sectors; s++)
            {
                float th = (float)s / sectors * Mathf.PI * 2f;
                float ridge = 1.0f + 0.09f * Mathf.Sin(th * 6f) * Mathf.Cos(phi * 3f);
                verts.Add(new Vector3(Mathf.Cos(th) * ringR * ridge, Mathf.Max(0f, y * ridge), Mathf.Sin(th) * ringR * ridge));
            }
        }
        for (int r = 0; r < rings; r++)
        {
            for (int s = 0; s < sectors; s++)
            {
                int i0 = r * (sectors + 1) + s;
                int i1 = i0 + 1;
                int i2 = i0 + sectors + 1;
                int i3 = i2 + 1;
                tris.Add(i0); tris.Add(i2); tris.Add(i1);
                tris.Add(i1); tris.Add(i2); tris.Add(i3);
            }
        }
        Mesh m = new Mesh { name = "ProceduralDomeCoral" };
        m.SetVertices(verts);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    private static Mesh BuildScallopShellMesh()
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        const int ribs = 14;
        // Upper shell valve only (resting cleanly on sand with non-zero upward curvature normals)
        verts.Add(new Vector3(0f, 0.03f, -0.05f));
        for (int i = 0; i <= ribs; i++)
        {
            float t = (float)i / ribs;
            float ang = (t - 0.5f) * 1.9f;
            float r = 0.55f + 0.08f * Mathf.Cos(ang);
            float wave = 0.045f * Mathf.Sin(t * Mathf.PI * 9f);
            float arch = 0.14f * Mathf.Sin(t * Mathf.PI);
            verts.Add(new Vector3(Mathf.Sin(ang) * r, arch + wave, Mathf.Cos(ang) * r * 0.85f));
        }
        for (int i = 1; i <= ribs; i++)
        {
            tris.Add(0); tris.Add(i); tris.Add(i + 1);
        }
        Mesh m = new Mesh { name = "ProceduralScallopShell" };
        m.SetVertices(verts);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        SanitizeNormals(m);
        m.RecalculateBounds();
        return m;
    }

    private static void SanitizeNormals(Mesh m)
    {
        Vector3[] ns = m.normals;
        if (ns == null || ns.Length == 0) return;
        for (int i = 0; i < ns.Length; i++)
        {
            if (ns[i].sqrMagnitude < 1e-4f || float.IsNaN(ns[i].x))
                ns[i] = Vector3.up;
            else
                ns[i] = ns[i].normalized;
        }
        m.normals = ns;
    }

    private static Mesh BuildFacetedRockMesh(int seed)
    {
        Mesh tmp = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
        Mesh m = new Mesh { name = $"ProceduralRock_{seed}" };
        Vector3[] srcV = tmp != null ? tmp.vertices : new Mesh().vertices;
        int[] srcT = tmp != null ? tmp.triangles : new int[0];
        if (srcV.Length == 0) return BuildDomeCoralMesh();

        Vector3[] outV = new Vector3[srcV.Length];
        for (int i = 0; i < srcV.Length; i++)
        {
            Vector3 p = srcV[i];
            float n = 0.82f + 0.18f * Mathf.Sin(p.x * 4.3f + seed) * Mathf.Cos(p.z * 3.9f - seed * 0.5f)
                           + 0.10f * Mathf.Cos(p.y * 5.7f + seed * 1.3f);
            outV[i] = p * n;
        }
        m.vertices = outV;
        m.triangles = srcT;
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    private static void AddTaperedTube(
        List<Vector3> verts, List<Vector3> norms, List<int> tris,
        Vector3 start, Vector3 end, float r0, float r1, int sides)
    {
        Vector3 axis = (end - start).normalized;
        Vector3 orthoA = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
        Vector3 orthoB = Vector3.Cross(axis, orthoA).normalized;
        int baseIdx = verts.Count;
        for (int ring = 0; ring <= 1; ring++)
        {
            Vector3 c = ring == 0 ? start : end;
            float r = ring == 0 ? r0 : r1;
            for (int s = 0; s <= sides; s++)
            {
                float a = (float)s / sides * Mathf.PI * 2f;
                Vector3 dir = Mathf.Cos(a) * orthoA + Mathf.Sin(a) * orthoB;
                verts.Add(c + dir * r);
                norms.Add(dir);
            }
        }
        for (int s = 0; s < sides; s++)
        {
            int i0 = baseIdx + s;
            int i1 = i0 + 1;
            int i2 = i0 + sides + 1;
            int i3 = i2 + 1;
            tris.Add(i0); tris.Add(i2); tris.Add(i1);
            tris.Add(i1); tris.Add(i2); tris.Add(i3);
        }
    }
}

/// <summary>Zero-allocation sinusoidal ocean current sway for seabed plant tufts.</summary>
public class KelpSwayBehaviour : MonoBehaviour
{
    public float phaseOffset;
    public float baseYawDeg;

    void Update()
    {
        float t = Time.time * 1.15f + phaseOffset;
        transform.localRotation = Quaternion.Euler(
            4.2f * Mathf.Sin(t),
            baseYawDeg,
            3.5f * Mathf.Cos(t * 0.85f));
    }
}
