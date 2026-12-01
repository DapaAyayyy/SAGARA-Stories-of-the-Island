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
        // =====================================================================
        // SPRING MOTION & ORGANIC SECONDARY ANIMATION
        // =====================================================================

        private void UpdateLivingAnimations(float dt)
        {
            float t = Time.unscaledTime;

            // Gentle pointer parallax keeping the 60 FPS coastal vista alive
            Vector2 targetPtr = Vector2.zero;
            if (Mouse.current != null && Screen.width > 0 && Screen.height > 0)
            {
                Vector2 m = Mouse.current.position.ReadValue();
                targetPtr = new Vector2(
                    Mathf.Clamp((m.x / Screen.width) * 2f - 1f, -1f, 1f),
                    Mathf.Clamp((m.y / Screen.height) * 2f - 1f, -1f, 1f));
            }
            smoothedPointer = Vector2.Lerp(smoothedPointer, targetPtr, 1f - Mathf.Exp(-3.2f * dt));

            if (videoBackdrop != null)
            {
                videoBackdrop.style.translate = new Translate(
                    -smoothedPointer.x * backgroundParallaxPx,
                    smoothedPointer.y * backgroundParallaxPx * 0.60f,
                    0f);
            }

            // Staggered entrance choreography (crisp & poised)
            bool entranceReady = introFade < 0.88f || introTimer > 0.08f;
            for (int i = 0; i < entranceNodes.Count; i++)
            {
                var n = entranceNodes[i];
                if (entranceReady && introTimer >= n.delay) n.spring.Target = 1f;
                float p = n.spring.Step(dt);
                n.el.style.opacity = Mathf.Clamp01(p * 1.18f);

                if (n.el == logoWrapper)
                {
                    float floatY = Mathf.Sin(t * 1.10f) * 3.8f * Mathf.Clamp01(p);
                    float tilt = Mathf.Sin(t * 0.78f + 0.5f) * 0.45f * Mathf.Clamp01(p);
                    float ox = (1f - p) * n.startOffsetX + smoothedPointer.x * logoParallaxPx;
                    float oy = (1f - p) * n.startOffsetY + floatY - smoothedPointer.y * logoParallaxPx * 0.38f;
                    n.el.style.translate = new Translate(ox, oy, 0f);
                    n.el.style.scale = new Scale(Vector3.one * Mathf.Lerp(n.startScale, 1f, p));
                    n.el.style.rotate = new Rotate(Angle.Degrees(tilt));
                }
                else
                {
                    n.el.style.translate = new Translate((1f - p) * n.startOffsetX, (1f - p) * n.startOffsetY, 0f);
                    n.el.style.scale = new Scale(Vector3.one * Mathf.Lerp(n.startScale, 1f, p));
                }
            }

            // Update all physical two-part sculpted clay buttons first so the perched Frangipani tracks exact cap Y!
            for (int i = 0; i < allButtons.Count; i++)
            {
                allButtons[i].UpdateSpring(dt);
            }

            // Update integrated 3D Frangipani perched right on the selected plaque's upper-left chamfered shoulder!
            if (perchedFrangipani != null && mainButtons.Count > 0)
            {
                var selBtn = mainButtons[Mathf.Clamp(mainFocusIndex, 0, mainButtons.Count - 1)];
                // Gently ease rotation target back to natural resting tilt (-6 deg) after transition flourish
                flowerRotSpring.Target = Mathf.Lerp(flowerRotSpring.Target, -6f, 1f - Mathf.Exp(-3.5f * dt));

                float baseY = flowerYSpring.Step(dt);
                float arcX = flowerArcXSpring.Step(dt);
                float rot = flowerRotSpring.Step(dt) + Mathf.Sin(t * 1.35f) * 2.8f;
                float sc = flowerScaleSpring.Step(dt);

                // Couple physically with the selected face cap's hover elevation & vertical press plunge!
                float followX = -18f + selBtn.CurrentSlideX + arcX;
                float followY = baseY - 18f + selBtn.CurrentCapY;
                float pressTuck = selBtn.IsPressed ? 0.93f : 1.0f;

                perchedFrangipani.style.left = followX;
                perchedFrangipani.style.top = followY;
                perchedFrangipani.style.rotate = new Rotate(Angle.Degrees(rot));
                perchedFrangipani.style.scale = new Scale(Vector3.one * (sc * pressTuck));
            }

            // Update sculpted clay segmented Quality selector (408px track -> 132px tiles, 4px inset)
            if (qualityControl != null)
            {
                float idxPos = qualityControl.slideIndexSpring.Step(dt);
                float st = qualityControl.stretchSpring.Step(dt);
                qualityControl.activeTile.style.left = 4f + idxPos * 134f;
                qualityControl.activeTile.style.scale = new Scale(new Vector3(st, 1f / Mathf.Max(0.88f, st), 1f));
                for (int i = 0; i < 3; i++)
                {
                    float w = Mathf.Clamp01(1f - Mathf.Abs(idxPos - i));
                    Color baseCol = qualityControl.hovered[i] ? HoverSlotTint : WarmUmberText;
                    qualityControl.labels[i].style.color = Color.Lerp(baseCol, CreamOnActive, w);
                }
            }

            // Update Resolution stepper spring
            if (resolutionControl != null)
            {
                float nx = resolutionControl.nudgeXSpring.Step(dt);
                float sc = resolutionControl.scaleSpring.Step(dt);
                resolutionControl.valueLabel.style.translate = new Translate(nx, 0f, 0f);
                resolutionControl.valueLabel.style.scale = new Scale(Vector3.one * sc);
            }

            // Update sculpted clay Off/On toggles (204px track -> 96px tile, 4px inset, 100px travel)
            for (int i = 0; i < clayToggles.Count; i++)
            {
                var tgl = clayToggles[i];
                float p = tgl.slideSpring.Step(dt);
                float st = tgl.stretchSpring.Step(dt);
                float c = Mathf.Clamp01(p);
                tgl.activeTile.style.left = 4f + p * 100f;
                tgl.activeTile.style.scale = new Scale(new Vector3(st, 1f / Mathf.Max(0.88f, st), 1f));
                Color offInactive = tgl.hoveredOff ? HoverSlotTint : WarmUmberText;
                Color onInactive = tgl.hoveredOn ? HoverSlotTint : WarmUmberText;
                tgl.offLabel.style.color = Color.Lerp(CreamOnActive, offInactive, c);
                tgl.onLabel.style.color = Color.Lerp(onInactive, CreamOnActive, c);
            }

            // Update carved clay groove sliders
            for (int i = 0; i < claySliders.Count; i++)
            {
                var sl = claySliders[i];
                sl.knobScaleSpring.Target = sl.dragging ? 1.14f : (sl.hovered ? 1.07f : 1.0f);
                float sc = sl.knobScaleSpring.Step(dt);
                float fv = Mathf.Clamp01(sl.fillSpring.Step(dt));
                float tilt = sl.knobTiltSpring.Step(dt);
                sl.fillBar.style.width = Length.Percent(fv * 100f);
                sl.knob.style.left = Length.Percent(fv * 100f);
                sl.knob.style.scale = new Scale(Vector3.one * sc);
                sl.knob.style.rotate = new Rotate(Angle.Degrees(tilt));
            }

            // Update sculpted clay boards (Settings, Credits, Centered Exit & Display Confirmation)
            UpdateClayBoardModal(settingsBoard, dt);
            UpdateClayBoardModal(creditsBoard, dt);
            UpdateClayBoardModal(exitBoard, dt);
            UpdateClayBoardModal(displayConfirmBoard, dt);

            // Smooth coordinated retreat of left title cluster when Settings, DisplayConfirm, or Credits opens;
            // keep main stage softly dimmed (but gracefully present!) behind centered Exit Confirmation!
            bool retreatStage = activeLayer == MenuLayer.Settings ||
                                activeLayer == MenuLayer.Credits ||
                                activeLayer == MenuLayer.DisplayConfirm;
            stageRetreatSpring.Target = retreatStage ? 1f : 0f;
            float ret = stageRetreatSpring.Step(dt);
            if (leftStageGroup != null && !isTransitioning)
            {
                float vis = 1f - Mathf.Clamp01(ret * 1.35f);
                leftStageGroup.style.opacity = vis;
                leftStageGroup.style.translate = new Translate(-ret * 38f, 0f, 0f);
                leftStageGroup.style.display = vis <= 0.01f ? DisplayStyle.None : DisplayStyle.Flex;
            }

            if (resetFlashTimer > 0f && resetDefaultsBtn != null)
            {
                resetFlashTimer -= dt;
                if (resetFlashTimer <= 0f)
                {
                    resetDefaultsBtn.Label.text = "Reset to Default";
                    UpdateResetDisabledState();
                }
            }

            // Soft sunlit ambient motes
            for (int i = 0; i < motes.Count; i++)
            {
                var m = motes[i];
                m.xPct += m.speedX * dt;
                m.yPct += m.speedY * dt;
                if (m.xPct > 104f) m.xPct = -4f;
                if (m.yPct < -4f) m.yPct = 104f;
                float twinkle = 0.55f + 0.45f * Mathf.Sin(t * 1.6f + m.phase);
                m.el.style.left = Length.Percent(m.xPct);
                m.el.style.top = Length.Percent(m.yPct);
                m.el.style.opacity = m.baseAlpha * twinkle;
            }
        }

        private static void UpdateClayBoardModal(ClayBoardModal modal, float dt)
        {
            if (modal == null || modal.scrim == null || modal.board == null) return;
            modal.openSpring.Target = modal.targetOpen;
            float p = modal.openSpring.Step(dt);

            if (p <= 0.008f && modal.targetOpen <= 0f)
            {
                if (modal.scrim.style.display != DisplayStyle.None) modal.scrim.style.display = DisplayStyle.None;
                return;
            }
            if (modal.scrim.style.display != DisplayStyle.Flex) modal.scrim.style.display = DisplayStyle.Flex;

            modal.scrim.style.opacity = Mathf.Clamp01(p * 1.15f);

            if (modal.centeredModal)
            {
                // Poised centered dialog pop-in (subtle lift & scale — authoritative yet cozy!)
                float sc = Mathf.Lerp(0.93f, 1.0f, p);
                float oy = (1f - p) * 14f;
                modal.board.style.translate = new Translate(0f, oy, 0f);
                modal.board.style.scale = new Scale(Vector3.one * sc);
            }
            else
            {
                float sc = Mathf.Lerp(0.95f, 1.0f, p);
                float ox = (1f - p) * -36f;
                modal.board.style.translate = new Translate(ox, (1f - p) * 10f, 0f);
                modal.board.style.scale = new Scale(Vector3.one * sc);
            }

            for (int i = 0; i < modal.staggeredRows.Count; i++)
            {
                float d = Mathf.Min(0.32f, 0.04f + i * 0.042f);
                float local = Mathf.Clamp01((p - d) / 0.40f);
                float s = local * local * (3f - 2f * local);
                var row = modal.staggeredRows[i];
                row.style.opacity = s;
                row.style.translate = new Translate(0f, (1f - s) * 8f, 0f);
            }
        }


        private void BuildFloatingMotes()
        {
            motes.Clear();
            var layer = new VisualElement { name = "SunlitMotesLayer", pickingMode = PickingMode.Ignore };
            layer.StretchToParentSize();
            root.Add(layer);

            var rng = new System.Random(2026);
            for (int i = 0; i < 12; i++)
            {
                float sz = 3.5f + (float)rng.NextDouble() * 5.0f;
                var dot = new VisualElement { pickingMode = PickingMode.Ignore };
                dot.style.position = Position.Absolute;
                dot.style.width = sz;
                dot.style.height = sz;
                dot.style.borderTopLeftRadius = sz;
                dot.style.borderTopRightRadius = sz;
                dot.style.borderBottomLeftRadius = sz;
                dot.style.borderBottomRightRadius = sz;
                dot.style.backgroundColor = (i % 3 == 0)
                    ? new Color(1f, 0.94f, 0.72f, 1f)
                    : new Color(1f, 0.99f, 0.95f, 1f);
                layer.Add(dot);

                motes.Add(new FloatingMote
                {
                    el = dot,
                    xPct = (float)rng.NextDouble() * 100f,
                    yPct = (float)rng.NextDouble() * 100f,
                    speedX = 0.50f + (float)rng.NextDouble() * 0.9f,
                    speedY = -(0.35f + (float)rng.NextDouble() * 0.7f),
                    phase = (float)rng.NextDouble() * 6.28f,
                    baseAlpha = 0.14f + (float)rng.NextDouble() * 0.20f
                });
            }
        }

    }
}
