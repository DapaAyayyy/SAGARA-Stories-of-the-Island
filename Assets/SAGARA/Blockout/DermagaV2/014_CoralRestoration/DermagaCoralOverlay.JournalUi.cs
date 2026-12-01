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
        // --- LIVING 3D OPEN FIELD BOOK ---

        internal void OpenJournal(DermagaIntroProgress progress, FishingConfiguration fishing,
            FishingVisualCatalog fishCatalog, DermagaCoralExpedition.CoralRecord[] corals, bool openCoralTab = false)
        {
            this.progress = progress;
            this.fishing = fishing;
            this.fishCatalog = fishCatalog;
            this.corals = corals;

            bool wantCoral = openCoralTab && progress.CoralJournalUnlocked;
            bookClosing = false;
            onJournalClosed = null;
            bookOpenAnim = 0f;

            journal.style.display = DisplayStyle.Flex;
            journal.style.opacity = 0f;
            DermagaUiAudio.PlayOpenBook();
            ShowCategory(wantCoral);
        }

        internal void CloseJournal(Action onFinished = null)
        {
            if (bookClosing)
            {
                return;
            }
            if (onFinished == null)
            {
                FinishJournalClose();
                return;
            }
            bookClosing = true;
            bookCloseAnim = 0f;
            onJournalClosed = onFinished;
            DermagaUiAudio.PlayClick();
        }

        private void FinishJournalClose()
        {
            bookClosing = false;
            preview.Clear();
            journal.style.display = DisplayStyle.None;
            Action cb = onJournalClosed;
            onJournalClosed = null;
            cb?.Invoke();
        }

        internal void UpdateJournal()
        {
            float dt = Time.unscaledDeltaTime;

            // Keyboard left/right card browsing!
            var kb = Keyboard.current;
            if (!bookClosing && bookOpenAnim >= 0.85f && kb != null && cardSelectActions.Count > 1)
            {
                if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame)
                {
                    int next = (currentIndex + 1) % cardSelectActions.Count;
                    DermagaUiAudio.PlayClick();
                    cardSelectActions[next]();
                }
                else if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame)
                {
                    int prev = (currentIndex - 1 + cardSelectActions.Count) % cardSelectActions.Count;
                    DermagaUiAudio.PlayClick();
                    cardSelectActions[prev]();
                }
            }

            // Locked Koleksi Karang tab shake
            if (coralTabShakeTimer > 0f)
            {
                coralTabShakeTimer = Mathf.Max(0f, coralTabShakeTimer - dt);
                float t = coralTabShakeTimer / 0.32f;
                float sx = Mathf.Sin(t * Mathf.PI * 5f) * 5.5f * t;
                coralTab.style.translate = new Translate(sx, 0f, 0f);
            }
            else
            {
                coralTab.style.translate = StyleKeyword.Null;
            }

            // 1. Clean Snappy Book Closing Spring
            if (bookClosing)
            {
                bookCloseAnim = Mathf.Min(1f, bookCloseAnim + dt / BookCloseDuration);
                float e = Smooth(bookCloseAnim);
                journal.style.opacity = 1f - e;
                float s = Mathf.Lerp(1f, 0.93f, e);
                bookSpread.style.scale = new Scale(new Vector3(s, s, 1f));
                bookSpread.style.translate = new Translate(0f, e * 14f, 0f);
                journalDeskBg.MarkDirtyRepaint();
                UpdateLockedToast(dt);
                if (bookCloseAnim >= 1f)
                {
                    FinishJournalClose();
                }
                return;
            }

            // 2. Clean Snappy Book Opening Spring
            if (bookOpenAnim < 1f)
            {
                bookOpenAnim = Mathf.Min(1f, bookOpenAnim + dt / BookOpenDuration);
                float e = Smooth(bookOpenAnim);
                journal.style.opacity = e;
                float s = Mathf.Lerp(0.93f, 1f, e);
                bookSpread.style.scale = new Scale(new Vector3(s, s, 1f));
                bookSpread.style.translate = new Translate(0f, (1f - e) * 14f, 0f);
            }
            else
            {
                journal.style.opacity = 1f;
                bookSpread.style.scale = new Scale(Vector3.one);
                bookSpread.style.translate = new Translate(0f, 0f, 0f);
            }

            // 3. Staggered Living Card Pop-In Animation!
            float sinceCards = Time.unscaledTime - cardsAppearTime;
            for (int i = 0; i < activeCards.Count; i++)
            {
                var card = activeCards[i];
                float delay = 0.02f + i * 0.04f;
                float t = Mathf.Clamp01((sinceCards - delay) / 0.20f);
                if (t < 1f)
                {
                    float e = Smooth(t);
                    float bounce = Mathf.Sin(t * Mathf.PI) * 0.045f;
                    card.style.opacity = e;
                    float sc = Mathf.Lerp(0.86f, 1f, e) + bounce;
                    card.style.scale = new Scale(new Vector3(sc, sc, 1f));
                }
                else if (card.style.opacity != StyleKeyword.Null)
                {
                    card.style.opacity = StyleKeyword.Null;
                    card.style.scale = StyleKeyword.Null;
                }
            }

            // 4. Smooth Detail Panel Pop on Specimen Switch
            if (detailPopAnim < 1f && activeDetailWrap != null)
            {
                detailPopAnim = Mathf.Min(1f, detailPopAnim + dt * 5.8f);
                float e = Smooth(detailPopAnim);
                activeDetailWrap.style.opacity = e;
                float ds = Mathf.Lerp(0.96f, 1f, e);
                activeDetailWrap.style.scale = new Scale(new Vector3(ds, ds, 1f));
            }

            preview.Update();
            activeAquariumBg?.MarkDirtyRepaint();
            journalDeskBg.MarkDirtyRepaint();
            UpdateLockedToast(dt);
        }

        internal void DisposePreview()
        {
            preview.Dispose();
        }

        private void RequestCategorySwitch(bool wantCoral)
        {
            if (bookClosing)
            {
                return;
            }
            // STRICT LOCKING: Koleksi Karang CANNOT be opened while locked!
            if (wantCoral && !progress.CoralJournalUnlocked)
            {
                DermagaUiAudio.PlayLocked();
                coralTabShakeTimer = 0.32f;
                ShowToast("Catatan Karang terbuka setelah ekspedisi restorasi bersama Pak Darma.");
                return;
            }
            if (wantCoral == currentIsCoral)
            {
                return;
            }
            DermagaUiAudio.PlayClick();
            ShowCategory(wantCoral);
        }

        private void ShowCategory(bool coral)
        {
            currentIsCoral = coral;
            bool coralUnlocked = progress.CoralJournalUnlocked;

            fishTab.EnableInClassList("sagara-tab-active", !coral);
            coralTab.EnableInClassList("sagara-tab-active", coral && coralUnlocked);
            coralTab.EnableInClassList("sagara-tab-locked", !coralUnlocked);
            if (coralTabIcon != null)
            {
                Texture2D tex = coralUnlocked ? icons.coral : (icons.locked ? icons.locked : icons.coral);
                if (tex)
                {
                    coralTabIcon.style.backgroundImage = new StyleBackground(tex);
                }
            }

            grid.Clear();
            detail.Clear();
            activeCards.Clear();
            cardSelectActions.Clear();
            activeAquariumBg = null;
            activeDetailWrap = null;
            selectedCard = null;
            currentIndex = 0;
            cardsAppearTime = Time.unscaledTime;

            int discovered = 0;
            if (coral)
            {
                for (int i = 0; i < corals.Length; i++)
                {
                    var item = corals[i];
                    bool found = progress.HasDiscoveredCoral(item.id);
                    GetCoralMeta(item.id, out string sci, out string habitat, out string fallbackDesc);
                    string desc = !string.IsNullOrEmpty(item.description) ? item.description : fallbackDesc;
                    FishRarity coralRarity = (FishRarity)Mathf.Clamp(i, 0, 4);
                    string rarityText = RarityName(coralRarity.ToString());
                    Color badgeCol = RarityAccent(coralRarity);
                    AddCard(i, item.displayName, sci, desc, habitat, rarityText,
                        item.portrait, badgeCol, item.accent, found, true, null, item.id);
                    discovered += found ? 1 : 0;
                }
                int total = Mathf.Max(1, corals.Length);
                journalCount.text = $"{discovered} / {corals.Length} karang tercatat";
                progressFill.style.width = Length.Percent(100f * discovered / total);
            }
            else
            {
                for (int i = 0; i < fishing.rarities.Length; i++)
                {
                    var rarity = fishing.rarities[i];
                    FishVisualEntry entry = fishCatalog.Find(rarity);
                    bool found = progress.HasDiscoveredFish(rarity.fishId);
                    GetFishMeta(rarity.fishId, entry.displayName, rarity.rarity,
                        out string indoName, out string sci, out string habitat, out string desc);
                    string rarityText = RarityName(rarity.rarity.ToString());
                    Color badgeCol = RarityAccent(rarity.rarity);
                    AddCard(i, indoName, sci, desc, habitat, rarityText,
                        entry.portrait, badgeCol, badgeCol, found, false, entry.prefab, null);
                    discovered += found ? 1 : 0;
                }
                int total = Mathf.Max(1, fishing.rarities.Length);
                journalCount.text = $"{discovered} / {fishing.rarities.Length} ikan tercatat";
                progressFill.style.width = Length.Percent(100f * discovered / total);
            }

            if (cardSelectActions.Count > 0)
            {
                cardSelectActions[0]();
            }
        }

        private void AddCard(int idx, string name, string scientificName, string description, string habitat, string badgeLabel,
            Texture2D portrait, Color accent, Color specimenTint, bool found, bool coral, GameObject fish, string coralId)
        {
            var card = new Button { text = "", focusable = false };
            card.AddToClassList("sagara-card");
            card.EnableInClassList("sagara-card-unseen", !found);
            AttachTactileFeedback(card);
            grid.Add(card);
            activeCards.Add(card);

            var cardTop = MakeElement(card, "sagara-card-top", ignorePicking: true);
            MakeLabel(cardTop, $"#{idx + 1:00}", "sagara-card-num", title: true);
            var pip = MakeElement(cardTop, "sagara-card-pip", ignorePicking: true);
            if (found)
            {
                pip.style.backgroundColor = accent;
            }
            else
            {
                pip.AddToClassList("sagara-card-pip-unseen");
            }

            // Species 3D portrait (vibrant when discovered, darkened silhouette when not yet discovered!)
            var thumb = MakeElement(card, "sagara-card-thumb", ignorePicking: true);
            if (portrait)
            {
                thumb.style.backgroundImage = new StyleBackground(portrait);
                thumb.style.unityBackgroundImageTintColor = found
                    ? Color.white
                    : new Color(0.14f, 0.21f, 0.24f, 0.90f);
            }
            else
            {
                Texture2D fb = coral ? icons.coral : icons.fish;
                if (fb)
                {
                    thumb.style.backgroundImage = new StyleBackground(fb);
                    thumb.style.unityBackgroundImageTintColor = found ? specimenTint : new Color(0.16f, 0.22f, 0.25f, 0.85f);
                }
            }

            MakeLabel(card, found ? name : "???", found ? "sagara-card-name" : "sagara-card-name sagara-card-name-dim", title: true);

            void Select()
            {
                currentIndex = idx;
                selectedCard?.RemoveFromClassList("sagara-card-selected");
                selectedCard = card;
                card.AddToClassList("sagara-card-selected");

                string hint = coral
                    ? "Temukan terumbu karang ini saat memancing di dermaga setelah restorasi."
                    : "Tangkap ikan ini di dermaga Sagara untuk mencatatnya.";

                RenderDetail(found ? name : "Belum Tercatat",
                    found ? description : hint,
                    habitat, found ? badgeLabel : "Terkunci",
                    accent, specimenTint, found, coral, fish, coralId);
            }

            cardSelectActions.Add(Select);
            card.clicked += () => { DermagaUiAudio.PlayClick(); Select(); };
        }

        private void RenderDetail(string name, string description, string habitat, string badgeLabel,
            Color accent, Color specimenTint, bool found, bool coral, GameObject fish, string coralId)
        {
            detail.Clear();
            preview.Clear();
            detailPopAnim = 0f;

            activeDetailWrap = MakeElement(detail, "sagara-detail-wrap");

            // 1. Spacious Living 3D Underwater Diorama Stage (NO tight corner brackets — clean open ocean room!)
            var plate = MakeElement(activeDetailWrap, "sagara-detail-viewport");
            var aquariumBg = MakeElement(plate, "sagara-aquarium-bg", ignorePicking: true);
            aquariumBg.generateVisualContent += DrawAquariumBackdrop;
            activeAquariumBg = aquariumBg;

            RenderTexture rendered = preview.Show(fish, coralId, specimenTint, discovered: found);
            if (rendered)
            {
                var image = new Image { image = rendered, scaleMode = ScaleMode.ScaleToFit };
                image.AddToClassList("sagara-live-specimen");
                plate.Add(image);
                image.RegisterCallback<PointerDownEvent>(evt =>
                {
                    if (evt.button == 0)
                    {
                        image.CapturePointer(evt.pointerId);
                    }
                });
                image.RegisterCallback<PointerMoveEvent>(evt =>
                {
                    if (image.HasPointerCapture(evt.pointerId))
                    {
                        preview.Rotate(evt.deltaPosition.x * .85f);
                    }
                });
                image.RegisterCallback<PointerUpEvent>(evt =>
                {
                    if (image.HasPointerCapture(evt.pointerId))
                    {
                        image.ReleasePointer(evt.pointerId);
                    }
                });

                var dragPill = MakeElement(plate, "sagara-drag-pill", ignorePicking: true);
                if (icons.rotate)
                {
                    var rotIcon = MakeElement(dragPill, "sagara-drag-icon", ignorePicking: true);
                    rotIcon.style.backgroundImage = new StyleBackground(icons.rotate);
                }
                MakeLabel(dragPill, "Seret 360°", "sagara-drag-text", true);
            }

            // 2. Concise, Clean Species Info (NO bloated text walls!)
            var tags = MakeElement(activeDetailWrap, "sagara-detail-tags");
            var badge = MakeLabel(tags, badgeLabel, "sagara-tag-pill", true);
            if (found)
            {
                badge.style.backgroundColor = new Color(accent.r, accent.g, accent.b, .16f);
                badge.style.borderTopColor = accent;
                badge.style.borderBottomColor = accent;
                badge.style.borderLeftColor = accent;
                badge.style.borderRightColor = accent;
                badge.style.color = new Color(accent.r * .62f, accent.g * .62f, accent.b * .62f, 1f);
            }
            MakeLabel(tags, habitat, "sagara-tag-pill sagara-tag-habitat", true);

            MakeLabel(activeDetailWrap, name, "sagara-detail-name", true);
            MakeLabel(activeDetailWrap, description, "sagara-record-copy");
        }


        private static void AttachTactileFeedback(Button btn)
        {
            btn.RegisterCallback<PointerEnterEvent>(_ => DermagaUiAudio.PlayHover());
            btn.RegisterCallback<PointerDownEvent>(_ => btn.AddToClassList("sagara-ui-pressed"));
            btn.RegisterCallback<PointerUpEvent>(_ => btn.RemoveFromClassList("sagara-ui-pressed"));
            btn.RegisterCallback<PointerLeaveEvent>(_ => btn.RemoveFromClassList("sagara-ui-pressed"));
        }

        private static void GetFishMeta(string fishId, string fallbackName, FishRarity rarity,
            out string indoName, out string sci, out string habitat, out string desc)
        {
            switch (fishId)
            {
                case "prototype_fish_common":
                    indoName = "Ikan Badut";
                    sci = "Amphiprion ocellaris";
                    habitat = "Dermaga Pesisir";
                    desc = "Ikan kecil berbelang cerah yang hidup bersimbiosis di antara anemon dan perairan jernih dekat dermaga Sagara.";
                    return;
                case "prototype_fish_uncommon":
                    indoName = "Kakap Merah";
                    sci = "Lutjanus malabaricus";
                    habitat = "Tepi Dermaga";
                    desc = "Berenang berkelompok dekat tiang kayu dermaga saat arus tenang. Menandakan sehatnya rantai makanan pesisir.";
                    return;
                case "prototype_fish_rare":
                    indoName = "Kerapu Karang";
                    sci = "Cephalopholis miniata";
                    habitat = "Celah Terumbu";
                    desc = "Penjaga celah karang yang tenang dan waspada, muncul kembali di perairan jernih ketika terumbu mulai pulih.";
                    return;
                case "prototype_fish_epic":
                    indoName = "Gramma Ungu";
                    sci = "Gramma loreto";
                    habitat = "Lereng Terumbu";
                    desc = "Dikenal lewat gradasi warna ungu-emasnya yang mencolok. Sering berenang menyusuri dinding karang teduh.";
                    return;
                case "prototype_fish_legendary":
                    indoName = "Ikan Lepu Ayam";
                    sci = "Pterois volitans";
                    habitat = "Terumbu Luar";
                    desc = "Meluncur anggun dengan sirip kipas panjang berpola belang. Kemunculannya menandakan ekosistem karang yang matang.";
                    return;
                default:
                    indoName = fallbackName;
                    sci = "Species marina";
                    habitat = "Dermaga Pesisir";
                    desc = $"Ikan pesisir kategori {RarityName(rarity.ToString()).ToLowerInvariant()} yang hidup di perairan jernih sekitar Sagara.";
                    return;
            }
        }

        private static void GetCoralMeta(string coralId, out string sci, out string habitat, out string desc)
        {
            switch (coralId)
            {
                case "branching_coral_observation":
                    sci = "Acropora cervicornis";
                    habitat = "Terumbu Sagara";
                    desc = "Terumbu bercabang berwarna koral kemerahan yang menjadi rumah berlindung bagi ikan-ikan karang kecil di perairan dangkal.";
                    return;
                case "plate_coral_observation":
                    sci = "Acropora hyacinthus";
                    habitat = "Terumbu Sagara";
                    desc = "Membentuk kanopi melebar untuk menangkap sinar matahari sekaligus menciptakan ruang teduh di bawahnya.";
                    return;
                case "massive_coral_observation":
                    sci = "Diploria labyrinthiformis";
                    habitat = "Laguna Sagara";
                    desc = "Struktur kubah padatnya tumbuh perlahan namun sangat tangguh meredam energi gelombang pesisir.";
                    return;
                case "seafan_coral_observation":
                    sci = "Gorgonia ventalina";
                    habitat = "Dinding Karang";
                    desc = "Jaring polip lenturnya bergoyang mengikuti arus laut lembut sembari menyaring plankton halus.";
                    return;
                case "anemone_coral_observation":
                    sci = "Heteractis magnifica";
                    habitat = "Terumbu Dangkal";
                    desc = "Tentakel lembutnya menjadi tempat tinggal aman bagi ikan badut dalam hubungan simbiosis alami.";
                    return;
                default:
                    sci = "Anthozoa sp.";
                    habitat = "Terumbu Sagara";
                    desc = "Bagian penting dari pemulihan ekosistem terumbu pesisir pulau Sagara.";
                    return;
            }
        }

    }
}
