using System.Collections.Generic;
using UnityEngine;

namespace UrbanJump
{
    /// <summary>
    /// Level 1 layout. The run heads +Z toward the low sun.
    ///
    ///   z  -12 .. 28   1. Storm-lit rooftop plaza (start): vault wall, slide beam, gap to the step block
    ///   z   32 .. 83   2. Ledge corridor: narrow ledge along a 62 m wall, beaks overhead, forced wall-run
    ///   z   82 .. 146  3. Balcony, sodium-lit arched grille gate, drop to the courtyard, three mantle tiers
    ///   z  146 .. 212  4. Transition tunnel (sloped middle section rewards sliding); the storm blends to night
    ///   z  212 .. 322  5. Night void: tilted pillars over the fog sea, forced wall-run, the giant fan
    ///   z  328 .. 340  6. Finish monolith under a single cold floodlight
    ///
    /// Shortcuts:
    ///   S1 Courtyard chain: from the balcony, wall-run the right fin, jump to the left fin, land on tier 3
    ///      (skips the drop and two mantles).
    ///   S2 Tunnel slide-jump: slide the whole slope and slide-jump off the short exit balcony to skip pillars.
    ///   S3 Fan launch: from the pillar in front of the fan, ride the airflow up to the high slab on the
    ///      left and run it to the final jump (skips five pillars).
    /// </summary>
    public partial class LevelBuilder
    {
        static readonly Color SodiumColor = new Color(1f, 0.58f, 0.24f);
        static readonly Color FloodColor = new Color(0.92f, 0.95f, 1f);
        static readonly Color TunnelWarm = new Color(1f, 0.75f, 0.5f);
        static readonly Color TunnelCold = new Color(0.88f, 0.92f, 0.97f);

        void BuildLevel1()
        {
            BuildZone1Plaza();
            BuildZone2Corridor();
            BuildZone3Courtyard();
            BuildZone4Tunnel();
            BuildZone5Void();
            BuildZone6Finish();
            BuildBackdrop();
            BuildGameplayMarkers();
        }

        // ================================================================== 1. Plaza

        void BuildZone1Plaza()
        {
            Group("Z1_Plaza");
            Marker("SpawnPoint", new Vector3(0f, 30f, -8f), 0f);

            BoxMM("PlazaBuilding", new Vector3(-14f, 0f, -12f), new Vector3(14f, 30f, 28f), Surf.Floor, null, true, 0f);

            // Teaches: vault (waist-high wall), slide (beam spanning the deck), gap jump + step up at the end.
            BoxMM("VaultWall", new Vector3(-6f, 30f, 2f), new Vector3(6f, 31f, 2.4f), Surf.Floor, null, false);
            // 1.3 m clearance: a crouched/sliding capsule (1.0 m) passes easily, standing (1.8 m) can't.
            BoxMM("SlideBeam", new Vector3(-13.2f, 31.3f, 11.4f), new Vector3(13.2f, 32.05f, 12.6f), Surf.Solid, concreteDark, false);
            BoxMM("SlideBeamPierL", new Vector3(-14f, 30f, 11.4f), new Vector3(-13.2f, 32.05f, 12.6f), Surf.Solid, null, false);
            BoxMM("SlideBeamPierR", new Vector3(13.2f, 30f, 11.4f), new Vector3(14f, 32.05f, 12.6f), Surf.Solid, null, false);

            // Rooftop clutter: plant boxes and vents (collide, no parkour).
            BoxMM("Vent_A", new Vector3(8f, 30f, -7f), new Vector3(11.5f, 31.4f, -4f), Surf.Solid, concreteDark, false);
            BoxMM("Vent_B", new Vector3(-11.5f, 30f, 4f), new Vector3(-8.5f, 31.8f, 7.5f), Surf.Solid, concreteDark, false);
            BoxMM("Plinth", new Vector3(7f, 30f, 18f), new Vector3(12f, 30.6f, 24f), Surf.Floor, null, false);

            Railing(new Vector3(-13.9f, 30f, -12f), new Vector3(-13.9f, 30f, 28f));
            Railing(new Vector3(13.9f, 30f, -12f), new Vector3(13.9f, 30f, 28f));
            Railing(new Vector3(-14f, 30f, -11.9f), new Vector3(14f, 30f, -11.9f));

            // Sodium lamp post near the start.
            var post = Batch("Poles", metalRust);
            post.AddCylinder(Matrix4x4.Translate(new Vector3(-10f, 30f, 20f)), 0.12f, 0.1f, 6.5f, 6, true);
            post.AddBox(Matrix4x4.Translate(new Vector3(-9.4f, 36.4f, 20f)), new Vector3(1.4f, 0.1f, 0.1f));
            EmissiveBox("SodiumLamps", new Vector3(-8.8f, 36.25f, 20f), new Vector3(0.5f, 0.16f, 0.3f), sodiumLamp, Quaternion.identity);
            AddLight("PlazaLamp", LightType.Point, new Vector3(-8.8f, 36.0f, 20f), Quaternion.identity, SodiumColor, 9000f, 18f);

            // Utility poles along the left edge with sagging cables reaching to the corridor wall.
            var p0 = UtilityPole(new Vector3(-12.6f, 30f, -6f), 8.5f, 90f);
            var p1 = UtilityPole(new Vector3(-12.6f, 30f, 9f), 8.5f, 90f);
            var p2 = UtilityPole(new Vector3(-12.6f, 30f, 24f), 8.5f, 90f);
            Cable(p0[0], p1[0], 0.9f); Cable(p0[1], p1[1], 1.0f);
            Cable(p1[0], p2[0], 0.9f); Cable(p1[1], p2[1], 1.1f);
            Cable(p2[0], new Vector3(3.9f, 41f, 38f), 1.8f);
            Cable(p2[1], new Vector3(3.9f, 40.3f, 44f), 2.2f);

            // Step block across the first gap (+1 m), leading to the ledge.
            BoxMM("StepBlock", new Vector3(-2f, 0f, 32f), new Vector3(6f, 31f, 40f), Surf.Floor, null, true, 0f);
        }

        // ================================================================== 2. Ledge corridor

        void BuildZone2Corridor()
        {
            Group("Z2_Corridor");

            // Towering wall on the right. Its west face (x = 4) is the wall-run surface.
            BoxMM("CorridorWall", new Vector3(4f, 0f, 34f), new Vector3(9f, 62f, 83f), Surf.Wall, null, true, 0f);

            // Narrow cantilevered ledge (2.2 m wide) with corbels underneath.
            BoxMM("Ledge", new Vector3(1.8f, 31.2f, 40f), new Vector3(4f, 32f, 72f), Surf.Floor, concreteFloor, false);
            for (float z = 41f; z < 72f; z += 5.2f)
                BoxMM("Corbel", new Vector3(2.7f, 29.4f, z), new Vector3(4f, 31.2f, z + 0.9f), Surf.Deco, concreteDark, false);

            // Cantilevered overhang above the step block, and curved beaks along the wall.
            BoxMM("Overhang", new Vector3(-1.5f, 37.5f, 33.5f), new Vector3(4f, 39.2f, 40.5f), Surf.Deco, concreteDark, false);
            foreach (float z in new[] { 48f, 59f, 70f })
                Beak(new Vector3(4f, 40f, z), Vector3.left, 3.2f, 1.3f);
            Beak(new Vector3(4f, 47f, 79f), Vector3.left, 4f, 1.6f, 6, 1.6f, 12f);

            // Grid of small recessed windows high on the wall (well above wall-run height).
            WindowGrid(new Vector3(4f, 52f, 58.5f), Vector3.left, 44f, 14f, 16, 5, 1.0f);
            WindowGrid(new Vector3(9f, 50f, 58.5f), Vector3.right, 44f, 18f, 14, 6, 1.0f);

            // Landing balcony after the forced wall-run (gap z 72 .. 82), with a pier down to the street.
            BoxMM("Balcony", new Vector3(-0.5f, 31.7f, 82f), new Vector3(7f, 32.5f, 94f), Surf.Floor, concreteFloor, false); // runs right up to the gate
            BoxMM("BalconyPier", new Vector3(0.5f, 0f, 84f), new Vector3(6f, 31.7f, 93f), Surf.Solid, null, true, 0f);
            Railing(new Vector3(-0.4f, 32.5f, 82.5f), new Vector3(-0.4f, 32.5f, 93.5f));
        }

        // ================================================================== 3. Gateway courtyard

        void BuildZone3Courtyard()
        {
            Group("Z3_Courtyard");
            const float floorY = 26f;

            BoxMM("CourtyardFloor", new Vector3(-14f, 0f, 96.5f), new Vector3(22f, floorY, 146f), Surf.Floor, concreteFloor, false);

            // ---- Gate wall with a 9 m arched opening (x -1 .. 8), rectangular to y 36, semicircular head to 40.5.
            BoxMM("GateWallL", new Vector3(-14f, 0f, 94f), new Vector3(-1f, 44f, 96.5f), Surf.Wall, null, true, floorY);
            BoxMM("GateWallR", new Vector3(8f, 0f, 94f), new Vector3(22f, 44f, 96.5f), Surf.Wall, null, true, floorY);
            BoxMM("GateLintel", new Vector3(-1f, 40.5f, 94f), new Vector3(8f, 44f, 96.5f), Surf.Solid, null, false);
            BoxMM("GateSill", new Vector3(-1f, 0f, 94f), new Vector3(8f, floorY, 96.5f), Surf.Solid, null, false);
            Batch("Arch", concreteDark).AddRing(Matrix4x4.Translate(new Vector3(3.5f, 36f, 95.25f)), 4.5f, 6.6f, 2.5f, 0f, 180f, 24);
            Beak(new Vector3(-6f, 44f, 94f), Vector3.back, 5f, 1.8f, 4, 1.8f, 18f);
            Beak(new Vector3(15f, 44f, 94f), Vector3.back, 5f, 1.8f, 4, 1.8f, 18f);

            // Metal grille in the arch head + transom bar + an open grille leaf against the inner wall.
            var grille = Batch("Grille", metalRust);
            Vector3 archC = new Vector3(3.5f, 36f, 95.25f);
            grille.AddBox(Matrix4x4.Translate(archC), new Vector3(9.2f, 0.16f, 0.16f));
            for (float dx = -4.2f; dx <= 4.21f; dx += 0.35f)
            {
                float h = Mathf.Sqrt(Mathf.Max(0f, 4.5f * 4.5f - dx * dx));
                grille.AddBox(Matrix4x4.Translate(archC + new Vector3(dx, h * 0.5f, 0f)), new Vector3(0.05f, h, 0.05f));
            }
            for (int i = 1; i <= 2; i++)
            {
                float y = i * 1.5f;
                float w = 2f * Mathf.Sqrt(4.5f * 4.5f - y * y);
                grille.AddBox(Matrix4x4.Translate(archC + new Vector3(0f, y, 0f)), new Vector3(w, 0.06f, 0.06f));
            }
            Collider("TransomCollider", archC, new Vector3(9f, 0.2f, 0.3f), Quaternion.identity);
            Vector3 leaf = new Vector3(-3.4f, floorY, 96.75f);
            for (float x = -2.2f; x <= 2.21f; x += 0.3f)
                grille.AddBox(Matrix4x4.Translate(leaf + new Vector3(x, 4.25f, 0f)), new Vector3(0.05f, 8.5f, 0.05f));
            for (float y = 0.2f; y <= 8.5f; y += 2.1f)
                grille.AddBox(Matrix4x4.Translate(leaf + new Vector3(0f, y, 0f)), new Vector3(4.6f, 0.08f, 0.08f));

            // Warm sodium lamps over the arch, both sides.
            EmissiveBox("SodiumLamps", new Vector3(3.5f, 41.7f, 93.55f), new Vector3(0.9f, 0.35f, 0.5f), sodiumLamp, Quaternion.identity);
            EmissiveBox("SodiumLamps", new Vector3(3.5f, 41.7f, 96.95f), new Vector3(0.9f, 0.35f, 0.5f), sodiumLamp, Quaternion.identity);
            AddLight("GateSodium_Front", LightType.Spot, new Vector3(3.5f, 41.3f, 93.1f), Quaternion.LookRotation(new Vector3(0f, -1f, -0.45f)), SodiumColor, 22000f, 40f, 115f, true);
            AddLight("GateSodium_Back", LightType.Point, new Vector3(3.5f, 41.2f, 97.4f), Quaternion.identity, SodiumColor, 12000f, 28f);

            // ---- Courtyard side walls (wall-runnable).
            BoxMM("CourtWallL", new Vector3(-16f, 0f, 96.5f), new Vector3(-14f, 40f, 146f), Surf.Wall, null, true, floorY);
            BoxMM("CourtWallR", new Vector3(22f, 0f, 96.5f), new Vector3(24f, 40f, 146f), Surf.Wall, null, true, floorY);
            WindowGrid(new Vector3(-14f, 35f, 121f), Vector3.right, 40f, 6f, 16, 2, 0.8f);

            // ---- Shortcut S1: two free-standing fins for a right-left wall-run chain (4.5 m apart).
            BoxMM("FinA_Right", new Vector3(7f, floorY, 98f), new Vector3(8f, 37f, 112f), Surf.Wall, null, true, floorY);
            BoxMM("FinB_Left", new Vector3(1.5f, floorY, 108f), new Vector3(2.5f, 37f, 124f), Surf.Wall, null, true, floorY);

            // ---- Tiered block (mantle 1 -> 2 -> 3), each riser with a row of recessed windows.
            BoxMM("Tier1", new Vector3(-6f, floorY, 116f), new Vector3(14f, 28f, 146f), Surf.Floor, null, false);
            BoxMM("Tier2", new Vector3(-6f, 28f, 121f), new Vector3(14f, 30.2f, 146f), Surf.Floor, null, false);
            BoxMM("Tier3", new Vector3(-6f, 30.2f, 126f), new Vector3(14f, 32.4f, 146f), Surf.Floor, null, false);
            WindowGrid(new Vector3(4f, 27f, 116f), Vector3.back, 19f, 1.6f, 12, 1, 0.65f, 0.2f);
            WindowGrid(new Vector3(4f, 29.1f, 121f), Vector3.back, 19f, 1.8f, 12, 1, 0.7f, 0.2f);
            WindowGrid(new Vector3(4f, 31.3f, 126f), Vector3.back, 19f, 1.8f, 12, 1, 0.7f, 0.2f);

            // Poles and cables across the courtyard.
            for (int i = 0; i < 3; i++)
            {
                float z = 101f + i * 14f;
                // High enough that the sagging cables clear the 37 m fins.
                var pole = UtilityPole(new Vector3(-12.5f, floorY, z), 12.5f, 90f);
                Cable(pole[0], new Vector3(21.9f, 40.2f, z + 4f), 1.1f);
                Cable(pole[1], new Vector3(21.9f, 39.8f, z - 2f), 1.3f);
            }

            AddLight("CourtyardSodium", LightType.Point, new Vector3(4f, 38.4f, 145.4f), Quaternion.identity, SodiumColor, 9000f, 22f);
            EmissiveBox("SodiumLamps", new Vector3(4f, 38.8f, 145.75f), new Vector3(0.7f, 0.25f, 0.4f), sodiumLamp, Quaternion.identity);
        }

        // ================================================================== 4. Transition tunnel

        void BuildZone4Tunnel()
        {
            Group("Z4_Tunnel");
            // Building mass with a 4 m wide tunnel bored through (x 2 .. 6).
            BoxMM("TunnelMassL", new Vector3(-8f, 0f, 146f), new Vector3(2f, 52f, 212f), Surf.Solid, null, true, 32.4f);
            BoxMM("TunnelMassR", new Vector3(6f, 0f, 146f), new Vector3(16f, 52f, 212f), Surf.Solid, null, true, 32.4f);
            BoxMM("TunnelRoofA", new Vector3(2f, 36.4f, 146f), new Vector3(6f, 52f, 192f), Surf.Solid, null, false);
            BoxMM("TunnelRoofC", new Vector3(2f, 32.4f, 192f), new Vector3(6f, 52f, 212f), Surf.Solid, null, false);
            BoxMM("TunnelFloorA", new Vector3(2f, 26f, 146f), new Vector3(6f, 32.4f, 152f), Surf.Solid, concreteFloor, false);
            Ramp("TunnelSlope", 2f, 6f, 152f, 32.4f, 192f, 28.4f, 1.2f, Surf.Solid);
            BoxMM("TunnelFloorC", new Vector3(2f, 26f, 192f), new Vector3(6f, 28.4f, 212f), Surf.Solid, concreteFloor, false);

            // Facade above the entrance: the squat tower's grid of small recessed windows.
            WindowGrid(new Vector3(4f, 44.5f, 146f), Vector3.back, 22f, 13f, 11, 5, 1.0f);
            Beak(new Vector3(-5f, 51f, 146f), Vector3.back, 3f, 1.2f);
            Beak(new Vector3(13f, 51f, 146f), Vector3.back, 3f, 1.2f);

            // Pendant lights every 8 m, all hung 3.5 m above the local floor (clear of the camera at
            // the top of a jump) so every stretch of the tunnel is lit the same. Warm near the storm
            // end, cooler near the night end. Sized for the tunnel's EV 3 exposure
            // (VolumeProfileFactory.Tunnel). Where the ceiling is low (the 4 m entrance and exit
            // sections) a point light half a metre under it burns the ceiling white, so those lamps
            // are spots aimed down instead, and the two nearest the exit are dimmer still because
            // the exposure opens up to the night's just past the exit.
            for (int i = 0; i < 8; i++)
            {
                float z = 151f + i * 8f;
                float ceiling = z < 192f ? 36.4f : 32.4f;
                float floor = z < 152f ? 32.4f : z > 192f ? 28.4f : Mathf.Lerp(32.4f, 28.4f, (z - 152f) / 40f);
                float lampY = floor + 3.5f;
                Color c = Color.Lerp(TunnelWarm, TunnelCold, i / 7f);
                bool warm = i < 4;
                Material strip = warm ? (tunnelLampWarm != null ? tunnelLampWarm : sodiumLamp)
                                      : (tunnelLampCold != null ? tunnelLampCold : floodLamp);
                EmissiveBox(warm ? "TunnelStripsWarm" : "TunnelStripsCold", new Vector3(4f, lampY, z), new Vector3(0.18f, 0.06f, 1.4f),
                    strip, Quaternion.identity);
                if (ceiling - lampY > 0.15f)
                    EmissiveBox("TunnelPendants", new Vector3(4f, (ceiling + lampY) * 0.5f, z), new Vector3(0.03f, ceiling - lampY, 0.03f), cable, Quaternion.identity);
                bool lowCeiling = ceiling - lampY < 1.5f;
                float lumens = 2600f * (i == 7 ? 0.45f : i == 6 ? 0.7f : 1f);
                Light l = lowCeiling
                    ? AddLight("TunnelLight_" + i, LightType.Spot, new Vector3(4f, lampY - 0.1f, z), Quaternion.LookRotation(Vector3.down, Vector3.forward), c, lumens, 12f, 150f)
                    : AddLight("TunnelLight_" + i, LightType.Point, new Vector3(4f, lampY - 0.25f, z), Quaternion.identity, c, lumens, 14f);
                // Keep the lamps from lighting the tunnel haze into a white-out.
                System.Type hdLight = HdrpBridge.FindType(HdrpBridge.Ns + "HDAdditionalLightData");
                if (l != null && hdLight != null)
                {
                    HdrpBridge.Set(l.GetComponent(hdLight), "volumetricDimmer", 0.25f);
                    // Same luminous intensity as a point light of these lumens, not concentrated in the cone.
                    if (lowCeiling) HdrpBridge.Set(l, "enableSpotReflector", false);
                }
            }

            Marker("TunnelStart", new Vector3(4f, 32.4f, 146f), 0f);
            Marker("TunnelEnd", new Vector3(4f, 28.4f, 212f), 0f);
            var vb = Marker("TunnelVolumeBounds", new Vector3(4f, 32f, 179f), 0f);
            vb.localScale = new Vector3(4f, 9f, 66f); // read by the editor to size the tunnel's local volume
        }

        // ================================================================== 5. Night void

        void BuildZone5Void()
        {
            Group("Z5_Void");
            const float depth = 70f; // pillars plunge deep into the fog sea

            // Short exit balcony so a slide down the tunnel slope carries into a slide-jump (S2).
            BoxMM("ExitBalcony", new Vector3(1f, -40f, 212f), new Vector3(7f, 28.4f, 219f), Surf.Floor, null, true);

            // Tilted stepping stones. (top centre, top size, tilt)
            var pillars = new (Vector3 top, Vector2 size, Vector3 tilt)[]
            {
                (new Vector3(4f, 28.0f, 223.5f), new Vector2(3.2f, 3.2f), new Vector3(7f, 0f, -5f)),   // P1
                (new Vector3(7.5f, 28.6f, 229.5f), new Vector2(3f, 3f), new Vector3(-9f, 0f, 6f)),     // P2
                (new Vector3(4.5f, 29.2f, 235.5f), new Vector2(3f, 3.6f), new Vector3(6f, 0f, 9f)),    // P3
                (new Vector3(10.5f, 29.6f, 242f), new Vector2(3f, 3f), new Vector3(-6f, 0f, -7f)),     // P4 -> wall-run on the giant wall
                (new Vector3(8.5f, 28.5f, 266f), new Vector2(4f, 4f), new Vector3(4f, 0f, 3f)),        // P5 (land after wall jump)
                (new Vector3(5.5f, 29.2f, 272.5f), new Vector2(3f, 3f), new Vector3(5f, 0f, -8f)),     // P6
                (new Vector3(8.5f, 30.0f, 279f), new Vector2(3f, 3f), new Vector3(-7f, 0f, 4f)),       // P7
                (new Vector3(6.5f, 30.6f, 286f), new Vector2(3.4f, 3.4f), new Vector3(0f, 0f, 10f)),   // P8 in front of the fan
                (new Vector3(7.5f, 31.2f, 292.5f), new Vector2(3f, 3f), new Vector3(8f, 0f, 0f)),      // P9
                (new Vector3(7.5f, 31.8f, 299f), new Vector2(3f, 3f), new Vector3(-5f, 0f, -6f)),      // P10
                (new Vector3(4.5f, 32.2f, 305.5f), new Vector2(2.8f, 3.2f), new Vector3(6f, 0f, 7f)),  // P11
                (new Vector3(7f, 32.6f, 312f), new Vector2(3f, 3f), new Vector3(-7f, 0f, -4f)),        // P12
                (new Vector3(5f, 33.0f, 318.5f), new Vector2(3.4f, 3.4f), new Vector3(4f, 0f, 5f)),    // P13 -> final jump
            };
            for (int i = 0; i < pillars.Length; i++)
                TiltedPillar("Pillar_P" + (i + 1), pillars[i].top, pillars[i].size, pillars[i].tilt, depth);

            // Giant wall on the right (face x = 14), with a square hole for the fan (z 277..295, y 27..45).
            BoxMM("GiantWall_A", new Vector3(14f, -40f, 200f), new Vector3(20f, 85f, 277f), Surf.Wall, null, true);
            BoxMM("GiantWall_B", new Vector3(14f, -40f, 295f), new Vector3(20f, 85f, 400f), Surf.Wall, null, true);
            BoxMM("GiantWall_AboveFan", new Vector3(14f, 45f, 277f), new Vector3(20f, 85f, 295f), Surf.Wall, null, false);
            BoxMM("GiantWall_BelowFan", new Vector3(14f, -40f, 277f), new Vector3(20f, 27f, 295f), Surf.Wall, null, false);
            BuildFan(new Vector3(14f, 36f, 286f), Vector3.left, 9f);

            // Curved feed pipe coming down the wall and bending into the fan hub.
            var pipe = Batch("FeedPipe", metalRust);
            pipe.AddPipe(new List<Vector3>
            {
                new Vector3(13.1f, 70f, 293f), new Vector3(13.1f, 48f, 293f), new Vector3(13.0f, 45.5f, 292.6f),
                new Vector3(12.9f, 43.5f, 291.4f), new Vector3(13.2f, 41.2f, 289.6f), new Vector3(14.2f, 38.6f, 287.6f),
                new Vector3(15.4f, 36.8f, 286.4f), new Vector3(16.4f, 36f, 286f)
            }, 0.5f, 10);

            // Rusty drainpipes with bracket rings (kept clear of the wall-run stretch z 243..262).
            foreach (float z in new[] { 205f, 226f, 302f, 318f, 345f })
                DrainPipe(new Vector3(13.78f, -10f, z), 85f, Vector3.left);

            // Shortcut S3: high slab reachable by riding the fan's airflow from P8.
            BoxMM("HighSlab_S3", new Vector3(-4f, -40f, 289f), new Vector3(0.5f, 34.5f, 322f), Surf.Floor, null, true);

            // Sparse harsh floodlight on the wall above P5.
            var mast = Batch("Poles", metalRust);
            mast.AddBox(Matrix4x4.Translate(new Vector3(13.4f, 41f, 266f)), new Vector3(1.2f, 0.15f, 0.15f));
            EmissiveBox("FloodLamps", new Vector3(12.8f, 40.8f, 266f), new Vector3(0.5f, 0.3f, 0.6f), floodLamp, Quaternion.identity);
            Vector3 fp = new Vector3(12.7f, 40.5f, 266f);
            Light flood = AddLight("WallFlood", LightType.Spot, fp, Quaternion.LookRotation(new Vector3(8.5f, 28.5f, 266f) - fp), FloodColor, 24000f, 45f, 60f, true);
            // Its beam through the night fog is visible from the tunnel exit; keep it a beam, not a glare.
            System.Type hdFlood = HdrpBridge.FindType(HdrpBridge.Ns + "HDAdditionalLightData");
            if (flood != null && hdFlood != null) HdrpBridge.Set(flood.GetComponent(hdFlood), "volumetricDimmer", 0.4f);
        }

        /// <summary>
        /// Giant ventilation fan: a recessed round housing in a square wall opening, a slowly
        /// turning six-blade rotor with a central hub, and support struts. The airflow blows along
        /// <paramref name="outward"/>.
        /// </summary>
        RotatingFan BuildFan(Vector3 center, Vector3 outward, float half)
        {
            var root = new GameObject("VentFan").transform;
            root.SetParent(_group, false);
            root.SetPositionAndRotation(center, Quaternion.LookRotation(outward, Vector3.up));
            float radius = half * 0.9f;
            float recess = Mathf.Clamp(half * 0.55f, 1.5f, 5f);

            // Housing: square panel with a round hole, lined back into the wall.
            var housing = Batch("FanHousing", concreteDark != null ? concreteDark : concreteFloor);
            Matrix4x4 m = Matrix4x4.TRS(center, Quaternion.LookRotation(-outward, Vector3.up), Vector3.one);
            housing.AddPortal(m, half, radius, recess, 48);
            housing.AddRing(m * Matrix4x4.Translate(new Vector3(0f, 0f, -0.15f)), radius, radius + 0.6f, 0.5f, 0f, 360f, 48, false);
            Box("FanBackPlate", center - outward * (recess + 0.25f), new Vector3(half * 2f, half * 2f, 0.5f), Surf.Solid, Quaternion.LookRotation(outward), concreteDark, false);

            // Static struts behind the rotor.
            var struts = Batch("FanStruts", fanMetal != null ? fanMetal : metalRust);
            Matrix4x4 mb = Matrix4x4.TRS(center - outward * (recess - 0.5f), root.rotation, Vector3.one);
            for (int i = 0; i < 3; i++)
                struts.AddBox(mb * Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, i * 120f + 30f)) * Matrix4x4.Translate(new Vector3(radius * 0.5f, 0f, 0f)),
                    new Vector3(radius, 0.35f, 0.35f));

            // Rotor (own transform so it can spin).
            var rotorGO = new GameObject("Rotor");
            rotorGO.transform.SetParent(root, false);
            rotorGO.transform.position = center - outward * (recess * 0.55f);
            rotorGO.transform.rotation = root.rotation;
            var rb = new MeshBuilder();
            rb.AddCylinder(Matrix4x4.TRS(new Vector3(0f, 0f, -1.2f), Quaternion.Euler(90f, 0f, 0f), Vector3.one), radius * 0.16f, radius * 0.13f, 1.8f, 16, true); // hub
            rb.AddCylinder(Matrix4x4.TRS(new Vector3(0f, 0f, 0.6f), Quaternion.Euler(90f, 0f, 0f), Vector3.one), radius * 0.1f, radius * 0.04f, 0.6f, 16, true); // nose
            for (int i = 0; i < 6; i++)
            {
                Quaternion around = Quaternion.Euler(0f, 0f, i * 60f);
                Quaternion twist = Quaternion.Euler(24f, 0f, 0f);
                float len = radius * 0.78f;
                rb.AddBevelBox(Matrix4x4.TRS(around * new Vector3(radius * 0.15f + len * 0.5f, 0f, 0f), around * twist, Vector3.one),
                    new Vector3(len, radius * 0.2f, 0.14f), 0.03f);
            }
            Mesh rotorMesh = rb.ToMesh("FanRotor");
            if (meshSink != null) rotorMesh = meshSink(rotorMesh);
            rotorGO.AddComponent<MeshFilter>().sharedMesh = rotorMesh;
            rotorGO.AddComponent<MeshRenderer>().sharedMaterial = fanMetal != null ? fanMetal : metalRust;

            var fan = root.gameObject.AddComponent<RotatingFan>();
            fan.rotor = rotorGO.transform;
            fan.airflowRadius = radius;
            fan.airflowLength = 16f;
            fan.airflowStrength = half > 6f ? 24f : 14f; // strong enough to lift you to the S3 slab
            return fan;
        }

        // ================================================================== 6. Finish

        void BuildZone6Finish()
        {
            Group("Z6_Finish");
            BoxMM("FinishMonolith", new Vector3(-1f, -40f, 328f), new Vector3(11f, 31f, 340f), Surf.Floor, null, true);
            BoxMM("FinishMast", new Vector3(9.4f, 31f, 338.4f), new Vector3(10.2f, 44f, 339.2f), Surf.Solid, concreteDark, false);
            var arm = Batch("Poles", metalRust);
            arm.AddBox(Matrix4x4.Translate(new Vector3(8.6f, 44.1f, 337.8f)), new Vector3(2.2f, 0.2f, 0.2f));
            EmissiveBox("FloodLamps", new Vector3(7.8f, 43.8f, 337.2f), new Vector3(0.9f, 0.45f, 0.9f), floodLamp, Quaternion.identity);
            Vector3 lp = new Vector3(7.8f, 43.4f, 337.0f);
            AddLight("FinishFlood", LightType.Spot, lp, Quaternion.LookRotation(new Vector3(5f, 31f, 333f) - lp), FloodColor, 40000f, 50f, 65f, true);
        }

        // ================================================================== Backdrop

        void BuildBackdrop()
        {
            Group("Backdrop");

            // Streets far below the dusk rooftops (the night zone has no ground: fog sea only).
            BoxMM("Streets", new Vector3(-500f, -2f, -300f), new Vector3(500f, 0f, 205f), Surf.Solid, concreteDark, false);

            // The curved elevated highway arc, crossing the skyline in front of the sun.
            var ov = Batch("Overpass", concreteDark != null ? concreteDark : concreteFloor);
            Vector3 c = new Vector3(40f, 48f, 520f);
            Matrix4x4 m = Matrix4x4.Translate(c);
            ov.AddArcBeam(m, 300f, 16f, 2.2f, 228f, 300f, 72);
            ov.AddArcBeam(m * Matrix4x4.Translate(Vector3.up * 1.6f), 292.4f, 0.4f, 1.2f, 228f, 300f, 72);
            ov.AddArcBeam(m * Matrix4x4.Translate(Vector3.up * 1.6f), 307.6f, 0.4f, 1.2f, 228f, 300f, 72);
            for (float a = 230f; a <= 298f; a += 6f)
            {
                float r = a * Mathf.Deg2Rad;
                Vector3 p = new Vector3(c.x + Mathf.Cos(r) * 300f, 0f, c.z + Mathf.Sin(r) * 300f);
                Quaternion rot = Quaternion.LookRotation(new Vector3(-Mathf.Sin(r), 0f, Mathf.Cos(r)));
                ov.AddBox(Matrix4x4.TRS(p + Vector3.up * 23.4f, rot, Vector3.one), new Vector3(4f, 46.8f, 3f));
                ov.AddBox(Matrix4x4.TRS(p + Vector3.up * 46.2f, rot, Vector3.one), new Vector3(14f, 1.6f, 3.5f));
            }

            if (!buildCity) return;

            // Tower-block silhouettes with emissive windows, fading into the height fog.
            int placed = 0, guard = 0;
            while (placed < 90 && guard++ < 2000)
            {
                float ang = Rand(0f, Mathf.PI * 2f);
                float dist = Rand(90f, 520f);
                Vector3 p = new Vector3(Mathf.Cos(ang) * dist, 0f, 120f + Mathf.Sin(ang) * dist);
                if (p.z > 230f) continue;                                // keep the night void empty
                if (Mathf.Abs(p.x - 4f) < 60f && p.z > -60f) continue;   // keep the course corridor clear
                float h = Rand(35f, 150f) * (dist > 300f ? 1.3f : 1f);
                Tower(p, new Vector3(Rand(16f, 34f), h, Rand(16f, 34f)));
                placed++;
            }

            // Low street-level blocks close to the course for depth below the rooftops.
            for (int i = 0; i < 26; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                Vector3 p = new Vector3(side * Rand(32f, 70f), 0f, Rand(-40f, 200f));
                Tower(p, new Vector3(Rand(12f, 24f), Rand(10f, 24f), Rand(12f, 24f)));
            }
        }

        // ================================================================== Checkpoints, kill & finish zones

        void BuildGameplayMarkers()
        {
            Group("Gameplay");
            CheckpointAt(1, new Vector3(2.9f, 32f, 44f), 0f, new Vector3(4f, 4f, 3f));
            CheckpointAt(2, new Vector3(2.5f, 32.5f, 86f), 0f, new Vector3(9f, 4f, 6f));
            CheckpointAt(3, new Vector3(3.5f, 26f, 101f), 0f, new Vector3(16f, 6f, 6f));
            CheckpointAt(4, new Vector3(4f, 32.4f, 139f), 0f, new Vector3(20f, 5f, 8f));
            CheckpointAt(5, new Vector3(4f, 28.4f, 214f), 0f, new Vector3(6f, 4f, 4f));
            CheckpointAt(6, new Vector3(8.5f, 28.8f, 266f), 0f, new Vector3(4f, 4f, 4f));
            CheckpointAt(7, new Vector3(6.5f, 31.2f, 286f), 0f, new Vector3(3.4f, 4f, 3.4f));

            // Kill volumes: the streets below the dusk rooftops, and the fog sea under the night course.
            Zone("Kill_DuskStreets", ZoneBox.Kind.Kill, new Vector3(0f, -40f, 0f), new Vector3(1000f, 120f, 410f));
            Zone("Kill_FogSea", ZoneBox.Kind.Kill, new Vector3(0f, -38f, 405f), new Vector3(1000f, 124f, 400f));
            Zone("Finish", ZoneBox.Kind.Finish, new Vector3(5f, 32.5f, 334f), new Vector3(12f, 3f, 12f));
        }
    }
}
