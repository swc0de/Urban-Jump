using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace UrbanJump.EditorTools
{
    /// <summary>
    /// Builds the HDRP Volume profiles for each zone. Components and parameters are addressed by
    /// name (see HdrpBridge for why); any name HDRP doesn't recognise is reported once in the
    /// console and can be set by hand on the profile asset.
    ///
    ///   Storm     - overcast grey gradient sky, stormy volumetric clouds, rain haze, olive / teal grade, ACES
    ///   Night     - near-black sky, dense low fog, colder and heavier grade (blended in by ZoneBlender)
    ///   Tunnel    - local: indirect light cut down so the shaft is genuinely dark
    ///   LowQuality - global override toggled with F2: no volumetric fog or clouds, no SSAO / contact shadows
    ///   TestBright - temporary high-priority override toggled with F3: plain blue gradient sky, no fog,
    ///                fixed daylight exposure and a neutral grade, so movement can be tested in clear light
    /// </summary>
    public static class VolumeProfileFactory
    {
        public const string Folder = "Assets/UrbanJump/Settings/Volumes";
        const string Ns = "UnityEngine.Rendering.HighDefinition.";

        public static VolumeProfile Storm() => Build("Storm", p =>
        {
            // Overcast sky: a grey gradient dome. It is also the scene's main light source (soft,
            // shadowless ambient), which is what makes overcast concrete look the way it does.
            var env = Add(p, "VisualEnvironment");
            Param(env, "skyType", SkyId("GradientSky", 3));
            Param(env, "skyAmbientMode", "Dynamic");

            var sky = Add(p, "GradientSky");
            Param(sky, "top", new Color(0.25f, 0.28f, 0.31f));       // heavy slate overhead
            Param(sky, "middle", new Color(0.52f, 0.55f, 0.57f));    // paler band at the horizon
            Param(sky, "bottom", new Color(0.21f, 0.22f, 0.23f));
            Param(sky, "gradientDiffusion", 1f);
            Param(sky, "exposure", 12f);                              // EV; balanced with the exposure below

            // Dark, towering storm clouds. Lit by the key light, so lightning flashes light them up.
            var clouds = Add(p, "VolumetricClouds");
            Param(clouds, "enable", true);
            Param(clouds, "cloudPreset", "Stormy");

            var fog = Add(p, "Fog");
            Param(fog, "enabled", true);
            Param(fog, "colorMode", "SkyColor");
            Param(fog, "tint", new Color(0.92f, 0.96f, 1f));
            Param(fog, "meanFreePath", 260f);                          // rain haze: far towers fade to grey
            Param(fog, "baseHeight", 20f);
            Param(fog, "maximumHeight", 120f);
            Param(fog, "maxFogDistance", 4000f);
            Param(fog, "enableVolumetricFog", true);
            Param(fog, "albedo", new Color(0.8f, 0.84f, 0.86f));
            Param(fog, "anisotropy", 0.15f);                          // no visible sun: nearly even scattering
            Param(fog, "globalLightProbeDimmer", 1f);
            Param(fog, "depthExtent", 160f);

            // Effectively fixed exposure (min = max) that still blends smoothly into the night's
            // automatic range in the tunnel. Raise Compensation if it looks too dark.
            var exp = Add(p, "Exposure");
            Param(exp, "mode", "AutomaticHistogram");
            Param(exp, "limitMin", 10.9f);   // EV 10.9: about 1.5x brighter than the original 11.5
            Param(exp, "limitMax", 10.9f);
            Param(exp, "compensation", 0f);
            Param(exp, "adaptationSpeedDarkToLight", 2.5f);
            Param(exp, "adaptationSpeedLightToDark", 1.2f);

            Grade(p, night: false);

            var ao = Add(p, "ScreenSpaceAmbientOcclusion");
            Param(ao, "intensity", 2.2f);                             // overcast light lives in the corners: keep AO strong
            Param(ao, "radius", 2.5f);
            Param(ao, "directLightingStrength", 0.3f);

            var cs = Add(p, "ContactShadows");
            Param(cs, "enable", true);
            Param(cs, "length", 0.3f);

            var sh = Add(p, "HDShadowSettings");
            Param(sh, "maxShadowDistance", 260f);
        });

        public static VolumeProfile Night() => Build("Night", p =>
        {
            // Same sky type as the storm, so the tunnel blends sky and ambient light smoothly
            // (a different sky type would switch over in one frame and black out the ambient).
            var env = Add(p, "VisualEnvironment");
            Param(env, "skyType", SkyId("GradientSky", 3));
            Param(env, "skyAmbientMode", "Dynamic");

            var sky = Add(p, "GradientSky");
            // Overcast storm night: a flat grey ceiling of cloud lit from below by the city, not a
            // black sky. The storm's volumetric clouds carry on above (no override here).
            Param(sky, "top", new Color(0.075f, 0.075f, 0.078f));
            Param(sky, "middle", new Color(0.12f, 0.12f, 0.122f));    // city glow under the cloud base
            Param(sky, "bottom", new Color(0.085f, 0.085f, 0.085f));
            Param(sky, "gradientDiffusion", 1.6f);
            Param(sky, "exposure", 4.5f);                             // strong fill: faces away from the moon still read as grey concrete

            var fog = Add(p, "Fog");
            Param(fog, "enabled", true);
            Param(fog, "colorMode", "SkyColor");
            Param(fog, "tint", new Color(0.92f, 0.93f, 0.95f));
            Param(fog, "meanFreePath", 70f);                               // rain haze
            Param(fog, "baseHeight", 23f);                                 // the course sits just above the fog sea
            Param(fog, "maximumHeight", 55f);
            Param(fog, "enableVolumetricFog", true);
            Param(fog, "albedo", new Color(0.8f, 0.81f, 0.83f));
            Param(fog, "anisotropy", 0.35f);
            Param(fog, "globalLightProbeDimmer", 0.5f);
            Param(fog, "depthExtent", 160f);

            var exp = Add(p, "Exposure");
            Param(exp, "mode", "AutomaticHistogram");
            Param(exp, "limitMin", 0.5f);       // pinned (min = max): no pumping when lamps enter the view
            Param(exp, "limitMax", 0.5f);
            Param(exp, "compensation", 0f);

            Grade(p, night: true);

            var ao = Add(p, "ScreenSpaceAmbientOcclusion");
            Param(ao, "intensity", 1.4f);
            Param(ao, "radius", 2f);
            Param(ao, "directLightingStrength", 0.4f);
        });

        public static VolumeProfile Tunnel() => Build("Tunnel", p =>
        {
            // Without baked probes the sky's ambient light reaches inside the tunnel unblocked; cut it
            // to a trace (it still gives a soft glow near the entrance) and let the ceiling lights do the work.
            var ind = Add(p, "IndirectLightingController");
            Param(ind, "indirectDiffuseLightingMultiplier", 0.012f);
            Param(ind, "reflectionLightingMultiplier", 0.03f);
            var fog = Add(p, "Fog");
            Param(fog, "meanFreePath", 140f);
            // Dark-adapted exposure inside, reached quickly so the entrance isn't a black wall.
            var exp = Add(p, "Exposure");
            Param(exp, "mode", "AutomaticHistogram");
            Param(exp, "limitMin", 3f);
            Param(exp, "limitMax", 3f);
            Param(exp, "compensation", 0f);
            Param(exp, "adaptationSpeedDarkToLight", 4f);
            Param(exp, "adaptationSpeedLightToDark", 4f);
            // Its own, gentle bloom: otherwise it inherits the night's strong glow, and the lamps
            // a few metres away bloom into a white-out.
            var bloom = Add(p, "Bloom");
            Param(bloom, "intensity", 0.08f);
            Param(bloom, "scatter", 0.5f);
            Param(bloom, "threshold", 1.3f);
        });

        /// <summary>
        /// Temporary "test lighting": overrides every zone (priority 20) with a clear blue day.
        /// ZoneBlender raises the sun to 50 deg behind the player at 30 000 lux while this is on.
        /// Exposure is fixed at EV 13 so lit concrete sits around mid-grey and the sky reads as blue.
        /// </summary>
        public static VolumeProfile TestBright() => Build("TestBright", p =>
        {
            var env = Add(p, "VisualEnvironment");
            Param(env, "skyType", SkyId("GradientSky", 3));
            Param(env, "skyAmbientMode", "Dynamic");

            var sky = Add(p, "GradientSky");
            Param(sky, "top", new Color(0.16f, 0.38f, 0.85f));
            Param(sky, "middle", new Color(0.62f, 0.78f, 0.95f));
            Param(sky, "bottom", new Color(0.42f, 0.42f, 0.44f));
            Param(sky, "gradientDiffusion", 1f);
            Param(sky, "exposure", 13.5f);     // sky brightness in EV, matched to the fixed exposure below

            var fog = Add(p, "Fog");
            Param(fog, "enabled", false);
            Param(fog, "enableVolumetricFog", false);
            var noClouds = Add(p, "VolumetricClouds");
            Param(noClouds, "enable", false);

            var exp = Add(p, "Exposure");
            Param(exp, "mode", "Fixed");
            Param(exp, "fixedExposure", 13f);

            // Undo the moody parts of the grade so surfaces read clearly.
            var ca = Add(p, "ColorAdjustments");
            Param(ca, "saturation", 0f);
            Param(ca, "contrast", 0f);
            Param(ca, "colorFilter", Color.white);
            var lgg = Add(p, "LiftGammaGain");
            Param(lgg, "lift", new Vector4(1f, 1f, 1f, 0f));
            Param(lgg, "gamma", new Vector4(1f, 1f, 1f, 0f));
            Param(lgg, "gain", new Vector4(1f, 1f, 1f, 0f));
            var vig = Add(p, "Vignette");
            Param(vig, "intensity", 0.2f);

            // Full indirect light everywhere (the tunnel volume normally darkens its interior).
            var ind = Add(p, "IndirectLightingController");
            Param(ind, "indirectDiffuseLightingMultiplier", 1f);
            Param(ind, "reflectionLightingMultiplier", 1f);
        });

        public static VolumeProfile LowQuality() => Build("LowQuality", p =>
        {
            var fog = Add(p, "Fog");
            Param(fog, "enableVolumetricFog", false);
            var clouds = Add(p, "VolumetricClouds");
            Param(clouds, "enable", false);
            var ao = Add(p, "ScreenSpaceAmbientOcclusion");
            Param(ao, "intensity", 0f);
            var cs = Add(p, "ContactShadows");
            Param(cs, "enable", false);
        });

        /// <summary>The colour pipeline shared by both zones; night is colder, darker and heavier.</summary>
        static void Grade(VolumeProfile p, bool night)
        {
            var tm = Add(p, "Tonemapping");
            Param(tm, "mode", "ACES");

            var ca = Add(p, "ColorAdjustments");
            Param(ca, "saturation", night ? -35f : -25f);
            Param(ca, "contrast", night ? 18f : 14f);
            Param(ca, "colorFilter", new Color(1f, 1f, 0.98f));       // night uses the storm's grade: no teal cast

            // Lift: shadows toward teal-green and slightly crushed. Gamma: midtones toward olive.
            var lgg = Add(p, "LiftGammaGain");
            // Kept subtle: these colours are applied as offsets from their luminance, so a few percent
            // already reads as a strong cast (the first version turned everything green).
            Param(lgg, "lift", new Vector4(0.99f, 1.0f, 1.01f, -0.03f));
            Param(lgg, "gamma", new Vector4(1.01f, 1.0f, 0.985f, night ? -0.01f : 0f));
            Param(lgg, "gain", new Vector4(1f, 1f, 1f, 0f));

            var bloom = Add(p, "Bloom");
            Param(bloom, "intensity", night ? 0.28f : 0.18f);
            Param(bloom, "scatter", night ? 0.7f : 0.65f);
            Param(bloom, "threshold", night ? 1.0f : 1.0f);
            Param(bloom, "tint", night ? new Color(0.97f, 0.98f, 1f) : new Color(1f, 0.88f, 0.84f));
            Param(bloom, "highQualityFiltering", true);

            var vig = Add(p, "Vignette");
            Param(vig, "intensity", night ? 0.36f : 0.38f);
            Param(vig, "smoothness", 0.45f);
            Param(vig, "color", Color.black);

            var grain = Add(p, "FilmGrain");
            Param(grain, "type", "Thin1");
            Param(grain, "intensity", night ? 0.3f : 0.22f);
            Param(grain, "response", 0.8f);

            var chroma = Add(p, "ChromaticAberration");
            Param(chroma, "intensity", 0.08f);

            var mb = Add(p, "MotionBlur");
            Param(mb, "intensity", 0.45f);
            Param(mb, "maximumVelocity", 220f);
            Param(mb, "minimumVelocity", 2f);
            Param(mb, "cameraRotationVelocityClamp", 0.08f); // keep fast mouse flicks readable

            var ld = Add(p, "LensDistortion");
            Param(ld, "intensity", 0.12f);                    // positive = slight barrel
            Param(ld, "scale", 1.0f);

            var dof = Add(p, "DepthOfField");
            Param(dof, "focusMode", "Off");
        }

        // ================================================================== Plumbing

        static VolumeProfile Build(string name, Action<VolumeProfile> fill)
        {
            System.IO.Directory.CreateDirectory(Folder);
            string path = Folder + "/" + name + ".asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }
            else
            {
                // Rebuild in place so scenes keep their reference.
                foreach (var c in profile.components.ToArray())
                    if (c != null) UnityEngine.Object.DestroyImmediate(c, true);
                profile.components.Clear();
            }
            fill(profile);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        static VolumeComponent Add(VolumeProfile p, string typeName)
        {
            Type t = HdrpBridge.FindType(Ns + typeName);
            if (t == null)
            {
                HdrpBridge.WarnOnce("vc:" + typeName, $"[UrbanJump] Volume component '{typeName}' not found in this HDRP version; skipped.");
                return null;
            }
            VolumeComponent c = p.Add(t, false);
            c.name = typeName;
            AssetDatabase.AddObjectToAsset(c, p);
            return c;
        }

        /// <summary>Sets a volume parameter by field name and enables its override checkbox.</summary>
        static void Param(VolumeComponent c, string field, object value)
        {
            if (c == null) return;
            FieldInfo f = c.GetType().GetField(field, BindingFlags.Public | BindingFlags.Instance);
            if (f == null || !(f.GetValue(c) is VolumeParameter param))
            {
                HdrpBridge.WarnOnce(c.GetType().Name + "." + field, $"[UrbanJump] {c.GetType().Name}.{field} not found; set it by hand on the profile if you want it.");
                return;
            }
            PropertyInfo vp = param.GetType().GetProperty("value", BindingFlags.Public | BindingFlags.Instance);
            object v = value;
            Type target = vp?.PropertyType;
            try
            {
                if (target == null) throw new Exception("no value property");
                if (target.IsEnum) v = value is string s ? Enum.Parse(target, s, true) : Enum.ToObject(target, value);
                else if (target == typeof(float) && !(value is float)) v = Convert.ToSingle(value);
                else if (target == typeof(int) && !(value is int)) v = Convert.ToInt32(value);
                else if (target == typeof(Vector4) && value is Color col) v = (Vector4)col;
                vp.SetValue(param, v);
                param.overrideState = true;
            }
            catch (Exception e)
            {
                HdrpBridge.WarnOnce(c.GetType().Name + "." + field, $"[UrbanJump] Could not set {c.GetType().Name}.{field}: {e.InnerException?.Message ?? e.Message}");
            }
        }

        /// <summary>The VisualEnvironment sky id of a sky type (read from its SkyUniqueID attribute).</summary>
        static int SkyId(string skyTypeName, int fallback)
        {
            Type sky = HdrpBridge.FindType(Ns + skyTypeName);
            if (sky != null)
            {
                foreach (object attr in sky.GetCustomAttributes(true))
                {
                    if (attr.GetType().Name != "SkyUniqueID") continue;
                    object id = attr.GetType().GetField("uniqueID")?.GetValue(attr);
                    if (id is int i) return i;
                }
            }
            return fallback;
        }
    }
}
