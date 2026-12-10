using UnityEngine;

namespace UrbanJump
{
    /// <summary>
    /// Grey-box movement test course (deliverable 1). Flat ground plus labelled stations:
    ///   A  ledge row: 0.5 m to 2.6 m in 0.3 m steps (step / vault / mantle / out of reach)
    ///   B  thin vault walls, 0.7 to 1.3 m
    ///   C  wall-run: long single wall, chain corridor (4.5 m gap), walls at 15/30/45 deg, curved wall
    ///   D  slide: low beam (1.15 m clearance) and 10 / 20 deg slide ramps
    ///   E  drop towers: 3, 6 and 9 m (soft / hard landing / roll)
    ///   F  gap run: 3 to 7 m gaps at 2 m height
    ///   G  head-on kick wall with an upper ledge
    /// The player spawns at the origin facing +Z.
    /// </summary>
    public partial class LevelBuilder
    {
        void BuildTestCourse()
        {
            Group("Ground");
            BoxMM("Ground", new Vector3(-80f, -2f, -40f), new Vector3(90f, 0f, 120f), Surf.Solid, concreteFloor, false);

            Marker("SpawnPoint", new Vector3(0f, 0f, -20f), 0f);

            // ---- A: ledge row (heights 0.5 .. 2.6)
            Group("A_Ledges");
            for (int i = 0; i < 8; i++)
            {
                float h = 0.5f + i * 0.3f;
                float x = -40f + i * 3.6f;
                BoxMM($"Ledge_{h:0.0}m", new Vector3(x, 0f, 0f), new Vector3(x + 2.6f, h, 3f), Surf.Floor, null, false, 0f);
            }

            // ---- B: thin vault walls
            Group("B_VaultWalls");
            float[] vaults = { 0.7f, 0.9f, 1.1f, 1.3f };
            for (int i = 0; i < vaults.Length; i++)
            {
                float x = -40f + i * 7f;
                BoxMM($"Vault_{vaults[i]:0.0}m", new Vector3(x, 0f, 12f), new Vector3(x + 4f, vaults[i], 12.3f), Surf.Floor, null, false);
            }

            // ---- C: wall-running
            Group("C_WallRun");
            BoxMM("LaunchPlatform", new Vector3(6f, 0f, -14f), new Vector3(9.5f, 2f, -8f), Surf.Floor, null, false, 0f);
            BoxMM("LongWall", new Vector3(10f, 0f, -10f), new Vector3(11f, 8f, 40f), Surf.Wall, null, true, 0f);

            BoxMM("ChainLaunch", new Vector3(19.5f, 0f, -6f), new Vector3(23.5f, 3f, 0f), Surf.Floor, null, false, 0f);
            BoxMM("ChainWallL", new Vector3(18.5f, 0f, 0f), new Vector3(19.5f, 9f, 50f), Surf.Wall, null, true, 0f);
            BoxMM("ChainWallR", new Vector3(24f, 0f, 0f), new Vector3(25f, 9f, 50f), Surf.Wall, null, true, 0f);

            float[] angles = { 15f, 30f, 45f };
            for (int i = 0; i < angles.Length; i++)
            {
                Vector3 c = new Vector3(38f + i * 18f, 4f, 15f);
                Box($"AngledWall_{angles[i]:0}deg", c, new Vector3(1f, 8f, 26f), Surf.Wall, Quaternion.Euler(0f, angles[i], 0f), null, true, 0f);
                BoxMM($"AngledLaunch_{angles[i]:0}", c + new Vector3(-4.5f, -4f, -16f), c + new Vector3(-1.5f, -2f, -12f), Surf.Floor, null, false);
            }

            // Curved wall: segments along an arc (concave side faces the player coming from -Z).
            Vector3 arcC = new Vector3(55f, 4f, 70f);
            for (int i = 0; i < 12; i++)
            {
                float a = Mathf.Lerp(200f, 290f, i / 11f) * Mathf.Deg2Rad;
                Vector3 p = arcC + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 18f;
                Quaternion r = Quaternion.LookRotation(new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)));
                Box($"CurvedWall_{i}", p, new Vector3(1f, 8f, 2.6f), Surf.Wall, r, null, false);
            }

            // ---- D: slide
            Group("D_Slide");
            BoxMM("SlideBeam", new Vector3(-10f, 1.15f, 20f), new Vector3(-2f, 2.2f, 21.2f), Surf.Solid);
            BoxMM("SlideBeamPostL", new Vector3(-10.6f, 0f, 20f), new Vector3(-10f, 2.2f, 21.2f), Surf.Solid, null, false);
            BoxMM("SlideBeamPostR", new Vector3(-2f, 0f, 20f), new Vector3(-1.4f, 2.2f, 21.2f), Surf.Solid, null, false);
            BoxMM("RampTop", new Vector3(-10f, 0f, 26f), new Vector3(-2f, 5f, 30f), Surf.Floor, null, false, 0f);
            for (int i = 0; i < 4; i++) // mantle steps up to the ramp top
                BoxMM($"RampStep_{i}", new Vector3(-13.5f, 0f, 26f + i * 1f), new Vector3(-10f, 1.25f * (i + 1), 27f + i * 1f), Surf.Floor, null, false);
            Ramp("SlideRamp_10deg", -10f, -6f, 30f, 5f, 30f + 5f / Mathf.Tan(10f * Mathf.Deg2Rad), 0f, 0.6f, Surf.Floor);
            Ramp("SlideRamp_20deg", -6f, -2f, 30f, 5f, 30f + 5f / Mathf.Tan(20f * Mathf.Deg2Rad), 0f, 0.6f, Surf.Floor);

            // ---- E: drop towers with mantle-step access
            Group("E_DropTowers");
            float[] drops = { 3f, 6f, 9f };
            for (int i = 0; i < drops.Length; i++)
            {
                float x = -40f + i * 9f;
                BoxMM($"Tower_{drops[i]:0}m", new Vector3(x, 0f, 40f), new Vector3(x + 4f, drops[i], 44f), Surf.Floor, null, true, 0f);
                int steps = Mathf.CeilToInt(drops[i] / 1.4f);
                for (int s = 0; s < steps; s++)
                {
                    float top = Mathf.Min(drops[i], 1.4f * (s + 1));
                    BoxMM($"Step_{drops[i]:0}_{s}", new Vector3(x + 4f, 0f, 40f + s * 1.2f), new Vector3(x + 6f, top, 41.2f + s * 1.2f), Surf.Floor, null, false);
                }
            }

            // ---- F: gaps at 2 m height
            Group("F_Gaps");
            float z = 55f;
            BoxMM("GapStart", new Vector3(-30f, 0f, z - 8f), new Vector3(-26f, 2f, z), Surf.Floor, null, false);
            for (int gap = 3; gap <= 7; gap++)
            {
                z += gap;
                BoxMM($"Gap_{gap}m", new Vector3(-30f, 0f, z), new Vector3(-26f, 2f, z + 3f), Surf.Floor, null, false);
                z += 3f;
            }

            // ---- G: head-on kick wall with a ledge only reachable via kick-off
            Group("G_KickWall");
            BoxMM("KickWall", new Vector3(-58f, 0f, 30f), new Vector3(-48f, 10f, 31f), Surf.Wall, null, true, 0f);
            BoxMM("KickLedge", new Vector3(-58f, 0f, 24f), new Vector3(-48f, 3.9f, 26f), Surf.Floor, null, false);
            BoxMM("KickTarget", new Vector3(-58f, 0f, 31f), new Vector3(-48f, 5.5f, 34f), Surf.Floor, null, false);

            // A fan on a wall to test the airflow push.
            Group("H_Fan");
            BoxMM("FanWallLow", new Vector3(60f, 0f, -20f), new Vector3(62f, 3f, -6f), Surf.Wall, null, false);
            BuildFan(new Vector3(61f, 7f, -13f), Vector3.left, 4f);
            BoxMM("FanWallTop", new Vector3(60f, 11f, -20f), new Vector3(62f, 14f, -6f), Surf.Wall, null, false);
            BoxMM("FanWallL", new Vector3(60f, 3f, -20f), new Vector3(62f, 11f, -17f), Surf.Wall, null, false);
            BoxMM("FanWallR", new Vector3(60f, 3f, -9f), new Vector3(62f, 11f, -6f), Surf.Wall, null, false);
        }
    }
}
