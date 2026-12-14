using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace UrbanJump
{
    /// <summary>
    /// Imported props (see ImportedBuildings): real paving slabs and kerbs along every sidewalk,
    /// paved courtyards, rows of abandoned wooden utility poles with wires strung between them,
    /// roadworks enclosed by concrete barriers, a terrace of low concrete dwellings, and patches
    /// of scanned cracked concrete on the course rooftops and as potholes in the roads.
    ///
    /// Small props are merged per 120 m cell into a few meshes so thousands of slabs cost a
    /// handful of draw calls. Everything here uses its own random stream, so the course and the
    /// rest of the city keep exactly the layout they had before props were added.
    /// </summary>
    public partial class LevelBuilder
    {
        struct PropInstance
        {
            public PropModel prop;
            public Matrix4x4 matrix;
        }

        class PropBatch
        {
            public readonly List<PropInstance> items = new List<PropInstance>();
            public bool shadows;
        }

        readonly Dictionary<string, PropBatch> _propBatches = new Dictionary<string, PropBatch>();
        Dictionary<string, PropModel> _propLookup;
        System.Random _propRng = new System.Random(1);
        // Building footprints on the ground (for courtyard paving).
        readonly List<Rect> _footprints = new List<Rect>();

        const float PavingTop = 0.17f;    // slabs sit 2 cm proud of the block's base paving
        const float PropCell = 120f;

        float PRand(float a, float b) => a + (float)_propRng.NextDouble() * (b - a);
        bool PChance(float p) => _propRng.NextDouble() < p;

        PropModel Prop(string name)
        {
            if (_propLookup == null)
            {
                _propLookup = new Dictionary<string, PropModel>();
                if (props != null)
                    foreach (var p in props)
                        if (p != null && p.mesh != null && p.materials != null && !string.IsNullOrEmpty(p.name))
                            _propLookup[p.name] = p;
            }
            return _propLookup.TryGetValue(name, out var r) ? r : null;
        }

        bool HaveProp(string name) => Prop(name) != null;

        PropModel PickProp(params string[] names)
        {
            var list = new List<PropModel>();
            foreach (var n in names) { var p = Prop(n); if (p != null) list.Add(p); }
            return list.Count == 0 ? null : list[_propRng.Next(list.Count)];
        }

        /// <summary>Queues a prop to be merged into its cell's mesh.</summary>
        void PlaceProp(PropModel p, Vector3 pos, Quaternion rot, Vector3 scale, string group, bool shadows)
        {
            if (p == null) return;
            int cx = Mathf.FloorToInt(pos.x / PropCell), cz = Mathf.FloorToInt(pos.z / PropCell);
            string key = group + "|" + cx + "_" + cz + (shadows ? "|S" : "|N");
            if (!_propBatches.TryGetValue(key, out var b))
            {
                b = new PropBatch { shadows = shadows };
                _propBatches[key] = b;
            }
            b.items.Add(new PropInstance { prop = p, matrix = Matrix4x4.TRS(pos, rot, scale) });
        }

        /// <summary>A prop on its own object (big, one-off pieces), placed by its footprint: centre and base.</summary>
        GameObject PlaceSingle(PropModel p, Vector3 footprintCentre, Quaternion rot, bool collider)
        {
            var b = p.bounds;
            Vector3 pos = footprintCentre - rot * new Vector3(b.center.x, b.min.y, b.center.z);
            var go = new GameObject(p.name);
            go.transform.SetParent(_group, false);
            go.transform.SetPositionAndRotation(pos, rot);
            go.isStatic = true;
            go.AddComponent<MeshFilter>().sharedMesh = p.mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = p.materials;
            if (collider)
            {
                var col = go.AddComponent<BoxCollider>();
                col.center = b.center;
                col.size = b.size;
            }
            return go;
        }

        struct PropMeshData
        {
            public Vector3[] v, n;
            public Vector2[] uv;
            public int[][] tris;
        }

        void FlushProps()
        {
            if (_propBatches.Count == 0) return;
            var parent = new GameObject("Props").transform;
            parent.SetParent(_root, false);
            var cache = new Dictionary<Mesh, PropMeshData>();

            foreach (var kv in _propBatches)
            {
                if (kv.Value.items.Count == 0) continue;
                var verts = new List<Vector3>();
                var norms = new List<Vector3>();
                var uvs = new List<Vector2>();
                var mats = new List<Material>();
                var tris = new List<List<int>>();
                var matIndex = new Dictionary<Material, int>();

                foreach (var it in kv.Value.items)
                {
                    if (!cache.TryGetValue(it.prop.mesh, out var md))
                    {
                        var m = it.prop.mesh;
                        md = new PropMeshData { v = m.vertices, n = m.normals, uv = m.uv, tris = new int[m.subMeshCount][] };
                        for (int s = 0; s < m.subMeshCount; s++) md.tris[s] = m.GetTriangles(s);
                        cache[m] = md;
                    }
                    if (md.v.Length == 0) continue;
                    int baseIndex = verts.Count;
                    Matrix4x4 nm = it.matrix.inverse.transpose;
                    bool flip = it.matrix.determinant < 0f;
                    for (int i = 0; i < md.v.Length; i++)
                    {
                        verts.Add(it.matrix.MultiplyPoint3x4(md.v[i]));
                        norms.Add(md.n.Length > i ? nm.MultiplyVector(md.n[i]).normalized : Vector3.up);
                        uvs.Add(md.uv.Length > i ? md.uv[i] : Vector2.zero);
                    }
                    for (int s = 0; s < md.tris.Length && s < it.prop.materials.Length; s++)
                    {
                        var mat = it.prop.materials[s];
                        if (!matIndex.TryGetValue(mat, out int mi))
                        {
                            mi = mats.Count;
                            matIndex[mat] = mi;
                            mats.Add(mat);
                            tris.Add(new List<int>());
                        }
                        var t = tris[mi];
                        var src = md.tris[s];
                        for (int i = 0; i < src.Length; i += 3)
                        {
                            t.Add(baseIndex + src[i]);
                            t.Add(baseIndex + (flip ? src[i + 2] : src[i + 1]));
                            t.Add(baseIndex + (flip ? src[i + 1] : src[i + 2]));
                        }
                    }
                }
                if (verts.Count == 0) continue;

                string group = kv.Key.Split('|')[0];
                var mesh = new Mesh
                {
                    name = "Props_" + kv.Key.Replace('|', '_'),
                    indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16,
                };
                mesh.SetVertices(verts);
                mesh.SetNormals(norms);
                mesh.SetUVs(0, uvs);
                mesh.subMeshCount = tris.Count;
                for (int s = 0; s < tris.Count; s++) mesh.SetTriangles(tris[s], s, false);
                mesh.RecalculateBounds();
                mesh.RecalculateTangents();
                if (meshSink != null) mesh = meshSink(mesh);

                var go = new GameObject("Props_" + group);
                go.transform.SetParent(parent, false);
                go.isStatic = true;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = mats.ToArray();
                mr.shadowCastingMode = kv.Value.shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
            _propBatches.Clear();
        }

        // ------------------------------------------------------------------ Decals

        /// <summary>Decal lying on a surface (projecting along -up), its texture's top toward <paramref name="along"/>.</summary>
        void SurfaceDecal(Transform parent, Material mat, Vector3 center, Vector3 up, Vector3 along, Vector2 size)
        {
            var go = new GameObject("Decal_" + mat.name);
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(center, Quaternion.LookRotation(-up, along));
            Component dp = HdrpBridge.AddComponent(go, "DecalProjector");
            if (dp == null) { DestroyImmediate(go); return; }
            HdrpBridge.Set(dp, "material", mat);
            HdrpBridge.Set(dp, "size", new Vector3(size.x, size.y, 0.5f));
            HdrpBridge.Set(dp, "pivot", Vector3.zero);
            HdrpBridge.Set(dp, "drawDistance", decalDrawDistance);
            HdrpBridge.Set(dp, "fadeScale", 0.85f);
            // Stay on the top: fade out before the projection would smear down the sides.
            HdrpBridge.Set(dp, "startAngleFade", 45f);
            HdrpBridge.Set(dp, "endAngleFade", 70f);
            HdrpBridge.Set(dp, "fadeFactor", PRand(0.75f, 1f));
        }

        /// <summary>Patches of scanned cracked concrete on a walkable block's top.</summary>
        void CrackedPatches(Transform block, Vector3 size)
        {
            float narrow = Mathf.Min(size.x, size.z), area = size.x * size.z;
            if (narrow < 2.5f || area < 12f) return;
            float expect = area / 100f * crackedDensity;
            int n = Mathf.FloorToInt(expect) + (PChance(expect - Mathf.Floor(expect)) ? 1 : 0);
            n = Mathf.Min(n, 5);
            var placed = new List<Vector2>();
            for (int i = 0, guard = 0; i < n && guard < 20; guard++)
            {
                // The scan is 1 : 1.18; patches 2-4.5 m wide, never wider than the top allows.
                float w = Mathf.Min(PRand(2f, 4.5f), narrow * 0.8f);
                float h = w * 1.18f;
                float r = h * 0.5f;
                float hx = size.x * 0.5f - r, hz = size.z * 0.5f - r;
                if (hx < 0f || hz < 0f) { w = narrow * 0.8f / 1.18f; h = w * 1.18f; r = h * 0.5f; hx = Mathf.Max(0f, size.x * 0.5f - r); hz = Mathf.Max(0f, size.z * 0.5f - r); }
                var p = new Vector2(PRand(-hx, hx), PRand(-hz, hz));
                bool clash = false;
                foreach (var q in placed) clash |= (q - p).magnitude < r * 1.6f;
                if (clash) continue;
                placed.Add(p);
                float yaw = PRand(0f, Mathf.PI * 2f);
                Vector3 local = new Vector3(p.x, size.y * 0.5f, p.y);
                SurfaceDecal(block, crackedDecal, block.TransformPoint(local), block.up,
                    block.rotation * new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw)), new Vector2(w, h));
                i++;
            }
        }

        // ------------------------------------------------------------------ Sidewalks

        static readonly string[] SlabNames = { "Slab_1", "Slab_2", "Slab_3", "Slab_4" };

        PropModel PickSlab()
        {
            double r = _propRng.NextDouble();
            PropModel p = r < 0.04 ? Prop("Slab_Broken") : r < 0.12 ? Prop("Slab_Cracked") : null;
            return p ?? PickProp(SlabNames);
        }

        bool HaveSlabs => HaveProp("Slab_1");

        /// <summary>
        /// Two rows of paving slabs inside every edge of a block. The road-side row's kerb band faces
        /// the road; the inner row is turned round so its band edges the inner paving.
        /// </summary>
        void SidewalkSlabs(Rect r)
        {
            var s1 = Prop("Slab_1");
            float slabW = s1.bounds.size.x, slabD = s1.bounds.size.z, slabT = -s1.bounds.min.y;
            float sy = PavingTop / Mathf.Max(0.05f, slabT);          // stretch down to the road surface
            bool near = DistanceToCourse(new Vector3(r.center.x, 0f, r.center.y)) < 60f;

            void Edge(Vector3 start, Vector3 dir, float length, Vector3 outward)
            {
                int count = Mathf.Max(1, Mathf.RoundToInt(length / slabW));
                float step = length / count;
                float sx = step / slabW * 0.995f;                    // hairline joints
                for (int row = 0; row < 2; row++)
                {
                    float inset = slabD * (row + 0.5f);
                    Quaternion rot = Quaternion.LookRotation(row == 0 ? outward : -outward, Vector3.up);
                    for (int i = 0; i < count; i++)
                    {
                        Vector3 pos = start + dir * (step * (i + 0.5f)) - outward * inset;
                        pos.y = PavingTop + PRand(-0.004f, 0.006f);   // slightly uneven
                        // Turning a slab round would put its kerb band on the wrong side, so vary it by mirroring along the edge.
                        var p = PickSlab();
                        Vector3 scale = new Vector3(sx * (PChance(0.5f) ? -1f : 1f), sy, 1f);
                        PlaceProp(p, pos, rot * Quaternion.Euler(PRand(-0.4f, 0.4f), 0f, PRand(-0.4f, 0.4f)), scale, "Sidewalk", near);
                    }
                }
            }

            float depth = slabD * 2f;
            // Edges along x run the full length (they own the corners); edges along z fit between them.
            Edge(new Vector3(r.xMin, 0f, r.yMin), Vector3.right, r.width, Vector3.back);
            Edge(new Vector3(r.xMin, 0f, r.yMax), Vector3.right, r.width, Vector3.forward);
            Edge(new Vector3(r.xMin, 0f, r.yMin + depth), Vector3.forward, r.height - 2f * depth, Vector3.left);
            Edge(new Vector3(r.xMax, 0f, r.yMin + depth), Vector3.forward, r.height - 2f * depth, Vector3.right);
        }

        /// <summary>Large paving pads over a block's open courtyard (around, never under, its buildings).</summary>
        void CourtyardPads(Rect inner)
        {
            var pad = Prop("Pad_1");
            if (pad == null) { CourtyardLife(inner); return; }
            float pw = pad.bounds.size.x, pd = pad.bounds.size.z, pt = -pad.bounds.min.y;
            int nx = Mathf.FloorToInt(inner.width / pw), nz = Mathf.FloorToInt(inner.height / pd);
            if (nx < 1 || nz < 1) { CourtyardLife(inner); return; }
            float x0 = inner.center.x - nx * pw * 0.5f, z0 = inner.center.y - nz * pd * 0.5f;
            bool near = DistanceToCourse(new Vector3(inner.center.x, 0f, inner.center.y)) < 60f;
            for (int ix = 0; ix < nx; ix++)
            for (int iz = 0; iz < nz; iz++)
            {
                var cell = new Rect(x0 + ix * pw, z0 + iz * pd, pw, pd);
                bool covered = false;
                foreach (var f in _footprints)
                    if (f.Overlaps(new Rect(cell.x - 0.6f, cell.y - 0.6f, cell.width + 1.2f, cell.height + 1.2f))) { covered = true; break; }
                if (covered) continue;
                var p = PickProp("Pad_1", "Pad_2", "Pad_3", "Pad_4");
                float flip = PChance(0.5f) ? 180f : 0f;
                PlaceProp(p, new Vector3(cell.center.x, PavingTop + PRand(-0.004f, 0.004f), cell.center.y),
                    Quaternion.Euler(0f, flip, 0f), new Vector3(0.997f, PavingTop / Mathf.Max(0.05f, pt), 0.997f), "Courtyard", near);
            }
            CourtyardLife(inner);
        }

        void AddFootprint(Vector3 centre, Vector2 footprint, Quaternion rot)
        {
            Vector3 a = rot * new Vector3(footprint.x * 0.5f, 0f, footprint.y * 0.5f);
            Vector3 b = rot * new Vector3(footprint.x * 0.5f, 0f, -footprint.y * 0.5f);
            float ex = Mathf.Max(Mathf.Abs(a.x), Mathf.Abs(b.x)), ez = Mathf.Max(Mathf.Abs(a.z), Mathf.Abs(b.z));
            _footprints.Add(new Rect(centre.x - ex, centre.z - ez, ex * 2f, ez * 2f));
        }

        // ------------------------------------------------------------------ Dwellings

        /// <summary>
        /// The low concrete dwellings terrace on a block. <paramref name="frontX"/>: NaN centres it on
        /// the block, otherwise its edge sits there and it extends <paramref name="inwardSign"/> in x.
        /// Returns its depth across x, or 0 if the model isn't there.
        /// </summary>
        float Dwellings(Rect inner, float frontX, float inwardSign)
        {
            var p = Prop("Dwellings");
            if (p == null) return 0f;
            // Long side along z (the model's long side is its local X).
            var rot = Quaternion.Euler(0f, PChance(0.5f) ? 90f : -90f, 0f);
            float depth = p.bounds.size.z, length = p.bounds.size.x;
            if (length > inner.height || depth > inner.width) return 0f;
            float cx = float.IsNaN(frontX) ? inner.center.x : frontX + inwardSign * (depth * 0.5f + 1f);
            var centre = new Vector3(cx, 0.08f, inner.center.y);
            var go = PlaceSingle(p, centre, rot, true);
            if (DistanceToCourse(centre) > 110f) go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            AddFootprint(centre, new Vector2(length, depth), rot);
            return depth + 1f;
        }

        // ------------------------------------------------------------------ Roads

        /// <summary>
        /// Furniture from the imported kits along one road: a line of abandoned utility poles down one
        /// sidewalk with wires between them, roadworks fenced off with concrete barriers, and potholes.
        /// </summary>
        int RoadProps(bool alongZ, float centre, float width, float from, float to, Vector2[] crossing)
        {
            int poleSide = 0;
            float half = width * 0.5f;
            Vector3 P(float along, float across, float y) => alongZ ? new Vector3(centre + across, y, along) : new Vector3(along, y, centre + across);
            Vector3 dir = alongZ ? Vector3.forward : Vector3.right;
            Vector3 acrossDir = alongZ ? Vector3.right : Vector3.forward;
            bool InJunction(float a, float pad)
            {
                foreach (var cr in crossing)
                    if (a > cr.x - pad && a < cr.y + pad) return true;
                return false;
            }
            Quaternion alongRot = XTo(dir);

            // ---- Utility poles, every ~30 m down one side, wired in runs.
            if (HaveProp("Pole_1"))
            {
                int side = PChance(0.5f) ? 1 : -1;
                poleSide = side;
                List<Vector3> prev = null;
                for (float a = from + PRand(6f, 14f); a < to - 4f; a += PRand(28f, 34f))
                {
                    Vector3 basePos = P(a, side * (half + 2.6f), PavingTop);
                    if (InJunction(a, 6f) || !OnBlock(basePos)) { prev = null; continue; }
                    bool wired = PChance(0.82f);
                    var pole = wired ? PickProp("Pole_1", "Pole_2", "Pole_3", "Pole_4") : PickProp("Pole_5", "Pole_6", "Pole_7", "Pole_8");
                    if (pole == null) { prev = null; continue; }
                    // Old poles: a degree or two of lean, slightly twisted, either way round.
                    Quaternion rot = alongRot * Quaternion.Euler(PRand(-1.6f, 1.6f), PRand(-4f, 4f) + (PChance(0.5f) ? 180f : 0f), PRand(-1.6f, 1.6f));
                    PlaceProp(pole, basePos, rot, Vector3.one, "Poles", DistanceToCourse(basePos) < 110f);

                    if (!wired || pole.anchors == null || pole.anchors.Length == 0) { prev = null; continue; }
                    var world = new List<Vector3>();
                    foreach (var an in pole.anchors) world.Add(basePos + rot * an);
                    world.Sort((u, v) => Vector3.Dot(u, acrossDir).CompareTo(Vector3.Dot(v, acrossDir)));
                    // Up to four wires, spread across the crossarm.
                    var pick = new List<Vector3>();
                    int nw = Mathf.Min(4, world.Count);
                    for (int i = 0; i < nw; i++) pick.Add(world[nw == 1 ? 0 : Mathf.RoundToInt(i * (world.Count - 1) / (float)(nw - 1))]);
                    if (prev != null)
                    {
                        int n = Mathf.Min(prev.Count, pick.Count);
                        for (int i = 0; i < n; i++)
                        {
                            Vector3 aEnd = prev[n == prev.Count ? i : Mathf.RoundToInt(i * (prev.Count - 1) / (float)Mathf.Max(1, n - 1))];
                            Vector3 bEnd = pick[n == pick.Count ? i : Mathf.RoundToInt(i * (pick.Count - 1) / (float)Mathf.Max(1, n - 1))];
                            Cable(aEnd, bEnd, PRand(0.45f, 0.8f), 0.012f);
                        }
                    }
                    prev = pick;
                }
            }

            // ---- Roadworks and potholes, in the stretches between junctions.
            var stops = new List<float> { from };
            foreach (var cr in crossing) { stops.Add(cr.x); stops.Add(cr.y); }
            stops.Add(to);
            stops.Sort();
            for (int k = 0; k + 1 < stops.Count; k++)
            {
                float s0 = Mathf.Max(from, stops[k]), s1 = Mathf.Min(to, stops[k + 1]);
                if (InJunction((s0 + s1) * 0.5f, 0f)) continue;
                s0 += 9f; s1 -= 9f;                                    // keep clear of crossings and stop lines
                if (s1 - s0 < 16f) continue;

                if (HaveProp("Barrier_Block") && PChance(0.32f))
                {
                    float len = Mathf.Min(PRand(7f, 12f), s1 - s0 - 2f);
                    float a0 = PRand(s0, s1 - len);
                    int side = PChance(0.5f) ? 1 : -1;
                    float inner = 0.9f, outer = half - 1.3f;
                    _roadworks.Add(new Roadworks { alongZ = alongZ, centre = centre, a0 = a0, a1 = a0 + len, side = side });
                    bool near = DistanceToCourse(P(a0, 0f, 0f)) < 110f;
                    string[] kinds = PChance(0.5f)
                        ? new[] { "Barrier_Block", "Barrier_Block", "Barrier_Striped", "Barrier_Red" }
                        : new[] { "Barrier_Fence", "Barrier_Tarp", "Barrier_Railing", "Barrier_Block" };

                    void Line(Vector3 start, Vector3 d, float length, Quaternion rot)
                    {
                        float t = 0f;
                        for (int guard = 0; guard < 30; guard++)
                        {
                            var b = PickProp(kinds);
                            if (b == null) return;
                            float bl = b.bounds.size.x;
                            if (t + bl > length + 0.3f) return;
                            Vector3 pos = start + d * (t + bl * 0.5f) + acrossDir * PRand(-0.05f, 0.05f);
                            PlaceProp(b, pos, rot * Quaternion.Euler(0f, PRand(-5f, 5f), 0f), Vector3.one, "Barriers", near);
                            t += bl + PRand(0.02f, 0.25f);
                        }
                    }
                    // Long side in the lane, then the two ends back to the kerb side.
                    Line(P(a0, side * inner, 0f), dir, len, alongRot);
                    Vector3 sideDir = acrossDir * side;
                    Line(P(a0, side * (inner + 0.4f), 0f), sideDir, outer - inner - 0.4f, XTo(sideDir));
                    Line(P(a0 + len, side * (inner + 0.4f), 0f), sideDir, outer - inner - 0.4f, XTo(sideDir));
                    // The hole they're guarding.
                    if (crackedDecal != null)
                        SurfaceDecal(_group, crackedDecal, P(a0 + len * 0.5f, side * (inner + outer) * 0.5f, 0f), Vector3.up,
                            dir, new Vector2(Mathf.Min(3.2f, outer - inner - 0.6f), Mathf.Min(len - 1.5f, 4.5f)));
                }

                // Loose potholes in the lanes.
                if (crackedDecal != null)
                    for (float a = s0 + PRand(5f, 30f); a < s1; a += PRand(40f, 80f))
                    {
                        if (!PChance(0.55f)) continue;
                        float w = PRand(1.2f, 2.6f);
                        SurfaceDecal(_group, crackedDecal, P(a, PRand(-half + 2.8f, half - 2.8f), 0f), Vector3.up,
                            Quaternion.Euler(0f, PRand(0f, 360f), 0f) * Vector3.forward, new Vector2(w, w * 1.18f));
                    }
            }
            return poleSide;
        }

        /// <summary>Upright rotation turning local +X (the long side of poles' wires and barriers) to <paramref name="d"/>.</summary>
        static Quaternion XTo(Vector3 d) => Quaternion.Euler(0f, Mathf.Atan2(-d.z, d.x) * Mathf.Rad2Deg, 0f);

        // ------------------------------------------------------------------ Course

        /// <summary>Concrete barriers lined up along the back edge of the start roof (solid).</summary>
        void PlazaBarriers(float zLine, float xInner, float xOuter, float roofY)
        {
            if (!HaveProp("Barrier_Block")) return;
            foreach (float sign in new[] { -1f, 1f })
            {
                float t = 0f, length = xOuter - xInner;
                for (int guard = 0; guard < 12; guard++)
                {
                    var b = PChance(0.15f) && HaveProp("Barrier_Tall") && t > 0.5f ? Prop("Barrier_Tall") : PickProp("Barrier_Block", "Barrier_Block", "Barrier_Striped", "Barrier_Red");
                    float bl = b.bounds.size.x;
                    if (t + bl > length) break;
                    float x = sign * (xInner + t + bl * 0.5f);
                    var rot = Quaternion.Euler(0f, PRand(-3f, 3f) + (PChance(0.5f) ? 180f : 0f), 0f);
                    float z = zLine + b.bounds.size.z * 0.5f + PRand(0f, 0.08f);
                    var pos = new Vector3(x, roofY, z);
                    PlaceProp(b, pos, rot, Vector3.one, "CourseBarriers", true);
                    Collider("BarrierCollider", pos + rot * b.bounds.center, b.bounds.size, rot);
                    t += bl + PRand(0.03f, 0.15f);
                }
            }
        }
    }
}
