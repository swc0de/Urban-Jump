using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace UrbanJump
{
    /// <summary>
    /// Street life from the imported models: cars parked along one kerb of most roads (in UK
    /// fashion, on the left of their direction of travel, with the double yellow lines only near
    /// junctions on that side), traffic lights at every junction approach (lit red or green,
    /// consistently per junction), oak trees along the sidewalks and in courtyards (two levels of
    /// detail), dumpsters, and people standing about: alone, in small groups, and waiting at the
    /// zebra crossings.
    ///
    /// All of it uses its own random stream, so nothing placed before it moves.
    /// </summary>
    public partial class LevelBuilder
    {
        System.Random _streetRng = new System.Random(2);
        int _treeCount;

        struct Roadworks { public bool alongZ; public float centre, a0, a1; public int side; }
        readonly List<Roadworks> _roadworks = new List<Roadworks>();

        float SRand(float a, float b) => a + (float)_streetRng.NextDouble() * (b - a);
        bool SChance(float p) => _streetRng.NextDouble() < p;

        static readonly string[] CarNames = { "Car_Compact", "Car_Coupe", "Car_Hatchback", "Car_Offroad", "Car_Pickup", "Car_SUV", "Car_Sedan", "Car_Wagon", "Car_minivan", "Car_Sedan", "Car_Hatchback", "Car_Compact", "Car_Sport" };
        static readonly string[] PersonNames = { "Person_1", "Person_2", "Person_3", "Person_4", "Person_5", "Person_6" };

        PropModel SPick(string[] names)
        {
            for (int guard = 0; guard < 8; guard++)
            {
                var p = Prop(names[_streetRng.Next(names.Length)]);
                if (p != null) return p;
            }
            return null;
        }

        void ResetStreet()
        {
            _streetRng = new System.Random(seed * 104729 + 7);
            _roadworks.Clear();
            _treeCount = 0;
        }

        /// <summary>Which kerb of a road has parked cars: -1, +1, or 0 for none.</summary>
        int PlanParking() => !HaveProp("Car_Sedan") || SChance(0.2f) ? 0 : (SChance(0.5f) ? 1 : -1);

        static Vector3 LeftOf(Vector3 travel) => -Vector3.Cross(Vector3.up, travel);

        float DistanceToFootprints(Vector3 p)
        {
            float best = float.MaxValue;
            foreach (var f in _footprints)
            {
                float dx = Mathf.Max(0f, Mathf.Max(f.xMin - p.x, p.x - f.xMax));
                float dz = Mathf.Max(0f, Mathf.Max(f.yMin - p.z, p.z - f.yMax));
                best = Mathf.Min(best, Mathf.Sqrt(dx * dx + dz * dz));
            }
            return best;
        }

        // ------------------------------------------------------------------ Placement helpers

        /// <summary>A person, standing still, facing <paramref name="facing"/>.</summary>
        void PlacePerson(Vector3 feet, Vector3 facing)
        {
            var p = SPick(PersonNames);
            if (p == null) return;
            facing.y = 0f;
            if (facing.sqrMagnitude < 1e-4f) facing = Vector3.forward;
            float s = SRand(0.93f, 1.07f);
            PlaceProp(p, feet, Quaternion.LookRotation(facing.normalized), new Vector3(s, s, s), "People", DistanceToCourse(feet) < 90f);
        }

        /// <summary>An oak with two levels of detail (separate object, so Unity can switch them).</summary>
        bool PlaceTree(Vector3 basePos, float scale, bool allowWide)
        {
            string[] kinds = allowWide ? new[] { "Oak_A", "Oak_B", "Oak_C" } : new[] { "Oak_A", "Oak_B" };
            var lod0 = SPick(kinds);
            if (lod0 == null) return false;
            var lod1 = Prop(lod0.name + "_LOD1");
            float crown = Mathf.Max(lod0.bounds.size.x, lod0.bounds.size.z) * 0.5f * scale;
            // Crowns stay clear of building walls and of the course's own blocks.
            if (DistanceToFootprints(basePos) < crown * 0.85f || DistanceToCourse(basePos) < crown * 0.9f) return false;

            var go = new GameObject("Tree_" + lod0.name);
            go.transform.SetParent(_group, false);
            go.transform.SetPositionAndRotation(basePos, Quaternion.Euler(SRand(-2f, 2f), SRand(0f, 360f), SRand(-2f, 2f)));
            go.transform.localScale = Vector3.one * scale;
            go.isStatic = true;
            bool shadows = DistanceToCourse(basePos) < 70f;

            Renderer Part(PropModel p, string name)
            {
                var c = new GameObject(name);
                c.transform.SetParent(go.transform, false);
                c.isStatic = true;
                c.AddComponent<MeshFilter>().sharedMesh = p.mesh;
                var mr = c.AddComponent<MeshRenderer>();
                mr.sharedMaterials = p.materials;
                mr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                return mr;
            }
            var r0 = Part(lod0, "LOD0");
            var lods = new List<LOD> { new LOD(lod1 != null ? 0.22f : 0.03f, new[] { r0 }) };
            if (lod1 != null) lods.Add(new LOD(0.025f, new[] { Part(lod1, "LOD1") }));
            var group = go.AddComponent<LODGroup>();
            group.SetLODs(lods.ToArray());
            group.RecalculateBounds();
            _treeCount++;
            return true;
        }

        /// <summary>Trees, a dumpster and a few people in a block's open courtyard.</summary>
        void CourtyardLife(Rect inner)
        {
            float d = DistanceToCourse(new Vector3(inner.center.x, 0f, inner.center.y));
            int trees = d < 90f ? 3 : d < 170f ? 2 : 1;
            for (int i = 0, guard = 0; i < trees && guard < 14 && _treeCount < maxTrees; guard++)
            {
                var p = new Vector3(SRand(inner.xMin + 4f, inner.xMax - 4f), PavingTop, SRand(inner.yMin + 4f, inner.yMax - 4f));
                if (PlaceTree(p, SRand(0.85f, 1.15f), true)) i++;
            }

            var bin = Prop("Dumpster");
            if (bin != null && SChance(0.6f))
                for (int guard = 0; guard < 10; guard++)
                {
                    var p = new Vector3(SRand(inner.xMin + 1.5f, inner.xMax - 1.5f), PavingTop, SRand(inner.yMin + 1.5f, inner.yMax - 1.5f));
                    float df = DistanceToFootprints(p);
                    if (df < 0.9f || df > 2.2f) continue;            // against a wall, like a real bin store
                    PlaceProp(bin, p, Quaternion.Euler(0f, SRand(0f, 4f) + 90f * _streetRng.Next(4), 0f), Vector3.one, "Street", d < 90f);
                    break;
                }

            if (d < 140f && HaveProp("Person_1"))
                for (int i = 0, n = d < 70f ? 3 : 1, guard = 0; i < n && guard < 12; guard++)
                {
                    var p = new Vector3(SRand(inner.xMin + 1f, inner.xMax - 1f), PavingTop, SRand(inner.yMin + 1f, inner.yMax - 1f));
                    if (DistanceToFootprints(p) < 1.2f) continue;
                    PlacePerson(p, Quaternion.Euler(0f, SRand(0f, 360f), 0f) * Vector3.forward);
                    i++;
                }
        }

        // ------------------------------------------------------------------ Along a road

        /// <summary>
        /// Parked cars, traffic lights, sidewalk trees, dumpsters and people along one road.
        /// <paramref name="parkSide"/>: the kerb with parked cars (0 = none); <paramref name="poleSide"/>:
        /// the sidewalk with utility poles (trees go on the other one, clear of the wires).
        /// </summary>
        void StreetLife(bool alongZ, float centre, float width, float from, float to, Vector2[] crossing, int parkSide, int poleSide)
        {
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

            // What already stands on each sidewalk (along-road positions): lamps, poles, then what we add.
            var taken = new[] { new List<Vector2>(), new List<Vector2>() };   // [side<0 ? 0 : 1] : (along, half-length)
            int Si(int side) => side < 0 ? 0 : 1;
            bool Free(int side, float a, float r)
            {
                foreach (var t in taken[Si(side)]) if (Mathf.Abs(t.x - a) < t.y + r) return false;
                return true;
            }
            for (int side = -1; side <= 1; side += 2)
                for (float a = from + (side < 0 ? 8f : 20f); a < to - 4f; a += 25f) taken[Si(side)].Add(new Vector2(a, 1.2f));

            // ---- Traffic lights at each approach: on the driver's left, at the stop line, facing them.
            var signal = Prop("TrafficLight");
            if (signal != null)
                foreach (var cr in crossing)
                {
                    float jx = alongZ ? centre : (cr.x + cr.y) * 0.5f, jz = alongZ ? (cr.x + cr.y) * 0.5f : centre;
                    bool zGreen = ((Mathf.RoundToInt(jx) * 31 + Mathf.RoundToInt(jz)) & 2) == 0;
                    bool green = alongZ == zGreen;
                    foreach (float edge in new[] { cr.x - 1.5f, cr.y + 1.5f })
                    {
                        if (edge < from + 2f || edge > to - 2f) continue;
                        float dirOut = edge < cr.x ? -1f : 1f;
                        Vector3 travel = dir * -dirOut;                      // heading into the junction
                        int side = Vector3.Dot(acrossDir, LeftOf(travel)) > 0f ? 1 : -1;
                        float a = edge + dirOut * 3.4f;
                        Vector3 pos = P(a, side * (half + 0.55f), PavingTop);
                        if (!OnBlock(pos)) continue;
                        var rot = Quaternion.LookRotation(-travel) * Quaternion.Euler(0f, SRand(-2f, 2f), 0f);
                        PlaceProp(signal, pos, rot, Vector3.one, "Street", DistanceToCourse(pos) < 110f);
                        taken[Si(side)].Add(new Vector2(a, 0.8f));
                        if (signal.anchors != null && signal.anchors.Length >= 3)
                        {
                            // The lit lens: red (top) or green (bottom); 1 in 6 shows amber.
                            bool amber = SChance(0.16f);
                            Material m = amber ? signalAmber : green ? signalGreen : signalRed;
                            Vector3 an = signal.anchors[amber ? 1 : green ? 2 : 0];
                            if (m != null)
                                Batch("Signals", m).AddCylinder(Matrix4x4.TRS(pos + rot * an, rot * Quaternion.Euler(90f, 0f, 0f), Vector3.one), 0.062f, 0.062f, 0.012f, 12, true);
                        }
                    }
                }

            // ---- Poles (placed by RoadProps; mark roughly where they are so people don't stand in them).
            // (They're every ~30 m; keep the first metre either side of each clear by spacing checks below.)

            // ---- Stretches between junctions.
            var stops = new List<float> { from };
            foreach (var cr in crossing) { stops.Add(cr.x); stops.Add(cr.y); }
            stops.Add(to);
            stops.Sort();
            for (int k = 0; k + 1 < stops.Count; k++)
            {
                float s0 = Mathf.Max(from, stops[k]), s1 = Mathf.Min(to, stops[k + 1]);
                if (InJunction((s0 + s1) * 0.5f, 0f) || s1 - s0 < 10f) continue;
                float near = DistanceToCourse(P((s0 + s1) * 0.5f, 0f, 0f));

                // Parked cars, nose to tail, leaving the 12 m by each junction clear.
                if (parkSide != 0)
                {
                    float fill = near < 80f ? 0.75f : near < 160f ? 0.45f : 0.2f;
                    Vector3 facing = Vector3.Dot(acrossDir * parkSide, LeftOf(dir)) > 0f ? dir : -dir;
                    float t = s0 + 12f + SRand(0f, 3f);
                    while (t < s1 - 12f)
                    {
                        var car = SPick(CarNames);
                        if (car == null) break;
                        float len = car.bounds.size.z, w = car.bounds.size.x;
                        if (t + len > s1 - 12f) break;
                        float mid = t + len * 0.5f;
                        bool blocked = false;
                        foreach (var rw in _roadworks)
                            if (rw.alongZ == alongZ && Mathf.Abs(rw.centre - centre) < 1f && rw.side == parkSide && mid > rw.a0 - len && mid < rw.a1 + len) blocked = true;
                        if (!blocked && SChance(fill))
                        {
                            Vector3 pos = P(mid, parkSide * (half - 0.28f - w * 0.5f - SRand(0f, 0.15f)), 0f);
                            var rot = Quaternion.LookRotation(facing) * Quaternion.Euler(0f, SRand(-1.5f, 1.5f), 0f);
                            PlaceProp(car, pos, rot, Vector3.one, "Cars", DistanceToCourse(pos) < 110f);
                            t += len + SRand(0.7f, 2.2f);
                        }
                        else t += SRand(4f, 7f);
                    }
                }

                // Sidewalk trees, on the side without the overhead wires, clear of the lamps.
                if (poleSide != 0 && near < 190f)
                {
                    int side = -poleSide;
                    for (float a = s0 + SRand(9f, 16f); a < s1 - 9f && _treeCount < maxTrees; a += SRand(15f, 24f))
                    {
                        if (!Free(side, a, 4.2f)) continue;
                        Vector3 pos = P(a, side * (half + 1.3f), PavingTop);
                        if (!OnBlock(pos)) continue;
                        if (PlaceTree(pos, SRand(0.62f, 0.78f), false)) taken[Si(side)].Add(new Vector2(a, 1f));
                    }
                }

                // Dumpsters against the back of the sidewalk.
                var bin = Prop("Dumpster");
                if (bin != null)
                    for (float a = s0 + SRand(10f, 30f); a < s1 - 8f; a += SRand(35f, 70f))
                    {
                        int side = SChance(0.5f) ? 1 : -1;
                        if (!SChance(0.45f) || !Free(side, a, 1.5f)) continue;
                        Vector3 pos = P(a, side * (half + 4.5f - bin.bounds.size.z * 0.5f - 0.15f), PavingTop);
                        if (!OnBlock(pos) || DistanceToFootprints(pos) < 0.2f || DistanceToCourse(pos) < 1f) continue;
                        var rot = XTo(dir) * Quaternion.Euler(0f, SRand(-4f, 4f) + (SChance(0.5f) ? 180f : 0f), 0f);
                        PlaceProp(bin, pos, rot, Vector3.one, "Street", near < 110f);
                        taken[Si(side)].Add(new Vector2(a, 1.1f));
                    }

                // People standing about, alone or in twos and threes.
                if (HaveProp("Person_1") && near < 170f)
                {
                    float chance = near < 60f ? 0.6f : near < 120f ? 0.35f : 0.15f;
                    for (float a = s0 + SRand(2f, 8f); a < s1 - 2f; a += SRand(6f, 14f))
                    {
                        if (!SChance(chance)) continue;
                        int side = SChance(0.5f) ? 1 : -1;
                        float across = SRand(0.9f, 3.6f);
                        if (side == poleSide && Mathf.Abs(across - 2.6f) < 1.2f) across = across < 2.6f ? 1.0f : 3.8f;
                        if (!Free(side, a, 1.3f)) continue;
                        Vector3 c = P(a, side * (half + across), PavingTop);
                        if (!OnBlock(c) || DistanceToFootprints(c) < 0.8f || DistanceToCourse(c) < 0.8f) continue;
                        if (SChance(0.3f))
                        {
                            int n = SChance(0.6f) ? 2 : 3;
                            float r = n == 2 ? 0.45f : 0.55f, start = SRand(0f, 360f);
                            for (int i = 0; i < n; i++)
                            {
                                Vector3 off = Quaternion.Euler(0f, start + i * 360f / n + SRand(-15f, 15f), 0f) * Vector3.forward * r;
                                PlacePerson(c + off, -off);
                            }
                        }
                        else
                        {
                            Vector3 look = SChance(0.3f) ? -acrossDir * side : (SChance(0.5f) ? dir : -dir);
                            PlacePerson(c, Quaternion.Euler(0f, SRand(-35f, 35f), 0f) * look);
                        }
                        taken[Si(side)].Add(new Vector2(a, 1f));
                    }
                }
            }

            // ---- People waiting at the zebra crossings, at the kerb, facing the road.
            if (HaveProp("Person_1"))
                foreach (var cr in crossing)
                    foreach (float edge in new[] { cr.x - 1.5f, cr.y + 1.5f })
                    {
                        if (edge < from + 2f || edge > to - 2f) continue;
                        float dirOut = edge < cr.x ? -1f : 1f;
                        float mid = edge + dirOut * 1.5f;
                        if (DistanceToCourse(P(mid, 0f, 0f)) > 150f || !SChance(0.55f)) continue;
                        int side = SChance(0.5f) ? 1 : -1;
                        int n = 1 + _streetRng.Next(3);
                        for (int i = 0; i < n; i++)
                        {
                            Vector3 pos = P(mid + SRand(-1.2f, 1.2f), side * (half + SRand(0.45f, 1.4f)), PavingTop);
                            if (!OnBlock(pos)) continue;
                            PlacePerson(pos, Quaternion.Euler(0f, SRand(-20f, 20f), 0f) * (-acrossDir * side));
                        }
                    }
        }
    }
}
