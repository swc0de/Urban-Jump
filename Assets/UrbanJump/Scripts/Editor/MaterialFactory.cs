using System;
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
        }

        public static Set CreateAll(Textures t)
        {
            System.IO.Directory.CreateDirectory(Folder);
            var s = new Set();

            // ---- Concrete: three wall variants differing in tone, board spacing and roughness.
            // With photo textures each variant is a different scan, tiled at its real-world size.
            s.concreteWall = new[]
            {
                Concrete("Concrete_Wall_A", t.photoWallA, "Wall_A", t.board, t.detail, t.macroWall, new Color(0.95f, 0.95f, 0.93f), 2.0f, 1.0f),
                Concrete("Concrete_Wall_B", t.photoWallB, "Wall_B", t.board, t.detail, t.macroWall, new Color(0.82f, 0.84f, 0.82f), 2.25f, 0.9f),
                Concrete("Concrete_Wall_C", t.photoWallC, "Wall_C", t.board, t.detail, t.macroWall, new Color(1.0f, 0.97f, 0.92f), 1.8f, 1.1f),
            };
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

            AssetDatabase.SaveAssets();
            return s;
        }

        // ================================================================== Builders

        static Material Concrete(string name, ProceduralTextures.ConcreteSet photo, string photoName,
            ProceduralTextures.ConcreteSet set, Texture2D detail, Texture2D macro, Color tint, float metersPerTile, float normalScale)
        {
            var m = Lit(name, tint, 0f, 0.5f);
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

        static Material Decal(string name, Texture2D tex)
        {
            Shader sh = Shader.Find("HDRP/Decal");
            if (sh == null) throw new InvalidOperationException("Shader 'HDRP/Decal' not found.");
            var m = GetOrCreate(name, sh);
            m.enableInstancing = true;
            m.SetTexture("_BaseColorMap", tex);
            m.SetColor("_BaseColor", Color.white);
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
