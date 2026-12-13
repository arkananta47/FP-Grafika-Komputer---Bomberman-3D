using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public enum PowerUpType
{
    ExtraBomb,   // +1 bom aktif maksimum
    BlastRange,  // +1 jangkauan ledakan
    SpeedBoost,  // lebih cepat selama beberapa detik (animasi Running Fast)
}

/// <summary>
/// Item power-up di satu petak. Selalu berputar, memiliki efek glow di pinggirannya,
/// dan terbang mengecil masuk ke karakter saat diserap.
/// Bisa dihancurkan api, kecuali selama spawnProtection setelah muncul atau saat sudah mulai diserap.
/// </summary>
public class PowerUp : MonoBehaviour
{
    static readonly List<PowerUp> Active = new List<PowerUp>();
    static readonly int MeshCenterId = Shader.PropertyToID("_MeshCenter");
    static readonly int AlphaScaleId = Shader.PropertyToID("_AlphaScale");
    static readonly int ExpandId = Shader.PropertyToID("_Expand");
    static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    public PowerUpType type;

    [Header("Visual")]
    [Tooltip("Bagian yang berputar & naik-turun. Kosong = dicari / dibungkus otomatis agar tetap berputar.")]
    public Transform visual;
    [Tooltip("Derajat per detik (selalu memutar).")]
    public float spinSpeed = 120f;
    [Min(0f)] public float bobHeight = 0.08f;
    [Min(0f)] public float bobSpeed = 3f;

    [Header("Glow")]
    [Tooltip("Aktifkan efek glow di pinggiran power-up.")]
    public bool enableGlow = true;
    [Tooltip("Otomatis memakai warna glow sesuai jenis power-up.")]
    public bool useTypeGlowColor = true;
    public Color customGlowColor = new Color(0.22f, 0.85f, 1f, 1f);
    [Tooltip("Lebar aura glow di luar siluet pinggiran (unit dunia).")]
    [Min(0f)] public float edgeExpand = 0.022f;
    [Min(0f)] public float glowIntensity = 0.42f;
    [Tooltip("Tampilkan cincin glow di lantai di bawah power-up.")]
    public bool enableGroundRing = true;
    [Tooltip("Tampilkan partikel kilau lembut di sekitar power-up.")]
    public bool enableGlowMotes = true;

    [Header("Absorb")]
    [Tooltip("Lama animasi power-up tertarik & mengecil masuk ke karakter (detik).")]
    [Min(0.05f)] public float absorbDuration = 0.28f;
    [Tooltip("Pengali kecepatan putar saat power-up diserap karakter.")]
    [Min(1f)] public float absorbSpinMultiplier = 5.5f;
    [Tooltip("Tinggi pusat tubuh karakter yang dituju saat diserap (unit).")]
    public float absorbTargetHeight = 0.52f;

    [Header("Rules")]
    [Tooltip("Lama kebal terhadap api setelah muncul (detik), supaya tidak ikut hancur oleh ledakan yang membuka batanya.")]
    [Min(0f)] public float spawnProtection = 1f;

    ArenaGenerator arena;
    Vector2Int cell;
    Vector3 visualBasePos;
    Vector3 visualBaseScale = Vector3.one;
    float age;
    float spinAngle;
    bool initialized;
    bool absorbing;
    Transform absorbTarget;
    Vector3 absorbStartPos;
    float absorbElapsed;

    Transform groundRing;
    Vector3 groundRingBaseScale = Vector3.one * 0.85f;
    ParticleSystem glowMotes;
    Material edgeGlowMat;
    Material ringGlowMat;
    readonly List<Material> ownedMaterials = new List<Material>();

    public Vector2Int Cell => cell;
    public bool CanBeDestroyed => !absorbing && age >= spawnProtection;

    public static PowerUp FindAt(Vector2Int c)
    {
        foreach (var p in Active)
            if (p != null && p.initialized && !p.absorbing && p.cell == c) return p;
        return null;
    }

    void Awake()
    {
        EnsureVisualPivot();
        if (visual != null)
        {
            visualBasePos = visual.localPosition;
            visualBaseScale = visual.localScale;
        }
        if (enableGlow) SetupGlowVisuals();
    }

    void OnEnable()
    {
        if (!absorbing && !Active.Contains(this)) Active.Add(this);
    }

    void OnDisable() => Active.Remove(this);

    void OnDestroy()
    {
        for (int i = 0; i < ownedMaterials.Count; i++)
        {
            if (ownedMaterials[i] != null) Destroy(ownedMaterials[i]);
        }
        ownedMaterials.Clear();
    }

    public void Init(ArenaGenerator arena, Vector2Int cell)
    {
        this.arena = arena;
        this.cell = cell;
        transform.position = arena.GridToWorld(cell);
        initialized = true;
    }

    void Start()
    {
        // Power-up yang ditaruh manual di scene: cari arena & petak sendiri.
        if (initialized || absorbing) return;
        var a = FindAnyObjectByType<ArenaGenerator>();
        if (a != null) Init(a, a.WorldToGrid(transform.position));
    }

    void Update()
    {
        if (absorbing)
        {
            UpdateAbsorb();
            return;
        }

        age += Time.deltaTime;
        spinAngle += spinSpeed * Time.deltaTime;

        if (visual != null)
        {
            visual.localRotation = Quaternion.Euler(0f, spinAngle, 0f);
            visual.localPosition = visualBasePos + Vector3.up * (Mathf.Sin(age * bobSpeed) * bobHeight);
        }

        if (groundRing != null)
        {
            float pulse = 1f + 0.08f * Mathf.Sin(age * bobSpeed);
            groundRing.localScale = groundRingBaseScale * pulse;
            groundRing.localRotation = Quaternion.Euler(90f, spinAngle * 0.5f, 0f);
        }

        if (!initialized) return;

        foreach (var h in CharacterHealth.All)
        {
            if (h == null || !h.IsAlive || h.CurrentCell != cell) continue;
            var receiver = h.GetComponent<PowerUpReceiver>();
            if (receiver == null) continue;
            receiver.Apply(type);
            StartAbsorb(h.transform);
            return;
        }
    }

    public void DestroyByExplosion()
    {
        if (CanBeDestroyed) Destroy(gameObject);
    }

    void StartAbsorb(Transform target)
    {
        absorbing = true;
        Active.Remove(this);
        absorbTarget = target;
        absorbStartPos = transform.position;
        absorbElapsed = 0f;

        if (glowMotes != null)
            glowMotes.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    void UpdateAbsorb()
    {
        absorbElapsed += Time.deltaTime;
        float t = Mathf.Clamp01(absorbElapsed / Mathf.Max(0.01f, absorbDuration));
        float pull = t * t; // percepatan tarikan ke karakter

        spinAngle += spinSpeed * absorbSpinMultiplier * Time.deltaTime;

        Vector3 targetWorld = absorbTarget != null
            ? absorbTarget.position + Vector3.up * absorbTargetHeight
            : absorbStartPos + Vector3.up * absorbTargetHeight;

        Vector3 pos = Vector3.Lerp(absorbStartPos, targetWorld, pull);
        pos.y += Mathf.Sin(t * Mathf.PI) * 0.2f;
        transform.position = pos;

        if (visual != null)
        {
            visual.localRotation = Quaternion.Euler(0f, spinAngle, 0f);
            visual.localPosition = visualBasePos;
            visual.localScale = visualBaseScale * Mathf.Max(0.01f, 1f - pull);
        }

        if (edgeGlowMat != null)
        {
            edgeGlowMat.SetFloat(AlphaScaleId, Mathf.Lerp(1.8f, 0f, pull));
            edgeGlowMat.SetFloat(ExpandId, edgeExpand * Mathf.Lerp(1.6f, 0.3f, t));
        }

        if (groundRing != null)
        {
            groundRing.localScale = groundRingBaseScale * Mathf.Max(0.01f, 1f - t);
            if (ringGlowMat != null) ringGlowMat.SetFloat(AlphaScaleId, 1f - t);
        }

        if (t >= 1f) Destroy(gameObject);
    }

    void EnsureVisualPivot()
    {
        if (visual == null)
            visual = transform.Find("Visual");

        if (visual == null)
        {
            var go = new GameObject("Visual");
            visual = go.transform;
            visual.SetParent(transform, false);
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var child = transform.GetChild(i);
                if (child == visual) continue;
                child.SetParent(visual, true);
            }
        }

        // Pastikan model berputar di poros tengahnya tanpa goyang ke samping.
        var renderers = visual.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return;

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);

        Vector3 localCenter = visual.InverseTransformPoint(bounds.center);
        if (Mathf.Abs(localCenter.x) > 0.005f || Mathf.Abs(localCenter.z) > 0.005f)
        {
            Vector3 shift = new Vector3(-localCenter.x, 0f, -localCenter.z);
            for (int i = 0; i < visual.childCount; i++)
                visual.GetChild(i).localPosition += shift;
        }
    }

    void SetupGlowVisuals()
    {
        if (visual == null) return;

        Color glowColor = useTypeGlowColor ? PowerUpGlowUtility.GetColor(type) : customGlowColor;

        edgeGlowMat = PowerUpGlowUtility.CreateEdgeGlowMaterial(
            glowColor,
            edgeExpand,
            useNormalExtrude: 0f,
            haloIntensity: glowIntensity,
            rimIntensity: glowIntensity * 0.85f,
            rimPower: 5.0f,
            pulseSpeed: 3.5f,
            pulseAmount: 0.14f);
        if (edgeGlowMat != null) ownedMaterials.Add(edgeGlowMat);

        var meshFilters = visual.GetComponentsInChildren<MeshFilter>(true);
        var centerBlock = new MaterialPropertyBlock();
        var skipBlock = new MaterialPropertyBlock();
        skipBlock.SetFloat(AlphaScaleId, 0f);

        foreach (var mf in meshFilters)
        {
            if (mf == null || mf.sharedMesh == null) continue;
            var mr = mf.GetComponent<MeshRenderer>();
            if (mr == null) continue;

            // Nyalakan emisi pada material pinggiran model (Material.004) jika ada.
            TintBorderSubmaterial(mr, glowColor);

            if (edgeGlowMat == null) continue;

            var srcMats = mr.sharedMaterials;
            int subCount = Mathf.Max(1, mf.sharedMesh.subMeshCount);
            bool hasOpaqueSubmesh = false;
            for (int s = 0; s < subCount; s++)
            {
                var src = s < srcMats.Length ? srcMats[s] : null;
                if (!IsTransparentOrIconMaterial(src))
                {
                    hasOpaqueSubmesh = true;
                    break;
                }
            }
            if (!hasOpaqueSubmesh) continue;

            var shellGo = new GameObject("GlowEdgeShell");
            shellGo.transform.SetParent(mf.transform, false);
            var shellMf = shellGo.AddComponent<MeshFilter>();
            shellMf.sharedMesh = mf.sharedMesh;

            var shellMr = shellGo.AddComponent<MeshRenderer>();
            var mats = new Material[subCount];
            for (int s = 0; s < subCount; s++) mats[s] = edgeGlowMat;
            shellMr.sharedMaterials = mats;
            shellMr.shadowCastingMode = ShadowCastingMode.Off;
            shellMr.receiveShadows = false;

            centerBlock.Clear();
            centerBlock.SetVector(MeshCenterId, mf.sharedMesh.bounds.center);
            for (int s = 0; s < subCount; s++)
            {
                var src = s < srcMats.Length ? srcMats[s] : null;
                shellMr.SetPropertyBlock(IsTransparentOrIconMaterial(src) ? skipBlock : centerBlock, s);
            }
        }

        if (enableGroundRing)
            CreateGroundRing(glowColor);

        if (enableGlowMotes)
            CreateGlowMotes(glowColor);
    }

    static bool IsTransparentOrIconMaterial(Material mat)
    {
        if (mat == null) return false;
        if (mat.name.Contains("Icon")) return true;
        if (mat.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT") || mat.IsKeywordEnabled("_ALPHATEST_ON")) return true;
        return mat.renderQueue >= (int)RenderQueue.AlphaTest;
    }

    void TintBorderSubmaterial(MeshRenderer mr, Color glowColor)
    {
        var shared = mr.sharedMaterials;
        bool changed = false;
        for (int i = 0; i < shared.Length; i++)
        {
            var src = shared[i];
            if (src == null) continue;
            // Material.004 adalah bingkai tepi pada model power-up FBX.
            if (!src.name.Contains("Material.004")) continue;

            var rimMat = new Material(src);
            rimMat.EnableKeyword("_EMISSION");
            if (rimMat.HasProperty(BaseColorId))
                rimMat.SetColor(BaseColorId, Color.Lerp(rimMat.GetColor(BaseColorId), glowColor, 0.18f));
            if (rimMat.HasProperty(EmissionColorId))
                rimMat.SetColor(EmissionColorId, glowColor * 0.32f);
            ownedMaterials.Add(rimMat);
            shared[i] = rimMat;
            changed = true;
        }
        if (changed) mr.sharedMaterials = shared;
    }

    void CreateGroundRing(Color glowColor)
    {
        ringGlowMat = PowerUpGlowUtility.CreateRingGlowMaterial(
            glowColor,
            ringRadius: 0.37f,
            ringWidth: 0.042f,
            innerGlow: 0.05f,
            intensity: 0.42f,
            pulseSpeed: 3.5f,
            spinSpeed: 2.5f);
        if (ringGlowMat == null) return;
        ownedMaterials.Add(ringGlowMat);

        var ringGo = new GameObject("GroundGlowRing");
        ringGo.transform.SetParent(transform, false);
        ringGo.transform.localPosition = new Vector3(0f, 0.025f, 0f);
        ringGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        ringGo.transform.localScale = groundRingBaseScale;

        ringGo.AddComponent<MeshFilter>().sharedMesh = PowerUpGlowUtility.GetQuadMesh();
        var mr = ringGo.AddComponent<MeshRenderer>();
        mr.sharedMaterial = ringGlowMat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;

        groundRing = ringGo.transform;
    }

    void CreateGlowMotes(Color glowColor)
    {
        var mat = PowerUpGlowUtility.GetSoftParticleMaterial();
        if (mat == null) return;

        var go = new GameObject("GlowMotes");
        go.transform.SetParent(visual, false);
        go.transform.localPosition = new Vector3(0f, 0.3f, 0f);

        glowMotes = go.AddComponent<ParticleSystem>();
        var main = glowMotes.main;
        main.loop = true;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.85f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.18f, 0.45f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
        main.gravityModifier = -0.22f;
        main.maxParticles = 16;
        main.startColor = Color.white;

        var emission = glowMotes.emission;
        emission.rateOverTime = 4.5f;

        var shape = glowMotes.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.34f;
        shape.radiusThickness = 0.15f;

        var col = glowMotes.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[]
            {
                new GradientColorKey(glowColor, 0f),
                new GradientColorKey(Color.Lerp(glowColor, Color.white, 0.35f), 0.4f),
                new GradientColorKey(glowColor, 1f),
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0.48f, 0.25f),
                new GradientAlphaKey(0f, 1f),
            });
        col.color = new ParticleSystem.MinMaxGradient(grad);

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
    }
}
