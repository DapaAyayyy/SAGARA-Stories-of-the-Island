using UnityEngine;
using UnityEngine.UIElements;

namespace Sagara.UI
{
    /// <summary>
    /// Shared pixel-identical [E] interaction prompt renderer & positioner used by both
    /// DermagaCleanupHud (DermagaV2) and VillageHud (MainVillage / MainVillage_Festival).
    /// </summary>
    public static class CoastalActionPromptRenderer
    {
        public static void PositionPrompt(
            VisualElement actionButton,
            VisualElement container,
            Transform player,
            float actionVis,
            float smoothVis)
        {
            Camera cam = Camera.main;
            if (!cam || !player || actionButton == null || container == null)
            {
                return;
            }

            Vector3 point = cam.WorldToViewportPoint(player.position + Vector3.up * 0.85f);
            float width = container.layout.width;
            float height = container.layout.height;
            if (width <= 0f || height <= 0f)
            {
                return;
            }

            bool left = point.x >= 0.66f;
            float slide = (1f - smoothVis) * (left ? 14f : -14f);
            actionButton.style.left = Mathf.Clamp(point.x * width + (left ? -56f : 56f) + slide, 54f, width - 54f);
            actionButton.style.top = Mathf.Clamp((1f - point.y) * height + 8f, 108f, height - 68f);
            actionButton.style.translate = new Translate(left ? Length.Percent(-100f) : 0f, Length.Percent(-50f));
        }

        public static void DrawArrow(MeshGenerationContext ctx, bool isQuestStyle)
        {
            Rect r = ctx.visualElement.contentRect;
            float cx = r.width * 0.5f;
            float cy = r.height * 0.5f;
            const float w = 4.2f;
            const float h = 6.2f;
            var p = ctx.painter2D;
            p.lineJoin = LineJoin.Round;

            p.fillColor = new Color(0.05f, 0.10f, 0.14f, 0.58f);
            p.BeginPath();
            p.MoveTo(new Vector2(cx - w + 0.6f, cy - h + 1.2f));
            p.LineTo(new Vector2(cx + w + 0.6f, cy + 1.2f));
            p.LineTo(new Vector2(cx - w + 0.6f, cy + h + 1.2f));
            p.ClosePath();
            p.Fill();

            p.fillColor = isQuestStyle
                ? new Color(1f, 0.90f, 0.56f, 0.98f)
                : new Color(1f, 0.99f, 0.96f, 0.96f);
            p.BeginPath();
            p.MoveTo(new Vector2(cx - w, cy - h));
            p.LineTo(new Vector2(cx + w, cy));
            p.LineTo(new Vector2(cx - w, cy + h));
            p.ClosePath();
            p.Fill();
        }

        public static void DrawStripBg(
            MeshGenerationContext ctx,
            float hoverSmooth,
            float sweepPhase,
            bool isQuestStyle)
        {
            Rect r = ctx.visualElement.contentRect;
            if (r.width < 60f || r.height < 20f)
            {
                return;
            }

            float yTop = 0.5f;
            float yBot = r.height - 0.5f;
            float rad = (yBot - yTop) * 0.5f;
            float cy = yTop + rad;

            float fadeW = Mathf.Min(104f, r.width * 0.36f);
            float xSolidEnd = Mathf.Max(rad + 20f, r.width - fadeW);

            float mainAlpha = Mathf.Lerp(0.80f, 0.90f, hoverSmooth);
            const byte bgR = 20, bgG = 36, bgB = 46;
            byte mainB = (byte)Mathf.RoundToInt(mainAlpha * 255f);

            // 1. Unified Pill Fill Mesh (left semicircle + smooth 10-stop cosine dissolve tail)
            const int arcSegs = 14;
            const int fadeStops = 10;
            var fillMesh = ctx.Allocate((arcSegs + 2) + (fadeStops * 2), (arcSegs * 3) + 6 + ((fadeStops - 1) * 6));
            var cSolid = new Color32(bgR, bgG, bgB, mainB);
            fillMesh.SetNextVertex(new Vertex { position = new Vector3(rad, cy, Vertex.nearZ), tint = cSolid });
            for (int i = 0; i <= arcSegs; i++)
            {
                float ang = Mathf.Lerp(Mathf.PI * 1.5f, Mathf.PI * 0.5f, i / (float)arcSegs);
                fillMesh.SetNextVertex(new Vertex
                {
                    position = new Vector3(rad + Mathf.Cos(ang) * rad, cy + Mathf.Sin(ang) * rad, Vertex.nearZ),
                    tint = cSolid
                });
            }

            const int fadeBase = arcSegs + 2;
            for (int i = 0; i < fadeStops; i++)
            {
                float t = i / (float)(fadeStops - 1);
                float x = Mathf.Lerp(xSolidEnd, r.width, t);
                float c = Mathf.Cos(t * Mathf.PI * 0.5f);
                byte a = (byte)Mathf.RoundToInt(mainAlpha * c * c * 255f);
                var col = new Color32(bgR, bgG, bgB, a);
                fillMesh.SetNextVertex(new Vertex { position = new Vector3(x, yTop, Vertex.nearZ), tint = col });
                fillMesh.SetNextVertex(new Vertex { position = new Vector3(x, yBot, Vertex.nearZ), tint = col });
            }

            for (int i = 0; i < arcSegs; i++)
            {
                fillMesh.SetNextIndex(0);
                fillMesh.SetNextIndex((ushort)(1 + i + 1));
                fillMesh.SetNextIndex((ushort)(1 + i));
            }

            const ushort arcTop = 1;
            const ushort arcBot = 1 + arcSegs;
            fillMesh.SetNextIndex(arcTop); fillMesh.SetNextIndex(fadeBase); fillMesh.SetNextIndex(fadeBase + 1);
            fillMesh.SetNextIndex(arcTop); fillMesh.SetNextIndex(fadeBase + 1); fillMesh.SetNextIndex(arcBot);

            for (int seg = 0; seg < fadeStops - 1; seg++)
            {
                ushort a = (ushort)(fadeBase + seg * 2);
                fillMesh.SetNextIndex(a); fillMesh.SetNextIndex((ushort)(a + 2)); fillMesh.SetNextIndex((ushort)(a + 3));
                fillMesh.SetNextIndex(a); fillMesh.SetNextIndex((ushort)(a + 3)); fillMesh.SetNextIndex((ushort)(a + 1));
            }

            // 2. Press confirmation luminous sheen sweep
            if (sweepPhase < 0.99f)
            {
                float swEase = sweepPhase * sweepPhase * (3f - 2f * sweepPhase);
                float cx = Mathf.Lerp(rad, r.width - 30f, swEase);
                float swA = Mathf.Sin(sweepPhase * Mathf.PI) * 0.34f;
                var sweep = ctx.Allocate(6, 12);
                var sZero = new Color32(255, 246, 206, 0);
                var sMid = new Color32(255, 246, 206, (byte)Mathf.RoundToInt(swA * 255f));
                float x0 = Mathf.Max(rad * 0.45f, cx - 54f);
                float x1 = Mathf.Min(r.width - 10f, cx + 54f);
                sweep.SetNextVertex(new Vertex { position = new Vector3(x0, yTop + 1.5f, Vertex.nearZ), tint = sZero });
                sweep.SetNextVertex(new Vertex { position = new Vector3(x0, yBot - 1.5f, Vertex.nearZ), tint = sZero });
                sweep.SetNextVertex(new Vertex { position = new Vector3(cx, yTop + 1.5f, Vertex.nearZ), tint = sMid });
                sweep.SetNextVertex(new Vertex { position = new Vector3(cx, yBot - 1.5f, Vertex.nearZ), tint = sMid });
                sweep.SetNextVertex(new Vertex { position = new Vector3(x1, yTop + 1.5f, Vertex.nearZ), tint = sZero });
                sweep.SetNextVertex(new Vertex { position = new Vector3(x1, yBot - 1.5f, Vertex.nearZ), tint = sZero });
                sweep.SetNextIndex(0); sweep.SetNextIndex(2); sweep.SetNextIndex(3);
                sweep.SetNextIndex(0); sweep.SetNextIndex(3); sweep.SetNextIndex(1);
                sweep.SetNextIndex(2); sweep.SetNextIndex(4); sweep.SetNextIndex(5);
                sweep.SetNextIndex(2); sweep.SetNextIndex(5); sweep.SetNextIndex(3);
            }

            // 3. Unified Front-Facing Clockwise Semicircle Rim + Smooth Cosine Fade Tail
            // Path: bottom-right -> bottom-left -> left semicircle (90 deg -> 270 deg) -> top-left -> top-right
            float rimAlpha = isQuestStyle
                ? Mathf.Lerp(0.68f, 0.94f, hoverSmooth)
                : Mathf.Lerp(0.46f, 0.78f, hoverSmooth);
            byte rimR = (byte)(isQuestStyle ? 255 : 246);
            byte rimG = (byte)(isQuestStyle ? 216 : 244);
            byte rimB = (byte)(isQuestStyle ? 112 : 236);
            const float thick = 1.6f;
            float rOut = rad;
            float rIn = rad - thick;

            const int rFade = 8;
            int arcPts = arcSegs + 1;
            int rimCols = rFade + arcPts + rFade;
            var rimMesh = ctx.Allocate(rimCols * 2, (rimCols - 1) * 6);
            float rimStart = Mathf.Max(rad + 10f, xSolidEnd - 14f);
            float rimEnd = Mathf.Min(r.width - 4f, xSolidEnd + fadeW * 0.85f);

            // Bottom fade going RIGHT -> LEFT (t=1 alpha=0 -> t=0 alpha=rimAlpha)
            for (int i = 0; i < rFade; i++)
            {
                float t = 1f - i / (float)(rFade - 1);
                float x = Mathf.Lerp(rimStart, rimEnd, t);
                float c = Mathf.Cos(t * Mathf.PI * 0.5f);
                var col = new Color32(rimR, rimG, rimB, (byte)Mathf.RoundToInt(rimAlpha * c * c * 255f));
                rimMesh.SetNextVertex(new Vertex { position = new Vector3(x, yBot, Vertex.nearZ), tint = col });
                rimMesh.SetNextVertex(new Vertex { position = new Vector3(x, yBot - thick, Vertex.nearZ), tint = col });
            }

            // Left semicircle going BOTTOM (90 deg) -> TOP (270 deg) clockwise in Y-down space
            var cRimFull = new Color32(rimR, rimG, rimB, (byte)Mathf.RoundToInt(rimAlpha * 255f));
            for (int i = 0; i < arcPts; i++)
            {
                float ang = Mathf.Lerp(Mathf.PI * 0.5f, Mathf.PI * 1.5f, i / (float)arcSegs);
                float ca = Mathf.Cos(ang), sa = Mathf.Sin(ang);
                rimMesh.SetNextVertex(new Vertex { position = new Vector3(rad + ca * rOut, cy + sa * rOut, Vertex.nearZ), tint = cRimFull });
                rimMesh.SetNextVertex(new Vertex { position = new Vector3(rad + ca * rIn, cy + sa * rIn, Vertex.nearZ), tint = cRimFull });
            }

            // Top fade going LEFT -> RIGHT (t=0 alpha=rimAlpha -> t=1 alpha=0)
            for (int i = 0; i < rFade; i++)
            {
                float t = i / (float)(rFade - 1);
                float x = Mathf.Lerp(rimStart, rimEnd, t);
                float c = Mathf.Cos(t * Mathf.PI * 0.5f);
                var col = new Color32(rimR, rimG, rimB, (byte)Mathf.RoundToInt(rimAlpha * c * c * 255f));
                rimMesh.SetNextVertex(new Vertex { position = new Vector3(x, yTop, Vertex.nearZ), tint = col });
                rimMesh.SetNextVertex(new Vertex { position = new Vector3(x, yTop + thick, Vertex.nearZ), tint = col });
            }

            for (int seg = 0; seg < rimCols - 1; seg++)
            {
                ushort a = (ushort)(seg * 2);
                ushort b = (ushort)(a + 1);
                ushort cIdx = (ushort)(a + 2);
                ushort d = (ushort)(a + 3);
                rimMesh.SetNextIndex(a); rimMesh.SetNextIndex(cIdx); rimMesh.SetNextIndex(d);
                rimMesh.SetNextIndex(a); rimMesh.SetNextIndex(d); rimMesh.SetNextIndex(b);
            }
        }

        public static void DrawKeycapHalo(MeshGenerationContext ctx, float ripplePhase)
        {
            if (ripplePhase >= 0.99f)
            {
                return;
            }

            var p = ctx.painter2D;
            Vector2 c = ctx.visualElement.contentRect.center;
            float ease = ripplePhase * ripplePhase * (3f - 2f * ripplePhase);
            float alpha = (1f - ripplePhase) * 0.88f;
            float expand = Mathf.Lerp(21f, 34f, ease);
            p.strokeColor = new Color(1f, 0.90f, 0.46f, alpha);
            p.lineWidth = Mathf.Lerp(2.6f, 0.7f, ripplePhase);
            DrawRoundedRect(p, new Rect(c.x - expand, c.y - expand, expand * 2f, expand * 2f), Mathf.Lerp(10f, 15f, ease));
            p.Stroke();
        }

        private static void DrawRoundedRect(Painter2D p, Rect rect, float radius)
        {
            float r = Mathf.Min(radius, Mathf.Min(rect.width, rect.height) * 0.5f);
            p.BeginPath();
            p.MoveTo(new Vector2(rect.xMin + r, rect.yMin));
            p.LineTo(new Vector2(rect.xMax - r, rect.yMin));
            p.Arc(new Vector2(rect.xMax - r, rect.yMin + r), r, 270f, 360f, ArcDirection.Clockwise);
            p.LineTo(new Vector2(rect.xMax, rect.yMax - r));
            p.Arc(new Vector2(rect.xMax - r, rect.yMax - r), r, 0f, 90f, ArcDirection.Clockwise);
            p.LineTo(new Vector2(rect.xMin + r, rect.yMax));
            p.Arc(new Vector2(rect.xMin + r, rect.yMax - r), r, 90f, 180f, ArcDirection.Clockwise);
            p.LineTo(new Vector2(rect.xMin, rect.yMin + r));
            p.Arc(new Vector2(rect.xMin + r, rect.yMin + r), r, 180f, 270f, ArcDirection.Clockwise);
            p.ClosePath();
        }
    }
}
