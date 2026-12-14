using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace UrbanJump.EditorTools
{
    /// <summary>
    /// Turns the three CC-BY tower-block models in Assets/UrbanJump/Models into full-size
    /// buildings for the street-level city.
    ///
    /// Each model was converted offline (see Models/CREDITS.md) to real scale (2.85 m storeys) and
    /// cut into a 3 x 3 grid of pieces: ground / middle / roof storeys by start / middle / end bays.
    /// The cuts sit exactly on the facade's repeat (two storeys high, one bay wide), so stacking
    /// extra copies of the middle pieces makes a building taller and longer while every window,
    /// door and balcony stays its real size.
    ///
    /// File format (UJB1, little endian), written by the converter:
    ///   "UJB1", float storeyPitch, float bayPitch (along local X; 0 = no bays),
    ///   int materialCount, per material: string name, string texture, float4 colour, float smoothness,
    ///                                    byte doubleSided, byte glass
    ///   int pieceCount, per piece: byte row, byte column, int vertexCount,
    ///                              float3[] positions, float3[] normals, float2[] uvs,
    ///                              int subMeshCount, per sub-mesh: int material, int indexCount, int[] indices
    ///   (strings are int byte length + UTF-8)
    /// </summary>
    public static class ImportedBuildings
    {
        public const string Folder = "Assets/UrbanJump/Models";
        const string MeshAsset = "Assets/UrbanJump/Generated/Buildings_Meshes.asset";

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

        class MatInfo { public string name, tex; public Color col; public float smooth; public bool doubleSided, glass; }
        class Piece { public int row, col; public Vector3[] pos, nrm; public Vector2[] uv; public List<(int mat, int[] idx)> subs = new List<(int, int[])>(); }
        class Model { public string name; public float pitchY, pitchL; public MatInfo[] mats; public List<Piece> pieces = new List<Piece>(); }

        static LevelBuilder.BuildingStyle[] _cache;

        /// <summary>The building variants, built once per editor session (Generate Assets rebuilds them).</summary>
        public static LevelBuilder.BuildingStyle[] Styles()
        {
            if (_cache != null && Array.TrueForAll(_cache, s => s.mesh != null)) return _cache;
            return BuildAll();
        }

        /// <summary>Builds every variant (meshes saved in one asset) and returns them ready for the LevelBuilder.</summary>
        public static LevelBuilder.BuildingStyle[] BuildAll()
        {
            _cache = BuildVariants();
            return _cache;
        }

        static LevelBuilder.BuildingStyle[] BuildVariants()
        {
            var models = new Dictionary<string, Model>();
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
            }
            if (models.Count == 0) return Array.Empty<LevelBuilder.BuildingStyle>();

            Directory.CreateDirectory(Path.GetDirectoryName(MeshAsset));
            AssetDatabase.DeleteAsset(MeshAsset);
            var container = new Mesh { name = "Buildings_Meshes" };
            AssetDatabase.CreateAsset(container, MeshAsset);

            var materials = new Dictionary<string, Material[]>();
            var mapping = new Dictionary<string, int[]>();
            foreach (var kv in models)
            {
                var (mats, map) = CreateMaterials(kv.Value);
                materials[kv.Key] = mats;
                mapping[kv.Key] = map;
            }

            var styles = new List<LevelBuilder.BuildingStyle>();
            foreach (var v in Variants)
            {
                if (!models.TryGetValue(v.model, out Model model)) continue;
                var style = Assemble(model, v.bays, v.storeys, materials[v.model], mapping[v.model]);
                style.mesh.name = style.name;
                AssetDatabase.AddObjectToAsset(style.mesh, container);
                styles.Add(style);
            }
            AssetDatabase.SaveAssets();
            return styles.ToArray();
        }

        // ------------------------------------------------------------------ Reading

        static Model Load(string name)
        {
            string path = $"{Folder}/{name}/{name}.bytes";
            if (!File.Exists(path)) return null;
            using (var r = new BinaryReader(File.OpenRead(path)))
            {
                if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "UJB1")
                {
                    Debug.LogWarning($"[UrbanJump] {path} is not a building file.");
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
                        col = new Color(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()),
                        smooth = r.ReadSingle(),
                        doubleSided = r.ReadByte() != 0,
                        glass = r.ReadByte() != 0,
                    };
                }
                int pieces = r.ReadInt32();
                for (int p = 0; p < pieces; p++)
                {
                    var pc = new Piece { row = r.ReadByte(), col = r.ReadByte() };
                    int n = r.ReadInt32();
                    pc.pos = new Vector3[n];
                    pc.nrm = new Vector3[n];
                    pc.uv = new Vector2[n];
                    for (int i = 0; i < n; i++) pc.pos[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    for (int i = 0; i < n; i++) pc.nrm[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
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

        // ------------------------------------------------------------------ Materials

        /// <summary>
        /// One HDRP Lit material per texture (the source files repeat textures across materials).
        /// Untextured black materials are the windows: they become dark, glossy glass.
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
                string key = glass ? "Glass" : string.IsNullOrEmpty(mi.tex) ? "Plain_" + ColorUtility.ToHtmlStringRGB(mi.col) : Path.GetFileNameWithoutExtension(mi.tex);
                int k = keys.IndexOf(key);
                if (k < 0)
                {
                    k = keys.Count;
                    keys.Add(key);
                    Texture2D tex = null;
                    if (!glass && !string.IsNullOrEmpty(mi.tex))
                    {
                        string texPath = $"{Folder}/{model.name}/{mi.tex}";
                        ConfigureTexture(texPath);
                        tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
                    }
                    mats.Add(MaterialFactory.Building($"Bld_{model.name}_{key}", tex, mi.col, mi.smooth, mi.doubleSided, glass));
                }
                map[i] = k;
            }
            return (mats.ToArray(), map);
        }

        static void ConfigureTexture(string path)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) return;
            if (ti.sRGBTexture && ti.mipmapEnabled && ti.maxTextureSize == 1024 && ti.anisoLevel == 4) return;
            ti.sRGBTexture = true;
            ti.mipmapEnabled = true;
            ti.maxTextureSize = 1024;
            ti.anisoLevel = 4;
            ti.SaveAndReimport();
        }

        // ------------------------------------------------------------------ Assembly

        /// <summary>
        /// Stacks the pieces: the middle row is repeated <paramref name="storeys"/> times and the middle
        /// column <paramref name="bays"/> times, with the roof / end pieces moved out to match. The result
        /// is centred on its footprint with the ground at y = 0, long side along local X.
        /// </summary>
        static LevelBuilder.BuildingStyle Assemble(Model model, int bays, int storeys, Material[] mats, int[] map)
        {
            var pos = new List<Vector3>();
            var nrm = new List<Vector3>();
            var uv = new List<Vector2>();
            var tris = new List<int>[mats.Length];
            for (int i = 0; i < tris.Length; i++) tris[i] = new List<int>();

            if (model.pitchL == 0f) bays = 1;
            foreach (var pc in model.pieces)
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

            // Centre the footprint and stand it on the ground.
            var b0 = new Bounds(pos[0], Vector3.zero);
            foreach (var p in pos) b0.Encapsulate(p);
            var shift = new Vector3(-b0.center.x, -b0.min.y, -b0.center.z);
            for (int i = 0; i < pos.Count; i++) pos[i] += shift;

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

            return new LevelBuilder.BuildingStyle
            {
                name = $"Bld_{model.name}_{bays}x{storeys}",
                mesh = mesh,
                materials = subMats,
                footprint = new Vector2(b0.size.x, b0.size.z),
                height = b0.size.y,
            };
        }
    }
}
