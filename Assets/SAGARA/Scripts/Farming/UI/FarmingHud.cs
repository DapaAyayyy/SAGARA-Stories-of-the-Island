using System;
using Sagara.DermagaV2;
using Sagara.MainMenu;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

/// <summary>
/// Handcrafted SAGARA Farming & Contextual Onboarding HUD for RumahDanKebun:
/// - Eliminates permanent prototype instructions ("WASD · Jalan", "Dekati dan hadapkan karakter ke petak")
///   in favor of auto-dismissing contextual onboarding toasts and crisp in-world [E] prompts.
/// - Presents a compact, tactile warm bisque-clay Farming Companion Card (only when Panen Pertama is active)
///   with custom Painter2D seed-pouch, carrot-basket, and watering-can status indicators.
/// - Shares SAGARA's unified [E] interaction prompt language across Dermaga, MainVillage, and Kebun.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(UIDocument))]
[DefaultExecutionOrder(100)]
public sealed class FarmingHud : MonoBehaviour
{
    private const string KeyPrefix = "[E] ";
    private const float PromptHeight = 0.85f;
    private const float PromptGap = 58f;
    private const float EdgePadding = 24f;
    private const float HarvestFeedbackDuration = 0.95f;

    // Warm SAGARA Bisque-Clay & Coastal Garden Palette
    private static readonly Color ClayCreamBg   = new Color(0.980f, 0.949f, 0.894f, 0.96f);
    private static readonly Color ClayTrayBg    = new Color(0.929f, 0.882f, 0.808f, 0.96f);
    private static readonly Color ClayBorder    = new Color(0.682f, 0.506f, 0.349f, 0.92f);
    private static readonly Color EspressoInk   = new Color(0.263f, 0.169f, 0.114f, 1.00f);
    private static readonly Color WarmMutedInk  = new Color(0.490f, 0.365f, 0.270f, 0.95f);
    private static readonly Color CarrotOrange  = new Color(0.925f, 0.435f, 0.145f, 1.00f);
    private static readonly Color LeafEmerald   = new Color(0.245f, 0.620f, 0.335f, 1.00f);
    private static readonly Color WaterTeal     = new Color(0.185f, 0.595f, 0.720f, 1.00f);
    private static readonly Color SeedTan       = new Color(0.765f, 0.555f, 0.310f, 1.00f);

    [SerializeField] private PlayerFarmingInteraction player;
    [FormerlySerializedAs("harvestAudio")]
    [SerializeField] private AudioSource feedbackAudio;
    [SerializeField] private AudioClip plantSeedClip;

    private VisualElement hud;
    private VisualElement legacyCard;
    private VisualElement action;
    private VisualElement actionIcon;
    private Label prompt;
    private Label harvestResult;

    // Handcrafted SAGARA Bisque-Clay Farming Companion Card (bottom-left, only while farming unlocked)
    private VisualElement clayFarmCard;
    private VisualElement seedBadge;
    private VisualElement carrotBadge;
    private VisualElement canBadge;
    private Label seedCountLabel;
    private Label harvestCountLabel;
    private Label canStatusLabel;

    // Sleek auto-dismissing Top Contextual Toast (onboarding & brief action feedback)
    private VisualElement topToast;
    private Label topToastLabel;
    private VisualElement statusChip;
    private Label statusChipLabel;

    private UiSpring cardPopSpring = new UiSpring(1f, stiffness: 360f, damping: 24f);
    private UiSpring harvestPopSpring = new UiSpring(1f, stiffness: 420f, damping: 20f);
    private UiSpring seedPopSpring = new UiSpring(1f, stiffness: 420f, damping: 22f);

    private IVisualElementScheduledItem refresh;
    private Camera viewCamera;
    private HomeOpening opening;
    private PlayerWateringInteraction watering;
    private FontAsset displayFont;
    private FontAsset bodyFont;

    private bool hasAction;
    private bool hasWateringCanVisual;
    private bool hasMovedInOpening;
    private Vector3 openingStartPos;
    private bool openingStartRecorded;
    private bool showedWateringHint;
    private string lastPlayerMessage = string.Empty;
    private string toastText = string.Empty;
    private float toastUntil;
    private float toastAlpha;
    private float harvestStartedAt = float.NegativeInfinity;

    private void OnEnable()
    {
        opening = FindFirstObjectByType<HomeOpening>();
        if (player != null)
        {
            watering = player.GetComponent<PlayerWateringInteraction>();
        }

        LoadFonts();

        VisualElement root = GetComponent<UIDocument>().rootVisualElement;
        root.pickingMode = PickingMode.Ignore;
        root.AddToClassList("farming-document");
        hud = root.Q(className: "farming-action-hud");
        legacyCard = root.Q(className: "farming-card");
        action = root.Q("ActionPrompt");
        actionIcon = root.Q("ActionIcon");
        prompt = root.Q<Label>("Prompt");
        harvestResult = root.Q<Label>("HarvestResult");

        // Permanently retire the old dark translucent rectangle prototype card
        if (legacyCard != null)
        {
            legacyCard.style.display = DisplayStyle.None;
        }

        BuildSculptedFarmingUi();

        action?.RegisterCallback<ClickEvent>(OnActionPromptClicked);
        if (player != null)
        {
            player.Planted += OnPlanted;
            player.Harvested += OnHarvested;
        }
        refresh = root.schedule.Execute(Refresh).Every(120);
    }

    private void LoadFonts()
    {
#if UNITY_EDITOR
        displayFont = UnityEditor.AssetDatabase.LoadAssetAtPath<FontAsset>(
            "Assets/SAGARA/Blockout/DermagaV2/016_SteamPolish/Fonts/Fredoka_SDF.asset");
        bodyFont = UnityEditor.AssetDatabase.LoadAssetAtPath<FontAsset>(
            "Assets/SAGARA/Blockout/DermagaV2/016_SteamPolish/Fonts/Nunito_SDF.asset");
#endif
        if (!displayFont || !bodyFont)
        {
            foreach (FontAsset fa in Resources.FindObjectsOfTypeAll<FontAsset>())
            {
                if (!displayFont && fa.name.IndexOf("Fredoka", StringComparison.OrdinalIgnoreCase) >= 0)
                    displayFont = fa;
                if (!bodyFont && fa.name.IndexOf("Nunito", StringComparison.OrdinalIgnoreCase) >= 0)
                    bodyFont = fa;
            }
        }
    }

    private void BuildSculptedFarmingUi()
    {
        if (hud == null || clayFarmCard != null) return;

        // 1. Sleek Top Contextual Toast (replaces permanent WASD/Scroll bar & repetitive bottom hints)
        topToast = new VisualElement { name = "SagaraContextualToast", pickingMode = PickingMode.Ignore };
        topToast.style.position = Position.Absolute;
        topToast.style.top = 24;
        topToast.style.alignSelf = Align.Center;
        topToast.style.paddingLeft = 22;
        topToast.style.paddingRight = 22;
        topToast.style.paddingTop = 10;
        topToast.style.paddingBottom = 10;
        topToast.style.display = DisplayStyle.None;
        topToast.style.opacity = 0f;
        topToast.generateVisualContent += DrawToastBackdrop;

        topToastLabel = new Label { pickingMode = PickingMode.Ignore };
        topToastLabel.style.fontSize = 15.5f;
        topToastLabel.style.color = new Color(1f, 0.975f, 0.905f, 1f);
        topToastLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
        if (displayFont) topToastLabel.style.unityFontDefinition = FontDefinition.FromSDFFont(displayFont);
        topToast.Add(topToastLabel);
        hud.Add(topToast);

        // 2. Small floating non-action status chip (e.g. "Tumbuh · 12 dtk" ONLY when facing a watered crop)
        statusChip = new VisualElement { name = "FarmTileStatusChip", pickingMode = PickingMode.Ignore };
        statusChip.style.position = Position.Absolute;
        statusChip.style.left = 0;
        statusChip.style.top = 0;
        statusChip.style.paddingLeft = 14;
        statusChip.style.paddingRight = 14;
        statusChip.style.paddingTop = 6;
        statusChip.style.paddingBottom = 6;
        statusChip.style.visibility = Visibility.Hidden;
        statusChip.generateVisualContent += DrawStatusChipBackdrop;

        statusChipLabel = new Label { pickingMode = PickingMode.Ignore };
        statusChipLabel.style.fontSize = 14f;
        statusChipLabel.style.color = new Color(0.95f, 0.99f, 0.92f, 1f);
        if (displayFont) statusChipLabel.style.unityFontDefinition = FontDefinition.FromSDFFont(displayFont);
        statusChip.Add(statusChipLabel);
        hud.Add(statusChip);

        // 3. Handcrafted Warm Bisque-Clay Farming Companion Card (bottom-left, compact, zero text walls!)
        clayFarmCard = new VisualElement { name = "SagaraFarmingCompanionCard", pickingMode = PickingMode.Ignore };
        clayFarmCard.style.position = Position.Absolute;
        clayFarmCard.style.left = 26;
        clayFarmCard.style.bottom = 26;
        clayFarmCard.style.flexDirection = FlexDirection.Row;
        clayFarmCard.style.alignItems = Align.Center;
        clayFarmCard.style.paddingLeft = 16;
        clayFarmCard.style.paddingRight = 16;
        clayFarmCard.style.paddingTop = 10;
        clayFarmCard.style.paddingBottom = 10;
        clayFarmCard.style.display = DisplayStyle.None;
        clayFarmCard.generateVisualContent += DrawClayCompanionCard;

        // Seed Counter Cluster
        var seedCluster = MakeCounterCluster(out seedBadge, out seedCountLabel, "Benih", DrawSeedPouchIcon);
        clayFarmCard.Add(seedCluster);
        clayFarmCard.Add(MakeSoftDivider());

        // Harvest Counter Cluster
        var harvestCluster = MakeCounterCluster(out carrotBadge, out harvestCountLabel, "Wortel", DrawCarrotIcon);
        clayFarmCard.Add(harvestCluster);
        clayFarmCard.Add(MakeSoftDivider());

        // Watering Can Status Cluster
        var canCluster = new VisualElement { pickingMode = PickingMode.Ignore };
        canCluster.style.flexDirection = FlexDirection.Row;
        canCluster.style.alignItems = Align.Center;
        canCluster.style.paddingLeft = 4;
        canCluster.style.paddingRight = 2;

        canBadge = new VisualElement { pickingMode = PickingMode.Ignore };
        canBadge.style.width = 34;
        canBadge.style.height = 34;
        canBadge.style.marginRight = 8;
        canBadge.generateVisualContent += DrawWateringCanIcon;
        canCluster.Add(canBadge);

        var canTextCol = new VisualElement { pickingMode = PickingMode.Ignore };
        canStatusLabel = new Label("Di Sumur") { pickingMode = PickingMode.Ignore };
        canStatusLabel.style.fontSize = 13.5f;
        canStatusLabel.style.color = WarmMutedInk;
        if (displayFont) canStatusLabel.style.unityFontDefinition = FontDefinition.FromSDFFont(displayFont);
        var canSub = new Label("Gembor") { pickingMode = PickingMode.Ignore };
        canSub.style.fontSize = 10.5f;
        canSub.style.color = WarmMutedInk;
        if (bodyFont) canSub.style.unityFontDefinition = FontDefinition.FromSDFFont(bodyFont);
        canTextCol.Add(canStatusLabel);
        canTextCol.Add(canSub);
        canCluster.Add(canTextCol);
        clayFarmCard.Add(canCluster);

        hud.Add(clayFarmCard);

        // Upgrade harvest result floating badge styling
        if (harvestResult != null)
        {
            harvestResult.style.backgroundColor = new Color(0.97f, 0.93f, 0.84f, 0.96f);
            harvestResult.style.color = new Color(0.76f, 0.31f, 0.08f, 1f);
            harvestResult.style.borderTopWidth = 2f;
            harvestResult.style.borderBottomWidth = 3f;
            harvestResult.style.borderLeftWidth = 2f;
            harvestResult.style.borderRightWidth = 2f;
            Color rim = new Color(0.85f, 0.56f, 0.25f, 0.90f);
            harvestResult.style.borderTopColor = rim;
            harvestResult.style.borderBottomColor = rim;
            harvestResult.style.borderLeftColor = rim;
            harvestResult.style.borderRightColor = rim;
            harvestResult.style.fontSize = 21f;
            harvestResult.style.paddingLeft = 14;
            harvestResult.style.paddingRight = 14;
            harvestResult.style.paddingTop = 5;
            harvestResult.style.paddingBottom = 5;
            if (displayFont) harvestResult.style.unityFontDefinition = FontDefinition.FromSDFFont(displayFont);
        }
    }

    private VisualElement MakeCounterCluster(out VisualElement iconEl, out Label countLbl, string subTitle, Action<MeshGenerationContext> drawIcon)
    {
        var cluster = new VisualElement { pickingMode = PickingMode.Ignore };
        cluster.style.flexDirection = FlexDirection.Row;
        cluster.style.alignItems = Align.Center;
        cluster.style.paddingLeft = 2;
        cluster.style.paddingRight = 4;

        iconEl = new VisualElement { pickingMode = PickingMode.Ignore };
        iconEl.style.width = 34;
        iconEl.style.height = 34;
        iconEl.style.marginRight = 8;
        iconEl.generateVisualContent += drawIcon;
        cluster.Add(iconEl);

        var col = new VisualElement { pickingMode = PickingMode.Ignore };
        countLbl = new Label("0") { pickingMode = PickingMode.Ignore };
        countLbl.style.fontSize = 18.5f;
        countLbl.style.color = EspressoInk;
        countLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
        if (displayFont) countLbl.style.unityFontDefinition = FontDefinition.FromSDFFont(displayFont);

        var sub = new Label(subTitle) { pickingMode = PickingMode.Ignore };
        sub.style.fontSize = 11f;
        sub.style.color = WarmMutedInk;
        sub.style.marginTop = -2;
        if (bodyFont) sub.style.unityFontDefinition = FontDefinition.FromSDFFont(bodyFont);

        col.Add(countLbl);
        col.Add(sub);
        cluster.Add(col);
        return cluster;
    }

    private static VisualElement MakeSoftDivider()
    {
        var d = new VisualElement { pickingMode = PickingMode.Ignore };
        d.style.width = 1.5f;
        d.style.height = 30;
        d.style.marginLeft = 12;
        d.style.marginRight = 12;
        d.style.backgroundColor = new Color(0.68f, 0.54f, 0.40f, 0.35f);
        return d;
    }

    private void OnPlanted()
    {
        PlayFeedbackSound(plantSeedClip);
        seedPopSpring.Impulse(4.5f);
    }

    private void OnHarvested(CropDefinition crop, int amount)
    {
        if (harvestResult != null)
        {
            harvestResult.text = $"+{amount} {crop.DisplayName}";
            harvestStartedAt = Time.unscaledTime;
        }
        harvestPopSpring.Impulse(5.5f);
        cardPopSpring.Impulse(1.2f);
        if (feedbackAudio != null) PlayFeedbackSound(feedbackAudio.clip);
        DermagaUiAudio.PlayClingSparkle(1.04f);
    }

    private void PlayFeedbackSound(AudioClip clip)
    {
        float sfxVolume = SagaraGameSettings.SfxVolume;
        if (feedbackAudio != null && clip != null && sfxVolume > 0f)
            feedbackAudio.PlayOneShot(clip, sfxVolume * 0.85f);
    }

    public void ShowContextualToast(string message, float duration = 3.2f)
    {
        if (string.IsNullOrEmpty(message)) return;
        toastText = message;
        toastUntil = Time.unscaledTime + duration;
        if (topToastLabel != null) topToastLabel.text = message;
    }

    private void Refresh()
    {
        if (player == null || hud == null || action == null || actionIcon == null || prompt == null)
        {
            return;
        }

        bool inOpening = opening && opening.OpeningActive;
        bool canReadLetter = inOpening && opening.CanReadLetter;
        bool hidden = SceneTransitionFade.IsTransitioning
            || Sagara.SceneTransitions.SagaraSceneTransition.IsTransitioning
            || (inOpening && opening.InSequence)
            || Sagara.UI.SagaraQuestCinematicDirector.IsAnyPlaying;
        hud.style.display = hidden ? DisplayStyle.None : DisplayStyle.Flex;
        if (hidden) return;

        // Contextual first-time movement onboarding (auto-dismisses as soon as player moves!)
        if (inOpening && !opening.InSequence && !hasMovedInOpening)
        {
            if (!openingStartRecorded)
            {
                openingStartRecorded = true;
                openingStartPos = player.transform.position;
                ShowContextualToast("Gunakan WASD untuk berjalan · Dekati surat di depan rumah", 5.5f);
            }
            else if ((player.transform.position - openingStartPos).sqrMagnitude > 0.45f || canReadLetter)
            {
                hasMovedInOpening = true;
                toastUntil = Mathf.Min(toastUntil, Time.unscaledTime + 0.15f);
            }
        }

        bool farmingUnlocked = !inOpening && QuestLog.KebunTerbuka;
        FarmInventory inventory = player.Inventory;
        bool showFarmCard = farmingUnlocked && inventory != null && inventory.Crop != null;

        if (clayFarmCard != null)
        {
            clayFarmCard.style.display = showFarmCard ? DisplayStyle.Flex : DisplayStyle.None;
        }

        if (showFarmCard)
        {
            QuestData farmQuest = QuestLog.Cari("KebunUntukDesa");
            int targetHarvest = farmQuest != null ? farmQuest.Target : 20;
            int currentHarvest = farmQuest != null ? farmQuest.Progres : inventory.HarvestCount;

            seedCountLabel.text = inventory.SeedCount.ToString();
            harvestCountLabel.text = $"{currentHarvest}/{targetHarvest}";

            bool hasCan = watering != null && watering.HasWateringCan;
            if (hasCan != hasWateringCanVisual)
            {
                hasWateringCanVisual = hasCan;
                canBadge?.MarkDirtyRepaint();
            }
            if (canStatusLabel != null)
            {
                canStatusLabel.text = hasCan ? "Siap" : "Di Sumur";
                canStatusLabel.style.color = hasCan ? WaterTeal : WarmMutedInk;
            }

            if (!hasCan && !showedWateringHint && farmQuest != null && farmQuest.Status == QuestStatus.Aktif)
            {
                showedWateringHint = true;
                ShowContextualToast("Ambil gembor di dekat sumur untuk menyiram wortel", 4.5f);
            }
        }

        // Brief event notices (quest unlocked / watering can collected — never permanent walls of text)
        string openingNotice = opening ? opening.QuestNotice : string.Empty;
        if (!string.IsNullOrEmpty(openingNotice) && openingNotice != toastText)
        {
            ShowContextualToast(openingNotice, 3.8f);
        }

        string msg = farmingUnlocked ? player.LastMessage : string.Empty;
        if (!string.IsNullOrEmpty(msg) && msg != lastPlayerMessage)
        {
            lastPlayerMessage = msg;
            // Only toast genuinely informative milestones/warnings (skip routine per-tile plant/harvest spam)
            if (msg.Contains("Gembor diambil") || msg.Contains("habis") || msg.Contains("sumur") || msg.Contains("terhenti"))
            {
                ShowContextualToast(msg, 3.0f);
            }
        }

        // Contextual floating [E] action prompt beside Sagara
        string actionText = inOpening
            ? (canReadLetter ? "[E] Baca surat" : string.Empty)
            : player.ActionPrompt;

        hasAction = actionText.StartsWith(KeyPrefix, StringComparison.Ordinal);
        action.pickingMode = hasAction ? PickingMode.Position : PickingMode.Ignore;
        action.style.display = hasAction ? DisplayStyle.Flex : DisplayStyle.None;
        if (!hasAction)
        {
            action.style.visibility = Visibility.Hidden;
        }
        prompt.text = hasAction ? actionText.Substring(KeyPrefix.Length) : string.Empty;
        actionIcon.EnableInClassList("farming-pickup-icon", hasAction
            && (canReadLetter || prompt.text.StartsWith("Ambil ", StringComparison.Ordinal)
                || prompt.text.StartsWith("Panen ", StringComparison.Ordinal)));

        // Subtle growth timer chip ONLY when facing a watered growing tile
        bool showTileStatus = !hasAction && !string.IsNullOrEmpty(actionText) && farmingUnlocked;
        if (statusChip != null && statusChipLabel != null)
        {
            statusChipLabel.text = showTileStatus ? actionText : string.Empty;
            if (!showTileStatus) statusChip.style.visibility = Visibility.Hidden;
        }
    }

    private void OnActionPromptClicked(ClickEvent evt)
    {
        if (opening && opening.CanReadLetter)
        {
            opening.TryReadLetter();
            return;
        }
        if (player != null && hasAction)
        {
            player.TryInteractTarget();
        }
    }

    private void LateUpdate()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

        // Animate companion card springs
        if (clayFarmCard != null && clayFarmCard.style.display == DisplayStyle.Flex)
        {
            float cs = cardPopSpring.Step(dt);
            float ss = seedPopSpring.Step(dt);
            float hs = harvestPopSpring.Step(dt);
            clayFarmCard.style.scale = new Scale(new Vector3(cs, cs, 1f));
            if (seedBadge != null) seedBadge.style.scale = new Scale(new Vector3(ss, ss, 1f));
            if (carrotBadge != null) carrotBadge.style.scale = new Scale(new Vector3(hs, hs, 1f));
        }

        // Smooth top contextual toast fade
        bool wantToast = !string.IsNullOrEmpty(toastText) && Time.unscaledTime < toastUntil;
        toastAlpha = Mathf.MoveTowards(toastAlpha, wantToast ? 1f : 0f, dt * (wantToast ? 4.5f : 2.8f));
        if (topToast != null)
        {
            topToast.style.display = toastAlpha > 0.01f ? DisplayStyle.Flex : DisplayStyle.None;
            topToast.style.opacity = toastAlpha;
            topToast.style.translate = new Translate(0f, (1f - toastAlpha) * -8f, 0f);
        }

        float harvestProgress = Mathf.Clamp01((Time.unscaledTime - harvestStartedAt) / HarvestFeedbackDuration);
        bool transitioning = SceneTransitionFade.IsTransitioning || Sagara.SceneTransitions.SagaraSceneTransition.IsTransitioning;
        bool showHarvest = harvestResult != null && harvestProgress < 1f && !transitioning;
        bool showTileStatus = statusChipLabel != null && !string.IsNullOrEmpty(statusChipLabel.text) && !transitioning;
        if (harvestResult != null && !showHarvest)
            harvestResult.style.visibility = Visibility.Hidden;

        if ((!hasAction && !showHarvest && !showTileStatus) || player == null || hud == null || transitioning)
            return;

        if (viewCamera == null || !viewCamera.isActiveAndEnabled)
            viewCamera = Camera.main;

        Vector3 point = viewCamera != null
            ? viewCamera.WorldToViewportPoint(player.transform.position + Vector3.up * PromptHeight)
            : Vector3.zero;
        if (hasAction) PositionBesidePlayer(action, point, 8f);
        if (showTileStatus && statusChip != null) PositionBesidePlayer(statusChip, point, 8f);

        if (showHarvest)
        {
            float easeOut = 1f - Mathf.Pow(1f - harvestProgress, 3f);
            PositionBesidePlayer(harvestResult, point, -42f - 36f * easeOut);
            float popScale = harvestProgress < 0.2f ? Mathf.Lerp(0.75f, 1.12f, harvestProgress / 0.2f) : Mathf.Lerp(1.12f, 1f, (harvestProgress - 0.2f) / 0.8f);
            harvestResult.style.scale = new Scale(new Vector3(popScale, popScale, 1f));
            harvestResult.style.opacity = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1f, harvestProgress));
        }
    }

    private void PositionBesidePlayer(VisualElement element, Vector3 point, float verticalOffset)
    {
        float width = hud.layout.width;
        float height = hud.layout.height;
        float elementWidth = element.layout.width;
        float elementHeight = element.layout.height;

        if (!new Rect(0, 0, 1, 1).Contains(point) || point.z <= 0
            || !(width > 0 && height > 0 && elementWidth > 0 && elementHeight > 0))
        {
            element.style.visibility = Visibility.Hidden;
            return;
        }

        float playerX = point.x * width;
        float right = playerX + PromptGap;
        float left = playerX - PromptGap - elementWidth;
        float maxX = Mathf.Max(0, width - elementWidth);
        float maxY = Mathf.Max(0, height - elementHeight);
        float paddingX = Mathf.Min(EdgePadding, maxX * 0.5f);
        float paddingY = Mathf.Min(EdgePadding, maxY * 0.5f);
        bool useLeft = right > maxX - paddingX && playerX > width * 0.5f;
        float x = Mathf.Clamp(useLeft ? left : right, paddingX, maxX - paddingX);
        float y = Mathf.Clamp((1f - point.y) * height + verticalOffset - elementHeight * 0.5f,
            paddingY, maxY - paddingY);
        element.style.translate = new Translate(x, y);
        element.style.visibility = Visibility.Visible;
    }

    // =====================================================================
    // BESPOKE PAINTER2D SAGARA BISQUE-CLAY CRAFT & GARDEN ICONS
    // =====================================================================

    private static void DrawClayCompanionCard(MeshGenerationContext ctx)
    {
        float w = ctx.visualElement.resolvedStyle.width;
        float h = ctx.visualElement.resolvedStyle.height;
        if (float.IsNaN(w) || float.IsNaN(h) || w < 20f || h < 20f) return;
        var p = ctx.painter2D;

        // Grounded soft shadow
        p.fillColor = new Color(0.10f, 0.06f, 0.03f, 0.30f);
        RoundedRect(p, new Rect(2f, 5f, w - 2f, h - 1f), 17f);
        p.Fill();

        // Warm clay underside lip (subtle tactile 3D thickness matching MainMenu/Settings clay buttons)
        p.fillColor = new Color(0.76f, 0.63f, 0.49f, 0.96f);
        RoundedRect(p, new Rect(0f, 3f, w, h - 2f), 16f);
        p.Fill();

        // Main sunlit bisque-cream top face
        p.fillColor = ClayCreamBg;
        RoundedRect(p, new Rect(0f, 0f, w, h - 3f), 15f);
        p.Fill();

        // Subtle warm terracotta outer rim
        p.strokeColor = ClayBorder;
        p.lineWidth = 1.6f;
        RoundedRect(p, new Rect(0.8f, 0.8f, w - 1.6f, h - 4.6f), 14.5f);
        p.Stroke();

        // Delicate ivory top specular hairline
        p.strokeColor = new Color(1f, 1f, 1f, 0.65f);
        p.lineWidth = 1.2f;
        p.BeginPath();
        p.MoveTo(new Vector2(18f, 2.2f));
        p.LineTo(new Vector2(w - 18f, 2.2f));
        p.Stroke();
    }

    private static void DrawToastBackdrop(MeshGenerationContext ctx)
    {
        float w = ctx.visualElement.resolvedStyle.width;
        float h = ctx.visualElement.resolvedStyle.height;
        if (float.IsNaN(w) || float.IsNaN(h) || w < 20f || h < 12f) return;
        var p = ctx.painter2D;
        float rad = h * 0.5f;

        p.fillColor = new Color(0.05f, 0.03f, 0.02f, 0.35f);
        RoundedRect(p, new Rect(1f, 3f, w - 1f, h), rad);
        p.Fill();

        p.fillColor = new Color(0.165f, 0.125f, 0.095f, 0.90f);
        RoundedRect(p, new Rect(0f, 0f, w, h), rad);
        p.Fill();

        p.strokeColor = new Color(0.95f, 0.79f, 0.47f, 0.55f);
        p.lineWidth = 1.25f;
        RoundedRect(p, new Rect(0.6f, 0.6f, w - 1.2f, h - 1.2f), rad);
        p.Stroke();
    }

    private static void DrawStatusChipBackdrop(MeshGenerationContext ctx)
    {
        float w = ctx.visualElement.resolvedStyle.width;
        float h = ctx.visualElement.resolvedStyle.height;
        if (float.IsNaN(w) || float.IsNaN(h) || w < 16f || h < 10f) return;
        var p = ctx.painter2D;
        float rad = h * 0.5f;

        p.fillColor = new Color(0.11f, 0.22f, 0.18f, 0.88f);
        RoundedRect(p, new Rect(0f, 0f, w, h), rad);
        p.Fill();

        p.strokeColor = new Color(0.56f, 0.88f, 0.64f, 0.65f);
        p.lineWidth = 1.2f;
        RoundedRect(p, new Rect(0.6f, 0.6f, w - 1.2f, h - 1.2f), rad);
        p.Stroke();
    }

    private static void DrawSeedPouchIcon(MeshGenerationContext ctx)
    {
        var p = ctx.painter2D;
        // Soft circular tray behind icon
        p.fillColor = ClayTrayBg;
        p.BeginPath(); p.Arc(new Vector2(17f, 17f), 16f, 0f, 360f); p.ClosePath(); p.Fill();

        // Warm burlap pouch body
        p.fillColor = SeedTan;
        p.BeginPath();
        p.MoveTo(new Vector2(11f, 13f));
        p.LineTo(new Vector2(23f, 13f));
        p.BezierCurveTo(new Vector2(26f, 18f), new Vector2(25f, 26f), new Vector2(17f, 26.5f));
        p.BezierCurveTo(new Vector2(9f, 26f), new Vector2(8f, 18f), new Vector2(11f, 13f));
        p.ClosePath();
        p.Fill();

        // Pouch tie ribbon
        p.strokeColor = new Color(0.54f, 0.31f, 0.16f, 1f);
        p.lineWidth = 2.0f;
        p.BeginPath(); p.MoveTo(new Vector2(11.5f, 13f)); p.LineTo(new Vector2(22.5f, 13f)); p.Stroke();

        // Little green sprout peeking out top
        p.fillColor = LeafEmerald;
        p.BeginPath(); p.Arc(new Vector2(14.5f, 9.5f), 3.1f, 0f, 360f); p.ClosePath(); p.Fill();
        p.BeginPath(); p.Arc(new Vector2(19.5f, 9.5f), 3.1f, 0f, 360f); p.ClosePath(); p.Fill();
    }

    private static void DrawCarrotIcon(MeshGenerationContext ctx)
    {
        var p = ctx.painter2D;
        p.fillColor = ClayTrayBg;
        p.BeginPath(); p.Arc(new Vector2(17f, 17f), 16f, 0f, 360f); p.ClosePath(); p.Fill();

        // Leafy green carrot top (tilted charmingly at 35 deg)
        p.fillColor = LeafEmerald;
        p.BeginPath();
        p.MoveTo(new Vector2(20f, 13f));
        p.LineTo(new Vector2(22f, 6.5f));
        p.LineTo(new Vector2(25.5f, 9f));
        p.LineTo(new Vector2(28f, 11.5f));
        p.LineTo(new Vector2(22.5f, 14.5f));
        p.ClosePath();
        p.Fill();

        // Plump orange carrot root
        p.fillColor = CarrotOrange;
        p.BeginPath();
        p.MoveTo(new Vector2(16f, 12.5f));
        p.BezierCurveTo(new Vector2(21.5f, 11.5f), new Vector2(24f, 15.5f), new Vector2(21f, 19.5f));
        p.LineTo(new Vector2(11f, 26.5f));
        p.BezierCurveTo(new Vector2(9.2f, 27.5f), new Vector2(8f, 26f), new Vector2(9f, 24.2f));
        p.LineTo(new Vector2(16f, 12.5f));
        p.ClosePath();
        p.Fill();

        // Subtle warm cream highlight stripe on carrot
        p.strokeColor = new Color(1f, 0.85f, 0.62f, 0.65f);
        p.lineWidth = 1.4f;
        p.BeginPath();
        p.MoveTo(new Vector2(16.5f, 15.5f));
        p.LineTo(new Vector2(19.2f, 17.5f));
        p.Stroke();
    }

    private void DrawWateringCanIcon(MeshGenerationContext ctx)
    {
        var p = ctx.painter2D;
        Color bodyCol = hasWateringCanVisual ? WaterTeal : new Color(0.64f, 0.60f, 0.55f, 0.85f);
        p.fillColor = hasWateringCanVisual ? new Color(0.84f, 0.94f, 0.96f, 1f) : ClayTrayBg;
        p.BeginPath(); p.Arc(new Vector2(17f, 17f), 16f, 0f, 360f); p.ClosePath(); p.Fill();

        // Can body
        p.fillColor = bodyCol;
        RoundedRect(p, new Rect(12f, 14.5f, 12f, 10.5f), 2.5f);
        p.Fill();

        // Spout on left
        p.strokeColor = bodyCol;
        p.lineWidth = 2.4f;
        p.BeginPath(); p.MoveTo(new Vector2(12.5f, 21f)); p.LineTo(new Vector2(7.5f, 15f)); p.Stroke();

        // Top handle arc
        p.lineWidth = 2.0f;
        p.BeginPath(); p.Arc(new Vector2(18f, 14.5f), 4.5f, 180f, 360f); p.Stroke();

        // Small check dot when carried
        if (hasWateringCanVisual)
        {
            p.fillColor = LeafEmerald;
            p.BeginPath(); p.Arc(new Vector2(26.5f, 8.5f), 4.2f, 0f, 360f); p.ClosePath(); p.Fill();
        }
    }

    private static void RoundedRect(Painter2D p, Rect r, float rad)
    {
        float rd = Mathf.Min(rad, r.width * 0.5f, r.height * 0.5f);
        p.BeginPath();
        p.MoveTo(new Vector2(r.x + rd, r.y));
        p.LineTo(new Vector2(r.xMax - rd, r.y));
        p.Arc(new Vector2(r.xMax - rd, r.y + rd), rd, -90f, 0f);
        p.LineTo(new Vector2(r.xMax, r.yMax - rd));
        p.Arc(new Vector2(r.xMax - rd, r.yMax - rd), rd, 0f, 90f);
        p.LineTo(new Vector2(r.x + rd, r.yMax));
        p.Arc(new Vector2(r.x + rd, r.yMax - rd), rd, 90f, 180f);
        p.LineTo(new Vector2(r.x, r.y + rd));
        p.Arc(new Vector2(r.x + rd, r.y + rd), rd, 180f, 270f);
        p.ClosePath();
    }

    private void OnDisable()
    {
        if (player != null)
        {
            player.Planted -= OnPlanted;
            player.Harvested -= OnHarvested;
        }
        action?.UnregisterCallback<ClickEvent>(OnActionPromptClicked);
        refresh?.Pause();
        hasAction = false;
        harvestStartedAt = float.NegativeInfinity;
        if (harvestResult != null) harvestResult.style.visibility = Visibility.Hidden;
    }
}
