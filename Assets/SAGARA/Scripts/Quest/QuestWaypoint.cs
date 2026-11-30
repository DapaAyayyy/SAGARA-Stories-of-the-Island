using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

internal sealed class QuestWaypoint
{
    private readonly VisualElement parent;
    private readonly VisualElement marker;
    private readonly VisualElement canvas;
    private readonly Label distanceLabel;
    private bool offscreen;
    private Vector2 bearing = Vector2.right;

    public QuestWaypoint(VisualElement parent, FontAsset font)
    {
        this.parent = parent;
        marker = new VisualElement { pickingMode = PickingMode.Ignore };
        marker.AddToClassList("coast-marker");
        marker.style.display = DisplayStyle.None;
        parent.Add(marker);

        canvas = new VisualElement { pickingMode = PickingMode.Ignore };
        canvas.AddToClassList("coast-marker-canvas");
        canvas.generateVisualContent += DrawBeacon;
        marker.Add(canvas);

        distanceLabel = new Label { pickingMode = PickingMode.Ignore };
        distanceLabel.AddToClassList("coast-marker-distance");
        if (font != null) distanceLabel.style.unityFontDefinition = FontDefinition.FromSDFFont(font);
        marker.Add(distanceLabel);
    }

    public void Remove() => marker.RemoveFromHierarchy();

    public void Update(bool visible, Transform target, float distance)
    {
        Camera camera = Camera.main;
        float width = parent.layout.width;
        float height = parent.layout.height;
        if (!visible || !camera || !target || width < 1f || height < 1f)
        {
            marker.style.display = DisplayStyle.None;
            return;
        }

        const float horizontalLimit = .43f;
        const float verticalLimit = .41f;
        Vector3 worldPoint = target.position + Vector3.up * .9f;
        Vector3 point = camera.WorldToViewportPoint(worldPoint);
        var direction = new Vector2(point.x - .5f, .5f - point.y);
        offscreen = point.z <= .05f || Mathf.Abs(direction.x) > horizontalLimit || Mathf.Abs(direction.y) > verticalLimit;
        if (offscreen)
        {
            Vector3 local = camera.transform.InverseTransformPoint(worldPoint);
            var cameraDirection = new Vector2(local.x, -local.y);
            direction = cameraDirection.sqrMagnitude > .0001f ? cameraDirection.normalized : Vector2.up;
            float fit = Mathf.Max(Mathf.Abs(direction.x) / horizontalLimit, Mathf.Abs(direction.y) / verticalLimit);
            direction /= Mathf.Max(.01f, fit);
        }

        marker.style.left = width * (.5f + direction.x) - 44f;
        marker.style.top = height * (.5f + direction.y) - 34f;
        var screenDirection = new Vector2(direction.x * width, direction.y * height);
        bearing = screenDirection.sqrMagnitude > .001f ? screenDirection.normalized : Vector2.right;
        canvas.MarkDirtyRepaint();
        distanceLabel.text = $"{Mathf.CeilToInt(distance)} m";
        marker.style.display = DisplayStyle.Flex;
    }

    private void DrawBeacon(MeshGenerationContext context)
    {
        Painter2D painter = context.painter2D;
        Vector2 center = context.visualElement.contentRect.center;
        float pulse = .5f + .5f * Mathf.Sin(Time.unscaledTime * 4f);
        painter.lineJoin = LineJoin.Round;
        painter.strokeColor = new Color(1f, .88f, .46f, .52f * (1f - pulse));
        painter.lineWidth = 1.8f;
        painter.BeginPath();
        painter.Arc(center, 10.5f + pulse * 6.5f, 0f, 360f);
        painter.Stroke();

        painter.fillColor = new Color(.06f, .12f, .14f, .55f);
        DrawDiamond(painter, center + new Vector2(0f, 1.8f), 11.4f);
        painter.Fill();
        painter.fillColor = new Color(.98f, .78f, .28f, 1f);
        painter.strokeColor = new Color(.36f, .22f, .06f, .95f);
        painter.lineWidth = 1.8f;
        DrawDiamond(painter, center, 10.4f);
        painter.Fill();
        painter.Stroke();
        painter.fillColor = new Color(1f, .99f, .90f, 1f);
        DrawDiamond(painter, center, 4.9f);
        painter.Fill();

        if (!offscreen) return;

        var side = new Vector2(-bearing.y, bearing.x);
        Vector2 arrowBase = center + bearing * 13.5f;
        painter.fillColor = new Color(1f, .92f, .58f, 1f);
        painter.strokeColor = new Color(.30f, .19f, .06f, .95f);
        painter.lineWidth = 1.4f;
        painter.BeginPath();
        painter.MoveTo(center + bearing * 21.5f);
        painter.LineTo(arrowBase + side * 5.2f);
        painter.LineTo(center + bearing * 15.2f);
        painter.LineTo(arrowBase - side * 5.2f);
        painter.ClosePath();
        painter.Fill();
        painter.Stroke();
    }

    internal static void DrawDiamond(Painter2D painter, Vector2 center, float size)
    {
        painter.BeginPath();
        painter.MoveTo(center + Vector2.up * size);
        painter.LineTo(center + Vector2.right * size);
        painter.LineTo(center - Vector2.up * size);
        painter.LineTo(center - Vector2.right * size);
        painter.ClosePath();
    }
}
