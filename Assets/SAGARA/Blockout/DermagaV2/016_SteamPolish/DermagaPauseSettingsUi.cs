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
    public sealed class DermagaPauseSettingsUi : MonoBehaviour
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
