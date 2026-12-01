using System;
using Sagara.MainMenu;
using UnityEngine;

/// <summary>
/// Manages crop growth stages with lively cozy-RPG visual feedback:
/// elastic sprout/stage pop-in, subtle organic breeze sway, watering leaf wiggle,
/// and unmistakably cheerful harvest-ready gentle bob.
/// Preserves 100% of existing growth timing, watering, and yield mechanics.
/// </summary>
[DisallowMultipleComponent]
public sealed class CropGrowth : MonoBehaviour
{
    [SerializeField] private AudioSource growthAudio;

    public CropDefinition Definition { get; private set; }
    public int StageIndex { get; private set; }
    public bool IsWatered { get; private set; }
    public bool IsMature => Definition != null && StageIndex == Definition.StageCount - 1;
    public float SecondsRemaining => Definition == null ? 0f
        : Mathf.Max(0f, Definition.SecondsPerStage - growthElapsed);
    public event Action Changed;

    private float growthElapsed;
    private GameObject stageVisual;
    private float baseScale = 1.6f;
    private float popProgress = 1f;
    private float wiggleEnergy;
    private float swayPhase;
    private float randomYaw;

    public void Initialize(CropDefinition definition)
    {
        if (definition == null || !definition.IsValid)
        {
            throw new ArgumentException("Crop needs at least two valid stage prefabs.", nameof(definition));
        }

        Definition = definition;
        StageIndex = 0;
        growthElapsed = 0f;
        IsWatered = false;
        swayPhase = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
        randomYaw = UnityEngine.Random.Range(-18f, 18f);
        ShowStage();
        Changed?.Invoke();
    }

    private void Update()
    {
        AdvanceGrowth(Time.deltaTime);
        AnimateStageVisual(Time.deltaTime);
    }

    public bool TryWater()
    {
        if (Definition == null || IsMature || IsWatered)
        {
            return false;
        }

        IsWatered = true;
        wiggleEnergy = 1f;
        Changed?.Invoke();
        return true;
    }

    public void PlayWaterReaction()
    {
        wiggleEnergy = 1f;
    }

    public void AdvanceGrowth(float elapsedSeconds)
    {
        if (!IsWatered || IsMature || elapsedSeconds <= 0f)
        {
            return;
        }

        growthElapsed += elapsedSeconds;
        if (growthElapsed < Definition.SecondsPerStage)
        {
            return;
        }

        StageIndex++;
        growthElapsed = 0f;
        IsWatered = false;
        ShowStage();

        float sfxVolume = SagaraGameSettings.SfxVolume;
        if (growthAudio != null && growthAudio.clip != null && sfxVolume > 0f)
        {
            growthAudio.PlayOneShot(growthAudio.clip, sfxVolume * 0.85f);
        }

        Changed?.Invoke();
    }

    private void ShowStage()
    {
        if (stageVisual != null)
        {
            stageVisual.SetActive(false);
            Destroy(stageVisual);
        }

        // Progressive cozy silhouette scaling so Seedling -> Young -> Mature are immediately readable from 3/4 view!
        float stageBoost = StageIndex == 0 ? 1.05f : (IsMature ? 1.32f : 1.18f);
        baseScale = Definition.VisualScale * stageBoost;

        stageVisual = Instantiate(Definition.GetStagePrefab(StageIndex), transform);
        stageVisual.transform.localPosition = IsMature ? new Vector3(0f, 0.04f, 0f) : Vector3.zero;
        stageVisual.transform.localRotation = Quaternion.Euler(0f, randomYaw, 0f);
        stageVisual.transform.localScale = Vector3.one * (baseScale * 0.1f);
        popProgress = 0f;
    }

    private void AnimateStageVisual(float dt)
    {
        if (stageVisual == null) return;

        // Elastic pop-in when planted or advancing a growth stage
        float scaleMult = 1f;
        if (popProgress < 1f)
        {
            popProgress = Mathf.Min(1f, popProgress + dt * 2.8f);
            float overshoot = 1f + Mathf.Sin(popProgress * Mathf.PI) * 0.18f * (1f - popProgress * 0.4f);
            scaleMult = Mathf.Lerp(0.12f, 1f, Mathf.SmoothStep(0f, 1f, popProgress)) * overshoot;
        }

        // Subtle leaf-wiggle squash/stretch when watered
        float sx = scaleMult;
        float sy = scaleMult;
        if (wiggleEnergy > 0.001f)
        {
            wiggleEnergy = Mathf.MoveTowards(wiggleEnergy, 0f, dt * 2.2f);
            float osc = Mathf.Sin(Time.time * 22f) * wiggleEnergy * 0.09f;
            sx *= 1f + osc;
            sy *= 1f - osc * 0.8f;
        }

        // Gentle organic wind sway + joyful subtle mature harvest-ready breath
        float t = Time.time;
        float swayAmp = StageIndex == 0 ? 1.8f : (IsMature ? 3.2f : 2.5f);
        float swayX = Mathf.Sin(t * 2.1f + swayPhase) * swayAmp;
        float swayZ = Mathf.Cos(t * 1.7f + swayPhase) * (swayAmp * 0.7f);
        if (wiggleEnergy > 0.01f)
        {
            swayZ += Mathf.Sin(t * 26f) * wiggleEnergy * 7.5f;
        }

        float yOffset = IsMature ? 0.045f + Mathf.Sin(t * 3.4f + swayPhase) * 0.018f : 0f;
        if (IsMature && popProgress >= 1f)
        {
            float ripePulse = 1f + Mathf.Sin(t * 3.4f + swayPhase) * 0.025f;
            sx *= ripePulse;
            sy *= ripePulse;
        }

        stageVisual.transform.localPosition = new Vector3(0f, yOffset, 0f);
        stageVisual.transform.localRotation = Quaternion.Euler(swayX, randomYaw, swayZ);
        stageVisual.transform.localScale = new Vector3(baseScale * sx, baseScale * sy, baseScale * sx);
    }
}
