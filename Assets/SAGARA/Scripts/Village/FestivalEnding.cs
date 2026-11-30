using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;
using UIImage = UnityEngine.UIElements.Image;

/// <summary>
/// Penutup cerita & kredit 100% 3D in-engine di scene MainVillage_Festival.
/// Dipicu langsung dari tahap 6 ("Sebuah Awal Baru") milik FestivalFlowController:
/// 1. Kamera ditarik mulus dari teras Balai Desa menuju sudut pandang drone malam yang megah & hangat
///    sementara warga, lentera, panggangan, dan kunang-kunang tetap hidup di dunia 3D.
/// 2. Logo SAGARA berproporsi presisi (tanpa gepeng) + pesan penutup hangat tampil di atas desa 3D hidup.
/// 3. Kredit bergulir di atas 3 sudut drone 3D in-engine yang berbeda (Balai Desa, Malam Kebersamaan, Panorama Desa)
///    hingga berakhir tenang pada logo SAGARA & tombol "Kembali ke Menu".
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(UIDocument))]
public sealed class FestivalEnding : MonoBehaviour
{
    [System.Serializable]
    public sealed class CreditSlide
    {
        public Texture2D gambar;
        public string bab;
    }

    [System.Serializable]
    public sealed class CreditEntry
    {
        public string nama;
        public string keterangan;
    }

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

    [Header("Identitas Penutup")]
    [Tooltip("Logo SAGARA (Art/MainMenu/SAGARA_TitleLogo.png). Ditampilkan dengan rasio asli tanpa distorsi.")]
    [SerializeField] private Texture2D logo;
    [SerializeField] private string closingLine = "Sampai jumpa di Festival Bahari berikutnya!";
    [SerializeField] private string menuScene = "MainMenu";

    [Header("Daftar Kredit")]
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
                new CreditEntry { nama = "Bu Ratna", keterangan = "Kepala Desa Lembayung" },
                new CreditEntry { nama = "Pak Darma", keterangan = "Nelayan Pesisir & Ikan Bakar" },
                new CreditEntry { nama = "Bu Sari & Kak Naya", keterangan = "Warga Desa & Penjaga Lapak" },
                new CreditEntry { nama = "Sagara", keterangan = "Yang akhirnya pulang dan merawat pulau" },
            },
        },
        new CreditSection
        {
            judul = "Aset & Teknologi",
            isi = new[]
            {
                new CreditEntry { nama = "Quaternius", keterangan = "Stylized Village & Nature Assets" },
                new CreditEntry { nama = "Meshy AI & Blender", keterangan = "Karakter & Arsitektur Desa Lembayung" },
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
                new CreditEntry { nama = "Kamu", keterangan = "yang telah merawat dan memulihkan Desa Lembayung" },
            },
        },
    };

    // Dipertahankan hanya untuk kompatibilitas serialisasi scene lama (tidak lagi menampilkan slide foto)
    [SerializeField, HideInInspector] private CreditSlide[] slides = new CreditSlide[0];
    [SerializeField, HideInInspector] private Texture2D bookTexture;
    [SerializeField, HideInInspector] private Texture2D endingPhoto;

    private static readonly Color Cream = new Color(1f, 0.96f, 0.87f);
    private static readonly Color Gold = new Color(1f, 0.83f, 0.45f);
    private static readonly Color SoftMint = new Color(0.88f, 0.94f, 0.92f);

    private VisualElement container;
    private VisualElement titleOverlay;
    private VisualElement titleCard;
    private VisualElement creditsView;
    private VisualElement creditsColumn;
    private VisualElement chapterRow;
    private Label chapterLabel;
    private Button menuButton;
    private Label menuLabel;

    private Coroutine droneFlightRoutine;
    private bool started;

    public static bool IsAnyPlaying { get; private set; }
    public bool IsPlaying => started;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        IsAnyPlaying = false;
    }

    private void OnEnable()
    {
        container = new VisualElement { name = "FestivalEnding3D", pickingMode = PickingMode.Ignore };
        container.StretchToParentSize();
        if (presentationStyle) container.styleSheets.Add(presentationStyle);
        if (bodyFont) container.style.unityFontDefinition = FontDefinition.FromSDFFont(bodyFont);

        BuildTitleOverlay();
        BuildCredits();

        menuButton = new Button(OnMenuClicked) { text = string.Empty, focusable = false };
        menuButton.AddToClassList("coast-completion-cta");
        menuButton.style.position = Position.Absolute;
        menuButton.style.bottom = Length.Percent(8.5f);
        menuButton.style.alignSelf = Align.Center;
        menuLabel = MakeText(menuButton, "Kembali ke Menu", 17, new Color(0.24f, 0.15f, 0.04f), true);
        menuLabel.AddToClassList("coast-cta-label");
        container.Add(menuButton);

        HideAll();
    }

    private void OnDisable()
    {
        if (started) IsAnyPlaying = false;
        container?.RemoveFromHierarchy();
    }

    private void Update()
    {
        var doc = GetComponent<UIDocument>();
        VisualElement root = doc ? doc.rootVisualElement : null;
        if (root != null)
        {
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
    }

    /// <summary>
    /// Memulai rangkaian Ending & Credits 100% 3D in-engine (dipanggil oleh FestivalFlowController setelah Stage 6).
    /// </summary>
    public void StartInEngineEnding()
    {
        if (started) return;
        started = true;
        StartCoroutine(RunInEngineEndingSequence());
    }

    private IEnumerator RunInEngineEndingSequence()
    {
        IsAnyPlaying = true;
        LockGameplayForEnding();

        // 1. Transisi kamera mulus dari posisi terakhir teras Balai Desa -> Wide Drone Night Festival!
        yield return PullBackToWideFestivalVista(3.2f);

        // 2. Tampilkan Logo SAGARA proporsional + kalimat penutup hangat di atas desa 3D hidup
        Show(titleOverlay, true);
        titleOverlay.style.opacity = 0f;
        titleCard.style.translate = new Translate(0f, 18f, 0f);
        yield return Animate(1.1f, t =>
        {
            titleOverlay.style.opacity = t;
            titleCard.style.translate = new Translate(0f, (1f - t) * 18f, 0f);
        });

        // Kamera terus bergerak pelan saat title card tampil
        droneFlightRoutine = StartCoroutine(RunLiveFestivalDroneShots());
        yield return WaitOrSkip(5.5f);

        // Pudarkan title card mulus tanpa potongan ke layar hitam
        yield return Animate(0.95f, t => titleOverlay.style.opacity = 1f - t);
        Show(titleOverlay, false);

        // 3. Kredit bergulir di atas 3 sudut kamera drone 3D in-engine yang terus hidup
        yield return RollCredits();

        bool menuAvailable = !string.IsNullOrEmpty(menuScene) && Application.CanStreamedLevelBeLoaded(menuScene);
        menuLabel.text = menuAvailable ? "Kembali ke Menu" : "Keluar dari Game";
        Show(menuButton, true);
        yield return Animate(0.6f, t => menuButton.style.opacity = t);
    }

    // =========================================================================
    // KAMERA 3D IN-ENGINE (PULL-BACK + 3 DRONE SEGMENTS HIDUP)
    // =========================================================================

    private IEnumerator PullBackToWideFestivalVista(float duration)
    {
        Camera cam = Camera.main;
        if (!cam) yield break;

        Vector3 startPos = cam.transform.position;
        Quaternion startRot = cam.transform.rotation;
        cam.orthographic = false;
        cam.fieldOfView = 39f;

        Vector3 endPos = new Vector3(-5.2f, 14.2f, -18.0f);
        Vector3 endLook = new Vector3(0.0f, 2.2f, 8.2f);
        Quaternion endRot = Quaternion.LookRotation(endLook - endPos, Vector3.up);

        float t = 0f;
        while (t < 1f && cam)
        {
            t = Mathf.Min(1f, t + Time.unscaledDeltaTime / duration);
            float e = Mathf.SmoothStep(0f, 1f, t);
            cam.transform.SetPositionAndRotation(Vector3.Lerp(startPos, endPos, e), Quaternion.Slerp(startRot, endRot, e));
            yield return null;
        }
    }

    private IEnumerator RunLiveFestivalDroneShots()
    {
        Camera cam = Camera.main;
        if (!cam) yield break;
        cam.orthographic = false;

        var segments = new (string label, Vector3 posA, Vector3 posB, Vector3 lookA, Vector3 lookB, float fov, float dur)[]
        {
            (
                "Balai Desa & Alun-Alun Lembayung",
                new Vector3(-5.2f, 14.2f, -18.0f),
                new Vector3(11.5f, 13.4f, -15.5f),
                new Vector3(0.0f, 2.2f, 8.2f),
                new Vector3(0.0f, 2.4f, 10.5f),
                39f, 12.5f
            ),
            (
                "Kehangatan Malam Kebersamaan",
                new Vector3(-13.8f, 7.6f, -11.5f),
                new Vector3(12.8f, 8.2f, -12.0f),
                new Vector3(-2.5f, 1.3f, -2.5f),
                new Vector3(2.0f, 1.4f, -1.5f),
                40f, 12.0f
            ),
            (
                "Desa Lembayung di Bawah Bintang",
                new Vector3(18.5f, 19.5f, -22.0f),
                new Vector3(-17.5f, 21.0f, -21.5f),
                new Vector3(0.0f, 2.6f, 6.5f),
                new Vector3(0.0f, 2.4f, 7.5f),
                41f, 14.0f
            ),
        };

        int segIdx = 0;
        while (cam)
        {
            var seg = segments[segIdx];
            if (chapterLabel != null) chapterLabel.text = seg.label;

            // Mulai segmen berikutnya dengan interpolasi mulus dari posisi kamera saat ini bila transisi segmen
            Vector3 startPos = segIdx == 0 ? cam.transform.position : seg.posA;
            Quaternion startRot = cam.transform.rotation;

            // Untuk perpindahan antar segmen (idx > 0 atau loop ulang), lakukan cross-glide halus 1.8 detik
            if (Vector3.Distance(cam.transform.position, seg.posA) > 1.2f)
            {
                Quaternion targetInitRot = Quaternion.LookRotation(seg.lookA - seg.posA, Vector3.up);
                float blend = 0f;
                while (blend < 1f && cam)
                {
                    blend = Mathf.Min(1f, blend + Time.unscaledDeltaTime / 2.2f);
                    float b = Mathf.SmoothStep(0f, 1f, blend);
                    cam.transform.SetPositionAndRotation(Vector3.Lerp(startPos, seg.posA, b), Quaternion.Slerp(startRot, targetInitRot, b));
                    yield return null;
                }
            }

            float elapsed = 0f;
            while (elapsed < seg.dur && cam)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / seg.dur);
                float e = Mathf.SmoothStep(0f, 1f, u);
                cam.fieldOfView = seg.fov;
                Vector3 p = Vector3.Lerp(seg.posA, seg.posB, e);
                Vector3 l = Vector3.Lerp(seg.lookA, seg.lookB, e);
                cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(l - p, Vector3.up));
                yield return null;
            }

            segIdx = (segIdx + 1) % segments.Length;
        }
    }

    // =========================================================================
    // UI PENUTUP (TITLE OVERLAY + LIVE 3D CREDITS)
    // =========================================================================

    private void BuildTitleOverlay()
    {
        titleOverlay = MakeFill(container);
        titleOverlay.style.justifyContent = Justify.Center;
        titleOverlay.style.alignItems = Align.Center;
        titleOverlay.generateVisualContent += DrawEndingVignette;

        titleCard = MakeBox(titleOverlay);
        titleCard.style.alignItems = Align.Center;
        titleCard.style.maxWidth = 760;
        titleCard.style.paddingLeft = 24;
        titleCard.style.paddingRight = 24;

        var eyebrow = MakeText(titleCard, "MAIN STORY COMPLETED", 15, Gold, true);
        eyebrow.style.letterSpacing = 4.2f;
        eyebrow.style.marginBottom = 14;

        if (logo)
        {
            BuildProportionalLogo(titleCard, 480f, 14f);
        }
        else
        {
            var t1 = MakeText(titleCard, "SAGARA", 68, Cream, true);
            t1.style.letterSpacing = 6f;
            var t2 = MakeText(titleCard, "Stories of the Island", 22, Gold, true);
            t2.style.marginBottom = 16;
        }

        var wave = MakeBox(titleCard);
        wave.style.width = 210;
        wave.style.height = 18;
        wave.style.marginBottom = 18;
        wave.generateVisualContent += DrawWave;

        var quote1 = MakeText(titleCard, "Setiap perubahan besar berawal dari kepedulian kecil.", 21, Cream, false);
        quote1.style.unityTextAlign = TextAnchor.MiddleCenter;
        quote1.style.unityFontStyleAndWeight = FontStyle.Italic;
        quote1.style.marginBottom = 6;

        var quote2 = MakeText(titleCard, "Terima kasih telah merawat dan menjaga Desa Lembayung.", 19, SoftMint, false);
        quote2.style.unityTextAlign = TextAnchor.MiddleCenter;
    }

    private void BuildCredits()
    {
        creditsView = MakeFill(container);
        creditsView.style.backgroundColor = Color.clear;
        creditsView.style.overflow = Overflow.Hidden;

        var shade = MakeFill(creditsView);
        shade.generateVisualContent += DrawCreditShade;

        creditsColumn = MakeBox(creditsView);
        creditsColumn.style.position = Position.Absolute;
        creditsColumn.style.left = 0;
        creditsColumn.style.right = 0;
        creditsColumn.style.alignItems = Align.Center;

        foreach (CreditSection section in creditSections)
        {
            CreditLabel(section.judul.ToUpperInvariant(), 16, Gold, true, 22f, 4f);
            foreach (CreditEntry entry in section.isi)
            {
                CreditLabel(entry.nama, 32, Cream, true, 2f, 0.5f);
                Label note = CreditLabel(entry.keterangan, 17, SoftMint, false, 24f, 0.4f);
                note.style.whiteSpace = WhiteSpace.Normal;
                note.style.maxWidth = 640;
            }

            MakeBox(creditsColumn).style.height = 78;
        }

        if (logo)
        {
            BuildProportionalLogo(creditsColumn, 480f, 18f);
        }
        else
        {
            CreditLabel("SAGARA", 64, Cream, true, 0f, 5f);
            CreditLabel("Stories of the Island", 22, Gold, true, 20f, 1f);
        }

        CreditLabel(closingLine, 19, Cream, false, 0f, 0.5f);

        // Nama sudut kamera 3D hidup di kiri bawah
        chapterRow = MakeBox(creditsView);
        chapterRow.style.position = Position.Absolute;
        chapterRow.style.left = 36;
        chapterRow.style.bottom = 30;
        chapterRow.style.flexDirection = FlexDirection.Row;
        chapterRow.style.alignItems = Align.Center;

        var diamond = MakeBox(chapterRow);
        diamond.style.width = 16;
        diamond.style.height = 16;
        diamond.style.marginRight = 9;
        diamond.generateVisualContent += DrawDiamondIcon;

        chapterLabel = MakeText(chapterRow, "Balai Desa & Alun-Alun Lembayung", 16, Cream, true);

        Label hint = MakeText(creditsView, "Tahan E untuk mempercepat", 14, new Color(1f, 1f, 1f, 0.65f), false);
        hint.style.position = Position.Absolute;
        hint.style.right = 32;
        hint.style.bottom = 30;
    }

    private IEnumerator RollCredits()
    {
        Show(creditsView, true);
        creditsView.style.opacity = 0f;
        creditsColumn.style.top = 100000f;
        yield return null;

        float viewHeight = Mathf.Max(1f, creditsView.layout.height);
        float columnHeight = Mathf.Max(1f, creditsColumn.layout.height);
        float endTop = viewHeight * 0.60f - columnHeight;
        float y = viewHeight;
        creditsColumn.style.top = y;

        StartCoroutine(Animate(1.1f, t => creditsView.style.opacity = t));

        while (y > endTop)
        {
            Keyboard k = Keyboard.current;
            bool fast = k != null && (k.eKey.isPressed || k.enterKey.isPressed || k.spaceKey.isPressed);
            y = Mathf.Max(endTop, y - Time.unscaledDeltaTime * (fast ? 420f : 62f));
            creditsColumn.style.top = y;
            yield return null;
        }
    }

    /// <summary>
    /// Menampilkan logo SAGARA menggunakan UIImage ScaleToFit dengan dimensi terkunci pada rasio aspek asli tekstur
    /// sehingga tidak pernah gepeng atau terpotong di resolusi mana pun.
    /// </summary>
    private void BuildProportionalLogo(VisualElement parent, float targetWidth, float marginBottom)
    {
        float aspect = logo && logo.width > 0 ? (float)logo.height / logo.width : 0.4f;
        var img = new UIImage
        {
            image = logo,
            scaleMode = ScaleMode.ScaleToFit,
            pickingMode = PickingMode.Ignore,
        };
        img.style.width = targetWidth;
        img.style.height = Mathf.Round(targetWidth * aspect);
        img.style.maxWidth = Length.Percent(85f);
        img.style.flexShrink = 0;
        img.style.marginBottom = marginBottom;
        parent.Add(img);
    }

    private Label CreditLabel(string text, int size, Color color, bool display, float marginBottom, float spacing)
    {
        Label label = MakeText(creditsColumn, text, size, color, display);
        label.style.marginBottom = marginBottom;
        label.style.letterSpacing = spacing;
        label.style.unityTextAlign = TextAnchor.MiddleCenter;
        return label;
    }

    // =========================================================================
    // KONTROL GAMEPLAY & MENU
    // =========================================================================

    private void LockGameplayForEnding()
    {
        PlayerMovement movement = FindFirstObjectByType<PlayerMovement>();
        if (movement)
        {
            movement.enabled = false;
            Animator animator = movement.GetComponentInChildren<Animator>();
            if (animator) animator.SetBool("isWalking", false);
        }

        foreach (MonoBehaviour b in new MonoBehaviour[]
                 {
                     FindFirstObjectByType<PlayerNpcInteraction>(),
                     FindFirstObjectByType<PlayerInfoBoardInteraction>(),
                     FindFirstObjectByType<VillageHud>(),
                     Camera.main ? Camera.main.GetComponent<PlayerCameraFollow>() : null,
                     Camera.main ? Camera.main.GetComponent<DermagaCameraPresentation>() : null,
                 })
        {
            if (b) b.enabled = false;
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

    // =========================================================================
    // PAINTER 2D (VIGNETTE RINGAN, CREDIT SHADE, WAVE, DIAMOND)
    // =========================================================================

    private static void DrawEndingVignette(MeshGenerationContext ctx)
    {
        Rect r = ctx.visualElement.contentRect;
        if (r.width < 10f || r.height < 10f) return;

        // Lapisan teduh tipis di tengah agar logo & teks penutup tajam sambil tetap menampakkan desa 3D bercahaya!
        float[] ys = { 0f, r.height * 0.28f, r.height * 0.50f, r.height * 0.72f, r.height };
        byte[] alpha = { 48, 124, 152, 124, 58 };
        var mesh = ctx.Allocate(10, 24);
        for (int i = 0; i < 5; i++)
        {
            var col = new Color32(6, 11, 20, alpha[i]);
            mesh.SetNextVertex(new Vertex { position = new Vector3(0f, ys[i], Vertex.nearZ), tint = col });
            mesh.SetNextVertex(new Vertex { position = new Vector3(r.width, ys[i], Vertex.nearZ), tint = col });
        }

        for (int i = 0; i < 4; i++)
        {
            var a = (ushort)(i * 2);
            mesh.SetNextIndex(a); mesh.SetNextIndex((ushort)(a + 1)); mesh.SetNextIndex((ushort)(a + 3));
            mesh.SetNextIndex(a); mesh.SetNextIndex((ushort)(a + 3)); mesh.SetNextIndex((ushort)(a + 2));
        }
    }

    private static void DrawCreditShade(MeshGenerationContext ctx)
    {
        Rect r = ctx.visualElement.contentRect;
        if (r.width < 10f) return;

        float[] xs = { 0f, r.width * 0.26f, r.width * 0.50f, r.width * 0.74f, r.width };
        byte[] alpha = { 40, 126, 158, 126, 40 };
        var mesh = ctx.Allocate(10, 24);
        for (int i = 0; i < 5; i++)
        {
            var col = new Color32(6, 12, 22, alpha[i]);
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

    private static void DrawWave(MeshGenerationContext ctx)
    {
        Rect r = ctx.visualElement.contentRect;
        var p = ctx.painter2D;
        p.lineCap = LineCap.Round;
        p.lineWidth = 2.4f;
        p.strokeColor = new Color(Gold.r, Gold.g, Gold.b, 0.85f);
        p.BeginPath();
        for (int i = 0; i <= 48; i++)
        {
            float x = r.width * i / 48f;
            float y = r.height * 0.5f + Mathf.Sin(i * 0.52f) * 3.8f;
            if (i == 0) p.MoveTo(new Vector2(x, y)); else p.LineTo(new Vector2(x, y));
        }
        p.Stroke();
    }

    private static void DrawDiamondIcon(MeshGenerationContext ctx)
    {
        Vector2 c = ctx.visualElement.contentRect.center;
        var p = ctx.painter2D;
        p.fillColor = new Color(0.98f, 0.78f, 0.28f);
        p.strokeColor = new Color(0.36f, 0.22f, 0.06f);
        p.lineWidth = 1.4f;
        Diamond(p, c, 7.2f);
        p.Fill();
        p.Stroke();
        p.fillColor = new Color(1f, 0.98f, 0.88f);
        Diamond(p, c, 3.2f);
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

    // =========================================================================
    // HELPER UI & COROUTINE
    // =========================================================================

    private void HideAll()
    {
        Show(titleOverlay, false);
        Show(creditsView, false);
        Show(menuButton, false);
        menuButton.style.opacity = 0f;
    }

    private static IEnumerator WaitOrSkip(float seconds)
    {
        yield return null;
        float end = Time.unscaledTime + seconds;
        while (Time.unscaledTime < end && !AdvancePressed())
        {
            yield return null;
        }
    }

    private static IEnumerator Animate(float seconds, System.Action<float> step)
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
        Keyboard k = Keyboard.current;
        return k != null && (k.eKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame);
    }

    private static VisualElement MakeFill(VisualElement parent)
    {
        VisualElement e = MakeBox(parent);
        e.style.position = Position.Absolute;
        e.style.left = 0;
        e.style.right = 0;
        e.style.top = 0;
        e.style.bottom = 0;
        return e;
    }

    private static VisualElement MakeBox(VisualElement parent)
    {
        var element = new VisualElement { pickingMode = PickingMode.Ignore };
        parent.Add(element);
        return element;
    }

    private Label MakeText(VisualElement parent, string text, int size, Color color, bool display)
    {
        var label = new Label(text) { pickingMode = PickingMode.Ignore };
        label.style.fontSize = size;
        label.style.color = color;
        label.style.textShadow = new TextShadow { offset = new Vector2(0f, 2f), blurRadius = 5f, color = new Color(0f, 0f, 0f, 0.85f) };
        if (display && displayFont) label.style.unityFontDefinition = FontDefinition.FromSDFFont(displayFont);
        parent.Add(label);
        return label;
    }

    private static void Show(VisualElement element, bool visible)
    {
        if (element != null) element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
