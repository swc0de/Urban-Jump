using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace UrbanJump.EditorTools
{
    /// <summary>
    /// Creates the HDRP materials. The concrete is the master material: HDRP Lit with triplanar
    /// mapping (no UVs needed on the modular pieces), board-form albedo / normal / mask, and a
    /// detail map for close-up pitting. Weathering (grime streaks, damp bases) is layered on in
    /// world space by decal projectors placed by the LevelBuilder, and per-object variation comes
    /// from picking one of three wall variants by world position.
    ///
    /// Existing material assets are updated in place, so scene references survive regeneration.
    /// </summary>
    public static class MaterialFactory
    {
        public const string Folder = "Assets/UrbanJump/Materials";

        public class Set
        {
            public Material[] concreteWall;
            public Material concreteFloor, concreteDark, metalRust, sodiumLamp, floodLamp, tunnelLampWarm, tunnelLampCold, windowGlass, cityTower, fanMetal, cable;
            public Material sleeve, skin, ghost, rain, grimeDecal, dampDecal;
            public Material poleWood, ceramic, galvanized, patchDarkDecal, patchLightDecal, rustStreakDecal;
            public Material asphalt, paving, roadPaint, roadPaintYellow, filamentBulb, lampIron, signalRed, signalAmber, signalGreen;
        }

        public class Textures
        {
            public ProceduralTextures.ConcreteSet board, floor, rust;
            /// <summary>Optional CC0 photo sets (see PhotoTextures); null = use the procedural set above.</summary>
            public ProceduralTextures.ConcreteSet photoWallA, photoWallB, photoWallC, photoDark, photoFloor, photoRust;
            public Texture2D detail, grime, damp, cityWindows, rain;
            /// <summary>Large-scale stain/wetness detail maps that break up the photo textures' repeat.</summary>
            public Texture2D macroWall, macroFloor;
            /// <summary>Background tower facade (windows match cityWindows).</summary>
            public ProceduralTextures.ConcreteSet facade;
            public ProceduralTextures.ConcreteSet poleWood;
            public Texture2D patch, rustStreak;
            /// <summary>Street level: wet asphalt (4 m tile) and sidewalk paving slabs (3 m tile).</summary>
            public ProceduralTextures.ConcreteSet asphalt, paving;
        }

        public static Set CreateAll(Textures t)
        {
            System.IO.Directory.CreateDirectory(Folder);
            var s = new Set();

            // ---- Concrete: three wall variants differing in tone, board spacing and roughness.
            // With photo textures each variant is a different scan, tiled at its real-world size.
            // Each comes in three shades (no two pours ever cure the same colour) with the stain
            // layer shifted, so neighbouring blocks don't read as one continuous surface.
            var walls = new List<Material>();
            for (int v = 0; v < 3; v++)
            {
                walls.Add(Concrete(WallName("A", v), t.photoWallA, "Wall_A", t.board, t.detail, t.macroWall, Shade(new Color(0.95f, 0.95f, 0.93f), v), 2.0f, 1.0f, v));
                walls.Add(Concrete(WallName("B", v), t.photoWallB, "Wall_B", t.board, t.detail, t.macroWall, Shade(new Color(0.82f, 0.84f, 0.82f), v), 2.25f, 0.9f, v));
                walls.Add(Concrete(WallName("C", v), t.photoWallC, "Wall_C", t.board, t.detail, t.macroWall, Shade(new Color(1.0f, 0.97f, 0.92f), v), 1.8f, 1.1f, v));
            }
            s.concreteWall = walls.ToArray();
            s.concreteFloor = Concrete("Concrete_Floor", t.photoFloor, "Floor", t.floor, t.detail, t.macroFloor, new Color(0.9f, 0.9f, 0.88f), 2.0f, 1.0f);
            s.concreteDark = Concrete("Concrete_Dark", t.photoDark, "Dark", t.board, t.detail, t.macroWall, new Color(0.55f, 0.57f, 0.55f), 2.6f, 0.9f);

            // ---- Metal
            var rust = t.photoRust ?? t.rust;
            bool photoRust = t.photoRust != null;
            s.metalRust = Lit("Metal_Rust", new Color(1f, 1f, 1f), 0.5f, 0.3f);
            ApplySet(s.metalRust, rust, photoRust ? 1f : 1.2f);
            Triplanar(s.metalRust, photoRust ? PhotoTextures.MetersPerTile("Rust") * 0.75f : 1.5f);
            Finish(s.metalRust);

            s.fanMetal = Lit("Metal_Fan", new Color(0.55f, 0.55f, 0.53f), 0.5f, 0.3f);
            ApplySet(s.fanMetal, rust, 0.8f);
            Triplanar(s.fanMetal, 3f);
            Finish(s.fanMetal);

            s.cable = Lit("Cable", new Color(0.03f, 0.03f, 0.03f), 0f, 0.35f);
            Finish(s.cable);

            // ---- Utility pole parts
            s.poleWood = Lit("Pole_Wood", Color.white, 0f, 0.5f);
            if (t.poleWood != null)
            {
                ApplySet(s.poleWood, t.poleWood, 1f);
                Triplanar(s.poleWood, 1.5f);
            }
            else s.poleWood.SetColor("_BaseColor", new Color(0.17f, 0.15f, 0.13f));
            Finish(s.poleWood);
            s.ceramic = Lit("Insulator_Ceramic", new Color(0.24f, 0.13f, 0.08f), 0f, 0.86f);   // brown-glazed porcelain
            Finish(s.ceramic);
            s.galvanized = Lit("Metal_Galvanized", new Color(0.5f, 0.51f, 0.5f), 0.85f, 0.38f);
            s.galvanized.SetTexture("_DetailMap", t.detail);
            s.galvanized.SetTextureScale("_DetailMap", new Vector2(3f, 3f));
            s.galvanized.SetFloat("_DetailAlbedoScale", 0.8f);
            s.galvanized.SetFloat("_DetailNormalScale", 0.2f);
            s.galvanized.SetFloat("_DetailSmoothnessScale", 1f);
            Triplanar(s.galvanized, 1f);
            Finish(s.galvanized);

            // ---- Streets: wet asphalt, paving slabs, worn road paint, painted cast-iron lamp posts.
            s.asphalt = Lit("Asphalt_Wet", Color.white, 0f, 0.5f);
            if (t.asphalt != null) { ApplySet(s.asphalt, t.asphalt, 1f); Triplanar(s.asphalt, 4f); }
            else s.asphalt.SetColor("_BaseColor", new Color(0.07f, 0.07f, 0.075f));
            MacroDetail(s.asphalt, t.macroFloor, 4f / 13f);
            Finish(s.asphalt);
            s.paving = Lit("Paving_Slabs", Color.white, 0f, 0.5f);
            if (t.paving != null) { ApplySet(s.paving, t.paving, 1f); Triplanar(s.paving, 3f); }
            else s.paving.SetColor("_BaseColor", new Color(0.36f, 0.36f, 0.35f));
            MacroDetail(s.paving, t.macroFloor, 3f / 11f);
            Finish(s.paving);
            s.roadPaint = Lit("Road_Paint", new Color(0.66f, 0.66f, 0.62f), 0f, 0.55f);
            s.roadPaint.SetTexture("_DetailMap", t.detail);                 // scuffed, worn through in places
            s.roadPaint.SetTextureScale("_DetailMap", new Vector2(0.8f, 0.8f));
            s.roadPaint.SetFloat("_DetailAlbedoScale", 1.6f);
            s.roadPaint.SetFloat("_DetailNormalScale", 0.4f);
            s.roadPaint.SetFloat("_DetailSmoothnessScale", 1f);
            Triplanar(s.roadPaint, 1f);
            Finish(s.roadPaint);
            s.roadPaintYellow = Lit("Road_PaintYellow", new Color(0.72f, 0.52f, 0.1f), 0f, 0.55f);
            s.roadPaintYellow.SetTexture("_DetailMap", t.detail);
            s.roadPaintYellow.SetTextureScale("_DetailMap", new Vector2(0.8f, 0.8f));
            s.roadPaintYellow.SetFloat("_DetailAlbedoScale", 1.6f);
            s.roadPaintYellow.SetFloat("_DetailNormalScale", 0.4f);
            s.roadPaintYellow.SetFloat("_DetailSmoothnessScale", 1f);
            Triplanar(s.roadPaintYellow, 1f);
            Finish(s.roadPaintYellow);
            s.lampIron = Lit("Iron_Painted", new Color(0.03f, 0.036f, 0.034f), 0.4f, 0.5f);   // black-green gloss paint
            s.lampIron.SetTexture("_DetailMap", t.detail);
            s.lampIron.SetTextureScale("_DetailMap", new Vector2(2f, 2f));
            s.lampIron.SetFloat("_DetailAlbedoScale", 0.6f);
            s.lampIron.SetFloat("_DetailNormalScale", 0.3f);
            s.lampIron.SetFloat("_DetailSmoothnessScale", 1f);
            Triplanar(s.lampIron, 1f);
            Finish(s.lampIron);

            // ---- Glass & emissives
            s.windowGlass = Lit("Window_Glass", new Color(0.02f, 0.024f, 0.028f), 0f, 0.92f);
            Finish(s.windowGlass);

            // Lamp values are screen brightness, not nits (exposure weight 0): exposure ranges from
            // EV 10.9 (storm) to EV 0.5 (night), and physical nits would be invisible in one and a
            // giant bloom in the other. Above the bloom threshold, so they glow everywhere.
            s.sodiumLamp = Emissive("Lamp_Sodium", new Color(1f, 0.55f, 0.2f), 5f);
            s.floodLamp = Emissive("Lamp_Flood", new Color(0.92f, 0.95f, 1f), 7f);
            // Tunnel strips are seen up close, under the tunnel's dark exposure: far dimmer.
            s.tunnelLampWarm = Emissive("Lamp_TunnelWarm", new Color(1f, 0.6f, 0.28f), 1.8f);
            s.tunnelLampCold = Emissive("Lamp_TunnelCold", new Color(0.9f, 0.93f, 0.97f), 1.6f);
            // Exposed filament bulbs on the street lamps: a deep amber glow, softer than sodium.
            s.filamentBulb = Emissive("Lamp_Filament", new Color(1f, 0.52f, 0.2f), 3.5f);
            // Traffic-light lenses (LED red, amber, green).
            s.signalRed = Emissive("Lamp_SignalRed", new Color(1f, 0.08f, 0.04f), 4f);
            s.signalAmber = Emissive("Lamp_SignalAmber", new Color(1f, 0.55f, 0.05f), 4f);
            s.signalGreen = Emissive("Lamp_SignalGreen", new Color(0.1f, 1f, 0.55f), 4f);

            // Brutalist facade: slab bands, pilasters and recessed windows in the normal map; the
            // lit windows (emissive) use the same 16 x 8 grid. Large stains break up the repeat.
            s.cityTower = Lit("City_Tower", new Color(0.78f, 0.79f, 0.79f), 0f, 0.5f);
            if (t.facade != null)
            {
                ApplySet(s.cityTower, t.facade, 1.3f);
                if (t.macroWall != null)
                {
                    s.cityTower.SetTexture("_DetailMap", t.macroWall);
                    s.cityTower.SetTextureScale("_DetailMap", new Vector2(0.37f, 0.37f));  // ~65 m stains
                    s.cityTower.SetFloat("_DetailAlbedoScale", 1.2f);
                    s.cityTower.SetFloat("_DetailNormalScale", 0f);
                    s.cityTower.SetFloat("_DetailSmoothnessScale", 1f);
                }
            }
            else
            {
                s.cityTower.SetColor("_BaseColor", new Color(0.32f, 0.33f, 0.33f));
                s.cityTower.SetTexture("_BaseColorMap", t.board.albedo);
            }
            s.cityTower.SetTexture("_EmissiveColorMap", t.cityWindows);
            s.cityTower.SetFloat("_UseEmissiveIntensity", 0f);
            s.cityTower.SetColor("_EmissiveColor", Color.white * 0.9f);       // screen brightness (see lamps)
            s.cityTower.SetFloat("_EmissiveExposureWeight", 0f);
            Triplanar(s.cityTower, 24f); // one window tile = 16 x 8 windows over 24 m
            Finish(s.cityTower);

            // ---- FP arms
            s.sleeve = Lit("Arms_Sleeve", new Color(0.045f, 0.05f, 0.055f), 0f, 0.22f);
            s.sleeve.SetTexture("_DetailMap", t.detail);
            s.sleeve.SetTextureScale("_DetailMap", new Vector2(24f, 24f));
            s.sleeve.SetFloat("_DetailNormalScale", 0.6f);
            Finish(s.sleeve);
            s.skin = Lit("Arms_Skin", new Color(0.6f, 0.45f, 0.38f), 0f, 0.42f);
            Finish(s.skin);

            // ---- Ghost (transparent, faintly emissive)
            s.ghost = Lit("Ghost", new Color(0.55f, 0.9f, 1f, 0.22f), 0f, 0.6f);
            s.ghost.SetFloat("_SurfaceType", 1f);
            s.ghost.SetFloat("_BlendMode", 0f);
            s.ghost.SetFloat("_UseEmissiveIntensity", 0f);
            s.ghost.SetColor("_EmissiveColor", new Color(0.3f, 0.8f, 1f) * 0.5f);
            s.ghost.SetFloat("_EmissiveExposureWeight", 0f);
            Finish(s.ghost);

            // ---- Rain streaks (transparent, lit by the sky so they sit in the scene's exposure)
            s.rain = Lit("Rain", new Color(0.8f, 0.84f, 0.88f, 0.35f), 0f, 0.9f);
            s.rain.SetTexture("_BaseColorMap", t.rain);
            s.rain.SetFloat("_SurfaceType", 1f);
            s.rain.SetFloat("_BlendMode", 0f);
            Finish(s.rain);

            // ---- Weathering decals (albedo only; normals untouched so the concrete detail shows through)
            s.grimeDecal = Decal("Decal_Grime", t.grime);
            s.dampDecal = Decal("Decal_Damp", t.damp);
            if (t.patch != null)
            {
                s.patchDarkDecal = Decal("Decal_PatchDark", t.patch, new Color(0.2f, 0.2f, 0.185f, 0.55f));
                s.patchLightDecal = Decal("Decal_PatchLight", t.patch, new Color(0.62f, 0.62f, 0.6f, 0.45f));
            }
            if (t.rustStreak != null) s.rustStreakDecal = Decal("Decal_RustStreak", t.rustStreak);

            AssetDatabase.SaveAssets();
            return s;
        }

        // ================================================================== Builders

        /// <summary>Names of the nine wall concrete materials (variants A/B/C x three shades).</summary>
        public static string WallName(string variant, int shade) => "Concrete_Wall_" + variant + (shade == 0 ? "" : "_" + (shade + 1));

        public static string[] WallNames
        {
            get
            {
                var n = new List<string>();
                for (int v = 0; v < 3; v++)
                    foreach (var k in new[] { "A", "B", "C" }) n.Add(WallName(k, v));
                return n.ToArray();
            }
        }

        /// <summary>Shade 0 as given; 1 darker and warmer; 2 lighter and cooler.</summary>
        static Color Shade(Color c, int shade)
        {
            if (shade == 1) return new Color(c.r * 0.88f, c.g * 0.865f, c.b * 0.83f, c.a);
            if (shade == 2) return new Color(c.r * 1.04f, c.g * 1.06f, c.b * 1.08f, c.a);
            return c;
        }

        static Material Concrete(string name, ProceduralTextures.ConcreteSet photo, string photoName,
            ProceduralTextures.ConcreteSet set, Texture2D detail, Texture2D macro, Color tint, float metersPerTile, float normalScale, int shade = 0)
        {
            var m = Lit(name, tint, 0f, 0.5f);
            // Shift the stain layer per shade (and the base map, where the shader applies it) so
            // blocks next to each other don't share one continuous pattern.
            Vector2 shift = new Vector2(0.37f, 0.61f) * shade;
            m.SetTextureOffset("_DetailMap", shift);
            m.SetTextureOffset("_BaseColorMap", shift * 0.5f);
            if (photo != null && macro != null)
            {
                // Photo scan at its real size, with large stains laid over it at a much bigger,
                // unrelated tiling (~11 m walls, ~9 m floors) so the short repeat doesn't show.
                metersPerTile = PhotoTextures.MetersPerTile(photoName);
                ApplySet(m, photo, 1f);   // scanned normals are already at their real strength
                float macroMeters = photoName == "Floor" ? 9.1f : 11.3f;
                float k = metersPerTile / macroMeters;
                m.SetTexture("_DetailMap", macro);
                m.SetTextureScale("_DetailMap", new Vector2(k, k));
                m.SetTextureOffset("_DetailMap", shift);
                m.SetFloat("_DetailAlbedoScale", 1.1f);
                m.SetFloat("_DetailNormalScale", 0f);
                m.SetFloat("_DetailSmoothnessScale", 1f);
                Triplanar(m, metersPerTile);
                Finish(m);
                return m;
            }
            ApplySet(m, set, normalScale);
            m.SetTexture("_DetailMap", detail);
            m.SetTextureScale("_DetailMap", new Vector2(6f, 6f));
            m.SetFloat("_DetailAlbedoScale", 0.6f);
            m.SetFloat("_DetailNormalScale", 0.7f);
            m.SetFloat("_DetailSmoothnessScale", 0.5f);
            Triplanar(m, metersPerTile);
            Finish(m);
            return m;
        }

        /// <summary>Large stains over a triplanar material; <paramref name="tiling"/> = texture tiles per stain tile.</summary>
        static void MacroDetail(Material m, Texture2D macro, float tiling)
        {
            if (macro == null) return;
            m.SetTexture("_DetailMap", macro);
            m.SetTextureScale("_DetailMap", new Vector2(tiling, tiling));
            m.SetFloat("_DetailAlbedoScale", 1.1f);
            m.SetFloat("_DetailNormalScale", 0f);
            m.SetFloat("_DetailSmoothnessScale", 1f);
        }

        /// <summary>
        /// Material for an imported model (see ImportedBuildings): the model's own textures on its UVs.
        /// Windows become dark glossy glass that mirrors the storm sky. alphaMode: 0 opaque,
        /// 1 cutout (fences, debris), 2 transparent (stains and decals laid over walls).
        /// </summary>
        public static Material Imported(string name, Texture2D tex, Texture2D normal, Color color, float metallic, float smoothness,
            bool doubleSided, bool glass, int alphaMode, float cutoff)
        {
            var m = Lit(name, glass ? new Color(0.02f, 0.024f, 0.028f, 1f) : color, glass ? 0f : metallic,
                glass ? 0.9f : Mathf.Min(smoothness, 0.6f));
            m.SetFloat("_UVBase", 0f);
            m.SetTexture("_BaseColorMap", glass ? null : tex);
            m.SetTexture("_NormalMap", glass ? null : normal);
            m.SetFloat("_NormalScale", 1f);
            m.SetTexture("_MaskMap", null);
            m.SetFloat("_DoubleSidedEnable", doubleSided ? 1f : 0f);
            m.SetFloat("_AlphaCutoffEnable", alphaMode == 1 ? 1f : 0f);
            m.SetFloat("_AlphaCutoff", cutoff);
            m.SetFloat("_SurfaceType", alphaMode == 2 ? 1f : 0f);
            m.SetFloat("_BlendMode", 0f);
            m.enableInstancing = true;
            Finish(m);
            return m;
        }

        /// <summary>Decal that lays both colour and surface relief (normal map) over what it touches.</summary>
        public static Material DecalWithNormal(string name, Texture2D albedo, Texture2D normal)
        {
            var m = Decal(name, albedo, Color.white);
            m.SetTexture("_NormalMap", normal);
            m.SetFloat("_AffectNormal", 1f);
            m.SetFloat("_NormalBlendSrc", 1f);   // normal opacity from the albedo alpha (no mask map)
            m.SetFloat("_MaskBlendSrc", 1f);
            m.SetFloat("_DecalBlend", 1f);
            Finish(m);
            return m;
        }

        static void ApplySet(Material m, ProceduralTextures.ConcreteSet set, float normalScale)
        {
            m.SetTexture("_BaseColorMap", set.albedo);
            m.SetTexture("_NormalMap", set.normal);
            m.SetFloat("_NormalScale", normalScale);
            m.SetTexture("_MaskMap", set.mask);
            m.SetFloat("_MetallicRemapMin", 0f);
            m.SetFloat("_MetallicRemapMax", 1f);
            m.SetFloat("_SmoothnessRemapMin", 0f);
            m.SetFloat("_SmoothnessRemapMax", 1f);
            m.SetFloat("_AORemapMin", 0f);
            m.SetFloat("_AORemapMax", 1f);
        }

        /// <summary>HDRP Lit triplanar: UV Base = Triplanar (5); World Scale = tiles per metre.</summary>
        static void Triplanar(Material m, float metersPerTile)
        {
            m.SetFloat("_UVBase", 5f);
            m.SetFloat("_TexWorldScale", 1f / metersPerTile);
        }

        static Material Lit(string name, Color baseColor, float metallic, float smoothness)
        {
            Shader sh = Shader.Find("HDRP/Lit");
            if (sh == null) throw new InvalidOperationException("Shader 'HDRP/Lit' not found. Is the HDRP package installed?");
            var m = GetOrCreate(name, sh);
            m.SetColor("_BaseColor", baseColor);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            return m;
        }

        static Material Emissive(string name, Color color, float screenBrightness)
        {
            var m = Lit(name, color * 0.8f, 0f, 0.6f);
            m.SetFloat("_UseEmissiveIntensity", 0f);
            m.SetColor("_EmissiveColor", color * screenBrightness);
            m.SetFloat("_EmissiveExposureWeight", 0f);
            Finish(m);
            return m;
        }

        static Material Decal(string name, Texture2D tex) => Decal(name, tex, Color.white);

        static Material Decal(string name, Texture2D tex, Color tint)
        {
            Shader sh = Shader.Find("HDRP/Decal");
            if (sh == null) throw new InvalidOperationException("Shader 'HDRP/Decal' not found.");
            var m = GetOrCreate(name, sh);
            m.enableInstancing = true;
            m.SetTexture("_BaseColorMap", tex);
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_AffectAlbedo", 1f);
            m.SetFloat("_AffectNormal", 0f);
            m.SetFloat("_AffectAO", 0f);
            m.SetFloat("_AffectMetal", 0f);
            m.SetFloat("_AffectSmoothness", 0f);
            m.SetFloat("_AffectEmission", 0f);
            m.SetFloat("_DecalBlend", 1f);
            Finish(m);
            return m;
        }

        /// <summary>
        /// Loads the material asset if it exists (so scene references survive regeneration) or
        /// creates it. Properties are then (re)applied by the caller.
        /// </summary>
        static Material GetOrCreate(string name, Shader sh)
        {
            string path = Folder + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(sh) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            else if (m.shader != sh)
            {
                m.shader = sh;
            }
            return m;
        }

        /// <summary>Resets HDRP keywords from the properties and marks the asset dirty.</summary>
        static void Finish(Material m)
        {
            ResetKeywords(m);
            EditorUtility.SetDirty(m);
        }

        /// <summary>Loads a generated material by name (after CreateAll).</summary>
        public static Material Load(string name) => AssetDatabase.LoadAssetAtPath<Material>(Folder + "/" + name + ".mat");

        /// <summary>
        /// HDRP derives shader keywords (triplanar, normal map, transparency...) from material
        /// properties in its editor; this calls the same function so script-made materials render
        /// identically to inspector-made ones.
        /// </summary>
        public static void ResetKeywords(Material m)
        {
            Type t = HdrpBridge.FindType("UnityEditor.Rendering.HighDefinition.HDShaderUtils");
            MethodInfo mi = t?.GetMethod("ResetMaterialKeywords", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(Material) }, null);
            if (mi != null)
            {
                mi.Invoke(null, new object[] { m });
                return;
            }
            HdrpBridge.WarnOnce("ResetMaterialKeywords", "[UrbanJump] HDShaderUtils.ResetMaterialKeywords not found; setting keywords manually. Select the materials once in the inspector if anything renders wrong.");
            if (m.HasProperty("_NormalMap") && m.GetTexture("_NormalMap") != null) m.EnableKeyword("_NORMALMAP");
            if (m.HasProperty("_MaskMap") && m.GetTexture("_MaskMap") != null) m.EnableKeyword("_MASKMAP");
            if (m.HasProperty("_DetailMap") && m.GetTexture("_DetailMap") != null) m.EnableKeyword("_DETAIL_MAP");
            if (m.HasProperty("_UVBase") && Mathf.Approximately(m.GetFloat("_UVBase"), 5f)) m.EnableKeyword("_MAPPING_TRIPLANAR");
            if (m.HasProperty("_EmissiveColorMap") && m.GetTexture("_EmissiveColorMap") != null) m.EnableKeyword("_EMISSIVE_COLOR_MAP");
        }
    }
}
