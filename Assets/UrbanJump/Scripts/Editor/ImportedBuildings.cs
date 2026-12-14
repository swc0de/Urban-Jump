using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace UrbanJump.EditorTools
{
    /// <summary>
    /// Loads the CC-BY models in Assets/UrbanJump/Models (see its CREDITS.md) for the street-level city.
    ///
    /// Tower blocks (Panel, Tower, Slab): each was converted offline to real scale (2.85 m storeys)
    /// and cut into a 3 x 3 grid of pieces: ground / middle / roof storeys by start / middle / end
    /// bays. The cuts sit exactly on the facade's repeat (two storeys high, one bay wide), so stacking
    /// extra copies of the middle pieces makes a building taller and longer while every window, door
    /// and balcony stays its real size.
    ///
    /// Props (Poles, Sidewalk, Barriers, Dwellings): each piece is one ready-made prop, pivoted for
    /// placement (poles on the mast at ground level, paving slabs on their top surface, everything
    /// else centred on its footprint with its base at y = 0). Poles also carry wire anchor points.
    ///
    /// Cracked: a decal baked from a 3D scan of broken concrete (albedo with alpha + normal map).
    ///
    /// File format (UJB2, little endian, gzip-compressed), written by the converter:
    ///   "UJB2", float storeyPitch, float bayPitch (along local X; 0 = no bays),
    ///   int materialCount, per material:
    ///       string name, string baseTexture, string normalTexture, float4 colour, float metallic,
    ///       float smoothness, byte doubleSided, byte glass, byte alphaMode (0 opaque, 1 cutout, 2 blend),
    ///       float alphaCutoff
    ///   int pieceCount, per piece:
    ///       string name, byte row, byte column, int anchorCount, float3[] anchors,
    ///       int vertexCount, float3[] positions, float3[] normals, float2[] uvs,
    ///       int subMeshCount, per sub-mesh: int material, int indexCount, int[] indices
    ///   (strings are int byte length + UTF-8; positions already in Unity's coordinate system)
    /// </summary>
    public static class ImportedBuildings
    {
        public const string Folder = "Assets/UrbanJump/Models";
        const string MeshAsset = "Assets/UrbanJump/Generated/Imported_Meshes.asset";

        /// <summary>Which variants to build: model, extra bays (1 = original), stacked storey pairs (1 = original).</summary>
        static readonly (string model, int bays, int storeys)[] Variants =
        {
            ("Panel", 1, 1),   // 35 m long, 11 storeys
            ("Panel", 2, 3),   // 41 m, 15 storeys
            ("Panel", 3, 5),   // 48 m, 19 storeys
            ("Tower", 1, 1),   // 17 storeys
            ("Tower", 1, 4),   // 23 storeys
            ("Tower", 1, 6),   // 27 storeys
            ("Slab", 1, 1),    // 52 m long, 19 storeys
            ("Slab", 1, 3),    // 52 m, 23 storeys
            ("Slab", 2, 2),    // 69 m, 21 storeys
        };

        static readonly string[] PropSets = { "Poles", "Sidewalk", "Barriers", "Dwellings", "People", "Traffic", "Dumpster", "Cars", "Trees" };

        class MatInfo
        {
            public string name, tex, normal;
            public Color col;
            public float metallic, smooth, cutoff;
            public bool doubleSided, glass;
            public int alphaMode;
        }

        class Piece
        {
            public string name;
            public int row, col;
            public Vector3[] anchors, pos, nrm;
            public Vector2[] uv;
            public List<(int mat, int[] idx)> subs = new List<(int, int[])>();
        }

        class Model { public string name; public float pitchY, pitchL; public MatInfo[] mats; public List<Piece> pieces = new List<Piece>(); }

        static LevelBuilder.BuildingStyle[] _styles;
        static LevelBuilder.PropModel[] _props;
        static Material _cracked;

        /// <summary>The building variants, built once per editor session (Generate Assets rebuilds them).</summary>
        public static LevelBuilder.BuildingStyle[] Styles()
        {
            if (!Fresh()) BuildAll();
            return _styles;
        }

        /// <summary>The props (poles, paving slabs, barriers, dwellings), built with the buildings.</summary>
        public static LevelBuilder.PropModel[] Props()
        {
            if (!Fresh()) BuildAll();
            return _props;
        }

        /// <summary>Decal of broken, cracked concrete baked from a 3D scan (null if missing).</summary>
        public static Material CrackedDecal()
        {
            if (!Fresh()) BuildAll();
            return _cracked;
        }

        static bool Fresh() =>
            _styles != null && _props != null &&
            Array.TrueForAll(_styles, s => s.mesh != null) && Array.TrueForAll(_props, p => p.mesh != null);

        /// <summary>Builds every building variant and prop (meshes saved in one asset).</summary>
        public static void BuildAll()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(MeshAsset));
            AssetDatabase.DeleteAsset("Assets/UrbanJump/Generated/Buildings_Meshes.asset");   // older layout
            AssetDatabase.DeleteAsset(MeshAsset);
            var container = new Mesh { name = "Imported_Meshes" };
            AssetDatabase.CreateAsset(container, MeshAsset);

            _styles = BuildVariants(container);
            _props = BuildProps(container);
            _cracked = BuildCracked();
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ Buildings

        static LevelBuilder.BuildingStyle[] BuildVariants(Mesh container)
        {
            var models = new Dictionary<string, Model>();
            var materials = new Dictionary<string, (Material[] mats, int[] map)>();
            foreach (var v in Variants)
            {
                if (models.ContainsKey(v.model)) continue;
                var m = Load(v.model);
                if (m == null)
                {
                    Debug.LogWarning($"[UrbanJump] Building model '{v.model}' is missing from {Folder}: its variants are skipped.");
                    continue;
                }
                models[v.model] = m;
                materials[v.model] = CreateMaterials(m);
            }

            var styles = new List<LevelBuilder.BuildingStyle>();
            foreach (var v in Variants)
            {
                if (!models.TryGetValue(v.model, out Model model)) continue;
                var (mats, map) = materials[v.model];
                var (mesh, subMats, bounds) = Assemble(model, model.pieces, v.bays, v.storeys, mats, map, true);
                mesh.name = $"Bld_{model.name}_{v.bays}x{v.storeys}";
                AssetDatabase.AddObjectToAsset(mesh, container);
                styles.Add(new LevelBuilder.BuildingStyle
                {
                    name = mesh.name,
                    mesh = mesh,
                    materials = subMats,
                    footprint = new Vector2(bounds.size.x, bounds.size.z),
                    height = bounds.size.y,
                });
            }
            return styles.ToArray();
        }

        // ------------------------------------------------------------------ Props

        static LevelBuilder.PropModel[] BuildProps(Mesh container)
        {
            var props = new List<LevelBuilder.PropModel>();
            foreach (string set in PropSets)
            {
                var model = Load(set);
                if (model == null)
                {
                    Debug.LogWarning($"[UrbanJump] Prop set '{set}' is missing from {Folder}: those props are skipped.");
                    continue;
                }
                var (mats, map) = CreateMaterials(model);
                foreach (var pc in model.pieces)
                {
                    var (mesh, subMats, bounds) = Assemble(model, new List<Piece> { pc }, 1, 1, mats, map, false);
                    mesh.name = "Prop_" + pc.name;
                    AssetDatabase.AddObjectToAsset(mesh, container);
                    props.Add(new LevelBuilder.PropModel
                    {
                        name = pc.name,
                        mesh = mesh,
                        materials = subMats,
                        bounds = bounds,
                        anchors = pc.anchors,
                    });
                }
            }
            return props.ToArray();
        }

        static Material BuildCracked()
        {
            string albedo = $"{Folder}/Cracked/Cracked_Albedo.png", normal = $"{Folder}/Cracked/Cracked_Normal.jpg";
            if (!File.Exists(albedo) || !File.Exists(normal)) return null;
            ConfigureTexture(albedo, false, true, 2048);
            ConfigureTexture(normal, true, false, 2048);
            var a = AssetDatabase.LoadAssetAtPath<Texture2D>(albedo);
            var n = AssetDatabase.LoadAssetAtPath<Texture2D>(normal);
            return a != null && n != null ? MaterialFactory.DecalWithNormal("Decal_Cracked", a, n) : null;
        }

        // ------------------------------------------------------------------ Reading

        static Model Load(string name)
        {
            string path = $"{Folder}/{name}/{name}.bytes";
            if (!File.Exists(path)) return null;
            byte[] data = File.ReadAllBytes(path);
            if (data.Length > 2 && data[0] == 0x1f && data[1] == 0x8b)
            {
                using (var gz = new GZipStream(new MemoryStream(data), CompressionMode.Decompress))
                using (var ms = new MemoryStream())
                {
                    gz.CopyTo(ms);
                    data = ms.ToArray();
                }
            }
            using (var r = new BinaryReader(new MemoryStream(data)))
            {
                if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "UJB2")
                {
                    Debug.LogWarning($"[UrbanJump] {path} is not a model file this version can read (re-download the Models folder).");
                    return null;
                }
                var m = new Model { name = name, pitchY = r.ReadSingle(), pitchL = r.ReadSingle() };
                m.mats = new MatInfo[r.ReadInt32()];
                for (int i = 0; i < m.mats.Length; i++)
                {
                    m.mats[i] = new MatInfo
                    {
                        name = ReadString(r),
                        tex = ReadString(r),
                        normal = ReadString(r),
                        col = new Color(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()),
                        metallic = r.ReadSingle(),
                        smooth = r.ReadSingle(),
                        doubleSided = r.ReadByte() != 0,
                        glass = r.ReadByte() != 0,
                        alphaMode = r.ReadByte(),
                        cutoff = r.ReadSingle(),
                    };
                }
                int pieces = r.ReadInt32();
                for (int p = 0; p < pieces; p++)
                {
                    var pc = new Piece { name = ReadString(r), row = r.ReadByte(), col = r.ReadByte() };
                    pc.anchors = new Vector3[r.ReadInt32()];
                    for (int i = 0; i < pc.anchors.Length; i++) pc.anchors[i] = ReadVector3(r);
                    int n = r.ReadInt32();
                    pc.pos = new Vector3[n];
                    pc.nrm = new Vector3[n];
                    pc.uv = new Vector2[n];
                    for (int i = 0; i < n; i++) pc.pos[i] = ReadVector3(r);
                    for (int i = 0; i < n; i++) pc.nrm[i] = ReadVector3(r);
                    for (int i = 0; i < n; i++) pc.uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
                    int subs = r.ReadInt32();
                    for (int s = 0; s < subs; s++)
                    {
                        int mat = r.ReadInt32();
                        var idx = new int[r.ReadInt32()];
                        for (int i = 0; i < idx.Length; i++) idx[i] = r.ReadInt32();
                        pc.subs.Add((mat, idx));
                    }
                    m.pieces.Add(pc);
                }
                return m;
            }
        }

        static string ReadString(BinaryReader r) => Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32()));
        static Vector3 ReadVector3(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());

        // ------------------------------------------------------------------ Materials

        /// <summary>
        /// One HDRP Lit material per distinct look (the source files repeat textures across materials).
        /// Untextured black materials are windows: they become dark, glossy glass.
        /// Returns the materials and a map from the file's material index to the merged one.
        /// </summary>
        static (Material[], int[]) CreateMaterials(Model model)
        {
            var keys = new List<string>();
            var map = new int[model.mats.Length];
            var mats = new List<Material>();
            for (int i = 0; i < model.mats.Length; i++)
            {
                var mi = model.mats[i];
                bool glass = mi.glass || (string.IsNullOrEmpty(mi.tex) && mi.col.maxColorComponent < 0.05f);
                string key = glass ? "Glass"
                    : string.IsNullOrEmpty(mi.tex) ? "Plain_" + ColorUtility.ToHtmlStringRGB(mi.col)
                    : Path.GetFileNameWithoutExtension(mi.tex) + (mi.alphaMode != 0 ? "_A" + mi.alphaMode : "");
                int k = keys.IndexOf(key);
                if (k < 0)
                {
                    k = keys.Count;
                    keys.Add(key);
                    Texture2D tex = null, nrm = null;
                    if (!glass && !string.IsNullOrEmpty(mi.tex))
                    {
                        string p = $"{Folder}/{model.name}/{mi.tex}";
                        ConfigureTexture(p, false, mi.alphaMode != 0, 1024);
                        tex = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
                    }
                    if (!glass && !string.IsNullOrEmpty(mi.normal))
                    {
                        string p = $"{Folder}/{model.name}/{mi.normal}";
                        ConfigureTexture(p, true, false, 1024);
                        nrm = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
                    }
                    mats.Add(MaterialFactory.Imported($"Imp_{model.name}_{key}", tex, nrm, mi.col, mi.metallic, mi.smooth,
                        mi.doubleSided, glass, mi.alphaMode, mi.cutoff));
                }
                map[i] = k;
            }
            return (mats.ToArray(), map);
        }

        static void ConfigureTexture(string path, bool normalMap, bool alpha, int maxSize)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) return;
            var type = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
            var alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            if (ti.textureType == type && ti.sRGBTexture == !normalMap && ti.alphaSource == alphaSource && ti.alphaIsTransparency == alpha
                && ti.mipmapEnabled && ti.maxTextureSize == maxSize && ti.anisoLevel == 4) return;
            ti.textureType = type;
            ti.sRGBTexture = !normalMap;
            ti.alphaSource = alphaSource;
            ti.alphaIsTransparency = alpha;
            ti.mipmapEnabled = true;
            ti.maxTextureSize = maxSize;
            ti.anisoLevel = 4;
            ti.SaveAndReimport();
        }

        // ------------------------------------------------------------------ Assembly

        /// <summary>
        /// Builds one mesh from pieces. For buildings the middle row is repeated <paramref name="storeys"/>
        /// times and the middle column <paramref name="bays"/> times, with the roof / end pieces moved
        /// out to match, then the result is centred on its footprint with the ground at y = 0 (long side
        /// along local X). Props keep the pivot they were exported with.
        /// </summary>
        static (Mesh, Material[], Bounds) Assemble(Model model, List<Piece> pieces, int bays, int storeys, Material[] mats, int[] map, bool recentre)
        {
            var pos = new List<Vector3>();
            var nrm = new List<Vector3>();
            var uv = new List<Vector2>();
            var tris = new List<int>[mats.Length];
            for (int i = 0; i < tris.Length; i++) tris[i] = new List<int>();

            if (model.pitchL == 0f) bays = 1;
            foreach (var pc in pieces)
            {
                int ny = pc.row == 1 ? storeys : 1;
                int nl = pc.col == 1 ? bays : 1;
                for (int a = 0; a < ny; a++)
                for (int b = 0; b < nl; b++)
                {
                    float oy = (pc.row == 1 ? a : pc.row == 2 ? storeys - 1 : 0) * model.pitchY;
                    float ol = (pc.col == 1 ? b : pc.col == 2 ? bays - 1 : 0) * model.pitchL;
                    var off = new Vector3(ol, oy, 0f);
                    int baseIndex = pos.Count;
                    for (int i = 0; i < pc.pos.Length; i++)
                    {
                        pos.Add(pc.pos[i] + off);
                        nrm.Add(pc.nrm[i]);
                        uv.Add(pc.uv[i]);
                    }
                    foreach (var (mat, idx) in pc.subs)
                    {
                        var t = tris[map[mat]];
                        for (int i = 0; i < idx.Length; i++) t.Add(idx[i] + baseIndex);
                    }
                }
            }

            var b0 = new Bounds(pos[0], Vector3.zero);
            foreach (var p in pos) b0.Encapsulate(p);
            if (recentre)
            {
                // Centre the footprint and stand it on the ground.
                var shift = new Vector3(-b0.center.x, -b0.min.y, -b0.center.z);
                for (int i = 0; i < pos.Count; i++) pos[i] += shift;
                b0.center += shift;
            }

            var used = new List<int>();
            for (int i = 0; i < tris.Length; i++) if (tris[i].Count > 0) used.Add(i);

            var mesh = new Mesh { indexFormat = pos.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(pos);
            mesh.SetNormals(nrm);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = used.Count;
            var subMats = new Material[used.Count];
            for (int s = 0; s < used.Count; s++)
            {
                mesh.SetTriangles(tris[used[s]], s, false);
                subMats[s] = mats[used[s]];
            }
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return (mesh, subMats, b0);
        }
    }
}
