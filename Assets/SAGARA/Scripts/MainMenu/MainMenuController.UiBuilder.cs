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
        // MAIN MENU UI CONSTRUCTION — REFINED BISQUE-CLAY CRAFT
        // =====================================================================

        private void BuildSculptedClayMenuUi()
        {
            if (!uiDocument || uiDocument.rootVisualElement == null) return;
            var docRoot = uiDocument.rootVisualElement;
            docRoot.Clear();
            docRoot.StretchToParentSize();

            mainButtons.Clear();
            allButtons.Clear();
            clayToggles.Clear();
            claySliders.Clear();
            entranceNodes.Clear();

            root = new VisualElement { name = "SagaraTitleRoot" };
            root.StretchToParentSize();
            root.style.overflow = Overflow.Hidden;
            root.style.backgroundColor = new Color(0.10f, 0.14f, 0.16f, 1f);
            docRoot.Add(root);

            // 1. Live overscanned ghost-free 60 FPS 3-spot coastal background video
            videoBackdrop = new VisualElement { name = "VideoBackdrop", pickingMode = PickingMode.Ignore };
            videoBackdrop.style.position = Position.Absolute;
            videoBackdrop.style.left = Length.Percent(-3.0f);
            videoBackdrop.style.right = Length.Percent(-3.0f);
            videoBackdrop.style.top = Length.Percent(-3.0f);
            videoBackdrop.style.bottom = Length.Percent(-3.0f);
            if (videoRenderTexture)
            {
                videoBackdrop.style.backgroundImage = Background.FromRenderTexture(videoRenderTexture);
                videoBackdrop.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
                videoBackdrop.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
                videoBackdrop.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
            }
            root.Add(videoBackdrop);

            // 1b. Subtle warm spot-transition veil for the live 3D island tour (hidden during normal shots)
            liveSpotVeil = new VisualElement { name = "Live3DSpotVeil", pickingMode = PickingMode.Ignore };
            liveSpotVeil.StretchToParentSize();
            liveSpotVeil.style.backgroundColor = new Color(0.10f, 0.08f, 0.06f, 1f);
            liveSpotVeil.style.opacity = 0f;
            liveSpotVeil.style.display = DisplayStyle.None;
            root.Add(liveSpotVeil);

            // 2. Subtle warm left atmospheric wash (keeps right ~58% sunlit world completely crisp & unaltered!)
            var leftWash = new VisualElement { name = "WarmLeftStageWash", pickingMode = PickingMode.Ignore };
            leftWash.StretchToParentSize();
            if (assets.LeftStageScrim)
            {
                leftWash.style.backgroundImage = Background.FromTexture2D(assets.LeftStageScrim);
                leftWash.style.backgroundSize = new BackgroundSize(Length.Percent(100f), Length.Percent(100f));
            }
            root.Add(leftWash);

            // 3. Soft sunlit island motes
            BuildFloatingMotes();

            // 4. Left-Aligned Main Title Stage
            leftStageGroup = new VisualElement { name = "LeftAlignedMainStage", pickingMode = PickingMode.Ignore };
            leftStageGroup.StretchToParentSize();
            root.Add(leftStageGroup);

            // Preserved Enlarged 3D SAGARA Logo (extra breathing room above the button stack!)
            logoWrapper = new VisualElement { name = "SagaraLogoWrapper", pickingMode = PickingMode.Ignore };
            logoWrapper.style.position = Position.Absolute;
            logoWrapper.style.left = 64f;
            logoWrapper.style.top = 30f;
            logoWrapper.style.width = 690f;
            logoWrapper.style.height = 332f;
            logoWrapper.style.alignItems = Align.FlexStart;
            logoWrapper.style.justifyContent = Justify.Center;
            leftStageGroup.Add(logoWrapper);

            if (logoTexture)
            {
                var logoImg = new UnityEngine.UIElements.Image
                {
                    image = logoTexture,
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                logoImg.style.width = 690f;
                logoImg.style.height = 332f;
                logoWrapper.Add(logoImg);
            }
            RegisterEntrance(logoWrapper, delay: 0.03f, offsetX: -18f, offsetY: 8f, startScale: 0.95f, stiffness: 260f, damping: 25f);

            // Refined Sculpted Clay Navigation Stack (+17% presence: 518x86 unified plaques, generous gap below logo!)
            navColumn = new VisualElement { name = "SculptedMenuStack", pickingMode = PickingMode.Ignore };
            navColumn.style.position = Position.Absolute;
            navColumn.style.left = 88f;
            navColumn.style.top = 446f;
            navColumn.style.width = 556f;
            navColumn.style.overflow = Overflow.Visible;
            leftStageGroup.Add(navColumn);

            AddMainClayButton(0, "Btn_StartAdventure", "Start Adventure", ClayButtonVariant.MainMenuPrimary,
                fontSize: 30f, onClick: StartPlayTransition, playConfirmSound: false);

            AddMainClayButton(1, "Btn_Settings", "Settings", ClayButtonVariant.MainMenuStandard,
                fontSize: 28f, onClick: OpenSettingsBoard, playConfirmSound: false);

            AddMainClayButton(2, "Btn_Credits", "Credits", ClayButtonVariant.MainMenuStandard,
                fontSize: 28f, onClick: OpenCreditsBoard, playConfirmSound: false);

            AddMainClayButton(3, "Btn_ExitGame", "Exit Game", ClayButtonVariant.MainMenuStandard,
                fontSize: 28f, onClick: OpenExitBoard, playConfirmSound: false);

            // Integrated 3D Matte-Clay Frangipani Companion — tucked naturally onto selected plaque's upper-left shoulder
            perchedFrangipani = new VisualElement { name = "PerchedFrangipaniCompanion", pickingMode = PickingMode.Ignore };
            perchedFrangipani.style.position = Position.Absolute;
            perchedFrangipani.style.left = -18f;
            perchedFrangipani.style.top = -18f;
            perchedFrangipani.style.width = 64f;
            perchedFrangipani.style.height = 64f;
            if (assets.Frangipani)
            {
                perchedFrangipani.style.backgroundImage = Background.FromTexture2D(assets.Frangipani);
                perchedFrangipani.style.backgroundSize = new BackgroundSize(Length.Percent(100f), Length.Percent(100f));
            }
            navColumn.Add(perchedFrangipani);
            RegisterEntrance(perchedFrangipani, delay: 0.20f, offsetX: -10f, offsetY: -6f, startScale: 0.65f, stiffness: 320f, damping: 24f);

            // Clean quiet bottom safe-area bar
            bottomQuietBar = new VisualElement { name = "BottomQuietBar", pickingMode = PickingMode.Ignore };
            bottomQuietBar.style.position = Position.Absolute;
            bottomQuietBar.style.left = 88f;
            bottomQuietBar.style.right = 52f;
            bottomQuietBar.style.bottom = 30f;
            bottomQuietBar.style.height = 24f;
            bottomQuietBar.style.flexDirection = FlexDirection.Row;
            bottomQuietBar.style.alignItems = Align.Center;
            bottomQuietBar.style.justifyContent = Justify.SpaceBetween;
            leftStageGroup.Add(bottomQuietBar);

            var navHint = new Label("↑↓  Navigate   ·   Enter  Select") { pickingMode = PickingMode.Ignore };
            ApplyFont(navHint, bodyFontAsset);
            navHint.style.fontSize = 14f;
            navHint.style.letterSpacing = 0.5f;
            navHint.style.color = new Color(1.00f, 0.988f, 0.955f, 0.84f);
            navHint.style.textShadow = QuietFooterShadow;
            bottomQuietBar.Add(navHint);

            var verLabel = new Label(versionLabel) { name = "VersionLabel", pickingMode = PickingMode.Ignore };
            ApplyFont(verLabel, bodyFontAsset);
            verLabel.style.fontSize = 14f;
            verLabel.style.letterSpacing = 0.6f;
            verLabel.style.color = new Color(1.00f, 0.988f, 0.955f, 0.74f);
            verLabel.style.textShadow = QuietFooterShadow;
            bottomQuietBar.Add(verLabel);

            RegisterEntrance(bottomQuietBar, delay: 0.32f, offsetX: 0f, offsetY: 8f, startScale: 1f, stiffness: 260f, damping: 27f);

            // 5. Refined Sculpted Clay Boards: Settings, Storybook Credits, Centered Exit & Display Confirmation
            BuildSculptedSettingsBoard();
            BuildStorybookCreditsBoard();
            BuildCenteredExitModal();
            BuildCenteredDisplayConfirmModal();

            // 6. Smooth intro veil
            fadeVeil = new VisualElement { name = "FadeVeil", pickingMode = PickingMode.Ignore };
            fadeVeil.StretchToParentSize();
            fadeVeil.style.backgroundColor = new Color(0.06f, 0.12f, 0.14f, 1f);
            fadeVeil.style.opacity = 1f;
            root.Add(fadeVeil);
        }

        private void AddMainClayButton(
            int index,
            string name,
            string label,
            ClayButtonVariant variant,
            float fontSize,
            Action onClick,
            bool playConfirmSound)
        {
            var btn = new SculptedClayButton(
                index,
                name,
                label,
                variant,
                assets,
                displayFontAsset,
                width: 518f,
                height: 86f,
                fontSize: fontSize,
                slideOnHoverPx: 10f,
                leftAlignLabel: true,
                onClick: onClick,
                onHoverAudio: () => { if (menuAudio) menuAudio.PlayHover(index); },
                onPressAudio: () => { if (menuAudio) menuAudio.PlayPressDown(); },
                onConfirmAudio: playConfirmSound ? () => { if (menuAudio) menuAudio.PlayClick(); } : (Action)null,
                onDisabledAudio: () => { if (menuAudio) menuAudio.PlayDisabled(); });

            btn.Root.style.marginBottom = index < 3 ? 18f : 0f;
            btn.OnMouseHoverEnter += b => SetMainFocus(b.Index, playAudio: false, snapFlower: false);
            btn.OnActivated += _ =>
            {
                flowerScaleSpring.Impulse(2.2f);
                flowerRotSpring.Target = 12f;
            };

            navColumn.Add(btn.Root);
            mainButtons.Add(btn);
            allButtons.Add(btn);

            RegisterEntrance(btn.Root, delay: 0.10f + index * 0.055f, offsetX: -24f, offsetY: 0f, startScale: 0.96f, stiffness: 300f, damping: 26f);
        }

        private void RegisterEntrance(VisualElement el, float delay, float offsetX, float offsetY, float startScale, float stiffness, float damping)
        {
            el.style.opacity = 0f;
            entranceNodes.Add(new EntranceNode
            {
                el = el,
                delay = delay,
                startOffsetX = offsetX,
                startOffsetY = offsetY,
                startScale = startScale,
                spring = new UiSpring(0f, stiffness, damping)
            });
        }

        // =====================================================================
        // REFINED SETTINGS CLAY BOARD (Larger Typography, Cleaner Frame, Tactile Controls)
        // =====================================================================

        private void BuildSculptedSettingsBoard()
        {
            settingsBoard = CreateLeftClayBoardShell(
                "SettingsScrim", "SettingsClayBoard",
                assets.PanelSettings,
                left: 64f, top: 94f, width: 848f, height: 892f,
                CloseSettingsBoard);

            var content = new VisualElement();
            content.StretchToParentSize();
            content.style.paddingLeft = 52f;
            content.style.paddingRight = 52f;
            content.style.paddingTop = 38f;
            content.style.paddingBottom = 46f;
            settingsBoard.board.Add(content);

            // Crisp, clean Settings header
            var header = new Label("Settings") { pickingMode = PickingMode.Ignore };
            ApplyFont(header, displayFontAsset);
            header.style.fontSize = 40f;
            header.style.unityFontStyleAndWeight = FontStyle.Bold;
            header.style.color = EspressoText;
            header.style.marginBottom = 18f;
            content.Add(header);
            settingsBoard.staggeredRows.Add(header);

            // ── GRAPHICS (Soft Recessed Sand-Clay Tray) ──
            var graphicsTray = CreateCarvedSectionTray("Graphics", marginBottom: 18f, settingsBoard);
            content.Add(graphicsTray);

            AddQualitySegmentedRow(graphicsTray);
            graphicsTray.Add(CreateSubtleDivider());
            AddResolutionRow(graphicsTray);
            graphicsTray.Add(CreateSubtleDivider());
            fullscreenToggle = AddClayToggleRow(graphicsTray, "Fullscreen", v =>
            {
                SagaraGameSettings.RequestFullscreen(v, requireConfirmation: true, promptImmediately: false);
                RefreshSettingsVisuals(false);
            });
            graphicsTray.Add(CreateSubtleDivider());
            vsyncToggle = AddClayToggleRow(graphicsTray, "VSync", v =>
            {
                SagaraGameSettings.SetVSync(v);
                RefreshSettingsVisuals(false);
            });

            // ── AUDIO (Soft Recessed Sand-Clay Tray) ──
            var audioTray = CreateCarvedSectionTray("Audio", marginBottom: 24f, settingsBoard);
            content.Add(audioTray);

            masterSlider = AddClaySliderRow(audioTray, "Master Volume", v =>
            {
                SagaraGameSettings.SetAudioVolumes(v, SagaraGameSettings.MusicVolume, SagaraGameSettings.SfxVolume);
                UpdateResetDisabledState();
            }, null, isLast: false);

            musicSlider = AddClaySliderRow(audioTray, "Music Volume", v =>
            {
                SagaraGameSettings.SetAudioVolumes(SagaraGameSettings.MasterVolume, v, SagaraGameSettings.SfxVolume);
                UpdateResetDisabledState();
            }, null, isLast: false);

            sfxSlider = AddClaySliderRow(audioTray, "Sound Effects", v =>
            {
                SagaraGameSettings.SetAudioVolumes(SagaraGameSettings.MasterVolume, SagaraGameSettings.MusicVolume, v);
                UpdateResetDisabledState();
            }, () => { if (menuAudio) menuAudio.PlayClick(); }, isLast: true);

            // ── BOTTOM ACTION ROW (Physical 3D Two-Part Clay Actions) ──
            var footer = new VisualElement();
            footer.style.flexDirection = FlexDirection.Row;
            footer.style.alignItems = Align.Center;
            footer.style.justifyContent = Justify.SpaceBetween;
            content.Add(footer);
            settingsBoard.staggeredRows.Add(footer);

            resetDefaultsBtn = new SculptedClayButton(
                0, "Btn_ResetToDefault", "Reset to Default", ClayButtonVariant.ModalSecondary,
                assets, displayFontAsset, width: 292f, height: 68f, fontSize: 21f,
                slideOnHoverPx: 0f, leftAlignLabel: false,
                onClick: () =>
                {
                    bool pendingDisplay = SagaraGameSettings.ResetToDefault(confirmDisplayIfChanged: true, promptImmediately: false);
                    RefreshSettingsVisuals(false);
                    resetDefaultsBtn.Label.text = pendingDisplay ? "Defaults Applied (Unsaved)" : "Defaults Restored ✓";
                    resetFlashTimer = 1.25f;
                },
                onHoverAudio: () => { if (menuAudio) menuAudio.PlayHover(1); },
                onPressAudio: () => { if (menuAudio) menuAudio.PlayPressDown(); },
                onConfirmAudio: () => { if (menuAudio) menuAudio.PlayClick(); },
                onDisabledAudio: () => { if (menuAudio) menuAudio.PlayDisabled(); });
            allButtons.Add(resetDefaultsBtn);
            footer.Add(resetDefaultsBtn.Root);

            settingsBackBtn = new SculptedClayButton(
                1, "Btn_SettingsBack", "Back", ClayButtonVariant.ModalPrimary,
                assets, displayFontAsset, width: 256f, height: 68f, fontSize: 22f,
                slideOnHoverPx: 0f, leftAlignLabel: false,
                onClick: CloseSettingsBoard,
                onHoverAudio: () => { if (menuAudio) menuAudio.PlayHover(2); },
                onPressAudio: () => { if (menuAudio) menuAudio.PlayPressDown(); },
                onConfirmAudio: null);
            allButtons.Add(settingsBackBtn);
            footer.Add(settingsBackBtn.Root);
        }

        // =====================================================================
        // STORYBOOK CREDITS BOARD (Centered Appreciation, Real Verified Credits Only)
        // =====================================================================

        private void BuildStorybookCreditsBoard()
        {
            creditsBoard = CreateLeftClayBoardShell(
                "CreditsScrim", "CreditsClayBoard",
                assets.PanelCredits,
                left: 72f, top: 118f, width: 700f, height: 844f,
                CloseCreditsBoard);

            // Clean, subtle warm atmospheric scrim — zero excessive white haze so the island stays vibrant!
            creditsBoard.scrim.style.backgroundColor = new Color(0.08f, 0.06f, 0.04f, 0.20f);

            var content = new VisualElement();
            content.StretchToParentSize();
            content.style.paddingLeft = 52f;
            content.style.paddingRight = 52f;
            content.style.paddingTop = 38f;
            content.style.paddingBottom = 40f;
            content.style.alignItems = Align.Center;
            content.style.justifyContent = Justify.SpaceBetween;
            creditsBoard.board.Add(content);

            // 1. Gracious Centered Storybook Title Block
            var titleBlock = new VisualElement { pickingMode = PickingMode.Ignore };
            titleBlock.style.alignItems = Align.Center;
            titleBlock.style.width = Length.Percent(100f);
            content.Add(titleBlock);
            creditsBoard.staggeredRows.Add(titleBlock);

            var eyebrow = new Label("CREDITS") { pickingMode = PickingMode.Ignore };
            ApplyFont(eyebrow, bodyFontAsset);
            eyebrow.style.fontSize = 13.5f;
            eyebrow.style.unityFontStyleAndWeight = FontStyle.Bold;
            eyebrow.style.letterSpacing = 2.6f;
            eyebrow.style.color = TerracottaAccent;
            eyebrow.style.marginBottom = 4f;
            titleBlock.Add(eyebrow);

            var gameTitle = new Label("SAGARA") { pickingMode = PickingMode.Ignore };
            ApplyFont(gameTitle, displayFontAsset);
            gameTitle.style.fontSize = 38f;
            gameTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            gameTitle.style.letterSpacing = 1.6f;
            gameTitle.style.color = EspressoText;
            titleBlock.Add(gameTitle);

            var subTitle = new Label("Stories of the Island") { pickingMode = PickingMode.Ignore };
            ApplyFont(subTitle, displayFontAsset);
            subTitle.style.fontSize = 18.5f;
            subTitle.style.color = WarmUmberText;
            subTitle.style.marginTop = 2f;
            subTitle.style.marginBottom = 14f;
            titleBlock.Add(subTitle);

            // Delicate centered warm flourish divider
            var flourish = new VisualElement { pickingMode = PickingMode.Ignore };
            flourish.style.flexDirection = FlexDirection.Row;
            flourish.style.alignItems = Align.Center;
            flourish.style.justifyContent = Justify.Center;
            flourish.style.width = 240f;
            var lineL = new VisualElement { pickingMode = PickingMode.Ignore };
            lineL.style.flexGrow = 1;
            lineL.style.height = 1.5f;
            lineL.style.backgroundColor = SoftWarmDivider;
            var dot = new VisualElement { pickingMode = PickingMode.Ignore };
            dot.style.width = 6f;
            dot.style.height = 6f;
            dot.style.marginLeft = 12f;
            dot.style.marginRight = 12f;
            dot.style.borderTopLeftRadius = 3f;
            dot.style.borderTopRightRadius = 3f;
            dot.style.borderBottomLeftRadius = 3f;
            dot.style.borderBottomRightRadius = 3f;
            dot.style.backgroundColor = TerracottaAccent;
            var lineR = new VisualElement { pickingMode = PickingMode.Ignore };
            lineR.style.flexGrow = 1;
            lineR.style.height = 1.5f;
            lineR.style.backgroundColor = SoftWarmDivider;
            flourish.Add(lineL);
            flourish.Add(dot);
            flourish.Add(lineR);
            titleBlock.Add(flourish);

            // 2. Scrollable Centered Recessed Storybook Parchment Tribute (Verified Credits & Attributions Only!)
            var tributeTray = new VisualElement();
            tributeTray.style.width = Length.Percent(100f);
            tributeTray.style.height = 516f;
            tributeTray.style.paddingTop = 18f;
            tributeTray.style.paddingBottom = 18f;
            tributeTray.style.paddingLeft = 24f;
            tributeTray.style.paddingRight = 24f;
            tributeTray.style.marginTop = 14f;
            tributeTray.style.marginBottom = 18f;
            if (assets.RecessTray)
            {
                tributeTray.style.backgroundImage = Background.FromTexture2D(assets.RecessTray);
                tributeTray.style.backgroundSize = new BackgroundSize(Length.Percent(100f), Length.Percent(100f));
            }
            content.Add(tributeTray);
            creditsBoard.staggeredRows.Add(tributeTray);

            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "CreditsScrollView" };
            scroll.style.width = Length.Percent(100f);
            scroll.style.height = Length.Percent(100f);
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            scroll.mouseWheelScrollSize = 28f;
            scroll.contentContainer.style.alignItems = Align.Center;
            scroll.contentContainer.style.paddingTop = 6f;
            scroll.contentContainer.style.paddingBottom = 8f;
            scroll.contentContainer.style.paddingLeft = 8f;
            scroll.contentContainer.style.paddingRight = 8f;
            tributeTray.Add(scroll);

            // Group A: Official SAGARA Development Team (equal importance, vertical stack, no invented roles!)
            AddCenteredCreditSection(
                scroll.contentContainer,
                "DEVELOPMENT TEAM",
                new[]
                {
                    "Fathan Nabil Rahman",
                    "Daffa Azmi Ikhtiar Fadhil",
                    "Nayla Dzilkamala"
                },
                isPrimaryTeam: true,
                marginBottom: 18f);

            scroll.contentContainer.Add(CreateCenteredMiniRule());

            // Group B: Verified Third-Party 3D Art & Typography Attributions
            AddCenteredCreditSection(
                scroll.contentContainer,
                "3D ART & TYPOGRAPHY",
                new[]
                {
                    "Muyaya Concept  —  Fishing Boat (CC BY 4.0)",
                    "Dayvable  —  Seagull Model (CC BY 4.0)",
                    "Quaternius  ·  Kenney  ·  Poly Haven  (CC0 1.0)",
                    "CDmir & TinyWorlds  —  Rabbit Model (CC0 1.0)",
                    "Fredoka & Nunito Fonts  (SIL OFL 1.1)"
                },
                isPrimaryTeam: false,
                marginBottom: 18f);

            scroll.contentContainer.Add(CreateCenteredMiniRule());

            // Group C: Verified Music & Audio Credits
            AddCenteredCreditSection(
                scroll.contentContainer,
                "MUSIC & AUDIO",
                new[]
                {
                    "Original Soundtrack & Sound Design  —  SAGARA",
                    "MuseScore General SoundFont  (MIT License)",
                    "Frank Wen  ·  Michael Cowgill  ·  S. Christian Collins"
                },
                isPrimaryTeam: false,
                marginBottom: 2f);

            // 3. Clean Centered Back Plaque
            var footer = new VisualElement();
            footer.style.alignItems = Align.Center;
            footer.style.width = Length.Percent(100f);
            content.Add(footer);
            creditsBoard.staggeredRows.Add(footer);

            creditsBackBtn = new SculptedClayButton(
                0, "Btn_CreditsBack", "Back", ClayButtonVariant.ModalPrimary,
                assets, displayFontAsset, width: 240f, height: 66f, fontSize: 21f,
                slideOnHoverPx: 0f, leftAlignLabel: false,
                onClick: CloseCreditsBoard,
                onHoverAudio: () => { if (menuAudio) menuAudio.PlayHover(2); },
                onPressAudio: () => { if (menuAudio) menuAudio.PlayPressDown(); },
                onConfirmAudio: null);
            allButtons.Add(creditsBackBtn);
            footer.Add(creditsBackBtn.Root);
        }

        private void AddCenteredCreditSection(
            VisualElement parent,
            string heading,
            string[] lines,
            bool isPrimaryTeam,
            float marginBottom)
        {
            var group = new VisualElement { pickingMode = PickingMode.Ignore };
            group.style.alignItems = Align.Center;
            group.style.width = Length.Percent(100f);
            group.style.marginBottom = marginBottom;
            parent.Add(group);

            var h = new Label(heading) { pickingMode = PickingMode.Ignore };
            ApplyFont(h, displayFontAsset);
            h.style.fontSize = 14f;
            h.style.unityFontStyleAndWeight = FontStyle.Bold;
            h.style.letterSpacing = 1.6f;
            h.style.color = TerracottaAccent;
            h.style.marginBottom = isPrimaryTeam ? 10f : 8f;
            h.style.unityTextAlign = TextAnchor.MiddleCenter;
            group.Add(h);

            for (int i = 0; i < lines.Length; i++)
            {
                var l = new Label(lines[i]) { pickingMode = PickingMode.Ignore };
                ApplyFont(l, bodyFontAsset);
                l.style.fontSize = isPrimaryTeam ? 20.5f : 15.5f;
                l.style.unityFontStyleAndWeight = isPrimaryTeam ? FontStyle.Bold : FontStyle.Normal;
                l.style.color = isPrimaryTeam ? EspressoText : WarmUmberText;
                l.style.unityTextAlign = TextAnchor.MiddleCenter;
                l.style.marginBottom = i < lines.Length - 1 ? (isPrimaryTeam ? 7f : 4.5f) : 0f;
                group.Add(l);
            }
        }

        private static VisualElement CreateCenteredMiniRule()
        {
            var rule = new VisualElement { pickingMode = PickingMode.Ignore };
            rule.style.width = 160f;
            rule.style.height = 1f;
            rule.style.backgroundColor = SoftWarmDivider;
            rule.style.marginBottom = 16f;
            return rule;
        }

        // =====================================================================
        // CENTERED EXIT GAME CONFIRMATION MODAL (Safe Cancel Focus + Esc Cancel)
        // =====================================================================

        private void BuildCenteredExitModal()
        {
            exitBoard = CreateCenteredClayModalShell(
                "ExitScrim", "ExitClayBoard",
                assets.PanelCompact,
                width: 560f, height: 312f,
                CloseExitBoard);

            var content = new VisualElement();
            content.StretchToParentSize();
            content.style.paddingLeft = 48f;
            content.style.paddingRight = 48f;
            content.style.paddingTop = 44f;
            content.style.paddingBottom = 46f;
            content.style.alignItems = Align.Center;
            content.style.justifyContent = Justify.SpaceBetween;
            exitBoard.board.Add(content);

            var textBlock = new VisualElement { pickingMode = PickingMode.Ignore };
            textBlock.style.alignItems = Align.Center;
            textBlock.style.width = Length.Percent(100f);
            content.Add(textBlock);
            exitBoard.staggeredRows.Add(textBlock);

            var header = new Label("Exit Game") { pickingMode = PickingMode.Ignore };
            ApplyFont(header, displayFontAsset);
            header.style.fontSize = 34f;
            header.style.unityFontStyleAndWeight = FontStyle.Bold;
            header.style.color = EspressoText;
            header.style.unityTextAlign = TextAnchor.MiddleCenter;
            header.style.marginBottom = 12f;
            textBlock.Add(header);

            var msg = new Label("Are you sure you want to return to desktop?") { pickingMode = PickingMode.Ignore };
            ApplyFont(msg, bodyFontAsset);
            msg.style.fontSize = 19f;
            msg.style.whiteSpace = WhiteSpace.Normal;
            msg.style.unityTextAlign = TextAnchor.MiddleCenter;
            msg.style.color = WarmUmberText;
            textBlock.Add(msg);

            var btnRow = new VisualElement();
            btnRow.style.width = Length.Percent(100f);
            btnRow.style.flexDirection = FlexDirection.Row;
            btnRow.style.justifyContent = Justify.SpaceBetween;
            btnRow.style.alignItems = Align.Center;
            content.Add(btnRow);
            exitBoard.staggeredRows.Add(btnRow);

            // Cancel: Safe initial focus & clear warm terracotta primary emphasis
            exitCancelBtn = new SculptedClayButton(
                0, "Btn_ExitCancel", "Cancel", ClayButtonVariant.ModalPrimary,
                assets, displayFontAsset, width: 222f, height: 66f, fontSize: 21f,
                slideOnHoverPx: 0f, leftAlignLabel: false,
                onClick: CloseExitBoard,
                onHoverAudio: () => { if (menuAudio) menuAudio.PlayHover(1); },
                onPressAudio: () => { if (menuAudio) menuAudio.PlayPressDown(); },
                onConfirmAudio: null);
            exitCancelBtn.OnMouseHoverEnter += _ => { exitFocusIndex = 0; SyncExitFocus(false); };
            allButtons.Add(exitCancelBtn);
            btnRow.Add(exitCancelBtn.Root);

            // Exit Game: Restrained ivory idle -> warm deep chestnut-sienna active (clear hierarchy, no aggressive red)
            exitConfirmBtn = new SculptedClayButton(
                1, "Btn_ExitConfirm", "Exit Game", ClayButtonVariant.ModalCaution,
                assets, displayFontAsset, width: 222f, height: 66f, fontSize: 21f,
                slideOnHoverPx: 0f, leftAlignLabel: false,
                onClick: QuitGame,
                onHoverAudio: () => { if (menuAudio) menuAudio.PlayHover(3); },
                onPressAudio: () => { if (menuAudio) menuAudio.PlayPressDown(); },
                onConfirmAudio: () => { if (menuAudio) menuAudio.PlayClick(); });
            exitConfirmBtn.OnMouseHoverEnter += _ => { exitFocusIndex = 1; SyncExitFocus(false); };
            allButtons.Add(exitConfirmBtn);
            btnRow.Add(exitConfirmBtn.Root);
        }

        // =====================================================================
        // CENTERED DISPLAY CHANGE CONFIRMATION MODAL (15s Countdown & Auto-Rollback)
        // =====================================================================

        private void BuildCenteredDisplayConfirmModal()
        {
            displayConfirmBoard = CreateCenteredClayModalShell(
                "DisplayConfirmScrim", "DisplayConfirmClayBoard",
                assets.PanelCompact,
                width: 604f, height: 348f,
                RevertDisplayChanges);

            // Slightly deeper cozy dusk backdrop to clearly separate the confirmation dialog over Settings
            displayConfirmBoard.scrim.style.backgroundColor = new Color(0.07f, 0.05f, 0.03f, 0.56f);

            var content = new VisualElement();
            content.StretchToParentSize();
            content.style.paddingLeft = 48f;
            content.style.paddingRight = 48f;
            content.style.paddingTop = 42f;
            content.style.paddingBottom = 44f;
            content.style.alignItems = Align.Center;
            content.style.justifyContent = Justify.SpaceBetween;
            displayConfirmBoard.board.Add(content);

            var textBlock = new VisualElement { pickingMode = PickingMode.Ignore };
            textBlock.style.alignItems = Align.Center;
            textBlock.style.width = Length.Percent(100f);
            content.Add(textBlock);
            displayConfirmBoard.staggeredRows.Add(textBlock);

            var header = new Label("Keep these display settings?") { pickingMode = PickingMode.Ignore };
            ApplyFont(header, displayFontAsset);
            header.style.fontSize = 31f;
            header.style.unityFontStyleAndWeight = FontStyle.Bold;
            header.style.color = EspressoText;
            header.style.unityTextAlign = TextAnchor.MiddleCenter;
            header.style.marginBottom = 10f;
            textBlock.Add(header);

            displaySummaryLabel = new Label("1920 × 1080   ·   Fullscreen") { name = "DisplaySummaryLabel", pickingMode = PickingMode.Ignore };
            ApplyFont(displaySummaryLabel, bodyFontAsset);
            displaySummaryLabel.style.fontSize = 19.5f;
            displaySummaryLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            displaySummaryLabel.style.color = TerracottaAccent;
            displaySummaryLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            displaySummaryLabel.style.marginBottom = 8f;
            textBlock.Add(displaySummaryLabel);

            displayCountdownLabel = new Label("Reverting automatically in 15 seconds...") { name = "DisplayCountdownLabel", pickingMode = PickingMode.Ignore };
            ApplyFont(displayCountdownLabel, bodyFontAsset);
            displayCountdownLabel.style.fontSize = 17.5f;
            displayCountdownLabel.style.color = WarmUmberText;
            displayCountdownLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            textBlock.Add(displayCountdownLabel);

            var btnRow = new VisualElement();
            btnRow.style.width = Length.Percent(100f);
            btnRow.style.flexDirection = FlexDirection.Row;
            btnRow.style.justifyContent = Justify.SpaceBetween;
            btnRow.style.alignItems = Align.Center;
            content.Add(btnRow);
            displayConfirmBoard.staggeredRows.Add(btnRow);

            displayKeepBtn = new SculptedClayButton(
                0, "Btn_DisplayKeep", "Keep Changes", ClayButtonVariant.ModalPrimary,
                assets, displayFontAsset, width: 248f, height: 66f, fontSize: 21f,
                slideOnHoverPx: 0f, leftAlignLabel: false,
                onClick: ConfirmDisplayChanges,
                onHoverAudio: () => { if (menuAudio) menuAudio.PlayHover(1); },
                onPressAudio: () => { if (menuAudio) menuAudio.PlayPressDown(); },
                onConfirmAudio: () => { if (menuAudio) menuAudio.PlayClick(); });
            displayKeepBtn.OnMouseHoverEnter += _ => { displayConfirmFocusIndex = 0; SyncDisplayConfirmFocus(false); };
            allButtons.Add(displayKeepBtn);
            btnRow.Add(displayKeepBtn.Root);

            displayRevertBtn = new SculptedClayButton(
                1, "Btn_DisplayRevert", "Revert", ClayButtonVariant.ModalSecondary,
                assets, displayFontAsset, width: 232f, height: 66f, fontSize: 21f,
                slideOnHoverPx: 0f, leftAlignLabel: false,
                onClick: RevertDisplayChanges,
                onHoverAudio: () => { if (menuAudio) menuAudio.PlayHover(3); },
                onPressAudio: () => { if (menuAudio) menuAudio.PlayPressDown(); },
                onConfirmAudio: null);
            displayRevertBtn.OnMouseHoverEnter += _ => { displayConfirmFocusIndex = 1; SyncDisplayConfirmFocus(false); };
            allButtons.Add(displayRevertBtn);
            btnRow.Add(displayRevertBtn.Root);
        }

        // =====================================================================
        // CARVED CLAY COMPONENT BUILDERS
        // =====================================================================

        private ClayBoardModal CreateLeftClayBoardShell(
            string scrimName,
            string boardName,
            Texture2D frameTex,
            float left,
            float top,
            float width,
            float height,
            Action onBackdropClick)
        {
            var modal = new ClayBoardModal { centeredModal = false };

            modal.scrim = new VisualElement { name = scrimName };
            modal.scrim.StretchToParentSize();
            modal.scrim.style.backgroundColor = new Color(0.10f, 0.07f, 0.05f, 0.28f);
            modal.scrim.style.display = DisplayStyle.None;
            modal.scrim.style.opacity = 0f;
            modal.scrim.RegisterCallback<ClickEvent>(evt =>
            {
                if (evt.target == modal.scrim) onBackdropClick?.Invoke();
            });
            root.Add(modal.scrim);

            modal.board = new VisualElement { name = boardName };
            modal.board.style.position = Position.Absolute;
            modal.board.style.left = left;
            modal.board.style.top = top;
            modal.board.style.width = width;
            modal.board.style.height = height;
            if (frameTex)
            {
                modal.board.style.backgroundImage = Background.FromTexture2D(frameTex);
                modal.board.style.backgroundSize = new BackgroundSize(Length.Percent(100f), Length.Percent(100f));
            }
            modal.scrim.Add(modal.board);

            return modal;
        }

        private ClayBoardModal CreateCenteredClayModalShell(
            string scrimName,
            string boardName,
            Texture2D frameTex,
            float width,
            float height,
            Action onBackdropClick)
        {
            var modal = new ClayBoardModal { centeredModal = true };

            // Appropriate atmospheric separation scrim centering the confirmation dialog!
            modal.scrim = new VisualElement { name = scrimName };
            modal.scrim.StretchToParentSize();
            modal.scrim.style.backgroundColor = new Color(0.08f, 0.06f, 0.04f, 0.48f);
            modal.scrim.style.alignItems = Align.Center;
            modal.scrim.style.justifyContent = Justify.Center;
            modal.scrim.style.display = DisplayStyle.None;
            modal.scrim.style.opacity = 0f;
            modal.scrim.RegisterCallback<ClickEvent>(evt =>
            {
                if (evt.target == modal.scrim) onBackdropClick?.Invoke();
            });
            root.Add(modal.scrim);

            modal.board = new VisualElement { name = boardName };
            modal.board.style.width = width;
            modal.board.style.height = height;
            if (frameTex)
            {
                modal.board.style.backgroundImage = Background.FromTexture2D(frameTex);
                modal.board.style.backgroundSize = new BackgroundSize(Length.Percent(100f), Length.Percent(100f));
            }
            modal.scrim.Add(modal.board);

            return modal;
        }

    }
}
