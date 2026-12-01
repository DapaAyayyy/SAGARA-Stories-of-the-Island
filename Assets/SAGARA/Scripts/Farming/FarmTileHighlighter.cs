using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Refined stylized farming tile selection brackets (4 clean L-corners with subtle breathing pulse
/// and contextual cozy tinting: warm cream-gold for planting, coastal aqua for watering,
/// gentle sage while growing, and harvest amber-gold when ripe).
/// </summary>
[DisallowMultipleComponent]
public sealed class FarmTileHighlighter : MonoBehaviour
{
    private static readonly Color ColorPlant   = new Color(0.99f, 0.90f, 0.58f, 0.95f);
    private static readonly Color ColorWater   = new Color(0.46f, 0.86f, 0.98f, 0.95f);
    private static readonly Color ColorGrowing = new Color(0.64f, 0.88f, 0.58f, 0.78f);
    private static readonly Color ColorHarvest = new Color(1.00f, 0.74f, 0.24f, 1.00f);

    [SerializeField] private Material highlightMaterial;

    private readonly LineRenderer[] cornerLines = new LineRenderer[4];
    private Material runtimeMaterial;
    private FarmTile activeTile;

    private void Awake()
    {
        Shader sh = Shader.Find("Sprites/Default");
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/Unlit");
        runtimeMaterial = sh != null ? new Material(sh) : (highlightMaterial != null ? new Material(highlightMaterial) : null);

        var root = new GameObject("FarmTileTarget");
        root.transform.SetParent(transform, false);

        for (int i = 0; i < 4; i++)
        {
            var cornerGo = new GameObject("Corner_" + i);
            cornerGo.transform.SetParent(root.transform, false);
            var lr = cornerGo.AddComponent<LineRenderer>();
            lr.sharedMaterial = runtimeMaterial != null ? runtimeMaterial : highlightMaterial;
            lr.useWorldSpace = true;
            lr.loop = false;
            lr.positionCount = 3;
            lr.numCornerVertices = 4;
            lr.numCapVertices = 4;
            lr.widthMultiplier = 0.056f;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.enabled = false;
            cornerLines[i] = lr;
        }
    }

    public void Show(FarmTile tile)
    {
        activeTile = tile;
        bool visible = tile != null;
        for (int i = 0; i < cornerLines.Length; i++)
        {
            if (cornerLines[i] != null) cornerLines[i].enabled = visible;
        }
        if (!visible) return;

        UpdateBrackets(tile);
    }

    private void UpdateBrackets(FarmTile tile)
    {
        MeshRenderer surface = tile.SoilRenderer;
        if (surface == null) return;

        Color col = ColorPlant;
        float pulseAmp = 0.015f;
        float pulseFreq = 3.2f;
        if (tile.Crop != null)
        {
            if (tile.Crop.IsMature)
            {
                col = ColorHarvest;
                pulseAmp = 0.028f;
                pulseFreq = 5.0f;
            }
            else if (tile.Crop.IsWatered)
            {
                col = ColorGrowing;
                pulseAmp = 0.008f;
            }
            else
            {
                col = ColorWater;
                pulseAmp = 0.020f;
            }
        }

        for (int i = 0; i < cornerLines.Length; i++)
        {
            if (cornerLines[i] != null)
            {
                cornerLines[i].startColor = col;
                cornerLines[i].endColor = col;
            }
        }
        if (runtimeMaterial != null && runtimeMaterial.HasProperty("_BaseColor"))
        {
            runtimeMaterial.SetColor("_BaseColor", col);
        }

        Bounds b = surface.localBounds;
        float expand = Mathf.Sin(Time.unscaledTime * pulseFreq) * pulseAmp;
        float pad = 0.035f - expand;
        float minX = b.min.x + pad;
        float maxX = b.max.x - pad;
        float minZ = b.min.z + pad;
        float maxZ = b.max.z - pad;
        float y = b.max.y;
        float armX = Mathf.Min(0.24f, (maxX - minX) * 0.28f);
        float armZ = Mathf.Min(0.24f, (maxZ - minZ) * 0.28f);

        Vector3 upLift = surface.transform.up * 0.055f;
        Transform t = surface.transform;

        // 0: Bottom-Left
        SetCorner(0,
            t.TransformPoint(new Vector3(minX, y, minZ + armZ)) + upLift,
            t.TransformPoint(new Vector3(minX, y, minZ)) + upLift,
            t.TransformPoint(new Vector3(minX + armX, y, minZ)) + upLift);
        // 1: Top-Left
        SetCorner(1,
            t.TransformPoint(new Vector3(minX + armX, y, maxZ)) + upLift,
            t.TransformPoint(new Vector3(minX, y, maxZ)) + upLift,
            t.TransformPoint(new Vector3(minX, y, maxZ - armZ)) + upLift);
        // 2: Top-Right
        SetCorner(2,
            t.TransformPoint(new Vector3(maxX, y, maxZ - armZ)) + upLift,
            t.TransformPoint(new Vector3(maxX, y, maxZ)) + upLift,
            t.TransformPoint(new Vector3(maxX - armX, y, maxZ)) + upLift);
        // 3: Bottom-Right
        SetCorner(3,
            t.TransformPoint(new Vector3(maxX - armX, y, minZ)) + upLift,
            t.TransformPoint(new Vector3(maxX, y, minZ)) + upLift,
            t.TransformPoint(new Vector3(maxX, y, minZ + armZ)) + upLift);
    }

    private void SetCorner(int idx, Vector3 a, Vector3 corner, Vector3 b)
    {
        LineRenderer lr = cornerLines[idx];
        if (lr == null) return;
        lr.SetPosition(0, a);
        lr.SetPosition(1, corner);
        lr.SetPosition(2, b);
    }

    private void OnDisable()
    {
        for (int i = 0; i < cornerLines.Length; i++)
        {
            if (cornerLines[i] != null) cornerLines[i].enabled = false;
        }
    }

    private void OnDestroy()
    {
        if (runtimeMaterial != null) Destroy(runtimeMaterial);
    }
}
