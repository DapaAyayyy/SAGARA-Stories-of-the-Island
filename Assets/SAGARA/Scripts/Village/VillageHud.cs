using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

/// <summary>
/// HUD untuk scene desa (MainVillage dan MainVillage_Festival). Gaya visualnya disamakan dengan HUD
/// Dermaga milik anggota 3 (stylesheet CoralOverlay.uss, font Fredoka/Nunito, ikon prompt), berisi:
/// - Prompt interaksi [E] berbentuk keycap 3D + pill ikon, dengan animasi masuk, tekan, dan kilau.
/// - Tracker quest di kiri atas (judul + tujuan + jarak) yang membaca QuestLog.
/// - Minimap bundar dan penanda tujuan quest (berlian emas) di layar.
/// - Notifikasi singkat saat progres quest berubah (misalnya "Sampah 2/5").
/// </summary>
[DefaultExecutionOrder(1120)]
[DisallowMultipleComponent]
[RequireComponent(typeof(UIDocument))]
public sealed class VillageHud : MonoBehaviour
{
    private const string QuestSampah = "BersihkanAlunAlun";
    private const string QuestKebun = "KebunUntukDesa";

    /// <summary>True selama HUD ini aktif; UI lama (InfoBoardUI) tidak lagi menampilkan prompt sendiri.</summary>
    public static bool Active { get; private set; }

    [Header("Gaya (sama dengan HUD Dermaga)")]
    [SerializeField] private StyleSheet presentationStyle;
    [SerializeField] private FontAsset bodyFontAsset;
    [SerializeField] private FontAsset displayFontAsset;

    [Header("Ikon prompt")]
    [SerializeField] private Texture2D infoIcon;
    [SerializeField] private Texture2D pickupHandIcon;
    [SerializeField] private Texture2D questTalkIcon;
    [SerializeField] private Texture2D talkBubbleIcon;

    [Header("Minimap")]
    [SerializeField] private Texture2D minimapArtwork;
    [SerializeField] private Vector2 mapCenter = new Vector2(-5f, -5f);
    [SerializeField, Min(10f)] private float mapSpan = 180f;
    [SerializeField, Min(10f)] private float minimapVisibleSpan = 48f;
    [SerializeField] private Vector2[] landmarks = { new Vector2(0f, 22f) };

    [Header("Tujuan quest (diisi otomatis kalau kosong)")]
    [SerializeField] private Transform buRatna;
    [SerializeField] private Transform kebunExit;
    [SerializeField] private Transform dermagaExit;
    [SerializeField] private Transform trashGroup;
    [SerializeField] private bool festivalMode;

    private UIDocument document;
    private PlayerNpcInteraction npcInteraction;
    private PlayerInfoBoardInteraction boardInteraction;
    private PlayerTrashInteraction trashInteraction;
    private NpcDialogue buRatnaDialogue;
    private NpcDialogueUI dialogueView;

    private VisualElement container;
    private VisualElement tracker;
    private VisualElement questDiamond;
    private Label title;
    private Label objective;
    private Label trackerDistance;
    private VillageMinimap minimap;

    private Button actionButton;
    private VisualElement actionKeyCap;
    private VisualElement actionKeyHalo;
    private Label actionKey;
    private VisualElement actionArrow;
    private VisualElement actionPill;
    private VisualElement actionStripBg;
    private VisualElement actionIcon;
    private Label prompt;

    private VisualElement noticeToast;
    private VisualElement noticeBg;
    private Label noticeLabel;

    private VisualElement marker;
    private VisualElement markerCanvas;
    private Label markerDistance;
    private VisualElement npcMarker;
    private VisualElement npcMarkerCanvas;

    private enum ActionKind { None, Trash, Npc, Board }

    private ActionKind currentAction;
    private bool actionIsQuestStyle;
    private bool actionHovered;
    private float actionVis;
    private float actionHoverBlend;
    private float actionPressTimer;
    private float actionRipplePhase = 1f;
    private float actionSweepPhase = 1f;
    private float noticeVis;
    private float noticeUntil;
    private bool markerOffscreen;
    private Vector2 markerBearing = Vector2.right;
    private Transform currentTarget;

    private void OnEnable()
    {
        Active = true;
        document = GetComponent<UIDocument>();
        FindReferences();

        container = new VisualElement { name = "VillageHud", pickingMode = PickingMode.Ignore };
        container.StretchToParentSize();
        if (presentationStyle)
        {
            container.styleSheets.Add(presentationStyle);
        }

        if (bodyFontAsset)
        {
            container.style.unityFontDefinition = FontDefinition.FromSDFFont(bodyFontAsset);
        }

        // Kiri atas: minimap + tracker quest.
        var sidebar = Element(container, "coast-sidebar");
        minimap = new VillageMinimap(sidebar, minimapArtwork, mapCenter, mapSpan, minimapVisibleSpan, landmarks);
        tracker = Element(sidebar, "coast-tracker");
        var scrim = Element(tracker, "coast-tracker-scrim");
        scrim.generateVisualContent += DrawTrackerScrim;
        var heading = Element(tracker, "coast-quest-heading");
        questDiamond = Element(heading, "coast-quest-diamond");
        questDiamond.generateVisualContent += DrawQuestDiamond;
        title = Text(heading, "coast-quest-title", "", true);
        var rule = Element(tracker, "coast-quest-rule");
        rule.generateVisualContent += DrawGoldenRule;
        objective = Text(tracker, "coast-quest-objective", "", true);
        trackerDistance = Text(tracker, "coast-quest-distance", "", true);

        // Prompt [E]: keycap 3D + panah + pill berisi ikon dan tulisan.
        actionButton = new Button(OnActionClicked) { text = "", focusable = false };
        actionButton.AddToClassList("coast-action");
        actionButton.RegisterCallback<PointerEnterEvent>(_ => actionHovered = true);
        actionButton.RegisterCallback<PointerLeaveEvent>(_ => actionHovered = false);
        actionButton.RegisterCallback<PointerDownEvent>(_ => TriggerPressAnimation());
        container.Add(actionButton);
        actionKeyCap = Element(actionButton, "coast-keycap-wrap");
        actionKeyHalo = Element(actionKeyCap, "coast-keycap-halo");
        actionKeyHalo.generateVisualContent += DrawKeycapHalo;
        actionKey = Text(actionKeyCap, "coast-keycap", "E", true);
        actionArrow = Element(actionButton, "coast-action-arrow");
        actionArrow.generateVisualContent += DrawActionArrow;
        actionPill = Element(actionButton, "coast-action-pill");
        actionStripBg = Element(actionPill, "coast-action-strip-bg");
        actionStripBg.generateVisualContent += DrawActionStripBg;
        actionIcon = Element(actionPill, "coast-action-icon");
        prompt = Text(actionPill, "coast-action-label", "", true);

        // Notifikasi di atas tengah.
        noticeToast = Element(container, "coast-notice");
        noticeBg = Element(noticeToast, "coast-notice-bg");
        noticeBg.generateVisualContent += DrawNoticeBg;
        var noticeIcon = Element(noticeToast, "coast-notice-icon");
        if (infoIcon)
        {
            noticeIcon.style.backgroundImage = new StyleBackground(infoIcon);
        }

        noticeLabel = Text(noticeToast, "coast-notice-label", "", true);

        // Penanda tujuan dan penanda di atas kepala Bu Ratna.
        marker = Element(container, "coast-marker");
        markerCanvas = Element(marker, "coast-marker-canvas");
        markerCanvas.generateVisualContent += DrawWaypointBeacon;
        markerDistance = Text(marker, "coast-marker-distance", "", true);
        npcMarker = Element(container, "coast-npc-quest-marker");
        npcMarkerCanvas = Element(npcMarker, "coast-npc-quest-canvas");
        npcMarkerCanvas.generateVisualContent += DrawNpcEmblem;

        Visible(actionButton, false);
        Visible(noticeToast, false);
        Visible(marker, false);
        Visible(npcMarker, false);

        QuestLog.Berubah += OnQuestChanged;
    }

    private void OnDisable()
    {
        Active = false;
        QuestLog.Berubah -= OnQuestChanged;
        container?.RemoveFromHierarchy();
        if (dialogueView && gameObject.scene.isLoaded)
        {
            dialogueView.enabled = true;
        }
    }

    private void FindReferences()
    {
        npcInteraction = FindFirstObjectByType<PlayerNpcInteraction>();
        boardInteraction = FindFirstObjectByType<PlayerInfoBoardInteraction>();
        trashInteraction = FindFirstObjectByType<PlayerTrashInteraction>();
        dialogueView = FindFirstObjectByType<NpcDialogueUI>();

        if (!buRatna)
        {
            NpcDialogue npc = FindFirstObjectByType<NpcDialogue>();
            buRatna = npc ? npc.transform : null;
        }

        buRatnaDialogue = buRatna ? buRatna.GetComponent<NpcDialogue>() : null;
        if (!kebunExit)
        {
            kebunExit = FindByName("Trigger_ToKebun");
        }

        if (!dermagaExit)
        {
            dermagaExit = FindByName("Trigger_ToDermagaV2");
        }

        if (!trashGroup)
        {
            trashGroup = FindByName("Sampah_AlunAlun");
        }
    }

    private static Transform FindByName(string name)
    {
        GameObject go = GameObject.Find(name);
        return go ? go.transform : null;
    }

    // ------------------------------------------------------------------ alur quest

    private void OnQuestChanged()
    {
        QuestData quest = QuestLog.QuestBerjalan;
        if (quest == null)
        {
            noticeLabel.text = "Semua tugas dari Bu Ratna selesai!";
        }
        else if (quest.Status == QuestStatus.Aktif && quest.Progres == 0)
        {
            noticeLabel.text = "Quest baru: " + quest.Judul; // misalnya setelah lapor sampah → "Quest baru: Panen Pertama"
        }
        else
        {
            noticeLabel.text = quest.TeksSingkat;
        }

        noticeUntil = Time.unscaledTime + 3f;
    }

    /// <summary>Judul, tujuan, dan target quest yang sedang berjalan di desa.</summary>
    private void CurrentObjective(out string heading, out string goal, out Transform target)
    {
        if (festivalMode)
        {
            bool heard = buRatnaDialogue && buRatnaDialogue.TimesTalked > 0;
            heading = "Malam Penuh Kebahagiaan";
            goal = heard ? "Nikmati Festival Bahari" : "Temui Bu Ratna di teras Balai Desa";
            target = heard ? null : buRatna;
            return;
        }

        QuestStatus sampah = QuestLog.StatusDari(QuestSampah);
        QuestStatus kebun = QuestLog.StatusDari(QuestKebun);
        if (sampah == QuestStatus.BelumDiambil)
        {
            heading = "Selamat Datang Kembali";
            goal = "Temui Bu Ratna di Balai Desa";
            target = buRatna;
        }
        else if (sampah == QuestStatus.Aktif)
        {
            QuestData q = QuestLog.Cari(QuestSampah);
            heading = "Wajah Baru Lembayung";
            goal = $"Kumpulkan sampah di sekitar desa ({q.Progres}/{q.Target})";
            target = NearestTrash();
        }
        else if (sampah == QuestStatus.SiapDilaporkan)
        {
            heading = "Wajah Baru Lembayung";
            goal = "Laporkan ke Bu Ratna di Balai Desa";
            target = buRatna;
        }
        else if (kebun == QuestStatus.Aktif)
        {
            QuestData q = QuestLog.Cari(QuestKebun);
            heading = "Panen Pertama";
            goal = $"Tanam dan panen wortel di kebun ({q.Progres}/{q.Target})";
            target = kebunExit;
        }
        else if (kebun == QuestStatus.SiapDilaporkan)
        {
            heading = "Panen Pertama";
            goal = "Serahkan hasil panen ke Bu Ratna";
            target = buRatna;
        }
        else
        {
            heading = "Kabar dari Pesisir";
            goal = "Pergi ke Dermaga dan temui Pak Darma";
            target = dermagaExit;
        }
    }

    private Transform NearestTrash()
    {
        if (!trashGroup || !npcInteraction)
        {
            return null;
        }

        Transform best = null;
        float bestDistance = float.MaxValue;
        Vector3 from = npcInteraction.transform.position;
        foreach (Transform child in trashGroup)
        {
            if (!child.gameObject.activeInHierarchy)
            {
                continue;
            }

            float d = (child.position - from).sqrMagnitude;
            if (d < bestDistance)
            {
                bestDistance = d;
                best = child;
            }
        }

        return best;
    }

    // ------------------------------------------------------------------ prompt [E]

    private void FindAction(out ActionKind kind, out string label, out Texture2D icon)
    {
        kind = ActionKind.None;
        label = string.Empty;
        icon = pickupHandIcon;
        actionIsQuestStyle = false;

        if (trashInteraction && trashInteraction.isActiveAndEnabled && trashInteraction.Target != null)
        {
            kind = ActionKind.Trash;
            label = "Ambil " + trashInteraction.Target.DisplayName;
        }
        else if (npcInteraction && npcInteraction.Target != null)
        {
            kind = ActionKind.Npc;
            label = "Bicara dengan " + npcInteraction.Target.DisplayName;
            // Ikon quest (tanda seru) kalau Bu Ratna sedang menunggu pemain melapor atau memberi tugas.
            actionIsQuestStyle = NpcHasQuestNews();
            icon = actionIsQuestStyle && questTalkIcon ? questTalkIcon : talkBubbleIcon;
        }
        else if (boardInteraction && boardInteraction.Target != null)
        {
            kind = ActionKind.Board;
            label = "Baca Papan Informasi";
            icon = infoIcon;
        }
    }

    private bool NpcHasQuestNews()
    {
        if (festivalMode)
        {
            return !(buRatnaDialogue && buRatnaDialogue.TimesTalked > 0);
        }

        QuestStatus sampah = QuestLog.StatusDari(QuestSampah);
        QuestStatus kebun = QuestLog.StatusDari(QuestKebun);
        return sampah == QuestStatus.BelumDiambil || sampah == QuestStatus.SiapDilaporkan || kebun == QuestStatus.SiapDilaporkan;
    }

    private void OnActionClicked()
    {
        TriggerPressAnimation();
        switch (currentAction)
        {
            case ActionKind.Trash:
                trashInteraction.TryPickupTarget();
                break;
            case ActionKind.Npc:
                npcInteraction.TryStartTalkTarget();
                break;
            case ActionKind.Board:
                boardInteraction.TryOpenTarget();
                break;
        }
    }

    private void TriggerPressAnimation()
    {
        actionPressTimer = 0.24f;
        actionRipplePhase = 0f;
        actionSweepPhase = 0f;
    }

    // ------------------------------------------------------------------ update

    private void LateUpdate()
    {
        VisualElement root = document.rootVisualElement;
        if (root == null)
        {
            return;
        }

        // Tanpa Source Asset (UXML), root UIDocument bisa bertinggi 0 piksel sehingga posisi prompt
        // dan penanda tidak bisa dihitung (prompt nyangkut di pojok). Paksa root memenuhi layar.
        root.pickingMode = PickingMode.Ignore;
        root.style.position = Position.Absolute;
        root.style.left = 0;
        root.style.right = 0;
        root.style.top = 0;
        root.style.bottom = 0;
        if (container.parent != root)
        {
            root.Add(container);
        }

        float dt = Time.unscaledDeltaTime;
        bool talking = npcInteraction && npcInteraction.IsTalking;
        bool reading = boardInteraction && boardInteraction.IsReading;
        bool busy = talking || reading;

        // Kotak dialog Bu Ratna hanya dinyalakan saat bicara (prompt lamanya diganti prompt HUD ini).
        if (dialogueView && dialogueView.enabled != talking)
        {
            dialogueView.enabled = talking;
        }

        UpdateAction(dt, busy);
        UpdateNotice(dt, busy);

        CurrentObjective(out string heading, out string goal, out Transform target);
        currentTarget = target;
        Visible(tracker, !busy);
        title.text = heading;
        objective.text = goal;
        questDiamond.MarkDirtyRepaint();

        Transform player = npcInteraction ? npcInteraction.transform : null;
        float distance = target && player ? Vector3.Distance(Flat(target.position), Flat(player.position)) : 0f;
        bool hasDistance = target && distance >= 1.5f;
        Visible(trackerDistance, !busy && hasDistance);
        if (hasDistance)
        {
            trackerDistance.text = $"{Mathf.CeilToInt(distance)}m";
        }

        minimap.Update(!busy, player, target);
        bool overhead = UpdateNpcMarker(!busy && target == buRatna && target);
        UpdateDestination(!busy && actionVis < .01f && !overhead && hasDistance, target, distance);
    }

    private void UpdateAction(float dt, bool busy)
    {
        FindAction(out ActionKind kind, out string label, out Texture2D icon);
        bool wantAction = !busy && kind != ActionKind.None;
        currentAction = wantAction ? kind : ActionKind.None;

        if (wantAction && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
        {
            TriggerPressAnimation();
        }

        actionPressTimer = Mathf.Max(0f, actionPressTimer - dt);
        actionRipplePhase = Mathf.Min(1f, actionRipplePhase + dt * 3.0f);
        actionSweepPhase = Mathf.Min(1f, actionSweepPhase + dt * 2.8f);
        actionHoverBlend = Mathf.MoveTowards(actionHoverBlend, actionHovered ? 1f : 0f, dt * 10f);
        bool pressedDown = actionPressTimer > 0.08f;
        actionButton.EnableInClassList("coast-action-pressed", pressedDown);

        // Muncul dengan meluncur dari samping (ease-out), menghilang lebih cepat.
        actionVis = Mathf.MoveTowards(actionVis, wantAction ? 1f : 0f, dt * (wantAction ? 7.2f : 10f));
        bool show = actionVis > .01f;
        Visible(actionButton, show);
        if (wantAction)
        {
            prompt.text = label;
            if (icon)
            {
                actionIcon.style.backgroundImage = new StyleBackground(icon);
            }

            PositionAction();
        }

        if (!show)
        {
            return;
        }

        float inv = 1f - actionVis;
        float ease = 1f - inv * inv * inv;
        float hoverEase = Smooth(actionHoverBlend);
        float baseScale = Mathf.Lerp(0.93f, 1f, ease) * Mathf.Lerp(1f, 1.03f, hoverEase);
        float keyScale = 1f;
        float keyDrop = Mathf.Lerp(-1.5f, -2.2f, hoverEase);
        float pillScale = 1f;

        // Efek tombol ditekan: keycap turun lalu memantul kembali.
        if (actionPressTimer > 0f)
        {
            float t = 1f - actionPressTimer / 0.24f;
            if (t < 0.38f)
            {
                float down = Smooth(t / 0.38f);
                keyScale = Mathf.Lerp(1f, 0.88f, down);
                keyDrop = Mathf.Lerp(-1.5f, 3.2f, down);
                pillScale = Mathf.Lerp(1f, 0.965f, down);
            }
            else
            {
                float up = Smooth((t - 0.38f) / 0.62f);
                float bounce = Mathf.Sin(up * Mathf.PI) * 0.04f;
                keyScale = Mathf.Lerp(0.88f, 1f, up) + bounce;
                keyDrop = Mathf.Lerp(3.2f, -1.5f, up);
                pillScale = Mathf.Lerp(0.965f, 1f, up) + bounce * 0.5f;
            }
        }

        actionButton.style.opacity = ease;
        actionButton.style.scale = new Scale(new Vector3(baseScale, baseScale, 1f));
        actionKeyCap.style.scale = new Scale(new Vector3(keyScale, keyScale, 1f));
        actionKey.style.translate = new Translate(0f, keyDrop, 0f);
        actionArrow.style.translate = new Translate(hoverEase * 1.5f + (pressedDown ? 2.2f : 0f), 0f, 0f);
        actionPill.style.scale = new Scale(new Vector3(pillScale, pillScale, 1f));
        actionKeyHalo.MarkDirtyRepaint();
        actionArrow.MarkDirtyRepaint();
        actionStripBg.MarkDirtyRepaint();
    }

    // Prompt diletakkan di samping karakter, seperti HUD Dermaga.
    private void PositionAction()
    {
        Camera cam = Camera.main;
        if (!cam || !npcInteraction)
        {
            return;
        }

        Vector3 point = cam.WorldToViewportPoint(npcInteraction.transform.position + Vector3.up * .82f);
        float width = container.layout.width;
        float height = container.layout.height;
        if (width <= 0f || height <= 0f)
        {
            return;
        }

        bool left = point.x >= .66f;
        float slide = (1f - Smooth(actionVis)) * (left ? 14f : -14f);
        actionButton.style.left = Mathf.Clamp(point.x * width + (left ? -56f : 56f) + slide, 54f, width - 54f);
        actionButton.style.top = Mathf.Clamp((1f - point.y) * height + 8f, 108f, height - 68f);
        actionButton.style.translate = new Translate(left ? Length.Percent(-100f) : 0f, Length.Percent(-50f));
    }

    private void UpdateNotice(float dt, bool busy)
    {
        bool want = !busy && Time.unscaledTime < noticeUntil && noticeLabel.text.Length > 0;
        noticeVis = Mathf.MoveTowards(noticeVis, want ? 1f : 0f, dt * 6.5f);
        bool show = noticeVis > .01f;
        Visible(noticeToast, show);
        if (show)
        {
            float e = Smooth(noticeVis);
            noticeToast.style.opacity = e;
            noticeToast.style.translate = new Translate(0f, (1f - e) * -10f, 0f);
            noticeBg.MarkDirtyRepaint();
        }
    }

    private bool UpdateNpcMarker(bool wanted)
    {
        Camera cam = Camera.main;
        if (!wanted || !cam || !buRatna)
        {
            Visible(npcMarker, false);
            return false;
        }

        Vector3 point = cam.WorldToViewportPoint(buRatna.position + Vector3.up * 2.3f);
        bool visible = point.z > 0f && point.x > .06f && point.x < .94f && point.y > .14f && point.y < .9f
            && container.layout.width > 1f && container.layout.height > 1f;
        Visible(npcMarker, visible);
        if (visible)
        {
            float bob = Mathf.Sin(Time.unscaledTime * 3.4f) * 3.5f;
            npcMarker.style.left = container.layout.width * point.x - 18f;
            npcMarker.style.top = container.layout.height * (1f - point.y) - 22f + bob;
            npcMarkerCanvas.MarkDirtyRepaint();
        }

        return visible;
    }

    // Penanda tujuan di layar; kalau tujuan di luar layar, penanda menempel di tepi layar dengan panah.
    private void UpdateDestination(bool visible, Transform target, float distance)
    {
        Camera cam = Camera.main;
        if (!visible || !cam || !target || container.layout.width < 1f || container.layout.height < 1f)
        {
            Visible(marker, false);
            return;
        }

        Vector3 worldPoint = target.position + Vector3.up * 0.9f;
        Vector3 point = cam.WorldToViewportPoint(worldPoint);
        var direction = new Vector2(point.x - .5f, .5f - point.y);
        markerOffscreen = point.z <= 0.05f || Mathf.Abs(direction.x) > .43f || Mathf.Abs(direction.y) > .41f;
        if (markerOffscreen)
        {
            Vector3 local = cam.transform.InverseTransformPoint(worldPoint);
            var camDir = new Vector2(local.x, -local.y);
            direction = camDir.sqrMagnitude > 0.0001f ? camDir.normalized : Vector2.up;
            float fit = Mathf.Max(Mathf.Abs(direction.x) / .43f, Mathf.Abs(direction.y) / .41f);
            direction /= Mathf.Max(.01f, fit);
        }

        float width = container.layout.width;
        float height = container.layout.height;
        marker.style.left = width * (.5f + direction.x) - 44f;
        marker.style.top = height * (.5f + direction.y) - 34f;
        var rawBearing = new Vector2(direction.x * width, direction.y * height);
        markerBearing = rawBearing.sqrMagnitude > .001f ? rawBearing.normalized : Vector2.right;
        markerCanvas.MarkDirtyRepaint();
        markerDistance.text = $"{Mathf.CeilToInt(distance)} m";
        Visible(marker, true);
    }

    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    // ------------------------------------------------------------------ gambar (Painter2D)

    private static void DrawTrackerScrim(MeshGenerationContext ctx)
    {
        Rect r = ctx.visualElement.contentRect;
        if (r.width < 10f || r.height < 10f)
        {
            return;
        }

        // Bayangan lembut di belakang teks quest, memudar ke kanan.
        var mesh = ctx.Allocate(6, 12);
        var left = new Color32(10, 28, 34, 128);
        var mid = new Color32(10, 28, 34, 72);
        var right = new Color32(10, 28, 34, 0);
        float mx = r.width * 0.65f;
        mesh.SetNextVertex(new Vertex { position = new Vector3(0f, 0f, Vertex.nearZ), tint = left });
        mesh.SetNextVertex(new Vertex { position = new Vector3(0f, r.height, Vertex.nearZ), tint = left });
        mesh.SetNextVertex(new Vertex { position = new Vector3(mx, 0f, Vertex.nearZ), tint = mid });
        mesh.SetNextVertex(new Vertex { position = new Vector3(mx, r.height, Vertex.nearZ), tint = mid });
        mesh.SetNextVertex(new Vertex { position = new Vector3(r.width, 0f, Vertex.nearZ), tint = right });
        mesh.SetNextVertex(new Vertex { position = new Vector3(r.width, r.height, Vertex.nearZ), tint = right });
        mesh.SetNextIndex(0); mesh.SetNextIndex(2); mesh.SetNextIndex(3);
        mesh.SetNextIndex(0); mesh.SetNextIndex(3); mesh.SetNextIndex(1);
        mesh.SetNextIndex(2); mesh.SetNextIndex(4); mesh.SetNextIndex(5);
        mesh.SetNextIndex(2); mesh.SetNextIndex(5); mesh.SetNextIndex(3);
    }

    private void DrawActionArrow(MeshGenerationContext ctx)
    {
        Rect r = ctx.visualElement.contentRect;
        float cx = r.width * 0.5f;
        float cy = r.height * 0.5f;
        const float w = 4.2f;
        const float h = 6.2f;
        var p = ctx.painter2D;
        p.lineJoin = LineJoin.Round;
        p.fillColor = new Color(0.05f, 0.10f, 0.14f, 0.58f);
        p.BeginPath();
        p.MoveTo(new Vector2(cx - w + 0.6f, cy - h + 1.2f));
        p.LineTo(new Vector2(cx + w + 0.6f, cy + 1.2f));
        p.LineTo(new Vector2(cx - w + 0.6f, cy + h + 1.2f));
        p.ClosePath();
        p.Fill();
        p.fillColor = actionIsQuestStyle ? new Color(1f, 0.90f, 0.56f, 0.98f) : new Color(1f, 0.99f, 0.96f, 0.96f);
        p.BeginPath();
        p.MoveTo(new Vector2(cx - w, cy - h));
        p.LineTo(new Vector2(cx + w, cy));
        p.LineTo(new Vector2(cx - w, cy + h));
        p.ClosePath();
        p.Fill();
    }

    private void DrawActionStripBg(MeshGenerationContext ctx)
    {
        Rect r = ctx.visualElement.contentRect;
        if (r.width < 60f || r.height < 20f)
        {
            return;
        }

        // Pill gelap: ujung kiri setengah lingkaran, ujung kanan memudar halus.
        float yTop = 0.5f;
        float yBot = r.height - 0.5f;
        float rad = (yBot - yTop) * 0.5f;
        float cy = yTop + rad;
        float fadeW = Mathf.Min(104f, r.width * 0.36f);
        float xSolidEnd = Mathf.Max(rad + 20f, r.width - fadeW);
        float hover = Smooth(actionHoverBlend);
        float mainAlpha = Mathf.Lerp(0.80f, 0.90f, hover);
        const byte bgR = 20, bgG = 36, bgB = 46;

        const int arcSegs = 14;
        const int fadeStops = 10;
        var fill = ctx.Allocate(arcSegs + 2 + fadeStops * 2, arcSegs * 3 + 6 + (fadeStops - 1) * 6);
        var solid = new Color32(bgR, bgG, bgB, (byte)Mathf.RoundToInt(mainAlpha * 255f));
        fill.SetNextVertex(new Vertex { position = new Vector3(rad, cy, Vertex.nearZ), tint = solid });
        for (int i = 0; i <= arcSegs; i++)
        {
            float ang = Mathf.Lerp(Mathf.PI * 1.5f, Mathf.PI * 0.5f, i / (float)arcSegs);
            fill.SetNextVertex(new Vertex { position = new Vector3(rad + Mathf.Cos(ang) * rad, cy + Mathf.Sin(ang) * rad, Vertex.nearZ), tint = solid });
        }

        const int fadeBase = arcSegs + 2;
        for (int i = 0; i < fadeStops; i++)
        {
            float t = i / (float)(fadeStops - 1);
            float x = Mathf.Lerp(xSolidEnd, r.width, t);
            float c = Mathf.Cos(t * Mathf.PI * 0.5f);
            var col = new Color32(bgR, bgG, bgB, (byte)Mathf.RoundToInt(mainAlpha * c * c * 255f));
            fill.SetNextVertex(new Vertex { position = new Vector3(x, yTop, Vertex.nearZ), tint = col });
            fill.SetNextVertex(new Vertex { position = new Vector3(x, yBot, Vertex.nearZ), tint = col });
        }

        for (int i = 0; i < arcSegs; i++)
        {
            fill.SetNextIndex(0);
            fill.SetNextIndex((ushort)(2 + i));
            fill.SetNextIndex((ushort)(1 + i));
        }

        const ushort arcTop = 1;
        const ushort arcBot = 1 + arcSegs;
        fill.SetNextIndex(arcTop); fill.SetNextIndex(fadeBase); fill.SetNextIndex(fadeBase + 1);
        fill.SetNextIndex(arcTop); fill.SetNextIndex(fadeBase + 1); fill.SetNextIndex(arcBot);
        for (int seg = 0; seg < fadeStops - 1; seg++)
        {
            var a = (ushort)(fadeBase + seg * 2);
            fill.SetNextIndex(a); fill.SetNextIndex((ushort)(a + 2)); fill.SetNextIndex((ushort)(a + 3));
            fill.SetNextIndex(a); fill.SetNextIndex((ushort)(a + 3)); fill.SetNextIndex((ushort)(a + 1));
        }

        // Kilau yang menyapu pill saat tombol ditekan.
        if (actionSweepPhase < 0.99f)
        {
            float cx = Mathf.Lerp(rad, r.width - 30f, Smooth(actionSweepPhase));
            byte alpha = (byte)Mathf.RoundToInt(Mathf.Sin(actionSweepPhase * Mathf.PI) * 0.34f * 255f);
            var zero = new Color32(255, 246, 206, 0);
            var mid = new Color32(255, 246, 206, alpha);
            float x0 = Mathf.Max(rad * 0.45f, cx - 54f);
            float x1 = Mathf.Min(r.width - 10f, cx + 54f);
            var sweep = ctx.Allocate(6, 12);
            sweep.SetNextVertex(new Vertex { position = new Vector3(x0, yTop + 1.5f, Vertex.nearZ), tint = zero });
            sweep.SetNextVertex(new Vertex { position = new Vector3(x0, yBot - 1.5f, Vertex.nearZ), tint = zero });
            sweep.SetNextVertex(new Vertex { position = new Vector3(cx, yTop + 1.5f, Vertex.nearZ), tint = mid });
            sweep.SetNextVertex(new Vertex { position = new Vector3(cx, yBot - 1.5f, Vertex.nearZ), tint = mid });
            sweep.SetNextVertex(new Vertex { position = new Vector3(x1, yTop + 1.5f, Vertex.nearZ), tint = zero });
            sweep.SetNextVertex(new Vertex { position = new Vector3(x1, yBot - 1.5f, Vertex.nearZ), tint = zero });
            sweep.SetNextIndex(0); sweep.SetNextIndex(2); sweep.SetNextIndex(3);
            sweep.SetNextIndex(0); sweep.SetNextIndex(3); sweep.SetNextIndex(1);
            sweep.SetNextIndex(2); sweep.SetNextIndex(4); sweep.SetNextIndex(5);
            sweep.SetNextIndex(2); sweep.SetNextIndex(5); sweep.SetNextIndex(3);
        }

        // Garis tepi tipis (emas untuk quest, krem untuk biasa).
        var p = ctx.painter2D;
        float rimAlpha = actionIsQuestStyle ? Mathf.Lerp(0.66f, 0.92f, hover) : Mathf.Lerp(0.48f, 0.78f, hover);
        p.strokeColor = actionIsQuestStyle ? new Color(1f, .85f, .44f, rimAlpha) : new Color(.96f, .96f, .93f, rimAlpha);
        p.lineWidth = 1.6f;
        p.BeginPath();
        p.MoveTo(new Vector2(xSolidEnd, yTop + 0.8f));
        p.LineTo(new Vector2(rad, yTop + 0.8f));
        p.Arc(new Vector2(rad, cy), rad - 0.8f, 270f, 90f, ArcDirection.CounterClockwise);
        p.LineTo(new Vector2(xSolidEnd, yBot - 0.8f));
        p.Stroke();
    }

    private void DrawKeycapHalo(MeshGenerationContext ctx)
    {
        // Gelombang emas yang mengembang saat [E] ditekan.
        if (actionRipplePhase >= 0.99f)
        {
            return;
        }

        var p = ctx.painter2D;
        Vector2 c = ctx.visualElement.contentRect.center;
        float ease = Smooth(actionRipplePhase);
        float expand = Mathf.Lerp(21f, 34f, ease);
        p.strokeColor = new Color(1f, .90f, .46f, (1f - actionRipplePhase) * 0.88f);
        p.lineWidth = Mathf.Lerp(2.6f, 0.7f, actionRipplePhase);
        DrawRoundedRect(p, new Rect(c.x - expand, c.y - expand, expand * 2f, expand * 2f), Mathf.Lerp(10f, 15f, ease));
        p.Stroke();
    }

    private static void DrawNoticeBg(MeshGenerationContext ctx)
    {
        Rect r = ctx.visualElement.contentRect;
        if (r.width < 40f || r.height < 12f)
        {
            return;
        }

        float fade = Mathf.Min(64f, r.width * 0.16f);
        var mesh = ctx.Allocate(8, 18);
        var clear = new Color32(16, 40, 48, 0);
        var solid = new Color32(16, 40, 48, 224);
        float[] xs = { 0f, fade, r.width - fade, r.width };
        Color32[] cols = { clear, solid, solid, clear };
        for (int i = 0; i < 4; i++)
        {
            mesh.SetNextVertex(new Vertex { position = new Vector3(xs[i], 0f, Vertex.nearZ), tint = cols[i] });
            mesh.SetNextVertex(new Vertex { position = new Vector3(xs[i], r.height, Vertex.nearZ), tint = cols[i] });
        }

        for (int seg = 0; seg < 3; seg++)
        {
            var a = (ushort)(seg * 2);
            mesh.SetNextIndex(a); mesh.SetNextIndex((ushort)(a + 2)); mesh.SetNextIndex((ushort)(a + 3));
            mesh.SetNextIndex(a); mesh.SetNextIndex((ushort)(a + 3)); mesh.SetNextIndex((ushort)(a + 1));
        }

        var p = ctx.painter2D;
        p.strokeColor = new Color(.98f, .84f, .46f, .78f);
        p.lineWidth = 1.4f;
        p.BeginPath();
        p.MoveTo(new Vector2(fade * 0.7f, 1f));
        p.LineTo(new Vector2(r.width - fade * 0.7f, 1f));
        p.MoveTo(new Vector2(fade * 0.7f, r.height - 1f));
        p.LineTo(new Vector2(r.width - fade * 0.7f, r.height - 1f));
        p.Stroke();
    }

    private static void DrawQuestDiamond(MeshGenerationContext ctx)
    {
        var p = ctx.painter2D;
        Vector2 c = ctx.visualElement.contentRect.center;
        float pulse = .5f + .5f * Mathf.Sin(Time.unscaledTime * 3.2f);
        p.lineJoin = LineJoin.Round;
        p.fillColor = new Color(1f, .84f, .38f, .22f + .18f * pulse);
        DrawDiamond(p, c, 9.8f);
        p.Fill();
        p.fillColor = new Color(.98f, .78f, .28f, 1f);
        p.strokeColor = new Color(.36f, .22f, .06f, .92f);
        p.lineWidth = 1.4f;
        DrawDiamond(p, c, 7.2f);
        p.Fill();
        p.Stroke();
        p.fillColor = new Color(1f, .98f, .88f, 1f);
        DrawDiamond(p, c, 3.3f);
        p.Fill();
    }

    private static void DrawGoldenRule(MeshGenerationContext ctx)
    {
        Rect r = ctx.visualElement.contentRect;
        if (r.width <= 4f)
        {
            return;
        }

        var mesh = ctx.Allocate(4, 6);
        var left = new Color32(252, 218, 128, 245);
        var right = new Color32(252, 218, 128, 0);
        mesh.SetNextVertex(new Vertex { position = new Vector3(0f, 0f, Vertex.nearZ), tint = left });
        mesh.SetNextVertex(new Vertex { position = new Vector3(r.width, 0f, Vertex.nearZ), tint = right });
        mesh.SetNextVertex(new Vertex { position = new Vector3(r.width, r.height, Vertex.nearZ), tint = right });
        mesh.SetNextVertex(new Vertex { position = new Vector3(0f, r.height, Vertex.nearZ), tint = left });
        mesh.SetNextIndex(0); mesh.SetNextIndex(1); mesh.SetNextIndex(2);
        mesh.SetNextIndex(0); mesh.SetNextIndex(2); mesh.SetNextIndex(3);
    }

    private void DrawWaypointBeacon(MeshGenerationContext ctx)
    {
        var p = ctx.painter2D;
        Vector2 c = ctx.visualElement.contentRect.center;
        float pulse = .5f + .5f * Mathf.Sin(Time.unscaledTime * 4.0f);
        p.lineJoin = LineJoin.Round;
        p.strokeColor = new Color(1f, .88f, .46f, .52f * (1f - pulse));
        p.lineWidth = 1.8f;
        p.BeginPath();
        p.Arc(c, 10.5f + pulse * 6.5f, 0f, 360f);
        p.Stroke();
        p.fillColor = new Color(.06f, .12f, .14f, .55f);
        DrawDiamond(p, c + new Vector2(0f, 1.8f), 11.4f);
        p.Fill();
        p.fillColor = new Color(.98f, .78f, .28f, 1f);
        p.strokeColor = new Color(.36f, .22f, .06f, .95f);
        p.lineWidth = 1.8f;
        DrawDiamond(p, c, 10.4f);
        p.Fill();
        p.Stroke();
        p.fillColor = new Color(1f, .99f, .90f, 1f);
        DrawDiamond(p, c, 4.9f);
        p.Fill();

        if (markerOffscreen)
        {
            Vector2 dir = markerBearing;
            var side = new Vector2(-dir.y, dir.x);
            Vector2 basePt = c + dir * 13.5f;
            p.fillColor = new Color(1f, .92f, .58f, 1f);
            p.strokeColor = new Color(.30f, .19f, .06f, .95f);
            p.lineWidth = 1.4f;
            p.BeginPath();
            p.MoveTo(c + dir * 21.5f);
            p.LineTo(basePt + side * 5.2f);
            p.LineTo(c + dir * 15.2f);
            p.LineTo(basePt - side * 5.2f);
            p.ClosePath();
            p.Fill();
            p.Stroke();
        }
    }

    private static void DrawNpcEmblem(MeshGenerationContext ctx)
    {
        var p = ctx.painter2D;
        Vector2 c = ctx.visualElement.contentRect.center;
        float pulse = .5f + .5f * Mathf.Sin(Time.unscaledTime * 3.8f);
        p.lineJoin = LineJoin.Round;
        p.fillColor = new Color(1f, .86f, .42f, .24f + .16f * pulse);
        p.BeginPath();
        p.Arc(c, 13.5f + pulse * 2.2f, 0f, 360f);
        p.Fill();
        p.fillColor = new Color(.08f, .12f, .12f, .42f);
        DrawDiamond(p, c + new Vector2(0f, 2f), 11.2f);
        p.Fill();
        p.fillColor = new Color(.99f, .80f, .30f, 1f);
        p.strokeColor = new Color(.38f, .23f, .07f, .95f);
        p.lineWidth = 1.8f;
        DrawDiamond(p, c, 10.6f);
        p.Fill();
        p.Stroke();
        p.fillColor = new Color(1f, .98f, .88f, 1f);
        DrawDiamond(p, c, 4.8f);
        p.Fill();
    }

    private static void DrawRoundedRect(Painter2D p, Rect rect, float radius)
    {
        float r = Mathf.Min(radius, Mathf.Min(rect.width, rect.height) * 0.5f);
        p.BeginPath();
        p.MoveTo(new Vector2(rect.xMin + r, rect.yMin));
        p.LineTo(new Vector2(rect.xMax - r, rect.yMin));
        p.Arc(new Vector2(rect.xMax - r, rect.yMin + r), r, 270f, 360f, ArcDirection.Clockwise);
        p.LineTo(new Vector2(rect.xMax, rect.yMax - r));
        p.Arc(new Vector2(rect.xMax - r, rect.yMax - r), r, 0f, 90f, ArcDirection.Clockwise);
        p.LineTo(new Vector2(rect.xMin + r, rect.yMax));
        p.Arc(new Vector2(rect.xMin + r, rect.yMax - r), r, 90f, 180f, ArcDirection.Clockwise);
        p.LineTo(new Vector2(rect.xMin, rect.yMin + r));
        p.Arc(new Vector2(rect.xMin + r, rect.yMin + r), r, 180f, 270f, ArcDirection.Clockwise);
        p.ClosePath();
    }

    private static void DrawDiamond(Painter2D painter, Vector2 at, float size)
    {
        painter.BeginPath();
        painter.MoveTo(at + Vector2.up * size);
        painter.LineTo(at + Vector2.right * size);
        painter.LineTo(at - Vector2.up * size);
        painter.LineTo(at - Vector2.right * size);
        painter.ClosePath();
    }

    // ------------------------------------------------------------------ helper UI

    private static float Smooth(float value) => value * value * (3f - 2f * value);

    private static VisualElement Element(VisualElement parent, string styleClass)
    {
        var element = new VisualElement { pickingMode = PickingMode.Ignore };
        element.AddToClassList(styleClass);
        parent.Add(element);
        return element;
    }

    private Label Text(VisualElement parent, string styleClass, string text, bool display)
    {
        var label = new Label(text) { pickingMode = PickingMode.Ignore };
        label.AddToClassList(styleClass);
        if (display && displayFontAsset)
        {
            label.style.unityFontDefinition = FontDefinition.FromSDFFont(displayFontAsset);
        }

        parent.Add(label);
        return label;
    }

    private static void Visible(VisualElement element, bool visible)
    {
        element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
