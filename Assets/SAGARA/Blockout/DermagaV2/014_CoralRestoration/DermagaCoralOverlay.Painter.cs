using System;
using System.Collections.Generic;
using Sagara.Dermaga.Fishing;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace Sagara.DermagaV2
{
    internal sealed partial class DermagaCoralOverlay
    {
        // --- LIVING AQUARIUM PAINTER ---

        private static void DrawAquariumBackdrop(MeshGenerationContext ctx)
        {
            Rect r = ctx.visualElement.contentRect;
            if (r.width < 20f || r.height < 20f)
            {
                return;
            }
            // Sunlit tropical ocean depth gradient
            var mesh = ctx.Allocate(4, 6);
            var topCol = new Color32(138, 212, 218, 255);
            var botCol = new Color32(52, 124, 140, 255);
            mesh.SetNextVertex(new Vertex { position = new Vector3(0f, 0f, Vertex.nearZ), tint = topCol });
            mesh.SetNextVertex(new Vertex { position = new Vector3(r.width, 0f, Vertex.nearZ), tint = topCol });
            mesh.SetNextVertex(new Vertex { position = new Vector3(r.width, r.height, Vertex.nearZ), tint = botCol });
            mesh.SetNextVertex(new Vertex { position = new Vector3(0f, r.height, Vertex.nearZ), tint = botCol });
            mesh.SetNextIndex(0); mesh.SetNextIndex(1); mesh.SetNextIndex(2);
            mesh.SetNextIndex(0); mesh.SetNextIndex(2); mesh.SetNextIndex(3);

            var p = ctx.painter2D;
            float t = Time.unscaledTime;

            // Gentle sunlit ocean caustics / diagonal rays drifting smoothly
            for (int i = 0; i < 4; i++)
            {
                float drift = Mathf.Sin(t * (0.45f + i * 0.12f) + i * 1.9f) * 14f;
                float x0 = r.width * (0.14f + i * 0.24f) + drift;
                float wTop = 28f + (i % 2) * 16f;
                float wBot = wTop * 1.6f;
                p.fillColor = new Color(1f, 0.99f, 0.92f, 0.11f + 0.03f * Mathf.Sin(t * 1.1f + i));
                p.BeginPath();
                p.MoveTo(new Vector2(x0, 0f));
                p.LineTo(new Vector2(x0 + wTop, 0f));
                p.LineTo(new Vector2(x0 + wBot + 36f, r.height));
                p.LineTo(new Vector2(x0 + 36f, r.height));
                p.ClosePath();
                p.Fill();
            }

            // Soft swaying seabed kelp silhouettes along bottom edge
            for (int k = 0; k < 5; k++)
            {
                float bx = r.width * (0.10f + k * 0.20f);
                float kh = 32f + (k % 3) * 16f;
                float sway = Mathf.Sin(t * (1.3f + k * 0.18f) + k * 1.7f) * 8f;
                p.strokeColor = new Color(0.11f, 0.36f, 0.42f, 0.30f);
                p.lineWidth = 4.2f;
                p.lineCap = LineCap.Round;
                p.BeginPath();
                p.MoveTo(new Vector2(bx, r.height + 4f));
                p.QuadraticCurveTo(new Vector2(bx + sway * 0.5f, r.height - kh * 0.5f), new Vector2(bx + sway, r.height - kh));
                p.Stroke();
            }

            // Gently rising translucent bubbles
            for (int b = 0; b < 7; b++)
            {
                float speed = 0.10f + (b % 3) * 0.045f;
                float prog = Mathf.Repeat(t * speed + b * 0.27f, 1f);
                float bx = r.width * (0.12f + (b * 0.13f) % 0.78f) + Mathf.Sin(t * 1.8f + b * 2.1f) * 7f;
                float by = Mathf.Lerp(r.height + 8f, -10f, prog);
                float rad = 2.6f + (b % 3) * 1.8f;
                float alpha = Mathf.Sin(prog * Mathf.PI) * 0.48f;
                p.strokeColor = new Color(0.95f, 1f, 1f, alpha);
                p.lineWidth = 1.2f;
                p.BeginPath();
                p.Arc(new Vector2(bx, by), rad, 0f, 360f);
                p.Stroke();
            }
        }

        private static void DrawSpecimenPlateFrame(MeshGenerationContext ctx)
        {
            Rect r = ctx.visualElement.contentRect;
            if (r.width < 40f || r.height < 40f)
            {
                return;
            }
            var p = ctx.painter2D;
            p.strokeColor = new Color(1f, 0.99f, 0.94f, 0.42f);
            p.lineWidth = 1.5f;
            float m = 12f;
            float len = 14f;
            p.BeginPath();
            p.MoveTo(new Vector2(m, m + len)); p.LineTo(new Vector2(m, m)); p.LineTo(new Vector2(m + len, m));
            p.MoveTo(new Vector2(r.width - m - len, m)); p.LineTo(new Vector2(r.width - m, m)); p.LineTo(new Vector2(r.width - m, m + len));
            p.MoveTo(new Vector2(m, r.height - m - len)); p.LineTo(new Vector2(m, r.height - m)); p.LineTo(new Vector2(m + len, r.height - m));
            p.MoveTo(new Vector2(r.width - m - len, r.height - m)); p.LineTo(new Vector2(r.width - m, r.height - m)); p.LineTo(new Vector2(r.width - m, r.height - m - len));
            p.Stroke();
        }

        private static void DrawDeskAmbience(MeshGenerationContext ctx)
        {
            Rect r = ctx.visualElement.contentRect;
            if (r.width < 40f || r.height < 40f)
            {
                return;
            }
            var mesh = ctx.Allocate(4, 6);
            var topCol = new Color32(18, 42, 46, 168);
            var botCol = new Color32(30, 38, 34, 198);
            mesh.SetNextVertex(new Vertex { position = new Vector3(0f, 0f, Vertex.nearZ), tint = topCol });
            mesh.SetNextVertex(new Vertex { position = new Vector3(r.width, 0f, Vertex.nearZ), tint = topCol });
            mesh.SetNextVertex(new Vertex { position = new Vector3(r.width, r.height, Vertex.nearZ), tint = botCol });
            mesh.SetNextVertex(new Vertex { position = new Vector3(0f, r.height, Vertex.nearZ), tint = botCol });
            mesh.SetNextIndex(0); mesh.SetNextIndex(1); mesh.SetNextIndex(2);
            mesh.SetNextIndex(0); mesh.SetNextIndex(2); mesh.SetNextIndex(3);

            var p = ctx.painter2D;
            float t = Time.unscaledTime;
            for (int i = 0; i < 12; i++)
            {
                float seed = i * 2.13f + 0.5f;
                float px = r.width * (0.04f + 0.92f * Mathf.Repeat(seed * 0.37f + t * 0.008f, 1f));
                float py = r.height * (0.06f + 0.88f * Mathf.Repeat(seed * 0.61f - t * 0.011f, 1f));
                float alpha = 0.09f + 0.09f * Mathf.Sin(t * 1.4f + seed * 3f);
                p.fillColor = new Color(1f, 0.95f, 0.78f, alpha);
                p.BeginPath();
                p.Arc(new Vector2(px, py), 2.4f + (i % 3) * 1.1f, 0f, 360f);
                p.Fill();
            }
        }

        private static void DrawLockedToastBg(MeshGenerationContext ctx)
        {
            Rect r = ctx.visualElement.contentRect;
            if (r.width < 44f || r.height < 16f)
            {
                return;
            }
            float fade = Mathf.Min(64f, r.width * 0.16f);
            var mesh = ctx.Allocate(8, 18);
            var clear = new Color32(18, 40, 48, 0);
            var solid = new Color32(18, 40, 48, 224);
            float[] xs = { 0f, fade, r.width - fade, r.width };
            Color32[] cols = { clear, solid, solid, clear };
            for (int i = 0; i < 4; i++)
            {
                mesh.SetNextVertex(new Vertex { position = new Vector3(xs[i], 0f, Vertex.nearZ), tint = cols[i] });
                mesh.SetNextVertex(new Vertex { position = new Vector3(xs[i], r.height, Vertex.nearZ), tint = cols[i] });
            }
            for (int seg = 0; seg < 3; seg++)
            {
                ushort a = (ushort)(seg * 2);
                ushort b = (ushort)(a + 1);
                ushort c = (ushort)(a + 2);
                ushort d = (ushort)(a + 3);
                mesh.SetNextIndex(a); mesh.SetNextIndex(c); mesh.SetNextIndex(d);
                mesh.SetNextIndex(a); mesh.SetNextIndex(d); mesh.SetNextIndex(b);
            }
            var p = ctx.painter2D;
            p.strokeColor = new Color(.98f, .84f, .48f, .76f);
            p.lineWidth = 1.35f;
            p.BeginPath();
            p.MoveTo(new Vector2(fade * 0.72f, 1f));
            p.LineTo(new Vector2(r.width - fade * 0.72f, 1f));
            p.MoveTo(new Vector2(fade * 0.72f, r.height - 1f));
            p.LineTo(new Vector2(r.width - fade * 0.72f, r.height - 1f));
            p.Stroke();
        }

        private static void DrawCinemaScrim(MeshGenerationContext ctx)
        {
            Rect r = ctx.visualElement.contentRect;
            if (r.width < 10f || r.height < 10f)
            {
                return;
            }
            var mesh = ctx.Allocate(6, 12);
            var top = new Color32(10, 22, 26, 0);
            var mid = new Color32(10, 22, 26, 184);
            var bot = new Color32(8, 18, 22, 240);
            float my = r.height * 0.48f;
            mesh.SetNextVertex(new Vertex { position = new Vector3(0f, 0f, Vertex.nearZ), tint = top });
            mesh.SetNextVertex(new Vertex { position = new Vector3(r.width, 0f, Vertex.nearZ), tint = top });
            mesh.SetNextVertex(new Vertex { position = new Vector3(0f, my, Vertex.nearZ), tint = mid });
            mesh.SetNextVertex(new Vertex { position = new Vector3(r.width, my, Vertex.nearZ), tint = mid });
            mesh.SetNextVertex(new Vertex { position = new Vector3(0f, r.height, Vertex.nearZ), tint = bot });
            mesh.SetNextVertex(new Vertex { position = new Vector3(r.width, r.height, Vertex.nearZ), tint = bot });
            mesh.SetNextIndex(0); mesh.SetNextIndex(1); mesh.SetNextIndex(3);
            mesh.SetNextIndex(0); mesh.SetNextIndex(3); mesh.SetNextIndex(2);
            mesh.SetNextIndex(2); mesh.SetNextIndex(3); mesh.SetNextIndex(5);
            mesh.SetNextIndex(2); mesh.SetNextIndex(5); mesh.SetNextIndex(4);
        }

        private static void DrawContinueChevron(MeshGenerationContext ctx)
        {
            Rect r = ctx.visualElement.contentRect;
            float cx = r.width * 0.5f;
            float cy = r.height * 0.5f;
            var p = ctx.painter2D;
            p.strokeColor = new Color(1f, .86f, .46f, .96f);
            p.lineWidth = 2.4f;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            p.BeginPath();
            p.MoveTo(new Vector2(cx - 7f, cy - 3f));
            p.LineTo(new Vector2(cx, cy + 4f));
            p.LineTo(new Vector2(cx + 7f, cy - 3f));
            p.Stroke();
        }

    }
}
