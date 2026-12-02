using System;
using System.Collections;
using Sagara.DermagaV2;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;
using UIImage = UnityEngine.UIElements.Image;

namespace Sagara.Village.Festival
{
    public enum FestivalStage
    {
        MalamPenuhKebahagiaan = 0,
        SambutanBuRatna = 1,
        BakarIkanPakDarma = 2,
        HidanganDanMinuman = 3,
        GabungMejaMakan = 4,
        MalamKebersamaan = 5,
        SebuahAwalBaru = 6,
        EndingDanKredit = 7,
    }

    /// <summary>
    /// Orkestrator penuh 7 tahap cerita penutup di MainVillage_Festival dengan dua gaya dialog konsisten:
    /// - Normal Dialogue (panel krem Story of Seasons / Dermaga Pak Darma): percakapan Pak Darma & Bu Sari.
    /// - Cinematic Dialogue (3D in-engine + potret menempel tepi bawah + gradasi halus): pidato Bu Ratna & MC.
    /// Mempertahankan karakter unik tanpa duplikasi warga (Bu Ratna, Pak Darma, Bu Sari, Kak Naya, Sagara).
    /// </summary>
    [DefaultExecutionOrder(1110)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    [RequireComponent(typeof(FestivalGrillActivity))]
    public sealed partial class FestivalFlowController : MonoBehaviour
    {
        public static FestivalFlowController Active { get; private set; }

        [Header("Referensi UI & Font")]
        [SerializeField] private FontAsset displayFont;
        [SerializeField] private FontAsset bodyFont;
        [SerializeField] private FestivalEnding festivalEnding;
        [SerializeField] private VillageHud villageHud;

        [Header("Aset Normal Dialogue (Gaya Asli Dermaga / Desa)")]
        [SerializeField] private Texture2D normalDialogBoxTex;
        [SerializeField] private Texture2D normalDialogOrnamentTex;
        [SerializeField] private Texture2D normalPakDarmaNameTagTex;
        [SerializeField] private Texture2D normalBuRatnaNameTagTex;
        [SerializeField] private Texture2D normalDialogNextTex;

        [Header("Karakter Utama & NPC Unik (Tanpa Duplikasi)")]
        [SerializeField] private NpcDialogue buRatnaDialogue;
        [SerializeField] private Transform buRatnaTransform;
        [SerializeField] private Transform pakDarmaTransform;
        [SerializeField] private Transform buSariTransform;
        [SerializeField] private Transform kakNayaTransform;
        [SerializeField] private FestivalCrowdAgent[] crowdAgents = new FestivalCrowdAgent[0];

        [Header("Zona & Stasiun Festival")]
        [SerializeField] private Transform grillStation;
        [SerializeField] private Transform drinkStation;
        [SerializeField] private Transform diningArea;

        [Header("Potret 2D — Bu Ratna")]
        [SerializeField] private Texture2D buRatnaRamah;
        [SerializeField] private Texture2D buRatnaSenang;
        [SerializeField] private Texture2D buRatnaBangga;
        [SerializeField] private Texture2D buRatnaSerius;
        [SerializeField] private Texture2D buRatnaKhawatir;

        [Header("Potret 2D — Pak Darma, Bu Sari & MC")]
        [SerializeField] private Texture2D pakDarmaHappy;
        [SerializeField] private Texture2D pakDarmaNeutral;
        [SerializeField] private Texture2D buSariHappy;
        [SerializeField] private Texture2D buSariNeutral;
        [SerializeField] private Texture2D buSariProud;
        [SerializeField] private Texture2D mcNeutral;
        [SerializeField] private Texture2D mcHappy;

        private const float TypeSpeed = 40f;
        private const float GroundY = 0.068f;
        private const float TerraceY = 0.80f;

        private static readonly Color BuRatnaPink = new Color(1.00f, 0.64f, 0.76f);
        private static readonly Color PakDarmaGold = new Color(1.00f, 0.82f, 0.44f);
        private static readonly Color McGold = new Color(0.99f, 0.86f, 0.48f);
        private static readonly Color NormalInk = new Color(0.33f, 0.22f, 0.13f);
        private static readonly Color NormalSoftInk = new Color(0.55f, 0.45f, 0.36f);
        private static readonly Color NormalCream = new Color(1f, 0.97f, 0.90f, 0.96f);

        private UIDocument uiDoc;
        private FestivalGrillActivity grillActivity;
        private PlayerMovement playerMovement;
        private PlayerNpcInteraction playerNpc;
        private PlayerInfoBoardInteraction playerBoard;
        private Animator mcAnimator;
        private Animator buRatnaAnimator;

        private VisualElement rootContainer;
        private VisualElement barTop;
        private VisualElement barBottom;

        // --- Style B: Cinematic Dialogue (untuk Pidato Publik Bu Ratna & MC) ---
        private VisualElement speechStage;
        private VisualElement speechScrim;
        private UIImage portraitImage;
        private VisualElement dialogueBox;
        private Label speakerLabel;
        private VisualElement speakerRule;
        private Label bodyLabel;
        private VisualElement hintRow;
        private Texture2D activeCinematicPortrait;

        // --- Style A: Normal Dialogue (Gaya Asli Dermaga / Story of Seasons untuk Pak Darma & Warga) ---
        private VisualElement normalStage;
        private UIImage normalPortraitImage;
        private VisualElement normalNameTag;
        private Label normalNameLabel;
        private Label normalRoleLabel;
        private Label normalTextLabel;
        private UIImage normalNextMark;
        private Texture2D activeNormalPortrait;

        // --- Caption Stage untuk Sinematik Malam Kebersamaan ---
        private VisualElement captionStage;
        private VisualElement captionScrim;
        private Label captionEyebrow;
        private Label captionBody;
        private Label captionHint;

        private Coroutine activeSequence;
        private Coroutine cameraRoutine;
        private Coroutine portraitPopRoutine;
        private GameObject celebrationSparkles;

        private bool savedGameplayCam;
        private bool savedCamOrtho;
        private float savedCamOrthoSize;
        private float savedCamFov;
        private Vector3 savedCamPos;
        private Quaternion savedCamRot;

        public FestivalStage CurrentStage { get; private set; } = FestivalStage.MalamPenuhKebahagiaan;
        public bool IsSequenceActive { get; private set; }

        /// <summary>
        /// Optional one-shot stage override applied cleanly on scene Start() by the QA/Demo Quest Skipper.
        /// </summary>
        internal static FestivalStage? PendingDemoStage;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            Active = null;
            PendingDemoStage = null;
        }

        private void Awake()
        {
            Active = this;
            uiDoc = GetComponent<UIDocument>();
            grillActivity = GetComponent<FestivalGrillActivity>();
            AutoBindMissingReferences();
        }

        private void OnEnable()
        {
            Active = this;
            BuildUi();
        }

        private void Start()
        {
            AutoBindMissingReferences();
            if (PendingDemoStage.HasValue)
            {
                FestivalStage target = PendingDemoStage.Value;
                PendingDemoStage = null;
                ApplyDemoStageOnStart(target);
                return;
            }

            StageCrowdForArrival(instant: true);
        }

        private void ApplyDemoStageOnStart(FestivalStage target)
        {
            switch (target)
            {
                case FestivalStage.SambutanBuRatna:
                    StageCrowdForArrival(instant: true);
                    StartOpeningSpeech();
                    break;
                case FestivalStage.BakarIkanPakDarma:
                    CurrentStage = FestivalStage.BakarIkanPakDarma;
                    StageCrowdForFestivalActivities(instant: true);
                    break;
                case FestivalStage.HidanganDanMinuman:
                    CurrentStage = FestivalStage.HidanganDanMinuman;
                    StageCrowdForFestivalActivities(instant: true);
                    break;
                case FestivalStage.GabungMejaMakan:
                    CurrentStage = FestivalStage.GabungMejaMakan;
                    StageCrowdForFestivalActivities(instant: true);
                    break;
                case FestivalStage.MalamKebersamaan:
                    StageCrowdForFestivalActivities(instant: true);
                    StartMalamKebersamaanStage();
                    break;
                case FestivalStage.SebuahAwalBaru:
                    CurrentStage = FestivalStage.SebuahAwalBaru;
                    StageCrowdForPreClosing(instant: true);
                    break;
                case FestivalStage.EndingDanKredit:
                    CurrentStage = FestivalStage.EndingDanKredit;
                    StageVerandaForSpeech();
                    StageCrowdForEndingLinger();
                    if (festivalEnding) festivalEnding.StartInEngineEnding();
                    break;
                default:
                    CurrentStage = FestivalStage.MalamPenuhKebahagiaan;
                    StageCrowdForArrival(instant: true);
                    break;
            }
        }

        private void OnDisable()
        {
            if (Active == this) Active = null;
            rootContainer?.RemoveFromHierarchy();
        }

        private void Update()
        {
            if (uiDoc && uiDoc.rootVisualElement != null && rootContainer != null)
            {
                var docRoot = uiDoc.rootVisualElement;
                docRoot.pickingMode = PickingMode.Ignore;
                docRoot.style.position = Position.Absolute;
                docRoot.style.left = 0;
                docRoot.style.right = 0;
                docRoot.style.top = 0;
                docRoot.style.bottom = 0;
                if (rootContainer.parent != docRoot)
                {
                    docRoot.Add(rootContainer);
                }
            }

            if (normalNextMark != null && normalStage != null && normalStage.style.display == DisplayStyle.Flex)
            {
                normalNextMark.style.translate = new Translate(0f, Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4f)) * -5f);
            }
        }

        // =====================================================================
        // API PUBLIK UNTUK HUD & INTERAKSI PLAYER
        // =====================================================================

        public void GetCurrentObjective(out string heading, out string goal, out Transform target)
        {
            switch (CurrentStage)
            {
                case FestivalStage.MalamPenuhKebahagiaan:
                case FestivalStage.SambutanBuRatna:
                    heading = "Malam Penuh Kebahagiaan";
                    goal = "Temui Bu Ratna di teras Balai Desa";
                    target = buRatnaTransform;
                    break;
                case FestivalStage.BakarIkanPakDarma:
                    heading = "Bakar Ikan Bersama Pak Darma";
                    goal = "Bantu Pak Darma membakar ikan di sisi kiri alun-alun";
                    target = grillStation ? grillStation : pakDarmaTransform;
                    break;
                case FestivalStage.HidanganDanMinuman:
                    heading = "Hidangan dan Minuman";
                    goal = "Ambil Es Kelapa Muda di lapak sisi kanan alun-alun";
                    target = drinkStation ? drinkStation : buSariTransform;
                    break;
                case FestivalStage.GabungMejaMakan:
                    heading = "Hidangan dan Minuman";
                    goal = "Gabung bersama warga di meja makan sisi selatan";
                    target = diningArea;
                    break;
                case FestivalStage.MalamKebersamaan:
                    heading = "Malam Kebersamaan";
                    goal = "Nikmati kebersamaan bersama warga Lembayung";
                    target = null;
                    break;
                case FestivalStage.SebuahAwalBaru:
                    heading = "Sebuah Awal Baru";
                    goal = "Temui Bu Ratna di teras Balai Desa untuk penutup";
                    target = buRatnaTransform;
                    break;
                default:
                    heading = string.Empty;
                    goal = string.Empty;
                    target = null;
                    break;
            }
        }

        public bool ShouldHighlightBuRatna =>
            !IsSequenceActive && (CurrentStage == FestivalStage.MalamPenuhKebahagiaan || CurrentStage == FestivalStage.SebuahAwalBaru);

        public bool TryGetCustomAction(Transform player, out string label, out bool isQuestStyle)
        {
            label = string.Empty;
            isQuestStyle = true;
            if (IsSequenceActive || !player) return false;

            if (CurrentStage == FestivalStage.MalamPenuhKebahagiaan && IsNear(player, buRatnaTransform, 3.8f))
            {
                label = "Dengarkan Sambutan Bu Ratna";
                return true;
            }

            if (CurrentStage == FestivalStage.BakarIkanPakDarma && IsNear(player, grillStation, 3.7f))
            {
                label = "Bakar Ikan Bersama Pak Darma";
                return true;
            }

            if (CurrentStage == FestivalStage.HidanganDanMinuman && IsNear(player, drinkStation, 3.7f))
            {
                label = "Ambil Es Kelapa Muda";
                return true;
            }

            if (CurrentStage == FestivalStage.GabungMejaMakan && IsNear(player, diningArea, 4.6f))
            {
                label = "Mulai Malam Kebersamaan";
                return true;
            }

            if (CurrentStage == FestivalStage.SebuahAwalBaru && IsNear(player, buRatnaTransform, 3.8f))
            {
                label = "Dengarkan Penutup Bu Ratna";
                return true;
            }

            return false;
        }

        public bool TryTriggerCustomAction()
        {
            if (IsSequenceActive) return false;
            Transform player = playerMovement ? playerMovement.transform : null;
            if (!TryGetCustomAction(player, out _, out _)) return false;

            switch (CurrentStage)
            {
                case FestivalStage.MalamPenuhKebahagiaan:
                    StartOpeningSpeech();
                    return true;
                case FestivalStage.BakarIkanPakDarma:
                    StartGrillActivityStage();
                    return true;
                case FestivalStage.HidanganDanMinuman:
                    StartDrinkPickupStage();
                    return true;
                case FestivalStage.GabungMejaMakan:
                    StartMalamKebersamaanStage();
                    return true;
                case FestivalStage.SebuahAwalBaru:
                    StartClosingSpeechStage();
                    return true;
            }

            return false;
        }

        public bool TryInterceptNpcTalk(NpcDialogue npc)
        {
            if (npc == null) return false;
            if (buRatnaDialogue != null && npc != buRatnaDialogue) return false;
            if (IsSequenceActive) return true;

            if (CurrentStage == FestivalStage.MalamPenuhKebahagiaan)
            {
                StartOpeningSpeech();
                return true;
            }

            if (CurrentStage == FestivalStage.SebuahAwalBaru)
            {
                StartClosingSpeechStage();
                return true;
            }

            if (villageHud)
            {
                string hint = CurrentStage == FestivalStage.BakarIkanPakDarma
                    ? "Bu Ratna: \"Ayo bantu Pak Darma bakar ikan dulu di sisi kiri alun-alun!\""
                    : CurrentStage == FestivalStage.HidanganDanMinuman
                        ? "Bu Ratna: \"Jangan lupa ambil Es Kelapa Muda di lapak kanan, ya!\""
                        : "Bu Ratna: \"Warga sudah menunggu di meja makan selatan, ayo gabung!\"";
                villageHud.ShowNotice(hint, 3.4f);
            }
            return true;
        }

        public void StartOpeningSpeech()
        {
            if (IsSequenceActive) return;
            CurrentStage = FestivalStage.SambutanBuRatna;
            activeSequence = StartCoroutine(RunOpeningSpeechSequence());
        }

        public void StartGrillActivityStage()
        {
            if (IsSequenceActive) return;
            CurrentStage = FestivalStage.BakarIkanPakDarma;
            activeSequence = StartCoroutine(RunGrillStageSequence());
        }

        public void StartDrinkPickupStage()
        {
            if (IsSequenceActive) return;
            CurrentStage = FestivalStage.HidanganDanMinuman;
            activeSequence = StartCoroutine(RunDrinkPickupSequence());
        }

        public void StartMalamKebersamaanStage()
        {
            if (IsSequenceActive) return;
            CurrentStage = FestivalStage.MalamKebersamaan;
            activeSequence = StartCoroutine(RunMalamKebersamaanSequence());
        }

        public void StartClosingSpeechStage()
        {
            if (IsSequenceActive) return;
            CurrentStage = FestivalStage.SebuahAwalBaru;
            activeSequence = StartCoroutine(RunClosingSpeechSequence());
        }

        private void AutoBindMissingReferences()
        {
            if (!playerMovement) playerMovement = FindFirstObjectByType<PlayerMovement>();
            if (!playerNpc) playerNpc = FindFirstObjectByType<PlayerNpcInteraction>();
            if (!playerBoard) playerBoard = FindFirstObjectByType<PlayerInfoBoardInteraction>();
            if (playerMovement && !mcAnimator) mcAnimator = playerMovement.GetComponentInChildren<Animator>();
            if (!festivalEnding) festivalEnding = FindFirstObjectByType<FestivalEnding>();
            if (!villageHud) villageHud = FindFirstObjectByType<VillageHud>();

            if (!buRatnaDialogue) buRatnaDialogue = FindFirstObjectByType<NpcDialogue>();
            if (!buRatnaTransform && buRatnaDialogue) buRatnaTransform = buRatnaDialogue.transform;
            if (buRatnaTransform && !buRatnaAnimator) buRatnaAnimator = buRatnaTransform.GetComponentInChildren<Animator>();

            if (!pakDarmaTransform) pakDarmaTransform = FindGoTransform("PakDarma_Festival");
            if (!buSariTransform) buSariTransform = FindGoTransform("BuSari_Festival");
            if (!kakNayaTransform) kakNayaTransform = FindGoTransform("KakNaya_Festival");
            if (!grillStation) grillStation = FindGoTransform("SAGARA_GrillStation_Hero");
            if (!drinkStation) drinkStation = FindGoTransform("SAGARA_DrinkStall_Hero");
            if (!diningArea) diningArea = FindGoTransform("Festival_DiningArea");

            if (crowdAgents == null || crowdAgents.Length == 0)
            {
                var found = FindObjectsByType<FestivalCrowdAgent>(FindObjectsSortMode.None);
                Array.Sort(found, (a, b) => string.CompareOrdinal(a.AgentId, b.AgentId));
                crowdAgents = found;
            }
        }

        private static Transform FindGoTransform(string name)
        {
            var go = GameObject.Find(name);
            return go ? go.transform : null;
        }

        private static bool IsNear(Transform a, Transform b, float maxDist)
        {
            if (!a || !b) return false;
            Vector3 d = a.position - b.position;
            d.y = 0f;
            return d.sqrMagnitude <= maxDist * maxDist;
        }

        private static IEnumerator TypeLabel(Label target, string line)
        {
            target.text = string.Empty;
            float shown = 0f;
            yield return null;
            while (shown < line.Length)
            {
                if (AdvancePressed()) break;
                shown += TypeSpeed * Time.unscaledDeltaTime;
                target.text = line.Substring(0, Mathf.Min(line.Length, Mathf.FloorToInt(shown)));
                yield return null;
            }
            target.text = line;
        }

        private static IEnumerator WaitForAdvance(float autoSeconds)
        {
            yield return null;
            float end = Time.unscaledTime + autoSeconds;
            while (Time.unscaledTime < end && !AdvancePressed())
            {
                yield return null;
            }
            if (AdvancePressed())
            {
                DermagaUiAudio.PlayClick();
            }
        }

        private IEnumerator ShowBars(float topPct, float botPct, float seconds)
        {
            float startTop = barTop.style.height.value.value;
            float startBot = barBottom.style.height.value.value;
            yield return Animate(seconds, t =>
            {
                barTop.style.height = Length.Percent(Mathf.Lerp(startTop, topPct, t));
                barBottom.style.height = Length.Percent(Mathf.Lerp(startBot, botPct, t));
            });
        }

        private static IEnumerator Animate(float seconds, Action<float> step)
        {
            float t = 0f;
            while (t < 1f)
            {
                t = Mathf.Min(1f, t + Time.unscaledDeltaTime / Mathf.Max(0.01f, seconds));
                step(Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
        }

        private static bool AdvancePressed()
        {
            var k = Keyboard.current;
            return k != null && (k.enterKey.wasPressedThisFrame || k.eKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame);
        }

        private VisualElement MakeBar(bool top)
        {
            var b = MakeBox(rootContainer);
            b.style.position = Position.Absolute;
            b.style.left = 0;
            b.style.right = 0;
            if (top) b.style.top = 0; else b.style.bottom = 0;
            b.style.height = Length.Percent(0f);
            b.style.backgroundColor = new Color(0.02f, 0.03f, 0.05f, 0.96f);
            return b;
        }

        private static VisualElement MakeFill(VisualElement parent)
        {
            var e = MakeBox(parent);
            e.style.position = Position.Absolute;
            e.style.left = 0;
            e.style.right = 0;
            e.style.top = 0;
            e.style.bottom = 0;
            return e;
        }

        private static VisualElement MakeBox(VisualElement parent)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            parent.Add(e);
            return e;
        }

        private Label MakeText(VisualElement parent, string text, int size, Color color, bool display)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            l.style.fontSize = size;
            l.style.color = color;
            l.style.textShadow = new TextShadow { offset = new Vector2(0f, 2f), blurRadius = 4f, color = new Color(0f, 0f, 0f, 0.8f) };
            if (display && displayFont) l.style.unityFontDefinition = FontDefinition.FromSDFFont(displayFont);
            parent.Add(l);
            return l;
        }

        private static void Show(VisualElement e, bool visible)
        {
            if (e != null) e.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

    }
}
