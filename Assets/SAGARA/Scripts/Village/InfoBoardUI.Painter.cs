using System;
using System.IO;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

public sealed partial class InfoBoardUI
{
    // ------------------------------------------------------------------ gambar (Painter2D)

    private static void DrawBoard(MeshGenerationContext ctx)
    {
        var full = new Rect(Vector2.zero, ctx.visualElement.layout.size);
        if (full.width < 40f || full.height < 80f) return;

        var p = ctx.painter2D;
        p.fillColor = new Color(0f, 0f, 0f, 0.35f);
        RoundedRect(p, new Rect(full.x + 8f, full.y + 10f, full.width, full.height), 6f);
        p.Fill();

        p.fillColor = FrameDark;
        RoundedRect(p, full, 6f);
        p.Fill();
        Rect wood = new Rect(full.x + 3f, full.y + 3f, full.width - 6f, full.height - 6f);
        p.fillColor = FrameWood;
        RoundedRect(p, wood, 4f);
        p.Fill();
        Line(p, new Vector2(wood.x + 6f, wood.y + 1.5f), new Vector2(wood.xMax - 6f, wood.y + 1.5f), new Color(1f, 0.82f, 0.6f, 0.35f), 2f);

        Rect plank = new Rect(wood.x + 14f, wood.y + 10f, wood.width - 28f, 48f);
        p.fillColor = FrameDark;
        p.BeginPath();
        AddRect(p, new Rect(plank.x, plank.y + 3f, plank.width, plank.height));
        p.Fill();
        p.fillColor = PlankWood;
        p.BeginPath();
        AddRect(p, plank);
        p.Fill();
        var rng = new System.Random(11);
        for (int i = 0; i < 5; i++)
        {
            float y = plank.y + 8f + i * 8f + (float)rng.NextDouble() * 3f;
            float wave = 1.5f + (float)rng.NextDouble() * 2f;
            p.strokeColor = new Color(0.32f, 0.2f, 0.11f, 0.35f);
            p.lineWidth = 1.2f;
            p.BeginPath();
            p.MoveTo(new Vector2(plank.x + 6f, y));
            p.BezierCurveTo(new Vector2(plank.x + plank.width * 0.3f, y - wave), new Vector2(plank.x + plank.width * 0.6f, y + wave), new Vector2(plank.xMax - 6f, y));
            p.Stroke();
        }

        Nail(p, new Vector2(plank.x + 14f, plank.center.y));
        Nail(p, new Vector2(plank.xMax - 14f, plank.center.y));

        Rect cork = new Rect(wood.x + 14f, plank.yMax + 8f, wood.width - 28f, wood.yMax - plank.yMax - 22f);
        p.fillColor = FrameDark;
        p.BeginPath();
        AddRect(p, new Rect(cork.x - 2f, cork.y - 2f, cork.width + 4f, cork.height + 4f));
        p.Fill();
        p.fillColor = Cork;
        p.BeginPath();
        AddRect(p, cork);
        p.Fill();
        int dots = Mathf.RoundToInt(cork.width * cork.height / 280f);
        for (int i = 0; i < dots; i++)
        {
            var c = new Vector2(cork.x + 2f + (float)rng.NextDouble() * (cork.width - 4f), cork.y + 2f + (float)rng.NextDouble() * (cork.height - 4f));
            bool dark = rng.NextDouble() < 0.65;
            p.fillColor = dark ? new Color(0.45f, 0.31f, 0.18f, 0.35f) : new Color(0.88f, 0.74f, 0.55f, 0.45f);
            p.BeginPath();
            p.Arc(c, 0.8f + (float)rng.NextDouble() * 1.3f, 0f, 360f);
            p.Fill();
        }

        p.fillColor = new Color(0.15f, 0.08f, 0.03f, 0.25f);
        p.BeginPath();
        AddRect(p, new Rect(cork.x, cork.y, cork.width, 5f));
        p.Fill();
    }

    private static void DrawCheckmarkIcon(MeshGenerationContext ctx)
    {
        var p = ctx.painter2D;
        Rect r = new Rect(Vector2.zero, ctx.visualElement.layout.size);
        Vector2 c = r.center;
        float rad = Mathf.Min(r.width, r.height) * 0.5f - 0.5f;
        p.fillColor = StampGreen;
        p.BeginPath();
        p.Arc(c, rad, 0f, 360f);
        p.Fill();

        p.strokeColor = Color.white;
        p.lineWidth = 2.0f;
        p.lineCap = LineCap.Round;
        p.lineJoin = LineJoin.Round;
        p.BeginPath();
        p.MoveTo(new Vector2(r.x + r.width * 0.26f, r.y + r.height * 0.52f));
        p.LineTo(new Vector2(r.x + r.width * 0.44f, r.y + r.height * 0.70f));
        p.LineTo(new Vector2(r.x + r.width * 0.76f, r.y + r.height * 0.34f));
        p.Stroke();
    }

    private static void DrawKopRule(MeshGenerationContext ctx)
    {
        Rect r = new Rect(Vector2.zero, ctx.visualElement.layout.size);
        var p = ctx.painter2D;
        Line(p, new Vector2(r.x, r.y + 2f), new Vector2(r.xMax, r.y + 2f), Ink, 3f);
        Line(p, new Vector2(r.x, r.y + 6.5f), new Vector2(r.xMax, r.y + 6.5f), Ink, 1f);
    }

    private static void DrawSignature(MeshGenerationContext ctx)
    {
        Rect r = new Rect(Vector2.zero, ctx.visualElement.layout.size);
        if (r.width < 20f) return;

        var p = ctx.painter2D;
        p.strokeColor = new Color(0.12f, 0.16f, 0.38f, 0.92f);
        p.lineWidth = 2f;
        p.lineJoin = LineJoin.Round;
        p.lineCap = LineCap.Round;
        Vector2 P(float x, float y) => new Vector2(r.x + r.width * x, r.y + r.height * y);
        p.BeginPath();
        p.MoveTo(P(0.02f, 0.72f));
        p.BezierCurveTo(P(0.10f, 0.05f), P(0.22f, 0.05f), P(0.20f, 0.65f));
        p.BezierCurveTo(P(0.19f, 0.95f), P(0.32f, 0.35f), P(0.38f, 0.55f));
        p.BezierCurveTo(P(0.44f, 0.80f), P(0.50f, 0.30f), P(0.56f, 0.52f));
        p.BezierCurveTo(P(0.62f, 0.75f), P(0.70f, 0.25f), P(0.78f, 0.45f));
        p.BezierCurveTo(P(0.84f, 0.60f), P(0.90f, 0.55f), P(0.98f, 0.30f));
        p.Stroke();
        p.lineWidth = 1.4f;
        p.BeginPath();
        p.MoveTo(P(0.08f, 0.88f));
        p.BezierCurveTo(P(0.35f, 0.78f), P(0.65f, 0.80f), P(0.92f, 0.70f));
        p.Stroke();
    }

    private static void DrawStamp(MeshGenerationContext ctx)
    {
        Rect r = new Rect(Vector2.zero, ctx.visualElement.layout.size);
        var p = ctx.painter2D;
        Vector2 c = r.center;
        float radius = Mathf.Min(r.width, r.height) * 0.5f - 2f;
        p.strokeColor = StampInk;
        p.lineWidth = 2.8f;
        p.BeginPath();
        p.Arc(c, radius, 0f, 360f);
        p.Stroke();
        p.lineWidth = 1.1f;
        p.BeginPath();
        p.Arc(c, radius - 5.5f, 0f, 360f);
        p.Stroke();
        p.fillColor = StampInk;
        Star(p, c + new Vector2(0f, -radius + 12f), 4f);
        Star(p, c + new Vector2(0f, radius - 12f), 4f);
    }

    private static void Star(Painter2D p, Vector2 center, float size)
    {
        p.BeginPath();
        for (int i = 0; i < 10; i++)
        {
            float angle = (i * 36f - 90f) * Mathf.Deg2Rad;
            float len = i % 2 == 0 ? size : size * 0.45f;
            var point = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * len;
            if (i == 0) p.MoveTo(point);
            else p.LineTo(point);
        }
        p.ClosePath();
        p.Fill();
    }

    private static void Nail(Painter2D p, Vector2 c)
    {
        p.fillColor = new Color(0.15f, 0.09f, 0.04f, 0.6f);
        p.BeginPath();
        p.Arc(c + new Vector2(0.5f, 1.5f), 4.5f, 0f, 360f);
        p.Fill();
        p.fillColor = new Color(0.66f, 0.63f, 0.58f);
        p.BeginPath();
        p.Arc(c, 4f, 0f, 360f);
        p.Fill();
        p.fillColor = new Color(0.9f, 0.88f, 0.84f);
        p.BeginPath();
        p.Arc(c + new Vector2(-1.2f, -1.2f), 1.3f, 0f, 360f);
        p.Fill();
    }

    private static void Line(Painter2D p, Vector2 a, Vector2 b, Color color, float width)
    {
        p.strokeColor = color;
        p.lineWidth = width;
        p.BeginPath();
        p.MoveTo(a);
        p.LineTo(b);
        p.Stroke();
    }

    private static void AddRect(Painter2D p, Rect r)
    {
        p.MoveTo(new Vector2(r.xMin, r.yMin));
        p.LineTo(new Vector2(r.xMax, r.yMin));
        p.LineTo(new Vector2(r.xMax, r.yMax));
        p.LineTo(new Vector2(r.xMin, r.yMax));
        p.ClosePath();
    }

    private static void RoundedRect(Painter2D p, Rect rect, float radius) =>
        Sagara.UI.SagaraUiDrawing.DrawRoundedRect(p, rect, radius);

}
