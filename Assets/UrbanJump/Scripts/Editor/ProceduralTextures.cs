using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace UrbanJump.EditorTools
{
    /// <summary>
    /// Generates every texture the project needs, so the repository has no binary dependencies and
    /// no licensing questions. All maps tile seamlessly (periodic gradient noise).
    ///
    ///   Concrete_Board_*  board-formed wall concrete (2 m tile): board seams, per-board tone,
    ///                     form-tie holes, pitting, mottling. Albedo / Normal / HDRP mask map.
    ///   Concrete_Floor_*  trowelled slab concrete with joints, aggregate and pits.
    ///   Concrete_Detail   HDRP detail map (R albedo, G normal Y, B smoothness, A normal X).
    ///   Decal_Grime       water / grime streaks hanging from a top edge (alpha = coverage).
    ///   Decal_Damp        blotchy damp band rising from a wall base.
    ///   Metal_Rust_*      dark rusty metal.
    ///   City_Windows      emissive window dots for background towers.
    ///   Fog_Noise3D       tileable 3D noise for the rolling fog sea (local volumetric fog mask).
    ///
    /// To use CC0 photo textures instead (e.g. from ambientCG or Poly Haven), drop them over these
    /// files keeping the names, or assign them on the materials. See README "Textures".
    /// </summary>
    public static class ProceduralTextures
    {
        public const string Folder = "Assets/UrbanJump/Textures";

        public class ConcreteSet
        {
            public Texture2D albedo, normal, mask;
        }

        // ================================================================== Public generators

        public static ConcreteSet BoardConcrete(int size = 1024)
        {
            var h = new float[size * size];
            var a = new Color[size * size];
            var sm = new float[size * size];
            const int boards = 8;        // per 2 m tile -> 25 cm boards
            const int ties = 4;          // tie holes every 50 cm
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
                int i = y * size + x;

                float mottling = Noise.Fbm(u * 4f, v * 4f, 4, 4, 5, 11);
                float stain = Noise.Fbm(u * 16f, v * 2f, 16, 2, 4, 23);               // vertical-ish streak variation
                float grain = Noise.Perlin(u * 48f, v * 384f, 48, 384, 31);            // board wood grain imprint
                float fine = Noise.Fbm(u * 128f, v * 128f, 128, 128, 2, 41);

                int board = Mathf.Min(boards - 1, (int)(v * boards));
                float boardTone = (Noise.Hash(board, 7, 3) - 0.5f) * 0.07f;
                float inBoard = v * boards - board;
                float seamDist = Mathf.Min(inBoard, 1f - inBoard) / boards * size; // px to seam
                float seam = 1f - Mathf.SmoothStep(0f, 2.2f, seamDist);
                // Grout "fin": a thin raised lip right next to the groove, typical of board forms.
                float fin = Mathf.Exp(-Mathf.Pow((seamDist - 3.5f) / 1.5f, 2f)) * 0.35f;

                // Form-tie holes on a 50 x 50 cm grid, centred in every other board.
                float tu = u * ties, tv = v * boards * 0.5f;
                float du = (tu - Mathf.Floor(tu) - 0.5f) / ties * size;
                float dv = (tv - Mathf.Floor(tv) - 0.5f) / boards * 2f * size;
                float tieR = Mathf.Sqrt(du * du + dv * dv);
                float tie = 1f - Mathf.SmoothStep(5f, 8f, tieR);
                float tieRing = Mathf.Exp(-Mathf.Pow((tieR - 10f) / 2.5f, 2f));

                float pit = Pits(x, y, size, 14, 0.28f, 3.2f, 97);

                float height = 0.5f + fine * 0.12f + grain * 0.06f - seam * 0.9f + fin - tie * 1.2f + tieRing * 0.12f - pit * 0.7f + mottling * 0.1f;
                h[i] = height;

                float g = 0.5f + mottling * 0.08f + stain * 0.035f + boardTone + fine * 0.03f + grain * 0.015f
                          - seam * 0.1f - tie * 0.22f - pit * 0.12f;
                a[i] = Tint(g, 0.012f);
                sm[i] = Mathf.Clamp01(0.16f + fine * 0.05f - pit * 0.08f + mottling * 0.04f);
            }
            return Finish("Concrete_Board", size, a, h, sm, 2.2f);
        }

        public static ConcreteSet FloorConcrete(int size = 1024)
        {
            var h = new float[size * size];
            var a = new Color[size * size];
            var sm = new float[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
                int i = y * size + x;
                float mottling = Noise.Fbm(u * 3f, v * 3f, 3, 3, 5, 51);
                float trowel = Noise.Fbm(u * 6f + v * 6f, v * 6f, 6, 6, 3, 57); // diagonal swirl, still tileable (shift = period)
                float fine = Noise.Fbm(u * 160f, v * 160f, 160, 160, 2, 61);
                float aggregate = Mathf.Clamp01((Noise.Perlin(u * 90f, v * 90f, 90, 90, 67) - 0.25f) * 4f);

                // Saw-cut joints at the tile border (every 2 m) and a fainter one at 1 m.
                float ju = Mathf.Min(u, 1f - u) * size, jv = Mathf.Min(v, 1f - v) * size;
                float j1 = 1f - Mathf.SmoothStep(0f, 2f, Mathf.Min(ju, jv));
                float hu = Mathf.Abs(u - 0.5f) * size, hv = Mathf.Abs(v - 0.5f) * size;
                float j2 = (1f - Mathf.SmoothStep(0f, 1.2f, Mathf.Min(hu, hv))) * 0.6f;

                float pit = Pits(x, y, size, 10, 0.35f, 2.6f, 71);
                h[i] = 0.5f + fine * 0.1f + trowel * 0.05f + aggregate * 0.08f - (j1 + j2) * 0.9f - pit * 0.6f;
                float g = 0.46f + mottling * 0.09f + trowel * 0.03f + aggregate * 0.05f + fine * 0.03f - (j1 + j2) * 0.12f - pit * 0.1f;
                a[i] = Tint(g, 0.01f);
                sm[i] = Mathf.Clamp01(0.22f + trowel * 0.08f + mottling * 0.05f - pit * 0.1f);
            }
            return Finish("Concrete_Floor", size, a, h, sm, 1.8f);
        }

        /// <summary>HDRP detail map: R = albedo (0.5 neutral), G = normal Y, B = smoothness (0.5 neutral), A = normal X.</summary>
        public static Texture2D DetailMap(int size = 512)
        {
            var h = new float[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
                h[y * size + x] = Noise.Fbm(u * 32f, v * 32f, 32, 32, 3, 81) + Pits(x, y, size, 6, 0.2f, 1.5f, 83) * -0.5f;
            }
            var c = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Vector3 n = NormalAt(h, size, x, y, 3f);
                float hv = h[y * size + x];
                c[y * size + x] = new Color(0.5f + hv * 0.35f, n.y * 0.5f + 0.5f, 0.5f + hv * 0.25f, n.x * 0.5f + 0.5f);
            }
            return Save("Concrete_Detail", size, size, c, TexKind.Linear);
        }

        /// <summary>Streaks from the top edge. Top of the image is the top of the wall.</summary>
        /// <summary>One soft rain streak for stretched-billboard particles (white, shape in alpha).</summary>
        public static Texture2D RainStreak(int w = 32, int hgt = 256)
        {
            var c = new Color[w * hgt];
            for (int y = 0; y < hgt; y++)
            {
                float v = (y + 0.5f) / hgt;
                float along = Mathf.Pow(Mathf.Sin(v * Mathf.PI), 0.7f);           // tapered ends
                for (int x = 0; x < w; x++)
                {
                    float u = ((x + 0.5f) / w - 0.5f) / 0.18f;
                    c[y * w + x] = new Color(1f, 1f, 1f, Mathf.Exp(-u * u) * along);
                }
            }
            return Save("Rain_Streak", w, hgt, c, TexKind.SRGBAlpha);
        }

        public static Texture2D GrimeDecal(int w = 512, int hgt = 1024)
        {
            var c = new Color[w * hgt];
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w;
                float strength = Mathf.Clamp01(Noise.Fbm(u * 24f, 0.5f, 24, 4, 4, 101) * 1.6f + 0.35f);
                strength = strength * strength;
                float length = Mathf.Lerp(0.25f, 1f, Mathf.Clamp01(Noise.Fbm(u * 10f, 3.5f, 10, 4, 3, 103) + 0.5f));
                for (int y = 0; y < hgt; y++)
                {
                    float fromTop = 1f - (y + 0.5f) / hgt;
                    float streak = strength * (1f - Mathf.SmoothStep(0f, length, fromTop));
                    float band = (1f - Mathf.SmoothStep(0.0f, 0.07f, fromTop)) * 0.75f;  // dark lip right under the edge
                    float wobble = Noise.Fbm(u * 64f, fromTop * 8f, 64, 8, 3, 107) * 0.25f;
                    float alpha = Mathf.Clamp01(Mathf.Max(streak, band) + wobble * streak);
                    // Fade the left/right borders so tiles overlap softly.
                    float edge = Mathf.SmoothStep(0f, 0.06f, u) * Mathf.SmoothStep(0f, 0.06f, 1f - u);
                    c[y * w + x] = new Color(0.13f, 0.125f, 0.1f, alpha * edge * 0.85f);
                }
            }
            return Save("Decal_Grime", w, hgt, c, TexKind.SRGBAlpha);
        }

        /// <summary>
        /// Soft, ragged-edged patch (white; shape and mottling in alpha). Tinted by the decal
        /// material: formwork panels that cured a different shade, and patched repairs.
        /// </summary>
        public static Texture2D PatchDecal(int size = 512)
        {
            var c = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
                // Rounded-rectangle distance with a noisy border.
                float dx = Mathf.Abs(u - 0.5f) * 2f, dy = Mathf.Abs(v - 0.5f) * 2f;
                float d = Mathf.Pow(Mathf.Pow(dx, 6f) + Mathf.Pow(dy, 6f), 1f / 6f);
                float ragged = Noise.Fbm(u * 8f, v * 8f, 8, 8, 4, 141) * 0.22f;
                float body = 1f - Mathf.SmoothStep(0.72f, 0.95f, d + ragged);
                float mott = 0.75f + Noise.Fbm(u * 16f, v * 16f, 16, 16, 3, 143) * 0.5f;
                c[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(body * mott));
            }
            return Save("Decal_Patch", size, size, c, TexKind.SRGBAlpha);
        }

        /// <summary>Rust bleeding down from a metal fixing at the top centre of the image.</summary>
        public static Texture2D RustStreakDecal(int w = 128, int hgt = 512)
        {
            var c = new Color[w * hgt];
            for (int y = 0; y < hgt; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w, fromTop = 1f - (y + 0.5f) / hgt;
                // Narrow at the source, widening and fading as it runs down; broken into rivulets.
                float width = Mathf.Lerp(0.08f, 0.32f, fromTop);
                float across = Mathf.Abs(u - 0.5f) / width;
                float rivulets = 0.55f + Noise.Fbm(u * 24f, fromTop * 2f, 24, 2, 3, 151) * 0.9f;
                float a = Mathf.Exp(-across * across * 2.5f) * Mathf.Pow(1f - fromTop, 1.6f) * Mathf.Clamp01(rivulets);
                float source = Mathf.Exp(-Mathf.Pow((u - 0.5f) / 0.07f, 2f) - Mathf.Pow(fromTop / 0.04f, 2f));
                c[y * w + x] = new Color(0.36f, 0.17f, 0.07f, Mathf.Clamp01(a * 0.85f + source));
            }
            return Save("Decal_RustStreak", w, hgt, c, TexKind.SRGBAlpha);
        }

        /// <summary>Weathered, creosoted timber for utility poles and crossarms (1.5 m tile, grain along V).</summary>
        public static ConcreteSet PoleWood(int size = 512)
        {
            var h = new float[size * size];
            var a = new Color[size * size];
            var sm = new float[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
                int i = y * size + x;
                float grain = Noise.Fbm(u * 48f, v * 3f, 48, 3, 4, 171);
                float rings = Noise.Perlin(u * 96f, v * 4f, 96, 4, 173);
                // Long drying checks (cracks) running with the grain.
                float check = Mathf.Clamp01(1f - Mathf.Abs(Noise.Perlin(u * 10f, v * 1.5f, 10, 2, 175)) * 22f)
                              * Mathf.Clamp01(Noise.Fbm(u * 6f, v * 3f, 6, 3, 2, 177) * 3f);
                float weather = Noise.Fbm(u * 4f, v * 4f, 4, 4, 3, 179);
                h[i] = 0.5f + grain * 0.15f + rings * 0.05f - check * 0.9f;
                float g = 0.16f + grain * 0.04f + rings * 0.015f + weather * 0.04f - check * 0.08f;
                a[i] = new Color(g * 1.12f, g * 1.0f, g * 0.86f);           // grey-brown, sun-bleached creosote
                sm[i] = Mathf.Clamp01(0.18f + weather * 0.08f - check * 0.1f);
            }
            return Finish("Wood_Pole", size, a, h, sm, 1.6f);
        }

        /// <summary>
        /// Wet asphalt, 4 m tile: dark binder with light aggregate chips, tar-sealed cracks, older
        /// patched areas, and shallow puddles that are smooth (mirror-like in the rain) and flat.
        /// </summary>
        public static ConcreteSet Asphalt(int size = 1024)
        {
            var h = new float[size * size];
            var a = new Color[size * size];
            var sm = new float[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
                int i = y * size + x;
                // Aggregate: fine chips and the odd coarse stone poking through the binder.
                int k = size / 512;   // chip size in texels scales with resolution
                float chip = Ramp(0.72f, 0.9f, Noise.Hash(x / (2 * k), y / (2 * k), 301))
                             * Mathf.Clamp01(Noise.Perlin(u * 200f, v * 200f, 200, 200, 302) * 2f + 0.6f);
                float grit = Noise.Hash(x, y, 303);
                float coarse = Ramp(0.9f, 0.97f, Noise.Hash(x / (5 * k), y / (5 * k), 305));
                float wear = Noise.Fbm(u * 5f, v * 5f, 5, 5, 4, 307);
                float patch = Ramp(0.16f, 0.22f, Noise.Fbm(u * 2f, v * 2f, 2, 2, 3, 309));
                // Long, gently wandering cracks, only along some stretches.
                float crack = Mathf.Clamp01(1f - Mathf.Abs(Noise.Perlin(u * 3f, v * 3f, 3, 3, 311) + Noise.Perlin(u * 12f, v * 12f, 12, 12, 312) * 0.12f) * 40f)
                              * Ramp(0.05f, 0.25f, Noise.Fbm(u * 2f, v * 2f, 2, 2, 2, 313));
                float puddle = Ramp(0.2f, 0.3f, Noise.Fbm(u * 3f, v * 3f, 3, 3, 4, 315));

                float g = 0.075f + wear * 0.02f + grit * 0.012f + chip * 0.05f + coarse * 0.07f;
                g = Mathf.Lerp(g, 0.055f + grit * 0.01f + chip * 0.02f, patch);   // newer, darker patch
                g = Mathf.Lerp(g, 0.04f, crack * 0.9f);                           // tar-sealed crack
                g *= 1f - puddle * 0.35f;                                          // water darkens it
                a[i] = new Color(g, g * 1.01f, g * 1.03f);

                h[i] = 0.5f + chip * 0.25f + coarse * 0.35f + grit * 0.08f - crack * 0.3f;
                h[i] = Mathf.Lerp(h[i], 0.45f, puddle);                            // water fills the texture
                sm[i] = Mathf.Clamp01(Mathf.Lerp(0.48f + wear * 0.1f - coarse * 0.12f, 0.96f, puddle) + crack * 0.2f);
            }
            return Finish("Asphalt", size, a, h, sm, 1.4f);
        }

        /// <summary>
        /// Concrete paving slabs for the sidewalks, 3 m tile of 5 x 5 slabs (60 cm): each slab has its
        /// own tone and a slight tilt, dirt and moss in the joints, and rain sitting in the low corners.
        /// </summary>
        public static ConcreteSet Paving(int size = 1024)
        {
            const int slabs = 5;
            var h = new float[size * size];
            var a = new Color[size * size];
            var sm = new float[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
                int i = y * size + x;
                int sx = Mathf.Min(slabs - 1, (int)(u * slabs)), sy = Mathf.Min(slabs - 1, (int)(v * slabs));
                float fu = u * slabs - sx, fv = v * slabs - sy;
                float edge = Mathf.Min(Mathf.Min(fu, 1f - fu), Mathf.Min(fv, 1f - fv)) * (3f / slabs);   // metres to the joint
                float joint = 1f - Ramp(0.004f, 0.009f, edge);
                float chamfer = 1f - Ramp(0.009f, 0.02f, edge);

                float tone = Noise.Hash(sx, sy, 321) - 0.5f;
                float tiltX = Noise.Hash(sx, sy, 323) - 0.5f, tiltY = Noise.Hash(sx, sy, 325) - 0.5f;
                float tilt = (fu - 0.5f) * tiltX + (fv - 0.5f) * tiltY;
                float fine = Noise.Fbm(u * 120f, v * 120f, 120, 120, 3, 327);
                float stain = Noise.Fbm(u * 4f, v * 4f, 4, 4, 4, 329);
                float grit = Noise.Hash(x, y, 331);
                float moss = Mathf.Clamp01(Noise.Fbm(u * 18f, v * 18f, 18, 18, 3, 333) * 3f + 0.4f);
                // Rain collects in each slab's low corner.
                float wet = Ramp(0.2f, 0.45f,
                    -tilt * 1.6f + Noise.Fbm(u * 6f, v * 6f, 6, 6, 3, 335) * 0.5f + (Noise.Hash(sx, sy, 337) - 0.5f) * 0.4f);

                float g = 0.36f + tone * 0.1f + fine * 0.04f + stain * 0.05f + grit * 0.02f;
                g *= 1f - wet * 0.18f;
                Color c = new Color(g * 1.01f, g, g * 0.97f);
                Color dirt = Color.Lerp(new Color(0.06f, 0.06f, 0.055f), new Color(0.07f, 0.085f, 0.05f), moss);
                a[i] = Color.Lerp(c, dirt, joint) * (1f - chamfer * 0.15f);

                h[i] = 0.6f + tilt * 0.12f + fine * 0.05f + grit * 0.03f - joint * 0.5f - chamfer * 0.12f;
                sm[i] = Mathf.Clamp01(Mathf.Lerp(0.32f + stain * 0.1f, 0.82f, wet) * (1f - joint * 0.6f));
            }
            return Finish("Paving", size, a, h, sm, 1.2f);
        }

        /// <summary>Damp band rising from a wall base. Bottom of the image is the base.</summary>
        public static Texture2D DampDecal(int w = 1024, int hgt = 256)
        {
            var c = new Color[w * hgt];
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w;
                float edgeH = 0.45f + Noise.Fbm(u * 12f, 0.25f, 12, 4, 4, 121) * 0.6f;
                for (int y = 0; y < hgt; y++)
                {
                    float v = (y + 0.5f) / hgt;
                    float body = 1f - Mathf.SmoothStep(edgeH - 0.18f, edgeH, v);
                    float mott = Noise.Fbm(u * 20f, v * 5f, 20, 5, 3, 127) * 0.3f;
                    float alpha = Mathf.Clamp01(body * (0.8f + mott) * (1f - v * 0.35f));
                    float edge = Mathf.SmoothStep(0f, 0.03f, u) * Mathf.SmoothStep(0f, 0.03f, 1f - u);
                    c[y * w + x] = new Color(0.1f, 0.11f, 0.095f, alpha * edge * 0.8f);
                }
            }
            return Save("Decal_Damp", w, hgt, c, TexKind.SRGBAlpha);
        }

        public static ConcreteSet RustMetal(int size = 512)
        {
            var h = new float[size * size];
            var a = new Color[size * size];
            var sm = new float[size * size];
            var met = new float[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
                int i = y * size + x;
                float rust = Mathf.Clamp01((Noise.Fbm(u * 6f, v * 6f, 6, 6, 5, 141) + 0.1f) * 2.2f);
                float fine = Noise.Fbm(u * 96f, v * 96f, 96, 96, 3, 143);
                Color bare = new Color(0.13f, 0.13f, 0.13f);
                Color orange = new Color(0.32f, 0.15f, 0.07f) * (0.8f + fine * 0.4f);
                a[i] = Color.Lerp(bare, orange, rust);
                h[i] = rust * 0.5f + fine * 0.3f;
                sm[i] = Mathf.Lerp(0.42f, 0.12f, rust);
                met[i] = Mathf.Lerp(0.7f, 0.05f, rust);
            }
            return Finish("Metal_Rust", size, a, h, sm, 1.5f, met);
        }

        /// <summary>Emissive window dots for the background towers (one tile = 16 x 8 windows).</summary>
        public static Texture2D CityWindows(int size = 512)
        {
            var c = new Color[size * size];
            const int cols = 16, rows = 8;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * cols, v = (y + 0.5f) / size * rows;
                int cx = (int)u, cy = (int)v;
                float fu = u - cx, fv = v - cy;
                bool inWin = fu > 0.3f && fu < 0.7f && fv > 0.35f && fv < 0.75f;
                Color col = Color.black;
                if (inWin)
                {
                    float r = Noise.Hash(cx, cy, 151);
                    if (r < 0.16f)
                    {
                        float k = Noise.Hash(cx, cy, 157);
                        col = k < 0.6f ? new Color(1f, 0.62f, 0.3f) : k < 0.85f ? new Color(1f, 0.85f, 0.6f) : new Color(0.6f, 0.8f, 1f);
                        col *= 0.5f + Noise.Hash(cy, cx, 163) * 0.5f;
                    }
                }
                c[y * size + x] = col;
            }
            return Save("City_Windows", size, size, c, TexKind.SRGB);
        }

        /// <summary>
        /// Brutalist tower facade for the background city: 24 m tile, 16 x 8 cells of 1.5 x 3 m,
        /// matching <see cref="CityWindows"/> exactly so the lit windows sit in the recesses.
        /// Floor-slab bands, paired pilasters, deep window recesses with glass, and rain stains
        /// running down from every sill and slab.
        /// </summary>
        public static ConcreteSet Facade(int size = 1024)
        {
            var h = new float[size * size];
            var a = new Color[size * size];
            var sm = new float[size * size];
            const int cols = 16, rows = 8;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
                int i = y * size + x;
                float cu = u * cols, cv = v * rows;
                int cx = (int)cu, cy = (int)cv;
                float fu = cu - cx, fv = cv - cy;

                float mottling = Noise.Fbm(u * 4f, v * 4f, 4, 4, 4, 201);
                float fine = Noise.Fbm(u * 96f, v * 96f, 96, 96, 2, 203);
                float runs = Noise.Fbm(u * 64f, v * 3f, 64, 3, 3, 205);            // vertical rain runs

                bool win = fu > 0.3f && fu < 0.7f && fv > 0.35f && fv < 0.75f;
                bool frame = !win && fu > 0.27f && fu < 0.73f && fv > 0.32f && fv < 0.78f;
                float slab = 1f - Mathf.SmoothStep(0.1f, 0.13f, fv);                 // floor slab band at the bottom of each storey
                float pil = (cx % 2 == 0 ? 1f - Mathf.SmoothStep(0.05f, 0.08f, fu) : Mathf.SmoothStep(0.92f, 0.95f, fu)) * (1f - slab);

                // Stains: below each sill (strongest right under it) and below each slab, broken by the runs.
                float underSill = (fu > 0.26f && fu < 0.74f && fv < 0.35f && fv > 0.12f) ? Mathf.InverseLerp(0.12f, 0.35f, fv) : 0f;
                float underSlab = fv > 0.86f ? Mathf.InverseLerp(0.86f, 1f, fv) * 0.5f : 0f; // drips from the slab above
                float stain = Mathf.Clamp01((underSill + underSlab) * (0.55f + runs * 0.9f));

                float height = 0.5f + fine * 0.05f + mottling * 0.04f + slab * 0.6f + pil * 0.35f;
                if (frame) height -= 0.25f;
                if (win) height -= 1f;
                h[i] = height;

                float g = 0.5f + mottling * 0.07f + fine * 0.03f + slab * 0.06f + pil * 0.03f
                          - stain * 0.16f - Mathf.Max(0f, runs) * 0.05f;
                if (frame) g -= 0.1f;
                if (win)
                {
                    float sky = 0.07f + Noise.Hash(cx, cy, 207) * 0.05f + (fv - 0.35f) * 0.08f; // glass catches a little sky
                    a[i] = new Color(sky, sky * 1.05f, sky * 1.12f);
                    sm[i] = 0.88f;
                }
                else
                {
                    a[i] = Tint(g, 0.008f);
                    sm[i] = Mathf.Clamp01(0.14f + stain * 0.18f + fine * 0.04f);   // wet stains are slicker
                }
            }
            return Finish("City_Facade", size, a, h, sm, 1.4f);
        }

        /// <summary>
        /// Large-scale variation as an HDRP detail map (R albedo, B smoothness; 0.5 = no change;
        /// normals flat). Laid over the photo textures at a different, much larger tiling, so the
        /// short repeat of the photo is broken up by stains that don't repeat with it.
        /// <paramref name="vertical"/> adds rain runs for walls; floors get wet patches instead.
        /// </summary>
        public static Texture2D MacroVariation(bool vertical, int size = 512)
        {
            var c = new Color[size * size];
            int seed = vertical ? 301 : 331;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
                float blotch = Noise.Fbm(u * 3f, v * 3f, 3, 3, 5, seed);
                float patch = Noise.Fbm(u * 7f, v * 7f, 7, 7, 3, seed + 5);
                float albedo, smooth;
                if (vertical)
                {
                    float runs = Noise.Fbm(u * 28f, v * 2f, 28, 2, 3, seed + 9);
                    float wet = Mathf.Clamp01(runs * 2.2f - 0.15f) * Mathf.Clamp01(0.6f + blotch * 1.5f);
                    albedo = 0.5f + blotch * 0.14f + patch * 0.05f - wet * 0.2f;
                    smooth = 0.5f + wet * 0.25f;
                }
                else
                {
                    float wet = Mathf.SmoothStep(0.12f, 0.3f, blotch + patch * 0.3f);   // shallow puddle patches
                    albedo = 0.5f + patch * 0.1f - wet * 0.13f + blotch * 0.04f;
                    smooth = 0.5f + wet * 0.35f - Mathf.Max(0f, patch) * 0.1f;
                }
                c[y * size + x] = new Color(Mathf.Clamp01(albedo), 0.5f, Mathf.Clamp01(smooth), 0.5f);
            }
            return Save(vertical ? "Macro_Wall" : "Macro_Floor", size, size, c, TexKind.Linear);
        }

        /// <summary>Tileable 3D noise (alpha = density) for the fog sea's local volumetric fog.</summary>
        public static Texture3D FogNoise3D(int size = 64)
        {
            string path = Folder + "/Fog_Noise3D.asset";
            var tex = new Texture3D(size, size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size * size];
            for (int z = 0; z < size; z++)
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float n = 0f, amp = 0.55f;
                int period = 4;
                for (int o = 0; o < 4; o++)
                {
                    float f = period / (float)size;
                    n += Noise.Value3D(x * f, y * f, z * f, period, 171 + o) * amp;
                    amp *= 0.5f;
                    period *= 2;
                }
                // Billowy: emphasise the tops of the noise.
                float d = Mathf.Clamp01((n - 0.32f) * 1.9f);
                byte b = (byte)Mathf.RoundToInt(Mathf.Pow(d, 0.8f) * 255f);
                px[(z * size + y) * size + x] = new Color32(255, 255, 255, b);
            }
            tex.SetPixels32(px);
            tex.Apply(false);
            Directory.CreateDirectory(Folder);
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(tex, path);
            return AssetDatabase.LoadAssetAtPath<Texture3D>(path);
        }

        // ================================================================== Helpers

        /// <summary>
        /// Smooth 0 to 1 ramp as t goes from a to b (the shader-style smoothstep). Unity's
        /// Mathf.SmoothStep(a, b, t) is different: it blends from a to b as t goes from 0 to 1.
        /// </summary>
        static float Ramp(float a, float b, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));

        static Color Tint(float g, float warm)
        {
            // Slightly warm-green concrete; the colour grade does the rest.
            return new Color(Mathf.Clamp01(g + warm), Mathf.Clamp01(g + warm * 0.6f), Mathf.Clamp01(g - warm));
        }

        /// <summary>Sparse pits: one candidate per cell, random radius (px). Returns 0..1 depth.</summary>
        static float Pits(int x, int y, int size, int cell, float chance, float maxR, int seed)
        {
            int cx = x / cell, cy = y / cell;
            int cells = Mathf.Max(1, size / cell);
            float best = 0f;
            for (int oy = -1; oy <= 1; oy++)
            for (int ox = -1; ox <= 1; ox++)
            {
                int gx = cx + ox, gy = cy + oy;
                int wx = ((gx % cells) + cells) % cells, wy = ((gy % cells) + cells) % cells;
                if (Noise.Hash(wx, wy, seed) > chance) continue;
                float px = (gx + Noise.Hash(wx, wy, seed + 1)) * cell;
                float py = (gy + Noise.Hash(wx, wy, seed + 2)) * cell;
                float r = 0.8f + Noise.Hash(wx, wy, seed + 3) * maxR;
                float dx = x - px, dy = y - py;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                best = Mathf.Max(best, 1f - Mathf.SmoothStep(r * 0.5f, r, d));
            }
            return best;
        }

        static Vector3 NormalAt(float[] h, int size, int x, int y, float strength)
        {
            float l = h[y * size + (x - 1 + size) % size];
            float r = h[y * size + (x + 1) % size];
            float d = h[((y - 1 + size) % size) * size + x];
            float u = h[((y + 1) % size) * size + x];
            return new Vector3(-(r - l) * strength, -(u - d) * strength, 1f).normalized;
        }

        static ConcreteSet Finish(string name, int size, Color[] albedo, float[] height, float[] smooth, float normalStrength, float[] metallic = null)
        {
            var n = new Color[size * size];
            var m = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int i = y * size + x;
                Vector3 nn = NormalAt(height, size, x, y, normalStrength * size / 256f);
                n[i] = new Color(nn.x * 0.5f + 0.5f, nn.y * 0.5f + 0.5f, nn.z * 0.5f + 0.5f, 1f);
                // Cavity AO: darker where the height dips below the local average.
                float avg = 0f;
                for (int k = -3; k <= 3; k += 3)
                for (int j = -3; j <= 3; j += 3)
                    avg += height[((y + k + size) % size) * size + (x + j + size) % size];
                avg /= 9f;
                float ao = Mathf.Clamp01(1f - Mathf.Max(0f, avg - height[i]) * 1.6f);
                // HDRP mask map: R metallic, G ambient occlusion, B detail mask, A smoothness.
                m[i] = new Color(metallic != null ? metallic[i] : 0f, ao, 1f, smooth[i]);
            }
            return new ConcreteSet
            {
                albedo = Save(name + "_Albedo", size, size, albedo, TexKind.SRGB),
                normal = Save(name + "_Normal", size, size, n, TexKind.Normal),
                mask = Save(name + "_Mask", size, size, m, TexKind.Linear)
            };
        }

        enum TexKind { SRGB, SRGBAlpha, Linear, Normal }

        static Texture2D Save(string name, int w, int h, Color[] pixels, TexKind kind)
        {
            Directory.CreateDirectory(Folder);
            string path = Folder + "/" + name + ".png";
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, kind != TexKind.SRGB && kind != TexKind.SRGBAlpha);
            tex.SetPixels(pixels);
            tex.Apply(false);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);

            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = kind == TexKind.Normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            imp.sRGBTexture = kind == TexKind.SRGB || kind == TexKind.SRGBAlpha;
            imp.alphaSource = kind == TexKind.SRGB ? TextureImporterAlphaSource.None : TextureImporterAlphaSource.FromInput;
            imp.alphaIsTransparency = kind == TexKind.SRGBAlpha;
            imp.wrapMode = name.StartsWith("Decal") ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            if (name.StartsWith("Decal_Grime")) imp.wrapModeU = TextureWrapMode.Repeat;
            imp.mipmapEnabled = true;
            imp.anisoLevel = 8;
            imp.maxTextureSize = 2048;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }

    /// <summary>Periodic (tileable) noise functions.</summary>
    public static class Noise
    {
        public static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        static float Hash3(int x, int y, int z, int seed) => Hash(x * 31 + z * 1013, y * 17 - z * 7919, seed);

        static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);

        /// <summary>Gradient noise in [-1, 1] that repeats every periodX / periodY units.</summary>
        public static float Perlin(float x, float y, int periodX, int periodY, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            float g00 = Grad(x0, y0, periodX, periodY, seed, fx, fy);
            float g10 = Grad(x0 + 1, y0, periodX, periodY, seed, fx - 1f, fy);
            float g01 = Grad(x0, y0 + 1, periodX, periodY, seed, fx, fy - 1f);
            float g11 = Grad(x0 + 1, y0 + 1, periodX, periodY, seed, fx - 1f, fy - 1f);
            float u = Fade(fx), v = Fade(fy);
            return Mathf.Lerp(Mathf.Lerp(g00, g10, u), Mathf.Lerp(g01, g11, u), v) * 1.41f;
        }

        static float Grad(int ix, int iy, int px, int py, int seed, float dx, float dy)
        {
            ix = ((ix % px) + px) % px;
            iy = ((iy % py) + py) % py;
            float a = Hash(ix, iy, seed) * Mathf.PI * 2f;
            return Mathf.Cos(a) * dx + Mathf.Sin(a) * dy;
        }

        /// <summary>Fractal sum of periodic gradient noise, roughly in [-1, 1].</summary>
        public static float Fbm(float x, float y, int periodX, int periodY, int octaves, int seed)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int o = 0; o < octaves; o++)
            {
                int m = 1 << o;
                sum += Perlin(x * m, y * m, periodX * m, periodY * m, seed + o * 17) * amp;
                norm += amp;
                amp *= 0.5f;
            }
            return sum / norm;
        }

        /// <summary>Smooth periodic value noise in [0, 1].</summary>
        public static float Value3D(float x, float y, float z, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y), z0 = Mathf.FloorToInt(z);
            float fx = Fade(x - x0), fy = Fade(y - y0), fz = Fade(z - z0);
            float V(int a, int b, int c) => Hash3(((a % period) + period) % period, ((b % period) + period) % period, ((c % period) + period) % period, seed);
            float c00 = Mathf.Lerp(V(x0, y0, z0), V(x0 + 1, y0, z0), fx);
            float c10 = Mathf.Lerp(V(x0, y0 + 1, z0), V(x0 + 1, y0 + 1, z0), fx);
            float c01 = Mathf.Lerp(V(x0, y0, z0 + 1), V(x0 + 1, y0, z0 + 1), fx);
            float c11 = Mathf.Lerp(V(x0, y0 + 1, z0 + 1), V(x0 + 1, y0 + 1, z0 + 1), fx);
            return Mathf.Lerp(Mathf.Lerp(c00, c10, fy), Mathf.Lerp(c01, c11, fy), fz);
        }
    }
}
