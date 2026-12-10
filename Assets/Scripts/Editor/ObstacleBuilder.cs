using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Membuat obstacle yang bisa dihancurkan bergaya kartun sederhana (jamur raksasa, cemara, semak berbuah) + memakai peti kayu
/// dari mesh prosedural, tanpa aset luar. Tools → Bomberman → Build Tree Obstacles:
/// - Mesh di Assets/Models/Obstacles, material di Assets/Materials/Obstacles.
/// - Prefab Obstacle_*.prefab di Assets/Prefabs/Environment (salinan Brick.prefab: collider 1 petak + anak "Visual").
/// - Prefab VFX LeafDebris (serpihan daun) untuk pohon/semak lewat komponen ObstacleDebris; peti tetap serpihan kayu.
/// - Memasang semuanya ke ArenaGenerator & ExplosionEffects di scene aktif lalu generate ulang arena.
/// Visual dibuat di dalam kubus satuan berpusat di (0,0,0): alas di y = -0.5.
/// </summary>
public static class ObstacleBuilder
{
    const string MeshDir = "Assets/Models/Obstacles";
    const string MatDir = "Assets/Materials/Obstacles";
    const string PrefabDir = "Assets/Prefabs/Environment";
    const string BrickPrefab = PrefabDir + "/Brick.prefab";
    const string CrateDebrisPrefab = "Assets/Prefabs/VFX/CrateDebris.prefab";
    const string LeafDebrisPrefab = "Assets/Prefabs/VFX/LeafDebris.prefab";

    [MenuItem("Tools/Bomberman/Build Tree Obstacles")]
    public static void Build()
    {
        if (Application.isPlaying) { Debug.LogWarning("ObstacleBuilder: keluar dari Play mode dulu."); return; }
        Directory.CreateDirectory(MeshDir);
        Directory.CreateDirectory(MatDir);

        // Warna polos (URP Lit) gaya kartun, sama seperti cemara versi awal.
        var trunk = Mat("M_Trunk", new Color(0.45f, 0.27f, 0.14f), 0.1f);
        var soil = Mat("M_Soil", new Color(0.5f, 0.33f, 0.2f), 0.05f);
        var leaf = Mat("M_Leaf", new Color(0.18f, 0.5f, 0.2f), 0.2f);
        var pine = Mat("M_Pine", new Color(0.06f, 0.33f, 0.3f), 0.15f);
        var pineLight = Mat("M_PineLight", new Color(0.12f, 0.46f, 0.38f), 0.15f);
        var bush = Mat("M_Bush", new Color(0.14f, 0.44f, 0.18f), 0.2f);
        var bushLight = Mat("M_BushLight", new Color(0.26f, 0.58f, 0.24f), 0.2f);
        var berry = Mat("M_Berry", new Color(0.95f, 0.2f, 0.3f), 0.6f);

        // Serpihan daun untuk pohon & semak (peti tetap memakai serpihan kayu bawaan).
        var leafDebris = BuildLeafDebris(SaveMesh("Leaf_Chip", Blob(0.5f, new Vector3(1f, 0.45f, 1f), 0.1f, 51)), leaf);
        var leafDebrisFx = leafDebris != null ? leafDebris.GetComponent<PooledEffect>() : null;

        // Gundukan tanah di setiap obstacle: menandai petak yang terisi dengan jelas dari kamera atas.
        var mound = SaveMesh("Soil_Mound", Frustum(9, 0.47f, 0.36f, -0.52f, -0.43f, 5, 0.015f));
        // Versi kecil untuk semak (alasnya lebih ramping, cukup sedikit tanah di sekelilingnya).
        var moundSmall = SaveMesh("Soil_Mound_Small", Frustum(9, 0.33f, 0.25f, -0.52f, -0.44f, 6, 0.012f));
        var puff = SaveMesh("Leaf_Puff", Ball(1f, new Vector3(1f, 0.9f, 1f)));   // diskalakan per bagian

        // ---- Jamur raksasa: batang krem + tudung merah berbintik putih (pengganti pohon bulat).
        var capRed = Mat("M_MushroomCap", new Color(0.92f, 0.22f, 0.2f), 0.35f);
        var spotWhite = Mat("M_MushroomSpot", new Color(0.98f, 0.96f, 0.92f), 0.3f);
        var stemCream = Mat("M_MushroomStem", new Color(0.95f, 0.88f, 0.74f), 0.15f);
        var mushroomDebris = BuildDebris("Assets/Prefabs/VFX/MushroomDebris.prefab", "MushroomDebris",
                                         SaveMesh("Mushroom_Chip", Blob(0.5f, new Vector3(1f, 0.5f, 1f), 0.08f, 61)), capRed);
        // Tanah tipis sedikit saja di sekeliling batang jamur.
        var moundTiny = SaveMesh("Soil_Mound_Tiny", Frustum(10, 0.25f, 0.2f, -0.52f, -0.475f, 7, 0.008f));
        var stem = SaveMesh("Mushroom_Stem", Frustum(12, 0.18f, 0.13f, -0.5f, 0.02f, 13)); // alas langsung di rumput
        const float capRadius = 0.44f, capSquash = 0.58f;
        const float capCut = -0.06f; // bawah tudung dipotong rata di ketinggian ini (relatif pusat tudung)
        var cap = SaveMesh("Mushroom_Cap", FlatBottom(Ball(capRadius, new Vector3(1f, capSquash, 1f)), capCut));
        float cutRadius = capRadius * Mathf.Sqrt(1f - Mathf.Pow(capCut / (capRadius * capSquash), 2f));
        var gills = SaveMesh("Mushroom_Gills", Frustum(24, cutRadius * 0.98f, cutRadius * 0.98f, capCut - 0.006f, capCut - 0.002f, 14));
        var gillCream = Mat("M_MushroomGills", new Color(0.9f, 0.78f, 0.62f), 0.1f);
        var spot = SaveMesh("Mushroom_Spot", Ball(0.075f, new Vector3(1f, 0.35f, 1f)));
        var capCenter = new Vector3(0f, 0.08f, 0f);
        var mushroom = NewObstacle("Obstacle_Mushroom", mushroomDebris != null ? mushroomDebris.GetComponent<PooledEffect>() : null, v =>
        {
            Part(v, "Mound", moundTiny, soil, Vector3.zero, 1f);
            Part(v, "Stem", stem, stemCream, Vector3.zero, 1f);
            Part(v, "Cap", cap, capRed, capCenter, 1f);
            Part(v, "Gills", gills, gillCream, capCenter, 1f);
            // Bintik putih menempel di permukaan tudung (elipsoid), dirotasi mengikuti normalnya.
            var dirs = new[]
            {
                new Vector3(0.05f, 1f, 0.05f), new Vector3(0.75f, 0.55f, 0.3f), new Vector3(-0.7f, 0.5f, 0.45f),
                new Vector3(0.15f, 0.5f, -0.85f), new Vector3(-0.45f, 0.75f, -0.45f), new Vector3(0.35f, 0.7f, 0.65f),
            };
            for (int i = 0; i < dirs.Length; i++)
            {
                var d = dirs[i].normalized;
                var surface = new Vector3(d.x * capRadius, d.y * capRadius * capSquash, d.z * capRadius);
                var normal = new Vector3(surface.x, surface.y / (capSquash * capSquash), surface.z).normalized;
                var go = Part(v, "Spot" + i, spot, spotWhite, capCenter + surface - normal * 0.01f, i == 0 ? 1.3f : 1f);
                go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, normal);
            }
        });

        // ---- Pohon cemara (desain awal): batang pendek + 3 kerucut bertumpuk, puncak lebih terang.
        var pineTrunk = SaveMesh("Pine_Trunk", Frustum(6, 0.11f, 0.08f, -0.45f, -0.25f, 12));
        var cone1 = SaveMesh("Pine_Cone_1", Frustum(8, 0.5f, 0.06f, -0.32f, 0.12f, 31, 0.03f));
        var cone2 = SaveMesh("Pine_Cone_2", Frustum(8, 0.4f, 0.05f, -0.05f, 0.38f, 32, 0.03f));
        var cone3 = SaveMesh("Pine_Cone_3", Frustum(8, 0.29f, 0f, 0.22f, 0.68f, 33, 0.02f));
        var pineTree = NewObstacle("Obstacle_TreePine", leafDebrisFx, v =>
        {
            Part(v, "Mound", mound, soil, Vector3.zero, 1f);
            Part(v, "Trunk", pineTrunk, trunk, Vector3.zero, 1f);
            Part(v, "Cone1", cone1, pine, Vector3.zero, 1f);
            Part(v, "Cone2", cone2, pine, Vector3.zero, 1f);
            Part(v, "Cone3", cone3, pineLight, Vector3.zero, 1f);
        });

        // ---- Semak: tiga gumpalan berjajar (tengah lebih tinggi & terang) + buah merah.
        var berryMesh = SaveMesh("Berry", Ball(0.065f, Vector3.one));
        var bushObj = NewObstacle("Obstacle_Bush", leafDebrisFx, v =>
        {
            Part(v, "Mound", moundSmall, soil, Vector3.zero, 1f);
            Part(v, "PuffL", puff, bush, new Vector3(-0.2f, -0.32f, 0.04f), 0.2f);
            Part(v, "PuffR", puff, bush, new Vector3(0.2f, -0.32f, -0.04f), 0.2f);
            Part(v, "PuffBack", puff, bush, new Vector3(0f, -0.33f, -0.18f), 0.19f);
            Part(v, "PuffMid", puff, bushLight, new Vector3(0f, -0.24f, 0.02f), 0.26f);
            var berries = new[] { new Vector3(0.08f, -0.08f, 0.21f), new Vector3(-0.32f, -0.22f, 0.16f), new Vector3(0.32f, -0.2f, 0.06f) };
            for (int i = 0; i < berries.Length; i++) Part(v, "Berry" + i, berryMesh, berry, berries[i], 1f);
        });

        // ---- Peti kayu: prefab Brick asli (serpihan kayu bawaan).
        var crate = AssetDatabase.LoadAssetAtPath<GameObject>(BrickPrefab);

        AssetDatabase.SaveAssets();
        Assign(new[] { mushroom, pineTree, bushObj, mushroom, crate, pineTree });
        Debug.Log("ObstacleBuilder: obstacle pohon/semak dibuat & dipasang.");
    }

    // ------------------------------------------------------------------ Scene

    static void Assign(GameObject[] variants)
    {
        var arena = Object.FindAnyObjectByType<ArenaGenerator>();
        if (arena != null)
        {
            Undo.RecordObject(arena, "Assign tree obstacles");
            arena.brickVariants = variants;
            arena.randomBrickRotation = true;
            EditorUtility.SetDirty(arena);
            arena.Generate();
        }
        // Serpihan bawaan = kayu (untuk peti); pohon membawa serpihan daunnya sendiri (ObstacleDebris).
        var fx = Object.FindAnyObjectByType<ExplosionEffects>();
        var crateDebris = AssetDatabase.LoadAssetAtPath<GameObject>(CrateDebrisPrefab);
        if (fx != null && crateDebris != null)
        {
            Undo.RecordObject(fx, "Assign crate debris");
            fx.crateDebrisPrefab = crateDebris.GetComponent<PooledEffect>();
            EditorUtility.SetDirty(fx);
        }
        if (arena != null)
        {
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(arena.gameObject.scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(arena.gameObject.scene);
        }
    }

    // ------------------------------------------------------------------ Prefab

    static GameObject NewObstacle(string name, PooledEffect debris, System.Action<Transform> fill)
    {
        string path = PrefabDir + "/" + name + ".prefab";
        var root = PrefabUtility.LoadPrefabContents(BrickPrefab);
        root.name = name;
        var info = root.GetComponent<ObstacleDebris>();
        if (info == null) info = root.AddComponent<ObstacleDebris>();
        info.debris = debris;
        var visual = root.transform.Find("Visual");
        // Ganti isi Visual: buang mesh peti, isi dengan bagian-bagian pohon.
        Object.DestroyImmediate(visual.GetComponent<MeshRenderer>());
        Object.DestroyImmediate(visual.GetComponent<MeshFilter>());
        for (int i = visual.childCount - 1; i >= 0; i--) Object.DestroyImmediate(visual.GetChild(i).gameObject);
        fill(visual);
        var saved = PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
        return saved;
    }

    static GameObject Part(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos, float scale)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = Vector3.one * scale;
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    static GameObject BuildLeafDebris(Mesh chip, Material leaf) => BuildDebris(LeafDebrisPrefab, "LeafDebris", chip, leaf);

    /// <summary>Salinan CrateDebris dengan mesh & material serpihan lain.</summary>
    static GameObject BuildDebris(string path, string name, Mesh chip, Material mat)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(CrateDebrisPrefab) == null) return null;
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
            AssetDatabase.CopyAsset(CrateDebrisPrefab, path);
        var root = PrefabUtility.LoadPrefabContents(path);
        root.name = name;
        var debris = root.transform.Find("Debris");
        if (debris != null)
        {
            var r = debris.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = chip;
            r.sharedMaterial = mat;
        }
        var saved = PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
        return saved;
    }

    // ------------------------------------------------------------------ Aset

    static Material Mat(string name, Color color, float smoothness)
    {
        string path = MatDir + "/" + name + ".mat";
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.shader = shader;
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_EnvironmentReflections", 0f);
        mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        mat.enableInstancing = true;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Mesh SaveMesh(string name, Mesh mesh)
    {
        string path = MeshDir + "/" + name + ".asset";
        mesh.name = name;
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null)
        {
            existing.Clear();
            EditorUtility.CopySerialized(mesh, existing);
            EditorUtility.SetDirty(existing);
            return existing;
        }
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    // ------------------------------------------------------------------ Geometri (flat-shaded, low-poly)

    /// <summary>Gumpalan bulat: icosphere subdivisi 1, titik digeser acak sedikit supaya terasa organik.</summary>
    static Mesh Blob(float radius, Vector3 squash, float jitter, int seed)
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        float t = (1f + Mathf.Sqrt(5f)) / 2f;
        foreach (var v in new[]
        {
            new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
            new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
            new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
        }) verts.Add(v.normalized);
        int[] f =
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
        };
        tris.AddRange(f);

        // Subdivisi sekali (80 segitiga): cukup bulat tapi masih jelas low-poly.
        var mid = new Dictionary<long, int>();
        int Mid(int a, int b)
        {
            long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
            if (mid.TryGetValue(key, out int i)) return i;
            verts.Add(((verts[a] + verts[b]) * 0.5f).normalized);
            mid[key] = verts.Count - 1;
            return verts.Count - 1;
        }
        var sub = new List<int>();
        for (int i = 0; i < tris.Count; i += 3)
        {
            int a = tris[i], b = tris[i + 1], c = tris[i + 2];
            int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
            sub.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
        }

        var rng = new System.Random(seed);
        for (int i = 0; i < verts.Count; i++)
        {
            float k = 1f + ((float)rng.NextDouble() * 2f - 1f) * jitter / Mathf.Max(0.001f, radius);
            verts[i] = Vector3.Scale(verts[i] * radius * k, squash);
        }
        return Flat(verts, sub, true);
    }

    /// <summary>Bola halus (icosphere subdivisi 3, normal halus): bentuk bersih untuk daun kartun.</summary>
    static Mesh Ball(float radius, Vector3 squash)
    {
        var verts = new List<Vector3>();
        var tris = new List<int>(IcosaFaces);
        float t = (1f + Mathf.Sqrt(5f)) / 2f;
        foreach (var v in new[]
        {
            new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
            new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
            new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
        }) verts.Add(v.normalized);
        for (int level = 0; level < 3; level++) tris = Subdivide(verts, tris);

        // Arah segitiga keluar dari pusat.
        for (int i = 0; i < tris.Count; i += 3)
        {
            var a = verts[tris[i]]; var b = verts[tris[i + 1]]; var c = verts[tris[i + 2]];
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), a + b + c) < 0f) { int tmp = tris[i + 1]; tris[i + 1] = tris[i + 2]; tris[i + 2] = tmp; }
        }
        var normals = new List<Vector3>(verts.Count);
        for (int i = 0; i < verts.Count; i++)
        {
            var unit = verts[i];
            normals.Add(new Vector3(unit.x / squash.x, unit.y / squash.y, unit.z / squash.z).normalized);
            verts[i] = Vector3.Scale(unit * radius, squash);
        }
        var m = new Mesh();
        m.SetVertices(verts);
        m.SetNormals(normals);
        m.SetTriangles(tris, 0);
        m.RecalculateBounds();
        m.RecalculateTangents();
        return m;
    }

    /// <summary>Ratakan bagian bawah mesh di ketinggian y (titik di bawahnya dinaikkan ke y).</summary>
    static Mesh FlatBottom(Mesh m, float y)
    {
        var v = m.vertices;
        var n = m.normals;
        for (int i = 0; i < v.Length; i++)
        {
            if (v[i].y >= y) continue;
            v[i].y = y;
            n[i] = Vector3.down;
        }
        m.vertices = v;
        m.normals = n;
        m.RecalculateBounds();
        return m;
    }

    static readonly int[] IcosaFaces =
    {
        0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
        3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
    };

    static List<int> Subdivide(List<Vector3> verts, List<int> tris)
    {
        var mid = new Dictionary<long, int>();
        int Mid(int a, int b)
        {
            long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
            if (mid.TryGetValue(key, out int i)) return i;
            verts.Add(((verts[a] + verts[b]) * 0.5f).normalized);
            mid[key] = verts.Count - 1;
            return verts.Count - 1;
        }
        var sub = new List<int>(tris.Count * 4);
        for (int i = 0; i < tris.Count; i += 3)
        {
            int a = tris[i], b = tris[i + 1], c = tris[i + 2];
            int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
            sub.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
        }
        return sub;
    }

    /// <summary>Tabung/kerucut terpotong dengan tutup; jitter menggeser titik tepi bawah sedikit.</summary>
    static Mesh Frustum(int sides, float rBottom, float rTop, float y0, float y1, int seed, float jitter = 0f)
    {
        var rng = new System.Random(seed);
        var verts = new List<Vector3>();
        var tris = new List<int>();
        float offset = (float)rng.NextDouble() * Mathf.PI;
        for (int i = 0; i < sides; i++)
        {
            float a = offset + i * Mathf.PI * 2f / sides;
            var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            float jb = 1f + ((float)rng.NextDouble() * 2f - 1f) * jitter / Mathf.Max(0.001f, rBottom);
            verts.Add(dir * rBottom * jb + Vector3.up * (y0 + ((float)rng.NextDouble() - 0.5f) * jitter));
            verts.Add(dir * rTop + Vector3.up * y1);
        }
        int bottomCenter = verts.Count; verts.Add(Vector3.up * y0);
        int topCenter = verts.Count; verts.Add(Vector3.up * y1);
        for (int i = 0; i < sides; i++)
        {
            int b0 = i * 2, t0 = i * 2 + 1, b1 = ((i + 1) % sides) * 2, t1 = b1 + 1;
            tris.AddRange(new[] { b0, t0, b1, b1, t0, t1 });
            tris.AddRange(new[] { bottomCenter, b0, b1 });
            if (rTop > 0f) tris.AddRange(new[] { topCenter, t1, t0 });
        }
        return Flat(verts, tris);
    }

    /// <summary>
    /// Setiap segitiga punya titik sendiri → normal per bidang (tampilan faceted).
    /// outwardFromCenter: balik segitiga yang menghadap ke dalam (untuk bentuk bulat berpusat di 0).
    /// </summary>
    static Mesh Flat(List<Vector3> verts, List<int> tris, bool outwardFromCenter = false)
    {
        var v = new List<Vector3>(tris.Count);
        var idx = new List<int>(tris.Count);
        for (int i = 0; i < tris.Count; i += 3)
        {
            var a = verts[tris[i]];
            var b = verts[tris[i + 1]];
            var c = verts[tris[i + 2]];
            bool flip = outwardFromCenter && Vector3.Dot(Vector3.Cross(b - a, c - a), a + b + c) < 0f;
            v.Add(a);
            if (flip) { v.Add(c); v.Add(b); } else { v.Add(b); v.Add(c); }
            idx.Add(i); idx.Add(i + 1); idx.Add(i + 2);
        }
        var m = new Mesh();
        m.SetVertices(v);
        m.SetTriangles(idx, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        m.RecalculateTangents();
        return m;
    }
}
