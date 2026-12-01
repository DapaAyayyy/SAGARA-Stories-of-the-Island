using System;
using System.Collections.Generic;
using Sagara.Dermaga.Fishing;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace Sagara.DermagaV2
{
    internal sealed partial class DermagaCoralOverlay
    {
        internal struct Icons
        {
            public Texture2D journal;
            public Texture2D fish;
            public Texture2D coral;
            public Texture2D locked;
            public Texture2D close;
            public Texture2D rotate;
            public Texture2D bookSpread;
        }

        private static readonly string[] Narration =
        {
            "Lihat ke sana, Nak. Sebagian terumbu karang di perairan ini mulai rusak.",
            "Padahal, karang menjadi tempat berlindung bagi banyak ikan dan makhluk laut. Kita harus membantu memulihkannya.",
            "Kita gunakan fragmen karang dari pembibitan, lalu memasangnya pada rangka yang sudah ditambatkan.",
            "Pelan-pelan, Nak. Pastikan setiap fragmen terpasang kuat tanpa merusak karang di sekitarnya.",
            "Lihat betapa luasnya laut kita. Rangka yang kita pasang memang kecil, tetapi ini langkah penting.",
            "Karang-karang ini masih membutuhkan waktu untuk tumbuh. Kita akan terus menjaga dan memantau perkembangannya."
        };

        private const float FadeSeconds = .48f;
        private const float BookOpenDuration = .22f;
        private const float BookCloseDuration = .18f;

        // Top-right HUD Journal button (always visible from start; strictly locked until FishingUnlocked!)
        private readonly Button journalShortcut;
        private readonly VisualElement shortcutIcon;
        private bool shortcutUnlocked;
        private float shortcutShakeTimer;

        // Consistent non-AI-slop frosted coastal toast for locked feedback
        private readonly VisualElement lockedToast;
        private readonly VisualElement lockedToastBg;
        private readonly Label lockedToastLabel;
        private float lockedToastUntil;
        private float lockedToastVis;

        // Cinematic coral expedition overlay
        private readonly VisualElement cinematic;
        private readonly VisualElement frame;
        private readonly VisualElement[] stills = new VisualElement[2];
        private readonly VisualElement cinemaScrim;
        private readonly VisualElement dialoguePanel;
        private readonly Label narration;
        private readonly VisualElement cinemaContinueArrow;
        private readonly VisualElement cinematicKeys;

        // Beloved 2-Page Living 3D Field Journal (Left: Header + Tabs + 5 Tactile 3D Cards | Right: Spacious Live 3D Diorama + Crisp Notes)
        private readonly VisualElement journal;
        private readonly VisualElement journalDeskBg;
        private readonly VisualElement bookSpread;
        private readonly Label journalCount;
        private readonly VisualElement progressFill;
        private readonly Button fishTab;
        private readonly Button coralTab;
        private readonly VisualElement coralTabIcon;
        private readonly VisualElement grid;
        private readonly VisualElement detail;
        private VisualElement activeAquariumBg;
        private VisualElement activeDetailWrap;
        private Button selectedCard;

        private readonly List<Button> activeCards = new List<Button>();
        private readonly List<Action> cardSelectActions = new List<Action>();

        private readonly Texture2D[] illustrations;
        private readonly Font displayFont;
        private readonly Font bodyFont;
        private readonly FontAsset displayFontAsset;
        private readonly FontAsset bodyFontAsset;
        private readonly Icons icons;
        private readonly DermagaJournalPreview preview;

        private DermagaIntroProgress progress;
        private FishingConfiguration fishing;
        private FishingVisualCatalog fishCatalog;
        private DermagaCoralExpedition.CoralRecord[] corals;
        private bool currentIsCoral;
        private int currentIndex;

        // Clean, snappy living UI animation state (NO drawn paper-flip overlay!)
        private float bookOpenAnim = 1f;
        private bool bookClosing;
        private float bookCloseAnim;
        private Action onJournalClosed;

        private float cardsAppearTime;
        private float detailPopAnim = 1f;
        private float coralTabShakeTimer;

        // Expedition state
        private int line;
        private int front;
        private int imageIndex;
        private float fadeStarted;
        private float sceneStarted;
        private float nextPress;
        private float exitStarted;
        private float exitOpacity;
        private Action onExit;
        public bool Exiting => onExit != null;

        internal DermagaCoralOverlay(VisualElement root, StyleSheet style, Font displayFont, Font bodyFont,
            FontAsset displayFontAsset, FontAsset bodyFontAsset,
            Texture2D[] illustrations, Shader previewShader, Icons icons, Action showJournal, Action closeJournal, Action advance, Action finish)
        {
            this.illustrations = illustrations;
            this.icons = icons;
            this.displayFont = displayFont;
            this.bodyFont = bodyFont;
            this.displayFontAsset = displayFontAsset;
            this.bodyFontAsset = bodyFontAsset;
            preview = new DermagaJournalPreview(previewShader);

            root.pickingMode = PickingMode.Ignore;
            root.StretchToParentSize();
            ApplyBodyFont(root);
            if (style)
            {
                root.styleSheets.Add(style);
            }

            // --- TOP-RIGHT "JURNAL" BUTTON (VISIBLE FROM START; LOCKED UNTIL QUEST DONE!) ---
            journalShortcut = new Button(() =>
            {
                if (shortcutUnlocked)
                {
                    showJournal();
                }
                else
                {
                    ShowShortcutLockedToast("Jurnal Pesisir terbuka setelah perbaikan dermaga selesai.");
                }
            }) { text = "", focusable = false };
            journalShortcut.AddToClassList("sagara-journal-shortcut");
            root.Add(journalShortcut);
            shortcutIcon = MakeElement(journalShortcut, "sagara-shortcut-icon", ignorePicking: true);
            if (icons.journal)
            {
                shortcutIcon.style.backgroundImage = new StyleBackground(icons.journal);
            }
            MakeLabel(journalShortcut, "Jurnal", "sagara-shortcut-text", title: true);
            AttachTactileFeedback(journalShortcut);

            // --- CINEMATIC CORAL EXPEDITION OVERLAY ---
            cinematic = MakeElement(root, "sagara-cinema");
            frame = MakeElement(cinematic, "sagara-still-frame");
            cinematic.RegisterCallback<GeometryChangedEvent>(ResizeFrame);
            stills[0] = MakeElement(frame, "sagara-still");
            stills[1] = MakeElement(frame, "sagara-still");
            foreach (var still in stills)
            {
                still.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            }

            cinemaScrim = MakeElement(frame, "sagara-cinema-scrim", ignorePicking: true);
            cinemaScrim.generateVisualContent += DrawCinemaScrim;

            dialoguePanel = MakeElement(frame, "sagara-cinema-dialogue", ignorePicking: true);
            var speakerRow = MakeElement(dialoguePanel, "sagara-cinema-speaker-row", ignorePicking: true);
            MakeElement(speakerRow, "sagara-cinema-speaker-line", ignorePicking: true);
            MakeLabel(speakerRow, "Pak Darma", "sagara-cinema-speaker", title: true);
            MakeElement(speakerRow, "sagara-cinema-speaker-line", ignorePicking: true);

            narration = MakeLabel(dialoguePanel, "", "sagara-narration", title: true);
            cinemaContinueArrow = MakeElement(dialoguePanel, "sagara-cinema-continue-arrow", ignorePicking: true);
            cinemaContinueArrow.generateVisualContent += DrawContinueChevron;

            cinematicKeys = MakeElement(frame, "sagara-cinema-keys");
            var nextButton = new Button(() => { DermagaUiAudio.PlayClick(); advance(); }) { text = "", focusable = false };
            nextButton.AddToClassList("sagara-cinema-key");
            nextButton.AddToClassList("sagara-cinema-key-primary");
            AttachTactileFeedback(nextButton);
            cinematicKeys.Add(nextButton);
            var nextCap = MakeElement(nextButton, "sagara-cinema-keycap", ignorePicking: true);
            MakeLabel(nextCap, "E", "sagara-cinema-keycap-text", title: true);
            MakeLabel(nextButton, "Lanjut", "sagara-cinema-key-label", title: true);

            var skipButton = new Button(() => { DermagaUiAudio.PlayClick(); finish(); }) { text = "", focusable = false };
            skipButton.AddToClassList("sagara-cinema-key");
            AttachTactileFeedback(skipButton);
            cinematicKeys.Add(skipButton);
            var skipCap = MakeElement(skipButton, "sagara-cinema-keycap", ignorePicking: true);
            MakeLabel(skipCap, "Esc", "sagara-cinema-keycap-text", title: true);
            MakeLabel(skipButton, "Lewati", "sagara-cinema-key-label", title: true);

            // --- LIVING 3D OPEN FIELD BOOK ("JURNAL PESISIR") ---
            journal = MakeElement(root, "sagara-journal");

            // Warm sunlit coastal ambience + drifting sunlight motes behind the book
            journalDeskBg = MakeElement(journal, "sagara-desk-ambience", ignorePicking: true);
            journalDeskBg.generateVisualContent += DrawDeskAmbience;

            // Physical Open Leather Hardcover Book
            bookSpread = MakeElement(journal, "sagara-book-spread");
            if (icons.bookSpread)
            {
                bookSpread.style.backgroundImage = new StyleBackground(icons.bookSpread);
            }

            // Top Header Row across the two pages (Left: Book Icon + Title + Progress | Right: Clean Tutup ×)
            var topBar = MakeElement(bookSpread, "sagara-book-topbar");
            var titleGroup = MakeElement(topBar, "sagara-title-group");
            var titleIcon = MakeElement(titleGroup, "sagara-title-icon", ignorePicking: true);
            if (icons.journal)
            {
                titleIcon.style.backgroundImage = new StyleBackground(icons.journal);
            }
            var titleStack = MakeElement(titleGroup, "sagara-title-stack");
            MakeLabel(titleStack, "Jurnal Pesisir", "sagara-journal-title", title: true);
            var progressRow = MakeElement(titleStack, "sagara-progress-row");
            var progressTrack = MakeElement(progressRow, "sagara-progress-track", ignorePicking: true);
            progressFill = MakeElement(progressTrack, "sagara-progress-fill", ignorePicking: true);
            journalCount = MakeLabel(progressRow, "", "sagara-journal-count", title: true);

            // Clean tactile 3D Tutup × button (zero clunky Esc badge!)
            var closeButton = new Button(() => { DermagaUiAudio.PlayClick(); closeJournal(); }) { text = "", focusable = false };
            closeButton.AddToClassList("sagara-close");
            AttachTactileFeedback(closeButton);
            topBar.Add(closeButton);
            MakeLabel(closeButton, "Tutup", "sagara-close-text", title: true);
            if (icons.close)
            {
                var cx = MakeElement(closeButton, "sagara-close-icon", ignorePicking: true);
                cx.style.backgroundImage = new StyleBackground(icons.close);
            }

            // Two-Page Open Spread Columns (Left: Category Tabs + 5 Tactile 3D Cards | Right: Live 3D Diorama + Notes)
            var columns = MakeElement(bookSpread, "sagara-spread-columns");

            // === LEFT PAGE ===
            var leftPage = MakeElement(columns, "sagara-left-page");
            var tabs = MakeElement(leftPage, "sagara-tabs");
            fishTab = BuildTabButton(tabs, "Koleksi Ikan", icons.fish, () => RequestCategorySwitch(false), out _);
            coralTab = BuildTabButton(tabs, "Koleksi Karang", icons.coral, () => RequestCategorySwitch(true), out coralTabIcon);
            grid = MakeElement(leftPage, "sagara-grid");

            // === RIGHT PAGE ===
            var rightPage = MakeElement(columns, "sagara-right-page");
            detail = MakeElement(rightPage, "sagara-detail");

            // --- CONSISTENT NON-AI-SLOP FROSTED COASTAL LOCKED TOAST ---
            lockedToast = MakeElement(root, "sagara-locked-toast", ignorePicking: true);
            lockedToastBg = MakeElement(lockedToast, "sagara-locked-toast-bg", ignorePicking: true);
            lockedToastBg.generateVisualContent += DrawLockedToastBg;
            if (icons.locked)
            {
                var li = MakeElement(lockedToast, "sagara-locked-toast-icon", ignorePicking: true);
                li.style.backgroundImage = new StyleBackground(icons.locked);
            }
            lockedToastLabel = MakeLabel(lockedToast, "", "sagara-locked-toast-text", title: true);
            lockedToast.style.display = DisplayStyle.None;

            cinematic.style.display = DisplayStyle.None;
            journal.style.display = DisplayStyle.None;
            journalShortcut.style.display = DisplayStyle.None;
        }

        private Button BuildTabButton(VisualElement parent, string label, Texture2D iconTex, Action onClick, out VisualElement iconEl)
        {
            var btn = new Button(onClick) { text = "", focusable = false };
            btn.AddToClassList("sagara-tab");
            AttachTactileFeedback(btn);
            parent.Add(btn);
            iconEl = MakeElement(btn, "sagara-tab-icon", ignorePicking: true);
            if (iconTex)
            {
                iconEl.style.backgroundImage = new StyleBackground(iconTex);
            }
            MakeLabel(btn, label, "sagara-tab-label", title: true);
            return btn;
        }

        internal void SetJournalShortcut(bool visible, bool unlocked = true)
        {
            shortcutUnlocked = unlocked;
            journalShortcut.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            journalShortcut.EnableInClassList("sagara-shortcut-locked", !unlocked);
            if (shortcutIcon != null)
            {
                Texture2D tex = unlocked ? icons.journal : (icons.locked ? icons.locked : icons.journal);
                if (tex)
                {
                    shortcutIcon.style.backgroundImage = new StyleBackground(tex);
                }
            }
        }

        internal void PulseJournalShortcut()
        {
            journalShortcut.AddToClassList("sagara-ui-pressed");
            journalShortcut.schedule.Execute(() => journalShortcut.RemoveFromClassList("sagara-ui-pressed")).StartingIn(140);
        }

        internal void ShowShortcutLockedToast(string message)
        {
            DermagaUiAudio.PlayLocked();
            shortcutShakeTimer = 0.34f;
            ShowToast(message);
        }

        private void ShowToast(string message)
        {
            lockedToastLabel.text = message;
            lockedToastUntil = Time.unscaledTime + 3.0f;
            lockedToast.BringToFront();
        }

        internal void UpdateHudFeedback()
        {
            float dt = Time.unscaledDeltaTime;
            if (shortcutShakeTimer > 0f)
            {
                shortcutShakeTimer = Mathf.Max(0f, shortcutShakeTimer - dt);
                float t = shortcutShakeTimer / 0.34f;
                float shakeX = Mathf.Sin(t * Mathf.PI * 5f) * 5.5f * t;
                journalShortcut.style.translate = new Translate(shakeX, 0f, 0f);
            }
            else
            {
                journalShortcut.style.translate = new Translate(0f, 0f, 0f);
            }

            UpdateLockedToast(dt);
        }

        private void UpdateLockedToast(float dt)
        {
            bool want = Time.unscaledTime < lockedToastUntil;
            lockedToastVis = Mathf.MoveTowards(lockedToastVis, want ? 1f : 0f, dt * (want ? 7.5f : 5.5f));
            bool show = lockedToastVis > 0.01f;
            lockedToast.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (show)
            {
                float e = Smooth(lockedToastVis);
                lockedToast.style.opacity = e;
                lockedToast.style.translate = new Translate(0f, (1f - e) * -10f, 0f);
                lockedToastBg.MarkDirtyRepaint();
            }
        }

        // --- EXPEDITION CINEMATIC ---

        internal void OpenExpedition()
        {
            onExit = null;
            line = 0;
            front = 0;
            imageIndex = 0;
            fadeStarted = Time.unscaledTime;
            sceneStarted = fadeStarted;
            nextPress = fadeStarted + FadeSeconds;
            cinematic.style.display = DisplayStyle.Flex;
            cinematic.style.opacity = 0;
            dialoguePanel.style.display = DisplayStyle.Flex;
            stills[front].style.backgroundImage = new StyleBackground(illustrations[0]);
            stills[front].style.opacity = 1;
            stills[1 - front].style.opacity = 0;
            ResizeFrame(null);
            UpdateNarration();
        }

        internal void AdvanceExpedition(Action returnToDock)
        {
            if (Exiting || Time.unscaledTime < nextPress)
            {
                return;
            }

            line++;
            nextPress = Time.unscaledTime + .16f;
            if (line >= Narration.Length)
            {
                returnToDock();
                return;
            }

            int nextImage = line / 2;
            if (nextImage != imageIndex)
            {
                front = 1 - front;
                imageIndex = nextImage;
                stills[front].style.opacity = 0f;
                stills[front].style.backgroundImage = new StyleBackground(illustrations[imageIndex]);
                stills[front].BringToFront();
                sceneStarted = Time.unscaledTime;
                nextPress = sceneStarted + FadeSeconds;
                cinemaScrim.BringToFront();
                dialoguePanel.BringToFront();
                cinematicKeys.BringToFront();
            }
            UpdateNarration();
        }

        internal void UpdateExpedition()
        {
            float now = Time.unscaledTime;
            if (Exiting)
            {
                float fadeOut = Mathf.Clamp01((now - exitStarted) / FadeSeconds);
                cinematic.style.opacity = exitOpacity * (1f - Smooth(fadeOut));
                if (fadeOut >= 1f)
                {
                    cinematic.style.display = DisplayStyle.None;
                    Action callback = onExit;
                    onExit = null;
                    callback();
                }
                return;
            }

            cinematic.style.opacity = Smooth(Mathf.Clamp01((now - fadeStarted) / FadeSeconds));
            float cross = Smooth(Mathf.Clamp01((now - sceneStarted) / FadeSeconds));
            stills[front].style.opacity = cross;
            stills[1 - front].style.opacity = 1f - cross;
            float drift = Mathf.Sin((now - sceneStarted) * .28f) * .018f;
            stills[front].style.scale = new Scale(new Vector3(1.03f + drift, 1.03f + drift, 1f));
            cinemaContinueArrow.style.translate = new Translate(0f, Mathf.Sin(now * 4.2f) * 3f, 0f);
        }

        internal void CloseExpedition(Action onClosed)
        {
            if (Exiting)
            {
                return;
            }
            exitStarted = Time.unscaledTime;
            exitOpacity = cinematic.resolvedStyle.opacity;
            dialoguePanel.style.display = DisplayStyle.None;
            onExit = onClosed;
        }

        private void ResizeFrame(GeometryChangedEvent _)
        {
            float width = cinematic.resolvedStyle.width;
            float height = cinematic.resolvedStyle.height;
            if (float.IsNaN(width) || float.IsNaN(height) || width < 1f || height < 1f)
            {
                return;
            }
            const float aspect = 16f / 9f;
            bool wider = width / height > aspect;
            frame.style.width = wider ? height * aspect : width;
            frame.style.height = wider ? height : width / aspect;
        }

        private void UpdateNarration()
        {
            narration.text = Narration[line];
        }

        private VisualElement MakeElement(VisualElement parent, string classes, bool ignorePicking = false)
        {
            var element = new VisualElement();
            if (ignorePicking)
            {
                element.pickingMode = PickingMode.Ignore;
            }
            foreach (string name in classes.Split(' '))
            {
                if (!string.IsNullOrEmpty(name))
                {
                    element.AddToClassList(name);
                }
            }
            parent.Add(element);
            return element;
        }

        private Label MakeLabel(VisualElement parent, string text, string classes, bool title = false)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            foreach (string name in classes.Split(' '))
            {
                if (!string.IsNullOrEmpty(name))
                {
                    label.AddToClassList(name);
                }
            }
            if (title)
            {
                ApplyDisplayFont(label);
            }
            else
            {
                ApplyBodyFont(label);
            }
            parent.Add(label);
            return label;
        }

        private void ApplyDisplayFont(VisualElement el)
        {
            if (displayFontAsset)
            {
                el.style.unityFontDefinition = FontDefinition.FromSDFFont(displayFontAsset);
            }
            else if (displayFont)
            {
                el.style.unityFontDefinition = FontDefinition.FromFont(displayFont);
            }
        }

        private void ApplyBodyFont(VisualElement el)
        {
            if (bodyFontAsset)
            {
                el.style.unityFontDefinition = FontDefinition.FromSDFFont(bodyFontAsset);
            }
            else if (bodyFont)
            {
                el.style.unityFontDefinition = FontDefinition.FromFont(bodyFont);
            }
        }

        private static string RarityName(string value)
        {
            switch (value)
            {
                case "Common": return "Common";
                case "Uncommon": return "Uncommon";
                case "Rare": return "Rare";
                case "Epic": return "Epic";
                case "Legendary": return "Legendary";
                default: return value;
            }
        }

        private static Color RarityAccent(FishRarity rarity)
        {
            switch (rarity)
            {
                case FishRarity.Common: return new Color(.22f, .54f, .52f);
                case FishRarity.Uncommon: return new Color(.20f, .56f, .40f);
                case FishRarity.Rare: return new Color(.24f, .44f, .70f);
                case FishRarity.Epic: return new Color(.58f, .34f, .64f);
                default: return new Color(.80f, .54f, .18f);
            }
        }

        private static float Smooth(float t) => t * t * (3f - 2f * t);
    }
}
