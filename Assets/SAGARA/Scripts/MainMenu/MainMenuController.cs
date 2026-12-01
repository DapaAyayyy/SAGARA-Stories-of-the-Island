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
    public sealed class MainMenuController : MonoBehaviour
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
