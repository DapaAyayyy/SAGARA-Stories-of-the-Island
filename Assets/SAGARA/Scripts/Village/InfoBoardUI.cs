using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

/// <summary>
/// Tampilan papan informasi (UI Toolkit): papan pengumuman desa berbingkai kayu dengan alas gabus,
/// berisi SATU lembar surat pengumuman yang ditempel selotip. Suratnya bergaya surat desa sungguhan:
/// kop surat "PEMERINTAH DESA LEMBAYUNG" dengan garis ganda, isi bernomor, lalu tanda tangan dan cap
/// Kepala Desa. Bingkai, gabus, garis kop, tanda tangan, dan cap digambar dengan Painter2D (tanpa gambar).
/// Prompt [E] ditampilkan oleh VillageHud; prompt sederhana di sini hanya cadangan kalau HUD tidak ada.
/// Dipasang di objek yang punya komponen UIDocument (Panel Settings: FarmingPanelSettings).
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(UIDocument))]
public sealed class InfoBoardUI : MonoBehaviour
{
    // Warna kayu bingkai, gabus, kertas, tinta, dan cap.
    private static readonly Color FrameWood = new Color(0.38f, 0.24f, 0.14f);
    private static readonly Color FrameDark = new Color(0.24f, 0.15f, 0.08f);
    private static readonly Color PlankWood = new Color(0.47f, 0.31f, 0.18f);
    private static readonly Color Cork = new Color(0.72f, 0.56f, 0.38f);
    private static readonly Color Paper = new Color(0.98f, 0.96f, 0.90f);
    private static readonly Color Ink = new Color(0.17f, 0.16f, 0.20f);
    private static readonly Color InkSoft = new Color(0.36f, 0.33f, 0.34f);
    private static readonly Color StampInk = new Color(0.36f, 0.28f, 0.62f);
    private static readonly Color PaintCream = new Color(0.98f, 0.92f, 0.76f);

    // Kelas dari FarmingHud.uss milik tim (font cadangan kalau font SDF belum diisi).
    private const string TeamFontClass = "farming-hud-root";

    [SerializeField] private PlayerInfoBoardInteraction player;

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
    private VisualElement paperWrap;
    private Label subjectLabel;
    private VisualElement list;
    private InfoBoard shownBoard;
    private float openTime;
    private float boardVis;

    private void OnEnable()
    {
        if (player == null)
        {
            player = FindFirstObjectByType<PlayerInfoBoardInteraction>();
        }

        container = new VisualElement { pickingMode = PickingMode.Ignore };
        container.AddToClassList(TeamFontClass);
        FillScreen(container);
        container.style.justifyContent = Justify.Center;
        container.style.alignItems = Align.Center;
        if (bodyFont)
        {
            container.style.unityFontDefinition = FontDefinition.FromSDFFont(bodyFont);
        }

        // Prompt cadangan (hanya dipakai kalau VillageHud tidak ada di scene).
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

        // Latar gelap tipis di belakang papan.
        scrim = new VisualElement { pickingMode = PickingMode.Ignore };
        FillScreen(scrim);
        scrim.style.backgroundColor = new Color(0.03f, 0.05f, 0.07f, 0.6f);

        // Kolom di tengah layar: papan, lalu petunjuk tombol tutup di bawahnya.
        column = new VisualElement { pickingMode = PickingMode.Ignore };
        column.style.width = Length.Percent(50);
        column.style.minWidth = 660;
        column.style.maxWidth = 880;
        column.Add(BuildBoard());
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
    }

    private void Update()
    {
        Refresh();
    }

    /// <summary>
    /// UIDocument bisa membangun ulang root-nya setelah OnEnable (misalnya saat Play dimulai),
    /// sehingga elemen yang kita tambahkan ikut terhapus. Pasang ulang kalau itu terjadi.
    /// </summary>
    private void EnsureAttached()
    {
        VisualElement root = GetComponent<UIDocument>().rootVisualElement;
        if (root == null)
        {
            return;
        }

        // Tanpa Source Asset (UXML), root UIDocument bisa bertinggi 0 piksel. Paksa memenuhi layar.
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
        if (container == null)
        {
            return;
        }

        if (player == null)
        {
            player = FindFirstObjectByType<PlayerInfoBoardInteraction>();
        }

        EnsureAttached();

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

    // ------------------------------------------------------------------ susunan papan

    // Papan = bingkai kayu (digambar) + papan nama "PAPAN PENGUMUMAN" + alas gabus + selembar surat.
    private VisualElement BuildBoard()
    {
        var board = new VisualElement { pickingMode = PickingMode.Ignore };
        board.style.paddingTop = 74;
        board.style.paddingBottom = 34;
        board.style.paddingLeft = 40;
        board.style.paddingRight = 40;
        board.generateVisualContent += DrawBoard;

        var header = new Label("PAPAN PENGUMUMAN") { pickingMode = PickingMode.Ignore };
        header.style.position = Position.Absolute;
        header.style.left = 0;
        header.style.right = 0;
        header.style.top = 10;
        header.style.height = 50;
        header.style.fontSize = 24;
        header.style.letterSpacing = 6;
        header.style.unityTextAlign = TextAnchor.MiddleCenter;
        header.style.color = PaintCream;
        header.style.textShadow = new TextShadow { offset = new Vector2(0f, 2f), blurRadius = 0f, color = new Color(0.15f, 0.08f, 0.03f, 0.9f) };
        UseTitleFont(header);
        board.Add(header);

        board.Add(BuildPaper());
        return board;
    }

    // Selembar surat: bayangan bertingkat di belakang, kertas, dan dua potong selotip di sudut atas.
    private VisualElement BuildPaper()
    {
        paperWrap = new VisualElement { pickingMode = PickingMode.Ignore };
        paperWrap.style.marginLeft = 12;
        paperWrap.style.marginRight = 12;

        paperWrap.Add(Shadow(3f, 0.16f));
        paperWrap.Add(Shadow(7f, 0.12f));

        var paper = new VisualElement { pickingMode = PickingMode.Ignore };
        paper.style.backgroundColor = Paper;
        paper.style.paddingTop = 30;
        paper.style.paddingBottom = 26;
        paper.style.paddingLeft = 48;
        paper.style.paddingRight = 48;
        SetRadius(paper, 2);

        // Kop surat.
        var kop = MakeLabel(kopSurat, 21, Ink, TextAnchor.MiddleCenter);
        kop.style.letterSpacing = 2;
        UseTitleFont(kop);
        paper.Add(kop);
        var address = MakeLabel(alamat, 14, InkSoft, TextAnchor.MiddleCenter);
        address.style.marginTop = 2;
        paper.Add(address);

        // Garis kop ganda (tebal di atas, tipis di bawah) seperti surat resmi desa.
        var rule = new VisualElement { pickingMode = PickingMode.Ignore };
        rule.style.height = 9;
        rule.style.marginTop = 10;
        rule.style.marginBottom = 16;
        rule.generateVisualContent += DrawKopRule;
        paper.Add(rule);

        // Perihal surat.
        var heading = MakeLabel("PENGUMUMAN", 20, Ink, TextAnchor.MiddleCenter);
        heading.style.alignSelf = Align.Center;
        heading.style.letterSpacing = 3;
        heading.style.borderBottomWidth = 2;
        heading.style.borderBottomColor = Ink;
        heading.style.paddingBottom = 1;
        UseTitleFont(heading);
        paper.Add(heading);
        subjectLabel = MakeLabel(string.Empty, 15, InkSoft, TextAnchor.MiddleCenter);
        subjectLabel.style.marginTop = 4;
        subjectLabel.style.marginBottom = 16;
        paper.Add(subjectLabel);

        // Isi bernomor.
        list = new VisualElement { pickingMode = PickingMode.Ignore };
        paper.Add(list);

        paper.Add(BuildSignature());
        paperWrap.Add(paper);

        paperWrap.Add(Tape(-18f, true));
        paperWrap.Add(Tape(-18f, false));
        return paperWrap;
    }

    // Blok tanda tangan di kanan bawah: jabatan, coretan tanda tangan, cap ungu, dan nama.
    private VisualElement BuildSignature()
    {
        var block = new VisualElement { pickingMode = PickingMode.Ignore };
        block.style.alignSelf = Align.FlexEnd;
        block.style.alignItems = Align.Center;
        block.style.width = 230;
        block.style.marginTop = 10;

        block.Add(MakeLabel(jabatan, 15, Ink, TextAnchor.MiddleCenter));

        var signArea = new VisualElement { pickingMode = PickingMode.Ignore };
        signArea.style.width = 200;
        signArea.style.height = 62;

        var stamp = new VisualElement { pickingMode = PickingMode.Ignore };
        stamp.style.position = Position.Absolute;
        stamp.style.left = -46;
        stamp.style.top = -10;
        stamp.style.width = 84;
        stamp.style.height = 84;
        stamp.style.opacity = 0.72f;
        stamp.style.rotate = new Rotate(-14f);
        stamp.style.justifyContent = Justify.Center;
        stamp.generateVisualContent += DrawStamp;
        var stampText = MakeLabel("DESA\nLEMBAYUNG", 9, StampInk, TextAnchor.MiddleCenter);
        stampText.style.unityFontStyleAndWeight = FontStyle.Bold;
        stamp.Add(stampText);
        signArea.Add(stamp);

        var scribble = new VisualElement { pickingMode = PickingMode.Ignore };
        scribble.style.position = Position.Absolute;
        scribble.style.left = 30;
        scribble.style.right = 20;
        scribble.style.top = 6;
        scribble.style.bottom = 4;
        scribble.generateVisualContent += DrawSignature;
        signArea.Add(scribble);
        block.Add(signArea);

        var name = MakeLabel(penandatangan.ToUpperInvariant(), 15, Ink, TextAnchor.MiddleCenter);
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
        row.style.marginTop = 16;
        row.Add(Keycap("E"));
        row.Add(Keycap("Esc"));
        var text = new Label("Tutup") { pickingMode = PickingMode.Ignore };
        text.style.fontSize = 17;
        text.style.color = new Color(1f, 0.95f, 0.84f);
        text.style.textShadow = new TextShadow { offset = new Vector2(0f, 1f), blurRadius = 2f, color = new Color(0f, 0f, 0f, 0.8f) };
        row.Add(text);
        return row;
    }

    // Mengisi surat dengan judul dan isi dari papan yang sedang dibaca.
    private void Fill(InfoBoard source)
    {
        subjectLabel.text = "tentang " + source.Title;
        list.Clear();
        for (int i = 0; i < source.EntryCount; i++)
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.marginBottom = 9;

            var number = MakeLabel((i + 1) + ".", 17, Ink, TextAnchor.UpperLeft);
            number.style.width = 28;
            number.style.flexShrink = 0;
            row.Add(number);

            var text = MakeLabel(source.GetEntry(i), 17, Ink, TextAnchor.UpperLeft);
            text.style.flexGrow = 1;
            text.style.flexShrink = 1;
            text.style.whiteSpace = WhiteSpace.Normal;
            row.Add(text);
            list.Add(row);
        }
    }

    // ------------------------------------------------------------------ animasi

    // Papan naik pelan dan muncul (ease-out), lalu kertasnya ikut turun sedikit ke posisi tempelnya.
    private void Animate(bool reading)
    {
        boardVis = Mathf.MoveTowards(boardVis, reading ? 1f : 0f, Time.unscaledDeltaTime * (reading ? 3.5f : 7f));
        bool show = boardVis > 0.001f;
        scrim.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
        column.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
        if (!show)
        {
            return;
        }

        float e = EaseOut(boardVis);
        scrim.style.opacity = e;
        column.style.opacity = e;
        column.style.translate = new Translate(0f, (1f - e) * 30f, 0f);

        float k = EaseOut(Mathf.Clamp01((Time.unscaledTime - openTime - 0.12f) / 0.35f));
        paperWrap.style.opacity = k;
        paperWrap.style.translate = new Translate(0f, (1f - k) * -12f, 0f);
        paperWrap.style.rotate = new Rotate(-0.6f * k);
    }

    private static float EaseOut(float t)
    {
        return 1f - Mathf.Pow(1f - t, 3f);
    }

    // ------------------------------------------------------------------ gambar (Painter2D)

    private static void DrawBoard(MeshGenerationContext ctx)
    {
        var full = new Rect(Vector2.zero, ctx.visualElement.layout.size);
        if (full.width < 40f || full.height < 80f)
        {
            return;
        }

        var p = ctx.painter2D;

        // Bayangan papan di belakang.
        p.fillColor = new Color(0f, 0f, 0f, 0.35f);
        RoundedRect(p, new Rect(full.x + 8f, full.y + 10f, full.width, full.height), 6f);
        p.Fill();

        // Bingkai kayu: tepi gelap, lalu kayu, lalu garis terang tipis di atas (kesan pinggiran timbul).
        p.fillColor = FrameDark;
        RoundedRect(p, full, 6f);
        p.Fill();
        Rect wood = new Rect(full.x + 3f, full.y + 3f, full.width - 6f, full.height - 6f);
        p.fillColor = FrameWood;
        RoundedRect(p, wood, 4f);
        p.Fill();
        Line(p, new Vector2(wood.x + 6f, wood.y + 1.5f), new Vector2(wood.xMax - 6f, wood.y + 1.5f), new Color(1f, 0.82f, 0.6f, 0.35f), 2f);

        // Papan nama di bagian atas, dengan serat kayu bergelombang dan dua paku.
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

        // Alas gabus: warna cokelat muda dengan bintik-bintik acak (selalu sama karena seed tetap).
        Rect cork = new Rect(wood.x + 14f, plank.yMax + 8f, wood.width - 28f, wood.yMax - plank.yMax - 22f);
        p.fillColor = FrameDark;
        p.BeginPath();
        AddRect(p, new Rect(cork.x - 2f, cork.y - 2f, cork.width + 4f, cork.height + 4f));
        p.Fill();
        p.fillColor = Cork;
        p.BeginPath();
        AddRect(p, cork);
        p.Fill();
        int dots = Mathf.RoundToInt(cork.width * cork.height / 260f);
        for (int i = 0; i < dots; i++)
        {
            var c = new Vector2(cork.x + 2f + (float)rng.NextDouble() * (cork.width - 4f), cork.y + 2f + (float)rng.NextDouble() * (cork.height - 4f));
            bool dark = rng.NextDouble() < 0.65;
            p.fillColor = dark ? new Color(0.45f, 0.31f, 0.18f, 0.35f) : new Color(0.88f, 0.74f, 0.55f, 0.45f);
            p.BeginPath();
            p.Arc(c, 0.8f + (float)rng.NextDouble() * 1.3f, 0f, 360f);
            p.Fill();
        }

        // Bayangan dalam di tepi atas gabus (gabus sedikit masuk ke dalam bingkai).
        p.fillColor = new Color(0.15f, 0.08f, 0.03f, 0.25f);
        p.BeginPath();
        AddRect(p, new Rect(cork.x, cork.y, cork.width, 5f));
        p.Fill();
    }

    private static void DrawKopRule(MeshGenerationContext ctx)
    {
        Rect r = new Rect(Vector2.zero, ctx.visualElement.layout.size);
        var p = ctx.painter2D;
        Line(p, new Vector2(r.x, r.y + 2f), new Vector2(r.xMax, r.y + 2f), Ink, 3f);
        Line(p, new Vector2(r.x, r.y + 7f), new Vector2(r.xMax, r.y + 7f), Ink, 1f);
    }

    // Coretan tanda tangan: beberapa kurva Bezier bersambung dengan tinta biru tua.
    private static void DrawSignature(MeshGenerationContext ctx)
    {
        Rect r = new Rect(Vector2.zero, ctx.visualElement.layout.size);
        if (r.width < 20f)
        {
            return;
        }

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

    // Cap desa: dua lingkaran (tebal dan tipis) dan dua bintang kecil di kiri-kanan tulisan.
    private static void DrawStamp(MeshGenerationContext ctx)
    {
        Rect r = new Rect(Vector2.zero, ctx.visualElement.layout.size);
        var p = ctx.painter2D;
        Vector2 c = r.center;
        float radius = Mathf.Min(r.width, r.height) * 0.5f - 2f;
        p.strokeColor = StampInk;
        p.lineWidth = 3f;
        p.BeginPath();
        p.Arc(c, radius, 0f, 360f);
        p.Stroke();
        p.lineWidth = 1.2f;
        p.BeginPath();
        p.Arc(c, radius - 6f, 0f, 360f);
        p.Stroke();
        p.fillColor = StampInk;
        Star(p, c + new Vector2(0f, -radius + 14f), 4.5f);
        Star(p, c + new Vector2(0f, radius - 14f), 4.5f);
    }

    private static void Star(Painter2D p, Vector2 center, float size)
    {
        p.BeginPath();
        for (int i = 0; i < 10; i++)
        {
            float angle = (i * 36f - 90f) * Mathf.Deg2Rad;
            float len = i % 2 == 0 ? size : size * 0.45f;
            var point = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * len;
            if (i == 0)
            {
                p.MoveTo(point);
            }
            else
            {
                p.LineTo(point);
            }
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

    // Potongan selotip kertas yang menempel miring di sudut atas surat.
    private static VisualElement Tape(float top, bool left)
    {
        var tape = new VisualElement { pickingMode = PickingMode.Ignore };
        tape.style.position = Position.Absolute;
        tape.style.top = top;
        tape.style.width = 96;
        tape.style.height = 28;
        if (left)
        {
            tape.style.left = -26;
        }
        else
        {
            tape.style.right = -26;
        }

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
        // Keycap 3D yang sama dengan prompt [E] di HUD (gambar utuh, tidak di-slice).
        var cap = new Label(key) { pickingMode = PickingMode.Ignore };
        cap.style.width = key.Length > 1 ? 50 : 42;
        cap.style.height = 42;
        cap.style.marginRight = 6;
        cap.style.paddingBottom = 5;
        cap.style.fontSize = key.Length > 1 ? 14 : 19;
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
        if (titleFont)
        {
            e.style.unityFontDefinition = FontDefinition.FromSDFFont(titleFont);
        }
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
