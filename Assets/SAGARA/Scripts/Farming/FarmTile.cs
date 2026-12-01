using UnityEngine;

/// <summary>
/// Single farmable soil tile with smooth hydration color/sheen transitions and localized tactile
/// planting, watering splash, and harvest soil-clod VFX (preserving 100% of existing tile mechanics).
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(MeshRenderer))]
public sealed class FarmTile : MonoBehaviour
{
    private static readonly int BaseColorProperty = Shader.PropertyToID("_BaseColor");
    private static readonly int SmoothnessProperty = Shader.PropertyToID("_Smoothness");

    [SerializeField] private CropGrowth cropPrefab;
    [SerializeField] private Color wateredTint = new Color(0.60f, 0.54f, 0.49f, 1f);

    public MeshRenderer SoilRenderer { get; private set; }
    public CropGrowth Crop { get; private set; }
    public bool IsWatered => Crop != null && Crop.IsWatered;

    private MaterialPropertyBlock soilProperties;
    private Color dryColor;
    private float wetnessBlend;

    private static ParticleSystem sharedSoilPuff;
    private static ParticleSystem sharedWaterSplash;
    private static ParticleSystem sharedHarvestBurst;

    private void Awake()
    {
        SoilRenderer = GetComponent<MeshRenderer>();
        soilProperties = new MaterialPropertyBlock();
        dryColor = SoilRenderer.sharedMaterial != null && SoilRenderer.sharedMaterial.HasProperty(BaseColorProperty)
            ? SoilRenderer.sharedMaterial.GetColor(BaseColorProperty)
            : Color.white;
        wetnessBlend = 0f;
        ApplySoilVisual(0f);
    }

    private void Update()
    {
        float targetWet = IsWatered ? 1f : 0f;
        if (!Mathf.Approximately(wetnessBlend, targetWet))
        {
            wetnessBlend = Mathf.MoveTowards(wetnessBlend, targetWet, Time.deltaTime * (targetWet > wetnessBlend ? 2.4f : 1.5f));
            ApplySoilVisual(wetnessBlend);
        }
    }

    public bool TryPlant(CropDefinition definition)
    {
        if (Crop != null || cropPrefab == null
            || definition == null || !definition.IsValid)
        {
            return false;
        }

        Vector3 surfaceCenter = SoilRenderer.localBounds.center;
        surfaceCenter.y = SoilRenderer.localBounds.max.y;
        Vector3 worldPos = SoilRenderer.transform.TransformPoint(surfaceCenter);
        CropGrowth instance = Instantiate(cropPrefab, worldPos, transform.rotation);
        instance.transform.SetParent(transform, true);
        instance.Initialize(definition);
        Crop = instance;
        Crop.Changed += RefreshSoil;
        PlayPlantBurst();
        RefreshSoil();
        return true;
    }

    public bool TryWater()
    {
        if (Crop == null || !Crop.TryWater())
        {
            return false;
        }

        Crop.PlayWaterReaction();
        PlayWaterSplash();
        return true;
    }

    public bool TryHarvest(out CropDefinition definition, out int amount)
    {
        definition = null;
        amount = 0;
        if (Crop == null || !Crop.IsMature)
        {
            return false;
        }

        definition = Crop.Definition;
        amount = definition.HarvestYield;
        PlayHarvestBurst();
        Crop.Changed -= RefreshSoil;
        Crop.gameObject.SetActive(false);
        Destroy(Crop.gameObject);
        Crop = null;
        RefreshSoil();
        return true;
    }

    public void PlayPlantBurst()
    {
        EnsureSharedVfx();
        if (!sharedSoilPuff || !SoilRenderer) return;
        Vector3 c = GetSurfaceCenterWorld();
        for (int i = 0; i < 10; i++)
        {
            Vector2 r = Random.insideUnitCircle * 0.24f;
            var ep = new ParticleSystem.EmitParams
            {
                position = c + new Vector3(r.x, 0.03f, r.y),
                velocity = new Vector3(r.x * 2.2f, Random.Range(0.95f, 1.65f), r.y * 2.2f),
                startSize = Random.Range(0.045f, 0.085f),
                startLifetime = Random.Range(0.28f, 0.48f),
                startColor = Color.Lerp(new Color(0.55f, 0.36f, 0.22f, 0.95f), new Color(0.42f, 0.27f, 0.16f, 0.95f), Random.value)
            };
            sharedSoilPuff.Emit(ep, 1);
        }
    }

    public void PlayWaterSplash()
    {
        EnsureSharedVfx();
        if (!sharedWaterSplash || !SoilRenderer) return;
        Vector3 c = GetSurfaceCenterWorld();
        for (int i = 0; i < 14; i++)
        {
            Vector2 r = Random.insideUnitCircle * 0.30f;
            var ep = new ParticleSystem.EmitParams
            {
                position = c + new Vector3(r.x, 0.04f, r.y),
                velocity = new Vector3(r.x * 1.8f, Random.Range(0.55f, 1.15f), r.y * 1.8f),
                startSize = Random.Range(0.04f, 0.075f),
                startLifetime = Random.Range(0.22f, 0.42f),
                startColor = new Color(0.68f, 0.92f, 1f, 0.82f)
            };
            sharedWaterSplash.Emit(ep, 1);
        }
    }

    public void PlayHarvestBurst()
    {
        EnsureSharedVfx();
        if (!sharedHarvestBurst || !SoilRenderer) return;
        Vector3 c = GetSurfaceCenterWorld();
        // Warm soil tuft + fresh leaf bits (restrained, tactile — zero noisy sparkles!)
        for (int i = 0; i < 12; i++)
        {
            Vector2 r = Random.insideUnitCircle * 0.26f;
            bool isLeaf = i < 5;
            var ep = new ParticleSystem.EmitParams
            {
                position = c + new Vector3(r.x, isLeaf ? 0.14f : 0.04f, r.y),
                velocity = new Vector3(r.x * 2.4f, Random.Range(1.25f, 2.20f), r.y * 2.4f),
                startSize = isLeaf ? Random.Range(0.06f, 0.095f) : Random.Range(0.045f, 0.075f),
                startLifetime = Random.Range(0.32f, 0.56f),
                startColor = isLeaf
                    ? new Color(0.32f, 0.72f, 0.34f, 0.95f)
                    : new Color(0.52f, 0.34f, 0.20f, 0.92f)
            };
            sharedHarvestBurst.Emit(ep, 1);
        }
    }

    private Vector3 GetSurfaceCenterWorld()
    {
        Vector3 center = SoilRenderer.localBounds.center;
        center.y = SoilRenderer.localBounds.max.y;
        return SoilRenderer.transform.TransformPoint(center);
    }

    private void RefreshSoil()
    {
        SoilRenderer.enabled = true;
    }

    private void ApplySoilVisual(float wet)
    {
        if (!SoilRenderer) return;
        Color targetWet = dryColor * wateredTint;
        Color color = Color.Lerp(dryColor, targetWet, wet);
        color.a = dryColor.a;
        SoilRenderer.GetPropertyBlock(soilProperties);
        soilProperties.SetColor(BaseColorProperty, color);
        soilProperties.SetFloat(SmoothnessProperty, Mathf.Lerp(0.06f, 0.28f, wet));
        SoilRenderer.SetPropertyBlock(soilProperties);
    }

    private static void EnsureSharedVfx()
    {
        if (sharedSoilPuff != null && sharedWaterSplash != null && sharedHarvestBurst != null) return;

        var host = GameObject.Find("_SagaraFarmingVfxPool");
        if (host == null) host = new GameObject("_SagaraFarmingVfxPool");

        if (sharedSoilPuff == null) sharedSoilPuff = CreateSimplePool(host.transform, "SoilPuff", gravity: 1.4f, soft: false);
        if (sharedWaterSplash == null) sharedWaterSplash = CreateSimplePool(host.transform, "WaterSplash", gravity: 1.1f, soft: true);
        if (sharedHarvestBurst == null) sharedHarvestBurst = CreateSimplePool(host.transform, "HarvestTuft", gravity: 1.5f, soft: false);
    }

    private static ParticleSystem CreateSimplePool(Transform parent, string name, float gravity, bool soft)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = gravity;
        main.maxParticles = 120;
        var em = ps.emission;
        em.enabled = false;
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.15f));

        var rend = ps.GetComponent<ParticleSystemRenderer>();
        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        var mat = new Material(sh);
        mat.SetTexture("_BaseMap", CreateDiscTexture(soft ? 1.8f : 0.7f));
        mat.SetFloat("_Surface", 1f);
        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetInt("_ZWrite", 0);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = 3000;
        rend.sharedMaterial = mat;
        return ps;
    }

    private static Texture2D CreateDiscTexture(float falloff)
    {
        const int sz = 32;
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        float half = (sz - 1) * 0.5f;
        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = r >= 1f ? 0f : Mathf.Pow(1f - r, falloff);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        tex.Apply();
        return tex;
    }

    private void OnDestroy()
    {
        if (Crop != null)
        {
            Crop.Changed -= RefreshSoil;
        }
    }
}
