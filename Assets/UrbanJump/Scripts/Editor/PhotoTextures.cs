using UnityEditor;
using UnityEngine;

namespace UrbanJump.EditorTools
{
    /// <summary>
    /// CC0 photo-scanned texture sets from Poly Haven, in Assets/UrbanJump/PhotoTextures/&lt;Set&gt;/
    /// (sources and authors in CREDITS.md there). Each set is an HDRP-ready trio:
    ///
    ///   Albedo.jpg   base colour (sRGB), partly desaturated and levelled to the same average
    ///                brightness as the procedural concrete, so the lighting balance is unchanged
    ///   Normal.jpg   OpenGL-convention normal map (Unity's convention)
    ///   Mask.png     HDRP mask: R metallic, G ambient occlusion, B detail mask, A smoothness
    ///
    /// "Urban Jump > Photo Textures (CC0)" switches between these and the procedural textures;
    /// any set that's missing falls back to the procedural one.
    /// </summary>
    public static class PhotoTextures
    {
        public const string Folder = "Assets/UrbanJump/PhotoTextures";
        const string PrefKey = "UrbanJump.UsePhotoTextures";
        const string MenuPath = "Urban Jump/Photo Textures (CC0)";

        /// <summary>Real-world size of one texture tile in metres (from Poly Haven's scan dimensions).</summary>
        public static float MetersPerTile(string set)
        {
            switch (set)
            {
                case "Wall_A": return 4f;
                case "Wall_B": return 2.3f;
                case "Floor": return 3f;
                default: return 2f;  // Wall_C, Dark, Rust
            }
        }

        public static bool Enabled
        {
            get => EditorPrefs.GetBool(PrefKey, true);
            set => EditorPrefs.SetBool(PrefKey, value);
        }

        [MenuItem(MenuPath, priority = 30)]
        static void Toggle()
        {
            Enabled = !Enabled;
            Debug.Log($"[UrbanJump] {(Enabled ? "Photo (CC0)" : "Procedural")} textures. Regenerating materials...");
            UrbanJumpSetup.GenerateAssets();   // materials update in place, so open scenes pick it up
        }

        [MenuItem(MenuPath, true)]
        static bool ToggleValidate()
        {
            Menu.SetChecked(MenuPath, Enabled);
            return true;
        }

        /// <summary>Loads one set, fixing its import settings. Null if photo textures are off or the set is missing.</summary>
        public static ProceduralTextures.ConcreteSet Load(string set)
        {
            if (!Enabled) return null;
            string dir = Folder + "/" + set;
            string albedo = dir + "/Albedo.jpg", normal = dir + "/Normal.jpg", mask = dir + "/Mask.png";
            if (AssetImporter.GetAtPath(albedo) == null || AssetImporter.GetAtPath(normal) == null || AssetImporter.GetAtPath(mask) == null)
            {
                Debug.LogWarning($"[UrbanJump] Photo texture set '{set}' is missing from {dir}; using the procedural texture instead.");
                return null;
            }
            Configure(albedo, TextureImporterType.Default, true);
            Configure(normal, TextureImporterType.NormalMap, false);
            Configure(mask, TextureImporterType.Default, false);
            return new ProceduralTextures.ConcreteSet
            {
                albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedo),
                normal = AssetDatabase.LoadAssetAtPath<Texture2D>(normal),
                mask = AssetDatabase.LoadAssetAtPath<Texture2D>(mask),
            };
        }

        static void Configure(string path, TextureImporterType type, bool sRGB)
        {
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            bool alpha = path.EndsWith(".png");
            if (imp.textureType == type && imp.sRGBTexture == sRGB && imp.wrapMode == TextureWrapMode.Repeat
                && imp.anisoLevel == 8 && imp.mipmapEnabled
                && imp.alphaSource == (alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None))
                return;
            imp.textureType = type;
            imp.sRGBTexture = sRGB;
            imp.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            imp.alphaIsTransparency = false;
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.mipmapEnabled = true;
            imp.anisoLevel = 8;
            imp.maxTextureSize = 2048;
            imp.SaveAndReimport();
        }
    }
}
