using System;
using System.Collections;
using System.Collections.Generic;
using Sagara.DermagaV2;
using Sagara.SceneTransitions;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;
using UnityEngine.Video;

namespace Sagara.MainMenu
{
    public sealed partial class MainMenuController
    {
        private VisualElement CreateCarvedSectionTray(string title, float marginBottom, ClayBoardModal owner)
        {
            var tray = new VisualElement();
            tray.style.paddingTop = 18f;
            tray.style.paddingBottom = 18f;
            tray.style.paddingLeft = 26f;
            tray.style.paddingRight = 26f;
            tray.style.marginBottom = marginBottom;
            if (assets.RecessTray)
            {
                tray.style.backgroundImage = Background.FromTexture2D(assets.RecessTray);
                tray.style.backgroundSize = new BackgroundSize(Length.Percent(100f), Length.Percent(100f));
            }
            owner.staggeredRows.Add(tray);

            var lbl = new Label(title) { pickingMode = PickingMode.Ignore };
            ApplyFont(lbl, displayFontAsset);
            lbl.style.fontSize = 21f;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.color = TerracottaAccent;
            lbl.style.letterSpacing = 0.4f;
            lbl.style.marginBottom = 12f;
            tray.Add(lbl);

            return tray;
        }

        private static VisualElement CreateSubtleDivider()
        {
            var line = new VisualElement { pickingMode = PickingMode.Ignore };
            line.style.height = 1f;
            line.style.backgroundColor = SoftWarmDivider;
            line.style.marginTop = 9f;
            line.style.marginBottom = 9f;
            return line;
        }

        private void AddQualitySegmentedRow(VisualElement parent)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.justifyContent = Justify.SpaceBetween;
            row.style.minHeight = 54f;
            parent.Add(row);

            var lbl = new Label("Graphics Quality") { pickingMode = PickingMode.Ignore };
            ApplyFont(lbl, bodyFontAsset);
            lbl.style.fontSize = 20f;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.color = EspressoText;
            row.Add(lbl);

            qualityControl = new ClayQualitySegmentControl();

            // Generous carved 3-slot clay pocket (408 x 54)
            var track = new VisualElement { name = "QualitySegmentedTrack" };
            track.style.width = 408f;
            track.style.height = 54f;
            track.style.flexDirection = FlexDirection.Row;
            track.style.alignItems = Align.Center;
            if (assets.TrackSegmented)
            {
                track.style.backgroundImage = Background.FromTexture2D(assets.TrackSegmented);
                track.style.backgroundSize = new BackgroundSize(Length.Percent(100f), Length.Percent(100f));
            }
            row.Add(track);

            // Sliding sculpted warm baked-terracotta clay tile (132 x 46)
            qualityControl.activeTile = new VisualElement { name = "QualityActiveTile", pickingMode = PickingMode.Ignore };
            qualityControl.activeTile.style.position = Position.Absolute;
            qualityControl.activeTile.style.top = 4f;
            qualityControl.activeTile.style.left = 272f;
            qualityControl.activeTile.style.width = 132f;
            qualityControl.activeTile.style.height = 46f;
            if (assets.SegmentActive)
            {
                qualityControl.activeTile.style.backgroundImage = Background.FromTexture2D(assets.SegmentActive);
                qualityControl.activeTile.style.backgroundSize = new BackgroundSize(Length.Percent(100f), Length.Percent(100f));
            }
            track.Add(qualityControl.activeTile);

            for (int i = 0; i < 3; i++)
            {
                int tier = i;
                var slot = new VisualElement { name = $"QualitySlot_{i}" };
                slot.style.flexGrow = 1;
                slot.style.height = Length.Percent(100f);
                slot.style.alignItems = Align.Center;
                slot.style.justifyContent = Justify.Center;
                track.Add(slot);
                qualityControl.slots[i] = slot;

                var tl = new Label(SagaraGameSettings.QualityLabels[i]) { pickingMode = PickingMode.Ignore };
                ApplyFont(tl, bodyFontAsset);
                tl.style.fontSize = 17.5f;
                tl.style.unityFontStyleAndWeight = FontStyle.Bold;
                tl.style.paddingBottom = 2f;
                slot.Add(tl);
                qualityControl.labels[i] = tl;

                slot.RegisterCallback<MouseEnterEvent>(_ =>
                {
                    qualityControl.hovered[tier] = true;
                    if (menuAudio) menuAudio.PlayHover(tier);
                });
                slot.RegisterCallback<MouseLeaveEvent>(_ => qualityControl.hovered[tier] = false);
                slot.RegisterCallback<PointerDownEvent>(evt =>
                {
                    evt.StopPropagation();
                    if (SagaraGameSettings.QualityTier == tier) return;
                    SagaraGameSettings.SetQualityTier(tier);
                    qualityControl.stretchSpring.Impulse(1.25f);
                    if (menuAudio) menuAudio.PlayClick();
                    RefreshSettingsVisuals(false);
                });
            }
        }

        private void AddResolutionRow(VisualElement parent)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.justifyContent = Justify.SpaceBetween;
            row.style.minHeight = 52f;
            parent.Add(row);

            var lbl = new Label("Resolution") { pickingMode = PickingMode.Ignore };
            ApplyFont(lbl, bodyFontAsset);
            lbl.style.fontSize = 20f;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.color = EspressoText;
            row.Add(lbl);

            resolutionControl = new ClayResolutionControl();
            var ctrl = new VisualElement();
            ctrl.style.flexDirection = FlexDirection.Row;
            ctrl.style.alignItems = Align.Center;
            row.Add(ctrl);

            resolutionControl.prevBtn = new SculptedClayButton(
                0, "Btn_ResPrev", "‹", ClayButtonVariant.SmallPebble,
                assets, displayFontAsset, width: 54f, height: 48f, fontSize: 25f,
                slideOnHoverPx: 0f, leftAlignLabel: false,
                onClick: () =>
                {
                    int c = SagaraGameSettings.AvailableResolutions.Count;
                    if (c <= 0) return;
                    SagaraGameSettings.RequestResolutionIndex((SagaraGameSettings.ResolutionIndex - 1 + c) % c, requireConfirmation: true, promptImmediately: false);
                    resolutionControl.nudgeXSpring.Value = -14f;
                    resolutionControl.scaleSpring.Impulse(0.75f);
                    RefreshSettingsVisuals(false);
                },
                onHoverAudio: () => { if (menuAudio) menuAudio.PlayHover(0); },
                onPressAudio: () => { if (menuAudio) menuAudio.PlayPressDown(); },
                onConfirmAudio: () => { if (menuAudio) menuAudio.PlayClick(); });
            allButtons.Add(resolutionControl.prevBtn);
            ctrl.Add(resolutionControl.prevBtn.Root);

            var valBox = new VisualElement { pickingMode = PickingMode.Ignore };
            valBox.style.width = 220f;
            valBox.style.height = 48f;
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

            resolutionControl.valueLabel = new Label("1920 × 1080") { pickingMode = PickingMode.Ignore };
            ApplyFont(resolutionControl.valueLabel, bodyFontAsset);
            resolutionControl.valueLabel.style.fontSize = 18.5f;
            resolutionControl.valueLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            resolutionControl.valueLabel.style.color = EspressoText;
            valBox.Add(resolutionControl.valueLabel);

            resolutionControl.nextBtn = new SculptedClayButton(
                1, "Btn_ResNext", "›", ClayButtonVariant.SmallPebble,
                assets, displayFontAsset, width: 54f, height: 48f, fontSize: 25f,
                slideOnHoverPx: 0f, leftAlignLabel: false,
                onClick: () =>
                {
                    int c = SagaraGameSettings.AvailableResolutions.Count;
                    if (c <= 0) return;
                    SagaraGameSettings.RequestResolutionIndex((SagaraGameSettings.ResolutionIndex + 1) % c, requireConfirmation: true, promptImmediately: false);
                    resolutionControl.nudgeXSpring.Value = 14f;
                    resolutionControl.scaleSpring.Impulse(0.75f);
                    RefreshSettingsVisuals(false);
                },
                onHoverAudio: () => { if (menuAudio) menuAudio.PlayHover(2); },
                onPressAudio: () => { if (menuAudio) menuAudio.PlayPressDown(); },
                onConfirmAudio: () => { if (menuAudio) menuAudio.PlayClick(); });
            allButtons.Add(resolutionControl.nextBtn);
            ctrl.Add(resolutionControl.nextBtn.Root);
        }

        private ClayToggleControl AddClayToggleRow(VisualElement parent, string title, Action<bool> onChanged)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.justifyContent = Justify.SpaceBetween;
            row.style.minHeight = 50f;
            parent.Add(row);

            var lbl = new Label(title) { pickingMode = PickingMode.Ignore };
            ApplyFont(lbl, bodyFontAsset);
            lbl.style.fontSize = 20f;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.color = EspressoText;
            row.Add(lbl);

            var tgl = new ClayToggleControl { onChanged = onChanged };

            // Generous carved clay toggle pocket (204 x 50)
            var track = new VisualElement { name = $"ClayToggle_{title}" };
            track.style.width = 204f;
            track.style.height = 50f;
            track.style.flexDirection = FlexDirection.Row;
            track.style.alignItems = Align.Center;
            if (assets.TrackToggle)
            {
                track.style.backgroundImage = Background.FromTexture2D(assets.TrackToggle);
                track.style.backgroundSize = new BackgroundSize(Length.Percent(100f), Length.Percent(100f));
            }
            row.Add(track);

            // Chunky sculpted sliding terracotta tile (96 x 42)
            tgl.activeTile = new VisualElement { name = "ToggleActiveClay", pickingMode = PickingMode.Ignore };
            tgl.activeTile.style.position = Position.Absolute;
            tgl.activeTile.style.top = 4f;
            tgl.activeTile.style.left = 104f;
            tgl.activeTile.style.width = 96f;
            tgl.activeTile.style.height = 42f;
            if (assets.SegmentActive)
            {
                tgl.activeTile.style.backgroundImage = Background.FromTexture2D(assets.SegmentActive);
                tgl.activeTile.style.backgroundSize = new BackgroundSize(Length.Percent(100f), Length.Percent(100f));
            }
            track.Add(tgl.activeTile);

            var offZone = new VisualElement { name = "OffHalf" };
            offZone.style.flexGrow = 1;
            offZone.style.height = Length.Percent(100f);
            offZone.style.alignItems = Align.Center;
            offZone.style.justifyContent = Justify.Center;
            tgl.offLabel = new Label("Off") { pickingMode = PickingMode.Ignore };
            ApplyFont(tgl.offLabel, bodyFontAsset);
            tgl.offLabel.style.fontSize = 17.5f;
            tgl.offLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            tgl.offLabel.style.paddingBottom = 2f;
            offZone.Add(tgl.offLabel);
            track.Add(offZone);

            var onZone = new VisualElement { name = "OnHalf" };
            onZone.style.flexGrow = 1;
            onZone.style.height = Length.Percent(100f);
            onZone.style.alignItems = Align.Center;
            onZone.style.justifyContent = Justify.Center;
            tgl.onLabel = new Label("On") { pickingMode = PickingMode.Ignore };
            ApplyFont(tgl.onLabel, bodyFontAsset);
            tgl.onLabel.style.fontSize = 17.5f;
            tgl.onLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            tgl.onLabel.style.paddingBottom = 2f;
            onZone.Add(tgl.onLabel);
            track.Add(onZone);

            Action<bool> setVal = next =>
            {
                if (tgl.isOn == next) return;
                tgl.isOn = next;
                tgl.slideSpring.Target = next ? 1f : 0f;
                tgl.stretchSpring.Impulse(1.25f);
                if (menuAudio) menuAudio.PlayToggle(next);
                tgl.onChanged?.Invoke(next);
            };

            offZone.RegisterCallback<MouseEnterEvent>(_ => { tgl.hoveredOff = true; if (menuAudio) menuAudio.PlayHover(0); });
            offZone.RegisterCallback<MouseLeaveEvent>(_ => tgl.hoveredOff = false);
            onZone.RegisterCallback<MouseEnterEvent>(_ => { tgl.hoveredOn = true; if (menuAudio) menuAudio.PlayHover(2); });
            onZone.RegisterCallback<MouseLeaveEvent>(_ => tgl.hoveredOn = false);
            offZone.RegisterCallback<PointerDownEvent>(evt => { evt.StopPropagation(); setVal(false); });
            onZone.RegisterCallback<PointerDownEvent>(evt => { evt.StopPropagation(); setVal(true); });

            clayToggles.Add(tgl);
            return tgl;
        }

        private ClaySliderControl AddClaySliderRow(
            VisualElement parent,
            string title,
            Action<float> onChanged,
            Action onReleased,
            bool isLast)
        {
            var block = new VisualElement();
            block.style.marginBottom = isLast ? 2f : 14f;
            parent.Add(block);

            var top = new VisualElement { pickingMode = PickingMode.Ignore };
            top.style.flexDirection = FlexDirection.Row;
            top.style.justifyContent = Justify.SpaceBetween;
            top.style.alignItems = Align.Center;
            top.style.marginBottom = 6f;
            block.Add(top);

            var lbl = new Label(title) { pickingMode = PickingMode.Ignore };
            ApplyFont(lbl, bodyFontAsset);
            lbl.style.fontSize = 19.5f;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.color = EspressoText;
            top.Add(lbl);

            var pct = new Label("100%") { pickingMode = PickingMode.Ignore };
            ApplyFont(pct, bodyFontAsset);
            pct.style.fontSize = 18.5f;
            pct.style.unityFontStyleAndWeight = FontStyle.Bold;
            pct.style.color = TerracottaAccent;
            top.Add(pct);

            // Generous 42px tactile slider interaction area
            var hit = new VisualElement { name = $"ClaySlider_{title}" };
            hit.style.height = 42f;
            hit.style.justifyContent = Justify.Center;
            block.Add(hit);

            // Carved clay recessed channel groove (18px tall, crisp rounded pill caps)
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

            // Warm sunlit baked-terracotta glazed fill bar
            var fill = new VisualElement { pickingMode = PickingMode.Ignore };
            fill.style.height = Length.Percent(100f);
            fill.style.width = Length.Percent(100f);
            if (assets.SliderFill)
            {
                fill.style.backgroundImage = Background.FromTexture2D(assets.SliderFill);
                fill.style.backgroundSize = new BackgroundSize(Length.Percent(100f), Length.Percent(100f));
            }
            groove.Add(fill);

            // Inset knob rail so the round 38px ceramic bead covers the groove end-caps cleanly at 0% and 100%!
            var knobRail = new VisualElement { pickingMode = PickingMode.Ignore };
            knobRail.style.position = Position.Absolute;
            knobRail.style.left = 14f;
            knobRail.style.right = 14f;
            knobRail.style.top = 0f;
            knobRail.style.bottom = 0f;
            knobRail.style.justifyContent = Justify.Center;
            hit.Add(knobRail);

            // Chunky round hand-sculpted ceramic-clay slider bead (38x38)
            var knob = new VisualElement { pickingMode = PickingMode.Ignore };
            knob.style.position = Position.Absolute;
            knob.style.width = 38f;
            knob.style.height = 38f;
            knob.style.marginLeft = -19f;
            knob.style.left = Length.Percent(100f);
            if (assets.SliderKnob)
            {
                knob.style.backgroundImage = Background.FromTexture2D(assets.SliderKnob);
                knob.style.backgroundSize = new BackgroundSize(Length.Percent(100f), Length.Percent(100f));
            }
            knobRail.Add(knob);

            var sl = new ClaySliderControl
            {
                hitArea = hit,
                fillBar = fill,
                knob = knob,
                pctLabel = pct,
                onChanged = onChanged,
                onReleased = onReleased
            };

            Action<Vector2> applyDrag = localPos =>
            {
                float w = hit.resolvedStyle.width;
                if (w <= 1f) return;
                float norm = Mathf.Clamp01(localPos.x / w);
                int bucket = Mathf.RoundToInt(norm * 12f);
                if (bucket != sl.lastTickBucket)
                {
                    sl.lastTickBucket = bucket;
                    if (menuAudio) menuAudio.PlaySliderTick(norm);
                }
                sl.knobTiltSpring.Target = (norm - 0.5f) * 10f;
                sl.SetValueVisual(norm);
                sl.onChanged?.Invoke(norm);
            };

            hit.RegisterCallback<MouseEnterEvent>(_ => { sl.hovered = true; if (menuAudio) menuAudio.PlayHover(2); });
            hit.RegisterCallback<MouseLeaveEvent>(_ => sl.hovered = false);
            hit.RegisterCallback<PointerDownEvent>(evt =>
            {
                sl.dragging = true;
                sl.lastTickBucket = -1;
                hit.CapturePointer(evt.pointerId);
                sl.knobScaleSpring.Impulse(1.2f);
                applyDrag(evt.localPosition);
                evt.StopPropagation();
            });
            hit.RegisterCallback<PointerMoveEvent>(evt => { if (sl.dragging) { applyDrag(evt.localPosition); evt.StopPropagation(); } });
            hit.RegisterCallback<PointerUpEvent>(evt =>
            {
                if (!sl.dragging) return;
                sl.dragging = false;
                if (hit.HasPointerCapture(evt.pointerId)) hit.ReleasePointer(evt.pointerId);
                sl.knobTiltSpring.Target = 0f;
                sl.onReleased?.Invoke();
                evt.StopPropagation();
            });

            claySliders.Add(sl);
            return sl;
        }

    }
}
