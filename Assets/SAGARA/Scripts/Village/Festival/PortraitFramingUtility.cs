using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using UIImage = UnityEngine.UIElements.Image;

namespace Sagara.Village.Festival
{
    /// <summary>
    /// Reusable, aspect-ratio-locked portrait framing helper for both Cinematic Dialogue
    /// (flush to bottom viewport boundary) and Normal Dialogue (flush behind the cream dialogue panel).
    /// Eliminates floating cut edges, vertical expression jumps, and ScaleToFit letterboxing across
    /// all portrait dimensions (e.g. tall Bu Ratna 517x1019 vs square Pak Darma / MC 1024x1024)
    /// and all screen resolutions (1920x1080, 1280x720, 16:10, ultrawide).
    /// </summary>
    public static class PortraitFramingUtility
    {
        private struct PortraitMetrics
        {
            public float aspect;
            public float bottomEmptyFraction;
            public float visibleHeightFraction;
        }

        private static readonly Dictionary<int, PortraitMetrics> Cache = new Dictionary<int, PortraitMetrics>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache()
        {
            Cache.Clear();
        }

        private static PortraitMetrics GetMetrics(Texture2D tex)
        {
            if (!tex)
            {
                return new PortraitMetrics { aspect = 0.65f, bottomEmptyFraction = 0f, visibleHeightFraction = 1f };
            }

            int id = tex.GetInstanceID();
            if (Cache.TryGetValue(id, out PortraitMetrics cached))
            {
                return cached;
            }

            float w = Mathf.Max(1, tex.width);
            float h = Mathf.Max(1, tex.height);
            var metrics = new PortraitMetrics
            {
                aspect = w / h,
                bottomEmptyFraction = 0f,
                visibleHeightFraction = 1f,
            };

            // If texture is CPU-readable, measure exact transparent bottom/top margins automatically.
            if (tex.isReadable)
            {
                try
                {
                    Color32[] pixels = tex.GetPixels32();
                    int tw = tex.width;
                    int th = tex.height;
                    int minY = th;
                    int maxY = -1;
                    int stepX = Mathf.Max(1, tw / 96);
                    int stepY = Mathf.Max(1, th / 128);
                    for (int y = 0; y < th; y += stepY)
                    {
                        int row = y * tw;
                        for (int x = 0; x < tw; x += stepX)
                        {
                            if (pixels[row + x].a > 12)
                            {
                                if (y < minY) minY = y;
                                if (y > maxY) maxY = y;
                                break;
                            }
                        }
                    }

                    if (maxY >= minY)
                    {
                        // Unity Texture2D y=0 is bottom row
                        metrics.bottomEmptyFraction = Mathf.Clamp01((float)minY / th);
                        metrics.visibleHeightFraction = Mathf.Clamp((float)(maxY - minY + stepY) / th, 0.35f, 1f);
                    }
                }
                catch
                {
                    // Non-readable compressed texture: keep clean defaults (all SAGARA portraits have 0 bottom pad).
                }
            }

            Cache[id] = metrics;
            return metrics;
        }

        /// <summary>
        /// Anchors a cinematic dialogue portrait flush against the bottom viewport edge with consistent
        /// visual scale and zero floating torso cut edge, regardless of texture aspect ratio.
        /// </summary>
        public static void ApplyCinematicPortrait(
            UIImage image,
            Texture2D tex,
            float viewportHeight,
            float targetVisibleHeightFraction = 0.62f,
            float leftPercent = 2.6f)
        {
            if (image == null) return;
            if (!tex)
            {
                image.image = null;
                image.style.display = DisplayStyle.None;
                return;
            }

            float vh = viewportHeight > 10f ? viewportHeight : 720f;
            PortraitMetrics m = GetMetrics(tex);

            // Normalize height so every character & expression shares the exact same visual presence.
            float targetH = (vh * targetVisibleHeightFraction) / Mathf.Max(0.45f, m.visibleHeightFraction);
            // Slightly tighten square portraits (1024x1024 half-body) so head scale matches tall 3/4 portraits.
            if (m.aspect > 0.85f)
            {
                targetH *= 0.90f;
            }

            float targetW = targetH * m.aspect;
            float bottomOffset = -(targetH * m.bottomEmptyFraction) - 3f;

            image.image = tex;
            image.scaleMode = ScaleMode.ScaleToFit;
            image.style.display = DisplayStyle.Flex;
            image.style.position = Position.Absolute;
            image.style.left = Length.Percent(leftPercent);
            image.style.right = StyleKeyword.Auto;
            image.style.top = StyleKeyword.Auto;
            image.style.width = targetW;
            image.style.height = targetH;
            image.style.bottom = bottomOffset;
        }

        /// <summary>
        /// Anchors a normal Story-of-Seasons / Dermaga dialogue portrait cleanly on the right side,
        /// tucked slightly behind the top edge of the cream dialogue panel so there is never a gap
        /// or floating bottom edge across any aspect ratio or screen resolution.
        /// </summary>
        public static void ApplyNormalDialoguePortrait(
            UIImage image,
            Texture2D tex,
            float viewportHeight,
            float dialogBoxHeightFraction = 0.28f,
            float rightPercent = 4.2f)
        {
            if (image == null) return;
            if (!tex)
            {
                image.image = null;
                image.style.display = DisplayStyle.None;
                return;
            }

            float vh = viewportHeight > 10f ? viewportHeight : 720f;
            PortraitMetrics m = GetMetrics(tex);

            float visibleFraction = m.aspect > 0.85f ? 0.54f : 0.62f;
            float targetH = (vh * visibleFraction) / Mathf.Max(0.45f, m.visibleHeightFraction);
            float targetW = targetH * m.aspect;

            // Tuck 5.5% of viewport height behind the cream box so torso connects cleanly into the panel rim.
            float boxAnchorPx = vh * Mathf.Max(0.08f, dialogBoxHeightFraction - 0.055f);
            float bottomOffset = boxAnchorPx - (targetH * m.bottomEmptyFraction);

            image.image = tex;
            image.scaleMode = ScaleMode.ScaleToFit;
            image.style.display = DisplayStyle.Flex;
            image.style.position = Position.Absolute;
            image.style.right = Length.Percent(rightPercent);
            image.style.left = StyleKeyword.Auto;
            image.style.top = StyleKeyword.Auto;
            image.style.width = targetW;
            image.style.height = targetH;
            image.style.bottom = bottomOffset;
        }
    }
}
