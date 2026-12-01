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
    public sealed class FestivalFlowController : MonoBehaviour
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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            Active = null;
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
            StageCrowdForArrival(instant: true);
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

        // =====================================================================
        // TAHAP 2 — SAMBUTAN PEMBUKA BU RATNA (CINEMATIC DIALOGUE)
        // =====================================================================

        private IEnumerator RunOpeningSpeechSequence()
        {
            BeginSequence();
            StageVerandaForSpeech();
            StageCrowdForSpeech(instant: false);
            yield return new WaitForSecondsRealtime(0.25f);

            MoveCamera(new Vector3(-1.35f, 11.4f, 5.2f), new Vector3(0.05f, 1.85f, 16.5f), orthoSize: 4.35f, duration: 1.45f);
            yield return ShowBars(4.8f, 0f, 0.55f);

            PlayActorAnim(buRatnaAnimator, "Talk", 0.78f);
            PlayActorAnim(mcAnimator, "Idle", 1.0f);

            var lines = new (string speaker, Color col, Texture2D tex, string text, int shot, bool clap, bool sparkles)[]
            {
                ("Bu Ratna · Kepala Desa", BuRatnaPink, buRatnaSenang,
                    "Selamat malam, warga Desa Lembayung tercinta! Akhirnya, malam Festival Bahari yang kita nantikan tiba juga.",
                    0, false, false),
                ("Bu Ratna · Kepala Desa", BuRatnaPink, buRatnaRamah,
                    "Beberapa waktu lalu, badai hampir memadamkan sinar desa, kebun, dermaga, hingga terumbu karang di pesisir kita.",
                    1, false, false),
                ("Bu Ratna · Kepala Desa", BuRatnaPink, buRatnaBangga,
                    "Namun berkat gotong royong kita semua—dan kerja keras Sagara yang pulang merawat pulau ini sepenuh hati—Lembayung kembali bersinar!",
                    2, true, true),
                ("Bu Ratna · Kepala Desa", BuRatnaPink, buRatnaSenang,
                    "Malam ini, mari kita rayakan kebersamaan! Ikan bakar segar Pak Darma sudah siap di sisi kiri alun-alun, dan minuman dingin menunggu di sisi kanan.",
                    3, true, false),
                ("Bu Ratna · Kepala Desa", BuRatnaPink, buRatnaRamah,
                    "Ayo, Sagara—bantu Pak Darma membakar ikan dulu, lalu kita nikmati hidangan malam hangat bersama seluruh warga!",
                    0, false, false),
            };

            yield return ShowCinematicSpeechLines(lines);

            SetAllCrowdClapping(false);
            PlayActorAnim(buRatnaAnimator, "Idle", 1.0f);
            yield return ShowBars(0f, 0f, 0.45f);

            StageCrowdForFestivalActivities(instant: false);
            PlacePlayer(new Vector3(0.0f, GroundY, 13.4f), 180f);
            CurrentStage = FestivalStage.BakarIkanPakDarma;
            EndSequence(restoreCamera: true);

            if (villageHud)
            {
                villageHud.ShowNotice("Sambutan selesai! Bantu Pak Darma membakar ikan di sisi kiri alun-alun.", 4.2f);
            }
        }

        // =====================================================================
        // TAHAP 3 — BAKAR IKAN BERSAMA PAK DARMA (NORMAL DIALOGUE + CLAY MINIGAME)
        // =====================================================================

        private IEnumerator RunGrillStageSequence()
        {
            BeginSequence();
            Vector3 gPos = grillStation ? grillStation.position : new Vector3(-8.5f, GroundY, 0.4f);

            PlacePlayer(gPos + new Vector3(1.55f, 0f, -0.55f), 285f);
            if (pakDarmaTransform)
            {
                var agent = pakDarmaTransform.GetComponent<FestivalCrowdAgent>();
                if (agent) agent.CommandStage(gPos + new Vector3(1.55f, 0f, 0.72f), 255f, CrowdActivity.TendStall, instant: true);
            }

            // Kamera fokus hangat ke lapak panggangan (tanpa letterbox sinematik karena ini dialog & aktivitas normal!)
            MoveCamera(gPos + new Vector3(5.4f, 6.0f, -5.8f), gPos + new Vector3(0.30f, 1.15f, 0.05f), orthoSize: 3.75f, duration: 1.0f);
            yield return new WaitForSecondsRealtime(0.22f);

            // STYLE A: Normal Dialogue (Panel Krem Dermaga + PakDarma-Nameplate + Potret Terjangkar Rapi!)
            var intro = new (string name, string role, Texture2D tagTex, Color tagFallback, Color outlineCol, Texture2D portrait, string text)[]
            {
                ("Pak Darma", "Nelayan Pesisir", normalPakDarmaNameTagTex, new Color(0.14f, 0.34f, 0.48f), new Color(0.06f, 0.16f, 0.26f),
                    pakDarmaHappy,
                    "Wah, akhirnya kamu mampir juga, Nak! Tiga ekor ikan segar tangkapan dermaga tadi baru saja kutaruh di atas bara."),
                ("Pak Darma", "Nelayan Pesisir", normalPakDarmaNameTagTex, new Color(0.14f, 0.34f, 0.48f), new Color(0.06f, 0.16f, 0.26f),
                    pakDarmaNeutral ? pakDarmaNeutral : pakDarmaHappy,
                    "Ayo bantu aku membaliknya tepat saat penanda berada di zona bara keemasan—biar matang merata dan harum semerbak!"),
            };
            yield return ShowNormalDialogueLines(intro);

            // Jalankan aktivitas interaktif bakar ikan dengan UI kayu-arang gelap hangat yang diperhalus (mekanik 100% dipertahankan!)
            bool done = false;
            yield return grillActivity.RunGrillSequence(grillStation, playerMovement ? playerMovement.transform : null, mcAnimator, () => done = true);
            while (!done) yield return null;

            var outro = new (string name, string role, Texture2D tagTex, Color tagFallback, Color outlineCol, Texture2D portrait, string text)[]
            {
                ("Pak Darma", "Nelayan Pesisir", normalPakDarmaNameTagTex, new Color(0.14f, 0.34f, 0.48f), new Color(0.06f, 0.16f, 0.26f),
                    pakDarmaHappy,
                    "Mantap sekali! Aromanya sampai ke Balai Desa! Sekarang ambil Es Kelapa Muda segar di lapak Bu Sari di sisi kanan, ya!"),
            };
            yield return ShowNormalDialogueLines(outro);

            PlayActorAnim(mcAnimator, "Idle", 1.0f);
            PlacePlayer(gPos + new Vector3(2.35f, 0f, -0.3f), 90f);
            CurrentStage = FestivalStage.HidanganDanMinuman;
            EndSequence(restoreCamera: true);

            if (villageHud)
            {
                villageHud.ShowNotice("Ikan bakar matang sempurna! Ambil Es Kelapa Muda di sisi kanan alun-alun.", 4.2f);
            }
        }

        // =====================================================================
        // TAHAP 4 — HIDANGAN & MINUMAN (NORMAL DIALOGUE)
        // =====================================================================

        private IEnumerator RunDrinkPickupSequence()
        {
            BeginSequence();
            Vector3 dPos = drinkStation ? drinkStation.position : new Vector3(8.5f, GroundY, 0.4f);

            PlacePlayer(dPos + new Vector3(-1.65f, 0f, -0.25f), 82f);
            if (buSariTransform)
            {
                var agent = buSariTransform.GetComponent<FestivalCrowdAgent>();
                if (agent) agent.CommandStage(dPos + new Vector3(-1.55f, 0f, 0.85f), 110f, CrowdActivity.TendStall, instant: true);
            }

            MoveCamera(dPos + new Vector3(-5.4f, 6.0f, -5.8f), dPos + new Vector3(-0.30f, 1.15f, 0.05f), orthoSize: 3.75f, duration: 0.95f);
            yield return new WaitForSecondsRealtime(0.20f);

            // STYLE A: Normal Dialogue (tanpa letterbox sinematik, dengan potret 2D asli Bu Sari!)
            var lines = new (string name, string role, Texture2D tagTex, Color tagFallback, Color outlineCol, Texture2D portrait, string text)[]
            {
                ("Bu Sari", "Warga Desa", normalBuRatnaNameTagTex, new Color(0.76f, 0.34f, 0.28f), new Color(0.42f, 0.14f, 0.10f),
                    buSariHappy ? buSariHappy : buSariNeutral,
                    "Ini dia Es Kelapa Muda segar khusus untuk pahlawan Desa Lembayung! Dingin dan manis, pas sekali menemani ikan bakar hangat Pak Darma."),
                ("Sagara", "Pendatang yang Pulang", normalPakDarmaNameTagTex, new Color(0.18f, 0.42f, 0.48f), new Color(0.08f, 0.20f, 0.26f),
                    mcHappy,
                    "Terima kasih banyak, Bu Sari! Baunya segar sekali—aku langsung bawa ke meja makan selatan bersama warga!"),
            };
            PlayActorAnim(mcAnimator, "Talk", 1.0f);
            yield return ShowNormalDialogueLines(lines);

            DermagaUiAudio.PlayClingSparkle(1.06f);
            PlayActorAnim(mcAnimator, "Idle", 1.0f);
            PlacePlayer(dPos + new Vector3(-2.35f, 0f, -0.4f), 220f);
            CurrentStage = FestivalStage.GabungMejaMakan;
            EndSequence(restoreCamera: true);

            if (villageHud)
            {
                villageHud.ShowNotice("Es Kelapa Muda diambil! Gabung bersama warga di meja makan selatan.", 4.2f);
            }
        }

        // =====================================================================
        // TAHAP 5 — MALAM KEBERSAMAAN (SINEMATIK 3D IN-ENGINE HIDUP)
        // =====================================================================

        private IEnumerator RunMalamKebersamaanSequence()
        {
            BeginSequence();
            SpawnCelebrationSparkles();

            StageCrowdForCelebration();
            yield return ShowBars(5.5f, 5.5f, 0.65f);

            Show(captionStage, true);
            captionStage.style.opacity = 0f;

            Vector3 dPos = diningArea ? diningArea.position : new Vector3(-0.6f, GroundY, -8.3f);
            Vector3 gPos = grillStation ? grillStation.position : new Vector3(-8.5f, GroundY, 0.4f);
            Vector3 bPos = drinkStation ? drinkStation.position : new Vector3(8.5f, GroundY, 0.4f);

            var shots = new (Vector3 startPos, Vector3 endPos, Vector3 lookA, Vector3 lookB, float fov, float dur, string eyebrow, string body)[]
            {
                (
                    dPos + new Vector3(-8.5f, 4.8f, -8.2f),
                    dPos + new Vector3(6.8f, 5.4f, -8.8f),
                    dPos + new Vector3(-2.4f, 1.1f, 0.2f),
                    dPos + new Vector3(1.4f, 1.1f, 0.0f),
                    39f, 5.4f,
                    "MALAM KEBERSAMAAN",
                    "Tawa hangat mengalir di meja makan bersama, ditemani aroma ikan bakar dan segarnya kelapa muda."
                ),
                (
                    gPos + new Vector3(7.2f, 4.5f, -6.2f),
                    gPos + new Vector3(7.8f, 5.6f, 4.4f),
                    gPos + new Vector3(0.4f, 1.15f, 0.0f),
                    gPos + new Vector3(0.8f, 1.25f, 0.4f),
                    38f, 5.0f,
                    "BERKAH PESISIR PULAU SAGARA",
                    "Dari dermaga dan karang yang kembali hidup, laut mempersembahkan berkah terbaiknya malam ini."
                ),
                (
                    bPos + new Vector3(-8.0f, 5.4f, -6.8f),
                    new Vector3(1.5f, 7.2f, -10.0f),
                    bPos + new Vector3(-0.5f, 1.2f, 0.0f),
                    new Vector3(0.0f, 1.8f, 2.0f),
                    40f, 5.0f,
                    "CAHAYA DI ALUN-ALUN LEMBAYUNG",
                    "Setiap lentera hangat dan bendera yang berkibar menjadi saksi persatuan seluruh warga desa."
                ),
                (
                    new Vector3(-11.0f, 11.2f, -14.2f),
                    new Vector3(5.2f, 14.0f, -16.0f),
                    new Vector3(0.0f, 1.8f, 6.5f),
                    new Vector3(0.0f, 2.4f, 12.5f),
                    41f, 5.4f,
                    "RUMAH YANG KITA JAGA BERSAMA",
                    "Semua kerja keras terasa terbayar lunas. Kini, Bu Ratna menunggumu di teras Balai Desa."
                ),
            };

            Camera cam = Camera.main;
            if (cam) cam.orthographic = false;

            for (int i = 0; i < shots.Length; i++)
            {
                var s = shots[i];
                captionEyebrow.text = s.eyebrow;
                captionBody.text = s.body;
                captionHint.style.opacity = 0.72f;

                float elapsed = 0f;
                bool skipped = false;
                while (elapsed < s.dur && !skipped)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float u = Mathf.Clamp01(elapsed / s.dur);
                    float e = Mathf.SmoothStep(0f, 1f, u);

                    if (cam)
                    {
                        cam.fieldOfView = s.fov;
                        Vector3 p = Vector3.Lerp(s.startPos, s.endPos, e);
                        Vector3 l = Vector3.Lerp(s.lookA, s.lookB, e);
                        cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(l - p, Vector3.up));
                    }

                    float alpha = Mathf.Min(Mathf.Clamp01(elapsed / 0.65f), Mathf.Clamp01((s.dur - elapsed) / 0.55f));
                    captionStage.style.opacity = alpha;

                    if (elapsed > 0.7f && AdvancePressed()) skipped = true;
                    yield return null;
                }
            }

            captionStage.style.opacity = 0f;
            Show(captionStage, false);
            yield return ShowBars(0f, 0f, 0.55f);

            StageCrowdForPreClosing(instant: true);
            PlacePlayer(new Vector3(0.0f, GroundY, 12.2f), 0f);
            PlayActorAnim(mcAnimator, "Idle", 1.0f);
            CurrentStage = FestivalStage.SebuahAwalBaru;
            EndSequence(restoreCamera: true);

            if (villageHud)
            {
                villageHud.ShowNotice("Malam yang hangat! Temui Bu Ratna di teras Balai Desa untuk penutup.", 4.4f);
            }
        }

        // =====================================================================
        // TAHAP 6 — SEBUAH AWAL BARU (CINEMATIC DIALOGUE: BU RATNA + MC)
        // =====================================================================

        private IEnumerator RunClosingSpeechSequence()
        {
            BeginSequence();
            StageVerandaForSpeech();
            StageCrowdForSpeech(instant: false);
            SpawnCelebrationSparkles();
            yield return new WaitForSecondsRealtime(0.25f);

            MoveCamera(new Vector3(-1.35f, 11.4f, 5.2f), new Vector3(0.05f, 1.85f, 16.5f), orthoSize: 4.35f, duration: 1.45f);
            yield return ShowBars(4.8f, 0f, 0.55f);

            PlayActorAnim(buRatnaAnimator, "Talk", 0.76f);
            PlayActorAnim(mcAnimator, "Idle", 1.0f);

            var closingLines = new (string speaker, Color col, Texture2D tex, string text, int shot, bool clap, bool sparkles)[]
            {
                ("Bu Ratna · Kepala Desa", BuRatnaPink, buRatnaRamah,
                    "Sagara, terima kasih telah meluangkan malam yang begitu hangat bersama seluruh warga Desa Lembayung.",
                    0, false, false),
                ("Bu Ratna · Kepala Desa", BuRatnaPink, buRatnaSerius ? buRatnaSerius : buRatnaRamah,
                    "Malam ini bukanlah akhir cerita kita. Laut, hutan bakau, kebun, dan desa ini adalah amanah yang harus terus kita jaga setiap hari.",
                    1, false, false),
                ("Bu Ratna · Kepala Desa", BuRatnaPink, buRatnaBangga,
                    "Melihat anak muda sepertimu pulang dan peduli, hati kami semua penuh harapan baru untuk masa depan Pulau Sagara.",
                    2, false, false),
                ("Bu Ratna · Kepala Desa", BuRatnaPink, buRatnaSenang,
                    "Pintu Desa Lembayung selalu terbuka untukmu. Mari kita melangkah menuju sebuah awal yang baru—bersama-sama!",
                    3, true, true),
            };

            yield return ShowCinematicSpeechLines(closingLines);

            PlayActorAnim(buRatnaAnimator, "Idle", 1.0f);
            PlayActorAnim(mcAnimator, "Talk", 1.0f);
            SetAllCrowdClapping(false);

            var mcLines = new (string speaker, Color col, Texture2D tex, string text, int shot, bool clap, bool sparkles)[]
            {
                ("Sagara", McGold, mcNeutral,
                    "Awalnya, aku hanya ingin kembali ke tempat yang pernah kusebut rumah. Namun perjalanan ini mengajariku makna merawat dan menjaga bersama.",
                    2, false, false),
                ("Sagara", McGold, mcHappy,
                    "Mulai malam ini, di sinilah aku ingin memulai cerita baruku—bersama Desa Lembayung.",
                    3, true, true),
            };

            yield return ShowCinematicSpeechLines(mcLines, celebrateLastWithMcVictory: true);

            // Return MC & Bu Ratna cleanly to calm Idle (stops looping Victory/Talk gesture during ending & credits!)
            if (mcAnimator) mcAnimator.SetBool("isWalking", false);
            PlayActorAnim(mcAnimator, "Idle", 1.0f);
            PlayActorAnim(buRatnaAnimator, "Idle", 1.0f);
            SetAllCrowdClapping(false);

            StageCrowdForEndingLinger();
            yield return ShowBars(0f, 0f, 0.55f);

            CurrentStage = FestivalStage.EndingDanKredit;
            if (festivalEnding)
            {
                festivalEnding.StartInEngineEnding();
            }
        }

        // =====================================================================
        // STYLE A: NORMAL DIALOGUE RUNNER (GAYA ASLI DERMAGA / STORY OF SEASONS)
        // =====================================================================

        private IEnumerator ShowNormalDialogueLines(
            (string name, string role, Texture2D tagTex, Color tagFallback, Color outlineCol, Texture2D portrait, string text)[] lines)
        {
            Show(normalStage, true);
            normalStage.style.opacity = 0f;
            ApplyNormalLineVisual(lines[0]);
            normalTextLabel.text = string.Empty;
            normalNextMark.style.opacity = 0f;

            yield return Animate(0.24f, t => normalStage.style.opacity = t);

            for (int i = 0; i < lines.Length; i++)
            {
                if (i > 0) ApplyNormalLineVisual(lines[i]);
                normalNextMark.style.opacity = 0f;
                yield return TypeLabel(normalTextLabel, lines[i].text);
                normalNextMark.style.opacity = 1f;
                yield return WaitForAdvance(6.5f);
            }

            yield return Animate(0.22f, t => normalStage.style.opacity = 1f - t);
            activeNormalPortrait = null;
            Show(normalStage, false);
        }

        private void ApplyNormalLineVisual(
            (string name, string role, Texture2D tagTex, Color tagFallback, Color outlineCol, Texture2D portrait, string text) line)
        {
            normalNameLabel.text = line.name;
            normalNameLabel.style.unityTextOutlineColor = line.outlineCol;
            normalRoleLabel.text = line.role;
            normalRoleLabel.style.display = string.IsNullOrEmpty(line.role) ? DisplayStyle.None : DisplayStyle.Flex;

            if (line.tagTex != null)
            {
                normalNameTag.style.backgroundImage = new StyleBackground(line.tagTex);
                normalNameTag.style.backgroundColor = Color.clear;
                normalNameTag.style.unitySliceLeft = 40;
                normalNameTag.style.unitySliceRight = 40;
                normalNameTag.style.unitySliceTop = 0;
                normalNameTag.style.unitySliceBottom = 0;
                normalNameTag.style.borderTopWidth = 0;
                normalNameTag.style.borderBottomWidth = 0;
                normalNameTag.style.borderLeftWidth = 0;
                normalNameTag.style.borderRightWidth = 0;
            }
            else
            {
                normalNameTag.style.backgroundImage = StyleKeyword.None;
                normalNameTag.style.backgroundColor = line.tagFallback;
                normalNameTag.style.borderTopLeftRadius = 26;
                normalNameTag.style.borderTopRightRadius = 26;
                normalNameTag.style.borderBottomLeftRadius = 26;
                normalNameTag.style.borderBottomRightRadius = 26;
                normalNameTag.style.borderTopWidth = 3;
                normalNameTag.style.borderBottomWidth = 3;
                normalNameTag.style.borderLeftWidth = 3;
                normalNameTag.style.borderRightWidth = 3;
                normalNameTag.style.borderTopColor = Color.white;
                normalNameTag.style.borderBottomColor = Color.white;
                normalNameTag.style.borderLeftColor = Color.white;
                normalNameTag.style.borderRightColor = Color.white;
            }

            activeNormalPortrait = line.portrait;
            float viewH = rootContainer != null && rootContainer.layout.height > 10f ? rootContainer.layout.height : 720f;
            PortraitFramingUtility.ApplyNormalDialoguePortrait(normalPortraitImage, activeNormalPortrait, viewH, 0.28f, 4.2f);
        }

        // =====================================================================
        // STYLE B: CINEMATIC DIALOGUE RUNNER (PIDATO BU RATNA & MC)
        // =====================================================================

        private IEnumerator ShowCinematicSpeechLines(
            (string speaker, Color col, Texture2D tex, string text, int shot, bool clap, bool sparkles)[] lines,
            bool celebrateLastWithMcVictory = false)
        {
            Show(speechStage, true);
            speechStage.style.opacity = 0f;
            ApplyCinematicLineVisual(lines[0].speaker, lines[0].col, lines[0].tex, animatePop: false);
            bodyLabel.text = string.Empty;
            hintRow.style.opacity = 0f;

            yield return Animate(0.38f, t =>
            {
                speechStage.style.opacity = t;
                portraitImage.style.translate = new Translate((1f - t) * -22f, 0f, 0f);
            });

            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                if (i > 0) ApplyCinematicLineVisual(line.speaker, line.col, line.tex, animatePop: true);
                if (line.shot >= 0) StartSpeechCameraShot(line.shot);
                if (line.clap) SetAllCrowdClapping(true);
                if (line.sparkles) SpawnCelebrationSparkles();

                if (celebrateLastWithMcVictory && i == lines.Length - 1)
                {
                    PlayActorAnim(mcAnimator, "Victory", 1.0f);
                }

                hintRow.style.opacity = 0f;
                yield return TypeLabel(bodyLabel, line.text);
                hintRow.style.opacity = 0.94f;
                yield return WaitForAdvance(5.4f);
            }

            yield return Animate(0.35f, t => speechStage.style.opacity = 1f - t);
            activeCinematicPortrait = null;
            Show(speechStage, false);
        }

        private void ApplyCinematicLineVisual(string speaker, Color accentColor, Texture2D tex, bool animatePop)
        {
            speakerLabel.text = speaker;
            speakerLabel.style.color = accentColor;
            speakerRule.style.backgroundColor = new Color(accentColor.r, accentColor.g, accentColor.b, 0.55f);

            bool changed = activeCinematicPortrait != tex;
            activeCinematicPortrait = tex;
            float viewH = rootContainer != null && rootContainer.layout.height > 10f ? rootContainer.layout.height : 720f;
            PortraitFramingUtility.ApplyCinematicPortrait(portraitImage, activeCinematicPortrait, viewH, 0.63f, 2.6f);

            bool hasTex = tex != null;
            dialogueBox.style.left = Length.Percent(hasTex ? 31.5f : 10f);

            // Subtle horizontal/scale settle only (NEVER lifting off bottom viewport edge!)
            if (animatePop && changed && hasTex)
            {
                if (portraitPopRoutine != null) StopCoroutine(portraitPopRoutine);
                portraitPopRoutine = StartCoroutine(Animate(0.24f, t =>
                {
                    float s = 1f + Mathf.Sin(t * Mathf.PI) * 0.025f;
                    portraitImage.style.scale = new Scale(new Vector3(s, s, 1f));
                    portraitImage.style.translate = new Translate(0f, 0f, 0f);
                }));
            }
        }

        private void RefreshResponsivePortraits()
        {
            if (rootContainer == null || rootContainer.layout.height <= 10f) return;
            float viewH = rootContainer.layout.height;
            if (activeCinematicPortrait != null && speechStage != null && speechStage.style.display == DisplayStyle.Flex)
            {
                PortraitFramingUtility.ApplyCinematicPortrait(portraitImage, activeCinematicPortrait, viewH, 0.63f, 2.6f);
            }
            if (activeNormalPortrait != null && normalStage != null && normalStage.style.display == DisplayStyle.Flex)
            {
                PortraitFramingUtility.ApplyNormalDialoguePortrait(normalPortraitImage, activeNormalPortrait, viewH, 0.28f, 4.2f);
            }
        }

        private void StartSpeechCameraShot(int shot)
        {
            switch (shot)
            {
                case 0:
                    MoveCamera(new Vector3(-1.35f, 11.4f, 5.2f), new Vector3(0.05f, 1.85f, 16.5f), 4.35f, 1.55f);
                    break;
                case 1:
                    MoveCamera(new Vector3(-2.6f, 12.2f, -2.5f), new Vector3(0.0f, 1.25f, 11.5f), 5.45f, 2.3f);
                    break;
                case 2:
                    MoveCamera(new Vector3(-1.9f, 15.6f, -3.2f), new Vector3(0.0f, 1.55f, 12.8f), 6.95f, 2.6f);
                    break;
                default:
                    MoveCamera(new Vector3(2.2f, 13.8f, -1.8f), new Vector3(0.0f, 1.65f, 13.5f), 6.2f, 2.5f);
                    break;
            }
        }

        private void MoveCamera(Vector3 targetPos, Vector3 lookTarget, float orthoSize, float duration)
        {
            if (cameraRoutine != null) StopCoroutine(cameraRoutine);
            cameraRoutine = StartCoroutine(MoveCameraRoutine(targetPos, lookTarget, orthoSize, duration));
        }

        private IEnumerator MoveCameraRoutine(Vector3 targetPos, Vector3 lookTarget, float orthoSize, float duration)
        {
            Camera cam = Camera.main;
            if (!cam) yield break;
            cam.orthographic = true;

            Vector3 startPos = cam.transform.position;
            Quaternion startRot = cam.transform.rotation;
            Quaternion endRot = Quaternion.LookRotation(lookTarget - targetPos, Vector3.up);
            float startOrtho = cam.orthographicSize;

            float t = 0f;
            while (t < 1f && cam)
            {
                t = Mathf.Min(1f, t + Time.unscaledDeltaTime / Mathf.Max(0.05f, duration));
                float e = Mathf.SmoothStep(0f, 1f, t);
                cam.transform.SetPositionAndRotation(Vector3.Lerp(startPos, targetPos, e), Quaternion.Slerp(startRot, endRot, e));
                cam.orthographicSize = Mathf.Lerp(startOrtho, orthoSize, e);
                yield return null;
            }
        }

        // =====================================================================
        // KOREOGRAFI 3 WARGA PLAZA UNIK (PAK DARMA, BU SARI, KAK NAYA — 0 KLON!)
        // =====================================================================

        private void StageVerandaForSpeech()
        {
            PlacePlayer(new Vector3(-0.92f, TerraceY, 16.45f), 180f);
            if (buRatnaTransform)
            {
                buRatnaTransform.SetPositionAndRotation(new Vector3(0.78f, TerraceY, 16.82f), Quaternion.Euler(0f, 180f, 0f));
            }
        }

        private void StageCrowdForArrival(bool instant)
        {
            Vector3 gPos = grillStation ? grillStation.position : new Vector3(-8.5f, GroundY, 0.4f);
            Vector3 dPos = drinkStation ? drinkStation.position : new Vector3(8.5f, GroundY, 0.4f);

            var plan = new (Vector3 pos, float yaw, CrowdActivity act, Vector3? patrol)[]
            {
                // 0: Pak Darma — menyiapkan bara panggangan ikan di sisi kiri
                (gPos + new Vector3(1.55f, 0f, 0.72f), 255f, CrowdActivity.TendStall, null),
                // 1: Bu Sari — menyiapkan Es Kelapa Muda di lapak kanan
                (dPos + new Vector3(-1.55f, 0f, 0.72f), 105f, CrowdActivity.TendStall, null),
                // 2: Kak Naya — berjalan santai menikmati suasana alun-alun & meja makan
                (new Vector3(-2.6f, GroundY, -5.8f), 40f, CrowdActivity.Stroll, new Vector3(3.4f, GroundY, -4.8f)),
            };

            ApplyCrowdPlan(plan, instant);
        }

        private void StageCrowdForSpeech(bool instant)
        {
            // Ketiga warga unik berkumpul hangat di ruang terbuka depan tangga Balai Desa (bebas dari pot bunga!)
            var plan = new (Vector3 pos, float yaw, CrowdActivity act, Vector3? patrol)[]
            {
                (new Vector3(-2.45f, GroundY, 11.15f), 14f, CrowdActivity.ListenSpeech, null),
                (new Vector3( 2.45f, GroundY, 11.20f), 346f, CrowdActivity.ListenSpeech, null),
                (new Vector3( 0.10f, GroundY, 10.45f), 358f, CrowdActivity.ListenSpeech, null),
            };

            ApplyCrowdPlan(plan, instant);
        }

        private void StageCrowdForFestivalActivities(bool instant)
        {
            Vector3 gPos = grillStation ? grillStation.position : new Vector3(-8.5f, GroundY, 0.4f);
            Vector3 dPos = drinkStation ? drinkStation.position : new Vector3(8.5f, GroundY, 0.4f);

            var plan = new (Vector3 pos, float yaw, CrowdActivity act, Vector3? patrol)[]
            {
                (gPos + new Vector3(1.55f, 0f, 0.72f), 255f, CrowdActivity.TendStall, null),
                (dPos + new Vector3(-1.55f, 0f, 0.72f), 105f, CrowdActivity.TendStall, null),
                (new Vector3(-2.55f, GroundY, -7.05f), 175f, CrowdActivity.Dine, null),
            };

            ApplyCrowdPlan(plan, instant);
        }

        private void StageCrowdForCelebration()
        {
            Vector3 gPos = grillStation ? grillStation.position : new Vector3(-8.5f, GroundY, 0.4f);
            Vector3 dPos = drinkStation ? drinkStation.position : new Vector3(8.5f, GroundY, 0.4f);

            PlacePlayer(new Vector3(-4.25f, GroundY, -6.95f), 165f);
            PlayActorAnim(mcAnimator, "Talk", 0.88f);

            if (buRatnaTransform)
            {
                buRatnaTransform.SetPositionAndRotation(new Vector3(0.45f, TerraceY, 16.60f), Quaternion.Euler(0f, 180f, 0f));
                PlayActorAnim(buRatnaAnimator, "Idle", 1.0f);
            }

            var plan = new (Vector3 pos, float yaw, CrowdActivity act, Vector3? patrol)[]
            {
                // Pak Darma memanggang ikan segar di lapak kiri
                (gPos + new Vector3(1.55f, 0f, 0.72f), 255f, CrowdActivity.TendStall, null),
                // Bu Sari meracik kelapa muda & menyapa di lapak kanan
                (dPos + new Vector3(-1.55f, 0f, 0.72f), 105f, CrowdActivity.TendStall, null),
                // Kak Naya duduk/berbincang hangat bersama MC di meja makan selatan
                (new Vector3(-2.95f, GroundY, -7.05f), 205f, CrowdActivity.Dine, null),
            };

            ApplyCrowdPlan(plan, instant: true);
        }

        private void StageCrowdForPreClosing(bool instant)
        {
            var plan = new (Vector3 pos, float yaw, CrowdActivity act, Vector3? patrol)[]
            {
                (new Vector3(-3.6f, GroundY, 7.6f), 28f, CrowdActivity.IdleChat, null),
                (new Vector3( 3.6f, GroundY, 7.6f), 332f, CrowdActivity.IdleChat, null),
                (new Vector3(-1.2f, GroundY, 8.8f), 8f, CrowdActivity.IdleChat, null),
            };

            ApplyCrowdPlan(plan, instant);
        }

        private void StageCrowdForEndingLinger()
        {
            StageCrowdForFestivalActivities(instant: false);
            SetAllCrowdClapping(false);
        }

        private void ApplyCrowdPlan((Vector3 pos, float yaw, CrowdActivity act, Vector3? patrol)[] plan, bool instant)
        {
            if (crowdAgents == null) return;
            for (int i = 0; i < crowdAgents.Length && i < plan.Length; i++)
            {
                if (!crowdAgents[i]) continue;
                var p = plan[i];
                crowdAgents[i].CommandStage(p.pos, p.yaw, p.act, instant, p.patrol);
            }
        }

        private void SetAllCrowdClapping(bool clapping)
        {
            if (crowdAgents == null) return;
            for (int i = 0; i < crowdAgents.Length; i++)
            {
                if (crowdAgents[i]) crowdAgents[i].SetClapping(clapping);
            }
        }

        // =====================================================================
        // KONTROL LOCK GAMEPLAY & PEMULIHAN KAMERA
        // =====================================================================

        private void BeginSequence()
        {
            IsSequenceActive = true;
            AutoBindMissingReferences();

            if (playerMovement)
            {
                playerMovement.enabled = false;
                if (mcAnimator) mcAnimator.SetBool("isWalking", false);
            }

            if (playerNpc) playerNpc.enabled = false;
            if (playerBoard) playerBoard.enabled = false;

            Camera cam = Camera.main;
            if (cam)
            {
                var follow = cam.GetComponent<PlayerCameraFollow>();
                if (follow) follow.enabled = false;
                var pres = cam.GetComponent<DermagaCameraPresentation>();
                if (pres) pres.enabled = false;

                if (!savedGameplayCam)
                {
                    savedGameplayCam = true;
                    savedCamOrtho = cam.orthographic;
                    savedCamOrthoSize = cam.orthographicSize;
                    savedCamFov = cam.fieldOfView;
                    savedCamPos = cam.transform.position;
                    savedCamRot = cam.transform.rotation;
                }
            }
        }

        private void EndSequence(bool restoreCamera)
        {
            if (cameraRoutine != null)
            {
                StopCoroutine(cameraRoutine);
                cameraRoutine = null;
            }

            if (restoreCamera)
            {
                Camera cam = Camera.main;
                if (cam)
                {
                    if (savedGameplayCam)
                    {
                        cam.orthographic = savedCamOrtho;
                        cam.orthographicSize = savedCamOrthoSize;
                        cam.fieldOfView = savedCamFov;
                        cam.transform.rotation = savedCamRot;
                    }
                    var follow = cam.GetComponent<PlayerCameraFollow>();
                    if (follow)
                    {
                        follow.enabled = true;
                        follow.RestoreGameplayCamera(snapPosition: false, resetZoomToDefault: false);
                    }
                    var pres = cam.GetComponent<DermagaCameraPresentation>();
                    if (pres) pres.enabled = true;
                }
            }

            if (playerMovement) playerMovement.enabled = true;
            if (playerNpc) playerNpc.enabled = true;
            if (playerBoard) playerBoard.enabled = true;
            IsSequenceActive = false;
        }

        private void PlacePlayer(Vector3 pos, float yaw)
        {
            if (!playerMovement) return;
            var cc = playerMovement.GetComponent<CharacterController>();
            if (cc) cc.enabled = false;
            playerMovement.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            if (cc) cc.enabled = true;
            Physics.SyncTransforms();
        }

        private static void PlayActorAnim(Animator anim, string stateName, float speed)
        {
            if (!anim) return;
            int hash = Animator.StringToHash(stateName);
            if (anim.HasState(0, hash))
            {
                anim.CrossFadeInFixedTime(hash, 0.22f, 0);
                anim.speed = speed;
            }
        }

        private void SpawnCelebrationSparkles()
        {
            if (celebrationSparkles != null) return;
            celebrationSparkles = new GameObject("_FestivalCelebrationSparkles");
            celebrationSparkles.transform.position = new Vector3(0f, 1.3f, 5.0f);
            var ps = celebrationSparkles.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.6f, 5.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 0.85f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.30f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 0.90f, 0.50f, 0.72f),
                new Color(1f, 0.76f, 0.40f, 0.62f));
            main.gravityModifier = -0.05f;
            main.maxParticles = 70;
            var em = ps.emission;
            em.rateOverTime = 11f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(20f, 1.4f, 22f);
            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.92f, 0.58f), 0f), new GradientColorKey(new Color(1f, 0.78f, 0.42f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.8f, 0.25f), new GradientAlphaKey(0.65f, 0.72f), new GradientAlphaKey(0f, 1f) });
            colOverLife.color = grad;

            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = CreateSoftGlowParticleMaterial(new Color(1f, 0.90f, 0.55f, 1f));
            ps.Play();
        }

        internal static Material CreateSoftGlowParticleMaterial(Color baseColor)
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = r >= 1f ? 0f : Mathf.Pow(1f - r, 2.4f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();

            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var mat = new Material(sh);
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", baseColor);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 2f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;
            return mat;
        }

        // =====================================================================
        // PEMBANGUNAN UI (CINEMATIC DIALOGUE + NORMAL DIALOGUE + CAPTIONS + GRILL)
        // =====================================================================

        private void BuildUi()
        {
            rootContainer = new VisualElement { name = "FestivalFlowRoot", pickingMode = PickingMode.Ignore };
            rootContainer.StretchToParentSize();
            if (bodyFont) rootContainer.style.unityFontDefinition = FontDefinition.FromSDFFont(bodyFont);
            rootContainer.RegisterCallback<GeometryChangedEvent>(_ => RefreshResponsivePortraits());

            barTop = MakeBar(true);
            barBottom = MakeBar(false);

            BuildCinematicDialogueUi();
            BuildNormalDialogueUi();
            BuildMalamKebersamaanCaptionUi();

            grillActivity.BuildOverlay(rootContainer, displayFont, bodyFont);

            Show(speechStage, false);
            Show(normalStage, false);
            Show(captionStage, false);
        }

        private void BuildCinematicDialogueUi()
        {
            speechStage = MakeFill(rootContainer);
            speechScrim = MakeBox(speechStage);
            speechScrim.style.position = Position.Absolute;
            speechScrim.style.left = 0;
            speechScrim.style.right = 0;
            speechScrim.style.bottom = 0;
            speechScrim.style.height = Length.Percent(34f);
            speechScrim.generateVisualContent += DrawSpeechFadeScrim;

            portraitImage = new UIImage { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            portraitImage.style.position = Position.Absolute;
            speechStage.Add(portraitImage);

            dialogueBox = MakeBox(speechStage);
            dialogueBox.style.position = Position.Absolute;
            dialogueBox.style.left = Length.Percent(31.5f);
            dialogueBox.style.right = Length.Percent(6.5f);
            dialogueBox.style.bottom = Length.Percent(3.2f);
            dialogueBox.style.alignItems = Align.FlexStart;
            dialogueBox.style.justifyContent = Justify.Center;
            dialogueBox.style.minHeight = 104;

            var speakerRow = MakeBox(dialogueBox);
            speakerRow.style.flexDirection = FlexDirection.Row;
            speakerRow.style.alignItems = Align.Center;
            speakerRow.style.marginBottom = 5;
            var diamond = MakeBox(speakerRow);
            diamond.style.width = 14;
            diamond.style.height = 14;
            diamond.style.marginRight = 8;
            diamond.generateVisualContent += DrawDiamondIcon;

            speakerLabel = MakeText(speakerRow, "Bu Ratna · Kepala Desa", 17, BuRatnaPink, true);
            speakerLabel.style.letterSpacing = 1.4f;

            speakerRule = MakeBox(dialogueBox);
            speakerRule.style.width = 48;
            speakerRule.style.height = 1.5f;
            speakerRule.style.backgroundColor = new Color(1f, 0.72f, 0.80f, 0.55f);
            speakerRule.style.marginBottom = 7;

            bodyLabel = MakeText(dialogueBox, "", 23, new Color(1f, 0.99f, 0.96f), false);
            bodyLabel.style.unityTextAlign = TextAnchor.UpperLeft;
            bodyLabel.style.whiteSpace = WhiteSpace.Normal;

            hintRow = MakeBox(dialogueBox);
            hintRow.style.flexDirection = FlexDirection.Row;
            hintRow.style.alignItems = Align.Center;
            hintRow.style.alignSelf = Align.FlexEnd;
            hintRow.style.marginTop = 8;
            hintRow.style.opacity = 0f;

            var key = MakeText(hintRow, "Enter", 11, Color.white, true);
            key.style.backgroundColor = new Color(1f, 1f, 1f, 0.16f);
            key.style.paddingLeft = 7;
            key.style.paddingRight = 7;
            key.style.paddingTop = 2;
            key.style.paddingBottom = 2;
            key.style.borderTopLeftRadius = 5;
            key.style.borderTopRightRadius = 5;
            key.style.borderBottomLeftRadius = 5;
            key.style.borderBottomRightRadius = 5;
            var kRim = new Color(1f, 1f, 1f, 0.72f);
            key.style.borderTopWidth = 1f;
            key.style.borderBottomWidth = 1.6f;
            key.style.borderLeftWidth = 1f;
            key.style.borderRightWidth = 1f;
            key.style.borderTopColor = kRim;
            key.style.borderBottomColor = kRim;
            key.style.borderLeftColor = kRim;
            key.style.borderRightColor = kRim;
            key.style.marginRight = 8;
            MakeText(hintRow, "Lanjutkan", 13, new Color(1f, 1f, 1f, 0.92f), true);
        }

        private void BuildNormalDialogueUi()
        {
            normalStage = MakeFill(rootContainer);

            // Potret di kanan, duduk menyatu persis di belakang garis tepi atas kotak dialog krem (sama seperti NpcDialogueUI Dermaga!)
            normalPortraitImage = new UIImage { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            normalPortraitImage.style.position = Position.Absolute;
            normalStage.Add(normalPortraitImage);

            // Kotak krem penuh gaya Story of Seasons / Dermaga Pak Darma
            var box = new UIImage { image = normalDialogBoxTex, scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore };
            box.style.position = Position.Absolute;
            box.style.left = 0;
            box.style.right = 0;
            box.style.bottom = 0;
            box.style.height = Length.Percent(28f);
            if (!normalDialogBoxTex) box.style.backgroundColor = NormalCream;

            if (normalDialogOrnamentTex)
            {
                for (int side = 0; side < 2; side++)
                {
                    var orn = new UIImage { image = normalDialogOrnamentTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    orn.style.position = Position.Absolute;
                    orn.style.top = 14;
                    orn.style.width = 210;
                    orn.style.height = 116;
                    if (side == 0) orn.style.left = 14;
                    else { orn.style.right = 14; orn.style.scale = new Scale(new Vector3(-1f, 1f, 1f)); }
                    box.Add(orn);
                }
            }

            normalTextLabel = new Label { pickingMode = PickingMode.Ignore };
            normalTextLabel.style.position = Position.Absolute;
            normalTextLabel.style.left = Length.Percent(11.5f);
            normalTextLabel.style.right = Length.Percent(14f);
            normalTextLabel.style.top = 44;
            normalTextLabel.style.fontSize = 27;
            normalTextLabel.style.whiteSpace = WhiteSpace.Normal;
            normalTextLabel.style.color = NormalInk;
            normalTextLabel.style.unityFontStyleAndWeight = FontStyle.Italic;
            if (bodyFont) normalTextLabel.style.unityFontDefinition = FontDefinition.FromSDFFont(bodyFont);
            box.Add(normalTextLabel);

            normalNextMark = new UIImage { image = normalDialogNextTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            normalNextMark.style.position = Position.Absolute;
            normalNextMark.style.right = Length.Percent(8.5f);
            normalNextMark.style.bottom = 16;
            normalNextMark.style.width = 36;
            normalNextMark.style.height = 36;
            box.Add(normalNextMark);

            var hint = new Label("E / Enter: lanjut") { pickingMode = PickingMode.Ignore };
            hint.style.position = Position.Absolute;
            hint.style.right = Length.Percent(12.2f);
            hint.style.bottom = 24;
            hint.style.fontSize = 13.5f;
            hint.style.color = NormalSoftInk;
            if (bodyFont) hint.style.unityFontDefinition = FontDefinition.FromSDFFont(bodyFont);
            box.Add(hint);

            normalStage.Add(box);

            // Papan nama 9-slice duduk di garis atas kotak dialog krem (sama seperti Pak Darma di DermagaV2!)
            var nameRow = MakeBox(normalStage);
            nameRow.style.position = Position.Absolute;
            nameRow.style.left = Length.Percent(11.5f);
            nameRow.style.bottom = Length.Percent(28f);
            nameRow.style.translate = new Translate(0, Length.Percent(50));
            nameRow.style.flexDirection = FlexDirection.Row;
            nameRow.style.alignItems = Align.Center;

            normalNameTag = MakeBox(nameRow);
            normalNameTag.style.flexDirection = FlexDirection.Row;
            normalNameTag.style.alignItems = Align.Center;
            normalNameTag.style.height = 54;
            normalNameTag.style.paddingLeft = 26;
            normalNameTag.style.paddingRight = 26;
            normalNameTag.style.paddingBottom = 3;

            normalNameLabel = new Label("Pak Darma") { pickingMode = PickingMode.Ignore };
            normalNameLabel.style.fontSize = 28;
            normalNameLabel.style.color = Color.white;
            normalNameLabel.style.unityTextOutlineWidth = 1.4f;
            normalNameLabel.style.unityTextOutlineColor = new Color(0.08f, 0.18f, 0.28f);
            if (displayFont) normalNameLabel.style.unityFontDefinition = FontDefinition.FromSDFFont(displayFont);

            normalRoleLabel = new Label("Nelayan Pesisir") { pickingMode = PickingMode.Ignore };
            normalRoleLabel.style.fontSize = 15;
            normalRoleLabel.style.marginLeft = 10;
            normalRoleLabel.style.marginTop = 6;
            normalRoleLabel.style.color = new Color(0.95f, 0.96f, 0.98f, 0.92f);
            if (displayFont) normalRoleLabel.style.unityFontDefinition = FontDefinition.FromSDFFont(displayFont);

            normalNameTag.Add(normalNameLabel);
            normalNameTag.Add(normalRoleLabel);
        }

        private void BuildMalamKebersamaanCaptionUi()
        {
            captionStage = MakeFill(rootContainer);
            captionScrim = MakeBox(captionStage);
            captionScrim.style.position = Position.Absolute;
            captionScrim.style.left = 0;
            captionScrim.style.right = 0;
            captionScrim.style.bottom = 0;
            captionScrim.style.height = Length.Percent(28f);
            captionScrim.generateVisualContent += DrawSpeechFadeScrim;

            var capBox = MakeBox(captionStage);
            capBox.style.position = Position.Absolute;
            capBox.style.left = Length.Percent(12f);
            capBox.style.right = Length.Percent(12f);
            capBox.style.bottom = Length.Percent(7.2f);
            capBox.style.alignItems = Align.Center;

            captionEyebrow = MakeText(capBox, "MALAM KEBERSAMAAN", 14, PakDarmaGold, true);
            captionEyebrow.style.letterSpacing = 2.8f;
            captionEyebrow.style.marginBottom = 5;

            captionBody = MakeText(capBox, "", 22, new Color(1f, 0.98f, 0.93f), false);
            captionBody.style.unityTextAlign = TextAnchor.MiddleCenter;
            captionBody.style.whiteSpace = WhiteSpace.Normal;

            captionHint = MakeText(captionStage, "Tekan Enter / E untuk lanjut", 12, new Color(1f, 1f, 1f, 0.65f), false);
            captionHint.style.position = Position.Absolute;
            captionHint.style.right = 28;
            captionHint.style.bottom = 22;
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

        private static void DrawSpeechFadeScrim(MeshGenerationContext ctx)
        {
            Rect r = ctx.visualElement.contentRect;
            if (r.width < 10f || r.height < 10f) return;
            var mesh = ctx.Allocate(6, 12);
            var top = new Color32(6, 10, 18, 0);
            var mid = new Color32(6, 10, 18, 132);
            var bot = new Color32(6, 10, 18, 220);
            float my = r.height * 0.42f;
            mesh.SetNextVertex(new Vertex { position = new Vector3(0f, 0f, Vertex.nearZ), tint = top });
            mesh.SetNextVertex(new Vertex { position = new Vector3(r.width, 0f, Vertex.nearZ), tint = top });
            mesh.SetNextVertex(new Vertex { position = new Vector3(0f, my, Vertex.nearZ), tint = mid });
            mesh.SetNextVertex(new Vertex { position = new Vector3(r.width, my, Vertex.nearZ), tint = mid });
            mesh.SetNextVertex(new Vertex { position = new Vector3(0f, r.height, Vertex.nearZ), tint = bot });
            mesh.SetNextVertex(new Vertex { position = new Vector3(r.width, r.height, Vertex.nearZ), tint = bot });
            mesh.SetNextIndex(0); mesh.SetNextIndex(1); mesh.SetNextIndex(3);
            mesh.SetNextIndex(0); mesh.SetNextIndex(3); mesh.SetNextIndex(2);
            mesh.SetNextIndex(2); mesh.SetNextIndex(3); mesh.SetNextIndex(5);
            mesh.SetNextIndex(2); mesh.SetNextIndex(5); mesh.SetNextIndex(4);
        }

        private static void DrawDiamondIcon(MeshGenerationContext ctx)
        {
            Vector2 c = ctx.visualElement.contentRect.center;
            var p = ctx.painter2D;
            p.fillColor = new Color(0.98f, 0.78f, 0.28f);
            p.strokeColor = new Color(0.36f, 0.22f, 0.06f);
            p.lineWidth = 1.4f;
            p.BeginPath();
            p.MoveTo(c + Vector2.up * 6.5f);
            p.LineTo(c + Vector2.right * 6.5f);
            p.LineTo(c - Vector2.up * 6.5f);
            p.LineTo(c - Vector2.right * 6.5f);
            p.ClosePath();
            p.Fill();
            p.Stroke();
            p.fillColor = new Color(1f, 0.98f, 0.88f);
            p.BeginPath();
            p.MoveTo(c + Vector2.up * 2.8f);
            p.LineTo(c + Vector2.right * 2.8f);
            p.LineTo(c - Vector2.up * 2.8f);
            p.LineTo(c - Vector2.right * 2.8f);
            p.ClosePath();
            p.Fill();
        }
    }
}
