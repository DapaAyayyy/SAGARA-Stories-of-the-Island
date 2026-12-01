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
        // UI CONSTRUCTION — 3D CLAY VISUALS + CLEAN ALL-INSIDE LAYOUT
        // =====================================================================

        private void BuildUi()
        {
            var docRoot = uiDoc.rootVisualElement;
            docRoot.Clear();
            docRoot.StretchToParentSize();
            docRoot.pickingMode = PickingMode.Ignore;

            // 1. TOP-RIGHT SETTINGS GEAR BUTTON (Exact same visual height & baseline as "Jurnal"!)
            hudBtnRoot = new VisualElement { name = "DermagaSettingsGearButton" };
            hudBtnRoot.style.position = Position.Absolute;
            hudBtnRoot.style.top = 24f;
            hudBtnRoot.style.right = 24f;
            hudBtnRoot.style.width = 40f;
            hudBtnRoot.style.height = 38f;
            hudBtnRoot.style.overflow = Overflow.Visible;
            docRoot.Add(hudBtnRoot);

            var hudBase = new VisualElement { pickingMode = PickingMode.Ignore };
            hudBase.style.position = Position.Absolute;
            hudBase.style.left = 0f;
            hudBase.style.top = 3f;
            hudBase.style.width = 40f;
            hudBase.style.height = 35f;
            if (assets.PebbleBaseIdle)
            {
                hudBase.style.backgroundImage = Background.FromTexture2D(assets.PebbleBaseIdle);
                hudBase.style.backgroundSize = new BackgroundSize(Length.Percent(100f), Length.Percent(100f));
            }
            hudBtnRoot.Add(hudBase);

            hudBtnCap = new VisualElement { pickingMode = PickingMode.Ignore };
            hudBtnCap.style.position = Position.Absolute;
            hudBtnCap.style.left = 0f;
            hudBtnCap.style.top = 0f;
            hudBtnCap.style.width = 40f;
            hudBtnCap.style.height = 35f;
            hudBtnCap.style.alignItems = Align.Center;
            hudBtnCap.style.justifyContent = Justify.Center;
            if (assets.PebbleIdle)
            {
                hudBtnCap.style.backgroundImage = Background.FromTexture2D(assets.PebbleIdle);
                hudBtnCap.style.backgroundSize = new BackgroundSize(Length.Percent(100f), Length.Percent(100f));
            }
            hudBtnRoot.Add(hudBtnCap);

            hudGearIcon = new VisualElement { name = "SettingsGearGlyph", pickingMode = PickingMode.Ignore };
            hudGearIcon.style.width = 19f;
            hudGearIcon.style.height = 19f;
            if (gearIconTex)
            {
                hudGearIcon.style.backgroundImage = Background.FromTexture2D(gearIconTex);
                hudGearIcon.style.backgroundSize = new BackgroundSize(Length.Percent(100f), Length.Percent(100f));
            }
            hudBtnCap.Add(hudGearIcon);

            hudBtnRoot.RegisterCallback<MouseEnterEvent>(_ => { hudHovered = true; DermagaUiAudio.PlayHover(); });
            hudBtnRoot.RegisterCallback<MouseLeaveEvent>(_ => { hudHovered = false; hudPressed = false; });
            hudBtnRoot.RegisterCallback<PointerDownEvent>(evt => { hudPressed = true; evt.StopPropagation(); });
            hudBtnRoot.RegisterCallback<PointerUpEvent>(evt =>
            {
                evt.StopPropagation();
                bool wasPressed = hudPressed;
                hudPressed = false;
                if (wasPressed) OpenSettings();
            });

            // 2. 3D SCULPTED CLAY PAUSE & SETTINGS PANEL (ALL ELEMENTS INSIDE ONE 3D BOARD!)
            BuildPauseSettingsBoard(docRoot);
            BuildDisplayConfirmModal(docRoot);
            BuildExitConfirmModal(docRoot);
        }

        private void BuildPauseSettingsBoard(VisualElement docRoot)
        {
            settingsScrim = new VisualElement { name = "DermagaSettingsScrim" };
            settingsScrim.StretchToParentSize();
            settingsScrim.style.backgroundColor = new Color(0.08f, 0.06f, 0.04f, 0.48f);
            settingsScrim.style.alignItems = Align.Center;
            settingsScrim.style.justifyContent = Justify.Center;
            settingsScrim.style.display = DisplayStyle.None;
            settingsScrim.style.opacity = 0f;
            settingsScrim.RegisterCallback<ClickEvent>(evt => { if (evt.target == settingsScrim) RequestCloseSettings(); });
            docRoot.Add(settingsScrim);

            // Authentic 3D Sculpted Clay Board (PanelSettings) with flexShrink = 0 so FarmingPanelSettings (1280x720)
            // NEVER crushes its height — guarantees ALL trays, divider & 4 bottom buttons stay cleanly INSIDE!
            settingsBoard = new VisualElement { name = "DermagaSettingsBoard" };
            settingsBoard.style.flexShrink = 0f;
            settingsBoard.style.width = 860f;
            settingsBoard.style.height = 818f;
            if (assets.PanelSettings)
            {
                settingsBoard.style.backgroundImage = Background.FromTexture2D(assets.PanelSettings);
                settingsBoard.style.backgroundSize = new BackgroundSize(Length.Percent(100f), Length.Percent(100f));
            }
            settingsScrim.Add(settingsBoard);

            // Inner layout container safely framed inside PanelSettings' sculpted bevels (width = 760px, height = 738px)
            var content = new VisualElement { name = "DermagaSettingsContent" };
            content.StretchToParentSize();
            content.style.paddingLeft = 50f;
            content.style.paddingRight = 50f;
            content.style.paddingTop = 36f;
            content.style.paddingBottom = 44f;
            content.style.flexDirection = FlexDirection.Column;
            settingsBoard.Add(content);

            // 1. Header: "Settings" (left) + tactile 3D Clay [ESC] keycap + "Resume" (right)
            var hdrRow = new VisualElement();
            hdrRow.style.flexShrink = 0f;
            hdrRow.style.height = 46f;
            hdrRow.style.flexDirection = FlexDirection.Row;
            hdrRow.style.alignItems = Align.Center;
            hdrRow.style.justifyContent = Justify.SpaceBetween;
            hdrRow.style.marginBottom = 14f;
            content.Add(hdrRow);

            hdrRow.Add(MakeLabel("Settings", displayFont, 38f, FontStyle.Bold, EspressoText));

            var escGroup = new VisualElement();
            escGroup.style.flexDirection = FlexDirection.Row;
            escGroup.style.alignItems = Align.Center;
            hdrRow.Add(escGroup);

            escKeyBtn = CreateCleanClayButton(
                0, "Btn_PauseEscKey", "ESC", ClayButtonVariant.SmallPebble,
                w: 66f, h: 40f, fontSize: 15.5f,
                onClick: RequestCloseSettings, playConfirm: false);
            escKeyBtn.Root.style.marginRight = 10f;
            escGroup.Add(escKeyBtn.Root);

            var resumeHint = MakeLabel("Resume", bodyFont, 17.5f, FontStyle.Bold, WarmUmberText);
            resumeHint.pickingMode = PickingMode.Position;
            resumeHint.RegisterCallback<MouseEnterEvent>(_ => { resumeHint.style.color = EspressoText; DermagaUiAudio.PlayHover(); });
            resumeHint.RegisterCallback<MouseLeaveEvent>(_ => resumeHint.style.color = WarmUmberText);
            resumeHint.RegisterCallback<PointerDownEvent>(evt => { evt.StopPropagation(); RequestCloseSettings(); });
            escGroup.Add(resumeHint);

            // 2. Graphics 3D Recessed Clay Tray
            var gfxTray = CreateCarvedTray("Graphics", marginBottom: 14f);
            content.Add(gfxTray);
            AddQualityRow(gfxTray);
            gfxTray.Add(CreateSubtleDivider());
            AddResolutionRow(gfxTray);
            gfxTray.Add(CreateSubtleDivider());
            fullscreenToggle = AddToggleRow(gfxTray, "Fullscreen", v =>
            {
                SagaraGameSettings.RequestFullscreen(v, requireConfirmation: true, promptImmediately: false);
                RefreshSettingsVisuals(false);
            });
            gfxTray.Add(CreateSubtleDivider());
            vsyncToggle = AddToggleRow(gfxTray, "VSync", v =>
            {
                SagaraGameSettings.SetVSync(v);
                RefreshSettingsVisuals(false);
            });

            // 3. Audio 3D Recessed Clay Tray
            var audioTray = CreateCarvedTray("Audio", marginBottom: 16f);
            content.Add(audioTray);
            masterSlider = AddSliderRow(audioTray, "Master Volume", v =>
            {
                SagaraGameSettings.SetAudioVolumes(v, SagaraGameSettings.MusicVolume, SagaraGameSettings.SfxVolume);
                UpdateResetDisabled();
            }, null, false);
            musicSlider = AddSliderRow(audioTray, "Music Volume", v =>
            {
                SagaraGameSettings.SetAudioVolumes(SagaraGameSettings.MasterVolume, v, SagaraGameSettings.SfxVolume);
                UpdateResetDisabled();
            }, null, false);
            sfxSlider = AddSliderRow(audioTray, "Sound Effects", v =>
            {
                SagaraGameSettings.SetAudioVolumes(SagaraGameSettings.MasterVolume, SagaraGameSettings.MusicVolume, v);
                UpdateResetDisabled();
            }, () => DermagaUiAudio.PlayClick(), true);

            // 4. Crisp horizontal divider rule separating trays from the 4 bottom 3D buttons (inside PanelSettings!)
            var sep = new VisualElement { pickingMode = PickingMode.Ignore };
            sep.style.flexShrink = 0f;
            sep.style.height = 1.5f;
            sep.style.backgroundColor = FooterRuleCol;
            sep.style.marginBottom = 16f;
            content.Add(sep);

            // 5. Four equal-width proportional 3D Clay buttons seated cleanly INSIDE PanelSettings
            //    (760px inner width = 4 * 180px + 3 * 13.33px even gaps, flush left & right with trays!)
            var footer = new VisualElement { name = "DermagaSettingsFooterRow" };
            footer.style.flexShrink = 0f;
            footer.style.width = Length.Percent(100f);
            footer.style.height = 60f;
            footer.style.flexDirection = FlexDirection.Row;
            footer.style.alignItems = Align.Center;
            footer.style.justifyContent = Justify.SpaceBetween;
            content.Add(footer);

            const float btnW = 180f;
            const float btnH = 60f;

            resetBtn = CreateCleanClayButton(0, "Btn_PauseReset", "Reset", ClayButtonVariant.ModalSecondary, btnW, btnH, 19f,
                onClick: () =>
                {
                    bool pendingDisplay = SagaraGameSettings.ResetToDefault(confirmDisplayIfChanged: true, promptImmediately: false);
                    RefreshSettingsVisuals(false);
                    resetBtn.Label.text = pendingDisplay ? "Reset*" : "Restored ✓";
                    resetFlashTimer = 1.2f;
                },
                onDisabledAudio: DermagaUiAudio.PlayLocked);
            footer.Add(resetBtn.Root);

            mainMenuBtn = CreateCleanClayButton(1, "Btn_PauseMainMenu", "Main Menu", ClayButtonVariant.ModalSecondary, btnW, btnH, 19f,
                onClick: ReturnToMainMenu);
            footer.Add(mainMenuBtn.Root);

            exitBtn = CreateCleanClayButton(2, "Btn_PauseExit", "Exit Game", ClayButtonVariant.ModalCaution, btnW, btnH, 19f,
                onClick: OpenExitConfirm);
            footer.Add(exitBtn.Root);

            resumeBtn = CreateCleanClayButton(3, "Btn_PauseResume", "Resume", ClayButtonVariant.ModalPrimary, btnW, btnH, 20f,
                onClick: RequestCloseSettings, playConfirm: false);
            footer.Add(resumeBtn.Root);
        }

        private SculptedClayButton CreateCleanClayButton(
            int idx, string name, string label, ClayButtonVariant variant, float w, float h, float fontSize,
            Action onClick, bool playConfirm = true, Action onDisabledAudio = null)
        {
            var btn = new SculptedClayButton(idx, name, label, variant, assets, displayFont,
                width: w, height: h, fontSize: fontSize, slideOnHoverPx: 0f, leftAlignLabel: false,
                onClick: onClick,
                onHoverAudio: DermagaUiAudio.PlayHover,
                onPressAudio: null,
                onConfirmAudio: playConfirm ? (Action)DermagaUiAudio.PlayClick : null,
                onDisabledAudio: onDisabledAudio);

            // Hide outer ContactShadow so the crisp 3D clay base lip shines cleanly without a dark halo!
            var sh = btn.Root.Q("ContactShadow");
            if (sh != null) sh.style.display = DisplayStyle.None;

            allButtons.Add(btn);
            return btn;
        }

        private void BuildDisplayConfirmModal(VisualElement docRoot)
        {
            displayConfirmScrim = new VisualElement { name = "DermagaDisplayConfirmScrim" };
            displayConfirmScrim.StretchToParentSize();
            displayConfirmScrim.style.backgroundColor = new Color(0.06f, 0.04f, 0.02f, 0.58f);
            displayConfirmScrim.style.alignItems = Align.Center;
            displayConfirmScrim.style.justifyContent = Justify.Center;
            displayConfirmScrim.style.display = DisplayStyle.None;
            displayConfirmScrim.style.opacity = 0f;
            displayConfirmScrim.RegisterCallback<ClickEvent>(evt => { if (evt.target == displayConfirmScrim) RevertDisplayChanges(); });
            docRoot.Add(displayConfirmScrim);

            displayConfirmBoard = new VisualElement { name = "DermagaDisplayConfirmBoard" };
            displayConfirmBoard.style.flexShrink = 0f;
            displayConfirmBoard.style.width = 604f;
            displayConfirmBoard.style.height = 348f;
            if (assets.PanelCompact)
            {
                displayConfirmBoard.style.backgroundImage = Background.FromTexture2D(assets.PanelCompact);
                displayConfirmBoard.style.backgroundSize = new BackgroundSize(Length.Percent(100f), Length.Percent(100f));
            }
            displayConfirmScrim.Add(displayConfirmBoard);

            var content = new VisualElement();
            content.StretchToParentSize();
            content.style.paddingLeft = 48f;
            content.style.paddingRight = 48f;
            content.style.paddingTop = 42f;
            content.style.paddingBottom = 44f;
            content.style.alignItems = Align.Center;
            content.style.justifyContent = Justify.SpaceBetween;
            displayConfirmBoard.Add(content);

            var tb = new VisualElement { pickingMode = PickingMode.Ignore };
            tb.style.alignItems = Align.Center;
            tb.style.width = Length.Percent(100f);
            content.Add(tb);

            var title = MakeLabel("Keep these display settings?", displayFont, 30f, FontStyle.Bold, EspressoText);
            title.style.unityTextAlign = TextAnchor.MiddleCenter;
            title.style.marginBottom = 10f;
            tb.Add(title);

            displaySummaryLabel = MakeLabel("1920 × 1080   ·   Fullscreen", bodyFont, 19f, FontStyle.Bold, TerracottaAccent);
            displaySummaryLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            displaySummaryLabel.style.marginBottom = 8f;
            tb.Add(displaySummaryLabel);

            displayCountdownLabel = MakeLabel("Reverting automatically in 15 seconds...", bodyFont, 17f, FontStyle.Normal, WarmUmberText);
            displayCountdownLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            tb.Add(displayCountdownLabel);

            var row = new VisualElement();
            row.style.width = Length.Percent(100f);
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.SpaceBetween;
            content.Add(row);

            displayKeepBtn = CreateCleanClayButton(0, "Btn_DermagaDisplayKeep", "Keep Changes", ClayButtonVariant.ModalPrimary, 246f, 60f, 20f, ConfirmDisplayChanges);
            row.Add(displayKeepBtn.Root);

            displayRevertBtn = CreateCleanClayButton(1, "Btn_DermagaDisplayRevert", "Revert", ClayButtonVariant.ModalSecondary, 230f, 60f, 20f, RevertDisplayChanges, playConfirm: false);
            row.Add(displayRevertBtn.Root);
        }

        private void BuildExitConfirmModal(VisualElement docRoot)
        {
            exitScrim = new VisualElement { name = "DermagaExitScrim" };
            exitScrim.StretchToParentSize();
            exitScrim.style.backgroundColor = new Color(0.06f, 0.04f, 0.02f, 0.58f);
            exitScrim.style.alignItems = Align.Center;
            exitScrim.style.justifyContent = Justify.Center;
            exitScrim.style.display = DisplayStyle.None;
            exitScrim.style.opacity = 0f;
            exitScrim.RegisterCallback<ClickEvent>(evt => { if (evt.target == exitScrim) CloseExitConfirm(); });
            docRoot.Add(exitScrim);

            exitBoard = new VisualElement { name = "DermagaExitBoard" };
            exitBoard.style.flexShrink = 0f;
            exitBoard.style.width = 560f;
            exitBoard.style.height = 312f;
            if (assets.PanelCompact)
            {
                exitBoard.style.backgroundImage = Background.FromTexture2D(assets.PanelCompact);
                exitBoard.style.backgroundSize = new BackgroundSize(Length.Percent(100f), Length.Percent(100f));
            }
            exitScrim.Add(exitBoard);

            var content = new VisualElement();
            content.StretchToParentSize();
            content.style.paddingLeft = 48f;
            content.style.paddingRight = 48f;
            content.style.paddingTop = 44f;
            content.style.paddingBottom = 44f;
            content.style.alignItems = Align.Center;
            content.style.justifyContent = Justify.SpaceBetween;
            exitBoard.Add(content);

            var tb = new VisualElement { pickingMode = PickingMode.Ignore };
            tb.style.alignItems = Align.Center;
            tb.style.width = Length.Percent(100f);
            content.Add(tb);

            var hdr = MakeLabel("Exit Game", displayFont, 33f, FontStyle.Bold, EspressoText);
            hdr.style.marginBottom = 12f;
            tb.Add(hdr);

            var msg = MakeLabel("Are you sure you want to return to desktop?", bodyFont, 18.5f, FontStyle.Normal, WarmUmberText);
            msg.style.unityTextAlign = TextAnchor.MiddleCenter;
            msg.style.whiteSpace = WhiteSpace.Normal;
            tb.Add(msg);

            var row = new VisualElement();
            row.style.width = Length.Percent(100f);
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.SpaceBetween;
            content.Add(row);

            exitCancelBtn = CreateCleanClayButton(0, "Btn_DermagaExitCancel", "Cancel", ClayButtonVariant.ModalPrimary, 220f, 60f, 20f, CloseExitConfirm, playConfirm: false);
            row.Add(exitCancelBtn.Root);

            exitConfirmBtn = CreateCleanClayButton(1, "Btn_DermagaExitConfirm", "Exit Game", ClayButtonVariant.ModalCaution, 220f, 60f, 20f, QuitApplication);
            row.Add(exitConfirmBtn.Root);
        }

    }
}
