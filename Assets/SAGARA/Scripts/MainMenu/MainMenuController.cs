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
    /// <summary>
    /// SAGARA Final Polished Main Menu (Version D+ — Commercial Sunlit Bisque-Clay Craft):
    /// - Preserves the left-aligned asymmetrical composition, enlarged 3D SAGARA logo, ghost-free 60 FPS
    ///   3-spot coastal background loop, universal 8-frame chibi loading screen, and real Settings persistence.
    /// - Evolves the matte-clay plaques into physical two-part 3D keycaps (stationary base wall + movable
    ///   sculpted top face cap) with refined proportions (518x86), mature baked-terracotta active tones,
    ///   and a tightly integrated perched 3D Frangipani companion.
    /// - Enlarges Settings typography and tactile controls for effortless 1080p readability, presents Credits
    ///   as a graceful centered storybook tribute using verified project contributors and attributions only,
    ///   and elevates Exit Confirmation into a centered modal with safe initial Cancel focus and Escape cancel.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed partial class MainMenuController : MonoBehaviour
    {
        public const string DefaultGameplayScenePath = "Assets/SAGARA/Scenes/RumahDanKebun.unity";
        private const string DermagaScenePath = "Assets/SAGARA/Scenes/DermagaV2.unity";

        [Header("Scene & Media")]
        [SerializeField] private VideoPlayer backgroundVideo;
        [SerializeField] private RenderTexture videoRenderTexture;
        [SerializeField] private Texture2D logoTexture;
        [SerializeField] private MainMenuAudio menuAudio;

        [Header("Typography")]
        [SerializeField] private FontAsset displayFontAsset;
        [SerializeField] private FontAsset bodyFontAsset;

        [Header("Gameplay Entry (Easily Swappable For Future Maps)")]
        [SerializeField] private string startGameplayScenePath = DefaultGameplayScenePath;
        [SerializeField] private bool triggerDermagaOpeningDrone;
        [SerializeField] private float loadingScreenSeconds = 4.5f;
        [SerializeField] private string versionLabel = "Ver. 0.1";

        [Header("Living Motion")]
        [SerializeField] private float backgroundParallaxPx = 12f;
        [SerializeField] private float logoParallaxPx = 7f;

        private enum MenuLayer
        {
            Main,
            Settings,
            Credits,
            ExitConfirm,
            DisplayConfirm
        }

        private sealed class FloatingMote
        {
            public VisualElement el;
            public float xPct;
            public float yPct;
            public float speedX;
            public float speedY;
            public float phase;
            public float baseAlpha;
        }

        private sealed class EntranceNode
        {
            public VisualElement el;
            public float delay;
            public float startOffsetX;
            public float startOffsetY;
            public float startScale;
            public UiSpring spring;
        }

        private sealed class ClayBoardModal
        {
            public VisualElement scrim;
            public VisualElement board;
            public bool centeredModal;
            public readonly List<VisualElement> staggeredRows = new List<VisualElement>();
            public UiSpring openSpring = new UiSpring(0f, stiffness: 290f, damping: 27f);
            public float targetOpen;
        }

        private sealed class ClayQualitySegmentControl
        {
            public VisualElement activeTile;
            public VisualElement[] slots = new VisualElement[3];
            public Label[] labels = new Label[3];
            public bool[] hovered = new bool[3];
            public UiSpring slideIndexSpring = new UiSpring(2f, stiffness: 390f, damping: 27f);
            public UiSpring stretchSpring = new UiSpring(1f, stiffness: 460f, damping: 26f);
            public int activeTier = 2;
        }

        private sealed class ClayResolutionControl
        {
            public Label valueLabel;
            public SculptedClayButton prevBtn;
            public SculptedClayButton nextBtn;
            public UiSpring nudgeXSpring = new UiSpring(0f, stiffness: 450f, damping: 27f);
            public UiSpring scaleSpring = new UiSpring(1f, stiffness: 440f, damping: 26f);
        }

        private sealed class ClayToggleControl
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

        private sealed class ClaySliderControl
        {
            public VisualElement hitArea;
            public VisualElement fillBar;
            public VisualElement knob;
            public Label pctLabel;
            public UiSpring fillSpring = new UiSpring(1f, stiffness: 380f, damping: 30f);
            public UiSpring knobScaleSpring = new UiSpring(1f, stiffness: 440f, damping: 26f);
            public UiSpring knobTiltSpring = new UiSpring(0f, stiffness: 300f, damping: 24f);
            public float value;
            public int lastTickBucket = -1;
            public bool hovered;
            public bool dragging;
            public Action<float> onChanged;
            public Action onReleased;

            public void SetValueVisual(float v, bool snap = false)
            {
                value = Mathf.Clamp01(v);
                fillSpring.Target = value;
                if (snap) fillSpring.Snap(value);
                if (pctLabel != null) pctLabel.text = $"{Mathf.RoundToInt(value * 100f)}%";
            }
        }

        // Mature Warm Bisque-Clay & Baked Terracotta Palette
        private static readonly Color EspressoText = new Color(0.275f, 0.168f, 0.102f, 1f);         // #462B1A
        private static readonly Color WarmUmberText = new Color(0.455f, 0.325f, 0.228f, 0.96f);     // #74533A
        private static readonly Color MutedSandNote = new Color(0.545f, 0.425f, 0.325f, 0.88f);     // #8B6C53
        private static readonly Color TerracottaAccent = new Color(0.710f, 0.365f, 0.172f, 1f);     // #B55D2C
        private static readonly Color HoverSlotTint = new Color(0.325f, 0.195f, 0.115f, 1f);
        private static readonly Color SoftWarmDivider = new Color(0.725f, 0.605f, 0.465f, 0.42f);
        private static readonly Color CreamOnActive = new Color(1.000f, 0.988f, 0.962f, 1f);

        private static readonly TextShadow QuietFooterShadow = new TextShadow
        {
            offset = new Vector2(0f, 1.4f),
            blurRadius = 4f,
            color = new Color(0.08f, 0.05f, 0.02f, 0.72f)
        };

        private UIDocument uiDocument;
        private SagaraClayAssets assets;

        private VisualElement root;
        private VisualElement videoBackdrop;
        private VisualElement liveSpotVeil;
        private MainMenuLiveEnvironment liveEnvironment;
        private VisualElement leftStageGroup;
        private VisualElement logoWrapper;
        private VisualElement navColumn;
        private VisualElement perchedFrangipani;
        private VisualElement bottomQuietBar;
        private VisualElement fadeVeil;

        // Unified physical two-part sculpted clay buttons (518x86, 18px gap -> 104px pitch)
        private readonly List<SculptedClayButton> mainButtons = new List<SculptedClayButton>();
        private readonly List<SculptedClayButton> allButtons = new List<SculptedClayButton>();
        private readonly float[] mainButtonTopY = { 0f, 104f, 208f, 312f };

        // Integrated 3D Frangipani companion springs (smooth restrained arc, zero dizzy wobble)
        private UiSpring flowerYSpring = new UiSpring(0f, stiffness: 320f, damping: 25f);
        private UiSpring flowerArcXSpring = new UiSpring(0f, stiffness: 280f, damping: 22f);
        private UiSpring flowerRotSpring = new UiSpring(-6f, stiffness: 220f, damping: 19f);
        private UiSpring flowerScaleSpring = new UiSpring(1f, stiffness: 380f, damping: 24f);
        private UiSpring stageRetreatSpring = new UiSpring(0f, stiffness: 280f, damping: 27f);

        // Refined Sculpted Clay Boards: Settings, Storybook Credits, Centered Exit & Display Confirmation
        private ClayBoardModal settingsBoard;
        private ClayBoardModal creditsBoard;
        private ClayBoardModal exitBoard;
        private ClayBoardModal displayConfirmBoard;

        private ClayQualitySegmentControl qualityControl;
        private ClayResolutionControl resolutionControl;
        private ClayToggleControl fullscreenToggle;
        private ClayToggleControl vsyncToggle;
        private ClaySliderControl masterSlider;
        private ClaySliderControl musicSlider;
        private ClaySliderControl sfxSlider;

        private SculptedClayButton resetDefaultsBtn;
        private SculptedClayButton settingsBackBtn;
        private SculptedClayButton creditsBackBtn;
        private SculptedClayButton exitCancelBtn;
        private SculptedClayButton exitConfirmBtn;
        private SculptedClayButton displayKeepBtn;
        private SculptedClayButton displayRevertBtn;
        private Label displaySummaryLabel;
        private Label displayCountdownLabel;

        private readonly List<ClayToggleControl> clayToggles = new List<ClayToggleControl>();
        private readonly List<ClaySliderControl> claySliders = new List<ClaySliderControl>();
        private readonly List<FloatingMote> motes = new List<FloatingMote>();
        private readonly List<EntranceNode> entranceNodes = new List<EntranceNode>();

        private MenuLayer activeLayer = MenuLayer.Main;
        private int mainFocusIndex = 0;
        private int exitFocusIndex = 0;           // 0 = Cancel (safe initial focus), 1 = Exit Game
        private int displayConfirmFocusIndex = 0; // 0 = Keep Changes, 1 = Revert (Escape / timeout always reverts)
        private float displayConfirmRemaining;
        private int lastDisplayedCountdownSec = -1;
        private float gamepadCooldown;

        private Vector2 smoothedPointer;
        private float introTimer;
        private float introFade = 1f;
        private float resetFlashTimer;
        private bool isTransitioning;

        public void Configure(
            VideoPlayer video,
            RenderTexture rt,
            Texture2D logo,
            MainMenuAudio audioRef,
            FontAsset displayFont,
            FontAsset bodyFont)
        {
            backgroundVideo = video;
            videoRenderTexture = rt;
            logoTexture = logo;
            menuAudio = audioRef;
            displayFontAsset = displayFont;
            bodyFontAsset = bodyFont;
        }

        private void Awake()
        {
            SagaraGameSettings.EnsureInitialized();

            uiDocument = GetComponent<UIDocument>();
            if (uiDocument)
            {
                if (!uiDocument.panelSettings)
                {
                    var ps = ScriptableObject.CreateInstance<PanelSettings>();
                    ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                    ps.referenceResolution = new Vector2Int(1920, 1080);
                    ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                    ps.match = 0.5f;
                    uiDocument.panelSettings = ps;
                }
                uiDocument.sortingOrder = 50;
            }
            if (!menuAudio) menuAudio = FindFirstObjectByType<MainMenuAudio>();
            if (!backgroundVideo) backgroundVideo = FindFirstObjectByType<VideoPlayer>();
        }

        private void Start()
        {
            UnityEngine.Cursor.visible = true;
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            Time.timeScale = 1f;

            if (backgroundVideo)
            {
                backgroundVideo.isLooping = true;
                backgroundVideo.skipOnDrop = false;
                backgroundVideo.Play();
            }

            assets = new SagaraClayAssets();
            BuildSculptedClayMenuUi();
            RefreshSettingsVisuals(snapSprings: true);
            SetMainFocus(0, playAudio: false, snapFlower: true);

            SagaraGameSettings.OnSettingsChanged += HandleSettingsChanged;
            SagaraGameSettings.OnDisplayConfirmationRequested += HandleDisplayConfirmationRequested;
            SagaraGameSettings.OnDisplayConfirmationResolved += HandleDisplayConfirmationResolved;

            // Attach Live 3D DermagaV2 Environment directly on the Main Menu Camera for crystal-clear native 3D!
            var mainCam = Camera.main;
            if (mainCam != null)
            {
                liveEnvironment = mainCam.GetComponent<MainMenuLiveEnvironment>();
                if (!liveEnvironment) liveEnvironment = mainCam.gameObject.AddComponent<MainMenuLiveEnvironment>();
                liveEnvironment.OnLiveEnvironmentReady += HandleLiveEnvironmentReady;
                liveEnvironment.OnTransitionVeilAlphaChanged += HandleLiveSpotVeilAlpha;
            }
        }

        private void OnDestroy()
        {
            SagaraGameSettings.OnSettingsChanged -= HandleSettingsChanged;
            SagaraGameSettings.OnDisplayConfirmationRequested -= HandleDisplayConfirmationRequested;
            SagaraGameSettings.OnDisplayConfirmationResolved -= HandleDisplayConfirmationResolved;
            if (liveEnvironment != null)
            {
                liveEnvironment.OnLiveEnvironmentReady -= HandleLiveEnvironmentReady;
                liveEnvironment.OnTransitionVeilAlphaChanged -= HandleLiveSpotVeilAlpha;
            }
        }

        private void HandleLiveEnvironmentReady()
        {
            // Reveal razor-sharp native 3D island world behind the UI and stop the compressed video fallback!
            if (root != null) root.style.backgroundColor = Color.clear;
            if (videoBackdrop != null) videoBackdrop.style.display = DisplayStyle.None;
            if (backgroundVideo != null && backgroundVideo.isPlaying) backgroundVideo.Stop();
        }

        private void HandleLiveSpotVeilAlpha(float alpha)
        {
            if (liveSpotVeil == null) return;
            liveSpotVeil.style.opacity = Mathf.Clamp01(alpha);
            liveSpotVeil.style.display = alpha > 0.002f ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void HandleSettingsChanged()
        {
            RefreshSettingsVisuals(snapSprings: false);
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.033f);
            introTimer += dt;

            if (fadeVeil != null && introFade > 0f)
            {
                bool videoReady = !backgroundVideo || backgroundVideo.isPrepared || introTimer > 0.35f;
                if (videoReady)
                {
                    introFade = Mathf.MoveTowards(introFade, 0f, dt * 1.95f);
                    fadeVeil.style.opacity = introFade * introFade;
                    if (introFade <= 0.001f) fadeVeil.style.display = DisplayStyle.None;
                }
            }

            UpdateDisplayConfirmationTimer(dt);
            HandleKeyboardAndGamepadInput(dt);
            UpdateLivingAnimations(dt);
        }

        // =====================================================================
        // KEYBOARD & GAMEPAD NAVIGATION (New Input System ONLY)
        // =====================================================================

        private void HandleKeyboardAndGamepadInput(float dt)
        {
            if (isTransitioning) return;
            if (gamepadCooldown > 0f) gamepadCooldown -= dt;

            var kb = Keyboard.current;
            var gp = Gamepad.current;

            bool escapePressed =
                (kb != null && kb.escapeKey.wasPressedThisFrame) ||
                (gp != null && gp.buttonEast.wasPressedThisFrame);

            bool confirmPressed =
                (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)) ||
                (gp != null && (gp.buttonSouth.wasPressedThisFrame || gp.startButton.wasPressedThisFrame));

            bool upPressed = (kb != null && (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame));
            bool downPressed = (kb != null && (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame));
            bool leftPressed = (kb != null && (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame));
            bool rightPressed = (kb != null && (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame));
            bool tabPressed = (kb != null && kb.tabKey.wasPressedThisFrame);

            if (gp != null && gamepadCooldown <= 0f)
            {
                Vector2 stick = gp.leftStick.ReadValue();
                Vector2 dpad = gp.dpad.ReadValue();
                if (dpad.y > 0.5f || stick.y > 0.55f) { upPressed = true; gamepadCooldown = 0.22f; }
                else if (dpad.y < -0.5f || stick.y < -0.55f) { downPressed = true; gamepadCooldown = 0.22f; }
                if (dpad.x < -0.5f || stick.x < -0.55f) { leftPressed = true; gamepadCooldown = 0.22f; }
                else if (dpad.x > 0.5f || stick.x > 0.55f) { rightPressed = true; gamepadCooldown = 0.22f; }
            }

            switch (activeLayer)
            {
                case MenuLayer.DisplayConfirm:
                    if (escapePressed)
                    {
                        RevertDisplayChanges();
                        return;
                    }
                    if (leftPressed || rightPressed || upPressed || downPressed || tabPressed)
                    {
                        displayConfirmFocusIndex = 1 - displayConfirmFocusIndex;
                        SyncDisplayConfirmFocus(playAudio: true);
                    }
                    if (confirmPressed)
                    {
                        if (displayConfirmFocusIndex == 0) displayKeepBtn?.TriggerKeyboardActivate();
                        else displayRevertBtn?.TriggerKeyboardActivate();
                    }
                    break;

                case MenuLayer.Settings:
                    if (escapePressed) CloseSettingsBoard();
                    break;

                case MenuLayer.Credits:
                    if (escapePressed || confirmPressed) CloseCreditsBoard();
                    break;

                case MenuLayer.ExitConfirm:
                    if (escapePressed)
                    {
                        CloseExitBoard();
                        return;
                    }
                    if (leftPressed || rightPressed || upPressed || downPressed || tabPressed)
                    {
                        exitFocusIndex = 1 - exitFocusIndex;
                        SyncExitFocus(playAudio: true);
                    }
                    if (confirmPressed)
                    {
                        if (exitFocusIndex == 0) exitCancelBtn?.TriggerKeyboardActivate();
                        else exitConfirmBtn?.TriggerKeyboardActivate();
                    }
                    break;

                case MenuLayer.Main:
                    if (upPressed)
                    {
                        SetMainFocus((mainFocusIndex + mainButtons.Count - 1) % mainButtons.Count, playAudio: true, snapFlower: false);
                    }
                    else if (downPressed)
                    {
                        SetMainFocus((mainFocusIndex + 1) % mainButtons.Count, playAudio: true, snapFlower: false);
                    }
                    else if (confirmPressed && introTimer > 0.30f)
                    {
                        if (mainFocusIndex >= 0 && mainFocusIndex < mainButtons.Count)
                        {
                            mainButtons[mainFocusIndex].TriggerKeyboardActivate();
                        }
                    }
                    else if (escapePressed)
                    {
                        OpenExitBoard();
                    }
                    break;
            }
        }

        private void SetMainFocus(int index, bool playAudio, bool snapFlower)
        {
            if (mainButtons.Count == 0) return;
            int prev = mainFocusIndex;
            mainFocusIndex = Mathf.Clamp(index, 0, mainButtons.Count - 1);

            for (int i = 0; i < mainButtons.Count; i++)
            {
                bool shouldFocus = (activeLayer == MenuLayer.Main) && (i == mainFocusIndex);
                mainButtons[i].SetFocused(shouldFocus, playAudio && shouldFocus && prev != mainFocusIndex);
            }

            float targetY = mainButtonTopY[Mathf.Clamp(mainFocusIndex, 0, mainButtonTopY.Length - 1)];
            flowerYSpring.Target = targetY;

            if (snapFlower)
            {
                flowerYSpring.Snap(targetY);
                flowerArcXSpring.Snap(0f);
                flowerRotSpring.Snap(-6f);
                flowerScaleSpring.Snap(1f);
            }
            else if (prev != mainFocusIndex)
            {
                // Subtle organic arc onto the next sculpted clay shoulder (graceful, restrained — never dizzy!)
                float dir = mainFocusIndex > prev ? 1f : -1f;
                flowerArcXSpring.Impulse(-62f);
                flowerRotSpring.Target = -6f + dir * 14f;
                flowerScaleSpring.Impulse(1.5f);
            }
        }

        private void SyncExitFocus(bool playAudio)
        {
            bool open = activeLayer == MenuLayer.ExitConfirm;
            exitCancelBtn?.SetFocused(open && exitFocusIndex == 0, playAudio && exitFocusIndex == 0);
            exitConfirmBtn?.SetFocused(open && exitFocusIndex == 1, playAudio && exitFocusIndex == 1);
        }

        private void SyncDisplayConfirmFocus(bool playAudio)
        {
            bool open = activeLayer == MenuLayer.DisplayConfirm;
            displayKeepBtn?.SetFocused(open && displayConfirmFocusIndex == 0, playAudio && displayConfirmFocusIndex == 0);
            displayRevertBtn?.SetFocused(open && displayConfirmFocusIndex == 1, playAudio && displayConfirmFocusIndex == 1);
        }

        private void UpdateDisplayConfirmationTimer(float dt)
        {
            if (activeLayer != MenuLayer.DisplayConfirm || !SagaraGameSettings.HasPendingDisplayConfirmation) return;

            displayConfirmRemaining = Mathf.Max(0f, displayConfirmRemaining - dt);
            int wholeSec = Mathf.CeilToInt(displayConfirmRemaining);
            if (wholeSec != lastDisplayedCountdownSec)
            {
                lastDisplayedCountdownSec = wholeSec;
                if (displayCountdownLabel != null)
                {
                    displayCountdownLabel.text = wholeSec == 1
                        ? "Reverting automatically in 1 second..."
                        : $"Reverting automatically in {wholeSec} seconds...";
                }
            }

            if (displayConfirmRemaining <= 0f)
            {
                RevertDisplayChanges();
            }
        }

        // =====================================================================
        // START ADVENTURE TRANSITION
        // =====================================================================

        private void StartPlayTransition()
        {
            if (isTransitioning || activeLayer != MenuLayer.Main || introTimer < 0.25f) return;
            if (menuAudio) menuAudio.PlayLaunchChime();
            StartCoroutine(LaunchGameplayRoutine());
        }

        private IEnumerator LaunchGameplayRoutine()
        {
            isTransitioning = true;
            MainMenuLiveEnvironment.ClearPreviewFlag();
            if (menuAudio) menuAudio.SetFadeOut();

            if (triggerDermagaOpeningDrone &&
                string.Equals(startGameplayScenePath, DermagaScenePath, StringComparison.OrdinalIgnoreCase))
            {
                DermagaOpeningDroneCinematic.RequestOpeningDroneOnNextLoad();
            }

            float elapsed = 0f;
            const float preSeconds = 0.28f;
            while (elapsed < preSeconds)
            {
                elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.033f);
                float u = Mathf.Clamp01(elapsed / preSeconds);
                float ease = u * u * (3f - 2f * u);
                if (leftStageGroup != null)
                {
                    leftStageGroup.style.opacity = 1f - ease;
                    leftStageGroup.style.translate = new Translate(-ease * 30f, 0f, 0f);
                }
                yield return null;
            }

            bool started = SagaraSceneTransition.LoadScene(startGameplayScenePath, minLoadingSeconds: loadingScreenSeconds);
            if (started)
            {
                QuestLog.ResetUntukPermainanBaru();
                CoastalSceneCrossing.ResetTransfer();
                DermagaQuestSave.ResetProgressForNewAdventure();
                DermagaOpeningDroneCinematic.ResetForNewAdventure();
                Sagara.UI.SagaraQuestCinematicDirector.ResetForNewAdventure();
            }
            else
            {
                isTransitioning = false;
                if (leftStageGroup != null)
                {
                    leftStageGroup.style.opacity = 1f;
                    leftStageGroup.style.translate = new Translate(0f, 0f, 0f);
                }
            }
        }

        // =====================================================================
        // SETTINGS STATE SYNC & MODAL TRANSITIONS
        // =====================================================================

        private void RefreshSettingsVisuals(bool snapSprings)
        {
            if (qualityControl != null)
            {
                int tier = Mathf.Clamp(SagaraGameSettings.QualityTier, 0, 2);
                qualityControl.activeTier = tier;
                qualityControl.slideIndexSpring.Target = tier;
                if (snapSprings) qualityControl.slideIndexSpring.Snap(tier);
            }

            if (resolutionControl != null)
            {
                resolutionControl.valueLabel.text = SagaraGameSettings.GetCurrentResolutionLabel();
            }

            SyncClayToggle(fullscreenToggle, SagaraGameSettings.Fullscreen, snapSprings);
            SyncClayToggle(vsyncToggle, SagaraGameSettings.VSync, snapSprings);

            masterSlider?.SetValueVisual(SagaraGameSettings.MasterVolume, snapSprings);
            musicSlider?.SetValueVisual(SagaraGameSettings.MusicVolume, snapSprings);
            sfxSlider?.SetValueVisual(SagaraGameSettings.SfxVolume, snapSprings);

            UpdateResetDisabledState();
        }

        private static void SyncClayToggle(ClayToggleControl tgl, bool value, bool snap)
        {
            if (tgl == null) return;
            tgl.isOn = value;
            tgl.slideSpring.Target = value ? 1f : 0f;
            if (snap) tgl.slideSpring.Snap(value ? 1f : 0f);
        }

        private void UpdateResetDisabledState()
        {
            if (resetDefaultsBtn == null || resetFlashTimer > 0f) return;
            resetDefaultsBtn.SetDisabled(SagaraGameSettings.IsAtDefault());
        }

        private void HandleDisplayConfirmationRequested(float timeoutSeconds)
        {
            displayConfirmRemaining = Mathf.Max(1f, timeoutSeconds);
            lastDisplayedCountdownSec = -1;

            if (displaySummaryLabel != null)
            {
                string modeLabel = SagaraGameSettings.Fullscreen ? "Fullscreen" : "Windowed";
                displaySummaryLabel.text = $"{SagaraGameSettings.GetCurrentResolutionLabel()}   ·   {modeLabel}";
            }
            if (displayCountdownLabel != null)
            {
                int secs = Mathf.CeilToInt(displayConfirmRemaining);
                displayCountdownLabel.text = $"Reverting automatically in {secs} seconds...";
                lastDisplayedCountdownSec = secs;
            }

            activeLayer = MenuLayer.DisplayConfirm;
            displayConfirmFocusIndex = 0; // Keep Changes highlighted; Escape or timeout safely reverts
            if (displayConfirmBoard != null)
            {
                displayConfirmBoard.targetOpen = 1f;
                displayConfirmBoard.openSpring.Impulse(0.85f);
            }
            if (menuAudio) menuAudio.PlayPanelOpen();
            SyncDisplayConfirmFocus(false);
        }

        private bool closeSettingsAfterDisplayDecision;

        private void HandleDisplayConfirmationResolved(bool kept)
        {
            if (displayConfirmBoard != null) displayConfirmBoard.targetOpen = 0f;
            bool shouldCloseSettings = closeSettingsAfterDisplayDecision;
            closeSettingsAfterDisplayDecision = false;

            if (activeLayer == MenuLayer.DisplayConfirm)
            {
                if (shouldCloseSettings && settingsBoard != null)
                {
                    settingsBoard.targetOpen = 0f;
                    activeLayer = MenuLayer.Main;
                    SetMainFocus(mainFocusIndex, playAudio: false, snapFlower: true);
                }
                else
                {
                    activeLayer = (settingsBoard != null && settingsBoard.targetOpen > 0.5f)
                        ? MenuLayer.Settings
                        : MenuLayer.Main;
                }
            }
            SyncDisplayConfirmFocus(false);
            RefreshSettingsVisuals(snapSprings: false);
        }

        private void ConfirmDisplayChanges()
        {
            if (!SagaraGameSettings.HasPendingDisplayConfirmation) return;
            SagaraGameSettings.ConfirmPendingDisplayChanges();
        }

        private void RevertDisplayChanges()
        {
            if (!SagaraGameSettings.HasPendingDisplayConfirmation)
            {
                HandleDisplayConfirmationResolved(false);
                return;
            }
            if (menuAudio) menuAudio.PlayClose();
            SagaraGameSettings.RevertPendingDisplayChanges();
        }

        private void OpenSettingsBoard()
        {
            CloseAllBoardsSilent();
            closeSettingsAfterDisplayDecision = false;
            RefreshSettingsVisuals(snapSprings: true);
            activeLayer = MenuLayer.Settings;
            settingsBoard.targetOpen = 1f;
            settingsBoard.openSpring.Impulse(0.75f);
            if (menuAudio) menuAudio.PlayPanelOpen();
            SetMainFocus(mainFocusIndex, playAudio: false, snapFlower: true);
        }

        private void CloseSettingsBoard()
        {
            if (activeLayer != MenuLayer.Settings) return;
            // Prompt Keep Changes / Revert ONLY when leaving Settings with unsaved display changes!
            if (SagaraGameSettings.HasPendingDisplayConfirmation)
            {
                closeSettingsAfterDisplayDecision = true;
                SagaraGameSettings.PromptPendingDisplayConfirmationIfNeeded();
                return;
            }
            settingsBoard.targetOpen = 0f;
            activeLayer = MenuLayer.Main;
            if (menuAudio) menuAudio.PlayPanelClose();
            SetMainFocus(mainFocusIndex, playAudio: false, snapFlower: true);
        }

        private void OpenCreditsBoard()
        {
            CloseAllBoardsSilent();
            activeLayer = MenuLayer.Credits;
            creditsBoard.targetOpen = 1f;
            creditsBoard.openSpring.Impulse(0.75f);
            if (menuAudio) menuAudio.PlayPanelOpen();
            SetMainFocus(mainFocusIndex, playAudio: false, snapFlower: true);
        }

        private void CloseCreditsBoard()
        {
            if (activeLayer != MenuLayer.Credits) return;
            creditsBoard.targetOpen = 0f;
            activeLayer = MenuLayer.Main;
            if (menuAudio) menuAudio.PlayPanelClose();
            SetMainFocus(mainFocusIndex, playAudio: false, snapFlower: true);
        }

        private void OpenExitBoard()
        {
            CloseAllBoardsSilent();
            activeLayer = MenuLayer.ExitConfirm;
            exitFocusIndex = 0; // Safe initial focus always on Cancel!
            exitBoard.targetOpen = 1f;
            exitBoard.openSpring.Impulse(0.85f);
            if (menuAudio) menuAudio.PlayPanelOpen();
            SetMainFocus(mainFocusIndex, playAudio: false, snapFlower: true);
            SyncExitFocus(false);
        }

        private void CloseExitBoard()
        {
            if (activeLayer != MenuLayer.ExitConfirm) return;
            exitBoard.targetOpen = 0f;
            activeLayer = MenuLayer.Main;
            if (menuAudio) menuAudio.PlayClose();
            SetMainFocus(mainFocusIndex, playAudio: false, snapFlower: true);
            SyncExitFocus(false);
        }

        private void CloseAllBoardsSilent()
        {
            if (settingsBoard != null) settingsBoard.targetOpen = 0f;
            if (creditsBoard != null) creditsBoard.targetOpen = 0f;
            if (exitBoard != null) exitBoard.targetOpen = 0f;
            if (displayConfirmBoard != null) displayConfirmBoard.targetOpen = 0f;
        }

        private static void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private static void ApplyFont(VisualElement el, FontAsset fontAsset)
        {
            if (fontAsset) el.style.unityFontDefinition = FontDefinition.FromSDFFont(fontAsset);
        }
    }
}
