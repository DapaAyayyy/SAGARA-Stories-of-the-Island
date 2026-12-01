using UnityEngine;
using UnityEngine.UIElements;

namespace Sagara.UI
{
    /// <summary>
    /// Shared UI Toolkit vector drawing primitives (Painter2D &amp; MeshGenerationContext)
    /// and offscreen waypoint projection utilities used across SAGARA HUDs, minimaps,
    /// dialogues, and overlays.
    /// </summary>
    public static class SagaraUiDrawing
    {
        private static readonly Color32 DefaultScrimTop = new Color32(6, 10, 18, 0);
        private static readonly Color32 DefaultScrimMid = new Color32(6, 10, 18, 132);
        private static readonly Color32 DefaultScrimBottom = new Color32(6, 10, 18, 220);

        private static readonly Color32 DefaultMinimapInside = new Color32(16, 44, 58, 0);
        private static readonly Color32 DefaultMinimapEdge = new Color32(14, 38, 52, 92);

        private static readonly Color DefaultDiamondFill = new Color(0.98f, 0.78f, 0.28f);
        private static readonly Color DefaultDiamondStroke = new Color(0.36f, 0.22f, 0.06f);
        private static readonly Color DefaultDiamondCore = new Color(1f, 0.98f, 0.88f);

        /// <summary>
        /// Builds a closed clockwise rounded-rectangle path on <paramref name="painter"/>.
        /// Caller invokes <c>Fill()</c> and/or <c>Stroke()</c>.
        /// </summary>
        public static void DrawRoundedRect(Painter2D painter, Rect rect, float radius)
        {
            float r = Mathf.Min(radius, Mathf.Min(rect.width, rect.height) * 0.5f);
            float x0 = rect.xMin;
            float y0 = rect.yMin;
            float x1 = rect.xMax;
            float y1 = rect.yMax;
            painter.BeginPath();
            painter.MoveTo(new Vector2(x0 + r, y0));
            painter.LineTo(new Vector2(x1 - r, y0));
            painter.Arc(new Vector2(x1 - r, y0 + r), r, 270f, 360f, ArcDirection.Clockwise);
            painter.LineTo(new Vector2(x1, y1 - r));
            painter.Arc(new Vector2(x1 - r, y1 - r), r, 0f, 90f, ArcDirection.Clockwise);
            painter.LineTo(new Vector2(x0 + r, y1));
            painter.Arc(new Vector2(x0 + r, y1 - r), r, 90f, 180f, ArcDirection.Clockwise);
            painter.LineTo(new Vector2(x0, y0 + r));
            painter.Arc(new Vector2(x0 + r, y0 + r), r, 180f, 270f, ArcDirection.Clockwise);
            painter.ClosePath();
        }

        /// <summary>
        /// Builds a closed 4-vertex diamond path centered at <paramref name="center"/>.
        /// Caller invokes <c>Fill()</c> and/or <c>Stroke()</c>.
        /// </summary>
        public static void DrawDiamond(Painter2D painter, Vector2 center, float size)
        {
            painter.BeginPath();
            painter.MoveTo(center + Vector2.up * size);
            painter.LineTo(center + Vector2.right * size);
            painter.LineTo(center - Vector2.up * size);
            painter.LineTo(center - Vector2.right * size);
            painter.ClosePath();
        }

        /// <summary>
        /// Renders the signature SAGARA golden quest/speaker diamond icon at the element center.
        /// </summary>
        public static void DrawDiamondIcon(MeshGenerationContext ctx)
        {
            DrawDiamondIcon(ctx, 6.5f, 2.8f);
        }

        /// <summary>
        /// Renders the golden diamond icon with custom outer/inner radii.
        /// </summary>
        public static void DrawDiamondIcon(MeshGenerationContext ctx, float outerSize, float innerSize)
        {
            Vector2 c = ctx.visualElement.contentRect.center;
            var p = ctx.painter2D;
            p.fillColor = DefaultDiamondFill;
            p.strokeColor = DefaultDiamondStroke;
            p.lineWidth = 1.4f;
            DrawDiamond(p, c, outerSize);
            p.Fill();
            p.Stroke();

            p.fillColor = DefaultDiamondCore;
            DrawDiamond(p, c, innerSize);
            p.Fill();
        }

        /// <summary>
        /// Allocates a 6-vertex, 12-index vertical 3-stop bottom fade scrim mesh for dialogue overlays.
        /// </summary>
        public static void DrawFadeScrim(MeshGenerationContext ctx)
        {
            DrawFadeScrim(ctx, DefaultScrimTop, DefaultScrimMid, DefaultScrimBottom, 0.42f);
        }

        /// <summary>
        /// Allocates a 6-vertex, 12-index vertical 3-stop fade scrim mesh with custom stop colors.
        /// </summary>
        public static void DrawFadeScrim(
            MeshGenerationContext ctx,
            Color32 top,
            Color32 mid,
            Color32 bottom,
            float midRatio = 0.42f)
        {
            Rect r = ctx.visualElement.contentRect;
            if (r.width < 10f || r.height < 10f) return;

            var mesh = ctx.Allocate(6, 12);
            float my = r.height * midRatio;
            mesh.SetNextVertex(new Vertex { position = new Vector3(0f, 0f, Vertex.nearZ), tint = top });
            mesh.SetNextVertex(new Vertex { position = new Vector3(r.width, 0f, Vertex.nearZ), tint = top });
            mesh.SetNextVertex(new Vertex { position = new Vector3(0f, my, Vertex.nearZ), tint = mid });
            mesh.SetNextVertex(new Vertex { position = new Vector3(r.width, my, Vertex.nearZ), tint = mid });
            mesh.SetNextVertex(new Vertex { position = new Vector3(0f, r.height, Vertex.nearZ), tint = bottom });
            mesh.SetNextVertex(new Vertex { position = new Vector3(r.width, r.height, Vertex.nearZ), tint = bottom });

            mesh.SetNextIndex(0); mesh.SetNextIndex(1); mesh.SetNextIndex(3);
            mesh.SetNextIndex(0); mesh.SetNextIndex(3); mesh.SetNextIndex(2);
            mesh.SetNextIndex(2); mesh.SetNextIndex(3); mesh.SetNextIndex(5);
            mesh.SetNextIndex(2); mesh.SetNextIndex(5); mesh.SetNextIndex(4);
        }

        /// <summary>
        /// Allocates a circular annular rim vignette mesh (default 40 segments = 80 vertices)
        /// for circular compass minimaps.
        /// </summary>
        public static void DrawAnnularVignette(
            MeshGenerationContext context,
            int segments = 40,
            float innerRatio = 0.68f)
        {
            DrawAnnularVignette(context, DefaultMinimapInside, DefaultMinimapEdge, segments, innerRatio);
        }

        /// <summary>
        /// Allocates a circular annular rim vignette mesh with custom inner/edge tints.
        /// </summary>
        public static void DrawAnnularVignette(
            MeshGenerationContext context,
            Color32 inside,
            Color32 edge,
            int segments = 40,
            float innerRatio = 0.68f)
        {
            Rect bounds = context.visualElement.contentRect;
            Vector2 center = bounds.center;
            float radius = Mathf.Min(bounds.width, bounds.height) * 0.5f;
            if (radius <= 2f || segments < 3)
            {
                return;
            }

            var mesh = context.Allocate(segments * 2, segments * 6);
            for (int i = 0; i < segments; i++)
            {
                float angle = 2f * Mathf.PI * i / segments;
                Vector2 unit = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 inner = center + unit * (radius * innerRatio);
                Vector2 outer = center + unit * radius;
                mesh.SetNextVertex(new Vertex { position = new Vector3(inner.x, inner.y, Vertex.nearZ), tint = inside });
                mesh.SetNextVertex(new Vertex { position = new Vector3(outer.x, outer.y, Vertex.nearZ), tint = edge });
            }

            for (int i = 0; i < segments; i++)
            {
                ushort innerIdx = (ushort)(2 * i);
                ushort nextIdx = (ushort)(2 * ((i + 1) % segments));
                mesh.SetNextIndex(innerIdx);
                mesh.SetNextIndex((ushort)(innerIdx + 1));
                mesh.SetNextIndex((ushort)(nextIdx + 1));
                mesh.SetNextIndex(innerIdx);
                mesh.SetNextIndex((ushort)(nextIdx + 1));
                mesh.SetNextIndex(nextIdx);
            }
        }

        /// <summary>
        /// Clamps a normalized offscreen direction vector onto the rectangular HUD border
        /// using weighted L-infinity norm scaling so markers ride smoothly along screen edges.
        /// </summary>
        public static Vector2 ClampOffscreenDirectionLInf(
            Vector2 direction,
            float horizontalLimit = 0.43f,
            float verticalLimit = 0.41f)
        {
            Vector2 unit = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.up;
            float fit = Mathf.Max(
                Mathf.Abs(unit.x) / Mathf.Max(0.01f, horizontalLimit),
                Mathf.Abs(unit.y) / Mathf.Max(0.01f, verticalLimit));
            return unit / Mathf.Max(0.01f, fit);
        }

        /// <summary>
        /// Pure-math viewport projection + camera-space fallback for offscreen/behind-camera targets.
        /// Returns screen-centered offset in [-horizontalLimit, horizontalLimit] x [-verticalLimit, verticalLimit]
        /// with UI Toolkit Y-down coordinates.
        /// </summary>
        public static Vector2 ProjectWaypointDirection(
            Vector3 viewportPoint,
            Vector3 cameraLocalOffset,
            out bool offscreen,
            float horizontalLimit = 0.43f,
            float verticalLimit = 0.41f)
        {
            Vector2 direction = new Vector2(viewportPoint.x - 0.5f, 0.5f - viewportPoint.y);
            offscreen = viewportPoint.z <= 0.05f
                || Mathf.Abs(direction.x) > horizontalLimit
                || Mathf.Abs(direction.y) > verticalLimit;
            if (!offscreen)
            {
                return direction;
            }

            Vector2 cameraDirection = new Vector2(cameraLocalOffset.x, -cameraLocalOffset.y);
            return ClampOffscreenDirectionLInf(cameraDirection, horizontalLimit, verticalLimit);
        }

        /// <summary>
        /// Projects a 3D world point into UI Toolkit screen-centered coordinates using
        /// <see cref="Camera.WorldToViewportPoint(Vector3)"/> and camera-local <c>InverseTransformPoint</c>
        /// fallback when the target lies offscreen or behind the camera.
        /// </summary>
        public static Vector2 ProjectWorldWaypoint(
            Camera camera,
            Vector3 worldPoint,
            out bool offscreen,
            float horizontalLimit = 0.43f,
            float verticalLimit = 0.41f)
        {
            Vector3 viewportPoint = camera.WorldToViewportPoint(worldPoint);
            Vector3 local = camera.transform.InverseTransformPoint(worldPoint);
            return ProjectWaypointDirection(viewportPoint, local, out offscreen, horizontalLimit, verticalLimit);
        }
    }
}
