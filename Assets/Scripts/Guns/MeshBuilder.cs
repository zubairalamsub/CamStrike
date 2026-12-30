using System.Collections.Generic;
using UnityEngine;

namespace CamStrike
{
    /// <summary>
    /// Builds hard-surface weapon parts from code: bevelled side-profile extrusions and turned (lathe) parts.
    /// Axes: z = towards the muzzle, y = up, x = right. One unit is 10 cm.
    /// </summary>
    public class MeshBuilder
    {
        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<Vector3> normals = new List<Vector3>();
        readonly List<Color> colors = new List<Color>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<int> tris = new List<int>();

        /// <summary>Applied to everything added after it is set.</summary>
        public Matrix4x4 Transform = Matrix4x4.identity;

        /// <summary>Paint for the next parts: rgb = colour, metal 0..1, glow 0..1.</summary>
        public MeshBuilder Paint(Color rgb, float metal = 0f, float glow = 0f)
        {
            paint = new Color(rgb.r, rgb.g, rgb.b, metal);
            paintGlow = glow;
            return this;
        }

        Color paint = Color.gray;
        float paintGlow;

        int Vert(Vector3 p, Vector3 n)
        {
            verts.Add(Transform.MultiplyPoint3x4(p));
            normals.Add(Transform.MultiplyVector(n).normalized);
            colors.Add(paint);
            uvs.Add(new Vector2(paintGlow, 0));
            return verts.Count - 1;
        }

        /// <summary>Adds a triangle facing <paramref name="outward"/>, whichever way round the points are given.</summary>
        void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 outward, Vector3? na = null, Vector3? nb = null, Vector3? nc = null)
        {
            var face = Vector3.Cross(b - a, c - a);
            if (face.sqrMagnitude < 1e-12f) return;
            bool flip = Vector3.Dot(face, outward) < 0f;
            var n = (flip ? -face : face).normalized;
            int ia = Vert(a, na ?? n), ib = Vert(b, nb ?? n), ic = Vert(c, nc ?? n);
            tris.Add(ia);
            tris.Add(flip ? ic : ib);
            tris.Add(flip ? ib : ic);
        }

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
        {
            Tri(a, b, c, outward);
            Tri(a, c, d, outward);
        }

        /// <summary>
        /// Side profile (pairs of z, y) pushed out to a width, with bevelled edges that catch the light.
        /// </summary>
        public MeshBuilder Profile(float width, float bevel, params float[] zy)
        {
            var poly = new List<Vector2>();
            for (int i = 0; i + 1 < zy.Length; i += 2) poly.Add(new Vector2(zy[i], zy[i + 1]));
            return Extrude(poly, 0f, width, bevel);
        }

        public MeshBuilder Extrude(List<Vector2> poly, float centerX, float width, float bevel)
        {
            if (Area(poly) < 0f) poly.Reverse(); // counter-clockwise in (z, y)
            int n = poly.Count;
            var inset = new List<Vector2>(n);
            for (int i = 0; i < n; i++)
            {
                var p = poly[i];
                var e0 = (p - poly[(i + n - 1) % n]).normalized;
                var e1 = (poly[(i + 1) % n] - p).normalized;
                var n0 = new Vector2(-e0.y, e0.x); // inward for counter-clockwise
                var n1 = new Vector2(-e1.y, e1.x);
                var m = n0 + n1;
                float k = Mathf.Max(0.35f, 1f + Vector2.Dot(n0, n1));
                inset.Add(p + m / k * bevel);
            }

            float h = width * 0.5f;
            foreach (float side in new[] { 1f, -1f })
            {
                float xOut = centerX + side * h, xIn = centerX + side * (h - bevel);
                foreach (var t in Triangulate(inset))
                    Tri(P(inset[t.x], xOut), P(inset[t.y], xOut), P(inset[t.z], xOut), Vector3.right * side);
                if (bevel <= 0f) continue;
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    var o = Outward(poly[i], poly[j]);
                    Quad(P(poly[i], xIn), P(poly[j], xIn), P(inset[j], xOut), P(inset[i], xOut), new Vector3(side, o.y, o.z));
                }
            }
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Quad(P(poly[i], centerX - h + bevel), P(poly[j], centerX - h + bevel),
                     P(poly[j], centerX + h - bevel), P(poly[i], centerX + h - bevel), Outward(poly[i], poly[j]));
            }
            return this;
        }

        static Vector3 P(Vector2 zy, float x) => new Vector3(x, zy.y, zy.x);

        static Vector3 Outward(Vector2 a, Vector2 b)
        {
            var e = (b - a).normalized;
            return new Vector3(0, -e.x, e.y);
        }

        /// <summary>Box given by its centre and size, with chamfered edges.</summary>
        public MeshBuilder Box(float x, float y, float z, float sx, float sy, float sz, float bevel = 0.02f)
        {
            bevel = Mathf.Min(bevel, Mathf.Min(sx, Mathf.Min(sy, sz)) * 0.45f);
            float hz = sz * 0.5f, hy = sy * 0.5f, b = bevel;
            var poly = new List<Vector2>
            {
                new Vector2(z - hz + b, y - hy), new Vector2(z + hz - b, y - hy),
                new Vector2(z + hz, y - hy + b), new Vector2(z + hz, y + hy - b),
                new Vector2(z + hz - b, y + hy), new Vector2(z - hz + b, y + hy),
                new Vector2(z - hz, y + hy - b), new Vector2(z - hz, y - hy + b),
            };
            return Extrude(poly, x, sx, b * 0.6f);
        }

        /// <summary>Turned part along z: pairs of (z, radius). Start or end with radius 0 to close it.</summary>
        public MeshBuilder Lathe(float x, float y, int segments, params float[] zr)
        {
            for (int k = 0; k + 3 < zr.Length; k += 2)
            {
                float z0 = zr[k], r0 = zr[k + 1], z1 = zr[k + 2], r1 = zr[k + 3];
                // slope of this band gives the forward/backward tilt of its normal
                var slope = new Vector2(z1 - z0, r1 - r0);
                if (slope.sqrMagnitude < 1e-10f) continue;
                slope.Normalize();
                float nr = slope.x, nz = -slope.y;
                for (int s = 0; s < segments; s++)
                {
                    float a0 = s * Mathf.PI * 2f / segments, a1 = (s + 1) * Mathf.PI * 2f / segments;
                    var d0 = new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0);
                    var d1 = new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0);
                    var o = new Vector3(x, y, 0);
                    Vector3 p00 = o + d0 * r0 + Vector3.forward * z0, p01 = o + d1 * r0 + Vector3.forward * z0;
                    Vector3 p10 = o + d0 * r1 + Vector3.forward * z1, p11 = o + d1 * r1 + Vector3.forward * z1;
                    var n0 = d0 * nr + Vector3.forward * nz;
                    var n1 = d1 * nr + Vector3.forward * nz;
                    var mid = n0 + n1;
                    Tri(p00, p01, p11, mid, n0, n1, n1);
                    Tri(p00, p11, p10, mid, n0, n1, n0);
                }
            }
            return this;
        }

        /// <summary>Small round part across the gun (pins, screws), sticking out on the right (+x) and left.</summary>
        public MeshBuilder Pin(float y, float z, float radius, float width, int segments = 10)
        {
            var keep = Transform;
            Transform = keep * Matrix4x4.TRS(new Vector3(0, y, z), Quaternion.Euler(0, 90, 0), Vector3.one);
            float h = width * 0.5f;
            Lathe(0, 0, segments, -h, 0, -h, radius * 0.75f, -h + radius * 0.25f, radius, h - radius * 0.25f, radius, h, radius * 0.75f, h, 0);
            Transform = keep;
            return this;
        }

        /// <summary>Slotted accessory rail along the top.</summary>
        public MeshBuilder Rail(float y, float z0, float z1, float width)
        {
            Box(0, y, (z0 + z1) * 0.5f, width * 0.8f, 0.05f, z1 - z0, 0.01f);
            for (float z = z0 + 0.05f; z < z1 - 0.03f; z += 0.13f)
                Box(0, y + 0.045f, z, width, 0.05f, 0.07f, 0.015f);
            return this;
        }

        public Mesh Build(string name)
        {
            var m = new Mesh { name = name };
            if (verts.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(verts);
            m.SetNormals(normals);
            m.SetColors(colors);
            m.SetUVs(0, uvs);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        // ------------------------------------------------------------- polygon helpers

        static float Area(List<Vector2> p)
        {
            float a = 0;
            for (int i = 0; i < p.Count; i++)
            {
                var q = p[(i + 1) % p.Count];
                a += p[i].x * q.y - q.x * p[i].y;
            }
            return a * 0.5f;
        }

        /// <summary>Ear clipping; fine for the small profiles used here.</summary>
        static List<Vector3Int> Triangulate(List<Vector2> p)
        {
            var result = new List<Vector3Int>();
            var idx = new List<int>();
            for (int i = 0; i < p.Count; i++) idx.Add(i);
            int guard = 0;
            while (idx.Count > 3 && guard++ < 500)
            {
                bool cut = false;
                for (int i = 0; i < idx.Count; i++)
                {
                    int a = idx[(i + idx.Count - 1) % idx.Count], b = idx[i], c = idx[(i + 1) % idx.Count];
                    if (Cross(p[a], p[b], p[c]) <= 1e-7f) continue;
                    bool blocked = false;
                    foreach (int k in idx)
                    {
                        if (k == a || k == b || k == c) continue;
                        if (Cross(p[a], p[b], p[k]) >= 0 && Cross(p[b], p[c], p[k]) >= 0 && Cross(p[c], p[a], p[k]) >= 0) { blocked = true; break; }
                    }
                    if (blocked) continue;
                    result.Add(new Vector3Int(a, b, c));
                    idx.RemoveAt(i);
                    cut = true;
                    break;
                }
                if (!cut) break;
            }
            if (idx.Count == 3) result.Add(new Vector3Int(idx[0], idx[1], idx[2]));
            return result;
        }

        static float Cross(Vector2 a, Vector2 b, Vector2 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
    }
}
