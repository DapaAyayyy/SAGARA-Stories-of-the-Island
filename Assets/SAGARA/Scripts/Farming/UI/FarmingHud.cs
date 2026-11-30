using System;
using Sagara.MainMenu;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UIElements;

[DisallowMultipleComponent]
[RequireComponent(typeof(UIDocument))]
[DefaultExecutionOrder(100)]
public sealed class FarmingHud : MonoBehaviour
{
    private const string KeyPrefix = "[E] ";
    private const float PromptHeight = .82f;
    private const float PromptGap = 56f;
    private const float EdgePadding = 24f;
    private const float HarvestFeedbackDuration = .8f;

    [SerializeField] private PlayerFarmingInteraction player;
    [FormerlySerializedAs("harvestAudio")]
    [SerializeField] private AudioSource feedbackAudio;
    [SerializeField] private AudioClip plantSeedClip;

    private VisualElement hud;
    private VisualElement card;
    private VisualElement action;
    private VisualElement actionIcon;
    private Label cropName;
    private Label stock;
    private Label prompt;
    private Label hint;
    private Label feedback;
    private Label harvestResult;
    private IVisualElementScheduledItem refresh;
    private Camera viewCamera;
    private HomeOpening opening;
    private bool hasAction;
    private float harvestStartedAt = float.NegativeInfinity;

    private void OnEnable()
    {
        opening = FindFirstObjectByType<HomeOpening>();
        VisualElement root = GetComponent<UIDocument>().rootVisualElement;
        root.pickingMode = PickingMode.Ignore;
        root.AddToClassList("farming-document");
        hud = root.Q(className: "farming-action-hud");
        card = root.Q(className: "farming-card");
        action = root.Q("ActionPrompt");
        actionIcon = root.Q("ActionIcon");
        cropName = root.Q<Label>("CropName");
        stock = root.Q<Label>("Stock");
        prompt = root.Q<Label>("Prompt");
        hint = root.Q<Label>("Hint");
        feedback = root.Q<Label>("Feedback");
        harvestResult = root.Q<Label>("HarvestResult");
        action?.RegisterCallback<ClickEvent>(ReadLetter);
        if (player != null)
        {
            player.Planted += PlayPlantSound;
            player.Harvested += ShowHarvest;
        }
        refresh = root.schedule.Execute(Refresh).Every(150);
    }

    private void ShowHarvest(CropDefinition crop, int amount)
    {
        if (harvestResult != null)
        {
            harvestResult.text = $"+{amount} {crop.DisplayName}";
            harvestStartedAt = Time.unscaledTime;
        }

        if (feedbackAudio != null) PlayFeedbackSound(feedbackAudio.clip);
    }

    private void PlayPlantSound() => PlayFeedbackSound(plantSeedClip);

    private void PlayFeedbackSound(AudioClip clip)
    {
        float sfxVolume = SagaraGameSettings.SfxVolume;
        if (feedbackAudio != null && clip != null && sfxVolume > 0f)
            feedbackAudio.PlayOneShot(clip, sfxVolume);
    }

    private void Refresh()
    {
        if (player == null || hud == null || card == null || action == null || actionIcon == null
            || cropName == null || stock == null || prompt == null || hint == null || feedback == null)
        {
            return;
        }

        bool inOpening = opening && opening.OpeningActive;
        bool canReadLetter = inOpening && opening.CanReadLetter;
        bool hidden = SceneTransitionFade.IsTransitioning || (inOpening && opening.InSequence);
        hud.style.display = hidden ? DisplayStyle.None : DisplayStyle.Flex;

        bool farmingUnlocked = !inOpening && QuestLog.KebunTerbuka;
        FarmInventory inventory = player.Inventory;
        bool showInventory = farmingUnlocked && inventory != null && inventory.Crop != null;
        cropName.style.display = showInventory ? DisplayStyle.Flex : DisplayStyle.None;
        stock.style.display = showInventory ? DisplayStyle.Flex : DisplayStyle.None;
        if (showInventory)
        {
            cropName.text = inventory.Crop.DisplayName;
            stock.text = $"Benih {inventory.SeedCount}   ·   Panen {inventory.HarvestCount}";
        }

        string actionText = player.ActionPrompt;
        if (inOpening) actionText = canReadLetter ? "[E] Baca surat" : "WASD · Jalan    Scroll · Zoom";
        hasAction = actionText.StartsWith(KeyPrefix, StringComparison.Ordinal);
        action.pickingMode = canReadLetter ? PickingMode.Position : PickingMode.Ignore;
        action.style.display = hasAction ? DisplayStyle.Flex : DisplayStyle.None;
        if (!hasAction)
            action.style.visibility = Visibility.Hidden;
        prompt.text = hasAction ? actionText.Substring(KeyPrefix.Length) : string.Empty;
        actionIcon.EnableInClassList("farming-pickup-icon", hasAction
            && (canReadLetter || prompt.text.StartsWith("Ambil ", StringComparison.Ordinal)
                || prompt.text.StartsWith("Panen ", StringComparison.Ordinal)));
        hint.text = hasAction ? string.Empty : actionText;
        hint.style.display = hint.text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;

        string notice = opening ? opening.QuestNotice : string.Empty;
        feedback.text = notice.Length > 0 ? notice
            : farmingUnlocked ? player.LastMessage : string.Empty;
        feedback.style.display = feedback.text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        card.style.display = showInventory || hint.text.Length > 0 || feedback.text.Length > 0
            ? DisplayStyle.Flex : DisplayStyle.None;
    }

    private void ReadLetter(ClickEvent evt)
    {
        if (opening) opening.TryReadLetter();
    }

    private void LateUpdate()
    {
        float harvestProgress = Mathf.Clamp01((Time.unscaledTime - harvestStartedAt) / HarvestFeedbackDuration);
        bool transitioning = SceneTransitionFade.IsTransitioning;
        bool showHarvest = harvestResult != null && harvestProgress < 1f && !transitioning;
        if (harvestResult != null && !showHarvest)
            harvestResult.style.visibility = Visibility.Hidden;

        if ((!hasAction && !showHarvest) || player == null || hud == null || transitioning)
            return;

        if (viewCamera == null || !viewCamera.isActiveAndEnabled)
            viewCamera = Camera.main;

        Vector3 point = viewCamera != null
            ? viewCamera.WorldToViewportPoint(player.transform.position + Vector3.up * PromptHeight)
            : Vector3.zero;
        if (hasAction) PositionBesidePlayer(action, point, 8f);

        if (showHarvest)
        {
            PositionBesidePlayer(harvestResult, point, -45f - 30f * harvestProgress);
            harvestResult.style.opacity = 1f - Mathf.SmoothStep(0f, 1f,
                Mathf.InverseLerp(.35f, 1f, harvestProgress));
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
        float paddingX = Mathf.Min(EdgePadding, maxX * .5f);
        float paddingY = Mathf.Min(EdgePadding, maxY * .5f);
        bool useLeft = right > maxX - paddingX && playerX > width * .5f;
        float x = Mathf.Clamp(useLeft ? left : right, paddingX, maxX - paddingX);
        float y = Mathf.Clamp((1f - point.y) * height + verticalOffset - elementHeight * .5f,
            paddingY, maxY - paddingY);
        element.style.translate = new Translate(x, y);
        element.style.visibility = Visibility.Visible;
    }

    private void OnDisable()
    {
        if (player != null)
        {
            player.Planted -= PlayPlantSound;
            player.Harvested -= ShowHarvest;
        }
        action?.UnregisterCallback<ClickEvent>(ReadLetter);
        refresh?.Pause();
        hasAction = false;
        harvestStartedAt = float.NegativeInfinity;
        if (harvestResult != null) harvestResult.style.visibility = Visibility.Hidden;
    }
}
