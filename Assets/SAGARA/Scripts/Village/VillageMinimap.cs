using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Minimap bundar di pojok kiri atas untuk scene desa. Tampilan dan kelas USS-nya
/// mengikuti minimap Dermaga (DermagaMinimap milik anggota 3) supaya UI semua map konsisten:
/// gambar peta bergeser mengikuti Player, panah biru = Player, berlian emas = tujuan quest.
/// </summary>
public sealed class VillageMinimap
{
    private const int ShadeSegments = 40;

    private readonly VisualElement root;
    private readonly VisualElement face;
    private readonly VisualElement artwork;
    private readonly VisualElement ink;
    private readonly Vector2 mapCenter;   // titik tengah gambar peta (dunia X, Z)
    private readonly float mapSpan;       // lebar area dunia yang tercakup gambar peta (meter)
    private readonly float visibleSpan;   // lebar area yang terlihat di minimap (meter)
    private readonly Vector2[] landmarks;

    private Vector2 playerPosition;
    private Vector2 heading = Vector2.up;
    private Vector2 goal;
    private Vector2 goalDirection = Vector2.up;
    private float pixelsPerMeter = 4f;
    private bool hasGoal;
    private bool outOfRange;

    public VillageMinimap(VisualElement parent, Texture2D map, Vector2 mapCenter, float mapSpan, float visibleSpan, Vector2[] landmarks)
    {
        this.mapCenter = mapCenter;
        this.mapSpan = Mathf.Max(1f, mapSpan);
        this.visibleSpan = Mathf.Max(1f, visibleSpan);
        this.landmarks = landmarks ?? new Vector2[0];

        root = Layer(parent, "coast-minimap");
        Layer(root, "coast-minimap-shadow");
        face = Layer(root, "coast-minimap-face");
        artwork = Layer(face, "coast-minimap-art");
        if (map)
        {
            artwork.style.backgroundImage = new StyleBackground(map);
        }

        var shade = Layer(face, "coast-minimap-shade");
        shade.generateVisualContent += DrawFalloff;
        ink = Layer(face, "coast-minimap-ink");
        ink.generateVisualContent += DrawMarkers;
        var bezel = Layer(root, "coast-minimap-dial");
        bezel.generateVisualContent += DrawBezel;
        var north = new Label("N") { pickingMode = PickingMode.Ignore }; // sama dengan minimap Dermaga
        north.AddToClassList("coast-minimap-north");
        root.Add(north);
    }

    public void Update(bool visible, Transform player, Transform target)
    {
        root.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        float diameter = face.layout.width;
        if (!visible || !player || diameter < 1f || float.IsNaN(diameter))
        {
            return;
        }

        Vector3 position = player.position;
        Vector3 forward = player.forward;
        playerPosition = new Vector2(position.x, position.z);
        var rawHeading = new Vector2(forward.x, -forward.z);
        if (rawHeading.sqrMagnitude > .0001f)
        {
            heading = rawHeading.normalized;
        }

        // Geser gambar peta supaya posisi Player selalu di tengah lingkaran.
        pixelsPerMeter = diameter / visibleSpan;
        float atlasSize = mapSpan * pixelsPerMeter;
        var northWest = new Vector2(mapCenter.x - mapSpan * .5f, mapCenter.y + mapSpan * .5f);
        var origin = new Vector2(playerPosition.x - northWest.x, northWest.y - playerPosition.y);
        artwork.style.width = atlasSize;
        artwork.style.height = atlasSize;
        artwork.style.left = diameter * .5f - origin.x * pixelsPerMeter;
        artwork.style.top = diameter * .5f - origin.y * pixelsPerMeter;

        hasGoal = target;
        if (hasGoal)
        {
            Vector3 delta = target.position - position;
            Vector2 offset = new Vector2(delta.x, -delta.z) * pixelsPerMeter;
            float innerRadius = diameter * .5f - 11f;
            outOfRange = offset.sqrMagnitude > innerRadius * innerRadius;
            goalDirection = offset.sqrMagnitude > .001f ? offset.normalized : Vector2.up;
            goal = Vector2.ClampMagnitude(offset, innerRadius);
        }

        ink.MarkDirtyRepaint();
    }

    private static void DrawFalloff(MeshGenerationContext context)
    {
        Rect bounds = context.visualElement.contentRect;
        Vector2 center = bounds.center;
        float radius = Mathf.Min(bounds.width, bounds.height) * .5f;
        if (radius <= 0f)
        {
            return;
        }

        var mesh = context.Allocate(ShadeSegments * 2, ShadeSegments * 6);
        var inside = new Color32(16, 44, 58, 0);
        var edge = new Color32(14, 38, 52, 92);
        for (int i = 0; i < ShadeSegments; i++)
        {
            float angle = 2f * Mathf.PI * i / ShadeSegments;
            var unit = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            Vector2 inner = center + unit * (radius * .68f);
            Vector2 outer = center + unit * radius;
            mesh.SetNextVertex(new Vertex { position = new Vector3(inner.x, inner.y, Vertex.nearZ), tint = inside });
            mesh.SetNextVertex(new Vertex { position = new Vector3(outer.x, outer.y, Vertex.nearZ), tint = edge });
        }

        for (int i = 0; i < ShadeSegments; i++)
        {
            var inner = (ushort)(2 * i);
            var next = (ushort)(2 * ((i + 1) % ShadeSegments));
            mesh.SetNextIndex(inner);
            mesh.SetNextIndex((ushort)(inner + 1));
            mesh.SetNextIndex((ushort)(next + 1));
            mesh.SetNextIndex(inner);
            mesh.SetNextIndex((ushort)(next + 1));
            mesh.SetNextIndex(next);
        }
    }

    private static void DrawBezel(MeshGenerationContext context)
    {
        Rect bounds = context.visualElement.contentRect;
        Vector2 center = bounds.center;
        float radius = Mathf.Min(bounds.width, bounds.height) * .5f - 1.5f;
        if (radius <= 4f)
        {
            return;
        }

        var painter = context.painter2D;
        painter.strokeColor = new Color(1f, .96f, .86f, .78f);
        painter.lineWidth = 1.6f;
        painter.BeginPath();
        painter.Arc(center, radius, 0f, 360f);
        painter.Stroke();

        painter.strokeColor = new Color(.94f, .82f, .52f, .38f);
        painter.lineWidth = 1f;
        painter.BeginPath();
        painter.Arc(center, radius - 3.5f, 0f, 360f);
        painter.Stroke();

        painter.fillColor = new Color(1f, .95f, .82f, .82f);
        foreach (float deg in new[] { 0f, 90f, 180f })
        {
            float rad = deg * Mathf.Deg2Rad;
            Vector2 pt = center + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * radius;
            painter.BeginPath();
            painter.Arc(pt, 2f, 0f, 360f);
            painter.Fill();
        }
    }

    private void DrawMarkers(MeshGenerationContext context)
    {
        var painter = context.painter2D;
        Rect rect = ink.contentRect;
        Vector2 center = rect.center;
        float radius = Mathf.Min(rect.width, rect.height) * .5f;
        painter.lineJoin = LineJoin.Round;
        painter.lineCap = LineCap.Round;

        // Titik penanda tempat penting (indeks 0 = Balai Desa terakota, berikutnya = Gerbang Dermaga teal).
        for (int i = 0; i < landmarks.Length; i++)
        {
            Color accent = i == 0
                ? new Color(0.88f, 0.44f, 0.28f, 0.92f)
                : new Color(0.24f, 0.66f, 0.68f, 0.92f);
            DrawLandmark(painter, center, radius, landmarks[i], accent);
        }

        // Kerucut arah pandang Player.
        var side = new Vector2(-heading.y, heading.x);
        painter.fillColor = new Color(0.55f, 0.94f, 1.0f, 0.22f);
        painter.BeginPath();
        painter.MoveTo(center);
        painter.LineTo(center + heading * 24f + side * 14f);
        painter.LineTo(center + heading * 27f);
        painter.LineTo(center + heading * 24f - side * 14f);
        painter.ClosePath();
        painter.Fill();

        // Berlian emas = tujuan quest (berdenyut).
        if (hasGoal)
        {
            Vector2 at = center + goal;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4.2f);
            painter.strokeColor = new Color(1f, .86f, .42f, .24f + .34f * (1f - pulse));
            painter.lineWidth = 1.6f;
            painter.BeginPath();
            painter.Arc(at, 6.5f + pulse * 4.2f, 0f, 360f);
            painter.Stroke();

            if (outOfRange)
            {
                Vector2 tip = at + goalDirection * 7.5f;
                var gSide = new Vector2(-goalDirection.y, goalDirection.x);
                painter.fillColor = new Color(1f, .90f, .52f, 1f);
                painter.strokeColor = new Color(.35f, .22f, .07f, .92f);
                painter.lineWidth = 1.1f;
                painter.BeginPath();
                painter.MoveTo(tip);
                painter.LineTo(at + goalDirection * 2.5f + gSide * 4.2f);
                painter.LineTo(at + goalDirection * 2.5f - gSide * 4.2f);
                painter.ClosePath();
                painter.Fill();
                painter.Stroke();
            }

            float s = outOfRange ? 4.8f : 6.0f;
            painter.fillColor = new Color(0.98f, 0.77f, 0.28f, 1f);
            painter.strokeColor = new Color(0.32f, 0.20f, 0.06f, 0.95f);
            painter.lineWidth = 1.4f;
            DrawDiamond(painter, at, s);
            painter.Fill();
            painter.Stroke();
            painter.fillColor = new Color(1f, 0.98f, 0.88f, 1f);
            DrawDiamond(painter, at, s * 0.46f);
            painter.Fill();
        }

        // Panah Player dengan bayangan.
        painter.fillColor = new Color(0.04f, 0.16f, 0.22f, 0.55f);
        DrawPlayerArrow(painter, center + new Vector2(0f, 1.4f), heading, side, 8.6f, 5.4f);
        painter.Fill();
        painter.fillColor = new Color(0.38f, 0.92f, 1.0f, 1f);
        painter.strokeColor = new Color(1f, 1f, 1f, 0.98f);
        painter.lineWidth = 1.65f;
        DrawPlayerArrow(painter, center, heading, side, 8.0f, 5.0f);
        painter.Fill();
        painter.Stroke();
    }

    private void DrawLandmark(Painter2D painter, Vector2 center, float radius, Vector2 worldXZ, Color accent)
    {
        Vector2 delta = worldXZ - playerPosition;
        Vector2 offset = new Vector2(delta.x, -delta.y) * pixelsPerMeter;
        if (offset.sqrMagnitude > (radius - 9f) * (radius - 9f))
        {
            return;
        }

        Vector2 p = center + offset;
        painter.fillColor = new Color(1f, 0.98f, 0.92f, 0.92f);
        painter.BeginPath();
        painter.Arc(p, 4.2f, 0f, 360f);
        painter.Fill();
        painter.fillColor = accent;
        painter.BeginPath();
        painter.Arc(p, 2.6f, 0f, 360f);
        painter.Fill();
    }

    private static void DrawDiamond(Painter2D painter, Vector2 at, float size)
    {
        painter.BeginPath();
        painter.MoveTo(at + Vector2.up * size);
        painter.LineTo(at + Vector2.right * size);
        painter.LineTo(at - Vector2.up * size);
        painter.LineTo(at - Vector2.right * size);
        painter.ClosePath();
    }

    private static void DrawPlayerArrow(Painter2D painter, Vector2 c, Vector2 fwd, Vector2 side, float tipLen, float wing)
    {
        painter.BeginPath();
        painter.MoveTo(c + fwd * tipLen);
        painter.LineTo(c - fwd * (tipLen * .58f) + side * wing);
        painter.LineTo(c - fwd * (tipLen * .22f));
        painter.LineTo(c - fwd * (tipLen * .58f) - side * wing);
        painter.ClosePath();
    }

    private static VisualElement Layer(VisualElement parent, string styleClass)
    {
        var layer = new VisualElement { pickingMode = PickingMode.Ignore };
        layer.AddToClassList(styleClass);
        parent.Add(layer);
        return layer;
    }
}
