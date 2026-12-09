using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// V4.4 Lightweight procedural underwater biome builder (free, GPU-instanced, Radeon 860M friendly).
/// Populates ALL three underwater scenes across the full visible seabed (+/-32..36m) with organic
/// cluster distributions, multi-blade swaying plants, branching/dome/fan corals, scallop & spiral shells,
/// pebbles, faceted boulders, active obstacle-landmark colliders, and deep-sea floating blue glimmer dots.
/// </summary>
public static class EnvironmentLifeBuilder
{
    public static void BuildCoastalBiome(Transform parent)
    {
        ClearChildren(parent);
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        Material matKelp = MakeInstancedMat(lit, new Color(0.18f, 0.56f, 0.32f), 0.24f, 0.0f);
        Material matSeagrass = MakeInstancedMat(lit, new Color(0.28f, 0.62f, 0.35f), 0.20f, 0.0f);
        Material matBroadPlant = MakeInstancedMat(lit, new Color(0.15f, 0.48f, 0.34f), 0.26f, 0.0f);
        Material matCoralWarm = MakeInstancedMat(lit, new Color(0.84f, 0.43f, 0.34f), 0.24f, 0.0f);
        Material matCoralOchre = MakeInstancedMat(lit, new Color(0.86f, 0.66f, 0.30f), 0.24f, 0.0f);
        Material matCoralTeal = MakeInstancedMat(lit, new Color(0.28f, 0.62f, 0.58f), 0.28f, 0.0f);
        Material matCoralRose = MakeInstancedMat(lit, new Color(0.76f, 0.38f, 0.52f), 0.26f, 0.0f);
        Material matShell = MakeInstancedMat(lit, new Color(0.92f, 0.87f, 0.78f), 0.42f, 0.04f);
        Material matConch = MakeInstancedMat(lit, new Color(0.86f, 0.72f, 0.58f), 0.36f, 0.02f);
        Material matRock = MakeInstancedMat(lit, new Color(0.43f, 0.41f, 0.37f), 0.14f, 0.02f);
        Material matPebble = MakeInstancedMat(lit, new Color(0.56f, 0.52f, 0.46f), 0.20f, 0.02f);

        Mesh tuftMesh = BuildKelpTuftMesh(1.05f, 0.17f, 4);
        Mesh grassMesh = BuildKelpTuftMesh(0.48f, 0.09f, 5);
        Mesh broadPlantMesh = BuildBroadSeaPlantMesh(0.75f, 6);
        Mesh branchCoralMesh = BuildBranchingCoralMesh();
        Mesh brainCoralMesh = BuildDomeCoralMesh();
        Mesh fanCoralMesh = BuildFanCoralMesh();
        Mesh shellMesh = BuildScallopShellMesh();
        Mesh conchMesh = BuildSpiralConchMesh();
        Mesh rockMeshA = BuildFacetedRockMesh(17);
        Mesh rockMeshB = BuildFacetedRockMesh(43);

        const float yFloor = -11.0f;

        // 1. Landmark Reef Pinnacles matching Python COASTAL_ROCKS (Unity X=East, Z=North) with physical obstacle colliders
        Vector3[] landmarkReefs =
        {
            new Vector3(-6.2f, yFloor, 5.4f),
            new Vector3(7.4f, yFloor, 8.2f),
            new Vector3(-10.5f, yFloor, -4.8f),
            new Vector3(5.8f, yFloor, -7.2f),
            new Vector3(13.2f, yFloor, 2.8f),
        };
        float[] landmarkRadii = { 1.45f, 1.45f, 1.55f, 1.45f, 1.45f };
        for (int r = 0; r < landmarkReefs.Length; r++)
        {
            var pinnacle = CreateMeshObject($"Coastal_Reef_Pinnacle_{r}", parent, r % 2 == 0 ? rockMeshA : rockMeshB, matRock,
                landmarkReefs[r] + new Vector3(0f, 0.52f, 0f),
                Quaternion.Euler(0f, r * 67f, 0f),
                new Vector3(1.55f, 1.35f, 1.45f));
            AddObstacleCollider(pinnacle, landmarkRadii[r] * 0.65f);

            CreateMeshObject($"Reef_Coral_{r}", parent, brainCoralMesh, r % 2 == 0 ? matCoralWarm : matCoralOchre,
                landmarkReefs[r] + new Vector3(0.75f, 0.02f, -0.55f), Quaternion.Euler(0f, r * 52f, 0f), Vector3.one * 0.85f);
            AddSwayingPlant($"Reef_Kelp_{r}", parent, tuftMesh, matKelp,
                landmarkReefs[r] + new Vector3(-0.75f, 0.0f, 0.65f), 0.98f, r);
            CreateMeshObject($"Reef_Fan_{r}", parent, fanCoralMesh, matCoralRose,
                landmarkReefs[r] + new Vector3(0.25f, 0.02f, 0.82f), Quaternion.Euler(0f, r * 73f, 0f), Vector3.one * 0.68f);
        }

        // 2. Organic clustered coastal reefs & wide sand-plane distribution across +/-32m (no grid lines, decorative = collider-free)
        Vector2[] clusterCenters =
        {
            new Vector2(-14f, 11f), new Vector2(15f, -11f), new Vector2(-18f, -15f),
            new Vector2(19f, 14f), new Vector2(-3f, 19f), new Vector2(4f, -19f),
            new Vector2(-24f, 2f), new Vector2(24f, -3f), new Vector2(0.5f, 6.5f),
        };
        const float goldenAngle = 2.3999632f;
        const int coastalCount = 265;
        for (int i = 0; i < coastalCount; i++)
        {
            Vector3 p;
            if (i < 135)
            {
                Vector2 c = clusterCenters[i % clusterCenters.Length];
                float cr = 1.2f + ((i * 37) % 100) * 0.052f;
                float ca = (i * 2.13f) + Mathf.Sin(i * 0.9f) * 0.45f;
                p = new Vector3(c.x + Mathf.Cos(ca) * cr, yFloor, c.y + Mathf.Sin(ca) * cr);
            }
            else
            {
                float frac = (i - 135 + 0.5f) / (coastalCount - 135f);
                float rad = 2.6f + Mathf.Sqrt(frac) * 29.5f;
                float ang = i * goldenAngle + 0.24f * Mathf.Sin(i * 1.9f);
                p = new Vector3(Mathf.Cos(ang) * rad, yFloor, Mathf.Sin(ang) * rad);
            }

            float yaw = (i * 53.7f) % 360f;
            int kind = i % 13;

            if (kind == 0 || kind == 5)
            {
                AddSwayingPlant($"Coastal_Kelp_Tuft_{i}", parent, tuftMesh, matKelp, p, 0.72f + (i % 4) * 0.20f, i);
            }
            else if (kind == 1 || kind == 7)
            {
                AddSwayingPlant($"Coastal_Seagrass_{i}", parent, grassMesh, matSeagrass, p, 0.65f + (i % 3) * 0.22f, i);
            }
            else if (kind == 2)
            {
                AddSwayingPlant($"Coastal_BroadPlant_{i}", parent, broadPlantMesh, matBroadPlant, p, 0.70f + (i % 3) * 0.18f, i);
            }
            else if (kind == 3)
            {
                Material cMat = (i % 6 == 3) ? matCoralWarm : matCoralTeal;
                CreateMeshObject($"Coastal_BranchCoral_{i}", parent, branchCoralMesh, cMat,
                    p, Quaternion.Euler(0f, yaw, 0f), Vector3.one * (0.48f + (i % 3) * 0.15f));
            }
            else if (kind == 4)
            {
                Material dMat = (i % 4 == 0) ? matCoralOchre : matCoralWarm;
                CreateMeshObject($"Coastal_DomeCoral_{i}", parent, brainCoralMesh, dMat,
                    p, Quaternion.Euler(0f, yaw, 0f), Vector3.one * (0.44f + (i % 3) * 0.16f));
            }
            else if (kind == 6)
            {
                CreateMeshObject($"Coastal_FanCoral_{i}", parent, fanCoralMesh, (i % 2 == 0) ? matCoralRose : matCoralWarm,
                    p, Quaternion.Euler(0f, yaw, 0f), Vector3.one * (0.50f + (i % 3) * 0.14f));
            }
            else if (kind == 8 || kind == 11)
            {
                CreateMeshObject($"Coastal_Shell_{i}", parent, shellMesh, matShell,
                    p + new Vector3(0f, 0.012f, 0f),
                    Quaternion.Euler(0f, yaw, (i % 2 == 0) ? 4f : -5f),
                    Vector3.one * (0.26f + (i % 3) * 0.09f));
            }
            else if (kind == 9)
            {
                CreateMeshObject($"Coastal_Conch_{i}", parent, conchMesh, matConch,
                    p + new Vector3(0f, 0.025f, 0f),
                    Quaternion.Euler(0f, yaw, 6f),
                    Vector3.one * (0.30f + (i % 3) * 0.08f));
            }
            else
            {
                bool largeOutcrop = (kind == 12 && i % 2 == 0);
                Vector3 scale = largeOutcrop
                    ? new Vector3(0.95f + (i % 3) * 0.18f, 0.48f + (i % 2) * 0.22f, 0.85f)
                    : new Vector3(0.22f + (i % 3) * 0.08f, 0.11f, 0.20f + (i % 2) * 0.07f);
                CreateMeshObject(largeOutcrop ? $"Coastal_Rock_{i}" : $"Coastal_Pebble_{i}",
                    parent, (i % 2 == 0) ? rockMeshA : rockMeshB, largeOutcrop ? matRock : matPebble,
                    p + new Vector3(0f, scale.y * 0.34f, 0f), Quaternion.Euler(0f, yaw, 0f), scale);
            }
        }
    }

    public static void BuildNormalSeaBiome(Transform parent)
    {
        ClearChildren(parent);
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        Material matStone = MakeInstancedMat(lit, new Color(0.28f, 0.36f, 0.42f), 0.18f, 0.03f);
        Material matCobble = MakeInstancedMat(lit, new Color(0.36f, 0.42f, 0.46f), 0.22f, 0.02f);
        Material matDeepKelp = MakeInstancedMat(lit, new Color(0.18f, 0.46f, 0.34f), 0.24f, 0.0f);
        Material matBroadOlive = MakeInstancedMat(lit, new Color(0.24f, 0.44f, 0.32f), 0.22f, 0.0f);
        Material matSeaFan = MakeInstancedMat(lit, new Color(0.50f, 0.62f, 0.78f), 0.30f, 0.0f);
        Material matAmberCoral = MakeInstancedMat(lit, new Color(0.74f, 0.54f, 0.36f), 0.26f, 0.0f);
        Material matDomeCoral = MakeInstancedMat(lit, new Color(0.36f, 0.52f, 0.50f), 0.26f, 0.0f);
        Material matShell = MakeInstancedMat(lit, new Color(0.76f, 0.78f, 0.76f), 0.38f, 0.02f);

        Mesh rockA = BuildFacetedRockMesh(31);
        Mesh rockB = BuildFacetedRockMesh(59);
        Mesh kelpMesh = BuildKelpTuftMesh(1.35f, 0.18f, 5);
        Mesh broadPlant = BuildBroadSeaPlantMesh(0.88f, 6);
        Mesh fanCoral = BuildFanCoralMesh();
        Mesh branchCoral = BuildBranchingCoralMesh();
        Mesh domeCoral = BuildDomeCoralMesh();
        Mesh shellMesh = BuildScallopShellMesh();
        Mesh conchMesh = BuildSpiralConchMesh();

        const float yFloor = -75.0f;

        // 1. Intermediate Shelf Rock Ridges matching Python NORMAL_ROCKS with physical obstacle colliders
        Vector3[] normalRidges =
        {
            new Vector3(-5.5f, yFloor, 8.8f),
            new Vector3(7.2f, yFloor, -7.5f),
            new Vector3(12.0f, yFloor, 4.2f),
            new Vector3(-6.5f, yFloor, -9.5f),
        };
        float[] normalRadii = { 1.8f, 1.8f, 1.7f, 1.8f };
        for (int r = 0; r < normalRidges.Length; r++)
        {
            var ridge = CreateMeshObject($"Normal_Shelf_Outcrop_{r}", parent, (r % 2 == 0) ? rockA : rockB, matStone,
                normalRidges[r] + new Vector3(0f, 1.25f, 0f),
                Quaternion.Euler(0f, r * 71f, 0f),
                new Vector3(2.1f, 2.6f, 1.9f));
            AddObstacleCollider(ridge, normalRadii[r] * 0.65f);

            AddSwayingPlant($"Normal_Ridge_Kelp_{r}", parent, kelpMesh, matDeepKelp,
                normalRidges[r] + new Vector3(0.95f, 0f, -0.7f), 1.1f, r + 3);
            CreateMeshObject($"Normal_Ridge_Fan_{r}", parent, fanCoral, matSeaFan,
                normalRidges[r] + new Vector3(-0.85f, 0.02f, 0.75f), Quaternion.Euler(0f, r * 49f, 0f), Vector3.one * 0.82f);
        }

        // 2. Substantial intermediate-depth biome (~185 clustered & open-floor marine features across +/-36m)
        Vector2[] pelagicGroves =
        {
            new Vector2(-12f, 14f), new Vector2(14f, 10f), new Vector2(-15f, -12f),
            new Vector2(11f, -15f), new Vector2(2f, 20f), new Vector2(-21f, 1f),
        };
        const float goldenAngle = 2.3999632f;
        const int normalCount = 185;
        for (int i = 0; i < normalCount; i++)
        {
            Vector3 p;
            if (i < 90)
            {
                Vector2 g = pelagicGroves[i % pelagicGroves.Length];
                float gr = 1.4f + ((i * 41) % 100) * 0.06f;
                float ga = (i * 1.97f) + Mathf.Cos(i * 0.8f) * 0.45f;
                p = new Vector3(g.x + Mathf.Cos(ga) * gr, yFloor, g.y + Mathf.Sin(ga) * gr);
            }
            else
            {
                float frac = (i - 90 + 0.5f) / (normalCount - 90f);
                float rad = 3.2f + Mathf.Sqrt(frac) * 32.5f;
                float ang = i * goldenAngle + 0.16f * Mathf.Sin(i * 1.4f);
                p = new Vector3(Mathf.Cos(ang) * rad, yFloor, Mathf.Sin(ang) * rad);
            }

            float yaw = (i * 41f) % 360f;
            int kind = i % 11;

            if (kind == 0 || kind == 6)
            {
                AddSwayingPlant($"Pelagic_Kelp_{i}", parent, kelpMesh, matDeepKelp, p, 0.85f + (i % 4) * 0.18f, i);
            }
            else if (kind == 1)
            {
                AddSwayingPlant($"Pelagic_BroadPlant_{i}", parent, broadPlant, matBroadOlive, p, 0.78f + (i % 3) * 0.16f, i);
            }
            else if (kind == 2)
            {
                CreateMeshObject($"Pelagic_SeaFan_{i}", parent, fanCoral, (i % 2 == 0) ? matSeaFan : matAmberCoral,
                    p, Quaternion.Euler(0f, yaw, 0f), Vector3.one * (0.62f + (i % 3) * 0.14f));
            }
            else if (kind == 3)
            {
                CreateMeshObject($"Pelagic_BranchCoral_{i}", parent, branchCoral, matAmberCoral,
                    p, Quaternion.Euler(0f, yaw, 0f), Vector3.one * (0.54f + (i % 3) * 0.14f));
            }
            else if (kind == 4)
            {
                CreateMeshObject($"Pelagic_DomeCoral_{i}", parent, domeCoral, matDomeCoral,
                    p, Quaternion.Euler(0f, yaw, 0f), Vector3.one * (0.52f + (i % 3) * 0.15f));
            }
            else if (kind == 5 || kind == 9)
            {
                CreateMeshObject($"Pelagic_Shell_{i}", parent, (kind == 5) ? shellMesh : conchMesh, matShell,
                    p + new Vector3(0f, 0.018f, 0f), Quaternion.Euler(0f, yaw, 4f), Vector3.one * (0.28f + (i % 3) * 0.08f));
            }
            else
            {
                bool shelf = (kind == 10 && i % 2 == 0);
                Vector3 scale = shelf
                    ? new Vector3(1.55f + (i % 3) * 0.25f, 0.78f, 1.25f)
                    : new Vector3(0.32f + (i % 3) * 0.10f, 0.16f, 0.28f + (i % 2) * 0.08f);
                CreateMeshObject(shelf ? $"Pelagic_Rock_{i}" : $"Pelagic_Pebble_{i}",
                    parent, (i % 2 == 0) ? rockA : rockB, shelf ? matStone : matCobble,
                    p + new Vector3(0f, scale.y * 0.34f, 0f), Quaternion.Euler(0f, yaw, 0f), scale);
            }
        }

        // Subtle mid-water column suspended marine motes around Normal Ocean depth (Y=-48..-74m)
        AddAbyssalGlimmerSystem(parent, "Normal_Pelagic_Glimmers", new Vector3(0f, -62f, 0f), new Vector3(44f, 22f, 44f),
            new Color(0.55f, 0.85f, 0.96f, 0.42f), 140, 0.045f, 0.075f);
    }

    public static void BuildDeepOceanBiome(Transform parent)
    {
        ClearChildren(parent);
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        Material basalt = MakeInstancedMat(lit, new Color(0.18f, 0.23f, 0.30f), 0.20f, 0.05f);
        Material abyssCobble = MakeInstancedMat(lit, new Color(0.26f, 0.31f, 0.38f), 0.24f, 0.04f);
        Material chimneyMat = MakeInstancedMat(lit, new Color(0.18f, 0.22f, 0.28f), 0.24f, 0.08f);
        Material lopheliaMat = MakeInstancedMat(lit, new Color(0.52f, 0.60f, 0.72f), 0.30f, 0.02f);
        Material deepShellMat = MakeInstancedMat(lit, new Color(0.62f, 0.68f, 0.74f), 0.34f, 0.02f);
        Material ventBioGlow = MakeInstancedMat(lit, new Color(0.16f, 0.60f, 0.68f), 0.36f, 0.0f);
        ventBioGlow.EnableKeyword("_EMISSION");
        ventBioGlow.SetColor("_EmissionColor", new Color(0.06f, 0.30f, 0.38f));
        Material seaPenMat = MakeInstancedMat(lit, new Color(0.18f, 0.48f, 0.56f), 0.28f, 0.0f);
        seaPenMat.EnableKeyword("_EMISSION");
        seaPenMat.SetColor("_EmissionColor", new Color(0.03f, 0.16f, 0.22f));

        Mesh rockA = BuildFacetedRockMesh(71);
        Mesh rockB = BuildFacetedRockMesh(89);
        Mesh spireCoral = BuildBranchingCoralMesh();
        Mesh fanCoral = BuildFanCoralMesh();
        Mesh domeCoral = BuildDomeCoralMesh();
        Mesh seaPenPlant = BuildBroadSeaPlantMesh(0.82f, 5);
        Mesh shellMesh = BuildScallopShellMesh();
        Mesh conchMesh = BuildSpiralConchMesh();

        const float yFloor = -120.0f;

        // 1. Tall Hydrothermal Obstacle Spires matching Python DEEP_ROCKS with physical obstacle colliders
        Vector3[] deepObstacles =
        {
            new Vector3(0.0f, yFloor, 7.5f),
            new Vector3(6.8f, yFloor, -5.2f),
            new Vector3(-6.4f, yFloor, -6.8f),
            new Vector3(-10.2f, yFloor, 2.4f),
            new Vector3(8.5f, yFloor, 10.5f),
        };
        float[] deepRadii = { 2.0f, 2.0f, 2.0f, 1.8f, 2.0f };
        for (int d = 0; d < deepObstacles.Length; d++)
        {
            var spireBase = CreateMeshObject($"Abyssal_Obstacle_Spire_{d}", parent, (d % 2 == 0) ? rockA : rockB, basalt,
                deepObstacles[d] + new Vector3(0f, 1.45f, 0f),
                Quaternion.Euler(0f, d * 59f, 0f),
                new Vector3(2.2f, 3.0f, 2.1f));
            AddObstacleCollider(spireBase, deepRadii[d] * 0.65f);

            var tallVent = CreatePrimitive($"Abyssal_Spire_Chimney_{d}", PrimitiveType.Cylinder, spireBase.transform,
                new Vector3(0f, 0.72f, 0f), Vector3.zero, new Vector3(0.45f, 0.65f, 0.45f), chimneyMat);
            CreatePrimitive($"Abyssal_Spire_Rim_{d}", PrimitiveType.Sphere, tallVent.transform,
                new Vector3(0f, 0.92f, 0f), Vector3.zero, new Vector3(0.65f, 0.25f, 0.65f), ventBioGlow);
        }

        // 2. 8 Hydrothermal Vent Clusters distributed naturally around the abyssal floor
        for (int v = 0; v < 8; v++)
        {
            float a = v * (Mathf.PI * 2f / 8f) + 0.32f;
            float r = 9.5f + (v % 3) * 5.8f;
            Vector3 vp = new Vector3(Mathf.Cos(a) * r, yFloor, Mathf.Sin(a) * r);
            CreateMeshObject($"Abyssal_Vent_Base_{v}", parent, rockA, basalt,
                vp + new Vector3(0f, 0.55f, 0f), Quaternion.Euler(0f, v * 48f, 0f), new Vector3(1.65f, 1.0f, 1.45f));
            var chimney = CreatePrimitive("Abyssal_Vent_Chimney_" + v, PrimitiveType.Cylinder, parent,
                vp + new Vector3(0f, 1.55f, 0f), Vector3.zero, new Vector3(0.68f, 1.45f, 0.68f), chimneyMat);
            CreatePrimitive("Abyssal_Vent_BioRim_" + v, PrimitiveType.Sphere, chimney.transform,
                new Vector3(0f, 0.94f, 0f), Vector3.zero, new Vector3(0.58f, 0.24f, 0.58f), ventBioGlow);
            CreateMeshObject($"Abyssal_Vent_Lophelia_{v}", parent, spireCoral, lopheliaMat,
                vp + new Vector3(1.1f, 0.02f, -0.7f), Quaternion.Euler(0f, v * 41f, 0f), Vector3.one * 0.65f);
        }

        // 3. Full abyssal seabed population (~145 deep-sea corals, sea pens, shells, pebbles, basalt clusters across +/-36m)
        const float goldenAngle = 2.3999632f;
        const int deepCount = 145;
        for (int i = 0; i < deepCount; i++)
        {
            float frac = (i + 0.5f) / deepCount;
            float rad = 3.6f + Mathf.Sqrt(frac) * 32.5f;
            float ang = i * goldenAngle + 0.14f * Mathf.Cos(i * 1.3f);
            Vector3 p = new Vector3(Mathf.Cos(ang) * rad, yFloor, Mathf.Sin(ang) * rad);
            float yaw = (i * 44f) % 360f;
            int kind = i % 9;

            if (kind == 0)
            {
                CreateMeshObject($"Abyssal_TubeCluster_{i}", parent, spireCoral, ventBioGlow,
                    p, Quaternion.Euler(0f, yaw, 0f), Vector3.one * (0.48f + (i % 3) * 0.14f));
            }
            else if (kind == 1)
            {
                CreateMeshObject($"Abyssal_LopheliaCoral_{i}", parent, fanCoral, lopheliaMat,
                    p, Quaternion.Euler(0f, yaw, 0f), Vector3.one * (0.55f + (i % 3) * 0.14f));
            }
            else if (kind == 2)
            {
                AddSwayingPlant($"Abyssal_SeaPen_{i}", parent, seaPenPlant, seaPenMat, p, 0.65f + (i % 3) * 0.15f, i);
            }
            else if (kind == 3)
            {
                CreateMeshObject($"Abyssal_SpongeDome_{i}", parent, domeCoral, lopheliaMat,
                    p, Quaternion.Euler(0f, yaw, 0f), Vector3.one * (0.46f + (i % 3) * 0.16f));
            }
            else if (kind == 4)
            {
                CreateMeshObject($"Abyssal_Shell_{i}", parent, (i % 2 == 0) ? shellMesh : conchMesh, deepShellMat,
                    p + new Vector3(0f, 0.015f, 0f), Quaternion.Euler(0f, yaw, 3f), Vector3.one * (0.28f + (i % 3) * 0.08f));
            }
            else
            {
                bool boulder = (kind == 7 || kind == 8);
                float h = boulder ? (0.45f + (i % 3) * 0.24f) : 0.16f;
                Vector3 scale = boulder
                    ? new Vector3(0.85f + (i % 3) * 0.35f, h, 0.78f + (i % 2) * 0.30f)
                    : new Vector3(0.28f + (i % 2) * 0.10f, h, 0.24f + (i % 3) * 0.07f);
                CreateMeshObject(boulder ? $"Abyssal_Basalt_{i}" : $"Abyssal_Pebble_{i}",
                    parent, (i % 2 == 0) ? rockA : rockB, boulder ? basalt : abyssCobble,
                    p + new Vector3(0f, scale.y * 0.34f, 0f), Quaternion.Euler(0f, yaw, 0f), scale);
            }
        }

        // 4. Restored V4.3/V4.4 Deep-Sea Floating Blue Glimmer Dots at cruise/seabed band & descent column
        AddAbyssalGlimmerSystem(parent, "Abyssal_Glimmer_Dots", new Vector3(0f, -110f, 0f), new Vector3(44f, 18f, 44f),
            new Color(0.26f, 0.76f, 1.0f, 0.78f), 260, 0.055f, 0.105f);
        AddAbyssalGlimmerSystem(parent, "Abyssal_Glimmer_Canopy", new Vector3(0f, -88f, 0f), new Vector3(40f, 22f, 40f),
            new Color(0.30f, 0.72f, 0.98f, 0.58f), 160, 0.05f, 0.09f);
    }

    private static void AddAbyssalGlimmerSystem(
        Transform parent, string name, Vector3 center, Vector3 boxScale, Color color, int maxParticles, float minSize, float maxSize)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = center;

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(6.0f, 11.0f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.04f, 0.14f);
        main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
        main.maxParticles = maxParticles;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startColor = color;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = boxScale;

        var em = ps.emission;
        em.rateOverTime = maxParticles / 5.0f;

        var colLife = ps.colorOverLifetime;
        colLife.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(color, 0.5f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(color.a, 0.25f), new GradientAlphaKey(color.a, 0.75f), new GradientAlphaKey(0f, 1f) });
        colLife.color = new ParticleSystem.MinMaxGradient(grad);

        ParticleSystemRenderer pr = go.GetComponent<ParticleSystemRenderer>();
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        pr.receiveShadows = false;
        Shader pShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
        if (pShader != null)
        {
            Material mat = new Material(pShader);
            Texture2D dotTex = CreateGlimmerDotTexture();
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", dotTex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", dotTex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f); // Additive glow without bloom blowout
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3050;
            pr.sharedMaterial = mat;
        }
    }

    private static Texture2D CreateGlimmerDotTexture()
    {
        const int sz = 32;
        Texture2D tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        float half = (sz - 1) * 0.5f;
        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float r2 = dx * dx + dy * dy;
                float a = Mathf.Clamp01(Mathf.Exp(-3.4f * r2) * (1.0f - Mathf.Clamp01(r2)));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        tex.Apply();
        return tex;
    }

    private static void AddObstacleCollider(GameObject go, float localRadius)
    {
        SphereCollider sc = go.AddComponent<SphereCollider>();
        sc.radius = localRadius;
        sc.isTrigger = false;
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
        GameObject go = CreateMeshObject(name, parent, mesh, mat, pos, Quaternion.Euler(0f, (phaseSeed * 47f) % 360f, 0f), Vector3.one * uniformScale);
        var sway = go.AddComponent<KelpSwayBehaviour>();
        sway.phaseOffset = phaseSeed * 0.73f;
        sway.baseYawDeg = (phaseSeed * 47f) % 360f;
    }

    private static Mesh BuildKelpTuftMesh(float bladeHeight, float maxHalfWidth, int bladeCount)
    {
        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var tris = new List<int>();
        const int segs = 4;

        for (int b = 0; b < bladeCount; b++)
        {
            float baseAng = b * (Mathf.PI * 2f / bladeCount) + 0.25f;
            Vector3 radialDir = new Vector3(Mathf.Cos(baseAng), 0f, Mathf.Sin(baseAng));
            Vector3 tangentDir = new Vector3(-radialDir.z, 0f, radialDir.x);
            float h = bladeHeight * (0.78f + 0.28f * ((b % 3) / 2f));
            Vector3 anchor = radialDir * 0.03f;

            for (int face = 0; face < 2; face++)
            {
                int faceStart = verts.Count;
                Vector3 faceNorm = (face == 0) ? radialDir : -radialDir;
                for (int s = 0; s <= segs; s++)
                {
                    float t = (float)s / segs;
                    float w = maxHalfWidth * Mathf.Sin(Mathf.Clamp01(t * 0.85f + 0.12f) * Mathf.PI) * (1f - 0.55f * t);
                    Vector3 center = anchor + radialDir * (t * t * 0.16f) + Vector3.up * (t * h);
                    verts.Add(center - tangentDir * w);
                    verts.Add(center + tangentDir * w);
                    norms.Add(faceNorm);
                    norms.Add(faceNorm);
                }
                for (int s = 0; s < segs; s++)
                {
                    int i0 = faceStart + s * 2;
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
        SanitizeNormals(m);
        m.RecalculateBounds();
        return m;
    }

    private static Mesh BuildBroadSeaPlantMesh(float radiusScale, int leafCount)
    {
        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var tris = new List<int>();
        const int segs = 4;

        for (int b = 0; b < leafCount; b++)
        {
            float baseAng = b * (Mathf.PI * 2f / leafCount) + ((b % 2 == 0) ? 0.12f : -0.10f);
            Vector3 radialDir = new Vector3(Mathf.Cos(baseAng), 0f, Mathf.Sin(baseAng));
            Vector3 tangentDir = new Vector3(-radialDir.z, 0f, radialDir.x);
            float reach = radiusScale * (0.75f + 0.25f * (b % 2));
            for (int face = 0; face < 2; face++)
            {
                int faceStart = verts.Count;
                Vector3 leafNorm = (face == 0 ? 1f : -1f) * Vector3.Normalize(Vector3.up + radialDir * 0.45f);
                for (int s = 0; s <= segs; s++)
                {
                    float t = (float)s / segs;
                    float width = 0.19f * radiusScale * Mathf.Sin(Mathf.Clamp01(0.15f + t * 0.85f) * Mathf.PI);
                    float y = (0.14f + 0.56f * Mathf.Sin(t * Mathf.PI * 0.65f)) * radiusScale;
                    Vector3 c = radialDir * (0.04f + t * reach) + Vector3.up * y;
                    verts.Add(c - tangentDir * width);
                    verts.Add(c + tangentDir * width);
                    norms.Add(leafNorm);
                    norms.Add(leafNorm);
                }
                for (int s = 0; s < segs; s++)
                {
                    int i0 = faceStart + s * 2;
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

        Mesh m = new Mesh { name = "ProceduralBroadSeaPlant" };
        m.SetVertices(verts);
        m.SetNormals(norms);
        m.SetTriangles(tris, 0);
        SanitizeNormals(m);
        m.RecalculateBounds();
        return m;
    }

    private static Mesh BuildFanCoralMesh()
    {
        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var tris = new List<int>();
        AddTaperedTube(verts, norms, tris, Vector3.zero, new Vector3(0f, 0.24f, 0f), 0.09f, 0.06f, 6);
        for (int a = 0; a < 7; a++)
        {
            float fanAng = (a - 3f) * 0.36f;
            Vector3 mid = new Vector3(Mathf.Sin(fanAng) * 0.32f, 0.45f + 0.14f * Mathf.Cos(fanAng), (a % 2 == 0 ? 0.03f : -0.03f));
            Vector3 tip = new Vector3(Mathf.Sin(fanAng) * 0.62f, 0.80f + 0.18f * Mathf.Cos(fanAng), (a % 2 == 0 ? 0.06f : -0.06f));
            AddTaperedTube(verts, norms, tris, new Vector3(0f, 0.20f, 0f), mid, 0.045f, 0.030f, 5);
            AddTaperedTube(verts, norms, tris, mid, tip, 0.030f, 0.015f, 5);
        }
        Mesh m = new Mesh { name = "ProceduralFanCoral" };
        m.SetVertices(verts);
        m.SetNormals(norms);
        m.SetTriangles(tris, 0);
        SanitizeNormals(m);
        m.RecalculateBounds();
        return m;
    }

    private static Mesh BuildBranchingCoralMesh()
    {
        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var tris = new List<int>();

        AddTaperedTube(verts, norms, tris, Vector3.zero, new Vector3(0f, 0.38f, 0f), 0.14f, 0.10f, 7);
        Vector3[] branchDirs =
        {
            new Vector3(0.28f, 0.45f, 0.12f),
            new Vector3(-0.24f, 0.42f, 0.18f),
            new Vector3(0.10f, 0.48f, -0.26f),
            new Vector3(-0.18f, 0.36f, -0.20f),
        };
        foreach (Vector3 d in branchDirs)
        {
            Vector3 p0 = new Vector3(0f, 0.24f, 0f);
            Vector3 p1 = p0 + d * 0.85f;
            AddTaperedTube(verts, norms, tris, p0, p1, 0.08f, 0.045f, 6);
            Vector3 p2 = p1 + new Vector3(d.x * 0.5f, 0.24f, -d.z * 0.35f);
            AddTaperedTube(verts, norms, tris, p1, p2, 0.042f, 0.022f, 5);
        }

        Mesh m = new Mesh { name = "ProceduralBranchingCoral" };
        m.SetVertices(verts);
        m.SetNormals(norms);
        m.SetTriangles(tris, 0);
        SanitizeNormals(m);
        m.RecalculateBounds();
        return m;
    }

    private static Mesh BuildDomeCoralMesh()
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        const int rings = 5;
        const int sectors = 12;

        for (int r = 0; r <= rings; r++)
        {
            float phi = (float)r / rings * Mathf.PI * 0.5f;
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
        SanitizeNormals(m);
        m.RecalculateBounds();
        return m;
    }

    private static Mesh BuildScallopShellMesh()
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        const int ribs = 14;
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

    private static Mesh BuildSpiralConchMesh()
    {
        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var tris = new List<int>();
        Vector3 prev = Vector3.zero;
        float prevR = 0.02f;
        for (int s = 1; s <= 6; s++)
        {
            float t = s / 6f;
            float r = Mathf.Lerp(0.18f, 0.02f, t);
            Vector3 next = new Vector3(0f, t * 0.12f + 0.04f, t * 0.55f);
            if (s == 1) prev = new Vector3(0f, 0.16f, 0f);
            AddTaperedTube(verts, norms, tris, prev, next, (s == 1) ? 0.22f : prevR, r, 7);
            prev = next;
            prevR = r;
        }
        Mesh m = new Mesh { name = "ProceduralSpiralConch" };
        m.SetVertices(verts);
        m.SetNormals(norms);
        m.SetTriangles(tris, 0);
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
        SanitizeNormals(m);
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
