using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Utilitas bersama untuk warna tema power-up, shader glow pinggiran/cincin, mesh quad, dan partikel lembut.
/// </summary>
public static class PowerUpGlowUtility
{
    public const string EdgeGlowResourcePath = "VFX/M_PowerUpEdgeGlow";
    public const string RingGlowResourcePath = "VFX/M_PowerUpRingGlow";
    public const string EdgeGlowShaderName = "Custom/PowerUpEdgeGlow";
    public const string RingGlowShaderName = "Custom/PowerUpRingGlow";

    static Material edgeBaseMat;
    static Material ringBaseMat;
    static Material softParticleMat;
    static Texture2D softParticleTex;
    static Mesh quadMesh;

    public static Color GetColor(PowerUpType type)
    {
        switch (type)
        {
            case PowerUpType.ExtraBomb:  return new Color(0.22f, 0.85f, 1.00f, 1f); // Cyan elektrik
            case PowerUpType.BlastRange: return new Color(1.00f, 0.48f, 0.08f, 1f); // Oranye api terang
            case PowerUpType.SpeedBoost: return new Color(0.86f, 0.34f, 1.00f, 1f); // Ungu neon
            default:                     return new Color(0.22f, 0.85f, 1.00f, 1f);
        }
    }

    public static Material CreateEdgeGlowMaterial(
        Color color,
        float expand,
        float useNormalExtrude,
        float haloIntensity,
        float rimIntensity,
        float rimPower,
        float pulseSpeed,
        float pulseAmount)
    {
        Material baseMat = GetEdgeGlowBaseMaterial();
        Material mat = baseMat != null ? new Material(baseMat) : null;
        if (mat == null) return null;

        mat.SetColor("_GlowColor", color);
        mat.SetFloat("_Expand", expand);
        mat.SetFloat("_UseNormalExtrude", useNormalExtrude);
        mat.SetFloat("_HaloIntensity", haloIntensity);
        mat.SetFloat("_RimIntensity", rimIntensity);
        mat.SetFloat("_RimPower", rimPower);
        mat.SetFloat("_PulseSpeed", pulseSpeed);
        mat.SetFloat("_PulseAmount", pulseAmount);
        mat.SetFloat("_AlphaScale", 1f);
        return mat;
    }

    public static Material CreateRingGlowMaterial(
        Color color,
        float ringRadius,
        float ringWidth,
        float innerGlow,
        float intensity,
        float pulseSpeed,
        float spinSpeed)
    {
        Material baseMat = GetRingGlowBaseMaterial();
        Material mat = baseMat != null ? new Material(baseMat) : null;
        if (mat == null) return null;

        mat.SetColor("_GlowColor", color);
        mat.SetFloat("_RingRadius", ringRadius);
        mat.SetFloat("_RingWidth", ringWidth);
        mat.SetFloat("_InnerGlow", innerGlow);
        mat.SetFloat("_Intensity", intensity);
        mat.SetFloat("_PulseSpeed", pulseSpeed);
        mat.SetFloat("_SpinSpeed", spinSpeed);
        mat.SetFloat("_AlphaScale", 1f);
        return mat;
    }

    static Material GetEdgeGlowBaseMaterial()
    {
        if (edgeBaseMat != null) return edgeBaseMat;
        edgeBaseMat = Resources.Load<Material>(EdgeGlowResourcePath);
        if (edgeBaseMat != null) return edgeBaseMat;

        var shader = Shader.Find(EdgeGlowShaderName);
        if (shader != null) edgeBaseMat = new Material(shader);
        return edgeBaseMat;
    }

    static Material GetRingGlowBaseMaterial()
    {
        if (ringBaseMat != null) return ringBaseMat;
        ringBaseMat = Resources.Load<Material>(RingGlowResourcePath);
        if (ringBaseMat != null) return ringBaseMat;

        var shader = Shader.Find(RingGlowShaderName);
        if (shader != null) ringBaseMat = new Material(shader);
        return ringBaseMat;
    }

    public static Material GetSoftParticleMaterial()
    {
        if (softParticleMat != null) return softParticleMat;

        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null) return null;

        Texture2D tex = GetSoftParticleTexture();
        var m = new Material(shader);
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
        m.mainTexture = tex;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
        if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
        if (m.HasProperty("_ColorMode")) m.SetFloat("_ColorMode", 0f);
        if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
        if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 2f);
        if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)BlendMode.One);
        if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
        if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
        if (m.HasProperty("_Cull")) m.SetFloat("_Cull", (float)CullMode.Off);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)RenderQueue.Transparent;

        softParticleMat = m;
        return softParticleMat;
    }

    static Texture2D GetSoftParticleTexture()
    {
        if (softParticleTex != null) return softParticleTex;
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "T_PowerUpGlowSoft",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = (x + 0.5f) / size * 2f - 1f;
            float dy = (y + 0.5f) / size * 2f - 1f;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            float a = Mathf.Clamp01(1f - r);
            a = a * a * (3f - 2f * a);
            px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        softParticleTex = tex;
        return softParticleTex;
    }

    public static Mesh GetQuadMesh()
    {
        if (quadMesh != null) return quadMesh;
        var m = new Mesh { name = "PowerUpQuadMesh" };
        m.vertices = new[]
        {
            new Vector3(-0.5f, -0.5f, 0f),
            new Vector3( 0.5f, -0.5f, 0f),
            new Vector3( 0.5f,  0.5f, 0f),
            new Vector3(-0.5f,  0.5f, 0f),
        };
        m.uv = new[]
        {
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(1f, 1f),
            new Vector2(0f, 1f),
        };
        m.normals = new[]
        {
            Vector3.back, Vector3.back, Vector3.back, Vector3.back
        };
        m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        m.RecalculateBounds();
        quadMesh = m;
        return quadMesh;
    }
}
