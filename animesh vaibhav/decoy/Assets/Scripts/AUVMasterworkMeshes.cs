using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Stage 1 V3.4 procedural CAD-grade mesh & normal-mapped PBR texture generator for the
/// 6-zone Bespoke Masterwork AUV (+Z = Bow, +Y = Dorsal Up, -X = Port).
/// </summary>
public static class AUVMasterworkMeshes
{
    public const float HullMaxRadius = 0.315f;
    public const float NoseBulkheadZ = 0.72f;
    public const float NoseTipZ = 1.25f;
    public const float SternStartZ = -0.68f;
    public const float SternEndZ = -1.22f;

    public static float EvaluateHullRadius(float z)
    {
        if (z >= NoseBulkheadZ)
        {
            float t = Mathf.Clamp01((z - NoseBulkheadZ) / (NoseTipZ - NoseBulkheadZ));
            return HullMaxRadius * Mathf.Sqrt(Mathf.Max(0.0005f, 1f - t * t));
        }
        if (z >= SternStartZ)
        {
            return HullMaxRadius;
        }
        float u = Mathf.Clamp01((SternStartZ - z) / (SternStartZ - SternEndZ));
        float smooth = 3f * u * u - 2f * u * u * u;
        return Mathf.Lerp(HullMaxRadius, 0.088f, smooth);
    }

    public static Mesh BuildSplitHullShell(
        string name,
        float startDeg,
        float endDeg,
        float zStart,
        float zEnd,
        float wallThickness = 0.016f,
        int zSteps = 28,
        int thetaSteps = 32)
    {
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        float startRad = startDeg * Mathf.Deg2Rad;
        float endRad = endDeg * Mathf.Deg2Rad;

        void AddPatch(bool isOuter, bool flipWinding)
        {
            int baseIdx = verts.Count;
            for (int iz = 0; iz <= zSteps; iz++)
            {
                float tz = (float)iz / zSteps;
                float z = Mathf.Lerp(zStart, zEnd, tz);
                float rOuter = EvaluateHullRadius(z);
                float r = isOuter ? rOuter : Mathf.Max(0.03f, rOuter - wallThickness);

                for (int it = 0; it <= thetaSteps; it++)
                {
                    float tt = (float)it / thetaSteps;
                    float ang = Mathf.Lerp(startRad, endRad, tt);
                    verts.Add(new Vector3(Mathf.Cos(ang) * r, Mathf.Sin(ang) * r, z));
                    uvs.Add(new Vector2(tt, tz));
                }
            }

            int stride = thetaSteps + 1;
            for (int iz = 0; iz < zSteps; iz++)
            {
                for (int it = 0; it < thetaSteps; it++)
                {
                    int a = baseIdx + iz * stride + it;
                    int b = a + stride;
                    if (!flipWinding)
                    {
                        tris.Add(a); tris.Add(b); tris.Add(a + 1);
                        tris.Add(a + 1); tris.Add(b); tris.Add(b + 1);
                    }
                    else
                    {
                        tris.Add(a); tris.Add(a + 1); tris.Add(b);
                        tris.Add(a + 1); tris.Add(b + 1); tris.Add(b);
                    }
                }
            }
        }

        AddPatch(true, false);
        AddPatch(false, true);

        void AddSeamWall(float angleRad, bool flipWinding)
        {
            int baseIdx = verts.Count;
            float ca = Mathf.Cos(angleRad);
            float sa = Mathf.Sin(angleRad);
            for (int iz = 0; iz <= zSteps; iz++)
            {
                float tz = (float)iz / zSteps;
                float z = Mathf.Lerp(zStart, zEnd, tz);
                float rOut = EvaluateHullRadius(z);
                float rIn = Mathf.Max(0.03f, rOut - wallThickness);
                verts.Add(new Vector3(ca * rOut, sa * rOut, z));
                uvs.Add(new Vector2(0.05f, tz));
                verts.Add(new Vector3(ca * rIn, sa * rIn, z));
                uvs.Add(new Vector2(0.08f, tz));
            }
            for (int iz = 0; iz < zSteps; iz++)
            {
                int a = baseIdx + iz * 2;
                int b = a + 2;
                if (!flipWinding)
                {
                    tris.Add(a); tris.Add(a + 1); tris.Add(b);
                    tris.Add(a + 1); tris.Add(b + 1); tris.Add(b);
                }
                else
                {
                    tris.Add(a); tris.Add(b); tris.Add(a + 1);
                    tris.Add(a + 1); tris.Add(b); tris.Add(b + 1);
                }
            }
        }

        AddSeamWall(startRad, false);
        AddSeamWall(endRad, true);

        void AddEndRing(float z, bool flipWinding)
        {
            int baseIdx = verts.Count;
            float rOut = EvaluateHullRadius(z);
            float rIn = Mathf.Max(0.03f, rOut - wallThickness);
            for (int it = 0; it <= thetaSteps; it++)
            {
                float tt = (float)it / thetaSteps;
                float ang = Mathf.Lerp(startRad, endRad, tt);
                float ca = Mathf.Cos(ang);
                float sa = Mathf.Sin(ang);
                verts.Add(new Vector3(ca * rOut, sa * rOut, z));
                uvs.Add(new Vector2(tt, 0.98f));
                verts.Add(new Vector3(ca * rIn, sa * rIn, z));
                uvs.Add(new Vector2(tt, 0.94f));
            }
            for (int it = 0; it < thetaSteps; it++)
            {
                int a = baseIdx + it * 2;
                int b = a + 2;
                if (!flipWinding)
                {
                    tris.Add(a); tris.Add(b); tris.Add(a + 1);
                    tris.Add(a + 1); tris.Add(b); tris.Add(b + 1);
                }
                else
                {
                    tris.Add(a); tris.Add(a + 1); tris.Add(b);
                    tris.Add(a + 1); tris.Add(b + 1); tris.Add(b);
                }
            }
        }

        AddEndRing(zStart, false);
        AddEndRing(zEnd, true);

        Mesh mesh = new Mesh { name = name };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return mesh;
    }

    public static Mesh BuildBulkheadRingMesh(
        string name, float innerR, float outerR, float widthZ, int slices = 36)
    {
        float chamfer = Mathf.Min(0.004f, widthZ * 0.25f);
        var profile = new Vector2[]
        {
            new Vector2(outerR, -widthZ * 0.5f + chamfer),
            new Vector2(outerR - chamfer, widthZ * 0.5f),
            new Vector2(innerR + chamfer, widthZ * 0.5f),
            new Vector2(innerR, widthZ * 0.5f - chamfer),
            new Vector2(innerR, -widthZ * 0.5f + chamfer),
            new Vector2(innerR + chamfer, -widthZ * 0.5f),
            new Vector2(outerR - chamfer, -widthZ * 0.5f),
        };
        return RevolveProfile(name, profile, slices);
    }

    /// <summary>
    /// Hollow cupped acoustic transducer horn with rolled bezel lip (replaces solid cylinders in Zone 1).
    /// </summary>
    public static Mesh BuildCuppedTransducerHorn(string name, float outerR, float length, int slices = 22)
    {
        var profile = new Vector2[]
        {
            new Vector2(outerR * 0.34f, -length * 0.5f),
            new Vector2(outerR * 0.48f, -length * 0.15f),
            new Vector2(outerR * 0.96f,  length * 0.35f),
            new Vector2(outerR * 1.00f,  length * 0.48f),
            new Vector2(outerR * 0.88f,  length * 0.50f),
            new Vector2(outerR * 0.72f,  length * 0.24f),
            new Vector2(outerR * 0.24f,  length * 0.04f),
            new Vector2(0.002f,          length * 0.04f),
            new Vector2(0.002f,         -length * 0.5f),
        };
        return RevolveProfile(name, profile, slices);
    }

    /// <summary>
    /// Rounded pill-dome pressure tank shell for Zone 2 VBS vessel with cutaway viewing arc.
    /// </summary>
    public static Mesh BuildVbsPressureShell(string name, float radius, float cylHalfLen, float domeLen, int slices = 28)
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        const int zSamples = 18;
        // Cutaway opening facing -X port side [130 deg .. 230 deg] so oil bladder inside stays visible
        float startRad = -130f * Mathf.Deg2Rad;
        float endRad = 130f * Mathf.Deg2Rad;
        const int thetaSamples = 22;

        float EvalR(float z)
        {
            if (Mathf.Abs(z) <= cylHalfLen) return radius;
            float dz = (Mathf.Abs(z) - cylHalfLen) / Mathf.Max(0.01f, domeLen);
            return radius * Mathf.Sqrt(Mathf.Max(0.02f, 1f - dz * dz));
        }

        void AddSurf(float offset, bool flip)
        {
            int bIdx = verts.Count;
            float totalHalf = cylHalfLen + domeLen * 0.96f;
            for (int iz = 0; iz <= zSamples; iz++)
            {
                float tz = (float)iz / zSamples;
                float z = Mathf.Lerp(-totalHalf, totalHalf, tz);
                float r = Mathf.Max(0.02f, EvalR(z) + offset);
                for (int it = 0; it <= thetaSamples; it++)
                {
                    float tt = (float)it / thetaSamples;
                    float ang = Mathf.Lerp(startRad, endRad, tt);
                    verts.Add(new Vector3(Mathf.Cos(ang) * r, Mathf.Sin(ang) * r, z));
                }
            }
            int stride = thetaSamples + 1;
            for (int iz = 0; iz < zSamples; iz++)
            {
                for (int it = 0; it < thetaSamples; it++)
                {
                    int a = bIdx + iz * stride + it;
                    int b = a + stride;
                    if (!flip)
                    {
                        tris.Add(a); tris.Add(b); tris.Add(a + 1);
                        tris.Add(a + 1); tris.Add(b); tris.Add(b + 1);
                    }
                    else
                    {
                        tris.Add(a); tris.Add(a + 1); tris.Add(b);
                        tris.Add(a + 1); tris.Add(b + 1); tris.Add(b);
                    }
                }
            }
        }

        AddSurf(0f, false);
        AddSurf(-0.014f, true);

        Mesh mesh = new Mesh { name = name };
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>
    /// Airfoil Kort-nozzle / ducted fan cowling with smooth rounded intake & flush hull collar flange.
    /// </summary>
    public static Mesh BuildAirfoilShroudMesh(
        string name, float innerR, float outerR, float length, int slices = 32, float collarFlare = 0f)
    {
        float midR = 0.5f * (innerR + outerR);
        float halfT = 0.5f * (outerR - innerR);
        float hl = length * 0.5f;

        const int pts = 18;
        var profile = new Vector2[pts];
        for (int i = 0; i < pts; i++)
        {
            float ang = (float)i / pts * Mathf.PI * 2f;
            float zLocal = Mathf.Sin(ang) * hl;
            float intakeFlare = Mathf.Clamp01(0.5f + 0.5f * Mathf.Sin(ang)) * halfT * 0.36f;
            float flange = (Mathf.Abs(zLocal) < hl * 0.25f && Mathf.Cos(ang) > 0.3f) ? collarFlare : 0f;
            float rLocal = midR + Mathf.Cos(ang) * halfT + intakeFlare * Mathf.Sign(Mathf.Cos(ang) + 0.2f) * 0.28f + flange;
            profile[i] = new Vector2(rLocal, zLocal);
        }
        return RevolveProfile(name, profile, slices);
    }

    public static Mesh BuildSkewedPropellerBlade(
        string name, float innerR, float outerR, float maxChord, float thickness,
        float pitchStartDeg, float pitchEndDeg, float sweepAngleDeg, int spanSegs = 6, int chordSegs = 8)
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        int ringStride = chordSegs + 1;

        for (int s = 0; s <= spanSegs; s++)
        {
            float v = (float)s / spanSegs;
            float r = Mathf.Lerp(innerR, outerR, v);
            float chordEnv = Mathf.Clamp(Mathf.Sin(Mathf.PI * (0.14f + 0.84f * v)), 0.14f, 1.0f);
            float chord = maxChord * chordEnv;
            float thk = thickness * Mathf.Lerp(1.0f, 0.30f, v);
            float pitchRad = Mathf.Lerp(pitchStartDeg, pitchEndDeg, v) * Mathf.Deg2Rad;
            float skewOffset = Mathf.Sin(v * Mathf.PI * 0.5f) * Mathf.Tan(sweepAngleDeg * Mathf.Deg2Rad) * (outerR - innerR) * 0.4f;

            for (int c = 0; c <= chordSegs; c++)
            {
                float phase = (float)c / chordSegs * Mathf.PI * 2f;
                float xc = 0.5f * Mathf.Cos(phase) * chord - skewOffset;
                float yc = 0.5f * Mathf.Sin(phase) * thk;

                float xRot = xc * Mathf.Cos(pitchRad) - yc * Mathf.Sin(pitchRad);
                float zRot = xc * Mathf.Sin(pitchRad) + yc * Mathf.Cos(pitchRad);
                verts.Add(new Vector3(xRot, r, zRot));
            }
        }

        for (int s = 0; s < spanSegs; s++)
        {
            for (int c = 0; c < chordSegs; c++)
            {
                int a = s * ringStride + c;
                int b = a + ringStride;
                tris.Add(a); tris.Add(b); tris.Add(a + 1);
                tris.Add(a + 1); tris.Add(b); tris.Add(b + 1);
            }
        }

        int tipCenter = verts.Count;
        verts.Add(new Vector3(0f, outerR + 0.002f, 0f));
        int tipBase = spanSegs * ringStride;
        for (int c = 0; c < chordSegs; c++)
        {
            tris.Add(tipBase + c);
            tris.Add(tipCenter);
            tris.Add(tipBase + c + 1);
        }

        Mesh mesh = new Mesh { name = name };
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    public static Mesh BuildSweptNacaFin(
        string name, float rootChord, float tipChord, float span, float maxThickness, float sweepBack)
    {
        const int chordSamples = 12;
        const int spanSamples = 3;
        int ringStride = chordSamples + 1;
        var verts = new List<Vector3>();
        var tris = new List<int>();

        for (int s = 0; s <= spanSamples; s++)
        {
            float v = (float)s / spanSamples;
            float y = v * span;
            float chord = Mathf.Lerp(rootChord, tipChord, v);
            float thk = maxThickness * Mathf.Lerp(1f, 0.55f, v);
            float zShift = -v * sweepBack;

            for (int c = 0; c <= chordSamples; c++)
            {
                float u = (float)c / chordSamples;
                float ang = u * Mathf.PI * 2f;
                float xc = 0.5f * (1f + Mathf.Cos(ang));
                float nacaT = 5f * (0.2969f * Mathf.Sqrt(xc) - 0.1260f * xc - 0.3516f * xc * xc + 0.2843f * xc * xc * xc - 0.1015f * xc * xc * xc * xc);
                float x = Mathf.Sign(Mathf.Sin(ang)) * nacaT * thk;
                float z = (xc - 0.45f) * chord + zShift;
                verts.Add(new Vector3(x, y, z));
            }
        }

        for (int s = 0; s < spanSamples; s++)
        {
            for (int c = 0; c < chordSamples; c++)
            {
                int a = s * ringStride + c;
                int b = a + ringStride;
                tris.Add(a); tris.Add(a + 1); tris.Add(b);
                tris.Add(a + 1); tris.Add(b + 1); tris.Add(b);
            }
        }

        int tipStart = spanSamples * ringStride;
        int tipCenter = verts.Count;
        verts.Add(new Vector3(0f, span, -sweepBack));
        for (int c = 0; c < chordSamples; c++)
        {
            tris.Add(tipStart + c);
            tris.Add(tipStart + c + 1);
            tris.Add(tipCenter);
        }

        Mesh mesh = new Mesh { name = name };
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    public static Mesh BuildConicalSpinnerMesh(string name, float baseR, float length, int slices = 24)
    {
        var profile = new Vector2[]
        {
            new Vector2(0.002f,  length * 0.55f),
            new Vector2(baseR * 0.72f, length * 0.35f),
            new Vector2(baseR, 0.0f),
            new Vector2(baseR * 0.60f, -length * 0.45f),
            new Vector2(0.002f, -length * 0.85f),
        };
        return RevolveProfile(name, profile, slices);
    }

    public static Mesh BuildNoseDomeMesh(float zStart, float zEnd, float radius, int slices, int rings)
    {
        Mesh mesh = new Mesh { name = "RhoC_Nose_Dome" };
        var verts = new List<Vector3>();
        var tris = new List<int>();
        for (int i = 0; i <= rings; i++)
        {
            float t = (float)i / rings;
            float z = Mathf.Lerp(zStart, zEnd, t);
            float r = radius * Mathf.Sqrt(Mathf.Max(0.002f, 1f - t * t));
            for (int j = 0; j <= slices; j++)
            {
                float ang = (float)j / slices * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(ang) * r, Mathf.Sin(ang) * r, z));
            }
        }
        int stride = slices + 1;
        for (int i = 0; i < rings; i++)
        {
            for (int j = 0; j < slices; j++)
            {
                int a = i * stride + j;
                int b = a + stride;
                tris.Add(a); tris.Add(b); tris.Add(a + 1);
                tris.Add(a + 1); tris.Add(b); tris.Add(b + 1);
            }
        }
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>
    /// Low-poly closed torpedo shell (~900 tris) for LOD1 distant rendering.
    /// </summary>
    public static Mesh BuildLod1LowPolyHullMesh()
    {
        return BuildSplitHullShell("AUV_LOD1_Hull", 0f, 360f, -1.21f, 1.24f, 0.0f, 16, 16);
    }

    /// <summary>
    /// Procedural craggy multi-faceted limestone/coral boulder mesh for natural coastal reefs.
    /// </summary>
    public static Mesh BuildOrganicRockMesh(string name, int seed, Vector3 radii)
    {
        Mesh mesh = new Mesh { name = name };
        const int stacks = 8;
        const int slices = 12;
        var verts = new List<Vector3>();
        var tris = new List<int>();

        for (int i = 0; i <= stacks; i++)
        {
            float v = (float)i / stacks;
            float phi = v * Mathf.PI;
            float sp = Mathf.Sin(phi);
            float cp = Mathf.Cos(phi);
            for (int j = 0; j <= slices; j++)
            {
                float theta = (float)j / slices * Mathf.PI * 2f;
                float nx = sp * Mathf.Cos(theta);
                float ny = cp;
                float nz = sp * Mathf.Sin(theta);
                // Deterministic multi-frequency craggy rock displacement
                float disp = 0.82f
                    + 0.14f * Mathf.Sin(nx * 3.7f + seed * 1.3f) * Mathf.Cos(nz * 4.1f - seed * 0.7f)
                    + 0.09f * Mathf.Sin(ny * 5.2f + nx * 2.9f + seed * 2.1f);
                // Flatten underside cleanly so boulders seat naturally on seabed sand
                float yScaled = ny < -0.2f ? ny * 0.45f : ny;
                verts.Add(new Vector3(nx * radii.x * disp, yScaled * radii.y * disp, nz * radii.z * disp));
            }
        }

        int stride = slices + 1;
        for (int i = 0; i < stacks; i++)
        {
            for (int j = 0; j < slices; j++)
            {
                int a = i * stride + j;
                int b = a + stride;
                tris.Add(a); tris.Add(a + 1); tris.Add(b);
                tris.Add(a + 1); tris.Add(b + 1); tris.Add(b);
            }
        }

        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>
    /// Builds 512x512 brushed aerospace composite albedo texture with panel seams,
    /// yellow/black cutaway caution chevrons, and subtle hydrographic depth markings.
    /// </summary>
    public static Texture2D CreateCompositeHullTexture()
    {
        const int w = 512;
        const int h = 512;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, true)
        {
            name = "AUV_Hull_Albedo_512",
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Bilinear
        };

        Color baseSlate = new Color(0.16f, 0.21f, 0.27f, 1f);
        Color grainAlt = new Color(0.18f, 0.24f, 0.30f, 1f);
        Color seamLine = new Color(0.07f, 0.09f, 0.12f, 1f);
        Color rivetHighlight = new Color(0.42f, 0.48f, 0.54f, 1f);
        Color cautionAmber = new Color(0.88f, 0.64f, 0.08f, 1f);
        Color cautionDark = new Color(0.10f, 0.11f, 0.13f, 1f);
        Color tealAccent = new Color(0.12f, 0.62f, 0.78f, 1f);

        for (int y = 0; y < h; y++)
        {
            float ty = (float)y / h;
            bool isSeamZ = (y % 96 <= 1);
            bool isCautionBand = (ty > 0.91f && ty < 0.96f);
            bool isTealBand = (ty > 0.72f && ty < 0.745f);

            for (int x = 0; x < w; x++)
            {
                bool isSeamT = (x % 128 <= 1);
                // Anisotropic brushed metal noise (pseudo-random hash)
                float grain = (((x * 13 + y * 7) % 17) / 17f) * 0.5f;
                Color c = Color.Lerp(baseSlate, grainAlt, grain);

                if (isTealBand) c = Color.Lerp(c, tealAccent, 0.80f);
                if (isCautionBand)
                {
                    bool stripe = ((x + y) / 16) % 2 == 0;
                    c = stripe ? cautionAmber : cautionDark;
                }
                if (isSeamZ || isSeamT) c = seamLine;

                // Subtle fastener rivets adjacent to seams
                if (((y % 96 == 5 || y % 96 == 91) && (x % 24 == 12)) ||
                    ((x % 128 == 5 || x % 128 == 123) && (y % 24 == 12)))
                {
                    c = rivetHighlight;
                }
                tex.SetPixel(x, y, c);
            }
        }
        tex.Apply(true);
        return tex;
    }

    /// <summary>
    /// Generates tangent-space height-derived normal map matching the 512x512 panel seams & rivets.
    /// </summary>
    public static Texture2D CreateCompositeHullNormalMap()
    {
        const int w = 512;
        const int h = 512;
        float[,] height = new float[w, h];

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float v = 0.5f;
                if (y % 96 <= 2 || x % 128 <= 2) v = 0.15f; // panel groove
                else if (((y % 96 == 5 || y % 96 == 91) && (x % 24 == 12)) ||
                         ((x % 128 == 5 || x % 128 == 123) && (y % 24 == 12))) v = 0.85f; // rivet bump
                else v = 0.5f + ((((x * 19 + y * 5) % 11) - 5) / 80f);
                height[x, y] = v;
            }
        }

        Texture2D norm = new Texture2D(w, h, TextureFormat.RGBA32, true, true)
        {
            name = "AUV_Hull_Normal_512",
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Bilinear
        };

        for (int y = 0; y < h; y++)
        {
            int ym = (y - 1 + h) % h;
            int yp = (y + 1) % h;
            for (int x = 0; x < w; x++)
            {
                int xm = (x - 1 + w) % w;
                int xp = (x + 1) % w;
                float dx = (height[xp, y] - height[xm, y]) * 2.2f;
                float dy = (height[x, yp] - height[x, ym]) * 2.2f;
                Vector3 n = new Vector3(-dx, -dy, 1.0f).normalized;
                norm.SetPixel(x, y, new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1.0f));
            }
        }
        norm.Apply(true);
        return norm;
    }

    private static Mesh RevolveProfile(string name, Vector2[] profile, int slices)
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        int pCount = profile.Length;

        for (int s = 0; s <= slices; s++)
        {
            float ang = (float)s / slices * Mathf.PI * 2f;
            float ca = Mathf.Cos(ang);
            float sa = Mathf.Sin(ang);
            for (int p = 0; p < pCount; p++)
            {
                verts.Add(new Vector3(ca * profile[p].x, sa * profile[p].x, profile[p].y));
            }
        }

        for (int s = 0; s < slices; s++)
        {
            int cur = s * pCount;
            int nxt = (s + 1) * pCount;
            for (int p = 0; p < pCount; p++)
            {
                int pn = (p + 1) % pCount;
                int a = cur + p;
                int b = cur + pn;
                int c = nxt + p;
                int d = nxt + pn;
                tris.Add(a); tris.Add(c); tris.Add(b);
                tris.Add(b); tris.Add(c); tris.Add(d);
            }
        }

        Mesh mesh = new Mesh { name = name };
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
