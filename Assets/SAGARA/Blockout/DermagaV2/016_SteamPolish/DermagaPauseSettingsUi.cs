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
    /// <summary>
    /// Top-right Settings Gear button (same visual height & baseline as "Jurnal") +
    /// 3D Sculpted Bisque-Clay Pause & Settings modal for DermagaV2:
    /// - Full 3D clay visual craftsmanship matching Main Menu (PanelSettings, RecessTray, 3D ESC keycap,
    ///   3D segmented Quality pill, 3D < > Resolution pebbles + carved pill, 3D Off/On toggles, 3D sliders).
    /// - Clean all-inside layout: Header + Graphics tray + Audio tray + horizontal divider + 4 equal-width
    ///   proportional 3D buttons (Reset, Main Menu, Exit Game, Resume) seated completely inside PanelSettings
    ///   with zero overflow (flexShrink: 0 protects against FarmingPanelSettings 1280x720 clamping).
    /// - Unsaved display changes prompt "Keep these display settings?" (Keep Changes / Revert, 15s rollback) on Resume/ESC.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed partial class DermagaPauseSettingsUi : MonoBehaviour
    {
        public static bool IsOpen { get; private set; }

        private enum PauseLayer
        {
            Closed,
            Settings,
            DisplayConfirm,
            ExitConfirm
        }

        private sealed class ToggleCtrl
        {
            public VisualElement activeTile;
            public Label offLabel;
            public Label onLabel;
            public bool hoveredOff;
            public bool hoveredOn;
            public UiSpring slideSpring = new UiSpring(1f, stiffness: 400f, damping: 27f);
            public UiSpring stretchSpring = new UiSpring(1f, stiffness: 460f, damping: 26f);
            public bool isOn;
            public Action<bool> onChanged;
        }

        private sealed class SliderCtrl
        {
            public VisualElement hitArea;
            public VisualElement fillBar;
            public VisualElement knob;
            public Label pctLabel;
            public UiSpring fillSpring = new UiSpring(1f, stiffness: 380f, damping: 30f);
            public UiSpring knobScaleSpring = new UiSpring(1f, stiffness: 440f, damping: 26f);
            public float value;
            public bool hovered;
            public bool dragging;
            public Action<float> onChanged;
            public Action onReleased;

            public void SetVisual(float v, bool snap = false)
            {
                value = Mathf.Clamp01(v);
                fillSpring.Target = value;
                if (snap) fillSpring.Snap(value);
                if (pctLabel != null) pctLabel.text = $"{Mathf.RoundToInt(value * 100f)}%";
            }
        }

        // Authentic SAGARA bisque-clay palette matching MainMenuController
        private static readonly Color EspressoText     = new Color(0.245f, 0.165f, 0.118f, 1f);
        private static readonly Color WarmUmberText    = new Color(0.455f, 0.345f, 0.255f, 0.96f);
        private static readonly Color TerracottaAccent = new Color(0.745f, 0.365f, 0.195f, 1f);
        private static readonly Color HoverSlotTint    = new Color(0.320f, 0.210f, 0.135f, 1f);
        private static readonly Color SoftWarmDivider  = new Color(0.680f, 0.580f, 0.470f, 0.32f);
        private static readonly Color FooterRuleCol    = new Color(0.720f, 0.630f, 0.520f, 0.58f);
        private static readonly Color CreamOnActive    = new Color(1.000f, 0.988f, 0.962f, 1f);

        private UIDocument uiDoc;
        private SagaraClayAssets assets;
        private Texture2D gearIconTex;
        private FontAsset displayFont;
        private FontAsset bodyFont;

        private DermagaCoralExpedition expedition;
        private PlayerNpcInteraction dialogue;
        private FishingSession fishing;

        private VisualElement hudBtnRoot;
        private VisualElement hudBtnCap;
        private VisualElement hudGearIcon;
        private bool hudHovered;
        private bool hudPressed;
        private UiSpring hudLiftSpring = new UiSpring(0f, stiffness: 420f, damping: 26f);
        private UiSpring hudSpinSpring = new UiSpring(0f, stiffness: 220f, damping: 20f);

        private VisualElement settingsScrim;
        private VisualElement settingsBoard;
        private UiSpring settingsOpenSpring = new UiSpring(0f, stiffness: 300f, damping: 27f);

        private VisualElement displayConfirmScrim;
        private VisualElement displayConfirmBoard;
        private Label displaySummaryLabel;
        private Label displayCountdownLabel;
        private UiSpring displayOpenSpring = new UiSpring(0f, stiffness: 300f, damping: 27f);

        private VisualElement exitScrim;
        private VisualElement exitBoard;
        private UiSpring exitOpenSpring = new UiSpring(0f, stiffness: 300f, damping: 27f);

        private VisualElement qualityActiveTile;
        private readonly Label[] qualityLabels = new Label[3];
        private readonly bool[] qualityHovered = new bool[3];
        private UiSpring qualitySlideSpring = new UiSpring(2f, stiffness: 390f, damping: 27f);
        private UiSpring qualityStretchSpring = new UiSpring(1f, stiffness: 460f, damping: 26f);

        private Label resolutionValueLabel;
        private UiSpring resNudgeSpring = new UiSpring(0f, stiffness: 450f, damping: 27f);

        private ToggleCtrl fullscreenToggle;
        private ToggleCtrl vsyncToggle;
        private readonly List<ToggleCtrl> toggles = new List<ToggleCtrl>();
        private SliderCtrl masterSlider;
        private SliderCtrl musicSlider;
        private SliderCtrl sfxSlider;
        private readonly List<SliderCtrl> sliders = new List<SliderCtrl>();

        private SculptedClayButton escKeyBtn;
        private SculptedClayButton resPrevBtn;
        private SculptedClayButton resNextBtn;
        private SculptedClayButton resetBtn;
        private SculptedClayButton mainMenuBtn;
        private SculptedClayButton exitBtn;
        private SculptedClayButton resumeBtn;
        private SculptedClayButton displayKeepBtn;
        private SculptedClayButton displayRevertBtn;
        private SculptedClayButton exitCancelBtn;
        private SculptedClayButton exitConfirmBtn;
        private readonly List<SculptedClayButton> allButtons = new List<SculptedClayButton>();

        private PauseLayer layer = PauseLayer.Closed;
        private bool closeAfterDisplayDecision;
        private float displayConfirmRemaining;
        private int lastCountdownSec = -1;
        private float resetFlashTimer;
        private float savedTimeScale = 1f;
        private bool returningToMainMenu;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            IsOpen = false;
        }

        private void Awake()
        {
            if (MainMenuLiveEnvironment.IsMainMenuPreviewActive)
            {
                enabled = false;
                return;
            }
            IsOpen = false;
            SagaraGameSettings.EnsureInitialized();

            expedition = FindFirstObjectByType<DermagaCoralExpedition>();
            dialogue = FindFirstObjectByType<PlayerNpcInteraction>();
            fishing = FindFirstObjectByType<FishingSession>();

            PanelSettings sharedPanel = null;
            if (expedition)
            {
                var expDoc = expedition.GetComponent<UIDocument>();
                if (expDoc && expDoc.panelSettings) sharedPanel = expDoc.panelSettings;
            }
            if (!sharedPanel)
            {
                var villageHud = FindFirstObjectByType<VillageHud>();
                if (villageHud)
                {
                    var hudDoc = villageHud.GetComponent<UIDocument>();
                    if (hudDoc && hudDoc.panelSettings) sharedPanel = hudDoc.panelSettings;
                }
            }
            if (!sharedPanel)
            {
                foreach (var doc in FindObjectsByType<UIDocument>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (doc && doc.panelSettings && doc.panelSettings.themeStyleSheet != null)
                    {
                        sharedPanel = doc.panelSettings;
                        break;
                    }
                }
            }
            if (!sharedPanel)
            {
                sharedPanel = ScriptableObject.CreateInstance<PanelSettings>();
                sharedPanel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                sharedPanel.referenceResolution = new Vector2Int(1280, 720);
                sharedPanel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                sharedPanel.match = 0.5f;
            }

            uiDoc = gameObject.AddComponent<UIDocument>();
            uiDoc.panelSettings = sharedPanel;
            uiDoc.sortingOrder = 140;

            assets = new SagaraClayAssets();
            gearIconTex = Resources.Load<Texture2D>("MainMenuUI/UI_ClayGearIcon");

            foreach (var fa in Resources.FindObjectsOfTypeAll<FontAsset>())
            {
                if (!fa) continue;
                string n = fa.name.ToLowerInvariant();
                if (displayFont == null && n.Contains("fredoka")) displayFont = fa;
                if (bodyFont == null && n.Contains("nunito")) bodyFont = fa;
            }
        }

        private void Start()
        {
            BuildUi();
            RefreshSettingsVisuals(snap: true);

            SagaraGameSettings.OnSettingsChanged += HandleSettingsChanged;
            SagaraGameSettings.OnDisplayConfirmationRequested += HandleDisplayConfirmRequested;
            SagaraGameSettings.OnDisplayConfirmationResolved += HandleDisplayConfirmResolved;
        }

        private void OnDestroy()
        {
            SagaraGameSettings.OnSettingsChanged -= HandleSettingsChanged;
            SagaraGameSettings.OnDisplayConfirmationRequested -= HandleDisplayConfirmRequested;
            SagaraGameSettings.OnDisplayConfirmationResolved -= HandleDisplayConfirmResolved;
            if (IsOpen)
            {
                Time.timeScale = 1f;
                IsOpen = false;
            }
        }

        private void HandleSettingsChanged()
        {
            RefreshSettingsVisuals(snap: false);
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.033f);
            UpdateHudGearButton(dt);
            HandleEscapeKey();
            UpdateDisplayConfirmTimer(dt);
            UpdateModalSprings(dt);
        }

        private void UpdateHudGearButton(float dt)
        {
            if (hudBtnRoot == null) return;

            bool festivalSeqActive =
                Sagara.Village.Festival.FestivalFlowController.Active != null &&
                Sagara.Village.Festival.FestivalFlowController.Active.IsSequenceActive;

            bool blockedByOverlay =
                returningToMainMenu ||
                SagaraSceneTransition.IsTransitioning ||
                DermagaOpeningDroneCinematic.IsPlaying ||
                DermagaCoral3DCutscene.IsPlaying ||
                DermagaCoralVideoCutscene.IsPlaying ||
                FestivalEnding.IsAnyPlaying ||
                festivalSeqActive ||
                HomeOpening.IsAnyInSequence ||
                Sagara.UI.SagaraQuestCinematicDirector.IsAnyPlaying ||
                (expedition != null && expedition.OverlayOpen);

            hudBtnRoot.style.display = (blockedByOverlay || layer != PauseLayer.Closed)
                ? DisplayStyle.None
                : DisplayStyle.Flex;

            hudLiftSpring.Target = hudPressed ? 2.5f : (hudHovered ? -2.0f : 0f);
            hudSpinSpring.Target = hudHovered ? 24f : 0f;
            float lift = hudLiftSpring.Step(dt);
            float spin = hudSpinSpring.Step(dt);

            if (hudBtnCap != null)
            {
                hudBtnCap.style.translate = new Translate(0f, lift, 0f);
                float sc = hudPressed ? 0.94f : (hudHovered ? 1.05f : 1.0f);
                hudBtnCap.style.scale = new Scale(Vector3.one * sc);
            }
            if (hudGearIcon != null)
            {
                hudGearIcon.style.rotate = new Rotate(Angle.Degrees(spin));
            }
        }

        private void HandleEscapeKey()
        {
            if (returningToMainMenu || SagaraSceneTransition.IsTransitioning) return;
            var kb = Keyboard.current;
            var gp = Gamepad.current;
            bool esc = (kb != null && kb.escapeKey.wasPressedThisFrame) ||
                       (gp != null && gp.buttonEast.wasPressedThisFrame);
            if (!esc) return;

            if (layer == PauseLayer.DisplayConfirm) { RevertDisplayChanges(); return; }
            if (layer == PauseLayer.ExitConfirm) { CloseExitConfirm(); return; }
            if (layer == PauseLayer.Settings) { RequestCloseSettings(); return; }

            bool festivalSeqActive =
                Sagara.Village.Festival.FestivalFlowController.Active != null &&
                Sagara.Village.Festival.FestivalFlowController.Active.IsSequenceActive;

            bool busy =
                DermagaOpeningDroneCinematic.IsPlaying ||
                DermagaCoral3DCutscene.IsPlaying ||
                DermagaCoralVideoCutscene.IsPlaying ||
                FestivalEnding.IsAnyPlaying ||
                festivalSeqActive ||
                HomeOpening.IsAnyInSequence ||
                Sagara.UI.SagaraQuestCinematicDirector.IsAnyPlaying ||
                (expedition != null && expedition.OverlayOpen) ||
                (dialogue != null && dialogue.IsTalking) ||
                (fishing != null && fishing.State != FishingState.Idle);

            if (!busy) OpenSettings();
        }

        private void UpdateDisplayConfirmTimer(float dt)
        {
            if (layer != PauseLayer.DisplayConfirm || !SagaraGameSettings.HasPendingDisplayConfirmation) return;

            displayConfirmRemaining = Mathf.Max(0f, displayConfirmRemaining - dt);
            int secs = Mathf.CeilToInt(displayConfirmRemaining);
            if (secs != lastCountdownSec)
            {
                lastCountdownSec = secs;
                if (displayCountdownLabel != null)
                {
                    displayCountdownLabel.text = secs == 1
                        ? "Reverting automatically in 1 second..."
                        : $"Reverting automatically in {secs} seconds...";
                }
            }
            if (displayConfirmRemaining <= 0f) RevertDisplayChanges();
        }

        private void UpdateModalSprings(float dt)
        {
            for (int i = 0; i < allButtons.Count; i++) allButtons[i].UpdateSpring(dt);

            // Quality segmented 3D clay pill (408px track -> 3 slots of 132px, 4px inset, 134px travel)
            if (qualityActiveTile != null)
            {
                float idxPos = qualitySlideSpring.Step(dt);
                float st = qualityStretchSpring.Step(dt);
                qualityActiveTile.style.left = 4f + idxPos * 134f;
                qualityActiveTile.style.scale = new Scale(new Vector3(st, 1f / Mathf.Max(0.88f, st), 1f));
                for (int i = 0; i < 3; i++)
                {
                    float w = Mathf.Clamp01(1f - Mathf.Abs(idxPos - i));
                    Color baseCol = qualityHovered[i] ? HoverSlotTint : WarmUmberText;
                    if (qualityLabels[i] != null) qualityLabels[i].style.color = Color.Lerp(baseCol, CreamOnActive, w);
                }
            }

            if (resolutionValueLabel != null)
            {
                resolutionValueLabel.style.translate = new Translate(resNudgeSpring.Step(dt), 0f, 0f);
            }

            // 3D sculpted clay Off/On toggles (204px track -> 96px tile, 4px inset, 100px travel)
            for (int i = 0; i < toggles.Count; i++)
            {
                var t = toggles[i];
                float p = t.slideSpring.Step(dt);
                float st = t.stretchSpring.Step(dt);
                float c = Mathf.Clamp01(p);
                t.activeTile.style.left = 4f + p * 100f;
                t.activeTile.style.scale = new Scale(new Vector3(st, 1f / Mathf.Max(0.88f, st), 1f));
                t.offLabel.style.color = Color.Lerp(CreamOnActive, t.hoveredOff ? HoverSlotTint : WarmUmberText, c);
                t.onLabel.style.color = Color.Lerp(t.hoveredOn ? HoverSlotTint : WarmUmberText, CreamOnActive, c);
            }

            for (int i = 0; i < sliders.Count; i++)
            {
                var s = sliders[i];
                s.knobScaleSpring.Target = s.dragging ? 1.14f : (s.hovered ? 1.07f : 1f);
                float sc = s.knobScaleSpring.Step(dt);
                float fv = Mathf.Clamp01(s.fillSpring.Step(dt));
                s.fillBar.style.width = Length.Percent(fv * 100f);
                s.knob.style.left = Length.Percent(fv * 100f);
                s.knob.style.scale = new Scale(Vector3.one * sc);
            }

            if (resetFlashTimer > 0f && resetBtn != null)
            {
                resetFlashTimer -= dt;
                if (resetFlashTimer <= 0f)
                {
                    resetBtn.Label.text = "Reset";
                    UpdateResetDisabled();
                }
            }

            // 860 x 818 board scaled by 0.78 -> 671 x 638 inside 1280 x 720 reference panel (clean 41px margin top & bottom!)
            StepModal(settingsScrim, settingsBoard, ref settingsOpenSpring, layer != PauseLayer.Closed ? 1f : 0f, dt, finalScale: 0.78f);
            StepModal(displayConfirmScrim, displayConfirmBoard, ref displayOpenSpring, layer == PauseLayer.DisplayConfirm ? 1f : 0f, dt, finalScale: 0.84f);
            StepModal(exitScrim, exitBoard, ref exitOpenSpring, layer == PauseLayer.ExitConfirm ? 1f : 0f, dt, finalScale: 0.84f);
        }

        private static void StepModal(VisualElement scrim, VisualElement board, ref UiSpring spring, float target, float dt, float finalScale)
        {
            if (scrim == null || board == null) return;
            spring.Target = target;
            float p = spring.Step(dt);
            if (p <= 0.008f && target <= 0f)
            {
                if (scrim.style.display != DisplayStyle.None) scrim.style.display = DisplayStyle.None;
                return;
            }
            if (scrim.style.display != DisplayStyle.Flex) scrim.style.display = DisplayStyle.Flex;
            scrim.style.opacity = Mathf.Clamp01(p * 1.15f);
            board.style.scale = new Scale(Vector3.one * Mathf.Lerp(finalScale * 0.94f, finalScale, p));
            board.style.translate = new Translate(0f, (1f - p) * 12f, 0f);
        }

        // =====================================================================
        // OPEN / CLOSE / CONFIRMATION / NAVIGATION FLOWS
        // =====================================================================

        public void OpenSettings()
        {
            if (layer != PauseLayer.Closed || returningToMainMenu) return;
            savedTimeScale = Time.timeScale > 0.01f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            IsOpen = true;
            closeAfterDisplayDecision = false;

            UnityEngine.Cursor.visible = true;
            UnityEngine.Cursor.lockState = CursorLockMode.None;

            RefreshSettingsVisuals(snap: true);
            layer = PauseLayer.Settings;
            settingsOpenSpring.Impulse(0.8f);
            SagaraMusicService.SetDuckMultiplier(0.68f);
            DermagaUiAudio.PlayClick();
        }

        private void RequestCloseSettings()
        {
            if (layer != PauseLayer.Settings) return;
            if (SagaraGameSettings.HasPendingDisplayConfirmation)
            {
                closeAfterDisplayDecision = true;
                SagaraGameSettings.PromptPendingDisplayConfirmationIfNeeded();
                return;
            }
            CloseAllAndResume();
        }

        private void CloseAllAndResume()
        {
            layer = PauseLayer.Closed;
            IsOpen = false;
            Time.timeScale = savedTimeScale > 0.01f ? savedTimeScale : 1f;
            SagaraMusicService.SetDuckMultiplier(1f);
            DermagaUiAudio.PlayClick();
        }

        private void HandleDisplayConfirmRequested(float timeoutSeconds)
        {
            if (layer == PauseLayer.Closed) return;
            displayConfirmRemaining = Mathf.Max(1f, timeoutSeconds);
            lastCountdownSec = Mathf.CeilToInt(displayConfirmRemaining);
            if (displaySummaryLabel != null)
            {
                string modeStr = SagaraGameSettings.Fullscreen ? "Fullscreen" : "Windowed";
                displaySummaryLabel.text = $"{SagaraGameSettings.GetCurrentResolutionLabel()}   ·   {modeStr}";
            }
            if (displayCountdownLabel != null)
            {
                displayCountdownLabel.text = $"Reverting automatically in {lastCountdownSec} seconds...";
            }
            layer = PauseLayer.DisplayConfirm;
            displayOpenSpring.Impulse(0.85f);
            DermagaUiAudio.PlayClick();
        }

        private void HandleDisplayConfirmResolved(bool kept)
        {
            bool shouldClose = closeAfterDisplayDecision;
            closeAfterDisplayDecision = false;
            if (layer == PauseLayer.DisplayConfirm)
            {
                if (shouldClose) CloseAllAndResume();
                else layer = PauseLayer.Settings;
            }
            RefreshSettingsVisuals(snap: false);
        }

        private void ConfirmDisplayChanges()
        {
            if (!SagaraGameSettings.HasPendingDisplayConfirmation)
            {
                HandleDisplayConfirmResolved(true);
                return;
            }
            SagaraGameSettings.ConfirmPendingDisplayChanges();
        }

        private void RevertDisplayChanges()
        {
            if (!SagaraGameSettings.HasPendingDisplayConfirmation)
            {
                HandleDisplayConfirmResolved(false);
                return;
            }
            DermagaUiAudio.PlayClick();
            SagaraGameSettings.RevertPendingDisplayChanges();
        }

        private void OpenExitConfirm()
        {
            if (layer != PauseLayer.Settings) return;
            layer = PauseLayer.ExitConfirm;
            exitOpenSpring.Impulse(0.85f);
            DermagaUiAudio.PlayClick();
        }

        private void CloseExitConfirm()
        {
            if (layer != PauseLayer.ExitConfirm) return;
            layer = PauseLayer.Settings;
            DermagaUiAudio.PlayClick();
        }

        private void ReturnToMainMenu()
        {
            if (returningToMainMenu) return;
            if (SagaraGameSettings.HasPendingDisplayConfirmation)
            {
                SagaraGameSettings.RevertPendingDisplayChanges();
            }
            returningToMainMenu = true;
            layer = PauseLayer.Closed;
            IsOpen = false;
            Time.timeScale = 1f;
            SagaraMusicService.FadeOutAndStop(0.50f);
            SagaraSceneTransition.LoadScene("Assets/SAGARA/Scenes/MainMenu.unity", minLoadingSeconds: 2.5f);
        }

        private static void QuitApplication()
        {
            if (SagaraGameSettings.HasPendingDisplayConfirmation)
            {
                SagaraGameSettings.RevertPendingDisplayChanges();
            }
            Time.timeScale = 1f;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void RefreshSettingsVisuals(bool snap)
        {
            int tier = Mathf.Clamp(SagaraGameSettings.QualityTier, 0, 2);
            qualitySlideSpring.Target = tier;
            if (snap) qualitySlideSpring.Snap(tier);

            if (resolutionValueLabel != null)
            {
                resolutionValueLabel.text = SagaraGameSettings.GetCurrentResolutionLabel();
            }

            if (fullscreenToggle != null)
            {
                fullscreenToggle.isOn = SagaraGameSettings.Fullscreen;
                fullscreenToggle.slideSpring.Target = SagaraGameSettings.Fullscreen ? 1f : 0f;
                if (snap) fullscreenToggle.slideSpring.Snap(SagaraGameSettings.Fullscreen ? 1f : 0f);
            }
            if (vsyncToggle != null)
            {
                vsyncToggle.isOn = SagaraGameSettings.VSync;
                vsyncToggle.slideSpring.Target = SagaraGameSettings.VSync ? 1f : 0f;
                if (snap) vsyncToggle.slideSpring.Snap(SagaraGameSettings.VSync ? 1f : 0f);
            }

            masterSlider?.SetVisual(SagaraGameSettings.MasterVolume, snap);
            musicSlider?.SetVisual(SagaraGameSettings.MusicVolume, snap);
            sfxSlider?.SetVisual(SagaraGameSettings.SfxVolume, snap);
            UpdateResetDisabled();
        }

        private void UpdateResetDisabled()
        {
            if (resetBtn == null || resetFlashTimer > 0f) return;
            resetBtn.SetDisabled(SagaraGameSettings.IsAtDefault());
        }

        private static VisualElement MakeRow(float minH)
        {
            var r = new VisualElement();
            r.style.flexShrink = 0f;
            r.style.flexDirection = FlexDirection.Row;
            r.style.alignItems = Align.Center;
            r.style.justifyContent = Justify.SpaceBetween;
            r.style.minHeight = minH;
            return r;
        }

        private static Label MakeLabel(string text, FontAsset fa, float size, FontStyle style, Color col)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            if (fa) l.style.unityFontDefinition = FontDefinition.FromSDFFont(fa);
            l.style.fontSize = size;
            l.style.unityFontStyleAndWeight = style;
            l.style.color = col;
            return l;
        }
    }
}
