using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Membuat ulang aset efek ledakan: tekstur partikel bulat lembut, material URP Particles, dan prefab
/// ExplosionCenter / ExplosionTile / CrateDebris. Menu: Tools → Bomberman → Build VFX Prefabs.
/// Setelah dibuat, nilai partikel bisa langsung diatur di prefab (menjalankan menu ini lagi akan menimpanya).
/// </summary>
public static class VfxPrefabBuilder
{
    const string TexDir = "Assets/Textures/VFX";
    const string SoftTexPath = TexDir + "/T_ParticleSoft.png";
    const string MatDir = "Assets/Materials/VFX";
    const string PrefabDir = "Assets/Prefabs/VFX";
    const string CrateTexPath = "Assets/Textures/Arena/T_Crate.png";
    const string BlockCubePath = "Assets/Textures/Arena/BlockCube.obj";

    enum Blend { Opaque, Alpha, Additive }

    [MenuItem("Tools/Bomberman/Build VFX Prefabs")]
    public static void Build()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("VfxPrefabBuilder: keluar dari Play mode dulu.");
            return;
        }

        Directory.CreateDirectory(TexDir);
        Directory.CreateDirectory(MatDir);
        Directory.CreateDirectory(PrefabDir);

        var soft = EnsureSoftTexture();
        var unlit = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        var lit = Shader.Find("Universal Render Pipeline/Particles/Lit");

        var fireMat = MakeMaterial("M_VFX_Fire", unlit, soft, Blend.Additive, Color.white);
        var sparkMat = MakeMaterial("M_VFX_Spark", unlit, soft, Blend.Additive, Color.white);
        var smokeMat = MakeMaterial("M_VFX_Smoke", unlit, soft, Blend.Alpha, Color.white);
        var crateMat = MakeMaterial("M_VFX_CrateDebris", lit, AssetDatabase.LoadAssetAtPath<Texture2D>(CrateTexPath), Blend.Opaque, Color.white);
        AssetDatabase.SaveAssets();

        Mesh block = null;
        foreach (var a in AssetDatabase.LoadAllAssetsAtPath(BlockCubePath))
            if (a is Mesh m) block = m;

        // Petak biasa
        var tile = NewRoot("ExplosionTile", 2f);
        AddFire(tile.transform, fireMat, sparkMat, smokeMat, 1f, 10, 8, 3);
        Save(tile);

        // Pusat ledakan: lebih besar + kilatan inti + point light
        var center = NewRoot("ExplosionCenter", 2.2f);
        AddFire(center.transform, fireMat, sparkMat, smokeMat, 1.3f, 16, 18, 5);
        AddCore(center.transform, fireMat);
        var lightGo = new GameObject("Light");
        lightGo.transform.SetParent(center.transform, false);
        lightGo.transform.localPosition = new Vector3(0f, 0.8f, 0f);
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Point;
        light.shadows = LightShadows.None;
        light.intensity = 0f;
        light.enabled = false;
        lightGo.AddComponent<ExplosionFlash>();
        Save(center);

        // Serpihan peti
        var debris = NewRoot("CrateDebris", 2.5f);
        AddDebris(debris.transform, crateMat, block);
        AddDust(debris.transform, smokeMat);
        Save(debris);

        AssetDatabase.SaveAssets();
        Debug.Log("VfxPrefabBuilder: prefab VFX dibuat di " + PrefabDir);
    }

    // ---------- Tekstur & material ----------

    static Texture2D EnsureSoftTexture()
    {
        if (!File.Exists(SoftTexPath))
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;
                float dy = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - r);
                a = a * a * (3f - 2f * a);           // smoothstep: tepi lembut, tengah padat
                px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
            tex.SetPixels32(px);
            File.WriteAllBytes(SoftTexPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(SoftTexPath);
        }

        var ti = (TextureImporter)AssetImporter.GetAtPath(SoftTexPath);
        if (ti.wrapMode != TextureWrapMode.Clamp || !ti.alphaIsTransparency)
        {
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = true;
            ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(SoftTexPath);
    }

    static Material MakeMaterial(string name, Shader shader, Texture tex, Blend blend, Color color)
    {
        string path = MatDir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, path);
        }
        else m.shader = shader;

        m.SetTexture("_BaseMap", tex);
        m.mainTexture = tex;
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Cull", (float)CullMode.Back);
        m.SetFloat("_ColorMode", 0f); // warna partikel dikalikan

        if (blend == Blend.Opaque)
        {
            m.SetFloat("_Surface", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.One);
            m.SetFloat("_DstBlend", (float)BlendMode.Zero);
            SetIfExists(m, "_SrcBlendAlpha", (float)BlendMode.One);
            SetIfExists(m, "_DstBlendAlpha", (float)BlendMode.Zero);
            m.SetFloat("_ZWrite", 1f);
            m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Opaque");
            m.renderQueue = (int)RenderQueue.Geometry;
        }
        else
        {
            bool additive = blend == Blend.Additive;
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            SetIfExists(m, "_SrcBlendAlpha", (float)BlendMode.One);
            SetIfExists(m, "_DstBlendAlpha", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.DisableKeyword("_ALPHAMODULATE_ON");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    static void SetIfExists(Material m, string prop, float v)
    {
        if (m.HasProperty(prop)) m.SetFloat(prop, v);
    }

    // ---------- Prefab ----------

    static GameObject NewRoot(string name, float maxLifetime)
    {
        var go = new GameObject(name);
        var fx = go.AddComponent<PooledEffect>();
        fx.maxLifetime = maxLifetime;
        return go;
    }

    static void Save(GameObject root)
    {
        PrefabUtility.SaveAsPrefabAsset(root, PrefabDir + "/" + root.name + ".prefab");
        Object.DestroyImmediate(root);
    }

    static ParticleSystem NewSystem(Transform parent, string name, Material mat, Vector3 localPos, int sortingOrder)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.startColor = Color.white;
        main.maxParticles = 64;

        var emission = ps.emission;
        emission.rateOverTime = 0f;

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.sortingOrder = sortingOrder;
        return ps;
    }

    static Gradient Grad(Color[] colors, float[] colorTimes, float[] alphas, float[] alphaTimes)
    {
        var ck = new GradientColorKey[colors.Length];
        for (int i = 0; i < colors.Length; i++) ck[i] = new GradientColorKey(colors[i], colorTimes[i]);
        var ak = new GradientAlphaKey[alphas.Length];
        for (int i = 0; i < alphas.Length; i++) ak[i] = new GradientAlphaKey(alphas[i], alphaTimes[i]);
        var g = new Gradient();
        g.SetKeys(ck, ak);
        return g;
    }

    static void ColorOverLife(ParticleSystem ps, Gradient g)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = new ParticleSystem.MinMaxGradient(g);
    }

    static void SizeOverLife(ParticleSystem ps, params Keyframe[] keys)
    {
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(keys));
    }

    /// <summary>Api + percikan + asap. k = skala ukuran/kecepatan.</summary>
    static void AddFire(Transform parent, Material fireMat, Material sparkMat, Material smokeMat, float k, int fireCount, int sparkCount, int smokeCount)
    {
        // Asap (alpha blend), muncul sedikit terlambat
        var smoke = NewSystem(parent, "Smoke", smokeMat, new Vector3(0f, 0.45f, 0f), 0);
        var sm = smoke.main;
        sm.loop = true;            // berkelanjutan: memancar selama api berbahaya (lihat PooledEffect)
        sm.duration = 1f;
        sm.startDelay = 0.1f;
        sm.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.8f);
        sm.startSpeed = new ParticleSystem.MinMaxCurve(0.25f * k, 0.7f * k);
        sm.startSize = new ParticleSystem.MinMaxCurve(0.5f * k, 0.9f * k);
        sm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        sm.gravityModifier = -0.08f;
        var se = smoke.emission;
        se.rateOverTime = smokeCount * 2f;
        se.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)smokeCount) });
        var ssh = smoke.shape;
        ssh.shapeType = ParticleSystemShapeType.Sphere;
        ssh.radius = 0.3f * k;
        ColorOverLife(smoke, Grad(
            new[] { new Color(0.32f, 0.29f, 0.27f), new Color(0.2f, 0.19f, 0.18f) }, new[] { 0f, 1f },
            new[] { 0f, 0.45f, 0f }, new[] { 0f, 0.25f, 1f }));
        SizeOverLife(smoke, new Keyframe(0f, 0.6f), new Keyframe(1f, 1.3f));
        var srot = smoke.rotationOverLifetime;
        srot.enabled = true;
        srot.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);

        // Api (additive)
        var fire = NewSystem(parent, "Fire", fireMat, new Vector3(0f, 0.35f, 0f), 1);
        var fm = fire.main;
        fm.loop = true;            // berkelanjutan: memancar selama api berbahaya (lihat PooledEffect)
        fm.duration = 1f;
        fm.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.4f);
        fm.startSpeed = new ParticleSystem.MinMaxCurve(0.4f * k, 1.6f * k);
        fm.startSize = new ParticleSystem.MinMaxCurve(0.55f * k, 0.95f * k);
        fm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        fm.gravityModifier = -0.25f;
        var fe = fire.emission;
        fe.rateOverTime = fireCount * 4f;
        fe.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)fireCount) });
        var fsh = fire.shape;
        fsh.shapeType = ParticleSystemShapeType.Sphere;
        fsh.radius = 0.25f * k;
        ColorOverLife(fire, Grad(
            new[] { new Color(1f, 0.97f, 0.75f), new Color(1f, 0.7f, 0.2f), new Color(1f, 0.4f, 0.08f), new Color(0.7f, 0.15f, 0.02f) },
            new[] { 0f, 0.3f, 0.7f, 1f },
            new[] { 1f, 1f, 0f }, new[] { 0f, 0.7f, 1f }));
        SizeOverLife(fire, new Keyframe(0f, 0.6f), new Keyframe(0.15f, 1f), new Keyframe(1f, 0.8f));
        var frot = fire.rotationOverLifetime;
        frot.enabled = true;
        frot.z = new ParticleSystem.MinMaxCurve(-2f, 2f);

        // Percikan (additive, memanjang sesuai kecepatan)
        var spark = NewSystem(parent, "Sparks", sparkMat, new Vector3(0f, 0.3f, 0f), 2);
        var pm = spark.main;
        pm.duration = 0.1f;
        pm.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.45f);
        pm.startSpeed = new ParticleSystem.MinMaxCurve(3f * k, 6f * k);
        pm.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
        pm.gravityModifier = 1.2f;
        spark.emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)sparkCount) });
        var psh = spark.shape;
        psh.shapeType = ParticleSystemShapeType.Hemisphere;
        psh.radius = 0.15f;
        psh.rotation = new Vector3(-90f, 0f, 0f); // belahan bola menghadap ke atas
        ColorOverLife(spark, Grad(
            new[] { new Color(1f, 1f, 0.85f), new Color(1f, 0.55f, 0.1f) }, new[] { 0f, 1f },
            new[] { 1f, 1f, 0f }, new[] { 0f, 0.6f, 1f }));
        var pr = spark.GetComponent<ParticleSystemRenderer>();
        pr.renderMode = ParticleSystemRenderMode.Stretch;
        pr.velocityScale = 0.06f;
        pr.lengthScale = 1f;
    }

    /// <summary>Kilatan inti besar di pusat ledakan.</summary>
    static void AddCore(Transform parent, Material fireMat)
    {
        var core = NewSystem(parent, "Core", fireMat, new Vector3(0f, 0.45f, 0f), 3);
        var m = core.main;
        m.duration = 0.1f;
        m.startLifetime = 0.18f;
        m.startSpeed = 0f;
        m.startSize = 2.4f;
        m.maxParticles = 2;
        core.emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
        var sh = core.shape;
        sh.enabled = false;
        ColorOverLife(core, Grad(
            new[] { Color.white, new Color(1f, 0.6f, 0.2f) }, new[] { 0f, 1f },
            new[] { 1f, 0f }, new[] { 0f, 1f }));
        SizeOverLife(core, new Keyframe(0f, 0.5f), new Keyframe(1f, 1f));
    }

    /// <summary>Potongan papan peti (mesh BlockCube dengan tekstur peti, ukuran 3D acak → bentuk papan).</summary>
    static void AddDebris(Transform parent, Material crateMat, Mesh mesh)
    {
        var d = NewSystem(parent, "Debris", crateMat, new Vector3(0f, 0.4f, 0f), 0);
        var m = d.main;
        m.duration = 0.1f;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.4f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 4.5f);
        m.startSize3D = true;
        m.startSizeX = new ParticleSystem.MinMaxCurve(0.18f, 0.32f);
        m.startSizeY = new ParticleSystem.MinMaxCurve(0.05f, 0.09f);
        m.startSizeZ = new ParticleSystem.MinMaxCurve(0.08f, 0.14f);
        m.startRotation3D = true;
        m.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        m.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        m.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        m.gravityModifier = 1.6f;
        d.emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 12) });

        var sh = d.shape;
        sh.shapeType = ParticleSystemShapeType.Hemisphere;
        sh.radius = 0.3f;
        sh.rotation = new Vector3(-90f, 0f, 0f);

        var rot = d.rotationOverLifetime;
        rot.enabled = true;
        rot.separateAxes = true;
        rot.x = new ParticleSystem.MinMaxCurve(-8f, 8f);
        rot.y = new ParticleSystem.MinMaxCurve(-8f, 8f);
        rot.z = new ParticleSystem.MinMaxCurve(-8f, 8f);

        SizeOverLife(d, new Keyframe(0f, 1f), new Keyframe(0.75f, 1f), new Keyframe(1f, 0f));

        var col = d.collision;
        col.enabled = true;
        col.type = ParticleSystemCollisionType.World;
        col.mode = ParticleSystemCollisionMode.Collision3D;
        col.quality = ParticleSystemCollisionQuality.Medium;
        col.bounce = 0.25f;
        col.dampen = 0.4f;
        col.radiusScale = 0.5f;

        var r = d.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Mesh;
        r.mesh = mesh != null ? mesh : Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        r.alignment = ParticleSystemRenderSpace.Local;
        r.shadowCastingMode = ShadowCastingMode.On;
        r.receiveShadows = true;
    }

    /// <summary>Debu kayu kecokelatan saat peti pecah.</summary>
    static void AddDust(Transform parent, Material smokeMat)
    {
        var d = NewSystem(parent, "Dust", smokeMat, new Vector3(0f, 0.4f, 0f), 1);
        var m = d.main;
        m.duration = 0.1f;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1f);
        m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        m.gravityModifier = -0.05f;
        d.emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 5) });
        var sh = d.shape;
        sh.shapeType = ParticleSystemShapeType.Sphere;
        sh.radius = 0.35f;
        ColorOverLife(d, Grad(
            new[] { new Color(0.62f, 0.45f, 0.28f), new Color(0.45f, 0.36f, 0.27f) }, new[] { 0f, 1f },
            new[] { 0f, 0.6f, 0f }, new[] { 0f, 0.15f, 1f }));
        SizeOverLife(d, new Keyframe(0f, 0.6f), new Keyframe(1f, 1.3f));
    }
}
