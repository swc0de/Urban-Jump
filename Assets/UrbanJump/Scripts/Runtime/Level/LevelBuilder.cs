using System;
using System.Collections.Generic;
using UnityEngine;

namespace UrbanJump
{
    /// <summary>
    /// Builds the level from modular procedural pieces: chamfered concrete blocks, walls with
    /// mantleable lips, tilted pillars, cantilevered beaks, recessed window grids, the arched
    /// grille gate, the ventilation fan, drainpipes, railings, utility poles with sagging cables,
    /// and a background city. Weathering (grime streaks under top edges and damp
    /// at wall bases) is added as HDRP decal projectors placed per face.
    ///
    /// Layout is code: every platform is one line, so iterating on the course is quick. Run
    /// "Urban Jump > Rebuild Level Geometry" (or the context menu on this component) after editing.
    ///
    /// Surfaces:
    ///   Floor - Mantleable layer: walkable tops whose edges you can mantle / vault.
    ///   Wall  - Wallrunnable layer, plus a thin Mantleable lip on top so wall tops are still climbable.
    ///   Solid - Default layer: collides, no parkour moves.
    ///   Deco  - no collider.
    /// </summary>
    public partial class LevelBuilder : MonoBehaviour
    {
        public enum Layout { TestCourse, Level1 }
        public enum Surf { Solid, Floor, Wall, Deco }

        public Layout layout = Layout.Level1;
        [Tooltip("Seed for all random variation (material variants, decal placement, city).")]
        public int seed = 1977;
        [Tooltip("Edge chamfer width (m). 2-5 cm catches the light on every edge.")]
        public float bevel = 0.04f;

        [Header("Materials")]
        [Tooltip("Board-formed wall concrete variants. One is picked per block from its world position.")]
        public Material[] concreteWall;
        public Material concreteFloor;
        public Material concreteDark;
        public Material metalRust;
        public Material sodiumLamp;
        public Material floodLamp;
        public Material tunnelLampWarm;
        public Material tunnelLampCold;
        public Material windowGlass;
        public Material cityTower;
        public Material fanMetal;
        public Material cable;
        public Material poleWood;
        public Material ceramic;
        public Material galvanized;

        [Header("Street level")]
        public Material asphalt;
        public Material paving;
        public Material roadPaint;
        public Material roadPaintYellow;
        [Tooltip("Exposed filament bulbs on the street lamps.")]
        public Material filamentBulb;
        public Material lampIron;
        [Tooltip("Full-size tower blocks built from the imported models (Urban Jump > Build Everything fills this in).")]
        public BuildingStyle[] buildingStyles;
        [Tooltip("Real lights on the street lamps nearest the course (the rest only glow).")]
        public int maxStreetLights = 36;
        [Tooltip("Imported props: abandoned poles, paving slabs, barriers, the dwellings terrace (Build Everything fills this in).")]
        public PropModel[] props;
        [Tooltip("Broken, cracked concrete scanned in 3D: patches on the course rooftops and potholes in the roads.")]
        public Material crackedDecal;
        [Tooltip("Cracked-concrete patches per 100 m² of rooftop.")]
        public float crackedDensity = 1.1f;
        [Tooltip("Most oak trees in the city (each is a separate object with two levels of detail).")]
        public int maxTrees = 90;
        [Tooltip("Lit traffic-light lenses.")]
        public Material signalRed, signalAmber, signalGreen;

        /// <summary>One imported prop: mesh with its pivot (see ImportedBuildings), bounds in its own space, wire anchors.</summary>
        [Serializable]
        public class PropModel
        {
            public string name;
            public Mesh mesh;
            public Material[] materials;
            public Bounds bounds;
            public Vector3[] anchors;
        }

        /// <summary>One ready-made building: mesh centred on its footprint, ground at y = 0, long side along local X.</summary>
        [Serializable]
        public class BuildingStyle
        {
            public string name;
            public Mesh mesh;
            public Material[] materials;
            [Tooltip("Length (local X) and depth (local Z) in metres.")]
            public Vector2 footprint;
            public float height;
        }

        [Header("Weathering decals")]
        public bool weatheringDecals = true;
        public Material grimeDecal;
        public Material dampDecal;
        [Tooltip("Formwork panels that cured a different shade, and patched repairs.")]
        public Material patchDarkDecal;
        public Material patchLightDecal;
        [Tooltip("Rust bleeding down the concrete under railing posts, pipe brackets and cable anchors.")]
        public Material rustStreakDecal;
        [Tooltip("Flip decal textures vertically if streaks appear to run upward.")]
        public bool flipDecalV;
        [Tooltip("Decal draw distance (m). Lower = cheaper.")]
        public float decalDrawDistance = 180f;

        [Header("Irregularity")]
        [Tooltip("Concrete blocks get subdivided, gently warped faces and varied edge chamfers instead of perfect boxes.")]
        public bool irregularBlocks = true;
        [Tooltip("Maximum inward warp of concrete faces (m). 1-2 cm reads as cast concrete; more looks melted.")]
        public float surfaceWarp = 0.018f;
        [Tooltip("Copings on wall tops, cornice bands under roof edges and sealed movement joints on long faces.")]
        public bool architecturalTrim = true;

        [Header("Extras")]
        public bool buildCity = true;
        public bool buildLights = true;

        /// <summary>Optional hook so the editor can save generated meshes as assets.</summary>
        [NonSerialized] public Func<Mesh, Mesh> meshSink;

        // ------------------------------------------------------------------ Build state
        Transform _root;
        Transform _group;
        System.Random _rng;
        readonly Dictionary<string, Mesh> _boxCache = new Dictionary<string, Mesh>();
        readonly Dictionary<string, MeshBuilder> _batches = new Dictionary<string, MeshBuilder>();
        readonly Dictionary<string, Material> _batchMats = new Dictionary<string, Material>();
        int _layerWall, _layerMantle;

        public Transform Root => _root;

        // ================================================================== Entry points

        [ContextMenu("Rebuild")]
        public void Rebuild()
        {
            Clear();
            Build();
        }

        [ContextMenu("Clear")]
        public void Clear()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var c = transform.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(c);
                else DestroyImmediate(c);
            }
        }

        public void Build()
        {
            _rng = new System.Random(seed);
            _boxCache.Clear();
            _batches.Clear();
            _batchMats.Clear();
            _layerWall = Mathf.Max(0, GameLayers.Wallrunnable);
            _layerMantle = Mathf.Max(0, GameLayers.Mantleable);

            _root = new GameObject(layout == Layout.TestCourse ? "TestCourse" : "Level1").transform;
            _root.SetParent(transform, false);
            _group = _root;

            _propLookup = null;
            _propBatches.Clear();
            _footprints.Clear();
            _propRng = new System.Random(seed * 7919 + 101);
            ResetStreet();

            if (layout == Layout.TestCourse) BuildTestCourse();
            else BuildLevel1();

            FlushBatches();
            FlushProps();
        }

        // ================================================================== Primitive helpers

        Transform Group(string name)
        {
            var g = new GameObject(name).transform;
            g.SetParent(_root, false);
            _group = g;
            return g;
        }

        /// <summary>Box from min/max corners (axis aligned).</summary>
        protected GameObject BoxMM(string name, Vector3 min, Vector3 max, Surf surf, Material mat = null, bool weather = true, float dampY = float.NaN)
        {
            return Box(name, (min + max) * 0.5f, max - min, surf, Quaternion.identity, mat, weather, dampY);
        }

        /// <summary>The main building block: chamfered concrete box with a collider on the right layer.</summary>
        protected GameObject Box(string name, Vector3 center, Vector3 size, Surf surf, Quaternion rot, Material mat = null, bool weather = true, float dampY = float.NaN)
        {
            if (mat == null) mat = PickConcrete(center, surf);

            var go = new GameObject(name);
            go.transform.SetParent(_group, false);
            go.transform.SetPositionAndRotation(center, rot);
            go.isStatic = true;
            // Wall concrete gets the floor concrete on its upward faces, so walkable tops never show
            // board-form planks (triplanar would project the wall texture straight down onto them).
            bool splitTop = concreteFloor != null && mat != concreteFloor && concreteWall != null && Array.IndexOf(concreteWall, mat) >= 0;
            go.AddComponent<MeshFilter>().sharedMesh = irregularBlocks && IsConcrete(mat)
                ? IrregularBoxMesh(name, center, size, surf, splitTop)
                : BoxMesh(size, splitTop);
            var mr = go.AddComponent<MeshRenderer>();
            if (splitTop) mr.sharedMaterials = new[] { mat, concreteFloor };
            else mr.sharedMaterial = mat;

            switch (surf)
            {
                case Surf.Floor:
                    go.layer = _layerMantle;
                    go.AddComponent<BoxCollider>().size = size;
                    break;
                case Surf.Wall:
                    go.layer = _layerWall;
                    go.AddComponent<BoxCollider>().size = size;
                    // Thin mantleable lip 1 cm proud of the top so the mantle probe hits it first.
                    var lip = new GameObject("MantleLip");
                    lip.layer = _layerMantle;
                    lip.isStatic = true;
                    lip.transform.SetParent(go.transform, false);
                    lip.transform.localPosition = new Vector3(0f, size.y * 0.5f - 0.02f, 0f);
                    lip.AddComponent<BoxCollider>().size = new Vector3(size.x, 0.06f, size.z);
                    break;
                case Surf.Solid:
                    go.AddComponent<BoxCollider>().size = size;
                    break;
            }

            if (weather && weatheringDecals && surf != Surf.Deco) Weather(go.transform, size, dampY);
            if (surf == Surf.Floor && weatheringDecals && crackedDecal != null && IsConcrete(mat)) CrackedPatches(go.transform, size);
            if (weather && architecturalTrim && surf != Surf.Deco && IsConcrete(mat)) Trim(go.transform, size, surf);
            return go;
        }

        bool IsConcrete(Material m) =>
            m != null && (m == concreteFloor || m == concreteDark || (concreteWall != null && Array.IndexOf(concreteWall, m) >= 0));

        /// <summary>A unique, gently warped block with a chamfer width that varies block to block.</summary>
        Mesh IrregularBoxMesh(string name, Vector3 center, Vector3 size, Surf surf, bool splitTop)
        {
            int seed = Mathf.RoundToInt(center.x * 13.7f) * 73856093 ^ Mathf.RoundToInt(center.y * 7.3f) * 19349663 ^ Mathf.RoundToInt(center.z * 5.1f) * 83492791;
            float bev = bevel * Rand(0.7f, 1.8f);
            var mb = new MeshBuilder();
            // Walkable tops stay nearly flat; walls and undersides can bow more.
            mb.AddIrregularBox(Matrix4x4.identity, size, bev, surfaceWarp, seed, surf == Surf.Floor ? 0.2f : 0.5f, 0.85f, 24);
            Mesh m = mb.ToMesh("Block_" + name);
            if (splitTop) SplitTopFaces(m);
            if (meshSink != null) m = meshSink(m);
            return m;
        }

        /// <summary>
        /// Architectural trim on an exposed block: a coping with drip overhang on wall tops, or a
        /// projecting cornice band just under a roof edge, plus dark sealed movement joints every
        /// 8-11 m along long faces. Visual only (no colliders); everything stays within a few cm
        /// of the block so it never changes how the course plays.
        /// </summary>
        void Trim(Transform block, Vector3 size, Surf surf)
        {
            if (size.y < 4f) return;
            var trim = Batch("Trim", concreteDark != null ? concreteDark : concreteFloor);
            var joints = Batch("Joints", cable != null ? cable : concreteDark);
            Matrix4x4 bm = Matrix4x4.TRS(block.position, block.rotation, Vector3.one);
            Vector3 h = size * 0.5f;

            if (surf == Surf.Wall)
            {
                // Coping: 0.3 m deep, 5 cm proud on every side, its top 1 cm above the wall top.
                trim.AddBevelBox(bm * Matrix4x4.Translate(new Vector3(0f, h.y - 0.14f, 0f)), new Vector3(size.x + 0.1f, 0.3f, size.z + 0.1f), 0.02f);
            }
            else if (size.x > 2f && size.z > 2f)
            {
                // Cornice band a little under the roof edge (so it never trips a mantle).
                float drop = Rand(0.35f, 0.6f);
                trim.AddBevelBox(bm * Matrix4x4.Translate(new Vector3(0f, h.y - drop, 0f)), new Vector3(size.x + 0.16f, 0.3f, size.z + 0.16f), 0.02f);
            }

            // Movement joints on long vertical faces.
            for (int face = 0; face < 4; face++)
            {
                bool xFace = face < 2;
                float sgn = face % 2 == 0 ? 1f : -1f;
                float width = xFace ? size.z : size.x;
                if (width < 14f) continue;
                float off = (xFace ? h.x : h.z) + 0.006f;
                float top = h.y - (surf == Surf.Wall ? 0.32f : 0.75f);
                float bottom = Mathf.Max(-h.y, top - 40f);
                for (float u = -width * 0.5f + Rand(6f, 9f); u < width * 0.5f - 3f; u += Rand(8f, 11f))
                {
                    Vector3 c = xFace ? new Vector3(sgn * off, (top + bottom) * 0.5f, u) : new Vector3(u, (top + bottom) * 0.5f, sgn * off);
                    Vector3 sz = xFace ? new Vector3(0.012f, top - bottom, 0.035f) : new Vector3(0.035f, top - bottom, 0.012f);
                    joints.AddBox(bm * Matrix4x4.Translate(c), sz);
                }
            }
        }

        /// <summary>Tilted pillar/slab: the top centre is given; the body extends down by <paramref name="depth"/>.</summary>
        protected GameObject TiltedPillar(string name, Vector3 topCenter, Vector2 topSize, Vector3 tiltEuler, float depth)
        {
            Quaternion rot = Quaternion.Euler(tiltEuler);
            Vector3 size = new Vector3(topSize.x, depth, topSize.y);
            Vector3 center = topCenter - rot * Vector3.up * (depth * 0.5f);
            return Box(name, center, size, Surf.Floor, rot, null, true, float.NaN);
        }

        /// <summary>Box whose top surface is a slope from (z0, y0) to (z1, y1), across x0..x1.</summary>
        protected GameObject Ramp(string name, float x0, float x1, float z0, float y0, float z1, float y1, float thickness, Surf surf)
        {
            float dz = z1 - z0, dy = y1 - y0;
            float len = Mathf.Sqrt(dz * dz + dy * dy);
            float angle = -Mathf.Atan2(dy, dz) * Mathf.Rad2Deg; // positive X rotation pitches +Z downward
            Quaternion rot = Quaternion.Euler(angle, 0f, 0f);
            Vector3 topMid = new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f);
            Vector3 center = topMid - rot * Vector3.up * (thickness * 0.5f);
            return Box(name, center, new Vector3(x1 - x0, thickness, len + 0.02f), surf, rot, null, false);
        }

        Mesh BoxMesh(Vector3 size, bool splitTop = false)
        {
            string key = $"{size.x:0.###}x{size.y:0.###}x{size.z:0.###}b{bevel:0.###}" + (splitTop ? "t" : "");
            if (_boxCache.TryGetValue(key, out Mesh m) && m != null) return m;
            var mb = new MeshBuilder();
            mb.AddBevelBox(Matrix4x4.identity, size, bevel);
            m = mb.ToMesh("Block_" + key);
            if (splitTop) SplitTopFaces(m);
            if (meshSink != null) m = meshSink(m);
            _boxCache[key] = m;
            return m;
        }

        /// <summary>Moves upward-facing triangles (local normal.y &gt; 0.7) into sub-mesh 1.</summary>
        static void SplitTopFaces(Mesh m)
        {
            var tris = m.triangles;
            var normals = m.normals;   // flat shaded: every vertex carries its face normal
            var sides = new List<int>(tris.Length);
            var tops = new List<int>(tris.Length / 4);
            for (int i = 0; i < tris.Length; i += 3)
            {
                float ny = (normals[tris[i]].y + normals[tris[i + 1]].y + normals[tris[i + 2]].y) / 3f;
                var list = ny > 0.7f ? tops : sides;
                list.Add(tris[i]); list.Add(tris[i + 1]); list.Add(tris[i + 2]);
            }
            m.subMeshCount = 2;
            m.SetTriangles(sides, 0);
            m.SetTriangles(tops, 1);
            m.RecalculateBounds();
        }

        Material PickConcrete(Vector3 p, Surf surf)
        {
            if (surf == Surf.Floor && concreteFloor != null && _rng.NextDouble() < 0.35) return concreteFloor;
            if (concreteWall == null || concreteWall.Length == 0) return concreteFloor;
            // Variation from world position so the same block always gets the same variant.
            int h = Mathf.Abs(Mathf.RoundToInt(p.x * 7.13f) * 73856093 ^ Mathf.RoundToInt(p.y * 3.7f) * 19349663 ^ Mathf.RoundToInt(p.z * 5.31f) * 83492791);
            return concreteWall[h % concreteWall.Length];
        }

        float Rand(float a, float b) => a + (float)_rng.NextDouble() * (b - a);

        // ------------------------------------------------------------------ Batched decoration

        /// <summary>Returns a mesh builder that collects decoration geometry sharing one material.</summary>
        MeshBuilder Batch(string name, Material mat)
        {
            string key = name + "|" + (mat != null ? mat.name : "null");
            if (!_batches.TryGetValue(key, out MeshBuilder mb))
            {
                mb = new MeshBuilder();
                _batches[key] = mb;
                _batchMats[key] = mat;
            }
            return mb;
        }

        void FlushBatches()
        {
            var parent = new GameObject("Decoration").transform;
            parent.SetParent(_root, false);
            foreach (var kv in _batches)
            {
                if (kv.Value.VertexCount == 0) continue;
                var go = new GameObject("Deco_" + kv.Key.Split('|')[0]);
                go.transform.SetParent(parent, false);
                go.isStatic = true;
                Mesh m = kv.Value.ToMesh("Deco_" + kv.Key.Replace('|', '_'));
                if (meshSink != null) m = meshSink(m);
                go.AddComponent<MeshFilter>().sharedMesh = m;
                go.AddComponent<MeshRenderer>().sharedMaterial = _batchMats[kv.Key];
            }
            _batches.Clear();
        }

        /// <summary>Invisible collider (for railings and other batched pieces that must block).</summary>
        void Collider(string name, Vector3 center, Vector3 size, Quaternion rot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_group, false);
            go.transform.SetPositionAndRotation(center, rot);
            go.isStatic = true;
            go.AddComponent<BoxCollider>().size = size;
        }

        // ================================================================== Modular pieces

        /// <summary>
        /// Metal railing between two points at a floor height, with a blocking collider: square
        /// posts on bolted base plates, a round handrail and knee rail. If <paramref name="edgeNormal"/>
        /// is given (the railing runs along a roof edge facing that way), rust bleeds down the face
        /// below some of the posts.
        /// </summary>
        protected void Railing(Vector3 a, Vector3 b, float height = 1.05f, Vector3 edgeNormal = default, float edgeOffset = 0.1f)
        {
            var mb = Batch("Railings", metalRust);
            Vector3 d = b - a;
            float len = d.magnitude;
            Quaternion rot = Quaternion.LookRotation(d.normalized, Vector3.up);
            int posts = Mathf.Max(2, Mathf.CeilToInt(len / 1.6f) + 1);
            for (int i = 0; i < posts; i++)
            {
                Vector3 p = Vector3.Lerp(a, b, i / (float)(posts - 1));
                mb.AddBox(Matrix4x4.TRS(p + Vector3.up * height * 0.5f, rot, Vector3.one), new Vector3(0.05f, height, 0.05f));
                mb.AddBox(Matrix4x4.TRS(p + Vector3.up * 0.006f, rot, Vector3.one), new Vector3(0.14f, 0.012f, 0.14f));
                if (edgeNormal != Vector3.zero && _rng.NextDouble() < 0.6)
                    RustStreak(p + edgeNormal * edgeOffset + Vector3.down * 0.05f, edgeNormal, Rand(0.6f, 2.4f));
            }
            Vector3 lift = Vector3.up * height;
            mb.AddPipe(new List<Vector3> { a + lift - d.normalized * 0.04f, b + lift + d.normalized * 0.04f }, 0.024f, 8);
            mb.AddPipe(new List<Vector3> { a + lift * 0.5f, b + lift * 0.5f }, 0.015f, 6);
            Vector3 mid = (a + b) * 0.5f;
            Collider("RailingCollider", mid + Vector3.up * height * 0.5f, new Vector3(0.12f, height, len), rot);
        }

        /// <summary>Rust running down a wall from <paramref name="source"/> (on the face plane).</summary>
        protected void RustStreak(Vector3 source, Vector3 faceNormal, float length)
        {
            if (rustStreakDecal == null || !weatheringDecals) return;
            var holder = _group;
            Decal(holder, rustStreakDecal, source + Vector3.down * (length * 0.5f), faceNormal, new Vector2(Rand(0.25f, 0.45f), length), 0f, true);
        }

        /// <summary>
        /// Downward-curving cantilevered concrete "beak" jutting from a wall.
        /// <paramref name="root"/> is where it leaves the wall; <paramref name="outward"/> is the wall normal.
        /// </summary>
        protected void Beak(Vector3 root, Vector3 outward, float width, float thickness, int segments = 5, float segLen = 1.4f, float curlDeg = 14f)
        {
            var mb = Batch("Beaks", concreteDark != null ? concreteDark : concreteFloor);
            outward.y = 0f; outward.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, outward);
            Vector3 p = root;
            for (int i = 0; i < segments; i++)
            {
                float a = i * curlDeg * Mathf.Deg2Rad;
                Vector3 dir = (outward * Mathf.Cos(a) - Vector3.up * Mathf.Sin(a)).normalized;
                float thick = Mathf.Lerp(thickness, thickness * 0.55f, i / (float)segments);
                Quaternion rot = Quaternion.LookRotation(dir, Vector3.Cross(dir, side));
                mb.AddBevelBox(Matrix4x4.TRS(p + dir * segLen * 0.5f, rot, Vector3.one), new Vector3(width, thick, segLen * 1.08f), bevel);
                p += dir * segLen;
            }
            // A fat root block anchoring it in the wall.
            Quaternion r0 = Quaternion.LookRotation(outward, Vector3.up);
            mb.AddBevelBox(Matrix4x4.TRS(root - outward * 0.4f + Vector3.up * thickness * 0.1f, r0, Vector3.one), new Vector3(width * 1.1f, thickness * 1.3f, 1.2f), bevel);
        }

        /// <summary>
        /// Grid of small recessed square windows on a wall face: dark glass set back behind a
        /// protruding concrete frame, so every window casts its own little shadow.
        /// </summary>
        protected void WindowGrid(Vector3 faceCenter, Vector3 normal, float width, float height, int cols, int rows, float windowSize, float frameDepth = 0.3f)
        {
            var frames = Batch("WindowFrames", concreteDark != null ? concreteDark : concreteFloor);
            var glass = Batch("WindowGlass", windowGlass);
            normal.y = 0f; normal.Normalize();
            Quaternion rot = Quaternion.LookRotation(normal, Vector3.up);
            Vector3 right = rot * Vector3.right;
            float cw = width / cols, rh = height / rows;
            float bar = Mathf.Max(0.05f, (Mathf.Min(cw, rh) - windowSize) * 0.5f);

            for (int c = 0; c < cols; c++)
            for (int r = 0; r < rows; r++)
            {
                Vector3 cell = faceCenter + right * (-width * 0.5f + cw * (c + 0.5f)) + Vector3.up * (-height * 0.5f + rh * (r + 0.5f));
                // Glass sits just proud of the wall; the frame protrudes further.
                glass.AddBox(Matrix4x4.TRS(cell + normal * 0.01f, rot, Vector3.one), new Vector3(windowSize, windowSize, 0.02f));
                Vector3 fc = cell + normal * (frameDepth * 0.5f);
                float outer = windowSize + bar * 2f;
                frames.AddBox(Matrix4x4.TRS(fc + Vector3.up * (windowSize + bar) * 0.5f, rot, Vector3.one), new Vector3(outer, bar, frameDepth));
                frames.AddBox(Matrix4x4.TRS(fc - Vector3.up * (windowSize + bar) * 0.5f, rot, Vector3.one), new Vector3(outer, bar, frameDepth));
                frames.AddBox(Matrix4x4.TRS(fc + right * (windowSize + bar) * 0.5f, rot, Vector3.one), new Vector3(bar, windowSize, frameDepth));
                frames.AddBox(Matrix4x4.TRS(fc - right * (windowSize + bar) * 0.5f, rot, Vector3.one), new Vector3(bar, windowSize, frameDepth));
            }
        }

        /// <summary>Vertical rusty drainpipe with bracket rings, hugging a wall.</summary>
        protected void DrainPipe(Vector3 bottom, float height, Vector3 wallNormal, float radius = 0.16f)
        {
            var mb = Batch("Pipes", metalRust);
            mb.AddCylinder(Matrix4x4.Translate(bottom), radius, radius, height, 8, false);
            for (float y = 1.5f; y < height; y += 2.8f)
            {
                Vector3 p = bottom + Vector3.up * y;
                mb.AddCylinder(Matrix4x4.Translate(p - Vector3.up * 0.06f), radius * 1.35f, radius * 1.35f, 0.12f, 8, true);
                mb.AddBox(Matrix4x4.TRS(p - wallNormal * (radius + 0.08f), Quaternion.LookRotation(wallNormal), Vector3.one), new Vector3(0.06f, 0.08f, 0.22f));
                if (_rng.NextDouble() < 0.45)
                    RustStreak(p - wallNormal * (radius + 0.19f) + Vector3.down * 0.06f, wallNormal, Rand(0.8f, 3f));
            }
        }

        /// <summary>
        /// Timber utility pole on a concrete footing, leaning very slightly as real ones do: a
        /// braced crossarm with three glazed pin insulators (two on the arm, one on the pole top),
        /// a lower bracket for the thicker telecom lines, galvanised step bolts, and optionally a
        /// pole-mounted transformer with drop leads to the arm.
        /// Returns attachment points: [0] arm left, [1] arm right, [2] pole top, [3] and [4] telecom.
        /// </summary>
        protected Vector3[] UtilityPole(Vector3 baseP, float height, float yaw, bool transformer = false)
        {
            var wood = Batch("PoleWood", poleWood != null ? poleWood : metalRust);
            var steel = Batch("PoleHardware", galvanized != null ? galvanized : metalRust);
            var cer = Batch("Insulators", ceramic != null ? ceramic : metalRust);
            var foot = Batch("Trim", concreteDark != null ? concreteDark : concreteFloor);

            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            Quaternion lean = Quaternion.Euler(Rand(-1.3f, 1.3f), 0f, Rand(-1.3f, 1.3f));
            Quaternion q = lean * rot;
            Vector3 up = lean * Vector3.up, r = q * Vector3.right, f = q * Vector3.forward;
            Vector3 P(float y) => baseP + up * y;

            foot.AddBevelBox(Matrix4x4.TRS(baseP + Vector3.up * 0.12f, rot, Vector3.one), new Vector3(0.7f, 0.24f, 0.7f), 0.03f);
            wood.AddCylinder(Matrix4x4.TRS(baseP, q, Vector3.one), 0.155f, 0.105f, height, 12, true);
            // Weathered cap on the pole top.
            steel.AddCylinder(Matrix4x4.TRS(P(height), q, Vector3.one), 0.115f, 0.06f, 0.05f, 12, true);

            // Crossarm with two diagonal flat-bar braces.
            float yArm = height - 0.55f;
            Vector3 arm = P(yArm) + f * 0.17f;
            wood.AddBevelBox(Matrix4x4.TRS(arm, q, Vector3.one), new Vector3(2.4f, 0.11f, 0.09f), 0.01f);
            steel.AddBox(Matrix4x4.TRS(arm - f * 0.05f, q, Vector3.one), new Vector3(0.12f, 0.16f, 0.02f));   // through-bolt plate
            for (int s = -1; s <= 1; s += 2)
                Bar(steel, P(yArm - 0.62f) + f * 0.15f, arm + r * (s * 0.62f) - up * 0.05f, 0.04f, 0.008f);

            var pts = new Vector3[5];
            pts[0] = Insulator(cer, steel, arm - r * 1.05f + up * 0.055f, up);
            pts[1] = Insulator(cer, steel, arm + r * 1.05f + up * 0.055f, up);
            pts[2] = Insulator(cer, steel, P(height + 0.05f), up);

            // Telecom bracket lower down: thicker cables on a short steel arm.
            float yTel = height - 2.3f;
            Vector3 tel = P(yTel) + f * 0.2f;
            steel.AddBox(Matrix4x4.TRS(tel, q, Vector3.one), new Vector3(0.7f, 0.05f, 0.05f));
            pts[3] = tel - r * 0.3f - up * 0.06f;
            pts[4] = tel + r * 0.3f - up * 0.06f;

            // Step bolts, alternating sides, from 2.4 m up.
            for (float y = 2.4f; y < yTel - 0.4f; y += 0.42f)
            {
                Vector3 side = ((int)(y / 0.42f) % 2 == 0 ? r : -r);
                Bar(steel, P(y) + side * 0.12f, P(y) + side * 0.32f + up * 0.02f, 0.022f, 0.022f);
            }

            if (transformer)
            {
                // Grey can on a hanger bracket on the far side, two bushings, drop leads to the arm.
                Vector3 can = P(yArm - 2.1f) - f * 0.5f;
                steel.AddCylinder(Matrix4x4.TRS(can, q, Vector3.one), 0.33f, 0.33f, 1.05f, 14, true);
                steel.AddCylinder(Matrix4x4.TRS(can + up * 1.05f, q, Vector3.one), 0.35f, 0.2f, 0.08f, 14, true);
                steel.AddBox(Matrix4x4.TRS(P(yArm - 1.4f) - f * 0.2f, q, Vector3.one), new Vector3(0.1f, 0.5f, 0.3f));
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 bush = can + up * 1.13f + r * (s * 0.15f);
                    cer.AddCylinder(Matrix4x4.TRS(bush, q, Vector3.one), 0.045f, 0.03f, 0.22f, 8, true);
                    Cable(bush + up * 0.22f, pts[s < 0 ? 0 : 1], 0.05f, 0.008f);
                }
            }
            return pts;
        }

        /// <summary>Guy wire from high on a pole down to a ground anchor plate.</summary>
        protected void GuyWire(Vector3 from, Vector3 ground)
        {
            var steel = Batch("PoleHardware", galvanized != null ? galvanized : metalRust);
            steel.AddBox(Matrix4x4.Translate(ground + Vector3.up * 0.02f), new Vector3(0.22f, 0.04f, 0.22f));
            Cable(from, ground + Vector3.up * 0.05f, 0.04f, 0.007f);
            // Guard sleeve on the bottom 2 m.
            Vector3 d = (from - ground).normalized;
            Bar(steel, ground + d * 0.1f, ground + d * 2f, 0.05f, 0.05f);
        }

        /// <summary>Glazed pin insulator: steel pin, three skirts. Returns the conductor groove.</summary>
        Vector3 Insulator(MeshBuilder cer, MeshBuilder steel, Vector3 basePoint, Vector3 up)
        {
            Quaternion q = Quaternion.FromToRotation(Vector3.up, up);
            steel.AddCylinder(Matrix4x4.TRS(basePoint, q, Vector3.one), 0.012f, 0.012f, 0.08f, 6, false);
            Vector3 p = basePoint + up * 0.06f;
            float[] radii = { 0.075f, 0.065f, 0.05f };
            for (int i = 0; i < 3; i++)
            {
                cer.AddCylinder(Matrix4x4.TRS(p, q, Vector3.one), radii[i], radii[i] * 0.55f, 0.045f, 10, true);
                p += up * 0.045f;
            }
            cer.AddCylinder(Matrix4x4.TRS(p, q, Vector3.one), 0.035f, 0.03f, 0.05f, 10, true);
            return p + up * 0.03f;
        }

        /// <summary>Flat or square bar between two points.</summary>
        static void Bar(MeshBuilder mb, Vector3 a, Vector3 b, float width, float thickness)
        {
            Vector3 d = b - a;
            if (d.sqrMagnitude < 1e-6f) return;
            Vector3 upHint = Mathf.Abs(Vector3.Dot(d.normalized, Vector3.up)) > 0.95f ? Vector3.forward : Vector3.up;
            mb.AddBox(Matrix4x4.TRS((a + b) * 0.5f, Quaternion.LookRotation(d, upHint), Vector3.one), new Vector3(width, thickness, d.magnitude));
        }

        /// <summary>
        /// Wall anchor where overhead lines terminate on a building: a galvanised bracket with an
        /// insulator, and rust bleeding below it. Returns the conductor point.
        /// </summary>
        protected Vector3 CableAnchor(Vector3 onWall, Vector3 wallNormal)
        {
            var steel = Batch("PoleHardware", galvanized != null ? galvanized : metalRust);
            var cer = Batch("Insulators", ceramic != null ? ceramic : metalRust);
            Quaternion q = Quaternion.LookRotation(wallNormal, Vector3.up);
            steel.AddBox(Matrix4x4.TRS(onWall + wallNormal * 0.01f, q, Vector3.one), new Vector3(0.16f, 0.22f, 0.02f));
            steel.AddBox(Matrix4x4.TRS(onWall + wallNormal * 0.17f, q, Vector3.one), new Vector3(0.03f, 0.03f, 0.32f));
            Vector3 tip = Insulator(cer, steel, onWall + wallNormal * 0.3f + Vector3.up * 0.015f, Vector3.up);
            RustStreak(onWall + Vector3.down * 0.1f, wallNormal, Rand(1f, 2.5f));
            return tip;
        }

        /// <summary>
        /// Rooftop air-handling unit: concrete plinth, galvanised cabinet (solid), angled louvres on
        /// the long sides, fan guards on top and refrigerant pipes dropping into the roof.
        /// </summary>
        protected void RoofUnit(string name, Vector3 min, Vector3 max)
        {
            BoxMM(name + "_Plinth", new Vector3(min.x - 0.1f, min.y, min.z - 0.1f), new Vector3(max.x + 0.1f, min.y + 0.15f, max.z + 0.1f), Surf.Solid, concreteDark, false);
            BoxMM(name, new Vector3(min.x, min.y + 0.15f, min.z), max, Surf.Solid, galvanized != null ? galvanized : concreteDark, false);
            var steel = Batch("PoleHardware", galvanized != null ? galvanized : metalRust);
            var dark = Batch("Joints", cable != null ? cable : concreteDark);
            Vector3 size = max - min, c = (min + max) * 0.5f;
            bool alongZ = size.z >= size.x;
            float len = alongZ ? size.z : size.x, depth = alongZ ? size.x : size.z;
            Vector3 axis = alongZ ? Vector3.forward : Vector3.right, across = alongZ ? Vector3.right : Vector3.forward;
            Quaternion q = Quaternion.LookRotation(axis, Vector3.up);

            // Louvres: dark backing panel, then angled slats, on both long sides.
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 face = c + across * (s * depth * 0.5f);
                float y0 = min.y + 0.45f, y1 = max.y - 0.2f;
                dark.AddBox(Matrix4x4.TRS(new Vector3(face.x, (y0 + y1) * 0.5f, face.z) + across * (s * 0.005f), q, Vector3.one),
                    alongZ ? new Vector3(0.01f, y1 - y0, len - 0.4f) : new Vector3(0.01f, y1 - y0, len - 0.4f));
                for (float y = y0 + 0.06f; y < y1; y += 0.1f)
                {
                    Quaternion tilt = q * Quaternion.AngleAxis(s * 35f, Vector3.forward);
                    steel.AddBox(Matrix4x4.TRS(new Vector3(face.x, y, face.z) + across * (s * 0.03f), tilt, Vector3.one), new Vector3(0.06f, 0.012f, len - 0.4f));
                }
            }

            // Fan guards on top.
            int fans = Mathf.Max(1, Mathf.FloorToInt(len / 1.6f));
            for (int i = 0; i < fans; i++)
            {
                Vector3 fc = c + axis * ((i + 0.5f) / fans - 0.5f) * len * 0.9f;
                fc.y = max.y;
                Matrix4x4 fm = Matrix4x4.TRS(fc + Vector3.up * 0.04f, Quaternion.Euler(90f, 0f, 0f), Vector3.one);
                float rr = Mathf.Min(0.55f, depth * 0.38f);
                dark.AddCylinder(Matrix4x4.Translate(fc), rr, rr, 0.012f, 20, true);
                steel.AddRing(fm, rr, rr + 0.06f, 0.08f, 0f, 360f, 24, false);
                for (int k = 0; k < 4; k++)
                    steel.AddBox(Matrix4x4.TRS(fc + Vector3.up * 0.07f, Quaternion.Euler(0f, k * 45f, 0f), Vector3.one), new Vector3(rr * 2f, 0.015f, 0.015f));
                steel.AddCylinder(Matrix4x4.Translate(fc + Vector3.up * 0.02f), rr * 0.18f, rr * 0.18f, 0.08f, 10, true);
            }

            // Refrigerant pipes from the end of the cabinet down into the roof.
            Vector3 end = c + axis * (len * 0.5f) - across * (depth * 0.25f);
            for (int k = 0; k < 2; k++)
            {
                Vector3 o = across * (k * 0.12f);
                steel.AddPipe(new List<Vector3>
                {
                    new Vector3(end.x, min.y + 0.9f, end.z) + o - axis * 0.05f,
                    new Vector3(end.x, min.y + 0.9f, end.z) + o + axis * 0.35f,
                    new Vector3(end.x, min.y - 0.05f, end.z) + o + axis * 0.35f,
                }, 0.025f, 8);
            }
        }

        /// <summary>Sagging cable between two points.</summary>
        protected void Cable(Vector3 a, Vector3 b, float sag, float radius = 0.016f)
        {
            var mb = Batch("Cables", cable != null ? cable : metalRust);
            var pts = new List<Vector3>();
            const int n = 14;
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                pts.Add(Vector3.Lerp(a, b, t) + Vector3.down * (sag * 4f * t * (1f - t)));
            }
            mb.AddTube(pts, radius);
        }

        /// <summary>
        /// Background brutalist tower block. The material does the facade (slab bands, pilasters,
        /// recessed and lit windows); the geometry adds what a texture can't: projecting floor
        /// slabs every 4 storeys, corner fins, a setback crown, a roof slab and rooftop plant.
        /// </summary>
        protected void Tower(Vector3 basePos, Vector3 size)
        {
            var mb = Batch("City", cityTower != null ? cityTower : concreteDark);
            var plain = Batch("CityTrim", concreteFloor != null ? concreteFloor : concreteDark);
            Matrix4x4 At(float y, float dx = 0f, float dz = 0f) => Matrix4x4.Translate(basePos + new Vector3(dx, y, dz));

            // Storeys are 3 m (matches the facade texture), so heights snap to whole storeys.
            float h = Mathf.Max(6f, Mathf.Round(size.y / 3f) * 3f);
            bool crown = h > 45f && _rng.NextDouble() < 0.5;
            float h1 = crown ? Mathf.Round(h * Rand(0.65f, 0.8f) / 3f) * 3f : h;
            Vector2 fp = new Vector2(size.x, size.z);

            Section(0f, h1, fp, Vector2.zero);
            if (crown)
            {
                Vector2 fp2 = fp * Rand(0.55f, 0.8f);
                Vector2 off = new Vector2((fp.x - fp2.x) * Rand(-0.4f, 0.4f), (fp.y - fp2.y) * Rand(-0.4f, 0.4f));
                Section(h1 + 0.6f, h - h1, fp2, off);
            }

            void Section(float y0, float hs, Vector2 f, Vector2 o)
            {
                mb.AddBox(At(y0 + hs * 0.5f, o.x, o.y), new Vector3(f.x, hs, f.y));

                // Projecting floor slabs every 4 storeys (on the facade's slab rows).
                float bandEvery = _rng.NextDouble() < 0.5 ? 12f : 6f;
                for (float y = Mathf.Ceil((y0 + 3f) / bandEvery) * bandEvery; y < y0 + hs - 2f; y += bandEvery)
                    plain.AddBox(At(y + 0.18f, o.x, o.y), new Vector3(f.x + 0.7f, 0.36f, f.y + 0.7f));

                // Corner fins on some towers: tall concrete blades proud of each corner.
                if (_rng.NextDouble() < 0.5)
                {
                    for (int cx = -1; cx <= 1; cx += 2)
                    for (int cz = -1; cz <= 1; cz += 2)
                        mb.AddBox(At(y0 + hs * 0.5f, o.x + cx * (f.x * 0.5f + 0.15f), o.y + cz * (f.y * 0.5f + 0.15f)), new Vector3(1f, hs, 1f));
                }

                // Roof slab with a slight overhang: also keeps the facade texture off the roof.
                plain.AddBox(At(y0 + hs + 0.3f, o.x, o.y), new Vector3(f.x + 0.6f, 0.6f, f.y + 0.6f));

                // Rooftop plant: lift overrun / water tanks.
                int plant = _rng.Next(0, 3);
                for (int k = 0; k < plant; k++)
                {
                    Vector3 ps = new Vector3(f.x * Rand(0.15f, 0.35f), Rand(2f, 4.5f), f.y * Rand(0.15f, 0.35f));
                    plain.AddBox(At(y0 + hs + 0.6f + ps.y * 0.5f, o.x + Rand(-0.3f, 0.3f) * f.x, o.y + Rand(-0.3f, 0.3f) * f.y), ps);
                }
            }
        }

        // ------------------------------------------------------------------ Weathering

        /// <summary>
        /// Adds world-space weathering to a block's vertical faces using decal projectors:
        /// grime / water streaks hanging from the top edge, and a damp band at the base
        /// (only where the base meets a floor, given by <paramref name="dampY"/>).
        /// Placement and texture offsets are hashed from world position, so no two walls match.
        /// </summary>
        void Weather(Transform block, Vector3 size, float dampY)
        {
            if (grimeDecal == null && dampDecal == null) return;
            if (size.y < 2.5f) return;

            Vector3 c = block.position;
            Quaternion rot = block.rotation;
            for (int face = 0; face < 4; face++)
            {
                Vector3 nLocal = face == 0 ? Vector3.right : face == 1 ? Vector3.left : face == 2 ? Vector3.forward : Vector3.back;
                Vector3 n = rot * nLocal;
                if (Mathf.Abs(n.y) > 0.3f) continue;
                float faceWidth = face < 2 ? size.z : size.x;
                float halfDepth = face < 2 ? size.x * 0.5f : size.z * 0.5f;
                if (faceWidth < 2f) continue;
                Vector3 right = rot * (face < 2 ? Vector3.forward : Vector3.right);
                Vector3 faceCenter = c + n * halfDepth;
                float top = c.y + size.y * 0.5f;

                // Grime streaks: tiles along the top edge with random widths and lengths.
                if (grimeDecal != null)
                {
                    float x = -faceWidth * 0.5f;
                    while (x < faceWidth * 0.5f - 0.5f)
                    {
                        float w = Mathf.Min(Rand(2.5f, 6f), faceWidth * 0.5f - x);
                        float h = Mathf.Min(size.y, Rand(3f, 9f));
                        if (_rng.NextDouble() < 0.8)
                        {
                            Vector3 p = faceCenter + right * (x + w * 0.5f) + Vector3.up * (top - h * 0.5f - c.y);
                            Decal(block, grimeDecal, p, n, new Vector2(w, h), Rand(0f, 1f));
                        }
                        x += w;
                    }
                }

                // A few formwork panels / repairs that cured a different shade, low enough to be seen.
                if (patchDarkDecal != null && patchLightDecal != null)
                {
                    float bottom = c.y - size.y * 0.5f;
                    float yLo = Mathf.Max(bottom + 0.5f, top - 22f);
                    int count = Mathf.Min(4, Mathf.FloorToInt(faceWidth * Mathf.Min(size.y, 22f) / 70f)) + (_rng.NextDouble() < 0.5 ? 1 : 0);
                    for (int i = 0; i < count; i++)
                    {
                        float w = Mathf.Min(Rand(1.4f, 4.5f), faceWidth * 0.8f);
                        float ph = Mathf.Min(Rand(1f, 3.2f), (top - yLo) * 0.8f);
                        if (ph < 0.5f) continue;
                        float px = Rand(-faceWidth * 0.5f + w * 0.5f, faceWidth * 0.5f - w * 0.5f);
                        float py = Rand(yLo + ph * 0.5f, top - ph * 0.5f - 0.3f);
                        Vector3 p = faceCenter + right * px + Vector3.up * (py - c.y);
                        Decal(block, _rng.NextDouble() < 0.55 ? patchDarkDecal : patchLightDecal, p, n, new Vector2(w, ph), 0f, true);
                    }
                }

                // Damp band where the wall meets a floor.
                if (dampDecal != null && !float.IsNaN(dampY) && dampY > c.y - size.y * 0.5f - 0.1f)
                {
                    float h = Rand(1.2f, 2.4f);
                    Vector3 p = new Vector3(faceCenter.x, dampY + h * 0.5f - 0.05f, faceCenter.z);
                    Decal(block, dampDecal, p, n, new Vector2(faceWidth, h), Rand(0f, 1f));
                }
            }
        }

        void Decal(Transform parent, Material mat, Vector3 center, Vector3 normal, Vector2 size, float uOffset, bool fullUV = false)
        {
            var go = new GameObject("Decal_" + mat.name);
            go.transform.SetParent(parent, true);
            const float depth = 0.6f;
            // Centred on the surface, so the projection volume straddles it (robust to bevels and slight offsets).
            go.transform.SetPositionAndRotation(center, Quaternion.LookRotation(-normal, Vector3.up));
            Component dp = HdrpBridge.AddComponent(go, "DecalProjector");
            if (dp == null) { DestroyImmediate(go); return; }
            HdrpBridge.Set(dp, "material", mat);
            HdrpBridge.Set(dp, "size", new Vector3(size.x, size.y, depth));
            HdrpBridge.Set(dp, "pivot", Vector3.zero);
            HdrpBridge.Set(dp, "drawDistance", decalDrawDistance);
            HdrpBridge.Set(dp, "fadeScale", 0.85f);
            HdrpBridge.Set(dp, "startAngleFade", 60f);
            HdrpBridge.Set(dp, "endAngleFade", 80f);
            float u = fullUV ? 1f : Mathf.Clamp(size.x / 6f, 0.3f, 1f);
            HdrpBridge.Set(dp, "uvScale", new Vector2(u, flipDecalV ? -1f : 1f));
            HdrpBridge.Set(dp, "uvBias", new Vector2(uOffset, flipDecalV ? 1f : 0f));
            HdrpBridge.Set(dp, "fadeFactor", Rand(0.65f, 1f));
        }

        // ------------------------------------------------------------------ Gameplay markers

        protected Transform Marker(string name, Vector3 pos, float yaw)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            return go.transform;
        }

        protected void CheckpointAt(int order, Vector3 feet, float yaw, Vector3 size)
        {
            var t = Marker("Checkpoint_" + order, feet, yaw);
            var cp = t.gameObject.AddComponent<Checkpoint>();
            cp.order = order;
            cp.size = size;
            cp.spawnOffset = Vector3.up * 0.05f;
        }

        protected void Zone(string name, ZoneBox.Kind kind, Vector3 center, Vector3 size)
        {
            var t = Marker(name, center, 0f);
            var z = t.gameObject.AddComponent<ZoneBox>();
            z.kind = kind;
            z.size = size;
        }

        protected Light AddLight(string name, LightType type, Vector3 pos, Quaternion rot, Color color, float intensity, float range, float spot = 70f, bool shadows = false)
        {
            if (!buildLights) return null;
            return HdrpBridge.CreateLight(_group, name, type, pos, rot, color, intensity, range, spot, shadows);
        }

        protected GameObject EmissiveBox(string name, Vector3 center, Vector3 size, Material mat, Quaternion rot)
        {
            var mb = Batch(name, mat);
            mb.AddBevelBox(Matrix4x4.TRS(center, rot, Vector3.one), size, 0.02f);
            return null;
        }
    }
}
