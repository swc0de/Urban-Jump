using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace UrbanJump
{
    /// <summary>
    /// The street-level city around Level 1: a grid of asphalt roads with UK-style markings
    /// (dashed centre lines, double yellows, zebra crossings), raised paving-slab sidewalks
    /// with kerbs, drains and manholes, vintage cast-iron street lamps with exposed filament
    /// bulbs, and city blocks lined with full-size tower blocks built from the imported models.
    ///
    /// The course sits on its own superblock in the middle; roads run down either side of it
    /// and across behind the start. Plan (x across, z along the run; metres):
    ///
    ///   columns  W2 -190..-110 | W1 -96..-34 | course -20..28 | E1 42..104 | E2 118..190
    ///   rows     S2 -176..-106 | S1 -92..-30 | N1 -16..56 | N2 70..134 | N3 148..205
    ///   roads    14 m wide between them; the two cross streets at z 56..70 and 134..148
    ///            stop at the course superblock (T-junctions).
    /// </summary>
    public partial class LevelBuilder
    {
        static readonly Vector2[] AvenueX = { new Vector2(-204f, -190f), new Vector2(-110f, -96f), new Vector2(-34f, -20f), new Vector2(28f, 42f), new Vector2(104f, 118f), new Vector2(190f, 204f) };
        static readonly Vector2[] StreetZ = { new Vector2(-190f, -176f), new Vector2(-106f, -92f), new Vector2(-30f, -16f), new Vector2(56f, 70f), new Vector2(134f, 148f) };
        static readonly Vector2[] ColumnX = { new Vector2(-190f, -110f), new Vector2(-96f, -34f), new Vector2(-20f, 28f), new Vector2(42f, 104f), new Vector2(118f, 190f) };
        static readonly Vector2[] RowZ = { new Vector2(-176f, -106f), new Vector2(-92f, -30f), new Vector2(-16f, 56f), new Vector2(70f, 134f), new Vector2(148f, 205f) };
        const int CourseColumn = 2;
        const float GridXMin = -204f, GridXMax = 204f, GridZMin = -190f, GridZMax = 205f;
        const float Sidewalk = 4.5f;
        static readonly Color FilamentColor = new Color(1f, 0.6f, 0.3f);

        /// <summary>True if p is inside the street grid (plus a margin), where the real buildings stand.</summary>
        static bool InStreetGrid(Vector3 p, float margin) =>
            p.x > GridXMin - margin && p.x < GridXMax + margin && p.z > GridZMin - margin && p.z < GridZMax + margin;

        /// <summary>Distance across the ground from p to the course's footprint.</summary>
        static float DistanceToCourse(Vector3 p)
        {
            float dx = Mathf.Max(0f, Mathf.Max(-16f - p.x, p.x - 24f));
            float dz = Mathf.Max(0f, Mathf.Max(-12f - p.z, p.z - 212f));
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>True if p (on the ground) is on a block's raised paving rather than the road.</summary>
        static bool OnBlock(Vector3 p)
        {
            bool inCol = false, inRow = false;
            foreach (var c in ColumnX) inCol |= p.x > c.x && p.x < c.y;
            foreach (var r in RowZ) inRow |= p.z > r.x && p.z < r.y;
            bool courseBlock = p.x > ColumnX[CourseColumn].x && p.x < ColumnX[CourseColumn].y && p.z > RowZ[2].x && p.z < RowZ[4].y;
            return (inCol && inRow) || courseBlock;
        }

        // Street lamps waiting for a real light: only the ones nearest the course get one.
        readonly List<Vector3> _lampBulbs = new List<Vector3>();

        void BuildStreets()
        {
            Group("City");
            _lampBulbs.Clear();

            // ---- Blocks: raised paving with kerbs, then buildings.
            for (int c = 0; c < ColumnX.Length; c++)
            {
                if (c == CourseColumn)
                {
                    // One superblock under the whole course (no cross streets through it).
                    Block(new Rect(ColumnX[c].x, RowZ[2].x, ColumnX[c].y - ColumnX[c].x, RowZ[4].y - RowZ[2].x));
                    for (int r = 0; r < 2; r++) BlockWithBuildings(c, r);
                    continue;
                }
                for (int r = 0; r < RowZ.Length; r++) BlockWithBuildings(c, r);
            }

            // ---- Roads: markings, manholes, drains, lamps.
            foreach (var a in AvenueX) Road(true, (a.x + a.y) * 0.5f, a.y - a.x, GridZMin, GridZMax);
            foreach (var s in StreetZ)
            {
                bool tJunction = s.x > RowZ[2].x && s.y < RowZ[4].y;   // stops at the course superblock
                if (tJunction)
                {
                    Road(false, (s.x + s.y) * 0.5f, s.y - s.x, GridXMin, ColumnX[CourseColumn].x);
                    Road(false, (s.x + s.y) * 0.5f, s.y - s.x, ColumnX[CourseColumn].y, GridXMax);
                }
                else Road(false, (s.x + s.y) * 0.5f, s.y - s.x, GridXMin, GridXMax);
            }

            // Real lights for the lamps nearest the course; the rest are glowing bulbs only.
            _lampBulbs.Sort((a, b) => DistanceToCourse(a).CompareTo(DistanceToCourse(b)));
            for (int i = 0; i < Mathf.Min(maxStreetLights, _lampBulbs.Count); i++)
                AddLight("StreetLamp", LightType.Point, _lampBulbs[i] + Vector3.down * 0.15f, Quaternion.identity, FilamentColor, 4500f, 16f);
        }

        // ------------------------------------------------------------------ Blocks

        void BlockWithBuildings(int c, int r)
        {
            var rect = new Rect(ColumnX[c].x, RowZ[r].x, ColumnX[c].y - ColumnX[c].x, RowZ[r].y - RowZ[r].x);
            Block(rect);

            bool sideColumn = r >= 2;                                   // beside the course: frontage on the avenues
            // Blocks level with the night section stay lower, so they don't loom over its skyline.
            float maxHeight = r == 4 ? 52f : 999f;

            var inner = new Rect(rect.xMin + Sidewalk + 0.5f, rect.yMin + Sidewalk + 0.5f, rect.width - 2f * Sidewalk - 1f, rect.height - 2f * Sidewalk - 1f);
            if (c == CourseColumn && r == 1 && Dwellings(inner, float.NaN, 0f) > 0f)
            {
                // Behind the start: the low dwellings terrace fills the block.
                CourtyardPads(inner);
                return;
            }
            if (c == CourseColumn + 1 && r == 2)
            {
                // Opposite the course's first stretch: dwellings along the front, towers behind.
                float d = Dwellings(inner, inner.xMin, 1f);
                if (d > 0f)
                {
                    Strip(new Vector3(inner.xMax, 0f, inner.yMin), Vector3.forward, inner.height, Vector3.left, inner.width - d - 3f, maxHeight);
                    CourtyardPads(inner);
                    return;
                }
            }
            if (sideColumn)
            {
                // Strips along z; the front faces the course.
                bool west = c < CourseColumn;
                float maxDepth = inner.width * 0.5f - 1f;
                float frontX = west ? inner.xMax : inner.xMin;
                float backX = west ? inner.xMin : inner.xMax;
                Vector3 inwardFront = west ? Vector3.left : Vector3.right;
                Strip(new Vector3(frontX, 0f, inner.yMin), Vector3.forward, inner.height, inwardFront, maxDepth, maxHeight);
                Strip(new Vector3(backX, 0f, inner.yMin), Vector3.forward, inner.height, -inwardFront, maxDepth, maxHeight);
            }
            else
            {
                // South of the start: strips along x; the front faces north, toward the course.
                float maxDepth = inner.height * 0.5f - 1f;
                Strip(new Vector3(inner.xMin, 0f, inner.yMax), Vector3.right, inner.width, Vector3.back, maxDepth, maxHeight);
                Strip(new Vector3(inner.xMin, 0f, inner.yMin), Vector3.right, inner.width, Vector3.forward, maxDepth, maxHeight);
            }
            CourtyardPads(inner);
        }

        /// <summary>Raised paving (15 cm) over the whole block, with a granite-grey kerb around it.</summary>
        void Block(Rect r)
        {
            var slabs = Batch("Sidewalks", paving != null ? paving : concreteFloor);
            var kerb = Batch("Kerbs", concreteFloor != null ? concreteFloor : concreteDark);
            slabs.AddBox(Matrix4x4.Translate(new Vector3(r.center.x, 0.075f, r.center.y)), new Vector3(r.width - 0.5f, 0.15f, r.height - 0.5f));
            if (HaveSlabs)
            {
                // Real paving slabs with their own kerbs along the edges.
                SidewalkSlabs(r);
                return;
            }
            const float k = 0.25f, kh = 0.16f;
            kerb.AddBevelBox(Matrix4x4.Translate(new Vector3(r.center.x, kh * 0.5f, r.yMin + k * 0.5f)), new Vector3(r.width, kh, k), 0.02f);
            kerb.AddBevelBox(Matrix4x4.Translate(new Vector3(r.center.x, kh * 0.5f, r.yMax - k * 0.5f)), new Vector3(r.width, kh, k), 0.02f);
            kerb.AddBevelBox(Matrix4x4.Translate(new Vector3(r.xMin + k * 0.5f, kh * 0.5f, r.center.y)), new Vector3(k, kh, r.height - 2f * k), 0.02f);
            kerb.AddBevelBox(Matrix4x4.Translate(new Vector3(r.xMax - k * 0.5f, kh * 0.5f, r.center.y)), new Vector3(k, kh, r.height - 2f * k), 0.02f);
        }

        /// <summary>
        /// Lines one edge of a block with buildings: starting at <paramref name="start"/>, walking
        /// <paramref name="dir"/>, each building's facade on the edge and its depth going <paramref name="inward"/>.
        /// </summary>
        void Strip(Vector3 start, Vector3 dir, float length, Vector3 inward, float maxDepth, float maxHeight)
        {
            bool haveModels = buildingStyles != null && buildingStyles.Length > 0;
            var fits = new List<BuildingStyle>();
            float t = Rand(0f, 2f);
            for (int guard = 0; guard < 12; guard++)
            {
                float left = length - t;
                if (haveModels)
                {
                    fits.Clear();
                    foreach (var s in buildingStyles)
                        if (s != null && s.mesh != null && s.footprint.x <= left && s.footprint.y <= maxDepth && s.height <= maxHeight)
                            fits.Add(s);
                    if (fits.Count == 0) break;
                    // Longer buildings are likelier, so the street frontage fills up like a real block.
                    float total = 0f;
                    foreach (var f in fits) total += f.footprint.x;
                    float pick = Rand(0f, total);
                    var st = fits[fits.Count - 1];
                    foreach (var f in fits) { if (pick < f.footprint.x) { st = f; break; } pick -= f.footprint.x; }
                    float setback = Rand(0f, 2.5f);
                    Vector3 pos = start + dir * (t + st.footprint.x * 0.5f) + inward * (setback + st.footprint.y * 0.5f);
                    float yaw = Mathf.Atan2(-dir.z, dir.x) * Mathf.Rad2Deg + (_rng.NextDouble() < 0.5 ? 180f : 0f);
                    PlaceBuilding(st, pos, yaw);
                    t += st.footprint.x + Rand(4f, 9f);
                }
                else
                {
                    // No models imported: fall back to the procedural tower blocks.
                    float len = Mathf.Min(left, Rand(20f, 40f)), depth = Mathf.Min(maxDepth, Rand(14f, 22f));
                    if (len < 14f) break;
                    float h = Mathf.Min(maxHeight, Rand(30f, 75f));
                    Vector3 pos = start + dir * (t + len * 0.5f) + inward * (depth * 0.5f);
                    bool alongX = Mathf.Abs(dir.x) > 0.5f;
                    Tower(pos, alongX ? new Vector3(len, h, depth) : new Vector3(depth, h, len));
                    AddFootprint(pos, alongX ? new Vector2(len, depth) : new Vector2(depth, len), Quaternion.identity);
                    t += len + Rand(4f, 9f);
                }
            }
        }

        void PlaceBuilding(BuildingStyle s, Vector3 pos, float yaw)
        {
            var go = new GameObject(s.name);
            go.transform.SetParent(_group, false);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            go.isStatic = true;
            go.AddComponent<MeshFilter>().sharedMesh = s.mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = s.materials;
            // Far buildings can't shadow anything that matters (and their shadows vanish in the rain haze).
            if (DistanceToCourse(pos) > 110f) mr.shadowCastingMode = ShadowCastingMode.Off;
            AddFootprint(pos, s.footprint, go.transform.rotation);
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, s.height * 0.5f, 0f);
            col.size = new Vector3(s.footprint.x, s.height, s.footprint.y);
        }

        // ------------------------------------------------------------------ Roads

        /// <summary>
        /// Markings and furniture along one road. <paramref name="alongZ"/>: runs along z at x =
        /// <paramref name="centre"/>, else along x at z = centre. Nothing is placed inside junctions.
        /// </summary>
        void Road(bool alongZ, float centre, float width, float from, float to)
        {
            var white = Batch("RoadPaint", roadPaint != null ? roadPaint : concreteFloor);
            var yellow = Batch("RoadPaintYellow", roadPaintYellow != null ? roadPaintYellow : (roadPaint != null ? roadPaint : concreteFloor));
            var iron = Batch("StreetIron", lampIron != null ? lampIron : metalRust);
            Vector2[] crossing = alongZ ? StreetZ : AvenueX;

            Vector3 P(float along, float across, float y) => alongZ ? new Vector3(centre + across, y, along) : new Vector3(along, y, centre + across);
            Vector3 Size(float along, float across, float h) => alongZ ? new Vector3(across, h, along) : new Vector3(along, h, across);
            bool InJunction(float a, float pad)
            {
                foreach (var cr in crossing)
                    if (a > cr.x - pad && a < cr.y + pad) return true;
                return false;
            }

            const float paintH = 0.008f;
            float half = width * 0.5f;
            int parkSide = PlanParking();

            // Dashed centre line: 3 m dashes, 6 m gaps.
            for (float a = from + 2f; a < to - 3f; a += 9f)
                if (!InJunction(a, 2f) && !InJunction(a + 3f, 2f))
                    white.AddBox(Matrix4x4.Translate(P(a + 1.5f, 0f, paintH * 0.5f)), Size(3f, 0.12f, paintH));

            // Double yellow lines along both kerbs (no parking), broken at junctions.
            for (int side = -1; side <= 1; side += 2)
            {
                float a0 = float.NaN;
                int steps = Mathf.CeilToInt(to - from);
                for (int i = 0; i <= steps; i++)
                {
                    float a = Mathf.Min(to, from + i);
                    // Where cars park, the double yellows only guard the junctions.
                    bool open = i < steps && !InJunction(a, 0.5f) && (side != parkSide || InJunction(a, 12f));
                    if (open && float.IsNaN(a0)) a0 = a;
                    if (!open && !float.IsNaN(a0))
                    {
                        if (a - a0 > 2f && OnBlock(P((a0 + a) * 0.5f, side * (half + 1f), 0f)))
                            foreach (float off in new[] { 0.35f, 0.55f })
                                yellow.AddBox(Matrix4x4.Translate(P((a0 + a) * 0.5f, side * (half - off), paintH * 0.5f)), Size(a - a0, 0.08f, paintH));
                        a0 = float.NaN;
                    }
                }
            }

            // Zebra crossings just outside each junction, with a give-way line on the approach side.
            foreach (var cr in crossing)
            {
                foreach (float edge in new[] { cr.x - 1.5f, cr.y + 1.5f })
                {
                    if (edge < from + 2f || edge > to - 2f) continue;
                    float dirOut = edge < cr.x ? -1f : 1f;
                    float mid = edge + dirOut * 1.5f;   // 3 m deep crossing
                    for (float x = -half + 1.2f; x < half - 0.8f; x += 1.0f)
                        white.AddBox(Matrix4x4.Translate(P(mid, x, paintH * 0.5f)), Size(3f, 0.5f, paintH));
                    // Stop line across the inbound lane.
                    white.AddBox(Matrix4x4.Translate(P(edge + dirOut * 4f, dirOut * half * 0.5f, paintH * 0.5f)), Size(0.3f, half - 0.4f, paintH));
                }
            }

            // Manholes down the middle, gully drains along the kerbs.
            for (float a = from + 18f; a < to - 4f; a += Rand(30f, 50f))
                if (!InJunction(a, 4f))
                    iron.AddCylinder(Matrix4x4.Translate(P(a, Rand(-2.5f, 2.5f), 0f)), 0.34f, 0.33f, 0.012f, 16, true);
            for (int side = -1; side <= 1; side += 2)
                for (float a = from + Rand(6f, 20f); a < to - 2f; a += Rand(24f, 34f))
                    if (!InJunction(a, 3f))
                        iron.AddBox(Matrix4x4.Translate(P(a, side * (half - 0.35f), 0.006f)), Size(0.75f, 0.4f, 0.012f));

            // Street lamps on both sidewalks, staggered, facing the road.
            for (int side = -1; side <= 1; side += 2)
            {
                for (float a = from + (side < 0 ? 8f : 20f); a < to - 4f; a += 25f)
                {
                    if (InJunction(a, 5f)) continue;
                    Vector3 basePos = P(a, side * (half + 0.7f), 0.15f);
                    if (!OnBlock(basePos)) continue;   // the outer side of the edge roads has no sidewalk
                    StreetLamp(basePos, P(a, 0f, 0.15f) - basePos);
                }
            }

            int poleSide = RoadProps(alongZ, centre, width, from, to, crossing);
            StreetLife(alongZ, centre, width, from, to, crossing, parkSide, poleSide);
        }

        /// <summary>
        /// Victorian-style cast-iron lamp post: a stepped plinth, tapering shaft with collars, and a
        /// shepherd's-crook arm over the road holding a small shade and one big exposed filament bulb.
        /// </summary>
        void StreetLamp(Vector3 basePos, Vector3 toRoad)
        {
            var iron = Batch("StreetIron", lampIron != null ? lampIron : metalRust);
            var bulb = Batch("FilamentBulbs", filamentBulb != null ? filamentBulb : sodiumLamp);
            toRoad.y = 0f;
            Quaternion rot = Quaternion.LookRotation(toRoad.normalized);
            Matrix4x4 At(float y, float z = 0f) => Matrix4x4.TRS(basePos + rot * new Vector3(0f, y, z), rot, Vector3.one);

            const float postH = 4.4f, crook = 0.45f;
            iron.AddCylinder(At(0f), 0.2f, 0.17f, 0.45f, 10, true);          // plinth
            iron.AddCylinder(At(0.45f), 0.15f, 0.1f, 0.18f, 10, true);       // swept collar
            iron.AddCylinder(At(0.63f), 0.085f, 0.06f, postH - 0.63f, 8, false);
            iron.AddCylinder(At(1.9f), 0.1f, 0.1f, 0.06f, 8, true);           // collars
            iron.AddCylinder(At(postH - 0.3f), 0.085f, 0.085f, 0.06f, 8, true);
            iron.AddCylinder(At(postH), 0.05f, 0.02f, 0.25f, 6, true);        // finial

            // Shepherd's crook: up and over toward the road, ending pointing down.
            var arm = new List<Vector3>();
            for (int i = 0; i <= 8; i++)
            {
                float th = i / 8f * Mathf.PI;
                arm.Add(basePos + rot * new Vector3(0f, postH - 0.2f + Mathf.Sin(th) * crook, crook - Mathf.Cos(th) * crook));
            }
            iron.AddPipe(arm, 0.035f, 6);

            // Shade, socket and a big squirrel-cage filament bulb hanging under it.
            float z = crook * 2f;
            float shadeY = postH - 0.2f - 0.22f;
            iron.AddCylinder(At(shadeY, z), 0.22f, 0.05f, 0.2f, 12, true);
            iron.AddCylinder(At(shadeY - 0.08f, z), 0.035f, 0.035f, 0.08f, 8, true);
            float b = shadeY - 0.08f;   // bulb top (neck)
            bulb.AddCylinder(At(b - 0.26f, z), 0.025f, 0.07f, 0.06f, 12, true);
            bulb.AddCylinder(At(b - 0.2f, z), 0.07f, 0.085f, 0.07f, 12, false);
            bulb.AddCylinder(At(b - 0.13f, z), 0.085f, 0.035f, 0.1f, 12, false);
            bulb.AddCylinder(At(b - 0.03f, z), 0.035f, 0.03f, 0.03f, 12, true);

            _lampBulbs.Add(basePos + rot * new Vector3(0f, b - 0.15f, z));
        }
    }
}
