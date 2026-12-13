using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Efek visual saat karakter menyerap power-up:
/// - Partikel energi tersedot masuk berputar ke pusat tubuh karakter.
/// - Dua cincin energi bercahaya menyapu dan menyusut masuk ke tubuh karakter.
/// - Aura glow di pinggiran tubuh karakter menyala sesaat disertai denyut skala ringan.
/// </summary>
[DisallowMultipleComponent]
public class PowerUpAbsorbEffect : MonoBehaviour
{
    static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
    static readonly int AlphaScaleId = Shader.PropertyToID("_AlphaScale");

    [Tooltip("Lama efek penyerapan di tubuh karakter (detik).")]
    [Min(0.1f)] public float duration = 0.55f;
    [Tooltip("Besar lonjakan skala karakter saat menyerap (0.12 = +12%).")]
    [Range(0f, 0.35f)] public float popAmount = 0.12f;
    [Tooltip("Lama lonjakan skala karakter (detik).")]
    [Min(0.05f)] public float popDuration = 0.24f;
    [Tooltip("Tinggi pusat penyerapan di tubuh karakter (unit).")]
    public float coreHeight = 0.52f;

    readonly List<Renderer> overlayRenderers = new List<Renderer>();
    Transform modelTransform;
    Vector3 modelBaseScale = Vector3.one;

    Transform ringLower;
    Transform ringUpper;
    ParticleSystem suctionParticles;
    Material edgeGlowMat;
    Material ringGlowMat;

    bool isSetup;
    float elapsed;
    bool playing;

    void Awake() => EnsureSetup();

    void OnDisable() => StopVisuals();

    void OnDestroy()
    {
        if (edgeGlowMat != null) Destroy(edgeGlowMat);
        if (ringGlowMat != null) Destroy(ringGlowMat);
    }

    public void Play(PowerUpType type)
    {
        EnsureSetup();
        Color glowColor = PowerUpGlowUtility.GetColor(type);

        if (edgeGlowMat != null)
        {
            edgeGlowMat.SetColor(GlowColorId, glowColor);
            edgeGlowMat.SetFloat(AlphaScaleId, 0f);
        }
        if (ringGlowMat != null)
        {
            ringGlowMat.SetColor(GlowColorId, glowColor);
            ringGlowMat.SetFloat(AlphaScaleId, 1f);
        }

        for (int i = 0; i < overlayRenderers.Count; i++)
        {
            if (overlayRenderers[i] != null) overlayRenderers[i].enabled = true;
        }

        if (ringLower != null) ringLower.gameObject.SetActive(true);
        if (ringUpper != null) ringUpper.gameObject.SetActive(true);

        if (suctionParticles != null)
        {
            UpdateParticleGradient(glowColor);
            suctionParticles.Play(false);
            suctionParticles.Emit(24);
        }

        elapsed = 0f;
        playing = true;
        ApplyFrame(0f);
    }

    void Update()
    {
        if (!playing) return;

        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, duration));
        ApplyFrame(t);

        if (t >= 1f) StopVisuals();
    }

    void ApplyFrame(float t)
    {
        // Nyala pinggiran tubuh karakter memuncak cepat lalu meredup halus.
        float glowCurve = Mathf.Sin(Mathf.Pow(t, 0.55f) * Mathf.PI);
        if (edgeGlowMat != null)
            edgeGlowMat.SetFloat(AlphaScaleId, glowCurve * 1.45f);

        // Denyut skala singkat pada model karakter.
        if (modelTransform != null)
        {
            float popT = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, popDuration));
            float pop = 1f + popAmount * Mathf.Sin(popT * Mathf.PI);
            modelTransform.localScale = modelBaseScale * pop;
        }

        // Cincin energi menyapu & menyusut masuk ke pusat tubuh karakter.
        if (ringLower != null)
        {
            float y = Mathf.Lerp(0.05f, coreHeight + 0.35f, t);
            float scale = Mathf.Lerp(1.35f, 0.25f, t);
            ringLower.localPosition = new Vector3(0f, y, 0f);
            ringLower.localScale = Vector3.one * scale;
            ringLower.localRotation = Quaternion.Euler(90f, t * 240f, 0f);
        }

        if (ringUpper != null)
        {
            float t2 = Mathf.Clamp01((t - 0.1f) / 0.9f);
            float y = Mathf.Lerp(coreHeight + 0.52f, coreHeight - 0.05f, t2);
            float scale = Mathf.Lerp(1.25f, 0.2f, t2);
            ringUpper.localPosition = new Vector3(0f, y, 0f);
            ringUpper.localScale = Vector3.one * scale;
            ringUpper.localRotation = Quaternion.Euler(90f, -t2 * 280f, 0f);
        }

        if (ringGlowMat != null)
            ringGlowMat.SetFloat(AlphaScaleId, Mathf.Sin(t * Mathf.PI) * 1.35f);
    }

    void StopVisuals()
    {
        playing = false;
        if (modelTransform != null)
            modelTransform.localScale = modelBaseScale;

        for (int i = 0; i < overlayRenderers.Count; i++)
        {
            if (overlayRenderers[i] != null) overlayRenderers[i].enabled = false;
        }
        if (ringLower != null) ringLower.gameObject.SetActive(false);
        if (ringUpper != null) ringUpper.gameObject.SetActive(false);
    }

    void EnsureSetup()
    {
        if (isSetup) return;
        isSetup = true;

        modelTransform = transform.Find("Model");
        if (modelTransform == null && transform.childCount > 0)
        {
            var firstRenderer = GetComponentInChildren<Renderer>(true);
            if (firstRenderer != null && firstRenderer.transform != transform)
                modelTransform = firstRenderer.transform;
        }
        if (modelTransform != null)
            modelBaseScale = modelTransform.localScale;

        edgeGlowMat = PowerUpGlowUtility.CreateEdgeGlowMaterial(
            Color.cyan,
            expand: 0.018f,
            useNormalExtrude: 1f,
            haloIntensity: 0.95f,
            rimIntensity: 1.85f,
            rimPower: 2.0f,
            pulseSpeed: 8f,
            pulseAmount: 0.15f);

        CreateCharacterGlowOverlays();
        CreateAbsorptionRings();
        CreateSuctionParticles();
        StopVisuals();
    }

    void CreateCharacterGlowOverlays()
    {
        if (edgeGlowMat == null) return;

        var skinned = GetComponentsInChildren<SkinnedMeshRenderer>(true);
        for (int i = 0; i < skinned.Length; i++)
        {
            var src = skinned[i];
            if (src == null || src.sharedMesh == null || src.name.StartsWith("AbsorbGlow")) continue;

            var go = new GameObject("AbsorbGlowOverlay");
            go.transform.SetParent(src.transform.parent, false);
            go.transform.localPosition = src.transform.localPosition;
            go.transform.localRotation = src.transform.localRotation;
            go.transform.localScale = src.transform.localScale;

            var smr = go.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = src.sharedMesh;
            smr.bones = src.bones;
            smr.rootBone = src.rootBone;
            smr.updateWhenOffscreen = src.updateWhenOffscreen;
            smr.shadowCastingMode = ShadowCastingMode.Off;
            smr.receiveShadows = false;
            smr.sharedMaterials = BuildMaterialArray(src.sharedMaterials.Length, edgeGlowMat);
            smr.enabled = false;
            overlayRenderers.Add(smr);
        }

        var meshes = GetComponentsInChildren<MeshFilter>(true);
        for (int i = 0; i < meshes.Length; i++)
        {
            var mf = meshes[i];
            if (mf == null || mf.sharedMesh == null || mf.name.StartsWith("Absorb")) continue;
            var srcMr = mf.GetComponent<MeshRenderer>();
            if (srcMr == null) continue;

            var go = new GameObject("AbsorbGlowOverlay");
            go.transform.SetParent(mf.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;

            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.sharedMaterials = BuildMaterialArray(Mathf.Max(1, mf.sharedMesh.subMeshCount), edgeGlowMat);
            mr.enabled = false;
            overlayRenderers.Add(mr);
        }
    }

    static Material[] BuildMaterialArray(int count, Material mat)
    {
        int len = Mathf.Max(1, count);
        var arr = new Material[len];
        for (int i = 0; i < len; i++) arr[i] = mat;
        return arr;
    }

    void CreateAbsorptionRings()
    {
        ringGlowMat = PowerUpGlowUtility.CreateRingGlowMaterial(
            Color.cyan,
            ringRadius: 0.38f,
            ringWidth: 0.08f,
            innerGlow: 0.06f,
            intensity: 1.5f,
            pulseSpeed: 10f,
            spinSpeed: 6f);
        if (ringGlowMat == null) return;

        ringLower = CreateRingObject("AbsorbRingLower");
        ringUpper = CreateRingObject("AbsorbRingUpper");
    }

    Transform CreateRingObject(string objName)
    {
        var go = new GameObject(objName);
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = PowerUpGlowUtility.GetQuadMesh();
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = ringGlowMat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        go.SetActive(false);
        return go.transform;
    }

    void CreateSuctionParticles()
    {
        var mat = PowerUpGlowUtility.GetSoftParticleMaterial();
        if (mat == null) return;

        var go = new GameObject("AbsorbSuctionParticles");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, coreHeight, 0f);

        suctionParticles = go.AddComponent<ParticleSystem>();
        suctionParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = suctionParticles.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = 0.4f;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.42f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
        main.maxParticles = 48;
        main.startColor = Color.white;

        var emission = suctionParticles.emission;
        emission.rateOverTime = 0f;

        var shape = suctionParticles.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.85f;
        shape.radiusThickness = 0.25f;

        // Tarik partikel berputar masuk menuju pusat tubuh karakter.
        var vel = suctionParticles.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = new ParticleSystem.MinMaxCurve(0f);
        vel.y = new ParticleSystem.MinMaxCurve(0f);
        vel.z = new ParticleSystem.MinMaxCurve(0f);
        vel.orbitalX = new ParticleSystem.MinMaxCurve(0f);
        vel.orbitalY = new ParticleSystem.MinMaxCurve(4.4f);
        vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f);
        vel.radial = new ParticleSystem.MinMaxCurve(-3.1f);

        var sol = suctionParticles.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.35f),
            new Keyframe(0.25f, 1.1f),
            new Keyframe(1f, 0.05f)));

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    void UpdateParticleGradient(Color glowColor)
    {
        if (suctionParticles == null) return;
        var col = suctionParticles.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[]
            {
                new GradientColorKey(glowColor, 0f),
                new GradientColorKey(Color.Lerp(glowColor, Color.white, 0.65f), 0.7f),
                new GradientColorKey(Color.white, 1f),
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(1f, 0.2f),
                new GradientAlphaKey(0f, 1f),
            });
        col.color = new ParticleSystem.MinMaxGradient(grad);
    }
}
