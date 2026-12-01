using System;
using Sagara.Dermaga.Fishing;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace Sagara.DermagaV2
{
    /// <summary>
    /// Cozy 3D Steam-Ready Coastal Fishing UI (016_SteamPolish).
    /// Clean minimal-typography 3D minigame deck + living vertical water-tank gauge
    /// + centered cinematic 3D fish reward reveal with interactive 360° specimen turntable.
    /// Presentation-only: observes FishingSession without owning scoring or randomness.
    /// </summary>
    [DefaultExecutionOrder(260)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed partial class DermagaFishingHud : MonoBehaviour
    {
        private const float CompletionHoldSeconds = 0.52f;
        private const float ResultConfirmGuardSeconds = 0.34f;

        [Header("Fishing Scene Bindings")]
        [SerializeField] private FishingSession session;
        [SerializeField] private FishLandingPresentation landing;
        [SerializeField] private SessionFishVisuals fishVisuals;
        [SerializeField] private DermagaCleanupHud cleanupHud;
        [SerializeField] private DermagaCoralExpedition coralExpedition;

        [Header("016_SteamPolish Assets")]
        [SerializeField] private StyleSheet fishingStyle;
        [SerializeField] private Font displayFont;
        [SerializeField] private Font bodyFont;
        [SerializeField] private FontAsset displayFontAsset;
        [SerializeField] private FontAsset bodyFontAsset;
        [SerializeField] private Shader specimenPreviewShader;
        [SerializeField] private Texture2D rotateIcon;

        public static bool ResultOrFailureVisible { get; private set; }

        private UIDocument document;
        private VisualElement rootContainer;
        private DermagaJournalPreview fishPreview;

        // 1. Floating Status Pill (Casting / Waiting / Reeling / Flopping)
        private VisualElement statusWrap;
        private VisualElement statusBg;
        private VisualElement statusIcon;
        private Label statusLabel;
        private Label statusSub;
        private Button statusEscButton;
        private float statusVis;

        // 2. Bite Alert Banner + World-Space Beacon
        private VisualElement worldBite;
        private VisualElement worldBiteCanvas;
        private VisualElement biteBanner;
        private VisualElement biteBg;
        private Label biteTitle;
        private Label biteSub;
        private float biteVis;

        // 3. Catch Fail Notice
        private VisualElement failBanner;
        private VisualElement failBg;
        private float failVis;

        // 4. Box-Free Floating 3D Minigame HUD + Sleek Nautical Catch Gauge
        private VisualElement miniAssembly;
        private VisualElement miniScrim;
        private VisualElement headerDiamond;
        private Label rarityLabel;
        private readonly VisualElement[] stepDots = new VisualElement[5];

        private VisualElement keysLineBg;
        private VisualElement activeKeyRow;
        private VisualElement ghostKeyRow;
        private readonly KeySlot[] activeSlots = new KeySlot[4];
        private readonly GhostSlot[] ghostSlots = new GhostSlot[4];

        private VisualElement timerBarCanvas;
        private Button miniEscButton;

        private VisualElement gaugeWrap;
        private VisualElement gaugeTank;

        // 5. Centered Cinematic 3D Catch Reward Reveal (Opsi A)
        private VisualElement resultModal;
        private VisualElement resultAmbience;
        private VisualElement resultCenter;
        private VisualElement resultDiamondL;
        private VisualElement resultDiamondR;
        private Label resultKicker;
        private VisualElement resultStage;
        private VisualElement resultSpotlight;
        private Image resultSpecimenImage;
        private Label resultName;
        private Label resultSci;
        private Label resultRarityTag;
        private Label resultHabitatTag;
        private Button continueButton;
        private VisualElement continueBg;
        private VisualElement continueChevron;
        private Label continueLabel;
        private bool continueHovered;

        // Observed Fishing State & Animation Clocks
        private FishingState observedState = FishingState.Idle;
        private float stateAge;
        private float miniVis;
        private float miniAge;
        private float resolvedHoldAge;
        private float comboAge = 10f;
        private float deckLiftAge = 10f;
        private float deckShakeAge = 10f;

        private float resultVis;
        private float resultAge;
        private bool resultPopulated;
        private bool resultAcknowledged;
        private Color resultAccent = new Color(0.24f, 0.72f, 0.66f);
        private bool resultLegendary;

        // Minigame Round Tracking
        private FishingRound observedRound;
        private int observedCursor;
        private int observedGroup;
        private int streak;
        private int lastScore = -1;
        private int lastDots = -1;
        private float lastRemaining = 1.8f;
        private float gaugeFraction;
        private float gaugeStart;
        private float gaugeGoal;
        private float gaugeTweenAge = 1f;
        private bool thresholdReached;
        private float thresholdPulseAge = 10f;
        private float maxPulseAge = 10f;
        private readonly FishingDirection[] displayedDirs = new FishingDirection[4];

        private Func<Vector2, bool> pointerHook;

        private sealed class KeySlot
        {
            public VisualElement root;
            public VisualElement fx;
            public VisualElement cap;
            public VisualElement arrow;
            public Label pop;
            public FishingDirection direction;
            public bool active;
            public int outcome;
            public bool missed;
            public float pressAge = 10f;
            public float highlight;
        }

        private sealed class GhostSlot
        {
            public VisualElement cap;
            public VisualElement arrow;
            public FishingDirection direction;
            public int outcome;
        }

        private void OnEnable()
        {
            document = GetComponent<UIDocument>();
            if (!session) session = GetComponentInParent<FishingSession>();
            if (!landing) landing = GetComponentInParent<FishLandingPresentation>();
            if (!fishVisuals) fishVisuals = GetComponentInParent<SessionFishVisuals>();
            if (!cleanupHud) cleanupHud = FindFirstObjectByType<DermagaCleanupHud>();
            if (!coralExpedition) coralExpedition = FindFirstObjectByType<DermagaCoralExpedition>();

            if (specimenPreviewShader)
            {
                fishPreview = new DermagaJournalPreview(specimenPreviewShader, new Vector3(1820f, 1820f, 1820f));
            }

            BuildUi();
            pointerHook = ContainsPointer;
            FishingHud.PointerOverride = pointerHook;
            ResetRuntimeState();
        }

        private void OnDisable()
        {
            ResultOrFailureVisible = false;
            if (FishingHud.PointerOverride == pointerHook)
            {
                FishingHud.PointerOverride = null;
            }
            fishPreview?.Dispose();
            fishPreview = null;
            rootContainer?.RemoveFromHierarchy();
        }

        private void ResetRuntimeState()
        {
            observedState = session ? session.State : FishingState.Idle;
            stateAge = 0f;
            statusVis = biteVis = failVis = miniVis = resultVis = 0f;
            miniAge = resolvedHoldAge = resultAge = 0f;
            comboAge = deckLiftAge = deckShakeAge = 10f;
            resultPopulated = resultAcknowledged = false;
            observedRound = null;
            observedCursor = observedGroup = streak = 0;
            lastScore = lastDots = -1;
            gaugeFraction = gaugeStart = gaugeGoal = 0f;
            thresholdReached = false;
            thresholdPulseAge = maxPulseAge = 10f;

            for (int i = 0; i < 4; i++)
            {
                ResetKeySlot(activeSlots[i]);
            }

            SetVisible(statusWrap, false);
            SetVisible(worldBite, false);
            SetVisible(biteBanner, false);
            SetVisible(failBanner, false);
            SetVisible(miniAssembly, false);
            SetVisible(gaugeWrap, false);
            SetVisible(resultModal, false);
        }

        private bool ContainsPointer(Vector2 screenPoint)
        {
            if (cleanupHud && cleanupHud.IsPointerOverAction(screenPoint))
            {
                return true;
            }
            if (rootContainer == null || rootContainer.panel == null)
            {
                return false;
            }
            Vector2 panelPos = RuntimePanelUtils.ScreenToPanel(
                rootContainer.panel,
                new Vector2(screenPoint.x, Screen.height - screenPoint.y)
            );
            if (resultVis > 0.02f) return true;
            if (miniVis > 0.02f && (miniAssembly.worldBound.Contains(panelPos) || gaugeWrap.worldBound.Contains(panelPos))) return true;
            if (statusVis > 0.02f && statusWrap.worldBound.Contains(panelPos)) return true;
            if (biteVis > 0.02f && biteBanner.worldBound.Contains(panelPos)) return true;
            if (failVis > 0.02f && failBanner.worldBound.Contains(panelPos)) return true;
            return false;
        }

        private void AcknowledgeResult()
        {
            if (resultAcknowledged || landing == null || !landing.ReadyForConfirmation || resultAge < ResultConfirmGuardSeconds)
            {
                return;
            }
            resultAcknowledged = true;
            DermagaUiAudio.PlayClick();
            landing.Acknowledge();
        }

        private void LateUpdate()
        {
            if (document == null || document.rootVisualElement == null || session == null)
            {
                return;
            }
            if (rootContainer.parent != document.rootVisualElement)
            {
                document.rootVisualElement.pickingMode = PickingMode.Ignore;
                document.rootVisualElement.StretchToParentSize();
                document.rootVisualElement.Add(rootContainer);
            }

            float dt = Time.unscaledDeltaTime;
            stateAge += dt;
            comboAge += dt;
            deckLiftAge += dt;
            deckShakeAge += dt;
            thresholdPulseAge += dt;
            maxPulseAge += dt;

            FishingState state = session.State;
            if (state != observedState)
            {
                OnStateTransition(observedState, state);
                observedState = state;
            }

            bool readyResult = state == FishingState.CatchSuccess && landing != null && landing.ReadyForConfirmation;
            bool isResolved = state == FishingState.CatchSuccess || state == FishingState.CatchFail;

            if (isResolved && observedRound != null)
            {
                resolvedHoldAge += dt;
            }
            else if (state != FishingState.Minigame)
            {
                resolvedHoldAge = 0f;
            }

            bool wantMini = state == FishingState.Minigame
                || (isResolved && observedRound != null && resolvedHoldAge < CompletionHoldSeconds);
            bool wantStatus = !wantMini && (state == FishingState.Casting
                || state == FishingState.WaitingForBite
                || (state == FishingState.CatchSuccess && !readyResult));
            bool wantBite = state == FishingState.BiteDetected;
            bool wantFail = state == FishingState.CatchFail && !wantMini && stateAge > 0.14f;

            UpdateStatusPill(wantStatus, state, dt);
            UpdateBiteAlert(wantBite, dt);
            UpdateFailBanner(wantFail, dt);
            UpdateMinigame(wantMini, state == FishingState.Minigame, dt);
            UpdateResultModal(readyResult, dt);

            ResultOrFailureVisible = resultVis > 0.01f || failVis > 0.01f;
        }

        private void OnStateTransition(FishingState from, FishingState to)
        {
            stateAge = 0f;
            lastDots = -1;

            if (to == FishingState.Casting)
            {
                resultPopulated = false;
                resultAcknowledged = false;
                resultAge = 0f;
                observedRound = null;
                observedCursor = 0;
                observedGroup = 0;
                streak = 0;
                lastScore = -1;
                gaugeFraction = gaugeStart = gaugeGoal = 0f;
                thresholdReached = false;
                thresholdPulseAge = maxPulseAge = 10f;
                for (int i = 0; i < 4; i++) ResetKeySlot(activeSlots[i]);
            }
            else if (to == FishingState.BiteDetected)
            {
                DermagaUiAudio.PlayFishBite();
            }
            else if (to == FishingState.Minigame)
            {
                InitMinigameRound();
            }
            else if (to == FishingState.Idle)
            {
                observedRound = null;
                resolvedHoldAge = 0f;
            }
        }

        private void InitMinigameRound()
        {
            observedRound = session.Round;
            observedCursor = 0;
            observedGroup = 0;
            streak = 0;
            miniAge = 0f;
            comboAge = 10f;
            resolvedHoldAge = 0f;
            lastScore = 0;
            gaugeFraction = gaugeStart = gaugeGoal = 0f;
            gaugeTweenAge = 1f;
            thresholdReached = false;
            thresholdPulseAge = maxPulseAge = 10f;

            ghostKeyRow.style.opacity = 0f;
            for (int i = 0; i < 4; i++) ResetKeySlot(activeSlots[i]);

            rarityLabel.text = RarityIndo(session.Selected.rarity).ToUpperInvariant();
            rarityLabel.style.color = RarityBright(session.Selected.rarity);
            UpdateStepDots(0);
        }

        private void UpdateStatusPill(bool want, FishingState state, float dt)
        {
            statusVis = Mathf.MoveTowards(statusVis, want ? 1f : 0f, dt * (want ? 7.2f : 9.5f));
            bool show = statusVis > 0.01f;
            SetVisible(statusWrap, show);
            if (!show) return;

            float e = Smooth(statusVis);
            statusWrap.style.opacity = e;
            statusWrap.style.translate = new Translate(0f, (1f - e) * 14f, 0f);
            float sc = Mathf.Lerp(0.95f, 1f, e);
            statusWrap.style.scale = new Scale(new Vector3(sc, sc, 1f));

            string baseCaption = state == FishingState.Casting ? "Melempar kail"
                : state == FishingState.WaitingForBite ? "Menunggu gigitan"
                : (landing != null && landing.Stage == "Flopping") ? "Tangkapan di dermaga!"
                : "Menarik tangkapan";

            string subCaption = state == FishingState.Casting ? "Arahkan pandangan ke pelampung di air"
                : state == FishingState.WaitingForBite ? "Tetap tenang hingga ikan menyambar"
                : "Ikan sedang ditarik ke tepi dermaga";

            int dot = (int)(Time.unscaledTime * 2.4f) % 4;
            if (dot != lastDots || !statusLabel.text.StartsWith(baseCaption, StringComparison.Ordinal))
            {
                lastDots = dot;
                statusLabel.text = baseCaption.EndsWith("!", StringComparison.Ordinal)
                    ? baseCaption
                    : baseCaption + new string('.', dot);
                statusSub.text = subCaption;
            }

            SetVisible(statusEscButton, state == FishingState.Casting || state == FishingState.WaitingForBite);
            statusBg.MarkDirtyRepaint();
            statusIcon.MarkDirtyRepaint();
        }

        private void UpdateBiteAlert(bool want, float dt)
        {
            biteVis = Mathf.MoveTowards(biteVis, want ? 1f : 0f, dt * (want ? 9.5f : 8.5f));
            bool show = biteVis > 0.01f;
            SetVisible(biteBanner, show);
            SetVisible(worldBite, show && session.ActiveSpot != null && Camera.main != null);
            if (!show) return;

            float e = Smooth(biteVis);
            float pop = want ? Mathf.Sin(Mathf.Clamp01(stateAge / 0.24f) * Mathf.PI) * 0.06f : 0f;
            float sc = Mathf.Lerp(0.90f, 1f, e) + pop;
            biteBanner.style.opacity = e;
            biteBanner.style.scale = new Scale(new Vector3(sc, sc, 1f));
            biteBanner.style.translate = new Translate(0f, (1f - e) * 14f, 0f);

            if (session.Selected != null)
            {
                biteTitle.text = "Ada Tarikan!";
                biteSub.text = $"{RarityIndo(session.Selected.rarity)}  ·  Bersiap!";
                biteSub.style.color = RarityBright(session.Selected.rarity);
            }
            biteBg.MarkDirtyRepaint();

            if (worldBite.style.display == DisplayStyle.Flex && Camera.main != null && session.ActiveSpot != null)
            {
                Vector3 vp = Camera.main.WorldToViewportPoint(session.ActiveSpot.CastPosition + Vector3.up * 0.92f);
                float w = rootContainer.layout.width;
                float h = rootContainer.layout.height;
                if (vp.z > 0f && w > 1f && h > 1f)
                {
                    float bounce = Mathf.Sin(Mathf.Clamp01(stateAge / 0.26f) * Mathf.PI) * 0.18f;
                    float wScale = Mathf.Lerp(0.75f, 1f, e) + bounce;
                    worldBite.style.left = vp.x * w - 42f;
                    worldBite.style.top = (1f - vp.y) * h - 42f;
                    worldBite.style.opacity = e;
                    worldBite.style.scale = new Scale(new Vector3(wScale, wScale, 1f));
                    worldBiteCanvas.MarkDirtyRepaint();
                }
                else
                {
                    SetVisible(worldBite, false);
                }
            }
        }

        private void UpdateFailBanner(bool want, float dt)
        {
            failVis = Mathf.MoveTowards(failVis, want ? 1f : 0f, dt * (want ? 6.5f : 7.5f));
            bool show = failVis > 0.01f;
            SetVisible(failBanner, show);
            if (!show) return;

            float e = Smooth(failVis);
            failBanner.style.opacity = e;
            failBanner.style.translate = new Translate(0f, (1f - e) * 12f, 0f);
            failBg.MarkDirtyRepaint();
        }

        private void UpdateMinigame(bool want, bool activeInput, float dt)
        {
            miniVis = Mathf.MoveTowards(miniVis, want ? 1f : 0f, dt * (want ? 7.0f : 8.5f));
            bool show = miniVis > 0.01f;
            SetVisible(miniAssembly, show);
            SetVisible(gaugeWrap, show);
            if (!show) return;

            miniAge += dt;
            float e = Smooth(miniVis);
            float introLift = (1f - e) * 20f;

            // Cozy living motion: subtle ocean sway + micro-lift on hit + damped recoil on miss
            float breatheY = Mathf.Sin(Time.unscaledTime * 2.2f) * 1.3f;
            float hitLift = deckLiftAge < 0.22f ? -Mathf.Sin((deckLiftAge / 0.22f) * Mathf.PI) * 3.4f : 0f;
            float missShakeX = deckShakeAge < 0.24f
                ? Mathf.Sin(deckShakeAge * 68f) * 4.0f * (1f - deckShakeAge / 0.24f)
                : 0f;

            miniAssembly.style.opacity = e;
            miniAssembly.style.translate = new Translate(missShakeX, introLift + breatheY + hitLift, 0f);
            float sc = Mathf.Lerp(0.94f, 1f, e);
            miniAssembly.style.scale = new Scale(new Vector3(sc, sc, 1f));

            // Independent bottom-right gauge glides smoothly in from the right edge & pulses softly on hit/threshold
            float gaugeSlideX = (1f - e) * 34f;
            float gaugeBreatheY = Mathf.Sin(Time.unscaledTime * 2.0f + 1.1f) * 1.6f;
            float gaugeHitPop = deckLiftAge < 0.22f ? Mathf.Sin((deckLiftAge / 0.22f) * Mathf.PI) * 0.035f : 0f;
            float gaugeThreshPop = thresholdPulseAge < 0.45f ? Mathf.Sin((thresholdPulseAge / 0.45f) * Mathf.PI) * 0.06f : 0f;
            float gSc = Mathf.Lerp(0.92f, 1f, e) + gaugeHitPop + gaugeThreshPop;
            gaugeWrap.style.opacity = e;
            gaugeWrap.style.translate = new Translate(gaugeSlideX, gaugeBreatheY, 0f);
            gaugeWrap.style.scale = new Scale(new Vector3(gSc, gSc, 1f));

            var round = session.Round ?? observedRound;
            if (round == null || session.Selected == null) return;

            if (round.Cursor != observedCursor)
            {
                int prevIdx = Mathf.Clamp(round.Cursor - 1, 0, 19);
                int slotIdx = prevIdx % 4;
                bool success = round.outcomes[prevIdx] > 0;
                bool missed = !success && lastRemaining < Mathf.Max(0.06f, Time.deltaTime * 2.2f);

                var slot = activeSlots[slotIdx];
                slot.outcome = success ? 1 : -1;
                slot.missed = missed;
                slot.pressAge = 0f;

                if (success)
                {
                    streak++;
                    deckLiftAge = 0f;
                    DermagaUiAudio.PlayFishHit(streak);
                }
                else
                {
                    streak = 0;
                    deckShakeAge = 0f;
                    DermagaUiAudio.PlayFishMiss();
                }

                observedCursor = round.Cursor;
            }

            int currentGroup = Mathf.Min(4, round.Cursor / 4);
            if (currentGroup != observedGroup && activeInput)
            {
                for (int i = 0; i < 4; i++)
                {
                    ghostSlots[i].direction = displayedDirs[i];
                    ghostSlots[i].outcome = activeSlots[i].outcome;
                    ghostSlots[i].cap.EnableInClassList("fish-key-cap-hit", activeSlots[i].outcome > 0);
                    ghostSlots[i].cap.EnableInClassList("fish-key-cap-miss", activeSlots[i].outcome < 0);
                    ghostSlots[i].arrow.MarkDirtyRepaint();
                    ResetKeySlot(activeSlots[i]);
                }
                observedGroup = currentGroup;
                comboAge = 0f;
                UpdateStepDots(currentGroup);
            }

            // Smooth combo slide-out / pop-in
            float comboT = Smooth(Mathf.Clamp01(comboAge / 0.22f));
            ghostKeyRow.style.opacity = comboAge < 0.22f ? (1f - comboT) * 0.85f : 0f;
            ghostKeyRow.style.translate = new Translate(-comboT * 26f, 0f, 0f);
            activeKeyRow.style.opacity = Mathf.Lerp(0.45f, 1f, comboT);
            activeKeyRow.style.translate = new Translate((1f - comboT) * 24f, 0f, 0f);

            // Animate each tactile 3D keycap
            for (int i = 0; i < 4; i++)
            {
                int globalSlot = observedGroup * 4 + i;
                var slot = activeSlots[i];
                slot.direction = round.sequence[globalSlot];
                displayedDirs[i] = slot.direction;
                if (round.outcomes[globalSlot] != 0 && slot.outcome == 0)
                {
                    slot.outcome = round.outcomes[globalSlot];
                }

                slot.active = activeInput && globalSlot == round.Cursor;
                slot.pressAge += dt;
                slot.highlight = Mathf.MoveTowards(slot.highlight, slot.active ? 1f : 0f, dt * 11f);

                slot.cap.EnableInClassList("fish-key-cap-active", slot.active && slot.outcome == 0);
                slot.cap.EnableInClassList("fish-key-cap-hit", slot.outcome > 0);
                slot.cap.EnableInClassList("fish-key-cap-miss", slot.outcome < 0);

                float stagger = Smooth(Mathf.Clamp01((Mathf.Min(miniAge, comboAge) - i * 0.032f) / 0.16f));
                float activeLift = -slot.highlight * 6.5f;
                float pressDrop = slot.pressAge < 0.18f
                    ? Mathf.Sin((slot.pressAge / 0.18f) * Mathf.PI) * 5.5f
                    : (slot.outcome != 0 ? 2.5f : 0f);
                float shakeX = slot.outcome < 0 && !slot.missed && slot.pressAge < 0.26f
                    ? Mathf.Sin(slot.pressAge * 72f) * 5.0f * (1f - slot.pressAge / 0.26f)
                    : 0f;
                // Distinct visual hierarchy: active keycap pops boldly to 1.13x while waiting keys sit calmly at 0.93x
                float baseScale = slot.outcome != 0 ? 0.96f : Mathf.Lerp(0.93f, 1.13f, slot.highlight);
                float pressSquash = slot.pressAge < 0.16f
                    ? Mathf.Sin((slot.pressAge / 0.16f) * Mathf.PI) * 0.09f
                    : 0f;
                float s = Mathf.Lerp(0.84f, 1f, stagger) * (baseScale - pressSquash);

                slot.cap.style.translate = new Translate(shakeX, activeLift + pressDrop + (1f - stagger) * 8f, 0f);
                slot.cap.style.scale = new Scale(new Vector3(s, s, 1f));

                // Minimal crisp floating feedback badge below keycap
                if (slot.outcome != 0 && slot.pressAge < 0.90f)
                {
                    float popT = Mathf.Clamp01(slot.pressAge / 0.28f);
                    float fadeOut = 1f - Mathf.Clamp01((slot.pressAge - 0.55f) / 0.35f);
                    slot.pop.text = slot.outcome > 0 ? "+5" : "×";
                    slot.pop.style.color = slot.outcome > 0
                        ? new Color(0.56f, 1.00f, 0.84f)
                        : new Color(1.00f, 0.62f, 0.54f);
                    slot.pop.style.opacity = Smooth(popT) * fadeOut;
                    slot.pop.style.translate = new Translate(0f, Mathf.Lerp(5f, 0f, Smooth(popT)), 0f);
                }
                else
                {
                    slot.pop.text = "";
                    slot.pop.style.opacity = 0f;
                }

                slot.fx.MarkDirtyRepaint();
                slot.arrow.MarkDirtyRepaint();
            }

            // Animate step dot pulse
            for (int i = 0; i < 5; i++)
            {
                float dotScale = i == observedGroup
                    ? 1.24f + Mathf.Sin(Time.unscaledTime * 5f) * 0.10f
                    : 1f;
                stepDots[i].style.scale = new Scale(new Vector3(dotScale, dotScale, 1f));
            }

            // Bottom Live Countdown Ribbon
            lastRemaining = activeInput ? session.ArrowRemaining : 0f;

            // Smooth Living Floating Nautical Gauge
            int authScore = Mathf.Clamp(round.Score, 0, 100);
            if (authScore != lastScore)
            {
                gaugeStart = gaugeFraction;
                gaugeGoal = authScore / 100f;
                gaugeTweenAge = 0f;
                lastScore = authScore;
            }

            gaugeTweenAge += dt;
            float gt = Smooth(Mathf.Clamp01(gaugeTweenAge / 0.22f));
            gaugeFraction = Mathf.Lerp(gaugeStart, gaugeGoal, gt);

            int targetScore = session.Selected.minimumScore;
            if (!thresholdReached && authScore >= targetScore && gaugeFraction + 0.001f >= targetScore / 100f)
            {
                thresholdReached = true;
                thresholdPulseAge = 0f;
                DermagaUiAudio.PlayFishThreshold();
            }
            if (authScore == 100 && maxPulseAge > 5f)
            {
                maxPulseAge = 0f;
            }

            miniScrim.MarkDirtyRepaint();
            headerDiamond.MarkDirtyRepaint();
            keysLineBg.MarkDirtyRepaint();
            timerBarCanvas.MarkDirtyRepaint();
            gaugeTank.MarkDirtyRepaint();
        }

        private void UpdateResultModal(bool ready, float dt)
        {
            if (ready && !resultPopulated)
            {
                PopulateResultModal();
                resultPopulated = true;
                resultAge = 0f;
                resultAcknowledged = false;
                DermagaUiAudio.PlayFishCatch(resultLegendary);
            }
            else if (!ready)
            {
                resultPopulated = false;
            }

            if (ready)
            {
                resultAge += dt;
            }

            resultVis = Mathf.MoveTowards(resultVis, ready ? 1f : 0f, dt * (ready ? 4.8f : 7.5f));
            bool show = resultVis > 0.01f;
            SetVisible(resultModal, show);
            if (!show)
            {
                fishPreview?.Clear();
                return;
            }

            float e = Smooth(resultVis);
            resultModal.style.opacity = e;

            // Cinematic staggered reveal: fish floats in first, then crisp name/tags/button settle gently
            float fishEase = Smooth(Mathf.Clamp01(resultAge / 0.34f));
            float fishBounce = ready ? Mathf.Sin(Mathf.Clamp01(resultAge / 0.36f) * Mathf.PI) * 0.045f : 0f;
            float fishScale = Mathf.Lerp(0.84f, 1.0f, fishEase) + fishBounce;
            resultStage.style.scale = new Scale(new Vector3(fishScale, fishScale, 1f));
            resultStage.style.translate = new Translate(0f, (1f - fishEase) * 14f, 0f);

            float infoEase = Smooth(Mathf.Clamp01((resultAge - 0.12f) / 0.26f));
            resultName.style.opacity = infoEase;
            resultName.style.translate = new Translate(0f, (1f - infoEase) * 10f, 0f);
            resultSci.style.opacity = infoEase;

            bool canAck = ready && !resultAcknowledged && resultAge >= ResultConfirmGuardSeconds;
            continueButton.SetEnabled(canAck);
            float btnEase = Smooth(Mathf.Clamp01((resultAge - 0.22f) / 0.22f));
            continueButton.style.opacity = btnEase;
            continueButton.style.translate = new Translate(0f, (1f - btnEase) * 8f, 0f);

            fishPreview?.Update();
            resultAmbience.MarkDirtyRepaint();
            resultSpotlight.MarkDirtyRepaint();
            resultDiamondL.MarkDirtyRepaint();
            resultDiamondR.MarkDirtyRepaint();
            continueBg?.MarkDirtyRepaint();
            continueChevron?.MarkDirtyRepaint();

            if (canAck && Keyboard.current != null
                && (Keyboard.current.enterKey.wasPressedThisFrame
                    || Keyboard.current.eKey.wasPressedThisFrame
                    || Keyboard.current.spaceKey.wasPressedThisFrame))
            {
                AcknowledgeResult();
            }
        }

        private void PopulateResultModal()
        {
            var res = session.LastResult;
            FishRarity rarity = res != null ? res.rarity : (session.Selected != null ? session.Selected.rarity : FishRarity.Common);
            resultLegendary = rarity == FishRarity.Legendary;
            resultAccent = RarityBright(rarity);
            resultKicker.text = "TANGKAPAN BERHASIL";
            ApplyRarityStyleDark(resultRarityTag, rarity);
            continueButton.EnableInClassList("fish-continue-btn-legendary", resultLegendary);
            continueLabel.text = "Lanjutkan";

            var coralCatch = coralExpedition ? coralExpedition.ActiveCoralCatch : null;
            if (coralCatch != null)
            {
                GetCoralMeta(coralCatch.id, out string sci, out string habitat);
                resultName.text = coralCatch.displayName;
                resultSci.text = sci;
                resultHabitatTag.text = habitat;

                if (fishPreview != null)
                {
                    RenderTexture rt = fishPreview.Show(null, coralCatch.id, coralCatch.accent, discovered: true);
                    resultSpecimenImage.image = rt ? (Texture)rt : coralCatch.portrait;
                }
                else
                {
                    resultSpecimenImage.image = coralCatch.portrait;
                }
                return;
            }

            var entry = fishVisuals && fishVisuals.catalog ? fishVisuals.catalog.Find(session.Selected) : null;
            string fishId = res != null ? res.fishId : string.Empty;
            string fallback = entry != null ? entry.displayName : "Ikan Pesisir";

            GetFishMeta(fishId, fallback, out string indoName, out string fishSci, out string fishHabitat);
            resultName.text = indoName;
            resultSci.text = fishSci;
            resultHabitatTag.text = fishHabitat;

            if (fishPreview != null && entry != null && entry.prefab != null)
            {
                RenderTexture rt = fishPreview.Show(entry.prefab, null, resultAccent, discovered: true);
                resultSpecimenImage.image = rt;
            }
            else if (entry != null && entry.portrait != null)
            {
                resultSpecimenImage.image = entry.portrait;
            }
        }

        // =====================================================================
        // HELPERS & METADATA
        // =====================================================================

        private void UpdateStepDots(int currentGroup)
        {
            for (int i = 0; i < 5; i++)
            {
                stepDots[i].EnableInClassList("fish-step-dot-done", i < currentGroup);
                stepDots[i].EnableInClassList("fish-step-dot-active", i == currentGroup);
            }
        }

        private static void ResetKeySlot(KeySlot slot)
        {
            if (slot == null) return;
            slot.active = false;
            slot.outcome = 0;
            slot.missed = false;
            slot.pressAge = 10f;
            slot.highlight = 0f;
            slot.cap.RemoveFromClassList("fish-key-cap-active");
            slot.cap.RemoveFromClassList("fish-key-cap-hit");
            slot.cap.RemoveFromClassList("fish-key-cap-miss");
            slot.cap.style.translate = new Translate(0f, 0f, 0f);
            slot.cap.style.scale = new Scale(Vector3.one);
            slot.pop.text = "";
            slot.pop.style.opacity = 0f;
        }

        private static void AttachTactileFeedback(Button btn)
        {
            btn.RegisterCallback<PointerEnterEvent>(_ => DermagaUiAudio.PlayHover());
            btn.RegisterCallback<PointerDownEvent>(_ => btn.AddToClassList("sagara-ui-pressed"));
            btn.RegisterCallback<PointerUpEvent>(_ => btn.RemoveFromClassList("sagara-ui-pressed"));
            btn.RegisterCallback<PointerLeaveEvent>(_ => btn.RemoveFromClassList("sagara-ui-pressed"));
        }

        private VisualElement MakeEl(VisualElement parent, string classes, bool ignorePicking)
        {
            var el = new VisualElement { pickingMode = ignorePicking ? PickingMode.Ignore : PickingMode.Position };
            if (!string.IsNullOrEmpty(classes))
            {
                foreach (string c in classes.Split(' '))
                {
                    if (!string.IsNullOrEmpty(c)) el.AddToClassList(c);
                }
            }
            parent.Add(el);
            return el;
        }

        private Label MakeLabel(VisualElement parent, string text, string classes, bool display)
        {
            var lbl = new Label(text) { pickingMode = PickingMode.Ignore };
            if (!string.IsNullOrEmpty(classes))
            {
                foreach (string c in classes.Split(' '))
                {
                    if (!string.IsNullOrEmpty(c)) lbl.AddToClassList(c);
                }
            }
            if (display) ApplyDisplayFont(lbl);
            else ApplyBodyFont(lbl);
            parent.Add(lbl);
            return lbl;
        }

        private void ApplyDisplayFont(VisualElement el)
        {
            if (displayFontAsset) el.style.unityFontDefinition = FontDefinition.FromSDFFont(displayFontAsset);
            else if (displayFont) el.style.unityFontDefinition = FontDefinition.FromFont(displayFont);
        }

        private void ApplyBodyFont(VisualElement el)
        {
            if (bodyFontAsset) el.style.unityFontDefinition = FontDefinition.FromSDFFont(bodyFontAsset);
            else if (bodyFont) el.style.unityFontDefinition = FontDefinition.FromFont(bodyFont);
        }

        private static void SetVisible(VisualElement el, bool visible)
        {
            if (el != null) el.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private static float Smooth(float t) => t * t * (3f - 2f * t);
    }
}
