using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

/// <summary>
/// Ending cerita di scene MainVillage_Festival (MQ15 "Rumah yang Bernama Lembayung").
/// Setelah pidato Bu Ratna selesai, berjalan otomatis:
/// 1. Sinematik suasana festival: garis hitam atas-bawah muncul, kamera naik pelan memperlihatkan alun-alun.
/// 2. Monolog penutup MC (teks diketik, E/Enter/Spasi untuk lanjut).
/// 3. Halaman terakhir jurnal: foto festival ditempel, judul SAGARA, kutipan, dan cap "THE END".
/// 4. Kredit bergulir di atas pemandangan scene-scene SAGARA (kebun, desa, dermaga, karang, festival),
///    lalu tombol "Kembali ke Menu".
/// Dipasang di objek yang punya UIDocument (Panel Settings: FarmingPanelSettings).
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(UIDocument))]
public sealed class FestivalEnding : MonoBehaviour
{
    /// <summary>Satu gambar latar kredit beserta nama babnya.</summary>
    [System.Serializable]
    public sealed class CreditSlide
    {
        public Texture2D gambar;
        public string bab;
    }

    /// <summary>Satu baris kredit: nama besar, keterangan kecil di bawahnya.</summary>
    [System.Serializable]
    public sealed class CreditEntry
    {
        public string nama;
        public string keterangan;
    }

    /// <summary>Satu bagian kredit dengan judul.</summary>
    [System.Serializable]
    public sealed class CreditSection
    {
        public string judul;
        public CreditEntry[] isi;
    }

    [SerializeField] private NpcDialogue buRatna;
    [SerializeField] private StyleSheet presentationStyle;
    [SerializeField] private FontAsset bodyFont;
    [SerializeField] private FontAsset displayFont;

    [Header("Sinematik")]
    [SerializeField] private Vector3 cameraEndPosition = new Vector3(0f, 24f, -30f);
    [SerializeField] private Vector3 cameraLookAt = new Vector3(0f, 2f, 10f);
    [SerializeField, Min(1f)] private float cameraSeconds = 14f;

    [Header("Monolog penutup MC")]
    [SerializeField, TextArea(2, 3)] private string[] monologue =
    {
        "Awalnya, aku hanya ingin kembali ke tempat yang pernah kusebut rumah.",
        "Namun, perjalanan ini mengajarkanku bahwa rumah bukan sekadar tempat untuk kembali.",
        "Rumah adalah sesuatu yang kita rawat, kita jaga, dan kita tumbuhkan bersama.",
        "Dan di sinilah aku ingin memulai cerita baruku.",
    };

    [Header("Halaman terakhir jurnal")]
    [SerializeField] private Texture2D bookTexture;
    [SerializeField] private Texture2D endingPhoto;
    [Tooltip("Logo SAGARA buatan Fathan (Art/MainMenu/SAGARA_TitleLogo.png). Kosong = judul ditulis biasa.")]
    [SerializeField] private Texture2D logo;

    [Header("Kredit")]
    [SerializeField] private CreditSlide[] slides = new CreditSlide[0];
    [SerializeField] private CreditSection[] creditSections =
    {
        new CreditSection
        {
            judul = "Awak Kapal SAGARA",
            isi = new[]
            {
                new CreditEntry { nama = "Nayla", keterangan = "Desa Lembayung, Bu Ratna & Festival Bahari" },
                new CreditEntry { nama = "Daffa", keterangan = "Rumah & Kebun, Sang Pemuda & Farming" },
                new CreditEntry { nama = "Fathan", keterangan = "Dermaga, Mangrove & Terumbu Karang" },
            },
        },
        new CreditSection
        {
            judul = "Warga Desa Lembayung",
            isi = new[]
            {
                new CreditEntry { nama = "Bu Ratna", keterangan = "Kepala Desa" },
                new CreditEntry { nama = "Pak Darma", keterangan = "Nelayan Pesisir" },
                new CreditEntry { nama = "Sang Pemuda", keterangan = "Yang akhirnya pulang" },
            },
        },
        new CreditSection
        {
            judul = "Aset",
            isi = new[]
            {
                new CreditEntry { nama = "Quaternius", keterangan = "Medieval Village MegaKit & Stylized Nature MegaKit" },
                new CreditEntry { nama = "Meshy AI", keterangan = "Model karakter" },
                new CreditEntry { nama = "Fredoka & Nunito", keterangan = "Font · SIL Open Font License" },
                new CreditEntry { nama = "Unity 6", keterangan = "Universal Render Pipeline" },
            },
        },
        new CreditSection
        {
            judul = "Terima Kasih",
            isi = new[]
            {
                new CreditEntry { nama = "Dosen Pengampu", keterangan = "Mata Kuliah Grafika Komputer" },
                new CreditEntry { nama = "Kamu", keterangan = "yang telah ikut memulihkan Desa Lembayung" },
            },
        },
    };

    [SerializeField] private string closingLine = "Sampai jumpa di Festival Bahari berikutnya!";
    [SerializeField] private string menuScene = "MainMenu";

    private const float TypeSpeed = 38f;
    private const float SlideSeconds = 7f;
    private const float BookAspect = 1280f / 760f;

    private static readonly Color Cream = new Color(1f, 0.96f, 0.86f);
    private static readonly Color Gold = new Color(1f, 0.83f, 0.45f);
    private static readonly Color Ink = new Color(0.32f, 0.22f, 0.14f);
    private static readonly Color Teal = new Color(0.12f, 0.45f, 0.47f);
    private static readonly Color StampRed = new Color(0.78f, 0.22f, 0.18f);

    private VisualElement container;
    private VisualElement barTop;
    private VisualElement barBottom;
    private VisualElement monologueBox;
    private Label monologueText;
    private VisualElement black;

    private VisualElement book;
    private VisualElement photo;
    private VisualElement rightPage;
    private VisualElement stamp;

    private VisualElement creditsView;
    private VisualElement slideA;
    private VisualElement slideB;
    private Label chapterLabel;
    private VisualElement chapterRow;
    private VisualElement creditsColumn;
    private Button menuButton;
    private Label menuLabel;

    private bool started;
    private bool waitingForSpeech;

    public bool IsPlaying => started;

    private void OnEnable()
    {
        container = new VisualElement { name = "FestivalEnding", pickingMode = PickingMode.Ignore };
        container.StretchToParentSize();
        if (presentationStyle)
        {
            container.styleSheets.Add(presentationStyle);
        }

        if (bodyFont)
        {
            container.style.unityFontDefinition = FontDefinition.FromSDFFont(bodyFont);
        }

        barTop = Bar(true);
        barBottom = Bar(false);

        // Monolog MC di bagian bawah, di atas garis hitam bawah.
        monologueBox = Box(container);
        monologueBox.style.position = Position.Absolute;
        monologueBox.style.left = Length.Percent(12);
        monologueBox.style.right = Length.Percent(12);
        monologueBox.style.bottom = Length.Percent(4);
        monologueBox.style.alignItems = Align.Center;
        Label speaker = Text(monologueBox, "Sang Pemuda", 17, Gold, true);
        speaker.style.marginBottom = 6;
        monologueText = Text(monologueBox, "", 26, new Color(1f, 0.98f, 0.92f), false);
        monologueText.style.unityTextAlign = TextAnchor.MiddleCenter;
        monologueText.style.whiteSpace = WhiteSpace.Normal;

        black = Fill(container);
        black.style.backgroundColor = new Color(0.03f, 0.04f, 0.07f);

        BuildJournalPage();
        BuildCredits();

        // Tombol 3D emas, gaya sama dengan tombol di HUD Dermaga.
        menuButton = new Button(OnMenuClicked) { text = string.Empty, focusable = false };
        menuButton.AddToClassList("coast-completion-cta");
        menuButton.style.position = Position.Absolute;
        menuButton.style.bottom = Length.Percent(9);
        menuButton.style.alignSelf = Align.Center;
        menuLabel = Text(menuButton, "Kembali ke Menu", 17, new Color(0.24f, 0.15f, 0.04f), true);
        menuLabel.AddToClassList("coast-cta-label");
        container.Add(menuButton);

        HideAll();
    }

    private void OnDisable()
    {
        container?.RemoveFromHierarchy();
    }

    private void Update()
    {
        VisualElement root = GetComponent<UIDocument>().rootVisualElement;
        if (root != null)
        {
            // Tanpa UXML, root bisa bertinggi 0 piksel. Paksa memenuhi layar.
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
        }

        // Ending dimulai setelah percakapan pertama dengan Bu Ratna (pidato) selesai.
        if (!started && buRatna)
        {
            if (buRatna.TimesTalked == 0)
            {
                waitingForSpeech = true;
            }
            else if (waitingForSpeech)
            {
                started = true;
                StartCoroutine(Sequence());
            }
        }
    }

    // ------------------------------------------------------------------ urutan ending

    private IEnumerator Sequence()
    {
        LockGameplay();
        yield return new WaitForSecondsRealtime(0.4f);

        // 1. Sinematik: garis hitam masuk, kamera naik perlahan memperlihatkan festival.
        StartCoroutine(MoveCamera());
        yield return Animate(0.9f, t =>
        {
            barTop.style.height = Length.Percent(Mathf.Lerp(0f, 11f, t));
            barBottom.style.height = Length.Percent(Mathf.Lerp(0f, 11f, t));
        });
        yield return new WaitForSecondsRealtime(1.2f);

        // 2. Monolog MC.
        Show(monologueBox, true);
        foreach (string line in monologue)
        {
            yield return TypeLine(line);
            yield return WaitOrSkip(3.4f);
        }

        yield return Animate(0.6f, t => monologueBox.style.opacity = 1f - t);
        Show(monologueBox, false);

        // 3. Halaman terakhir jurnal.
        Show(black, true);
        yield return Animate(1.4f, t => black.style.opacity = t);
        yield return ShowJournalPage();
        yield return WaitOrSkip(7f);
        yield return Animate(0.8f, t => book.style.opacity = 1f - t);
        Show(book, false);

        // 4. Kredit di atas pemandangan SAGARA.
        yield return RollCredits();

        bool menuAvailable = !string.IsNullOrEmpty(menuScene) && Application.CanStreamedLevelBeLoaded(menuScene);
        menuLabel.text = menuAvailable ? "Kembali ke Menu" : "Keluar dari Game";
        Show(menuButton, true);
        yield return Animate(0.5f, t => menuButton.style.opacity = t);
    }

    // ------------------------------------------------------------------ halaman jurnal

    private void BuildJournalPage()
    {
        book = Box(container);
        book.style.position = Position.Absolute;
        book.style.alignSelf = Align.Center;
        if (bookTexture)
        {
            book.style.backgroundImage = new StyleBackground(bookTexture);
            book.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
        }
        else
        {
            book.style.backgroundColor = new Color(0.98f, 0.95f, 0.87f);
        }

        // Halaman kiri: foto malam festival yang ditempel selotip, miring sedikit.
        var leftPage = Box(book);
        leftPage.style.position = Position.Absolute;
        leftPage.style.left = Length.Percent(7);
        leftPage.style.right = Length.Percent(53);
        leftPage.style.top = Length.Percent(10);
        leftPage.style.bottom = Length.Percent(12);
        leftPage.style.alignItems = Align.Center;
        leftPage.style.justifyContent = Justify.Center;

        photo = Box(leftPage);
        photo.style.width = Length.Percent(88);
        photo.style.paddingTop = 10;
        photo.style.paddingLeft = 10;
        photo.style.paddingRight = 10;
        photo.style.paddingBottom = 40;
        photo.style.backgroundColor = new Color(1f, 0.99f, 0.96f);
        photo.style.rotate = new Rotate(-3f);
        photo.generateVisualContent += DrawPhotoShadow;
        var picture = Box(photo);
        picture.style.height = 190;
        picture.style.backgroundColor = new Color(0.1f, 0.1f, 0.18f);
        if (endingPhoto)
        {
            picture.style.backgroundImage = new StyleBackground(endingPhoto);
            picture.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
        }

        Label caption = Text(photo, "Malam Festival Bahari", 17, Ink, true);
        caption.style.position = Position.Absolute;
        caption.style.bottom = 8;
        caption.style.alignSelf = Align.Center;
        foreach (float x in new[] { 6f, 70f })
        {
            var tape = Box(photo);
            tape.style.position = Position.Absolute;
            tape.style.top = -10;
            tape.style.left = Length.Percent(x);
            tape.style.width = 60;
            tape.style.height = 20;
            tape.style.backgroundColor = new Color(0.93f, 0.86f, 0.66f, 0.75f);
            tape.style.rotate = new Rotate(x < 50f ? -18f : 14f);
        }

        // Halaman kanan: judul, kutipan, dan cap THE END.
        rightPage = Box(book);
        rightPage.style.position = Position.Absolute;
        rightPage.style.left = Length.Percent(54);
        rightPage.style.right = Length.Percent(7);
        rightPage.style.top = Length.Percent(11);
        rightPage.style.bottom = Length.Percent(12);
        rightPage.style.alignItems = Align.Center;
        rightPage.style.justifyContent = Justify.Center;
        PageLine("MAIN STORY COMPLETED", 14, new Color(0.55f, 0.4f, 0.26f), true, 10f, 3f);
        if (logo)
        {
            Logo(rightPage, 330f, 8f);
        }
        else
        {
            PageLine("SAGARA", 58, Teal, true, -4f, 4f);
            PageLine("Stories of the Island", 20, new Color(0.84f, 0.42f, 0.32f), true, 14f, 0.5f);
        }

        var wave = Box(rightPage);
        wave.style.width = 180;
        wave.style.height = 18;
        wave.style.marginBottom = 14;
        wave.generateVisualContent += DrawWave;
        Label quote1 = PageLine("Setiap perubahan besar berawal dari kepedulian kecil.", 18, Ink, false, 6f, 0f);
        Label quote2 = PageLine("Terima kasih telah menjadi bagian dari cerita Desa Lembayung.", 18, Ink, false, 0f, 0f);
        quote1.style.unityFontStyleAndWeight = FontStyle.Italic;
        quote2.style.unityFontStyleAndWeight = FontStyle.Italic;

        // Cap bulat merah "THE END" di pojok halaman.
        stamp = Box(book);
        stamp.style.position = Position.Absolute;
        stamp.style.right = Length.Percent(9);
        stamp.style.bottom = Length.Percent(9);
        stamp.style.width = 120;
        stamp.style.height = 120;
        stamp.style.alignItems = Align.Center;
        stamp.style.justifyContent = Justify.Center;
        stamp.style.rotate = new Rotate(-14f);
        stamp.generateVisualContent += DrawStamp;
        Label stampText = Text(stamp, "THE END", 21, StampRed, true);
        stampText.style.letterSpacing = 1;
    }

    private IEnumerator ShowJournalPage()
    {
        Show(book, true);
        book.style.opacity = 0f;
        yield return null;
        // Ukuran buku menyesuaikan layar dengan perbandingan gambar buku.
        float w = container.layout.width;
        float h = container.layout.height;
        float bookWidth = Mathf.Min(w * 0.82f, h * 0.84f * BookAspect);
        book.style.width = bookWidth;
        book.style.height = bookWidth / BookAspect;
        book.style.top = (h - bookWidth / BookAspect) * 0.5f;

        foreach (VisualElement e in rightPage.Children())
        {
            e.style.opacity = 0f;
        }

        stamp.style.opacity = 0f;
        photo.style.opacity = 0f;

        yield return Animate(0.9f, t =>
        {
            book.style.opacity = t;
            book.style.translate = new Translate(0f, (1f - t) * 40f, 0f);
            float s = Mathf.Lerp(0.94f, 1f, t);
            book.style.scale = new Scale(new Vector3(s, s, 1f));
        });

        // Foto "ditempel": turun sambil berputar ke posisi miringnya.
        yield return Animate(0.6f, t =>
        {
            photo.style.opacity = t;
            photo.style.rotate = new Rotate(Mathf.Lerp(-11f, -3f, t));
            photo.style.translate = new Translate(0f, (1f - t) * -24f, 0f);
        });

        foreach (VisualElement e in rightPage.Children())
        {
            VisualElement line = e;
            StartCoroutine(Animate(0.6f, t =>
            {
                line.style.opacity = t;
                line.style.translate = new Translate(0f, (1f - t) * 10f, 0f);
            }));
            yield return new WaitForSecondsRealtime(0.35f);
        }

        // Cap dihentakkan: dari besar dan transparan menjadi pas.
        yield return new WaitForSecondsRealtime(0.5f);
        yield return Animate(0.25f, t =>
        {
            stamp.style.opacity = t;
            float s = Mathf.Lerp(1.7f, 1f, t);
            stamp.style.scale = new Scale(new Vector3(s, s, 1f));
        });
    }

    // Gambar logo SAGARA dengan perbandingan lebar:tinggi sesuai gambar aslinya.
    private VisualElement Logo(VisualElement parent, float width, float marginBottom)
    {
        VisualElement image = Box(parent);
        image.style.width = width;
        image.style.maxWidth = Length.Percent(100);
        image.style.height = width * logo.height / logo.width;
        image.style.marginBottom = marginBottom;
        image.style.flexShrink = 0;
        image.style.backgroundImage = new StyleBackground(logo);
        image.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
        return image;
    }

    private Label PageLine(string text, int size, Color color, bool display, float marginBottom, float spacing)
    {
        Label label = Text(rightPage, text, size, color, display);
        label.style.marginBottom = marginBottom;
        label.style.letterSpacing = spacing;
        label.style.unityTextAlign = TextAnchor.MiddleCenter;
        label.style.whiteSpace = WhiteSpace.Normal;
        label.style.textShadow = new TextShadow();
        return label;
    }

    // ------------------------------------------------------------------ kredit

    private void BuildCredits()
    {
        creditsView = Fill(container);
        creditsView.style.backgroundColor = Color.black;
        creditsView.style.overflow = Overflow.Hidden;

        // Dua lapis gambar untuk efek pergantian halus (crossfade).
        slideA = Fill(creditsView);
        slideB = Fill(creditsView);
        foreach (VisualElement s in new[] { slideA, slideB })
        {
            s.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
        }

        // Lapisan gelap supaya tulisan terbaca: tengah lebih gelap, tepi lebih terang.
        VisualElement shade = Fill(creditsView);
        shade.generateVisualContent += DrawCreditShade;

        creditsColumn = Box(creditsView);
        creditsColumn.style.position = Position.Absolute;
        creditsColumn.style.left = 0;
        creditsColumn.style.right = 0;
        creditsColumn.style.alignItems = Align.Center;

        foreach (CreditSection section in creditSections)
        {
            CreditLabel(section.judul.ToUpperInvariant(), 17, Gold, true, 26f, 4f);
            foreach (CreditEntry entry in section.isi)
            {
                CreditLabel(entry.nama, 32, Cream, true, 0f, 0.5f);
                Label note = CreditLabel(entry.keterangan, 17, new Color(0.86f, 0.93f, 0.92f), false, 26f, 0.5f);
                note.style.whiteSpace = WhiteSpace.Normal;
                note.style.maxWidth = 640;
            }

            Box(creditsColumn).style.height = 90;
        }

        if (logo)
        {
            Logo(creditsColumn, 560f, 22f);
        }
        else
        {
            CreditLabel("SAGARA", 68, Cream, true, 0f, 5f);
            CreditLabel("Stories of the Island", 22, Gold, true, 24f, 1f);
        }

        CreditLabel(closingLine, 19, Cream, false, 0f, 0.5f);

        // Nama bab di pojok kiri bawah, mengikuti gambar latar yang sedang tampil.
        chapterRow = Box(creditsView);
        chapterRow.style.position = Position.Absolute;
        chapterRow.style.left = 40;
        chapterRow.style.bottom = 34;
        chapterRow.style.flexDirection = FlexDirection.Row;
        chapterRow.style.alignItems = Align.Center;
        var diamond = Box(chapterRow);
        diamond.style.width = 18;
        diamond.style.height = 18;
        diamond.style.marginRight = 10;
        diamond.generateVisualContent += DrawDiamondIcon;
        chapterLabel = Text(chapterRow, string.Empty, 18, Cream, true);

        Label hint = Text(creditsView, "Tahan E untuk mempercepat", 14, new Color(1f, 1f, 1f, 0.6f), false);
        hint.style.position = Position.Absolute;
        hint.style.right = 32;
        hint.style.bottom = 34;
    }

    private IEnumerator RollCredits()
    {
        Show(creditsView, true);
        creditsView.style.opacity = 0f;
        creditsColumn.style.top = 100000f; // sembunyikan dulu sampai tingginya diketahui
        StartCoroutine(Slideshow());
        yield return null;
        float viewHeight = Mathf.Max(1f, creditsView.layout.height);
        float columnHeight = Mathf.Max(1f, creditsColumn.layout.height);
        float endTop = viewHeight * 0.62f - columnHeight; // berhenti saat logo penutup di tengah layar
        float y = viewHeight;
        creditsColumn.style.top = y;
        StartCoroutine(Animate(1.2f, t => creditsView.style.opacity = t));

        while (y > endTop)
        {
            Keyboard k = Keyboard.current;
            bool fast = k != null && (k.eKey.isPressed || k.enterKey.isPressed || k.spaceKey.isPressed);
            y = Mathf.Max(endTop, y - Time.unscaledDeltaTime * (fast ? 420f : 62f));
            creditsColumn.style.top = y;
            yield return null;
        }
    }

    // Gambar latar bergantian setiap beberapa detik, dengan zoom pelan (efek Ken Burns).
    private IEnumerator Slideshow()
    {
        if (slides == null || slides.Length == 0)
        {
            Show(chapterRow, false);
            yield break;
        }

        int index = 0;
        VisualElement front = slideA;
        VisualElement back = slideB;
        SetSlide(front, slides[0]);
        front.style.opacity = 1f;
        back.style.opacity = 0f;
        float shownAt = Time.unscaledTime;

        while (true)
        {
            float age = Time.unscaledTime - shownAt;
            float zoom = 1f + 0.08f * Mathf.Clamp01(age / (SlideSeconds + 1.5f));
            front.style.scale = new Scale(new Vector3(zoom, zoom, 1f));
            front.style.translate = new Translate(-age * 2.2f, 0f, 0f);

            if (age >= SlideSeconds && slides.Length > 1)
            {
                index = (index + 1) % slides.Length;
                SetSlide(back, slides[index]);
                back.style.scale = new Scale(Vector3.one);
                back.style.translate = new Translate(0f, 0f, 0f);
                VisualElement oldFront = front;
                VisualElement newFront = back;
                float fadeStart = Time.unscaledTime;
                while (Time.unscaledTime - fadeStart < 1.5f)
                {
                    float t = Mathf.SmoothStep(0f, 1f, (Time.unscaledTime - fadeStart) / 1.5f);
                    newFront.style.opacity = t;
                    oldFront.style.opacity = 1f - t;
                    chapterRow.style.opacity = Mathf.Abs(1f - 2f * t);
                    if (t > 0.5f)
                    {
                        chapterLabel.text = slides[index].bab;
                    }

                    float oldAge = Time.unscaledTime - shownAt;
                    float oldZoom = 1f + 0.08f * Mathf.Clamp01(oldAge / (SlideSeconds + 1.5f));
                    oldFront.style.scale = new Scale(new Vector3(oldZoom, oldZoom, 1f));
                    yield return null;
                }

                chapterRow.style.opacity = 1f;
                front = newFront;
                back = oldFront;
                shownAt = fadeStart;
            }

            yield return null;
        }
    }

    private void SetSlide(VisualElement layer, CreditSlide slide)
    {
        layer.style.backgroundImage = slide.gambar ? new StyleBackground(slide.gambar) : new StyleBackground();
        if (layer == slideA && chapterLabel.text.Length == 0)
        {
            chapterLabel.text = slide.bab;
        }
    }

    private Label CreditLabel(string text, int size, Color color, bool display, float marginBottom, float spacing)
    {
        Label label = Text(creditsColumn, text, size, color, display);
        label.style.marginBottom = marginBottom;
        label.style.letterSpacing = spacing;
        label.style.unityTextAlign = TextAnchor.MiddleCenter;
        return label;
    }

    // ------------------------------------------------------------------ sinematik & input

    private IEnumerator TypeLine(string line)
    {
        monologueText.text = string.Empty;
        monologueBox.style.opacity = 1f;
        float shown = 0f;
        yield return null;
        while (shown < line.Length)
        {
            if (AdvancePressed())
            {
                break;
            }

            shown += TypeSpeed * Time.unscaledDeltaTime;
            monologueText.text = line.Substring(0, Mathf.Min(line.Length, Mathf.FloorToInt(shown)));
            yield return null;
        }

        monologueText.text = line;
    }

    // Menunggu beberapa detik, atau lanjut lebih cepat kalau pemain menekan E/Enter/Spasi.
    private static IEnumerator WaitOrSkip(float seconds)
    {
        yield return null;
        float end = Time.unscaledTime + seconds;
        while (Time.unscaledTime < end && !AdvancePressed())
        {
            yield return null;
        }
    }

    private IEnumerator MoveCamera()
    {
        Camera cam = Camera.main;
        if (!cam)
        {
            yield break;
        }

        Vector3 startPos = cam.transform.position;
        Quaternion startRot = cam.transform.rotation;
        Quaternion endRot = Quaternion.LookRotation(cameraLookAt - cameraEndPosition);
        float t = 0f;
        while (t < 1f && cam)
        {
            t += Time.unscaledDeltaTime / cameraSeconds;
            float e = Mathf.SmoothStep(0f, 1f, t);
            cam.transform.SetPositionAndRotation(Vector3.Lerp(startPos, cameraEndPosition, e), Quaternion.Slerp(startRot, endRot, e));
            yield return null;
        }
    }

    private static IEnumerator Animate(float seconds, System.Action<float> step)
    {
        float t = 0f;
        while (t < 1f)
        {
            t = Mathf.Min(1f, t + Time.unscaledDeltaTime / seconds);
            step(Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
    }

    private static bool AdvancePressed()
    {
        Keyboard k = Keyboard.current;
        return k != null && (k.eKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame);
    }

    // Kunci gerak Player, matikan kamera pengikut, dan sembunyikan HUD selama ending.
    private void LockGameplay()
    {
        PlayerMovement movement = FindFirstObjectByType<PlayerMovement>();
        if (movement)
        {
            movement.enabled = false;
            Animator animator = movement.GetComponentInChildren<Animator>();
            if (animator)
            {
                animator.SetBool("isWalking", false);
            }
        }

        foreach (MonoBehaviour b in new MonoBehaviour[]
                 {
                     FindFirstObjectByType<PlayerNpcInteraction>(),
                     FindFirstObjectByType<PlayerInfoBoardInteraction>(),
                     FindFirstObjectByType<VillageHud>(),
                     Camera.main ? Camera.main.GetComponent<PlayerCameraFollow>() : null,
                 })
        {
            if (b)
            {
                b.enabled = false;
            }
        }

        UnityEngine.Cursor.visible = true;
        UnityEngine.Cursor.lockState = CursorLockMode.None;
    }

    private void OnMenuClicked()
    {
        if (!string.IsNullOrEmpty(menuScene) && Application.CanStreamedLevelBeLoaded(menuScene))
        {
            SceneManager.LoadScene(menuScene);
            return;
        }

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ------------------------------------------------------------------ gambar (Painter2D)

    private static void DrawPhotoShadow(MeshGenerationContext ctx)
    {
        // Bayangan tipis di bawah foto supaya terlihat menempel di kertas.
        Rect r = new Rect(Vector2.zero, ctx.visualElement.layout.size);
        var p = ctx.painter2D;
        p.strokeColor = new Color(0.4f, 0.3f, 0.2f, 0.25f);
        p.lineWidth = 3f;
        p.BeginPath();
        p.MoveTo(new Vector2(r.xMin + 3f, r.yMax + 2f));
        p.LineTo(new Vector2(r.xMax + 2f, r.yMax + 2f));
        p.LineTo(new Vector2(r.xMax + 2f, r.yMin + 3f));
        p.Stroke();
    }

    private static void DrawWave(MeshGenerationContext ctx)
    {
        Rect r = ctx.visualElement.contentRect;
        var p = ctx.painter2D;
        p.lineCap = LineCap.Round;
        p.lineWidth = 2.5f;
        p.strokeColor = new Color(Teal.r, Teal.g, Teal.b, 0.7f);
        p.BeginPath();
        for (int i = 0; i <= 48; i++)
        {
            float x = r.width * i / 48f;
            float y = r.height * 0.5f + Mathf.Sin(i * 0.52f) * 4f;
            if (i == 0)
            {
                p.MoveTo(new Vector2(x, y));
            }
            else
            {
                p.LineTo(new Vector2(x, y));
            }
        }

        p.Stroke();
    }

    private static void DrawStamp(MeshGenerationContext ctx)
    {
        Rect r = ctx.visualElement.contentRect;
        Vector2 c = r.center;
        float radius = Mathf.Min(r.width, r.height) * 0.5f - 3f;
        var p = ctx.painter2D;
        p.strokeColor = new Color(StampRed.r, StampRed.g, StampRed.b, 0.85f);
        p.lineWidth = 4f;
        p.BeginPath();
        p.Arc(c, radius, 0f, 360f);
        p.Stroke();
        p.lineWidth = 1.5f;
        p.BeginPath();
        p.Arc(c, radius - 8f, 0f, 360f);
        p.Stroke();
        // Bintang kecil di atas dan bawah tulisan, seperti cap pos.
        p.fillColor = new Color(StampRed.r, StampRed.g, StampRed.b, 0.85f);
        foreach (float y in new[] { -radius * 0.55f, radius * 0.55f })
        {
            p.BeginPath();
            p.Arc(c + new Vector2(0f, y), 3f, 0f, 360f);
            p.Fill();
        }
    }

    private static void DrawCreditShade(MeshGenerationContext ctx)
    {
        Rect r = ctx.visualElement.contentRect;
        if (r.width < 10f)
        {
            return;
        }

        // Gelap di tengah (tempat tulisan), lebih terang di kiri-kanan supaya pemandangan tetap terlihat.
        float[] xs = { 0f, r.width * 0.25f, r.width * 0.5f, r.width * 0.75f, r.width };
        byte[] alpha = { 70, 150, 175, 150, 70 };
        var mesh = ctx.Allocate(10, 24);
        for (int i = 0; i < 5; i++)
        {
            var col = new Color32(6, 12, 20, alpha[i]);
            mesh.SetNextVertex(new Vertex { position = new Vector3(xs[i], 0f, Vertex.nearZ), tint = col });
            mesh.SetNextVertex(new Vertex { position = new Vector3(xs[i], r.height, Vertex.nearZ), tint = col });
        }

        for (int i = 0; i < 4; i++)
        {
            var a = (ushort)(i * 2);
            mesh.SetNextIndex(a); mesh.SetNextIndex((ushort)(a + 2)); mesh.SetNextIndex((ushort)(a + 3));
            mesh.SetNextIndex(a); mesh.SetNextIndex((ushort)(a + 3)); mesh.SetNextIndex((ushort)(a + 1));
        }
    }

    private static void DrawDiamondIcon(MeshGenerationContext ctx)
    {
        Vector2 c = ctx.visualElement.contentRect.center;
        var p = ctx.painter2D;
        p.fillColor = new Color(0.98f, 0.78f, 0.28f);
        p.strokeColor = new Color(0.36f, 0.22f, 0.06f);
        p.lineWidth = 1.4f;
        Diamond(p, c, 8f);
        p.Fill();
        p.Stroke();
        p.fillColor = new Color(1f, 0.98f, 0.88f);
        Diamond(p, c, 3.5f);
        p.Fill();
    }

    private static void Diamond(Painter2D p, Vector2 c, float size)
    {
        p.BeginPath();
        p.MoveTo(c + Vector2.up * size);
        p.LineTo(c + Vector2.right * size);
        p.LineTo(c - Vector2.up * size);
        p.LineTo(c - Vector2.right * size);
        p.ClosePath();
    }

    // ------------------------------------------------------------------ helper UI

    private void HideAll()
    {
        barTop.style.height = 0;
        barBottom.style.height = 0;
        Show(monologueBox, false);
        Show(black, false);
        Show(book, false);
        Show(creditsView, false);
        Show(menuButton, false);
        black.style.opacity = 0f;
        menuButton.style.opacity = 0f;
    }

    private VisualElement Bar(bool top)
    {
        VisualElement bar = Box(container);
        bar.style.position = Position.Absolute;
        bar.style.left = 0;
        bar.style.right = 0;
        if (top)
        {
            bar.style.top = 0;
        }
        else
        {
            bar.style.bottom = 0;
        }

        bar.style.backgroundColor = Color.black;
        return bar;
    }

    private static VisualElement Fill(VisualElement parent)
    {
        VisualElement e = Box(parent);
        e.style.position = Position.Absolute;
        e.style.left = 0;
        e.style.right = 0;
        e.style.top = 0;
        e.style.bottom = 0;
        return e;
    }

    private static VisualElement Box(VisualElement parent)
    {
        var element = new VisualElement { pickingMode = PickingMode.Ignore };
        parent.Add(element);
        return element;
    }

    private Label Text(VisualElement parent, string text, int size, Color color, bool display)
    {
        var label = new Label(text) { pickingMode = PickingMode.Ignore };
        label.style.fontSize = size;
        label.style.color = color;
        label.style.textShadow = new TextShadow { offset = new Vector2(0f, 2f), blurRadius = 4f, color = new Color(0f, 0f, 0f, 0.8f) };
        if (display && displayFont)
        {
            label.style.unityFontDefinition = FontDefinition.FromSDFFont(displayFont);
        }

        parent.Add(label);
        return label;
    }

    private static void Show(VisualElement element, bool visible)
    {
        element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
