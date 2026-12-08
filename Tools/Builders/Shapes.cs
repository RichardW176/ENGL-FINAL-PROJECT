// Procedural models. Everything the scene builders shape beyond a plain box comes from here: boxes with
// rounded edges, shapes turned on a lathe, tubes swept along a path, rings, rocks, ground. Meshes are made
// at their real size in metres, so objects keep a scale of 1 and bevels stay the same width whatever the
// size. Each builder saves its meshes together in one asset under Assets/Meshes.
namespace CleanInstall.Build
{
    using System;
    using System.Collections.Generic;
    using UnityEditor;
    using UnityEngine;
    using UnityEngine.Rendering;

    public static class Shape
    {
        static string libraryPath;
        static Mesh library;
        static readonly Dictionary<string, Mesh> cache = new Dictionary<string, Mesh>();

        /// <summary>Opens (and empties) the mesh asset this builder saves into: Assets/Meshes/&lt;name&gt;.asset.</summary>
        public static void Begin(string name)
        {
            B.EnsureDir("Assets/Meshes");
            libraryPath = "Assets/Meshes/" + name + ".asset";
            cache.Clear();
            library = AssetDatabase.LoadAssetAtPath<Mesh>(libraryPath);
            if (library == null)
            {
                library = new Mesh { name = name };
                AssetDatabase.CreateAsset(library, libraryPath);
            }
            else
            {
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(libraryPath))
                    if (o != null && o != library) UnityEngine.Object.DestroyImmediate(o, true);
            }
        }

        public static void End()
        {
            if (library != null) EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
        }

        static Mesh Keep(string key, Func<Mesh> make)
        {
            if (cache.TryGetValue(key, out var mesh)) return mesh;
            if (libraryPath == null) throw new Exception("Shape.Begin was not called before making a mesh.");
            mesh = make();
            mesh.name = key;
            AssetDatabase.AddObjectToAsset(mesh, libraryPath);
            cache[key] = mesh;
            return mesh;
        }

        static string F(float v) => v.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture);

        // ------------------------------------------------------------------ mesh assembly
        /// <summary>Collects vertices and faces; fixes each face's winding from its vertex normals, so makers need not think about it.</summary>
        sealed class Soup
        {
            public readonly List<Vector3> verts = new List<Vector3>();
            public readonly List<Vector3> normals = new List<Vector3>();
            public readonly List<int> tris = new List<int>();

            public int Add(Vector3 p, Vector3 n)
            {
                verts.Add(p);
                normals.Add(n);
                return verts.Count - 1;
            }

            public void Tri(int a, int b, int c)
            {
                Vector3 face = Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]);
                if (face.sqrMagnitude < 1e-14f) return;
                if (Vector3.Dot(face, normals[a] + normals[b] + normals[c]) < 0f) { tris.Add(a); tris.Add(c); tris.Add(b); }
                else { tris.Add(a); tris.Add(b); tris.Add(c); }
            }

            public void Quad(int a, int b, int c, int d)
            {
                Tri(a, b, c);
                Tri(a, c, d);
            }

            public Mesh ToMesh(bool recalculateNormals = false)
            {
                var m = new Mesh();
                if (verts.Count > 65000) m.indexFormat = IndexFormat.UInt32;
                m.SetVertices(verts);
                m.SetNormals(normals);
                m.SetTriangles(tris, 0);
                if (recalculateNormals) m.RecalculateNormals();
                m.RecalculateBounds();
                return m;
            }
        }

        // ------------------------------------------------------------------ rounded box
        /// <summary>A box, centred on the origin, whose edges and corners are rounded to <paramref name="radius"/>.</summary>
        public static Mesh RoundedBox(Vector3 size, float radius, int segments = 2)
        {
            radius = Mathf.Clamp(radius, 0f, Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * 0.5f);
            if (radius < 0.0004f) { radius = 0f; segments = 1; }
            return Keep("box " + F(size.x) + "x" + F(size.y) + "x" + F(size.z) + " r" + F(radius) + (segments != 2 ? " s" + segments : ""), () =>
            {
                var soup = new Soup();
                var coords = new[] { Coords(size.x, radius, segments), Coords(size.y, radius, segments), Coords(size.z, radius, segments) };
                Vector3 half = size * 0.5f;
                for (int axis = 0; axis < 3; axis++)
                    for (int side = 0; side < 2; side++)
                    {
                        int u = (axis + 1) % 3, v = (axis + 2) % 3;
                        float[] cu = coords[u], cv = coords[v];
                        var index = new int[cu.Length, cv.Length];
                        for (int i = 0; i < cu.Length; i++)
                            for (int j = 0; j < cv.Length; j++)
                            {
                                Vector3 p = Vector3.zero;
                                p[axis] = side == 0 ? 0f : size[axis];
                                p[u] = cu[i];
                                p[v] = cv[j];
                                Vector3 inner = new Vector3(Mathf.Clamp(p.x, radius, size.x - radius), Mathf.Clamp(p.y, radius, size.y - radius), Mathf.Clamp(p.z, radius, size.z - radius));
                                Vector3 n = p - inner;
                                if (n.sqrMagnitude < 1e-12f) { n = Vector3.zero; n[axis] = side == 0 ? -1f : 1f; }
                                n.Normalize();
                                index[i, j] = soup.Add(inner + n * radius - half, n);
                            }
                        for (int i = 0; i < cu.Length - 1; i++)
                            for (int j = 0; j < cv.Length - 1; j++)
                                soup.Quad(index[i, j], index[i + 1, j], index[i + 1, j + 1], index[i, j + 1]);
                    }
                return soup.ToMesh();
            });
        }

        /// <summary>Where to cut a box edge of this length so its rounded ends come out as even arcs.</summary>
        static float[] Coords(float length, float r, int segments)
        {
            var list = new List<float>();
            if (r <= 0f) { list.Add(0f); list.Add(length); return list.ToArray(); }
            for (int k = 0; k <= segments; k++) list.Add(r * (1f - Mathf.Tan(Mathf.PI * 0.25f * (segments - k) / segments)));
            bool flat = length - 2f * r > 0.0002f;
            for (int k = segments; k >= 0; k--)
            {
                if (k == segments && !flat) continue;   // no flat stretch: the two ends meet in the middle
                list.Add(length - r * (1f - Mathf.Tan(Mathf.PI * 0.25f * (segments - k) / segments)));
            }
            return list.ToArray();
        }

        // ------------------------------------------------------------------ plate
        /// <summary>
        /// A flat plate with rounded corners: screens, signs, door leaves, table tops. It stands in the XY plane,
        /// centred on the origin, <paramref name="thickness"/> deep along Z.
        /// </summary>
        public static Mesh Plate(Vector2 size, float corner, float thickness, int cornerSegments = 6)
        {
            corner = Mathf.Clamp(corner, 0f, Mathf.Min(size.x, size.y) * 0.5f);
            if (corner < 0.0005f) { corner = 0f; cornerSegments = 1; }   // square corners: two points in one place, one normal each
            return Keep("plate " + F(size.x) + "x" + F(size.y) + " c" + F(corner) + " t" + F(thickness), () =>
            {
                var outline = new List<Vector2>();
                var outward = new List<Vector2>();
                float hx = size.x * 0.5f, hy = size.y * 0.5f;
                Vector2[] centres =
                {
                    new Vector2(hx - corner, hy - corner), new Vector2(-hx + corner, hy - corner),
                    new Vector2(-hx + corner, -hy + corner), new Vector2(hx - corner, -hy + corner),
                };
                for (int c = 0; c < 4; c++)
                    for (int k = 0; k <= cornerSegments; k++)
                    {
                        float a = (c * 90f + k * 90f / cornerSegments) * Mathf.Deg2Rad;
                        var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                        outline.Add(centres[c] + dir * corner);
                        outward.Add(dir);
                    }

                var soup = new Soup();
                float hz = thickness * 0.5f;
                int n = outline.Count;
                for (int face = 0; face < 2; face++)
                {
                    float z = face == 0 ? -hz : hz;
                    Vector3 normal = face == 0 ? Vector3.back : Vector3.forward;
                    int centre = soup.Add(new Vector3(0f, 0f, z), normal);
                    int first = soup.verts.Count;
                    for (int i = 0; i < n; i++) soup.Add(new Vector3(outline[i].x, outline[i].y, z), normal);
                    for (int i = 0; i < n; i++) soup.Tri(centre, first + i, first + (i + 1) % n);
                }
                int rim = soup.verts.Count;
                for (int i = 0; i < n; i++)
                {
                    var normal = new Vector3(outward[i].x, outward[i].y, 0f);
                    soup.Add(new Vector3(outline[i].x, outline[i].y, -hz), normal);
                    soup.Add(new Vector3(outline[i].x, outline[i].y, hz), normal);
                }
                for (int i = 0; i < n; i++)
                {
                    int a = rim + i * 2, b = rim + ((i + 1) % n) * 2;
                    soup.Quad(a, b, b + 1, a + 1);
                }
                return soup.ToMesh();
            });
        }

        // ------------------------------------------------------------------ lathe
        /// <summary>
        /// A shape turned about the Y axis. The profile is a line of (radius, height) points from bottom to top.
        /// It is smooth where the points flow on and creased where a point is given twice.
        /// </summary>
        public static Mesh Lathe(IList<Vector2> profile, int sides = 32)
        {
            var key = new System.Text.StringBuilder("lathe " + sides);
            foreach (var p in profile) key.Append(' ').Append(F(p.x)).Append(',').Append(F(p.y));
            return Keep(key.ToString(), () =>
            {
                // Normals point to the right of the direction the profile is drawn in, so it has to run
                // out along the bottom, up the outside and back in along the top. If it was drawn the
                // other way round, turn it over rather than produce an inside-out shape.
                float area = 0f;
                for (int i = 0; i < profile.Count; i++)
                {
                    Vector2 a = profile[i], b = profile[(i + 1) % profile.Count];
                    area += a.x * b.y - b.x * a.y;
                }
                if (area < -1e-7f)
                {
                    var turned = new List<Vector2>(profile);
                    turned.Reverse();
                    profile = turned;
                }

                int count = profile.Count;
                var soup = new Soup();
                var ring = new int[count];
                for (int i = 0; i < count; i++)
                {
                    bool sameAsPrev = i > 0 && (profile[i] - profile[i - 1]).sqrMagnitude < 1e-10f;
                    bool sameAsNext = i < count - 1 && (profile[i] - profile[i + 1]).sqrMagnitude < 1e-10f;
                    // A doubled point is a crease: its first copy belongs to the surface below, its second to the surface above.
                    Vector2 n = Vector2.zero;
                    if (sameAsNext && i > 0 && !sameAsPrev) n = SegmentNormal(profile[i - 1], profile[i]);
                    else if (sameAsPrev && i < count - 1 && !sameAsNext) n = SegmentNormal(profile[i], profile[i + 1]);
                    else
                    {
                        if (i > 0 && !sameAsPrev) n += SegmentNormal(profile[i - 1], profile[i]);
                        if (i < count - 1 && !sameAsNext) n += SegmentNormal(profile[i], profile[i + 1]);
                    }
                    if (n.sqrMagnitude < 1e-10f) n = Vector2.right;
                    n.Normalize();

                    ring[i] = soup.verts.Count;
                    for (int s = 0; s <= sides; s++)
                    {
                        float a = s / (float)sides * Mathf.PI * 2f;
                        float cos = Mathf.Cos(a), sin = Mathf.Sin(a);
                        soup.Add(new Vector3(profile[i].x * cos, profile[i].y, profile[i].x * sin), new Vector3(n.x * cos, n.y, n.x * sin));
                    }
                }
                for (int i = 0; i < count - 1; i++)
                {
                    if ((profile[i] - profile[i + 1]).sqrMagnitude < 1e-10f) continue;
                    for (int s = 0; s < sides; s++)
                        soup.Quad(ring[i] + s, ring[i] + s + 1, ring[i + 1] + s + 1, ring[i + 1] + s);
                }
                return soup.ToMesh();
            });
        }

        static Vector2 SegmentNormal(Vector2 a, Vector2 b)
        {
            Vector2 d = b - a;
            if (d.sqrMagnitude < 1e-12f) return Vector2.zero;
            d.Normalize();
            return new Vector2(d.y, -d.x);   // outward for a profile drawn bottom to top
        }

        /// <summary>
        /// Rounds a profile off: a smooth curve through the given points, keeping a crease wherever a point is
        /// given twice. <paramref name="steps"/> is how many pieces each span is cut into.
        /// </summary>
        public static List<Vector2> Smooth(IList<Vector2> points, int steps = 5)
        {
            var result = new List<Vector2>();
            int start = 0;
            for (int i = 0; i < points.Count; i++)
            {
                bool breakHere = i == points.Count - 1 || (points[i] - points[i + 1]).sqrMagnitude < 1e-10f;
                if (!breakHere) continue;
                // one smooth run: points[start..i]
                int n = i - start + 1;
                if (n == 1) result.Add(points[start]);
                else
                    for (int k = 0; k < n - 1; k++)
                    {
                        Vector2 p0 = points[start + Mathf.Max(k - 1, 0)], p1 = points[start + k], p2 = points[start + k + 1], p3 = points[start + Mathf.Min(k + 2, n - 1)];
                        for (int s = 0; s < steps; s++) result.Add(CatmullRom(p0, p1, p2, p3, s / (float)steps));
                        if (k == n - 2) result.Add(p2);
                    }
                start = i + 1;
            }
            return result;
        }

        /// <summary>A smooth curve in space through the given points.</summary>
        public static List<Vector3> Smooth(IList<Vector3> points, int steps = 6)
        {
            var result = new List<Vector3>();
            int n = points.Count;
            for (int k = 0; k < n - 1; k++)
            {
                Vector3 p0 = points[Mathf.Max(k - 1, 0)], p1 = points[k], p2 = points[k + 1], p3 = points[Mathf.Min(k + 2, n - 1)];
                for (int s = 0; s < steps; s++) result.Add(CatmullRom(p0, p1, p2, p3, s / (float)steps));
            }
            result.Add(points[n - 1]);
            return result;
        }

        static Vector2 CatmullRom(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * ((2f * p1) + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * ((2f * p1) + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        /// <summary>Points along a circular arc in the XY plane, centred on the origin, from one angle to another (degrees, 0 = +X, 90 = +Y).</summary>
        public static List<Vector3> Arc(float radius, float fromDegrees, float toDegrees, int steps = 16)
        {
            var list = new List<Vector3>();
            for (int i = 0; i <= steps; i++)
            {
                float a = Mathf.Lerp(fromDegrees, toDegrees, i / (float)steps) * Mathf.Deg2Rad;
                list.Add(new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f));
            }
            return list;
        }

        // ------------------------------------------------------------------ tube
        public static Mesh Tube(IList<Vector3> path, float radius, int sides = 10, bool roundEnds = true)
        {
            var radii = new float[path.Count];
            for (int i = 0; i < radii.Length; i++) radii[i] = radius;
            return Tube(path, radii, sides, roundEnds);
        }

        /// <summary>A round tube swept along a path, with its own radius at each point. Ends are domed or cut flat.</summary>
        public static Mesh Tube(IList<Vector3> path, IList<float> radii, int sides = 10, bool roundEnds = true)
        {
            var key = new System.Text.StringBuilder("tube " + sides + (roundEnds ? "r" : "f"));
            for (int i = 0; i < path.Count; i++)
                key.Append(' ').Append(F(path[i].x)).Append(',').Append(F(path[i].y)).Append(',').Append(F(path[i].z)).Append(':').Append(F(radii[i]));
            return Keep(key.ToString(), () =>
            {
                int count = path.Count;
                var soup = new Soup();

                // A frame carried along the path without twisting.
                var tangents = new Vector3[count];
                for (int i = 0; i < count; i++)
                {
                    Vector3 t = path[Mathf.Min(i + 1, count - 1)] - path[Mathf.Max(i - 1, 0)];
                    tangents[i] = t.sqrMagnitude < 1e-12f ? Vector3.up : t.normalized;
                }
                Vector3 side = Vector3.Cross(tangents[0], Mathf.Abs(tangents[0].y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                var sidesAt = new Vector3[count];
                sidesAt[0] = side;
                for (int i = 1; i < count; i++)
                {
                    Vector3 s = sidesAt[i - 1] - tangents[i] * Vector3.Dot(sidesAt[i - 1], tangents[i]);
                    sidesAt[i] = s.sqrMagnitude < 1e-10f ? Vector3.Cross(tangents[i], Vector3.up).normalized : s.normalized;
                }

                var rings = new List<int>();
                void Ring(Vector3 centre, Vector3 tangent, Vector3 sideDir, float r, float lean)
                {
                    // lean tips the normals along the tangent: used on the domed ends
                    Vector3 up = Vector3.Cross(tangent, sideDir);
                    rings.Add(soup.verts.Count);
                    for (int s = 0; s <= sides; s++)
                    {
                        float a = s / (float)sides * Mathf.PI * 2f;
                        Vector3 radial = sideDir * Mathf.Cos(a) + up * Mathf.Sin(a);
                        soup.Add(centre + radial * r, (radial * Mathf.Sqrt(Mathf.Max(0f, 1f - lean * lean)) + tangent * lean).normalized);
                    }
                }

                const int dome = 3;
                if (roundEnds)
                    for (int k = dome; k >= 1; k--)
                    {
                        float a = k / (float)dome * Mathf.PI * 0.5f;
                        Ring(path[0] - tangents[0] * radii[0] * Mathf.Sin(a), tangents[0], sidesAt[0], Mathf.Max(radii[0] * Mathf.Cos(a), 0.0001f), -Mathf.Sin(a));
                    }
                for (int i = 0; i < count; i++) Ring(path[i], tangents[i], sidesAt[i], radii[i], 0f);
                if (roundEnds)
                    for (int k = 1; k <= dome; k++)
                    {
                        float a = k / (float)dome * Mathf.PI * 0.5f;
                        Ring(path[count - 1] + tangents[count - 1] * radii[count - 1] * Mathf.Sin(a), tangents[count - 1], sidesAt[count - 1], Mathf.Max(radii[count - 1] * Mathf.Cos(a), 0.0001f), Mathf.Sin(a));
                    }

                for (int i = 0; i < rings.Count - 1; i++)
                    for (int s = 0; s < sides; s++)
                        soup.Quad(rings[i] + s, rings[i] + s + 1, rings[i + 1] + s + 1, rings[i + 1] + s);

                if (!roundEnds)
                {
                    // flat caps
                    for (int end = 0; end < 2; end++)
                    {
                        int i = end == 0 ? 0 : count - 1;
                        Vector3 n = end == 0 ? -tangents[i] : tangents[i];
                        Vector3 up = Vector3.Cross(tangents[i], sidesAt[i]);
                        int centre = soup.Add(path[i], n);
                        int first = soup.verts.Count;
                        for (int s = 0; s <= sides; s++)
                        {
                            float a = s / (float)sides * Mathf.PI * 2f;
                            soup.Add(path[i] + (sidesAt[i] * Mathf.Cos(a) + up * Mathf.Sin(a)) * radii[i], n);
                        }
                        for (int s = 0; s < sides; s++) soup.Tri(centre, first + s, first + s + 1);
                    }
                }
                return soup.ToMesh();
            });
        }

        // ------------------------------------------------------------------ ring
        /// <summary>A ring lying flat (around the Y axis). <paramref name="thickness"/> is the radius of its round section.</summary>
        public static Mesh Torus(float radius, float thickness, int around = 48, int sides = 10)
        {
            return Keep("ring " + F(radius) + " t" + F(thickness) + " " + around + "x" + sides, () =>
            {
                var soup = new Soup();
                for (int i = 0; i <= around; i++)
                {
                    float a = i / (float)around * Mathf.PI * 2f;
                    Vector3 outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    for (int s = 0; s <= sides; s++)
                    {
                        float b = s / (float)sides * Mathf.PI * 2f;
                        Vector3 n = outward * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b);
                        soup.Add(outward * radius + n * thickness, n);
                    }
                }
                int row = sides + 1;
                for (int i = 0; i < around; i++)
                    for (int s = 0; s < sides; s++)
                        soup.Quad(i * row + s, (i + 1) * row + s, (i + 1) * row + s + 1, i * row + s + 1);
                return soup.ToMesh();
            });
        }

        // ------------------------------------------------------------------ ball
        /// <summary>A ball with evenly sized faces (Unity's own sphere bunches up at the poles). Radius 1 unless scaled.</summary>
        public static Mesh Ball(int detail = 3)
        {
            return Keep("ball " + detail, () => Icosphere(detail, p => p));
        }

        /// <summary>
        /// A water-worn boulder about one metre across before scaling: a ball pushed in and out by noise, sitting
        /// a little into the ground. Each seed gives a different stone.
        /// </summary>
        public static Mesh Rock(int seed, float roughness = 0.35f, int detail = 3)
        {
            return Keep("rock " + seed + " " + F(roughness) + " " + detail, () => Icosphere(detail, p =>
            {
                float n = Noise3(p * 1.4f + Vector3.one * (seed * 7.31f)) * 0.65f + Noise3(p * 3.1f + Vector3.one * (seed * 3.17f)) * 0.35f;
                Vector3 q = p * (1f + (n - 0.5f) * 2f * roughness);
                q.y *= 0.72f;
                if (q.y < -0.3f) q.y = -0.3f + (q.y + 0.3f) * 0.2f;   // flattened where it meets the ground
                return q * 0.5f;
            }));
        }

        static Mesh Icosphere(int detail, Func<Vector3, Vector3> shape)
        {
            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            var verts = new List<Vector3>
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            for (int i = 0; i < verts.Count; i++) verts[i] = verts[i].normalized;
            var tris = new List<int>
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            };
            var midpoints = new Dictionary<long, int>();
            int Mid(int a, int b)
            {
                long k = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                if (midpoints.TryGetValue(k, out int m)) return m;
                verts.Add(((verts[a] + verts[b]) * 0.5f).normalized);
                midpoints[k] = verts.Count - 1;
                return verts.Count - 1;
            }
            for (int d = 0; d < detail; d++)
            {
                var next = new List<int>(tris.Count * 4);
                for (int i = 0; i < tris.Count; i += 3)
                {
                    int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                    int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                    next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                tris = next;
            }
            var shaped = new Vector3[verts.Count];
            for (int i = 0; i < shaped.Length; i++) shaped[i] = shape(verts[i]);
            var mesh = new Mesh();
            mesh.SetVertices(shaped);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // ------------------------------------------------------------------ ground
        /// <summary>
        /// A sheet of ground in the XZ plane, centred on the origin, whose height comes from a function of (x, z) in metres.
        /// </summary>
        public static Mesh Ground(string name, float width, float length, int cellsX, int cellsZ, Func<float, float, float> height)
        {
            return Sheet(name, Marks(-width * 0.5f, width / cellsX, width * 0.5f), Marks(-length * 0.5f, length / cellsZ, length * 0.5f), height);
        }

        /// <summary>
        /// A sheet in the XZ plane with its rows and columns wherever they are asked for (see <see cref="Marks"/>), so it
        /// can be fine where the shape matters and coarse where it does not. Height comes from a function of (x, z).
        /// <paramref name="headroom"/> grows the bounds upward and downward, for sheets a shader will move.
        /// </summary>
        public static Mesh Sheet(string name, float[] xs, float[] zs, Func<float, float, float> height, float headroom = 0f)
        {
            return Keep("sheet " + name, () =>
            {
                int nx = xs.Length, nz = zs.Length;
                var verts = new Vector3[nx * nz];
                for (int z = 0; z < nz; z++)
                    for (int x = 0; x < nx; x++)
                        verts[z * nx + x] = new Vector3(xs[x], height(xs[x], zs[z]), zs[z]);
                var tris = new int[(nx - 1) * (nz - 1) * 6];
                int t = 0;
                for (int z = 0; z < nz - 1; z++)
                    for (int x = 0; x < nx - 1; x++)
                    {
                        int i = z * nx + x;
                        tris[t++] = i; tris[t++] = i + nx; tris[t++] = i + 1;
                        tris[t++] = i + 1; tris[t++] = i + nx; tris[t++] = i + nx + 1;
                    }
                var mesh = new Mesh();
                if (verts.Length > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.vertices = verts;
                mesh.triangles = tris;
                // The normals come from the height itself and not from the triangles, so that the coarse parts of
                // the sheet take the light as smoothly as the fine ones.
                const float e = 0.05f;
                var normals = new Vector3[verts.Length];
                for (int i = 0; i < verts.Length; i++)
                {
                    float px = verts[i].x, pz = verts[i].z;
                    normals[i] = new Vector3(height(px - e, pz) - height(px + e, pz), 2f * e, height(px, pz - e) - height(px, pz + e)).normalized;
                }
                mesh.normals = normals;
                mesh.RecalculateBounds();
                if (headroom > 0f)
                {
                    var b = mesh.bounds;
                    b.Expand(new Vector3(0f, headroom * 2f, 0f));
                    mesh.bounds = b;
                }
                return mesh;
            });
        }

        /// <summary>
        /// Coordinates for <see cref="Sheet"/>, written as start, step, end, step, end…: Marks(0, 0.25f, 10, 1, 24) runs
        /// from 0 to 10 in quarter-metre steps and on to 24 in metre steps.
        /// </summary>
        public static float[] Marks(params float[] v)
        {
            var list = new List<float> { v[0] };
            for (int i = 1; i + 1 < v.Length; i += 2)
            {
                float from = v[i - 1], to = v[i + 1];
                int n = Mathf.Max(1, Mathf.RoundToInt((to - from) / v[i]));
                for (int k = 1; k <= n; k++) list.Add(Mathf.Lerp(from, to, k / (float)n));
            }
            return list.ToArray();
        }

        // ------------------------------------------------------------------ noise
        static float Hash3(int x, int y, int z)
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + z * 1274126177);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / (float)0xFFFFFF;
        }

        /// <summary>Smooth noise in space, 0..1.</summary>
        public static float Noise3(Vector3 p)
        {
            int x0 = Mathf.FloorToInt(p.x), y0 = Mathf.FloorToInt(p.y), z0 = Mathf.FloorToInt(p.z);
            float fx = p.x - x0, fy = p.y - y0, fz = p.z - z0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            fz = fz * fz * (3f - 2f * fz);
            float a = Mathf.Lerp(Mathf.Lerp(Hash3(x0, y0, z0), Hash3(x0 + 1, y0, z0), fx), Mathf.Lerp(Hash3(x0, y0 + 1, z0), Hash3(x0 + 1, y0 + 1, z0), fx), fy);
            float b = Mathf.Lerp(Mathf.Lerp(Hash3(x0, y0, z0 + 1), Hash3(x0 + 1, y0, z0 + 1), fx), Mathf.Lerp(Hash3(x0, y0 + 1, z0 + 1), Hash3(x0 + 1, y0 + 1, z0 + 1), fx), fy);
            return Mathf.Lerp(a, b, fz);
        }

        /// <summary>Smooth noise on a plane, 0..1, in a few octaves.</summary>
        public static float Noise2(float x, float z, int octaves = 3)
        {
            float v = 0f, amp = 0.5f, total = 0f;
            for (int o = 0; o < octaves; o++)
            {
                v += Noise3(new Vector3(x, o * 13.7f, z)) * amp;
                total += amp;
                x *= 2.03f;
                z *= 2.03f;
                amp *= 0.5f;
            }
            return v / total;
        }
    }

    public static partial class B
    {
        /// <summary>Places a mesh made by <see cref="Shape"/>. No collider.</summary>
        public static GameObject Model(Transform parent, string name, Mesh mesh, Vector3 pos, Material m, bool castShadows = true, Vector3 euler = default, Vector3? scale = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            if (scale.HasValue) go.transform.localScale = scale.Value;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        /// <summary>
        /// A box with rounded edges, by centre and size. Same arguments as <see cref="Box"/>, plus the radius:
        /// about 0.01 for furniture, 0.004 for something machined, more for anything soft.
        /// </summary>
        public static GameObject RBox(Transform parent, string name, Vector3 center, Vector3 size, Material m, bool collider = true, bool castShadows = true, Vector3 euler = default, float radius = 0.012f)
        {
            size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
            var go = Model(parent, name, Shape.RoundedBox(size, radius), center, m, castShadows, euler);
            if (collider) go.AddComponent<BoxCollider>().size = size;
            return go;
        }

        /// <summary>
        /// A flat plate with rounded corners, <paramref name="size"/> wide and high, facing along its own Z
        /// (see <see cref="Shape.Plate"/>): screens, signs, table tops laid flat with a 90 degree turn about X.
        /// </summary>
        public static GameObject Slab(Transform parent, string name, Vector3 center, Vector2 size, float thickness, float corner, Material m, bool collider = false, bool castShadows = true, Vector3 euler = default)
        {
            var go = Model(parent, name, Shape.Plate(size, corner, thickness), center, m, castShadows, euler);
            if (collider) go.AddComponent<BoxCollider>().size = new Vector3(size.x, size.y, thickness);
            return go;
        }

        /// <summary>A shape turned on a lathe about its own Y axis; see <see cref="Shape.Lathe"/>.</summary>
        public static GameObject Turned(Transform parent, string name, Vector3 pos, IList<Vector2> profile, Material m, int sides = 32, bool castShadows = true, Vector3 euler = default)
        {
            return Model(parent, name, Shape.Lathe(profile, sides), pos, m, castShadows, euler);
        }

        /// <summary>A tube along a path given in the new object's own space.</summary>
        public static GameObject Pipe(Transform parent, string name, Vector3 pos, IList<Vector3> path, float radius, Material m, int sides = 10, bool castShadows = true, Vector3 euler = default)
        {
            return Model(parent, name, Shape.Tube(path, radius, sides), pos, m, castShadows, euler);
        }

        /// <summary>A tube whose thickness changes along its length: limbs, branches, handles.</summary>
        public static GameObject Limb(Transform parent, string name, Vector3 pos, IList<Vector3> path, IList<float> radii, Material m, int sides = 12, bool castShadows = true, Vector3 euler = default)
        {
            return Model(parent, name, Shape.Tube(path, radii, sides), pos, m, castShadows, euler);
        }

        /// <summary>A ring lying flat unless turned by <paramref name="euler"/>.</summary>
        public static GameObject Ring(Transform parent, string name, Vector3 pos, float radius, float thickness, Material m, bool castShadows = false, Vector3 euler = default)
        {
            return Model(parent, name, Shape.Torus(radius, thickness), pos, m, castShadows, euler);
        }

        /// <summary>A ball with even faces, scaled to the given size (diameters).</summary>
        public static GameObject Orb(Transform parent, string name, Vector3 center, Vector3 size, Material m, bool castShadows = true, Vector3 euler = default, int detail = 3)
        {
            return Model(parent, name, Shape.Ball(detail), center, m, castShadows, euler, size * 0.5f);
        }

        public static Vector2 P(float radius, float height) => new Vector2(radius, height);
    }
}
