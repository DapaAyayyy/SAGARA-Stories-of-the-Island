using System;
using Sagara.Dermaga.Fishing;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace Sagara.DermagaV2
{
    public sealed partial class DermagaFishingHud
    {
        private void BuildUi()
        {
            rootContainer = new VisualElement { name = "DermagaFishingHud", pickingMode = PickingMode.Ignore };
            rootContainer.StretchToParentSize();
            rootContainer.AddToClassList("fish-root");
            if (fishingStyle)
            {
                rootContainer.styleSheets.Add(fishingStyle);
            }
            ApplyBodyFont(rootContainer);

            BuildStatusPill();
            BuildBiteAlert();
            BuildFailBanner();
            BuildMinigameDeck();
            BuildCenteredResultModal();
        }

        private void BuildStatusPill()
        {
            statusWrap = MakeEl(rootContainer, "fish-status-wrap", ignorePicking: true);
            statusBg = MakeEl(statusWrap, "fish-status-bg", ignorePicking: true);
            statusBg.generateVisualContent += DrawStatusRibbonBg;

            statusIcon = MakeEl(statusWrap, "fish-status-icon", ignorePicking: true);
            statusIcon.generateVisualContent += DrawBobberIcon;

            var textCol = MakeEl(statusWrap, "fish-status-text-col", ignorePicking: true);
            statusLabel = MakeLabel(textCol, "Melempar kail...", "fish-status-label", display: true);
            statusSub = MakeLabel(textCol, "Perhatikan riak air di dermaga", "fish-status-sub", display: false);

            statusEscButton = MakeEscButton(statusWrap);
        }

        private void BuildBiteAlert()
        {
            worldBite = MakeEl(rootContainer, "fish-world-bite", ignorePicking: true);
            worldBiteCanvas = MakeEl(worldBite, "fish-world-bite-canvas", ignorePicking: true);
            worldBiteCanvas.generateVisualContent += DrawWorldBiteBeacon;

            biteBanner = MakeEl(rootContainer, "fish-bite-banner", ignorePicking: true);
            biteBg = MakeEl(biteBanner, "fish-bite-bg", ignorePicking: true);
            biteBg.generateVisualContent += DrawBiteBannerBg;
            biteTitle = MakeLabel(biteBanner, "Ada Tarikan!", "fish-bite-title", display: true);
            biteSub = MakeLabel(biteBanner, "Bersiap!", "fish-bite-sub", display: true);
        }

        private void BuildFailBanner()
        {
            failBanner = MakeEl(rootContainer, "fish-fail-banner", ignorePicking: true);
            failBg = MakeEl(failBanner, "fish-fail-bg", ignorePicking: true);
            failBg.generateVisualContent += DrawFailBannerBg;
            MakeLabel(failBanner, "Tangkapan Terlepas", "fish-fail-title", display: true);
            MakeLabel(failBanner, "Tenang, laut masih menyimpan cerita.", "fish-fail-sub", display: false);
        }

        private void BuildMinigameDeck()
        {
            miniAssembly = MakeEl(rootContainer, "fish-mini-assembly", ignorePicking: true);

            // Soft feathered ocean-mist backing (zero hard box edges — blends into the 3D world!)
            miniScrim = MakeEl(miniAssembly, "fish-mini-scrim", ignorePicking: true);
            miniScrim.generateVisualContent += DrawMiniScrim;

            var core = MakeEl(miniAssembly, "fish-deck-core", ignorePicking: true);

            // Whisper-clean floating header: Diamond + Rarity + 5 floating combination pips
            var header = MakeEl(core, "fish-deck-header", ignorePicking: true);
            headerDiamond = MakeEl(header, "fish-header-diamond", ignorePicking: true);
            headerDiamond.generateVisualContent += ctx => DrawGoldenDiamondIcon(ctx, 5.8f);
            rarityLabel = MakeLabel(header, "Common", "fish-rarity-label", display: true);

            var stepRow = MakeEl(header, "fish-step-row", ignorePicking: true);
            for (int i = 0; i < 5; i++)
            {
                stepDots[i] = MakeEl(stepRow, "fish-step-dot", ignorePicking: true);
            }

            // 4 Floating 3D Keycaps strung along a delicate golden fishing-line filigree
            var body = MakeEl(core, "fish-deck-body", ignorePicking: true);
            keysLineBg = MakeEl(body, "fish-keys-line-bg", ignorePicking: true);
            keysLineBg.generateVisualContent += DrawKeysLineBg;
            var keysStage = MakeEl(body, "fish-keys-stage", ignorePicking: true);

            ghostKeyRow = MakeEl(keysStage, "fish-keys-ghost", ignorePicking: true);
            ghostKeyRow.style.opacity = 0f;
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                var slot = new GhostSlot();
                var wrap = MakeEl(ghostKeyRow, "fish-key-slot", ignorePicking: true);
                slot.cap = MakeEl(wrap, "fish-key-cap", ignorePicking: true);
                slot.arrow = MakeEl(slot.cap, "fish-key-arrow", ignorePicking: true);
                slot.arrow.generateVisualContent += ctx => DrawGhostArrow(ctx, idx);
                ghostSlots[i] = slot;
            }

            activeKeyRow = MakeEl(keysStage, "fish-keys-row", ignorePicking: true);
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                var slot = new KeySlot();
                slot.root = MakeEl(activeKeyRow, "fish-key-slot", ignorePicking: true);
                slot.fx = MakeEl(slot.root, "fish-key-fx", ignorePicking: true);
                slot.fx.generateVisualContent += ctx => DrawKeySlotFx(ctx, idx);
                slot.cap = MakeEl(slot.root, "fish-key-cap", ignorePicking: true);
                slot.arrow = MakeEl(slot.cap, "fish-key-arrow", ignorePicking: true);
                slot.arrow.generateVisualContent += ctx => DrawActiveArrow(ctx, idx);
                slot.pop = MakeLabel(slot.root, "", "fish-key-pop", display: true);
                activeSlots[i] = slot;
            }

            // Sleek Floating Glowing Countdown Ribbon directly under the 4 keys
            var track = MakeEl(core, "fish-timer-track", ignorePicking: true);
            timerBarCanvas = MakeEl(track, "fish-timer-wave", ignorePicking: true);
            timerBarCanvas.generateVisualContent += DrawCountdownTimerBar;

            // Subtle floating Esc micro-pill
            miniEscButton = MakeFloatingEscPill(core);

            // Independent Majestic Bottom-Right Nautical Catch Gauge (keeps 4 keys 100% dead-center!)
            gaugeWrap = MakeEl(rootContainer, "fish-gauge-wrap", ignorePicking: true);
            gaugeTank = MakeEl(gaugeWrap, "fish-gauge-tank", ignorePicking: true);
            gaugeTank.generateVisualContent += DrawWaterTankGauge;
        }

        private Button MakeFloatingEscPill(VisualElement parent)
        {
            var btn = new Button(() =>
            {
                DermagaUiAudio.PlayClick();
                if (session && session.Busy)
                {
                    session.Cancel();
                }
            }) { text = "", focusable = false };
            btn.AddToClassList("fish-esc-pill");
            AttachTactileFeedback(btn);
            parent.Add(btn);
            MakeLabel(btn, "Esc", "fish-esc-pill-cap", display: true);
            MakeLabel(btn, "Batal", "fish-esc-pill-label", display: true);
            return btn;
        }

        private void BuildCenteredResultModal()
        {
            resultModal = MakeEl(rootContainer, "fish-result-modal", ignorePicking: false);
            resultAmbience = MakeEl(resultModal, "fish-result-ambience", ignorePicking: true);
            resultAmbience.generateVisualContent += DrawCenteredRewardAmbience;

            resultCenter = MakeEl(resultModal, "fish-result-center", ignorePicking: true);

            // Minimal Golden Top Kicker: —— ◆ TANGKAPAN BERHASIL ◆ ——
            var kickerRow = MakeEl(resultCenter, "fish-result-kicker-row", ignorePicking: true);
            MakeEl(kickerRow, "fish-result-kicker-line", ignorePicking: true);
            resultDiamondL = MakeEl(kickerRow, "fish-result-diamond", ignorePicking: true);
            resultDiamondL.generateVisualContent += ctx => DrawGoldenDiamondIcon(ctx, 5.2f);
            resultKicker = MakeLabel(kickerRow, "TANGKAPAN BERHASIL", "fish-result-kicker", display: true);
            resultDiamondR = MakeEl(kickerRow, "fish-result-diamond", ignorePicking: true);
            resultDiamondR.generateVisualContent += ctx => DrawGoldenDiamondIcon(ctx, 5.2f);
            MakeEl(kickerRow, "fish-result-kicker-line", ignorePicking: true);

            // Hero Floating 3D Fish Turntable Stage
            resultStage = MakeEl(resultCenter, "fish-result-stage", ignorePicking: false);
            resultSpotlight = MakeEl(resultStage, "fish-result-spotlight", ignorePicking: true);
            resultSpotlight.generateVisualContent += DrawHeroFishSpotlight;

            resultSpecimenImage = new Image { scaleMode = ScaleMode.ScaleToFit };
            resultSpecimenImage.AddToClassList("fish-result-specimen");
            resultStage.Add(resultSpecimenImage);

            resultSpecimenImage.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button == 0) resultSpecimenImage.CapturePointer(evt.pointerId);
            });
            resultSpecimenImage.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (resultSpecimenImage.HasPointerCapture(evt.pointerId) && fishPreview != null)
                {
                    fishPreview.Rotate(evt.deltaPosition.x * 0.9f);
                }
            });
            resultSpecimenImage.RegisterCallback<PointerUpEvent>(evt =>
            {
                if (resultSpecimenImage.HasPointerCapture(evt.pointerId))
                {
                    resultSpecimenImage.ReleasePointer(evt.pointerId);
                }
            });

            var dragPill = MakeEl(resultStage, "fish-result-drag-pill", ignorePicking: true);
            if (rotateIcon)
            {
                var rotEl = MakeEl(dragPill, "fish-result-drag-icon", ignorePicking: true);
                rotEl.style.backgroundImage = new StyleBackground(rotateIcon);
            }
            MakeLabel(dragPill, "Seret 360°", "fish-result-drag-text", display: true);

            // Minimal Info Directly Under 3D Hero Fish
            resultName = MakeLabel(resultCenter, "Ikan Badut", "fish-result-name", display: true);
            resultSci = MakeLabel(resultCenter, "Amphiprion ocellaris", "fish-result-sci", display: false);

            var tags = MakeEl(resultCenter, "fish-result-tags", ignorePicking: true);
            resultRarityTag = MakeLabel(tags, "Umum", "fish-result-tag", display: true);
            resultHabitatTag = MakeLabel(tags, "Dermaga Pesisir", "fish-result-tag fish-result-tag-habitat", display: true);

            // Minimal clean game prompt: [Enter] Lanjutkan (no outer pill, no pipe, no chevron)
            continueButton = new Button(AcknowledgeResult) { text = "", focusable = false };
            continueButton.AddToClassList("fish-continue-btn");
            continueButton.RegisterCallback<PointerEnterEvent>(_ =>
            {
                continueHovered = true;
                DermagaUiAudio.PlayHover();
                continueBg?.MarkDirtyRepaint();
            });
            continueButton.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                continueHovered = false;
                continueButton.RemoveFromClassList("sagara-ui-pressed");
                continueBg?.MarkDirtyRepaint();
            });
            continueButton.RegisterCallback<PointerDownEvent>(_ => continueButton.AddToClassList("sagara-ui-pressed"));
            continueButton.RegisterCallback<PointerUpEvent>(_ => continueButton.RemoveFromClassList("sagara-ui-pressed"));
            resultCenter.Add(continueButton);

            continueBg = MakeEl(continueButton, "fish-continue-bg", ignorePicking: true);
            continueBg.generateVisualContent += DrawContinueButtonBg;
            MakeLabel(continueButton, "Enter", "fish-continue-key", display: true);
            continueLabel = MakeLabel(continueButton, "Lanjutkan", "fish-continue-label", display: true);
            continueChevron = null;
        }

        private Button MakeEscButton(VisualElement parent)
        {
            var btn = new Button(() =>
            {
                DermagaUiAudio.PlayClick();
                if (session && session.Busy)
                {
                    session.Cancel();
                }
            }) { text = "", focusable = false };
            btn.AddToClassList("fish-mini-esc");
            AttachTactileFeedback(btn);
            parent.Add(btn);
            MakeLabel(btn, "Esc", "fish-mini-esc-cap", display: true);
            MakeLabel(btn, "Batal", "fish-mini-esc-label", display: true);
            return btn;
        }

    }
}
