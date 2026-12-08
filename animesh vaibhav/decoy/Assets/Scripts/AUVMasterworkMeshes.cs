using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Procedural CAD-grade mesh and procedural surface-texture generator for the
/// 6-zone Bespoke Masterwork AUV rig (+Z = Bow, +Y = Dorsal Up, -X = Port).
/// </summary>
public static class AUVMasterworkMeshes
{
    public const float HullMaxRadius = 0.315f;
    public const float NoseBulkheadZ = 0.72f;
    public const float NoseTipZ = 1.25f;
    public const float SternStartZ = -0.68f;
    public const float SternEndZ = -1.22f;

    /// <summary>
    /// Parametric Myring outer hull radius as a function of axial position z (m).
    /// </summary>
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
        return Mathf.Lerp(HullMaxRadius, 0.072f, smooth);
    }

    /// <summary>
    /// Builds a thick, double-walled curved composite hull shell spanning
    /// [startDeg, endDeg] around the +Z axis (0=+X Stbd, 90=+Y Top, 180=-X Port)
    /// and [zStart, zEnd], complete with longitudinal bevelled cutaway lips.
    /// </summary>
    public static Mesh BuildSplitHullShell(
        string name,
        float startDeg,
        float endDeg,
        float zStart,
        float zEnd,
        float wallThickness = 0.016f,
        int zSteps = 26,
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

        // Outer shell faces outward; inner shell faces inward.
        AddPatch(true, false);
        AddPatch(false, true);

        // Longitudinal cutaway seam caps at startRad and endRad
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
                uvs.Add(new Vector2(0f, tz));
                verts.Add(new Vector3(ca * rIn, sa * rIn, z));
                uvs.Add(new Vector2(1f, tz));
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

        // Fore & aft annular ring caps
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
                uvs.Add(new Vector2(tt, 1f));
                verts.Add(new Vector3(ca * rIn, sa * rIn, z));
                uvs.Add(new Vector2(tt, 0f));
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
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>
    /// Builds a thick machined titanium ring bulkhead collar at radius [innerR, outerR].
    /// </summary>
    public static Mesh BuildBulkheadRingMesh(
        string name,
        float innerR,
        float outerR,
        float widthZ,
        int slices = 36)
    {
        var profile = new Vector2[]
        {
            new Vector2(outerR, -widthZ * 0.5f),
            new Vector2(outerR,  widthZ * 0.5f),
            new Vector2(innerR,  widthZ * 0.5f),
            new Vector2(innerR, -widthZ * 0.5f),
        };
        return RevolveProfile(name, profile, slices);
    }

    /// <summary>
    /// Builds an airfoil Kort-nozzle / duct cowling with smooth rounded intake & exit lips.
    /// </summary>
    public static Mesh BuildAirfoilShroudMesh(
        string name,
        float innerR,
        float outerR,
        float length,
        int slices = 32)
    {
        float midR = 0.5f * (innerR + outerR);
        float halfT = 0.5f * (outerR - innerR);
        float hl = length * 0.5f;

        const int pts = 16;
        var profile = new Vector2[pts];
        for (int i = 0; i < pts; i++)
        {
            float ang = (float)i / pts * Mathf.PI * 2f;
            float zLocal = Mathf.Sin(ang) * hl;
            // Slightly flared intake (+z) and tapered exhaust (-z)
            float intakeFlare = Mathf.Clamp01(0.5f + 0.5f * Mathf.Sin(ang)) * halfT * 0.35f;
            float rLocal = midR + Mathf.Cos(ang) * halfT + intakeFlare * Mathf.Sign(Mathf.Cos(ang) + 0.2f) * 0.3f;
            profile[i] = new Vector2(rLocal, zLocal);
        }
        return RevolveProfile(name, profile, slices);
    }

    /// <summary>
    /// Builds a sculpted, twisted marine hydrofoil propeller blade extending along +Y from innerR to outerR.
    /// </summary>
    public static Mesh BuildSkewedPropellerBlade(
        string name,
        float innerR,
        float outerR,
        float maxChord,
        float thickness,
        float pitchStartDeg,
        float pitchEndDeg,
        float sweepAngleDeg,
        int spanSegs = 6,
        int chordSegs = 8)
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        int ringStride = chordSegs + 1;

        for (int s = 0; s <= spanSegs; s++)
        {
            float v = (float)s / spanSegs;
            float r = Mathf.Lerp(innerR, outerR, v);
            // Parabolic marine blade chord envelope (widest around 60% span, rounded tip)
            float chordEnv = Mathf.Clamp(Mathf.Sin(Mathf.PI * (0.14f + 0.84f * v)), 0.14f, 1.0f);
            float chord = maxChord * chordEnv;
            float thk = thickness * Mathf.Lerp(1.0f, 0.32f, v);
            float pitchRad = Mathf.Lerp(pitchStartDeg, pitchEndDeg, v) * Mathf.Deg2Rad;
            float skewOffset = Mathf.Sin(v * Mathf.PI * 0.5f) * Mathf.Tan(sweepAngleDeg * Mathf.Deg2Rad) * (outerR - innerR) * 0.4f;

            for (int c = 0; c <= chordSegs; c++)
            {
                // Traverse closed foil loop [-0.5..+0.5]
                float phase = (float)c / chordSegs * Mathf.PI * 2f;
                float xc = 0.5f * Mathf.Cos(phase) * chord - skewOffset;
                float yc = 0.5f * Mathf.Sin(phase) * thk;

                // Twist blade section around radial (+Y) axis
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

        // Cap tip cleanly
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

    /// <summary>
    /// Builds a swept symmetric NACA-0012 hydrofoil fin extending along +Y from y=0 to y=span.
    /// </summary>
    public static Mesh BuildSweptNacaFin(
        string name,
        float rootChord,
        float tipChord,
        float span,
        float maxThickness,
        float sweepBack)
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
                // Smooth closed NACA-like loop around chord
                float ang = u * Mathf.PI * 2f;
                float xc = 0.5f * (1f + Mathf.Cos(ang)); // 1 (LE) -> 0 (TE) -> 1 (LE)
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
    /// Procedural composite weave + panel seam + safety accent stripe texture (256x256).
    /// Lightweight 256 KB footprint suitable for integrated GPU.
    /// </summary>
    public static Texture2D CreateCompositeHullTexture()
    {
        const int w = 256;
        const int h = 256;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, true)
        {
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Bilinear
        };

        Color baseDark = new Color(0.14f, 0.19f, 0.26f, 1f);
        Color weaveAlt = new Color(0.17f, 0.23f, 0.31f, 1f);
        Color seamDark = new Color(0.06f, 0.08f, 0.12f, 1f);
        Color accentCyan = new Color(0.12f, 0.62f, 0.78f, 1f);

        for (int y = 0; y < h; y++)
        {
            float ty = (float)y / h;
            bool isSeamZ = (y % 48 == 0) || (y % 48 == 1);
            bool isHazardBand = (ty > 0.74f && ty < 0.77f);
            for (int x = 0; x < w; x++)
            {
                bool isSeamT = (x % 64 == 0);
                bool checker = ((x / 4) + (y / 4)) % 2 == 0;
                Color c = checker ? baseDark : weaveAlt;
                if (isHazardBand) c = Color.Lerp(c, accentCyan, 0.75f);
                if (isSeamZ || isSeamT) c = seamDark;
                tex.SetPixel(x, y, c);
            }
        }
        tex.Apply(true);
        return tex;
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
                float r = profile[p].x;
                float z = profile[p].y;
                verts.Add(new Vector3(ca * r, sa * r, z));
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
