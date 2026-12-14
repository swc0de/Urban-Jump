using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace UrbanJump.EditorTools
{
    /// <summary>
    /// One-click project setup. Menu: Urban Jump >
    ///   1. Setup Project          physics layers, linear colour space, HDRP asset check
    ///   2. Generate Assets        textures, materials, volume profiles, MovementSettings
    ///   3. Build Test Course      grey-box movement test scene
    ///   4. Build Level 1          the full level scene
    ///   Build Everything          all of the above, in order
    ///   Rebuild Level Geometry    regenerate the level in the open scene after editing the layout code
    /// </summary>
    public static class UrbanJumpSetup
    {
        const string Root = "Assets/UrbanJump";
        const string ScenesFolder = Root + "/Scenes";
        const string GeneratedFolder = Root + "/Generated";
        const string SettingsPath = Root + "/Settings/MovementSettings.asset";

        // ================================================================== Menu

        [MenuItem("Urban Jump/Build Everything", priority = 0)]
        public static void BuildEverything()
        {
            SetupProject();
            GenerateAssets();
            BuildTestCourse();
            BuildLevel1();
            Debug.Log("[UrbanJump] Done. Level 1 is open: press Play. (R restart, F1 debug, F2 quality, G ghost)");
        }

        [MenuItem("Urban Jump/1. Setup Project", priority = 20)]
        public static void SetupProject()
        {
            EnsureLayer(GameLayers.PlayerName, 8);
            EnsureLayer(GameLayers.WallrunnableName, 9);
            EnsureLayer(GameLayers.MantleableName, 10);

            PlayerSettings.colorSpace = ColorSpace.Linear;
            EnsureHdrpAsset();
            AssetDatabase.SaveAssets();
            Debug.Log("[UrbanJump] Project setup done (layers, linear colour space, HDRP).");
        }

        [MenuItem("Urban Jump/2. Generate Assets", priority = 21)]
        public static void GenerateAssets()
        {
            try
            {
                EditorUtility.DisplayProgressBar("Urban Jump", "Board-formed concrete", 0.05f);
                var tex = new MaterialFactory.Textures { board = ProceduralTextures.BoardConcrete() };
                EditorUtility.DisplayProgressBar("Urban Jump", "Floor concrete", 0.3f);
                tex.floor = ProceduralTextures.FloorConcrete();
                EditorUtility.DisplayProgressBar("Urban Jump", "Detail, decals, metal, city", 0.5f);
                tex.detail = ProceduralTextures.DetailMap();
                tex.grime = ProceduralTextures.GrimeDecal();
                tex.damp = ProceduralTextures.DampDecal();
                tex.rust = ProceduralTextures.RustMetal();
                tex.cityWindows = ProceduralTextures.CityWindows();
                tex.rain = ProceduralTextures.RainStreak();
                EditorUtility.DisplayProgressBar("Urban Jump", "Photo textures (CC0)", 0.6f);
                tex.photoWallA = PhotoTextures.Load("Wall_A");
                tex.photoWallB = PhotoTextures.Load("Wall_B");
                tex.photoWallC = PhotoTextures.Load("Wall_C");
                tex.photoDark = PhotoTextures.Load("Dark");
                tex.photoFloor = PhotoTextures.Load("Floor");
                tex.photoRust = PhotoTextures.Load("Rust");
                EditorUtility.DisplayProgressBar("Urban Jump", "Large-scale stains, city facades", 0.65f);
                tex.macroWall = ProceduralTextures.MacroVariation(true);
                tex.macroFloor = ProceduralTextures.MacroVariation(false);
                tex.facade = ProceduralTextures.Facade();
                EditorUtility.DisplayProgressBar("Urban Jump", "Patches, rust, pole timber", 0.7f);
                tex.patch = ProceduralTextures.PatchDecal();
                tex.rustStreak = ProceduralTextures.RustStreakDecal();
                tex.poleWood = ProceduralTextures.PoleWood();
                EditorUtility.DisplayProgressBar("Urban Jump", "Asphalt, paving slabs", 0.72f);
                tex.asphalt = ProceduralTextures.Asphalt();
                tex.paving = ProceduralTextures.Paving();
                EditorUtility.DisplayProgressBar("Urban Jump", "Fog noise", 0.7f);
                ProceduralTextures.FogNoise3D();
                EditorUtility.DisplayProgressBar("Urban Jump", "Materials", 0.8f);
                MaterialFactory.CreateAll(tex);
                EditorUtility.DisplayProgressBar("Urban Jump", "Tower blocks (imported models)", 0.85f);
                ImportedBuildings.BuildAll();
                EditorUtility.DisplayProgressBar("Urban Jump", "Volume profiles", 0.9f);
                VolumeProfileFactory.Storm();
                VolumeProfileFactory.Night();
                VolumeProfileFactory.Tunnel();
                VolumeProfileFactory.LowQuality();
                VolumeProfileFactory.TestBright();
                GetOrCreateMovementSettings();
                AssetDatabase.SaveAssets();
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        [MenuItem("Urban Jump/3. Build Test Course Scene", priority = 22)]
        public static void BuildTestCourse() => BuildScene(LevelBuilder.Layout.TestCourse, ScenesFolder + "/TestCourse.unity");

        [MenuItem("Urban Jump/4. Build Level 1 Scene", priority = 23)]
        public static void BuildLevel1() => BuildScene(LevelBuilder.Layout.Level1, ScenesFolder + "/Level1.unity");

        [MenuItem("Urban Jump/Rebuild Level Geometry (open scene)", priority = 40)]
        public static void RebuildGeometry()
        {
            var lb = Object.FindFirstObjectByType<LevelBuilder>();
            if (lb == null) { Debug.LogError("[UrbanJump] No LevelBuilder in the open scene."); return; }
            string scene = SceneManager.GetActiveScene().name;
            BuildLevelGeometry(lb, scene);
            WireSceneReferences(lb);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        }

        // ================================================================== Scene assembly

        static void BuildScene(LevelBuilder.Layout layout, string path)
        {
            if (MaterialFactory.Load("Concrete_Wall_A") == null) GenerateAssets();
            Directory.CreateDirectory(ScenesFolder);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            bool level1 = layout == LevelBuilder.Layout.Level1;

            // ---- Key light (sun behind the storm clouds by day, moon at night; ZoneBlender drives it)
            // Same values as ZoneBlender's day defaults: high, cool and weak next to the sky, with dimmed
            // shadows, so the light reads as diffuse overcast rather than sunshine.
            Light sun = HdrpBridge.CreateLight(null, "Sun", LightType.Directional, Vector3.zero, Quaternion.Euler(52f, 160f, 0f),
                new Color(0.86f, 0.9f, 0.95f), 12000f, 0f, 0f, true);
            var sunData = HdrpBridge.AddComponent(sun.gameObject, "HDAdditionalLightData");
            HdrpBridge.Set(sunData, "angularDiameter", 1.6f);   // larger, softer sun disc
            HdrpBridge.Set(sunData, "flareSize", 2.5f);         // PBR sky halo around the disc
            HdrpBridge.Set(sunData, "flareFalloff", 5f);
            HdrpBridge.Set(sunData, "flareTint", new Color(1f, 0.78f, 0.7f));
            HdrpBridge.Set(sunData, "surfaceTint", new Color(1f, 0.85f, 0.75f));
            HdrpBridge.Set(sunData, "volumetricDimmer", 0.5f);
            HdrpBridge.Set(sunData, "shadowDimmer", 0.55f);     // overcast: faint, soft shadows
            RenderSettings.sun = sun;

            // ---- Volumes
            var storm = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfileFactory.Folder + "/Storm.asset");
            if (storm == null) storm = VolumeProfileFactory.Storm();
            var night = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfileFactory.Folder + "/Night.asset");
            var tunnel = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfileFactory.Folder + "/Tunnel.asset");
            var low = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfileFactory.Folder + "/LowQuality.asset");
            var bright = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfileFactory.Folder + "/TestBright.asset");
            if (bright == null) bright = VolumeProfileFactory.TestBright();
            var volumes = new GameObject("Volumes").transform;
            GlobalVolume(volumes, "Volume_Storm", storm, 0f, 1f);
            Volume nightVol = level1 ? GlobalVolume(volumes, "Volume_Night", night, 1f, 0f) : null;
            var lowVol = GlobalVolume(volumes, "Volume_LowQuality", low, 10f, 1f);
            lowVol.gameObject.SetActive(false);
            // Temporary clear-daylight override (F3). Highest priority so it wins over every zone.
            var brightVol = GlobalVolume(volumes, "Volume_TestBright", bright, 20f, 1f);

            // ---- Level geometry
            var lb = new GameObject("LevelBuilder").AddComponent<LevelBuilder>();
            lb.layout = layout;
            AssignMaterials(lb);
            BuildLevelGeometry(lb, Path.GetFileNameWithoutExtension(path));

            // Tunnel local volume (sized from the marker the builder leaves).
            if (level1)
            {
                Transform tb = FindDeep(lb.transform, "TunnelVolumeBounds");
                if (tb != null)
                {
                    var tv = new GameObject("Volume_Tunnel");
                    tv.transform.SetParent(volumes, false);
                    tv.transform.position = tb.position;
                    var box = tv.AddComponent<BoxCollider>();
                    box.isTrigger = true;
                    box.size = tb.localScale;
                    tv.layer = 2; // Ignore Raycast: never hit by movement probes
                    var v = tv.AddComponent<Volume>();
                    v.isGlobal = false;
                    v.priority = 2f;
                    v.blendDistance = 6f;
                    v.sharedProfile = tunnel;
                }
            }

            // ---- Local volumetric fog: the night fog sea and the rain haze down in the streets.
            var fogObjects = new List<GameObject>();
            var noise = AssetDatabase.LoadAssetAtPath<Texture3D>(ProceduralTextures.Folder + "/Fog_Noise3D.asset");
            if (level1)
            {
                fogObjects.Add(LocalFog("FogSea", new Vector3(0f, 2f, 402f), new Vector3(700f, 44f, 395f), new Color(0.82f, 0.83f, 0.85f), 5f, noise,
                    new Vector3(0.012f, 0.004f, 0.02f), new Vector3(22f, 2f, 14f), new Vector3(0.02f, 0.4f, 0.02f)));
                fogObjects.Add(LocalFog("StreetHaze", new Vector3(0f, 9f, -45f), new Vector3(1000f, 22f, 500f), new Color(0.8f, 0.83f, 0.85f), 35f, noise,
                    new Vector3(0.006f, 0f, 0.01f), new Vector3(30f, 1.5f, 16f), new Vector3(0.02f, 0.5f, 0.02f)));
            }

            // ---- Player rig + systems
            var settings = GetOrCreateMovementSettings();
            Transform spawn = FindDeep(lb.transform, "SpawnPoint");
            var rig = CreatePlayer(settings, spawn != null ? spawn : null);

            var game = new GameObject("Game");
            var boot = game.AddComponent<GameBootstrap>();
            boot.input = rig.input;
            boot.lowQualityVolume = lowVol.gameObject;
            boot.volumetricObjects = fogObjects.ToArray();

            var timer = game.AddComponent<SpeedrunTimer>();
            timer.input = rig.input;
            timer.levelId = level1 ? "Level1" : "TestCourse";

            var ghost = game.AddComponent<GhostReplay>();
            ghost.player = rig.motor;
            ghost.cameraFeel = rig.feel;
            ghost.timer = timer;
            ghost.ghostMaterial = MaterialFactory.Load("Ghost");

            var cps = game.AddComponent<CheckpointSystem>();
            cps.player = rig.motor;
            cps.timer = timer;
            cps.ghost = ghost;
            cps.startPoint = spawn;
            cps.killHeight = level1 ? 15f : -20f;

            var dbg = game.AddComponent<DebugOverlay>();
            dbg.motor = rig.motor;
            dbg.cameraFeel = rig.feel;
            dbg.bootstrap = boot;

            // Drives the key light, rain and lightning (and in Level 1 the storm -> night blend) and the F3 test lighting.
            var blender = game.AddComponent<ZoneBlender>();
            blender.player = rig.motor.transform;
            blender.tunnelStart = level1 ? FindDeep(lb.transform, "TunnelStart") : null;
            blender.tunnelEnd = level1 ? FindDeep(lb.transform, "TunnelEnd") : null;
            blender.nightVolume = nightVol;
            blender.keyLight = sun;
            blender.brightVolume = brightVol;
            blender.rain = CreateRain();
            boot.zoneBlender = blender;

            var audio = game.AddComponent<GameAudio>();
            audio.motor = rig.motor;
            audio.cameraFeel = rig.feel;
            audio.zoneBlender = blender;
            audio.timer = timer;
            audio.checkpoints = cps;
            AssignRecordedAudio(audio);

            WireSceneReferences(lb);

            EditorSceneManager.SaveScene(scene, path);
            AddToBuildSettings(path);
            Debug.Log($"[UrbanJump] Built {path}");
        }

        /// <summary>
        /// Rain: thin stretched streaks emitted from a 44 x 44 m box that ZoneBlender keeps 14 m above
        /// (and slightly ahead of) the player. World-space simulation so streaks don't swing with the camera.
        /// </summary>
        static ParticleSystem CreateRain()
        {
            var go = new GameObject("Rain");
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;                 // ZoneBlender starts it (not in the tunnel, not in test lighting)
            main.duration = 5f;
            main.startLifetime = 1.3f;
            main.startSpeed = 0f;                     // motion comes from the world-space velocity module below
            main.startSize = 0.014f;
            main.startColor = Color.white;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 6000;

            var emission = ps.emission;
            emission.rateOverTime = 3500f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(44f, 1f, 44f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(1.5f, 3f);     // wind from the left
            vel.y = new ParticleSystem.MinMaxCurve(-24f, -20f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.5f, 0.5f);

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.lengthScale = 1f;
            r.velocityScale = 0.022f;                 // ~0.5 m streaks at 22 m/s
            r.cameraVelocityScale = 0f;
            r.sharedMaterial = MaterialFactory.Load("Rain");
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        static Volume GlobalVolume(Transform parent, string name, VolumeProfile profile, float priority, float weight)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<Volume>();
            v.isGlobal = true;
            v.priority = priority;
            v.weight = weight;
            v.sharedProfile = profile;
            return v;
        }

        static GameObject LocalFog(string name, Vector3 center, Vector3 size, Color albedo, float meanFreePath, Texture3D mask, Vector3 scroll, Vector3 tiling, Vector3 fade)
        {
            var go = new GameObject(name);
            go.transform.position = center;
            Component fog = HdrpBridge.AddComponent(go, "LocalVolumetricFog");
            if (fog == null) return go;
            HdrpBridge.SetInStruct(fog, "parameters", "albedo", albedo);
            HdrpBridge.SetInStruct(fog, "parameters", "meanFreePath", meanFreePath);
            HdrpBridge.SetInStruct(fog, "parameters", "size", size);
            HdrpBridge.SetInStruct(fog, "parameters", "volumeMask", mask);
            HdrpBridge.SetInStruct(fog, "parameters", "textureScrollingSpeed", scroll);
            HdrpBridge.SetInStruct(fog, "parameters", "textureTiling", tiling);
            HdrpBridge.SetInStruct(fog, "parameters", "positiveFade", fade);
            HdrpBridge.SetInStruct(fog, "parameters", "negativeFade", new Vector3(fade.x, 0f, fade.z));
            HdrpBridge.SetInStruct(fog, "parameters", "distanceFadeStart", 350f);
            HdrpBridge.SetInStruct(fog, "parameters", "distanceFadeEnd", 700f);
            return go;
        }

        struct Rig
        {
            public PlayerMotor motor;
            public PlayerInputHandler input;
            public CameraFeel feel;
        }

        static Rig CreatePlayer(MovementSettings settings, Transform spawn)
        {
            int playerLayer = Mathf.Max(0, LayerMask.NameToLayer(GameLayers.PlayerName));
            var player = new GameObject("Player") { layer = playerLayer };
            if (spawn != null) player.transform.SetPositionAndRotation(spawn.position, spawn.rotation);
            player.AddComponent<CharacterController>();
            var input = player.AddComponent<PlayerInputHandler>();
            var motor = player.AddComponent<PlayerMotor>();
            player.AddComponent<SlideModule>();
            player.AddComponent<WallRunModule>();
            player.AddComponent<MantleModule>();
            motor.settings = settings;

            var rigGO = new GameObject("CameraRig");
            var feel = rigGO.AddComponent<CameraFeel>();
            var pitch = new GameObject("Pitch").transform;
            pitch.SetParent(rigGO.transform, false);
            var fx = new GameObject("Effects").transform;
            fx.SetParent(pitch, false);
            var camGO = new GameObject("Main Camera") { tag = "MainCamera" };
            camGO.transform.SetParent(fx, false);
            var cam = camGO.AddComponent<Camera>();
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 4000f;
            camGO.AddComponent<AudioListener>();
            Component camData = HdrpBridge.AddComponent(camGO, "HDAdditionalCameraData");
            HdrpBridge.Set(camData, "antialiasing", "TemporalAntialiasing");

            feel.motor = motor;
            feel.pitchPivot = pitch;
            feel.effectsPivot = fx;
            feel.cam = cam;
            motor.cameraFeel = feel;
            if (spawn != null) rigGO.transform.position = spawn.position + Vector3.up * settings.standingEyeHeight;

            var armsGO = new GameObject("FPArms");
            armsGO.transform.SetParent(camGO.transform, false);
            var arms = armsGO.AddComponent<FPArms>();
            arms.motor = motor;
            arms.cameraFeel = feel;
            arms.sleeveMaterial = MaterialFactory.Load("Arms_Sleeve");
            arms.skinMaterial = MaterialFactory.Load("Arms_Skin");

            return new Rig { motor = motor, input = input, feel = feel };
        }

        static void AssignMaterials(LevelBuilder lb)
        {
            lb.concreteWall = System.Array.ConvertAll(MaterialFactory.WallNames, MaterialFactory.Load);
            lb.concreteFloor = MaterialFactory.Load("Concrete_Floor");
            lb.concreteDark = MaterialFactory.Load("Concrete_Dark");
            lb.metalRust = MaterialFactory.Load("Metal_Rust");
            lb.sodiumLamp = MaterialFactory.Load("Lamp_Sodium");
            lb.floodLamp = MaterialFactory.Load("Lamp_Flood");
            lb.tunnelLampWarm = MaterialFactory.Load("Lamp_TunnelWarm");
            lb.tunnelLampCold = MaterialFactory.Load("Lamp_TunnelCold");
            lb.windowGlass = MaterialFactory.Load("Window_Glass");
            lb.cityTower = MaterialFactory.Load("City_Tower");
            lb.fanMetal = MaterialFactory.Load("Metal_Fan");
            lb.cable = MaterialFactory.Load("Cable");
            lb.grimeDecal = MaterialFactory.Load("Decal_Grime");
            lb.dampDecal = MaterialFactory.Load("Decal_Damp");
            lb.patchDarkDecal = MaterialFactory.Load("Decal_PatchDark");
            lb.patchLightDecal = MaterialFactory.Load("Decal_PatchLight");
            lb.rustStreakDecal = MaterialFactory.Load("Decal_RustStreak");
            lb.poleWood = MaterialFactory.Load("Pole_Wood");
            lb.ceramic = MaterialFactory.Load("Insulator_Ceramic");
            lb.galvanized = MaterialFactory.Load("Metal_Galvanized");
            lb.asphalt = MaterialFactory.Load("Asphalt_Wet");
            lb.paving = MaterialFactory.Load("Paving_Slabs");
            lb.roadPaint = MaterialFactory.Load("Road_Paint");
            lb.roadPaintYellow = MaterialFactory.Load("Road_PaintYellow");
            lb.filamentBulb = MaterialFactory.Load("Lamp_Filament");
            lb.lampIron = MaterialFactory.Load("Iron_Painted");
            lb.signalRed = MaterialFactory.Load("Lamp_SignalRed");
            lb.signalAmber = MaterialFactory.Load("Lamp_SignalAmber");
            lb.signalGreen = MaterialFactory.Load("Lamp_SignalGreen");
            lb.buildingStyles = ImportedBuildings.Styles();
            lb.props = ImportedBuildings.Props();
            lb.crackedDecal = ImportedBuildings.CrackedDecal();
        }

        /// <summary>Builds the geometry and stores every generated mesh inside one asset per scene.</summary>
        static void BuildLevelGeometry(LevelBuilder lb, string sceneName)
        {
            Directory.CreateDirectory(GeneratedFolder);
            string meshPath = $"{GeneratedFolder}/{sceneName}_Meshes.asset";
            AssetDatabase.DeleteAsset(meshPath);
            var container = new Mesh { name = sceneName + "_Meshes" };
            AssetDatabase.CreateAsset(container, meshPath);
            var used = new HashSet<string>();
            lb.meshSink = m =>
            {
                string n = m.name;
                int k = 1;
                while (!used.Add(n)) n = m.name + "_" + (k++);
                m.name = n;
                AssetDatabase.AddObjectToAsset(m, container);
                return m;
            };

            lb.Clear();
            lb.Build();
            lb.meshSink = null;
            AssetDatabase.SaveAssets();
        }

        /// <summary>Hooks up references that point into the generated level (fan airflow -> player).</summary>
        const string AudioFolder = "Assets/UrbanJump/Audio";

        /// <summary>
        /// Hooks the CC0 recordings in Assets/UrbanJump/Audio into GameAudio. Anything missing
        /// stays empty and GameAudio falls back to its synthesised version.
        /// </summary>
        static void AssignRecordedAudio(GameAudio audio)
        {
            // Long ambience and thunder stay compressed in memory (they'd be tens of MB as raw PCM);
            // short one-shots keep Unity's default (decompressed, for zero-latency playback).
            foreach (string folder in new[] { AudioFolder + "/Ambience", AudioFolder + "/Thunder" })
                if (AssetDatabase.IsValidFolder(folder))
                    foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { folder }))
                        KeepCompressed(AssetDatabase.GUIDToAssetPath(guid));
            KeepCompressed(AudioFolder + "/FanLoop.ogg");

            audio.footstepClips = LoadClips(AudioFolder + "/Footsteps");
            audio.breathClips = LoadClips(AudioFolder + "/Breath");
            audio.checkpointClip = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioFolder + "/Checkpoint.ogg");
            audio.fanLoop = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioFolder + "/FanLoop.ogg");
            audio.jumpClips = LoadClips(AudioFolder + "/Movement", "Jump_");
            audio.landThud = LoadClip("Movement/LandThud.ogg");
            audio.ledgeGrab = LoadClip("Movement/LedgeGrab.ogg");
            audio.slideStart = LoadClip("Movement/SlideStart.ogg");
            audio.slideLoop = LoadClip("Movement/SlideLoop.ogg");
            audio.wallRunLoop = LoadClip("Movement/WallRunLoop.ogg");
            audio.windLoop = LoadClip("Ambience/WindLoop.ogg");
            audio.rainLoop = LoadClip("Ambience/RainLoop.ogg");
            audio.thunderClips = LoadClips(AudioFolder + "/Thunder");
            if (audio.footstepClips.Length == 0 || audio.breathClips.Length == 0 || audio.checkpointClip == null || audio.fanLoop == null
                || audio.jumpClips.Length == 0 || audio.landThud == null || audio.ledgeGrab == null || audio.slideStart == null
                || audio.slideLoop == null || audio.wallRunLoop == null || audio.windLoop == null || audio.rainLoop == null
                || audio.thunderClips.Length == 0)
                Debug.LogWarning("[UrbanJump] Some recorded sounds are missing from " + AudioFolder +
                                 " (copy that folder from the download). Synthesised sounds are used instead.");
        }

        static void KeepCompressed(string path)
        {
            if (!(AssetImporter.GetAtPath(path) is AudioImporter importer)) return;
            var settings = importer.defaultSampleSettings;
            if (settings.loadType == AudioClipLoadType.CompressedInMemory && importer.loadInBackground) return;
            settings.loadType = AudioClipLoadType.CompressedInMemory;
            importer.defaultSampleSettings = settings;
            importer.loadInBackground = true;
            importer.SaveAndReimport();
        }

        static AudioClip LoadClip(string relativePath) => AssetDatabase.LoadAssetAtPath<AudioClip>(AudioFolder + "/" + relativePath);

        /// <summary>Every clip in <paramref name="folder"/> (optionally only names starting with <paramref name="prefix"/>), sorted by name.</summary>
        static AudioClip[] LoadClips(string folder, string prefix = null)
        {
            var clips = new List<AudioClip>();
            if (!AssetDatabase.IsValidFolder(folder)) return clips.ToArray();
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { folder }))
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(guid));
                if (clip != null && (prefix == null || clip.name.StartsWith(prefix))) clips.Add(clip);
            }
            clips.Sort((x, y) => string.CompareOrdinal(x.name, y.name));
            return clips.ToArray();
        }

        static void WireSceneReferences(LevelBuilder lb)
        {
            var motor = Object.FindFirstObjectByType<PlayerMotor>();
            foreach (var fan in lb.GetComponentsInChildren<RotatingFan>(true)) fan.player = motor;
            var cps = Object.FindFirstObjectByType<CheckpointSystem>();
            if (cps != null && cps.startPoint == null) cps.startPoint = FindDeep(lb.transform, "SpawnPoint");
        }

        // ================================================================== Project plumbing

        static MovementSettings GetOrCreateMovementSettings()
        {
            var s = AssetDatabase.LoadAssetAtPath<MovementSettings>(SettingsPath);
            if (s != null) return s; // never overwrite your tuning
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath));
            s = ScriptableObject.CreateInstance<MovementSettings>();
            AssetDatabase.CreateAsset(s, SettingsPath);
            AssetDatabase.SaveAssets();
            return s;
        }

        static void EnsureLayer(string name, int preferred)
        {
            if (LayerMask.NameToLayer(name) >= 0) return;
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (assets == null || assets.Length == 0) return;
            var so = new SerializedObject(assets[0]);
            SerializedProperty layers = so.FindProperty("layers");
            int slot = -1;
            if (string.IsNullOrEmpty(layers.GetArrayElementAtIndex(preferred).stringValue)) slot = preferred;
            for (int i = 8; i < 32 && slot < 0; i++)
                if (string.IsNullOrEmpty(layers.GetArrayElementAtIndex(i).stringValue)) slot = i;
            if (slot < 0) { Debug.LogError($"[UrbanJump] No free layer slot for '{name}'."); return; }
            layers.GetArrayElementAtIndex(slot).stringValue = name;
            so.ApplyModifiedProperties();
        }

        /// <summary>
        /// Makes sure an HDRP asset is assigned. If none is, creates one with volumetrics, decals and
        /// SSAO enabled. Running Window > Rendering > HDRP Wizard > "Fix All" afterwards is still
        /// recommended: it also creates HDRP's global settings and default volume.
        /// </summary>
        static void EnsureHdrpAsset()
        {
            var type = HdrpBridge.FindType(HdrpBridge.Ns + "HDRenderPipelineAsset");
            if (type == null)
            {
                Debug.LogError("[UrbanJump] HDRP package not found. Check Packages/manifest.json.");
                return;
            }
            RenderPipelineAsset current = GraphicsSettings.defaultRenderPipeline;
            if (current == null || !type.IsInstanceOfType(current))
            {
                string path = Root + "/Settings/HDRPAsset.asset";
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var asset = AssetDatabase.LoadAssetAtPath(path, type) as RenderPipelineAsset;
                if (asset == null)
                {
                    asset = (RenderPipelineAsset)ScriptableObject.CreateInstance(type);
                    AssetDatabase.CreateAsset(asset, path);
                }
                GraphicsSettings.defaultRenderPipeline = asset;
                for (int i = 0; i < QualitySettings.names.Length; i++)
                {
                    QualitySettings.SetQualityLevel(i, false);
                    QualitySettings.renderPipeline = asset;
                }
                current = asset;
                Debug.Log("[UrbanJump] Created and assigned an HDRP asset. Run Window > Rendering > HDRP Wizard > Fix All once.");
            }

            // Turn on the features this project relies on.
            foreach (string feature in new[] { "supportVolumetrics", "supportVolumetricClouds", "supportDecals", "supportSSAO", "supportMotionVectors" })
                HdrpBridge.SetInStruct(current, "m_RenderPipelineSettings", feature, true);
            EditorUtility.SetDirty(current);
        }

        static void AddToBuildSettings(string path)
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (list.Exists(s => s.path == path)) return;
            if (path.EndsWith("Level1.unity")) list.Insert(0, new EditorBuildSettingsScene(path, true));
            else list.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var r = FindDeep(root.GetChild(i), name);
                if (r != null) return r;
            }
            return null;
        }
    }
}
