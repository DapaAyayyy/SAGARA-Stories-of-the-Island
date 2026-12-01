using System;
using System.Collections.Generic;
using Sagara.Audio;
using Sagara.Dermaga.Fishing;
using Sagara.MainMenu;
using Sagara.SceneTransitions;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace Sagara.DermagaV2
{
    public sealed partial class DermagaPauseSettingsUi
    {
        // =====================================================================
        // 3D CARVED CLAY TRAY & CONTROL BUILDERS
        // =====================================================================

        private VisualElement CreateCarvedTray(string title, float marginBottom)
        {
            var tray = new VisualElement();
            tray.style.flexShrink = 0f;
            tray.style.paddingTop = 16f;
            tray.style.paddingBottom = 16f;
            tray.style.paddingLeft = 24f;
            tray.style.paddingRight = 24f;
            tray.style.marginBottom = marginBottom;
            if (assets.RecessTray)
            {
                tray.style.backgroundImage = Background.FromTexture2D(assets.RecessTray);
                tray.style.backgroundSize = new BackgroundSize(Length.Percent(100f), Length.Percent(100f));
            }

            var lbl = MakeLabel(title, displayFont, 20f, FontStyle.Bold, TerracottaAccent);
            lbl.style.letterSpacing = 0.4f;
            lbl.style.marginBottom = 10f;
            tray.Add(lbl);
            return tray;
        }

        private static VisualElement CreateSubtleDivider()
        {
            var line = new VisualElement { pickingMode = PickingMode.Ignore };
            line.style.flexShrink = 0f;
            line.style.height = 1f;
            line.style.backgroundColor = SoftWarmDivider;
            line.style.marginTop = 6f;
            line.style.marginBottom = 6f;
            return line;
        }

        private void AddQualityRow(VisualElement parent)
        {
            var row = MakeRow(50f);
            parent.Add(row);
            row.Add(MakeLabel("Graphics Quality", bodyFont, 19.5f, FontStyle.Bold, EspressoText));

            // Carved 3-slot 3D clay pocket (408 x 50)
            var track = new VisualElement { name = "PauseQualityTrack" };
            track.style.width = 408f;
            track.style.height = 50f;
            track.style.flexDirection = FlexDirection.Row;
            track.style.alignItems = Align.Center;
            if (assets.TrackSegmented)
            {
                track.style.backgroundImage = Background.FromTexture2D(assets.TrackSegmented);
                track.style.backgroundSize = new BackgroundSize(Length.Percent(100f), Length.Percent(100f));
            }
            row.Add(track);

            qualityActiveTile = new VisualElement { name = "PauseQualityActiveTile", pickingMode = PickingMode.Ignore };
            qualityActiveTile.style.position = Position.Absolute;
            qualityActiveTile.style.top = 4f;
            qualityActiveTile.style.left = 272f;
            qualityActiveTile.style.width = 132f;
            qualityActiveTile.style.height = 42f;
            if (assets.SegmentActive)
            {
                qualityActiveTile.style.backgroundImage = Background.FromTexture2D(assets.SegmentActive);
                qualityActiveTile.style.backgroundSize = new BackgroundSize(Length.Percent(100f), Length.Percent(100f));
            }
            track.Add(qualityActiveTile);

            for (int i = 0; i < 3; i++)
            {
                int tier = i;
                var slot = new VisualElement();
                slot.style.flexGrow = 1;
                slot.style.height = Length.Percent(100f);
                slot.style.alignItems = Align.Center;
                slot.style.justifyContent = Justify.Center;
                track.Add(slot);

                var tl = MakeLabel(SagaraGameSettings.QualityLabels[i], bodyFont, 17f, FontStyle.Bold, WarmUmberText);
                tl.style.paddingBottom = 2f;
                slot.Add(tl);
                qualityLabels[i] = tl;

                slot.RegisterCallback<MouseEnterEvent>(_ => { qualityHovered[tier] = true; DermagaUiAudio.PlayHover(); });
                slot.RegisterCallback<MouseLeaveEvent>(_ => qualityHovered[tier] = false);
                slot.RegisterCallback<PointerDownEvent>(evt =>
                {
                    evt.StopPropagation();
                    if (SagaraGameSettings.QualityTier == tier) return;
                    SagaraGameSettings.SetQualityTier(tier);
                    qualityStretchSpring.Impulse(1.25f);
                    DermagaUiAudio.PlayClick();
                    RefreshSettingsVisuals(false);
                });
            }
        }

        private void AddResolutionRow(VisualElement parent)
        {
            var row = MakeRow(48f);
            parent.Add(row);
            row.Add(MakeLabel("Resolution", bodyFont, 19.5f, FontStyle.Bold, EspressoText));

            var ctrl = new VisualElement();
            ctrl.style.flexDirection = FlexDirection.Row;
            ctrl.style.alignItems = Align.Center;
            row.Add(ctrl);

            resPrevBtn = CreateCleanClayButton(0, "Btn_PauseResPrev", "‹", ClayButtonVariant.SmallPebble, 52f, 44f, 24f, () =>
            {
                int c = SagaraGameSettings.AvailableResolutions.Count;
                if (c <= 0) return;
                SagaraGameSettings.RequestResolutionIndex((SagaraGameSettings.ResolutionIndex - 1 + c) % c, requireConfirmation: true, promptImmediately: false);
                resNudgeSpring.Value = -12f;
                RefreshSettingsVisuals(false);
            });
            ctrl.Add(resPrevBtn.Root);

            var valBox = new VisualElement { pickingMode = PickingMode.Ignore };
            valBox.style.width = 220f;
            valBox.style.height = 44f;
            valBox.style.marginLeft = 10f;
            valBox.style.marginRight = 10f;
            valBox.style.alignItems = Align.Center;
            valBox.style.justifyContent = Justify.Center;
            valBox.style.overflow = Overflow.Hidden;
            var pillTex = assets.TrackValuePill ? assets.TrackValuePill : assets.TrackToggle;
            if (pillTex)
            {
                valBox.style.backgroundImage = Background.FromTexture2D(pillTex);
                valBox.style.backgroundSize = new BackgroundSize(Length.Percent(100f), Length.Percent(100f));
            }
            ctrl.Add(valBox);

            resolutionValueLabel = MakeLabel("1920 × 1080", bodyFont, 18f, FontStyle.Bold, EspressoText);
            valBox.Add(resolutionValueLabel);

            resNextBtn = CreateCleanClayButton(1, "Btn_PauseResNext", "›", ClayButtonVariant.SmallPebble, 52f, 44f, 24f, () =>
            {
                int c = SagaraGameSettings.AvailableResolutions.Count;
                if (c <= 0) return;
                SagaraGameSettings.RequestResolutionIndex((SagaraGameSettings.ResolutionIndex + 1) % c, requireConfirmation: true, promptImmediately: false);
                resNudgeSpring.Value = 12f;
                RefreshSettingsVisuals(false);
            });
            ctrl.Add(resNextBtn.Root);
        }

        private ToggleCtrl AddToggleRow(VisualElement parent, string title, Action<bool> onChanged)
        {
            var row = MakeRow(46f);
            parent.Add(row);
            row.Add(MakeLabel(title, bodyFont, 19.5f, FontStyle.Bold, EspressoText));

            var t = new ToggleCtrl { onChanged = onChanged };
            var track = new VisualElement();
            track.style.width = 204f;
            track.style.height = 46f;
            track.style.flexDirection = FlexDirection.Row;
            track.style.alignItems = Align.Center;
            if (assets.TrackToggle)
            {
                track.style.backgroundImage = Background.FromTexture2D(assets.TrackToggle);
                track.style.backgroundSize = new BackgroundSize(Length.Percent(100f), Length.Percent(100f));
            }
            row.Add(track);

            t.activeTile = new VisualElement { pickingMode = PickingMode.Ignore };
            t.activeTile.style.position = Position.Absolute;
            t.activeTile.style.top = 4f;
            t.activeTile.style.left = 104f;
            t.activeTile.style.width = 96f;
            t.activeTile.style.height = 38f;
            if (assets.SegmentActive)
            {
                t.activeTile.style.backgroundImage = Background.FromTexture2D(assets.SegmentActive);
                t.activeTile.style.backgroundSize = new BackgroundSize(Length.Percent(100f), Length.Percent(100f));
            }
            track.Add(t.activeTile);

            var offZone = new VisualElement { style = { flexGrow = 1, height = Length.Percent(100f), alignItems = Align.Center, justifyContent = Justify.Center } };
            t.offLabel = MakeLabel("Off", bodyFont, 17f, FontStyle.Bold, WarmUmberText);
            t.offLabel.style.paddingBottom = 2f;
            offZone.Add(t.offLabel);
            track.Add(offZone);

            var onZone = new VisualElement { style = { flexGrow = 1, height = Length.Percent(100f), alignItems = Align.Center, justifyContent = Justify.Center } };
            t.onLabel = MakeLabel("On", bodyFont, 17f, FontStyle.Bold, WarmUmberText);
            t.onLabel.style.paddingBottom = 2f;
            onZone.Add(t.onLabel);
            track.Add(onZone);

            Action<bool> setVal = next =>
            {
                if (t.isOn == next) return;
                t.isOn = next;
                t.slideSpring.Target = next ? 1f : 0f;
                t.stretchSpring.Impulse(1.25f);
                DermagaUiAudio.PlayClick();
                t.onChanged?.Invoke(next);
            };
            offZone.RegisterCallback<MouseEnterEvent>(_ => { t.hoveredOff = true; DermagaUiAudio.PlayHover(); });
            offZone.RegisterCallback<MouseLeaveEvent>(_ => t.hoveredOff = false);
            onZone.RegisterCallback<MouseEnterEvent>(_ => { t.hoveredOn = true; DermagaUiAudio.PlayHover(); });
            onZone.RegisterCallback<MouseLeaveEvent>(_ => t.hoveredOn = false);
            offZone.RegisterCallback<PointerDownEvent>(evt => { evt.StopPropagation(); setVal(false); });
            onZone.RegisterCallback<PointerDownEvent>(evt => { evt.StopPropagation(); setVal(true); });

            toggles.Add(t);
            return t;
        }

        private SliderCtrl AddSliderRow(VisualElement parent, string title, Action<float> onChanged, Action onReleased, bool isLast)
        {
            var block = new VisualElement();
            block.style.flexShrink = 0f;
            block.style.marginBottom = isLast ? 0f : 8f;
            parent.Add(block);

            var top = new VisualElement { pickingMode = PickingMode.Ignore };
            top.style.flexDirection = FlexDirection.Row;
            top.style.justifyContent = Justify.SpaceBetween;
            top.style.marginBottom = 2f;
            block.Add(top);

            top.Add(MakeLabel(title, bodyFont, 19f, FontStyle.Bold, EspressoText));
            var pct = MakeLabel("100%", bodyFont, 18f, FontStyle.Bold, TerracottaAccent);
            top.Add(pct);

            var hit = new VisualElement();
            hit.style.height = 34f;
            hit.style.justifyContent = Justify.Center;
            block.Add(hit);

            var groove = new VisualElement { pickingMode = PickingMode.Ignore };
            groove.style.height = 18f;
            groove.style.overflow = Overflow.Hidden;
            groove.style.borderTopLeftRadius = 9f;
            groove.style.borderTopRightRadius = 9f;
            groove.style.borderBottomLeftRadius = 9f;
            groove.style.borderBottomRightRadius = 9f;
            if (assets.SliderGroove)
            {
                groove.style.backgroundImage = Background.FromTexture2D(assets.SliderGroove);
                groove.style.backgroundSize = new BackgroundSize(Length.Percent(100f), Length.Percent(100f));
            }
            hit.Add(groove);

            var fill = new VisualElement { pickingMode = PickingMode.Ignore };
            fill.style.height = Length.Percent(100f);
            fill.style.width = Length.Percent(100f);
            if (assets.SliderFill)
            {
                fill.style.backgroundImage = Background.FromTexture2D(assets.SliderFill);
                fill.style.backgroundSize = new BackgroundSize(Length.Percent(100f), Length.Percent(100f));
            }
            groove.Add(fill);

            var rail = new VisualElement { pickingMode = PickingMode.Ignore };
            rail.style.position = Position.Absolute;
            rail.style.left = 14f;
            rail.style.right = 14f;
            rail.style.top = 0f;
            rail.style.bottom = 0f;
            rail.style.justifyContent = Justify.Center;
            hit.Add(rail);

            var knob = new VisualElement { pickingMode = PickingMode.Ignore };
            knob.style.position = Position.Absolute;
            knob.style.width = 34f;
            knob.style.height = 34f;
            knob.style.marginLeft = -17f;
            knob.style.left = Length.Percent(100f);
            if (assets.SliderKnob)
            {
                knob.style.backgroundImage = Background.FromTexture2D(assets.SliderKnob);
                knob.style.backgroundSize = new BackgroundSize(Length.Percent(100f), Length.Percent(100f));
            }
            rail.Add(knob);

            var s = new SliderCtrl { hitArea = hit, fillBar = fill, knob = knob, pctLabel = pct, onChanged = onChanged, onReleased = onReleased };
            Action<Vector2> applyDrag = pos =>
            {
                float w = hit.resolvedStyle.width;
                if (w <= 1f) return;
                float norm = Mathf.Clamp01(pos.x / w);
                s.SetVisual(norm);
                s.onChanged?.Invoke(norm);
            };
            hit.RegisterCallback<MouseEnterEvent>(_ => { s.hovered = true; DermagaUiAudio.PlayHover(); });
            hit.RegisterCallback<MouseLeaveEvent>(_ => s.hovered = false);
            hit.RegisterCallback<PointerDownEvent>(evt =>
            {
                s.dragging = true;
                hit.CapturePointer(evt.pointerId);
                applyDrag(evt.localPosition);
                evt.StopPropagation();
            });
            hit.RegisterCallback<PointerMoveEvent>(evt => { if (s.dragging) { applyDrag(evt.localPosition); evt.StopPropagation(); } });
            hit.RegisterCallback<PointerUpEvent>(evt =>
            {
                if (!s.dragging) return;
                s.dragging = false;
                if (hit.HasPointerCapture(evt.pointerId)) hit.ReleasePointer(evt.pointerId);
                s.onReleased?.Invoke();
                evt.StopPropagation();
            });
            sliders.Add(s);
            return s;
        }

    }
}
