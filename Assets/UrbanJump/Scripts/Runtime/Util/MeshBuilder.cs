using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace UrbanJump
{
    /// <summary>
    /// Small procedural mesh toolkit used for the level's modular blocks and the FP arms.
    /// All primitives are flat-shaded (hard edges), which is what makes chamfered concrete edges
    /// catch the light. Triangle winding is fixed automatically from the intended normal.
    /// </summary>
    public class MeshBuilder
    {
        readonly List<Vector3> _v = new List<Vector3>();
        readonly List<Vector3> _n = new List<Vector3>();
        readonly List<Vector2> _uv = new List<Vector2>();
        readonly List<int> _t = new List<int>();

        public int VertexCount => _v.Count;

        public void Clear()
        {
            _v.Clear(); _n.Clear(); _uv.Clear(); _t.Clear();
        }

        // ------------------------------------------------------------------ Basic faces

        public void AddTriangle(Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f) { var tmp = b; b = c; c = tmp; }
            int i = _v.Count;
            _v.Add(a); _v.Add(b); _v.Add(c);
            _n.Add(normal); _n.Add(normal); _n.Add(normal);
            _uv.Add(PlanarUV(a, normal)); _uv.Add(PlanarUV(b, normal)); _uv.Add(PlanarUV(c, normal));
            _t.Add(i); _t.Add(i + 1); _t.Add(i + 2);
        }

        /// <summary>Quad from four corners in order around the perimeter (either direction).</summary>
        public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f;
            int i = _v.Count;
            _v.Add(a); _v.Add(b); _v.Add(c); _v.Add(d);
            for (int k = 0; k < 4; k++) _n.Add(normal);
            _uv.Add(PlanarUV(a, normal)); _uv.Add(PlanarUV(b, normal)); _uv.Add(PlanarUV(c, normal)); _uv.Add(PlanarUV(d, normal));
            if (!flip)
            {
                _t.Add(i); _t.Add(i + 1); _t.Add(i + 2);
                _t.Add(i); _t.Add(i + 2); _t.Add(i + 3);
            }
            else
            {
                _t.Add(i); _t.Add(i + 2); _t.Add(i + 1);
                _t.Add(i); _t.Add(i + 3); _t.Add(i + 2);
            }
        }

        static Vector2 PlanarUV(Vector3 p, Vector3 n)
        {
            Vector3 a = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
            if (a.x >= a.y && a.x >= a.z) return new Vector2(p.z, p.y);
            if (a.y >= a.z) return new Vector2(p.x, p.z);
            return new Vector2(p.x, p.y);
        }

        // ------------------------------------------------------------------ Boxes

        /// <summary>Hard-edged box centred on the matrix origin.</summary>
        public void AddBox(Matrix4x4 m, Vector3 size) => AddBevelBox(m, size, 0f);

        /// <summary>
        /// Box with chamfered edges and corners (the bevel catches light along every edge).
        /// <paramref name="bevel"/> is the chamfer width in metres (2-5 cm looks right for concrete).
        /// </summary>
        public void AddBevelBox(Matrix4x4 m, Vector3 size, float bevel)
        {
            Vector3 h = size * 0.5f;
            float b = Mathf.Clamp(bevel, 0f, 0.45f * Mathf.Min(size.x, Mathf.Min(size.y, size.z)));

            // 6 faces
            for (int axis = 0; axis < 3; axis++)
            {
                int j = (axis + 1) % 3, k = (axis + 2) % 3;
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 n = Axis(axis) * s;
                    Vector3 c0 = Compose(axis, s * h[axis], j, -(h[j] - b), k, -(h[k] - b));
                    Vector3 c1 = Compose(axis, s * h[axis], j, (h[j] - b), k, -(h[k] - b));
                    Vector3 c2 = Compose(axis, s * h[axis], j, (h[j] - b), k, (h[k] - b));
                    Vector3 c3 = Compose(axis, s * h[axis], j, -(h[j] - b), k, (h[k] - b));
                    AddQuadM(m, c0, c1, c2, c3, n);
                }
            }
            if (b <= 0f) return;
            AddBevelEdgesAndCorners(m, h, b);
        }

        void AddBevelEdgesAndCorners(Matrix4x4 m, Vector3 h, float b)
        {
            // 12 edge chamfers
            for (int i = 0; i < 3; i++)
            {
                int j = (i + 1) % 3, k = (i + 2) % 3;
                for (int si = -1; si <= 1; si += 2)
                for (int sj = -1; sj <= 1; sj += 2)
                {
                    Vector3 n = (Axis(i) * si + Axis(j) * sj).normalized;
                    Vector3 a0 = Compose(i, si * h[i], j, sj * (h[j] - b), k, -(h[k] - b));
                    Vector3 a1 = Compose(i, si * h[i], j, sj * (h[j] - b), k, (h[k] - b));
                    Vector3 b1 = Compose(i, si * (h[i] - b), j, sj * h[j], k, (h[k] - b));
                    Vector3 b0 = Compose(i, si * (h[i] - b), j, sj * h[j], k, -(h[k] - b));
                    AddQuadM(m, a0, a1, b1, b0, n);
                }
            }

            // 8 corner triangles
            for (int sx = -1; sx <= 1; sx += 2)
            for (int sy = -1; sy <= 1; sy += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Vector3 n = new Vector3(sx, sy, sz).normalized;
                Vector3 p0 = new Vector3(sx * h.x, sy * (h.y - b), sz * (h.z - b));
                Vector3 p1 = new Vector3(sx * (h.x - b), sy * h.y, sz * (h.z - b));
                Vector3 p2 = new Vector3(sx * (h.x - b), sy * (h.y - b), sz * h.z);
                AddTriangle(m.MultiplyPoint3x4(p0), m.MultiplyPoint3x4(p1), m.MultiplyPoint3x4(p2), m.MultiplyVector(n).normalized);
            }
        }

        /// <summary>
        /// Chamfered box whose six faces are subdivided and gently warped inward by up to
        /// <paramref name="amp"/> metres, like real cast concrete: formwork bowing between ties,
        /// uneven pours. The warp fades to zero towards every face edge, so the edges stay straight
        /// and the chamfers still meet the faces exactly. Faces are smooth-shaded within themselves
        /// (the warp catches grazing light), edges stay hard. <paramref name="topAmp"/> scales the
        /// warp on upward faces so walkable tops stay nearly flat.
        /// </summary>
        public void AddIrregularBox(Matrix4x4 m, Vector3 size, float bevel, float amp, int seed, float topAmp = 0.3f, float cell = 0.75f, int maxCells = 32)
        {
            Vector3 h = size * 0.5f;
            float b = Mathf.Clamp(bevel, 0f, 0.45f * Mathf.Min(size.x, Mathf.Min(size.y, size.z)));
            Vector3 seedOff = new Vector3(Hash01(seed, 1) * 97f, Hash01(seed, 2) * 97f, Hash01(seed, 3) * 97f);

            for (int axis = 0; axis < 3; axis++)
            {
                int j = (axis + 1) % 3, k = (axis + 2) % 3;
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 n = Axis(axis) * s;
                    float faceAmp = amp * (axis == 1 && s > 0 ? topAmp : 1f);
                    float uj = h[j] - b, uk = h[k] - b;
                    int nj = Mathf.Clamp(Mathf.CeilToInt(2f * uj / cell), 1, maxCells);
                    int nk = Mathf.Clamp(Mathf.CeilToInt(2f * uk / cell), 1, maxCells);
                    if (faceAmp <= 0f || (nj == 1 && nk == 1))
                    {
                        AddQuadM(m, Compose(axis, s * h[axis], j, -uj, k, -uk), Compose(axis, s * h[axis], j, uj, k, -uk),
                                    Compose(axis, s * h[axis], j, uj, k, uk), Compose(axis, s * h[axis], j, -uj, k, uk), n);
                        continue;
                    }
                    float fadeDist = Mathf.Min(0.6f, 0.5f * Mathf.Min(uj, uk));
                    var P = new Vector3[(nj + 1) * (nk + 1)];
                    for (int a = 0; a <= nj; a++)
                    for (int c = 0; c <= nk; c++)
                    {
                        float pj = Mathf.Lerp(-uj, uj, a / (float)nj), pk = Mathf.Lerp(-uk, uk, c / (float)nk);
                        Vector3 local = Compose(axis, s * h[axis], j, pj, k, pk);
                        float edge = Mathf.Min(uj - Mathf.Abs(pj), uk - Mathf.Abs(pk));
                        float fade = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(edge / Mathf.Max(0.001f, fadeDist)));
                        // Inward only (0 .. -amp), so the surface never pokes out past the collider.
                        float w = Warp(local + seedOff);
                        P[a * (nk + 1) + c] = local - n * (w * faceAmp * fade);
                    }
                    Vector3 nw = m.MultiplyVector(n).normalized;
                    for (int a = 0; a < nj; a++)
                    for (int c = 0; c < nk; c++)
                    {
                        int i00 = a * (nk + 1) + c, i10 = (a + 1) * (nk + 1) + c, i11 = (a + 1) * (nk + 1) + c + 1, i01 = a * (nk + 1) + c + 1;
                        AddQuadSmooth(m, P[i00], P[i10], P[i11], P[i01],
                            GridNormal(P, a, c, nj, nk, n), GridNormal(P, a + 1, c, nj, nk, n),
                            GridNormal(P, a + 1, c + 1, nj, nk, n), GridNormal(P, a, c + 1, nj, nk, n), nw);
                    }
                }
            }
            if (b <= 0f) return;
            AddBevelEdgesAndCorners(m, h, b);
        }

        /// <summary>Smooth noise in [0, 1]: two octaves (about 3 m and 1.1 m) of value noise.</summary>
        static float Warp(Vector3 p)
        {
            return Mathf.Clamp01(0.68f * ValueNoise(p / 3.1f) + 0.32f * ValueNoise(p / 1.1f + new Vector3(13.1f, 7.7f, 3.3f)));
        }

        static float ValueNoise(Vector3 p)
        {
            int x0 = Mathf.FloorToInt(p.x), y0 = Mathf.FloorToInt(p.y), z0 = Mathf.FloorToInt(p.z);
            float fx = p.x - x0, fy = p.y - y0, fz = p.z - z0;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy); fz = fz * fz * (3f - 2f * fz);
            float V(int a, int b2, int c) => Hash01(a * 73856093 ^ b2 * 19349663 ^ c * 83492791, 7);
            float x00 = Mathf.Lerp(V(x0, y0, z0), V(x0 + 1, y0, z0), fx);
            float x10 = Mathf.Lerp(V(x0, y0 + 1, z0), V(x0 + 1, y0 + 1, z0), fx);
            float x01 = Mathf.Lerp(V(x0, y0, z0 + 1), V(x0 + 1, y0, z0 + 1), fx);
            float x11 = Mathf.Lerp(V(x0, y0 + 1, z0 + 1), V(x0 + 1, y0 + 1, z0 + 1), fx);
            return Mathf.Lerp(Mathf.Lerp(x00, x10, fy), Mathf.Lerp(x01, x11, fy), fz);
        }

        static float Hash01(int x, int seed)
        {
            unchecked
            {
                uint hsh = (uint)(x * 374761393 + seed * 668265263);
                hsh = (hsh ^ (hsh >> 13)) * 1274126177u;
                hsh ^= hsh >> 16;
                return (hsh & 0xFFFFFF) / 16777216f;
            }
        }

        static Vector3 GridNormal(Vector3[] P, int a, int c, int nj, int nk, Vector3 faceN)
        {
            int a0 = Mathf.Max(0, a - 1), a1 = Mathf.Min(nj, a + 1), c0 = Mathf.Max(0, c - 1), c1 = Mathf.Min(nk, c + 1);
            Vector3 tj = P[a1 * (nk + 1) + c] - P[a0 * (nk + 1) + c];
            Vector3 tk = P[a * (nk + 1) + c1] - P[a * (nk + 1) + c0];
            Vector3 nn = Vector3.Cross(tj, tk);
            if (Vector3.Dot(nn, faceN) < 0f) nn = -nn;
            return nn.sqrMagnitude > 1e-12f ? nn.normalized : faceN;
        }

        void AddQuadSmooth(Matrix4x4 m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd, Vector3 faceNormalWorld)
        {
            Vector3 wa = m.MultiplyPoint3x4(a), wb = m.MultiplyPoint3x4(b), wc = m.MultiplyPoint3x4(c), wd = m.MultiplyPoint3x4(d);
            bool flip = Vector3.Dot(Vector3.Cross(wb - wa, wc - wa), faceNormalWorld) < 0f;
            int i = _v.Count;
            _v.Add(wa); _v.Add(wb); _v.Add(wc); _v.Add(wd);
            _n.Add(m.MultiplyVector(na).normalized); _n.Add(m.MultiplyVector(nb).normalized);
            _n.Add(m.MultiplyVector(nc).normalized); _n.Add(m.MultiplyVector(nd).normalized);
            _uv.Add(PlanarUV(wa, faceNormalWorld)); _uv.Add(PlanarUV(wb, faceNormalWorld)); _uv.Add(PlanarUV(wc, faceNormalWorld)); _uv.Add(PlanarUV(wd, faceNormalWorld));
            if (!flip) { _t.Add(i); _t.Add(i + 1); _t.Add(i + 2); _t.Add(i); _t.Add(i + 2); _t.Add(i + 3); }
            else { _t.Add(i); _t.Add(i + 2); _t.Add(i + 1); _t.Add(i); _t.Add(i + 3); _t.Add(i + 2); }
        }

        void AddQuadM(Matrix4x4 m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n)
        {
            AddQuad(m.MultiplyPoint3x4(a), m.MultiplyPoint3x4(b), m.MultiplyPoint3x4(c), m.MultiplyPoint3x4(d), m.MultiplyVector(n).normalized);
        }

        static Vector3 Axis(int i) => i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward;

        static Vector3 Compose(int i0, float v0, int i1, float v1, int i2, float v2)
        {
            Vector3 r = Vector3.zero;
            r[i0] = v0; r[i1] = v1; r[i2] = v2;
            return r;
        }

        // ------------------------------------------------------------------ Round shapes

        /// <summary>Tapered prism along local +Y from y=0 to y=length. Flat-shaded sides.</summary>
        public void AddCylinder(Matrix4x4 m, float r0, float r1, float length, int sides, bool caps)
        {
            for (int s = 0; s < sides; s++)
            {
                float a0 = s / (float)sides * Mathf.PI * 2f;
                float a1 = (s + 1) / (float)sides * Mathf.PI * 2f;
                float am = (a0 + a1) * 0.5f;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
                Vector3 d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                Vector3 n = new Vector3(Mathf.Cos(am), (r0 - r1) / Mathf.Max(0.001f, length), Mathf.Sin(am)).normalized;
                AddQuadM(m, d0 * r0, d1 * r0, d1 * r1 + Vector3.up * length, d0 * r1 + Vector3.up * length, n);
                if (caps)
                {
                    AddTriangleM(m, Vector3.zero, d0 * r0, d1 * r0, Vector3.down);
                    AddTriangleM(m, Vector3.up * length, d0 * r1 + Vector3.up * length, d1 * r1 + Vector3.up * length, Vector3.up);
                }
            }
        }

        void AddTriangleM(Matrix4x4 m, Vector3 a, Vector3 b, Vector3 c, Vector3 n)
        {
            AddTriangle(m.MultiplyPoint3x4(a), m.MultiplyPoint3x4(b), m.MultiplyPoint3x4(c), m.MultiplyVector(n).normalized);
        }

        /// <summary>
        /// Thick ring segment in the local XY plane (axis = local Z), from angle a0 to a1 (degrees,
        /// 0 = +X, 90 = +Y), extruded from z=-depth/2 to +depth/2. Used for the fan housing and arches.
        /// </summary>
        public void AddRing(Matrix4x4 m, float innerR, float outerR, float depth, float a0, float a1, int segments, bool capEnds = true)
        {
            float hz = depth * 0.5f;
            for (int s = 0; s < segments; s++)
            {
                float t0 = Mathf.Lerp(a0, a1, s / (float)segments) * Mathf.Deg2Rad;
                float t1 = Mathf.Lerp(a0, a1, (s + 1) / (float)segments) * Mathf.Deg2Rad;
                float tm = (t0 + t1) * 0.5f;
                Vector3 d0 = new Vector3(Mathf.Cos(t0), Mathf.Sin(t0), 0f);
                Vector3 d1 = new Vector3(Mathf.Cos(t1), Mathf.Sin(t1), 0f);
                Vector3 dm = new Vector3(Mathf.Cos(tm), Mathf.Sin(tm), 0f);
                Vector3 fz = Vector3.forward * hz, bz = Vector3.back * hz;

                AddQuadM(m, d0 * outerR + bz, d1 * outerR + bz, d1 * outerR + fz, d0 * outerR + fz, dm);    // outer
                AddQuadM(m, d0 * innerR + bz, d1 * innerR + bz, d1 * innerR + fz, d0 * innerR + fz, -dm);   // inner
                AddQuadM(m, d0 * innerR + fz, d1 * innerR + fz, d1 * outerR + fz, d0 * outerR + fz, Vector3.forward);
                AddQuadM(m, d0 * innerR + bz, d1 * innerR + bz, d1 * outerR + bz, d0 * outerR + bz, Vector3.back);
            }
            if (capEnds && Mathf.Abs(a1 - a0) < 359.9f)
            {
                foreach (float a in new[] { a0, a1 })
                {
                    float t = a * Mathf.Deg2Rad;
                    Vector3 d = new Vector3(Mathf.Cos(t), Mathf.Sin(t), 0f);
                    Vector3 tangent = new Vector3(-d.y, d.x, 0f) * (a == a0 ? -1f : 1f);
                    AddQuadM(m, d * innerR + Vector3.back * hz, d * outerR + Vector3.back * hz, d * outerR + Vector3.forward * hz, d * innerR + Vector3.forward * hz, tangent);
                }
            }
        }

        /// <summary>
        /// A rectangular-section beam swept along a horizontal circular arc (overpass decks, curved beaks).
        /// Centre at the matrix origin, arc in local XZ, angles in degrees measured from +X toward +Z.
        /// </summary>
        public void AddArcBeam(Matrix4x4 m, float radius, float width, float thickness, float a0, float a1, int segments)
        {
            float hw = width * 0.5f, ht = thickness * 0.5f;
            for (int s = 0; s < segments; s++)
            {
                float t0 = Mathf.Lerp(a0, a1, s / (float)segments) * Mathf.Deg2Rad;
                float t1 = Mathf.Lerp(a0, a1, (s + 1) / (float)segments) * Mathf.Deg2Rad;
                float tm = (t0 + t1) * 0.5f;
                Vector3 d0 = new Vector3(Mathf.Cos(t0), 0f, Mathf.Sin(t0));
                Vector3 d1 = new Vector3(Mathf.Cos(t1), 0f, Mathf.Sin(t1));
                Vector3 dm = new Vector3(Mathf.Cos(tm), 0f, Mathf.Sin(tm));
                Vector3 up = Vector3.up * ht, dn = Vector3.down * ht;
                float ri = radius - hw, ro = radius + hw;

                AddQuadM(m, d0 * ri + up, d1 * ri + up, d1 * ro + up, d0 * ro + up, Vector3.up);
                AddQuadM(m, d0 * ri + dn, d1 * ri + dn, d1 * ro + dn, d0 * ro + dn, Vector3.down);
                AddQuadM(m, d0 * ro + dn, d1 * ro + dn, d1 * ro + up, d0 * ro + up, dm);
                AddQuadM(m, d0 * ri + dn, d1 * ri + dn, d1 * ri + up, d0 * ri + up, -dm);
            }
        }

        /// <summary>Thin tube along a list of points (cables). Square section is enough at a distance.</summary>
        public void AddTube(IList<Vector3> points, float radius)
        {
            for (int i = 0; i < points.Count - 1; i++)
            {
                Vector3 a = points[i], b = points[i + 1];
                Vector3 dir = (b - a).normalized;
                Vector3 side = Vector3.Cross(dir, Vector3.up);
                if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
                side.Normalize();
                Vector3 up = Vector3.Cross(side, dir).normalized;
                Vector3 s = side * radius, u = up * radius;
                AddQuad(a + s + u, b + s + u, b - s + u, a - s + u, up);
                AddQuad(a + s - u, b + s - u, b - s - u, a - s - u, -up);
                AddQuad(a + s - u, b + s - u, b + s + u, a + s + u, side);
                AddQuad(a - s - u, b - s - u, b - s + u, a - s + u, -side);
            }
        }

        /// <summary>
        /// Square wall panel (local XY, facing -Z) with a round hole and a recessed cylindrical
        /// lining going back to +Z. Used for the ventilation fan housing.
        /// </summary>
        public void AddPortal(Matrix4x4 m, float halfSize, float radius, float recessDepth, int segments)
        {
            // segments must be a multiple of 8 so the square corners land on segment boundaries.
            segments = Mathf.Max(8, segments / 8 * 8);
            for (int s = 0; s < segments; s++)
            {
                float t0 = s / (float)segments * Mathf.PI * 2f;
                float t1 = (s + 1) / (float)segments * Mathf.PI * 2f;
                Vector3 d0 = new Vector3(Mathf.Cos(t0), Mathf.Sin(t0), 0f);
                Vector3 d1 = new Vector3(Mathf.Cos(t1), Mathf.Sin(t1), 0f);
                Vector3 q0 = d0 * (halfSize / Mathf.Max(Mathf.Abs(d0.x), Mathf.Abs(d0.y)));
                Vector3 q1 = d1 * (halfSize / Mathf.Max(Mathf.Abs(d1.x), Mathf.Abs(d1.y)));
                AddQuadM(m, d0 * radius, d1 * radius, q1, q0, Vector3.back);                    // face
                Vector3 back = Vector3.forward * recessDepth;
                Vector3 nm = -(d0 + d1).normalized;
                AddQuadM(m, d0 * radius, d1 * radius, d1 * radius + back, d0 * radius + back, nm); // lining
            }
        }

        /// <summary>Round pipe swept along a polyline.</summary>
        public void AddPipe(IList<Vector3> points, float radius, int sides)
        {
            for (int i = 0; i < points.Count - 1; i++)
            {
                Vector3 a = points[i], b = points[i + 1];
                Vector3 dir = (b - a).normalized;
                Vector3 side = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
                Vector3 up = Vector3.Cross(side, dir).normalized;
                for (int s = 0; s < sides; s++)
                {
                    float t0 = s / (float)sides * Mathf.PI * 2f;
                    float t1 = (s + 1) / (float)sides * Mathf.PI * 2f;
                    float tm = (t0 + t1) * 0.5f;
                    Vector3 o0 = (side * Mathf.Cos(t0) + up * Mathf.Sin(t0)) * radius;
                    Vector3 o1 = (side * Mathf.Cos(t1) + up * Mathf.Sin(t1)) * radius;
                    Vector3 n = side * Mathf.Cos(tm) + up * Mathf.Sin(tm);
                    // Slightly overlap segments so joints don't crack.
                    Vector3 ext = dir * radius * 0.3f;
                    AddQuad(a + o0 - (i > 0 ? ext : Vector3.zero), a + o1 - (i > 0 ? ext : Vector3.zero), b + o1, b + o0, n);
                }
            }
        }

        // ------------------------------------------------------------------ Output

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            if (_v.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(_v);
            mesh.SetNormals(_n);
            mesh.SetUVs(0, _uv);
            mesh.SetTriangles(_t, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }
    }
}
