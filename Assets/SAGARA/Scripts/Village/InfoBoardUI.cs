using System;
using System.IO;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

/// <summary>
/// Tampilan papan pengumuman (UI Toolkit): bingkai kayu + alas gabus dengan isi berbeda antara
/// MainVillage (Siang: orientasi & gotong royong desa) dan MainVillage_Festival (Malam: pinboard
/// multi-tempelan Festival Bahari berisi surat Bu Ratna, checklist Pulau Sagara Pulih, dan
/// sticky note hangat dari Pak Darma, Bu Sari & Kak Naya).
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(UIDocument))]
public sealed class InfoBoardUI : MonoBehaviour
{
    private static readonly Color FrameWood = new Color(0.38f, 0.24f, 0.14f);
    private static readonly Color FrameDark = new Color(0.24f, 0.15f, 0.08f);
    private static readonly Color PlankWood = new Color(0.47f, 0.31f, 0.18f);
    private static readonly Color Cork = new Color(0.72f, 0.56f, 0.38f);
    private static readonly Color Paper = new Color(0.98f, 0.96f, 0.90f);
    private static readonly Color NoteYellow = new Color(0.99f, 0.94f, 0.72f);
    private static readonly Color NoteCoral = new Color(0.99f, 0.89f, 0.84f);
    private static readonly Color NoteMint = new Color(0.89f, 0.96f, 0.90f);
    private static readonly Color Ink = new Color(0.17f, 0.16f, 0.20f);
    private static readonly Color InkSoft = new Color(0.36f, 0.33f, 0.34f);
    private static readonly Color StampInk = new Color(0.36f, 0.28f, 0.62f);
    private static readonly Color StampGreen = new Color(0.16f, 0.52f, 0.30f);
    private static readonly Color AccentTeal = new Color(0.13f, 0.45f, 0.48f);
    private static readonly Color PaintCream = new Color(0.98f, 0.92f, 0.76f);

    private const string TeamFontClass = "farming-hud-root";

    [SerializeField] private PlayerInfoBoardInteraction player;
    [SerializeField] private bool invitationOnly;

    [Header("Kop dan tanda tangan surat")]
    [SerializeField] private string kopSurat = "PEMERINTAH DESA LEMBAYUNG";
    [SerializeField] private string alamat = "Balai Desa Lembayung, Pulau Sagara";
    [SerializeField] private string jabatan = "Kepala Desa Lembayung";
    [SerializeField] private string penandatangan = "Ratna";

    [Header("Gaya (aset UI 3D yang sama dengan HUD Dermaga)")]
    [SerializeField] private FontAsset titleFont;
    [SerializeField] private FontAsset bodyFont;
    [SerializeField] private Texture2D keycapTexture;

    private VisualElement container;
    private VisualElement promptRow;
    private Label prompt;
    private VisualElement scrim;
    private VisualElement column;
    private Label headerLabel;
    private VisualElement paperWrap;
    private VisualElement sideColumn;
    private Label subjectLabel;
    private VisualElement list;
    private InfoBoard shownBoard;
    private Label invitationBody;
    private Action closeInvitation;
    private bool isFestivalScene;
    private float openTime;
    private float boardVis;

    private void OnEnable()
    {
        if (!invitationOnly && player == null)
        {
            player = FindFirstObjectByType<PlayerInfoBoardInteraction>();
        }

        isFestivalScene = gameObject.scene.name.IndexOf("Festival", StringComparison.OrdinalIgnoreCase) >= 0
                          || FindFirstObjectByType<FestivalEnding>() != null;

        container = new VisualElement { pickingMode = PickingMode.Ignore };
        container.AddToClassList(TeamFontClass);
        FillScreen(container);
        container.style.justifyContent = Justify.Center;
        container.style.alignItems = Align.Center;
        if (bodyFont)
        {
            container.style.unityFontDefinition = FontDefinition.FromSDFFont(bodyFont);
        }

        promptRow = new VisualElement { pickingMode = PickingMode.Ignore };
        promptRow.style.position = Position.Absolute;
        promptRow.style.left = 0;
        promptRow.style.right = 0;
        promptRow.style.bottom = 40;
        promptRow.style.flexDirection = FlexDirection.Row;
        promptRow.style.justifyContent = Justify.Center;
        prompt = new Label();
        prompt.style.fontSize = 22;
        prompt.style.color = Color.white;
        prompt.style.backgroundColor = new Color(0f, 0f, 0f, 0.65f);
        SetPadding(prompt, 10, 20);
        SetRadius(prompt, 10);
        promptRow.Add(prompt);

        scrim = new VisualElement { pickingMode = PickingMode.Ignore };
        FillScreen(scrim);
        scrim.style.backgroundColor = new Color(0.03f, 0.05f, 0.08f, 0.62f);

        column = new VisualElement { pickingMode = PickingMode.Ignore };
        if (invitationOnly)
        {
            column.style.width = Length.Percent(88f);
            column.style.maxWidth = 650;
            column.style.flexShrink = 0;
            column.Add(BuildPaper("SURAT UNDANGAN"));
        }
        else
        {
            column.style.width = Length.Percent(isFestivalScene ? 72f : 64f);
            column.style.minWidth = 780;
            column.style.maxWidth = 1040;
            column.Add(BuildBoard());
        }
        column.Add(BuildCloseHint());

        container.Add(scrim);
        container.Add(column);
        container.Add(promptRow);

        shownBoard = null;
        boardVis = 0f;
        Refresh();
    }

    private void OnDisable()
    {
        container?.RemoveFromHierarchy();
        shownBoard = null;
        closeInvitation = null;
    }

    internal void ShowInvitation(string subject, string body, Action close)
    {
        subjectLabel.text = subject;
        invitationBody.text = body;
        closeInvitation = close;
        openTime = Time.unscaledTime;
        Refresh();
    }

    internal void HideInvitation()
    {
        closeInvitation = null;
        boardVis = 0f;
        if (container != null) Refresh();
    }

    private void Update()
    {
        Refresh();
    }

    private void EnsureAttached()
    {
        VisualElement root = GetComponent<UIDocument>().rootVisualElement;
        if (root == null) return;

        root.pickingMode = PickingMode.Ignore;
        FillScreen(root);

        if (container.parent != root)
        {
            container.RemoveFromHierarchy();
            root.Add(container);
        }
    }

    private void Refresh()
    {
        if (container == null) return;
        EnsureAttached();

        if (invitationOnly)
        {
            promptRow.style.display = DisplayStyle.None;
            Animate(closeInvitation != null);
            return;
        }

        if (player == null) player = FindFirstObjectByType<PlayerInfoBoardInteraction>();

        bool reading = player != null && player.IsReading;
        string promptText = reading || player == null || VillageHud.Active ? string.Empty : player.ActionPrompt;
        promptRow.style.display = promptText.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        prompt.text = promptText;

        InfoBoard open = reading ? player.OpenBoard : null;
        if (open != shownBoard)
        {
            shownBoard = open;
            if (open != null)
            {
                Fill(open);
                openTime = Time.unscaledTime;
            }
        }

        Animate(reading);
    }

    // ------------------------------------------------------------------ susunan papan multi-tempelan

    private VisualElement BuildBoard()
    {
        var board = new VisualElement { pickingMode = PickingMode.Ignore };
        board.style.paddingTop = 74;
        board.style.paddingBottom = 30;
        board.style.paddingLeft = 34;
        board.style.paddingRight = 34;
        board.generateVisualContent += DrawBoard;

        headerLabel = new Label(isFestivalScene ? "PAPAN FESTIVAL BAHARI" : "PAPAN INFORMASI DESA")
        {
            pickingMode = PickingMode.Ignore
        };
        headerLabel.style.position = Position.Absolute;
        headerLabel.style.left = 0;
        headerLabel.style.right = 0;
        headerLabel.style.top = 10;
        headerLabel.style.height = 50;
        headerLabel.style.fontSize = 23;
        headerLabel.style.letterSpacing = 5;
        headerLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
        headerLabel.style.color = PaintCream;
        headerLabel.style.textShadow = new TextShadow { offset = new Vector2(0f, 2f), blurRadius = 0f, color = new Color(0.15f, 0.08f, 0.03f, 0.9f) };
        UseTitleFont(headerLabel);
        board.Add(headerLabel);

        // Layout 2 kolom di atas alas gabus: Kiri = Surat Resmi Bu Ratna, Kanan = Tempelan Hidup Warga / Peta Desa!
        var pinArea = new VisualElement { pickingMode = PickingMode.Ignore };
        pinArea.style.flexDirection = FlexDirection.Row;
        pinArea.style.alignItems = Align.Stretch;

        var leftCol = BuildPaper();
        leftCol.style.flexGrow = 1.38f;
        leftCol.style.flexBasis = 0;
        pinArea.Add(leftCol);

        sideColumn = new VisualElement { pickingMode = PickingMode.Ignore };
        sideColumn.style.flexGrow = 1.0f;
        sideColumn.style.flexBasis = 0;
        sideColumn.style.marginLeft = 18;
        sideColumn.style.justifyContent = Justify.SpaceBetween;
        pinArea.Add(sideColumn);

        board.Add(pinArea);
        return board;
    }

    private VisualElement BuildPaper(string headingText = "PENGUMUMAN")
    {
        paperWrap = new VisualElement { pickingMode = PickingMode.Ignore };
        paperWrap.style.marginLeft = 6;
        paperWrap.style.marginRight = 4;

        paperWrap.Add(Shadow(3f, 0.16f));
        paperWrap.Add(Shadow(7f, 0.12f));

        var paper = new VisualElement { pickingMode = PickingMode.Ignore };
        paper.style.backgroundColor = Paper;
        paper.style.paddingTop = 24;
        paper.style.paddingBottom = 20;
        paper.style.paddingLeft = 32;
        paper.style.paddingRight = 32;
        SetRadius(paper, 2);

        var kop = MakeLabel(kopSurat, 18, Ink, TextAnchor.MiddleCenter);
        kop.style.letterSpacing = 1.6f;
        UseTitleFont(kop);
        paper.Add(kop);

        var address = MakeLabel(alamat, 12.5f, InkSoft, TextAnchor.MiddleCenter);
        address.style.marginTop = 2;
        paper.Add(address);

        var rule = new VisualElement { pickingMode = PickingMode.Ignore };
        rule.style.height = 8;
        rule.style.marginTop = 8;
        rule.style.marginBottom = 12;
        rule.generateVisualContent += DrawKopRule;
        paper.Add(rule);

        var heading = MakeLabel(headingText, 17, Ink, TextAnchor.MiddleCenter);
        heading.style.alignSelf = Align.Center;
        heading.style.letterSpacing = 2.5f;
        heading.style.borderBottomWidth = 2;
        heading.style.borderBottomColor = Ink;
        heading.style.paddingBottom = 1;
        UseTitleFont(heading);
        paper.Add(heading);

        subjectLabel = MakeLabel(string.Empty, 13.5f, InkSoft, TextAnchor.MiddleCenter);
        subjectLabel.style.marginTop = 4;
        subjectLabel.style.marginBottom = 12;
        paper.Add(subjectLabel);

        list = new VisualElement { pickingMode = PickingMode.Ignore };
        paper.Add(list);
        if (invitationOnly)
        {
            invitationBody = MakeLabel(string.Empty, 17, Ink, TextAnchor.UpperLeft);
            invitationBody.style.whiteSpace = WhiteSpace.Normal;
            list.Add(invitationBody);
        }

        paper.Add(BuildSignature());
        paperWrap.Add(paper);

        paperWrap.Add(Tape(-9f, true));
        paperWrap.Add(Tape(-9f, false));
        return paperWrap;
    }

    private void PopulateSideNotes()
    {
        sideColumn.Clear();
        if (isFestivalScene)
        {
            // 1. Kartu Checklist "Pulau Sagara Pulih" + temuan Jurnal asli dari save!
            sideColumn.Add(BuildRecoveryChecklistCard());
            // 2. Sticky note Pak Darma
            sideColumn.Add(BuildStickyNote(
                "Catatan Pak Darma",
                "\"Ikan & terumbu karang mulai ramai lagi di dermaga. Terima kasih sudah pulang dan merawat pantai kita, Nak!\"",
                "— Pak Darma, Nelayan Dermaga",
                NoteYellow,
                -1.8f,
                new Color(0.84f, 0.24f, 0.22f)));
            // 3. Sticky note Bu Sari & Kak Naya
            sideColumn.Add(BuildStickyNote(
                "Zona Festival Bahari",
                "\"Ikan bakar Pak Darma mengepul di sisi kiri, Es Kelapa Muda segar di sisi kanan, dan meja makan bersama menanti di sisi selatan alun-alun!\"",
                "— Bu Sari & Kak Naya",
                NoteCoral,
                1.6f,
                AccentTeal));
        }
        else
        {
            // Mode Siang (MainVillage): Kartu Peta Singkat Desa + Sticky Note Ramah
            sideColumn.Add(BuildVillageGuideCard());
            sideColumn.Add(BuildStickyNote(
                "Pesan Bu Ratna",
                "\"Desa Lembayung masih berbenah seusai badai. Kalau bingung mulai dari mana, mampir saja ke teras Balai Desa ya!\"",
                "— Bu Ratna, Kepala Desa",
                NoteYellow,
                -1.4f,
                new Color(0.84f, 0.24f, 0.22f)));
            sideColumn.Add(BuildStickyNote(
                "Kabar dari Dermaga",
                "\"Pak Darma butuh bantuan membereskan pantai dan memperbaiki dermaga tua. Ikuti jalan tenggara dari Alun-Alun.\"",
                "— Catatan Warga",
                NoteMint,
                1.5f,
                AccentTeal));
        }
    }

    private VisualElement BuildRecoveryChecklistCard()
    {
        var wrap = new VisualElement { pickingMode = PickingMode.Ignore };
        wrap.style.marginBottom = 14;
        wrap.style.rotate = new Rotate(1.2f);
        wrap.Add(Shadow(4f, 0.16f));

        var card = new VisualElement { pickingMode = PickingMode.Ignore };
        card.style.backgroundColor = NoteMint;
        card.style.paddingTop = 16;
        card.style.paddingBottom = 14;
        card.style.paddingLeft = 18;
        card.style.paddingRight = 18;
        card.style.borderLeftWidth = 4;
        card.style.borderLeftColor = StampGreen;
        SetRadius(card, 3);

        var title = MakeLabel("PULAU SAGARA PULIH", 14.5f, StampGreen, TextAnchor.UpperLeft);
        title.style.letterSpacing = 1.2f;
        title.style.marginBottom = 8;
        UseTitleFont(title);
        card.Add(title);

        string[] doneItems =
        {
            "Desa & Alun-Alun bersih kembali",
            "Rumah & kebun warga terawat",
            "Dermaga & perahu nelayan pulih",
            "Mangrove & terumbu karang hidup",
        };
        foreach (string item in doneItems)
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.marginBottom = 4f;

            var checkIcon = new VisualElement { pickingMode = PickingMode.Ignore };
            checkIcon.style.width = 14;
            checkIcon.style.height = 14;
            checkIcon.style.marginRight = 8;
            checkIcon.style.flexShrink = 0;
            checkIcon.generateVisualContent += DrawCheckmarkIcon;
            row.Add(checkIcon);

            var lbl = MakeLabel(item, 13f, Ink, TextAnchor.UpperLeft);
            lbl.style.flexShrink = 1;
            lbl.style.whiteSpace = WhiteSpace.Normal;
            row.Add(lbl);
            card.Add(row);
        }

        // Baca jumlah temuan ikan & karang nyata dari quest-progress.json (fallback aman bila belum ada)
        TryReadJournalSummary(out int fishCount, out int coralCount);
        string summary = (fishCount > 0 || coralCount > 0)
            ? $"Jurnal Pesisir: {fishCount} jenis ikan & {coralCount} karang tercatat!"
            : "Seluruh warga berterima kasih atas kerja kerasmu!";
        var footer = MakeLabel(summary, 12f, AccentTeal, TextAnchor.UpperLeft);
        footer.style.marginTop = 6;
        footer.style.unityFontStyleAndWeight = FontStyle.Bold;
        footer.style.whiteSpace = WhiteSpace.Normal;
        card.Add(footer);

        // Stempel kecil "PULIH" di kanan atas kartu
        var badge = MakeLabel("PULIH", 10, StampGreen, TextAnchor.MiddleCenter);
        badge.style.position = Position.Absolute;
        badge.style.right = 10;
        badge.style.top = 10;
        badge.style.paddingLeft = 6;
        badge.style.paddingRight = 6;
        badge.style.paddingTop = 2;
        badge.style.paddingBottom = 2;
        badge.style.borderTopWidth = 1.5f;
        badge.style.borderBottomWidth = 1.5f;
        badge.style.borderLeftWidth = 1.5f;
        badge.style.borderRightWidth = 1.5f;
        badge.style.borderTopColor = StampGreen;
        badge.style.borderBottomColor = StampGreen;
        badge.style.borderLeftColor = StampGreen;
        badge.style.borderRightColor = StampGreen;
        badge.style.rotate = new Rotate(10f);
        badge.style.opacity = 0.85f;
        UseTitleFont(badge);
        card.Add(badge);

        wrap.Add(card);
        wrap.Add(PushPin(StampGreen));
        return wrap;
    }

    private VisualElement BuildVillageGuideCard()
    {
        var wrap = new VisualElement { pickingMode = PickingMode.Ignore };
        wrap.style.marginBottom = 14;
        wrap.style.rotate = new Rotate(1.1f);
        wrap.Add(Shadow(4f, 0.16f));

        var card = new VisualElement { pickingMode = PickingMode.Ignore };
        card.style.backgroundColor = Paper;
        card.style.paddingTop = 16;
        card.style.paddingBottom = 14;
        card.style.paddingLeft = 18;
        card.style.paddingRight = 18;
        card.style.borderLeftWidth = 4;
        card.style.borderLeftColor = AccentTeal;
        SetRadius(card, 3);

        var title = MakeLabel("ARAH DESA LEMBAYUNG", 14.5f, AccentTeal, TextAnchor.UpperLeft);
        title.style.letterSpacing = 1.2f;
        title.style.marginBottom = 8;
        UseTitleFont(title);
        card.Add(title);

        string[] dirs =
        {
            "•  Utara: Balai Desa & Rumah Warga",
            "•  Barat: Rumah Peninggalan & Kebun",
            "•  Tenggara: Pantai & Dermaga Pak Darma",
            "•  Tengah: Alun-Alun Desa Lembayung",
        };
        foreach (string d in dirs)
        {
            var row = MakeLabel(d, 13f, Ink, TextAnchor.UpperLeft);
            row.style.marginBottom = 4;
            row.style.whiteSpace = WhiteSpace.Normal;
            card.Add(row);
        }

        wrap.Add(card);
        wrap.Add(PushPin(AccentTeal));
        return wrap;
    }

    private VisualElement BuildStickyNote(string headingText, string bodyText, string authorText, Color bgColor, float angleDeg, Color pinColor)
    {
        var wrap = new VisualElement { pickingMode = PickingMode.Ignore };
        wrap.style.marginBottom = 12;
        wrap.style.rotate = new Rotate(angleDeg);
        wrap.Add(Shadow(4f, 0.16f));

        var note = new VisualElement { pickingMode = PickingMode.Ignore };
        note.style.backgroundColor = bgColor;
        note.style.paddingTop = 16;
        note.style.paddingBottom = 12;
        note.style.paddingLeft = 16;
        note.style.paddingRight = 16;
        SetRadius(note, 2);

        var head = MakeLabel(headingText, 13.5f, Ink, TextAnchor.UpperLeft);
        head.style.marginBottom = 5;
        UseTitleFont(head);
        note.Add(head);

        var body = MakeLabel(bodyText, 12.8f, Ink, TextAnchor.UpperLeft);
        body.style.whiteSpace = WhiteSpace.Normal;
        body.style.marginBottom = 6;
        note.Add(body);

        var author = MakeLabel(authorText, 11.5f, InkSoft, TextAnchor.MiddleRight);
        author.style.unityFontStyleAndWeight = FontStyle.Italic;
        note.Add(author);

        wrap.Add(note);
        wrap.Add(PushPin(pinColor));
        return wrap;
    }

    private static VisualElement PushPin(Color color)
    {
        var pin = new VisualElement { pickingMode = PickingMode.Ignore };
        pin.style.position = Position.Absolute;
        pin.style.top = -6;
        pin.style.alignSelf = Align.Center;
        pin.style.width = 14;
        pin.style.height = 14;
        pin.style.backgroundColor = color;
        SetRadius(pin, 7);
        pin.style.borderBottomWidth = 2;
        pin.style.borderBottomColor = new Color(0f, 0f, 0f, 0.35f);
        return pin;
    }

    [Serializable]
    private sealed class MinimalQuestSave
    {
        public string[] discoveredFish;
        public string[] discoveredCorals;
    }

    private static void TryReadJournalSummary(out int fishCount, out int coralCount)
    {
        fishCount = 0;
        coralCount = 0;
        try
        {
            string path = Path.Combine(Application.persistentDataPath, "DermagaV2", "quest-progress.json");
            if (!File.Exists(path)) return;
            var data = JsonUtility.FromJson<MinimalQuestSave>(File.ReadAllText(path));
            if (data != null)
            {
                fishCount = data.discoveredFish != null ? data.discoveredFish.Length : 0;
                coralCount = data.discoveredCorals != null ? data.discoveredCorals.Length : 0;
            }
        }
        catch
        {
            // Fallback aman bila file sedang tidak tersedia.
        }
    }

    private VisualElement BuildSignature()
    {
        var block = new VisualElement { pickingMode = PickingMode.Ignore };
        block.style.alignSelf = Align.FlexEnd;
        block.style.alignItems = Align.Center;
        block.style.width = 210;
        block.style.marginTop = 8;

        block.Add(MakeLabel(jabatan, 13.5f, Ink, TextAnchor.MiddleCenter));

        var signArea = new VisualElement { pickingMode = PickingMode.Ignore };
        signArea.style.width = 185;
        signArea.style.height = 54;

        var stamp = new VisualElement { pickingMode = PickingMode.Ignore };
        stamp.style.position = Position.Absolute;
        stamp.style.left = -40;
        stamp.style.top = -8;
        stamp.style.width = 74;
        stamp.style.height = 74;
        stamp.style.opacity = 0.72f;
        stamp.style.rotate = new Rotate(-14f);
        stamp.style.justifyContent = Justify.Center;
        stamp.generateVisualContent += DrawStamp;
        var stampText = MakeLabel("DESA\nLEMBAYUNG", 8, StampInk, TextAnchor.MiddleCenter);
        stampText.style.unityFontStyleAndWeight = FontStyle.Bold;
        stamp.Add(stampText);
        signArea.Add(stamp);

        var scribble = new VisualElement { pickingMode = PickingMode.Ignore };
        scribble.style.position = Position.Absolute;
        scribble.style.left = 26;
        scribble.style.right = 16;
        scribble.style.top = 4;
        scribble.style.bottom = 4;
        scribble.generateVisualContent += DrawSignature;
        signArea.Add(scribble);
        block.Add(signArea);

        var name = MakeLabel(penandatangan.ToUpperInvariant(), 14, Ink, TextAnchor.MiddleCenter);
        name.style.unityFontStyleAndWeight = FontStyle.Bold;
        name.style.borderBottomWidth = 1.5f;
        name.style.borderBottomColor = Ink;
        block.Add(name);
        return block;
    }

    private VisualElement BuildCloseHint()
    {
        var row = new VisualElement { pickingMode = PickingMode.Ignore };
        row.style.flexDirection = FlexDirection.Row;
        row.style.alignItems = Align.Center;
        row.style.alignSelf = Align.Center;
        row.style.marginTop = 14;
        row.Add(Keycap("E"));
        var text = new Label("Tutup") { pickingMode = PickingMode.Ignore };
        text.style.fontSize = 17;
        text.style.color = new Color(1f, 0.96f, 0.88f);
        text.style.textShadow = new TextShadow { offset = new Vector2(0f, 1f), blurRadius = 2f, color = new Color(0f, 0f, 0f, 0.8f) };
        row.Add(text);
        if (invitationOnly)
        {
            row.pickingMode = PickingMode.Position;
            row.RegisterCallback<ClickEvent>(_ => closeInvitation?.Invoke());
        }
        return row;
    }

    private void Fill(InfoBoard source)
    {
        subjectLabel.text = "tentang " + source.Title;
        list.Clear();
        for (int i = 0; i < source.EntryCount; i++)
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.marginBottom = 8;

            var number = MakeLabel((i + 1) + ".", 15, Ink, TextAnchor.UpperLeft);
            number.style.width = 24;
            number.style.flexShrink = 0;
            row.Add(number);

            var text = MakeLabel(source.GetEntry(i), 15, Ink, TextAnchor.UpperLeft);
            text.style.flexGrow = 1;
            text.style.flexShrink = 1;
            text.style.whiteSpace = WhiteSpace.Normal;
            row.Add(text);
            list.Add(row);
        }

        PopulateSideNotes();
    }

    // ------------------------------------------------------------------ animasi

    private void Animate(bool reading)
    {
        boardVis = Mathf.MoveTowards(boardVis, reading ? 1f : 0f, Time.unscaledDeltaTime * (reading ? 3.5f : 7f));
        bool show = boardVis > 0.001f;
        scrim.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
        column.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
        if (!show) return;

        float e = EaseOut(boardVis);
        scrim.style.opacity = e;
        column.style.opacity = e;
        column.style.translate = new Translate(0f, (1f - e) * 30f, 0f);

        float k = EaseOut(Mathf.Clamp01((Time.unscaledTime - openTime - 0.10f) / 0.32f));
        paperWrap.style.opacity = k;
        paperWrap.style.translate = new Translate(0f, (1f - k) * -10f, 0f);
        paperWrap.style.rotate = new Rotate(-0.5f * k);

        if (sideColumn != null)
        {
            float k2 = EaseOut(Mathf.Clamp01((Time.unscaledTime - openTime - 0.18f) / 0.35f));
            sideColumn.style.opacity = k2;
            sideColumn.style.translate = new Translate((1f - k2) * 14f, 0f, 0f);
        }
    }

    private static float EaseOut(float t) => 1f - Mathf.Pow(1f - t, 3f);

    // ------------------------------------------------------------------ gambar (Painter2D)

    private static void DrawBoard(MeshGenerationContext ctx)
    {
        var full = new Rect(Vector2.zero, ctx.visualElement.layout.size);
        if (full.width < 40f || full.height < 80f) return;

        var p = ctx.painter2D;
        p.fillColor = new Color(0f, 0f, 0f, 0.35f);
        RoundedRect(p, new Rect(full.x + 8f, full.y + 10f, full.width, full.height), 6f);
        p.Fill();

        p.fillColor = FrameDark;
        RoundedRect(p, full, 6f);
        p.Fill();
        Rect wood = new Rect(full.x + 3f, full.y + 3f, full.width - 6f, full.height - 6f);
        p.fillColor = FrameWood;
        RoundedRect(p, wood, 4f);
        p.Fill();
        Line(p, new Vector2(wood.x + 6f, wood.y + 1.5f), new Vector2(wood.xMax - 6f, wood.y + 1.5f), new Color(1f, 0.82f, 0.6f, 0.35f), 2f);

        Rect plank = new Rect(wood.x + 14f, wood.y + 10f, wood.width - 28f, 48f);
        p.fillColor = FrameDark;
        p.BeginPath();
        AddRect(p, new Rect(plank.x, plank.y + 3f, plank.width, plank.height));
        p.Fill();
        p.fillColor = PlankWood;
        p.BeginPath();
        AddRect(p, plank);
        p.Fill();
        var rng = new System.Random(11);
        for (int i = 0; i < 5; i++)
        {
            float y = plank.y + 8f + i * 8f + (float)rng.NextDouble() * 3f;
            float wave = 1.5f + (float)rng.NextDouble() * 2f;
            p.strokeColor = new Color(0.32f, 0.2f, 0.11f, 0.35f);
            p.lineWidth = 1.2f;
            p.BeginPath();
            p.MoveTo(new Vector2(plank.x + 6f, y));
            p.BezierCurveTo(new Vector2(plank.x + plank.width * 0.3f, y - wave), new Vector2(plank.x + plank.width * 0.6f, y + wave), new Vector2(plank.xMax - 6f, y));
            p.Stroke();
        }

        Nail(p, new Vector2(plank.x + 14f, plank.center.y));
        Nail(p, new Vector2(plank.xMax - 14f, plank.center.y));

        Rect cork = new Rect(wood.x + 14f, plank.yMax + 8f, wood.width - 28f, wood.yMax - plank.yMax - 22f);
        p.fillColor = FrameDark;
        p.BeginPath();
        AddRect(p, new Rect(cork.x - 2f, cork.y - 2f, cork.width + 4f, cork.height + 4f));
        p.Fill();
        p.fillColor = Cork;
        p.BeginPath();
        AddRect(p, cork);
        p.Fill();
        int dots = Mathf.RoundToInt(cork.width * cork.height / 280f);
        for (int i = 0; i < dots; i++)
        {
            var c = new Vector2(cork.x + 2f + (float)rng.NextDouble() * (cork.width - 4f), cork.y + 2f + (float)rng.NextDouble() * (cork.height - 4f));
            bool dark = rng.NextDouble() < 0.65;
            p.fillColor = dark ? new Color(0.45f, 0.31f, 0.18f, 0.35f) : new Color(0.88f, 0.74f, 0.55f, 0.45f);
            p.BeginPath();
            p.Arc(c, 0.8f + (float)rng.NextDouble() * 1.3f, 0f, 360f);
            p.Fill();
        }

        p.fillColor = new Color(0.15f, 0.08f, 0.03f, 0.25f);
        p.BeginPath();
        AddRect(p, new Rect(cork.x, cork.y, cork.width, 5f));
        p.Fill();
    }

    private static void DrawCheckmarkIcon(MeshGenerationContext ctx)
    {
        var p = ctx.painter2D;
        Rect r = new Rect(Vector2.zero, ctx.visualElement.layout.size);
        Vector2 c = r.center;
        float rad = Mathf.Min(r.width, r.height) * 0.5f - 0.5f;
        p.fillColor = StampGreen;
        p.BeginPath();
        p.Arc(c, rad, 0f, 360f);
        p.Fill();

        p.strokeColor = Color.white;
        p.lineWidth = 2.0f;
        p.lineCap = LineCap.Round;
        p.lineJoin = LineJoin.Round;
        p.BeginPath();
        p.MoveTo(new Vector2(r.x + r.width * 0.26f, r.y + r.height * 0.52f));
        p.LineTo(new Vector2(r.x + r.width * 0.44f, r.y + r.height * 0.70f));
        p.LineTo(new Vector2(r.x + r.width * 0.76f, r.y + r.height * 0.34f));
        p.Stroke();
    }

    private static void DrawKopRule(MeshGenerationContext ctx)
    {
        Rect r = new Rect(Vector2.zero, ctx.visualElement.layout.size);
        var p = ctx.painter2D;
        Line(p, new Vector2(r.x, r.y + 2f), new Vector2(r.xMax, r.y + 2f), Ink, 3f);
        Line(p, new Vector2(r.x, r.y + 6.5f), new Vector2(r.xMax, r.y + 6.5f), Ink, 1f);
    }

    private static void DrawSignature(MeshGenerationContext ctx)
    {
        Rect r = new Rect(Vector2.zero, ctx.visualElement.layout.size);
        if (r.width < 20f) return;

        var p = ctx.painter2D;
        p.strokeColor = new Color(0.12f, 0.16f, 0.38f, 0.92f);
        p.lineWidth = 2f;
        p.lineJoin = LineJoin.Round;
        p.lineCap = LineCap.Round;
        Vector2 P(float x, float y) => new Vector2(r.x + r.width * x, r.y + r.height * y);
        p.BeginPath();
        p.MoveTo(P(0.02f, 0.72f));
        p.BezierCurveTo(P(0.10f, 0.05f), P(0.22f, 0.05f), P(0.20f, 0.65f));
        p.BezierCurveTo(P(0.19f, 0.95f), P(0.32f, 0.35f), P(0.38f, 0.55f));
        p.BezierCurveTo(P(0.44f, 0.80f), P(0.50f, 0.30f), P(0.56f, 0.52f));
        p.BezierCurveTo(P(0.62f, 0.75f), P(0.70f, 0.25f), P(0.78f, 0.45f));
        p.BezierCurveTo(P(0.84f, 0.60f), P(0.90f, 0.55f), P(0.98f, 0.30f));
        p.Stroke();
        p.lineWidth = 1.4f;
        p.BeginPath();
        p.MoveTo(P(0.08f, 0.88f));
        p.BezierCurveTo(P(0.35f, 0.78f), P(0.65f, 0.80f), P(0.92f, 0.70f));
        p.Stroke();
    }

    private static void DrawStamp(MeshGenerationContext ctx)
    {
        Rect r = new Rect(Vector2.zero, ctx.visualElement.layout.size);
        var p = ctx.painter2D;
        Vector2 c = r.center;
        float radius = Mathf.Min(r.width, r.height) * 0.5f - 2f;
        p.strokeColor = StampInk;
        p.lineWidth = 2.8f;
        p.BeginPath();
        p.Arc(c, radius, 0f, 360f);
        p.Stroke();
        p.lineWidth = 1.1f;
        p.BeginPath();
        p.Arc(c, radius - 5.5f, 0f, 360f);
        p.Stroke();
        p.fillColor = StampInk;
        Star(p, c + new Vector2(0f, -radius + 12f), 4f);
        Star(p, c + new Vector2(0f, radius - 12f), 4f);
    }

    private static void Star(Painter2D p, Vector2 center, float size)
    {
        p.BeginPath();
        for (int i = 0; i < 10; i++)
        {
            float angle = (i * 36f - 90f) * Mathf.Deg2Rad;
            float len = i % 2 == 0 ? size : size * 0.45f;
            var point = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * len;
            if (i == 0) p.MoveTo(point);
            else p.LineTo(point);
        }
        p.ClosePath();
        p.Fill();
    }

    private static void Nail(Painter2D p, Vector2 c)
    {
        p.fillColor = new Color(0.15f, 0.09f, 0.04f, 0.6f);
        p.BeginPath();
        p.Arc(c + new Vector2(0.5f, 1.5f), 4.5f, 0f, 360f);
        p.Fill();
        p.fillColor = new Color(0.66f, 0.63f, 0.58f);
        p.BeginPath();
        p.Arc(c, 4f, 0f, 360f);
        p.Fill();
        p.fillColor = new Color(0.9f, 0.88f, 0.84f);
        p.BeginPath();
        p.Arc(c + new Vector2(-1.2f, -1.2f), 1.3f, 0f, 360f);
        p.Fill();
    }

    private static void Line(Painter2D p, Vector2 a, Vector2 b, Color color, float width)
    {
        p.strokeColor = color;
        p.lineWidth = width;
        p.BeginPath();
        p.MoveTo(a);
        p.LineTo(b);
        p.Stroke();
    }

    private static void AddRect(Painter2D p, Rect r)
    {
        p.MoveTo(new Vector2(r.xMin, r.yMin));
        p.LineTo(new Vector2(r.xMax, r.yMin));
        p.LineTo(new Vector2(r.xMax, r.yMax));
        p.LineTo(new Vector2(r.xMin, r.yMax));
        p.ClosePath();
    }

    private static void RoundedRect(Painter2D p, Rect rect, float radius)
    {
        float r = Mathf.Min(radius, Mathf.Min(rect.width, rect.height) * 0.5f);
        p.BeginPath();
        p.MoveTo(new Vector2(rect.xMin + r, rect.yMin));
        p.LineTo(new Vector2(rect.xMax - r, rect.yMin));
        p.Arc(new Vector2(rect.xMax - r, rect.yMin + r), r, 270f, 360f);
        p.LineTo(new Vector2(rect.xMax, rect.yMax - r));
        p.Arc(new Vector2(rect.xMax - r, rect.yMax - r), r, 0f, 90f);
        p.LineTo(new Vector2(rect.xMin + r, rect.yMax));
        p.Arc(new Vector2(rect.xMin + r, rect.yMax - r), r, 90f, 180f);
        p.LineTo(new Vector2(rect.xMin, rect.yMin + r));
        p.Arc(new Vector2(rect.xMin + r, rect.yMin + r), r, 180f, 270f);
        p.ClosePath();
    }

    // ------------------------------------------------------------------ elemen kecil

    private static VisualElement Shadow(float offset, float alpha)
    {
        var shadow = new VisualElement { pickingMode = PickingMode.Ignore };
        shadow.style.position = Position.Absolute;
        shadow.style.left = offset * 0.5f;
        shadow.style.right = -offset * 0.5f;
        shadow.style.top = offset;
        shadow.style.bottom = -offset;
        shadow.style.backgroundColor = new Color(0.1f, 0.05f, 0.01f, alpha);
        return shadow;
    }

    private static VisualElement Tape(float top, bool left)
    {
        var tape = new VisualElement { pickingMode = PickingMode.Ignore };
        tape.style.position = Position.Absolute;
        tape.style.top = top;
        tape.style.width = 86;
        tape.style.height = 24;
        if (left) tape.style.left = -22;
        else tape.style.right = -22;
        tape.style.rotate = new Rotate(left ? -32f : 30f);
        tape.style.backgroundColor = new Color(0.96f, 0.92f, 0.78f, 0.62f);
        tape.style.borderLeftWidth = 1;
        tape.style.borderRightWidth = 1;
        tape.style.borderLeftColor = new Color(0.75f, 0.68f, 0.52f, 0.5f);
        tape.style.borderRightColor = new Color(0.75f, 0.68f, 0.52f, 0.5f);
        return tape;
    }

    private VisualElement Keycap(string key)
    {
        var cap = new Label(key) { pickingMode = PickingMode.Ignore };
        cap.style.width = key.Length > 1 ? 50 : 40;
        cap.style.height = 40;
        cap.style.marginRight = 6;
        cap.style.paddingBottom = 4;
        cap.style.fontSize = key.Length > 1 ? 14 : 18;
        cap.style.unityTextAlign = TextAnchor.MiddleCenter;
        cap.style.color = new Color(0.17f, 0.12f, 0.05f);
        UseTitleFont(cap);

        if (keycapTexture)
        {
            cap.style.backgroundImage = new StyleBackground(keycapTexture);
            cap.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
        }
        else
        {
            cap.style.backgroundColor = new Color(1f, 0.95f, 0.84f);
            SetRadius(cap, 8);
        }
        return cap;
    }

    private static Label MakeLabel(string text, float size, Color color, TextAnchor align)
    {
        var label = new Label(text) { pickingMode = PickingMode.Ignore };
        label.style.fontSize = size;
        label.style.color = color;
        label.style.unityTextAlign = align;
        label.style.marginLeft = 0;
        label.style.marginRight = 0;
        label.style.paddingLeft = 0;
        label.style.paddingRight = 0;
        return label;
    }

    private void UseTitleFont(VisualElement e)
    {
        if (titleFont) e.style.unityFontDefinition = FontDefinition.FromSDFFont(titleFont);
    }

    private static void FillScreen(VisualElement e)
    {
        e.style.position = Position.Absolute;
        e.style.left = 0;
        e.style.right = 0;
        e.style.top = 0;
        e.style.bottom = 0;
    }

    private static void SetPadding(VisualElement e, float vertical, float horizontal)
    {
        e.style.paddingTop = vertical;
        e.style.paddingBottom = vertical;
        e.style.paddingLeft = horizontal;
        e.style.paddingRight = horizontal;
    }

    private static void SetRadius(VisualElement e, float radius)
    {
        e.style.borderTopLeftRadius = radius;
        e.style.borderTopRightRadius = radius;
        e.style.borderBottomLeftRadius = radius;
        e.style.borderBottomRightRadius = radius;
    }
}
