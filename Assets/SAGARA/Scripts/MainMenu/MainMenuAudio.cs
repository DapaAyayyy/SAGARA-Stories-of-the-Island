using UnityEngine;
using Sagara.Audio;

namespace Sagara.MainMenu
{
    /// <summary>
    /// SAGARA Main Menu Studio Audio Director:
    /// - Routes the original 2:20 seamless SAGARA Main Theme ("Morning Tide", F Major) through the
    ///   persistent SagaraMusicService so music flows naturally from Main Menu -> Loading Screen -> DermagaV2
    ///   without restarting or creating duplicate AudioSources.
    /// - Layers a separate, restrained coastal morning breeze ambience track on the Main Menu that fades out
    ///   smoothly when entering Dermaga (where Dermaga's tropical wind & natural birds take over).
    /// - Drives the cohesive collection of F-Major acoustic UI SFX WAV assets with anti-overlap voice management
    ///   and live SagaraGameSettings volume synchronization.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MainMenuAudio : MonoBehaviour
    {
        [Header("Soundtrack & Environmental Ambience (Independent Channels)")]
        [SerializeField] private AudioClip bgmClip;
        [SerializeField] private AudioClip ambienceClip;
        [SerializeField] [Range(0f, 1f)] private float bgmMaxVolume = 0.52f;
        [SerializeField] [Range(0f, 1f)] private float ambienceMaxVolume = 0.14f;

        [Header("Cohesive F-Major Acoustic UI SFX Collection")]
        [SerializeField] private AudioClip[] hoverClips;
        [SerializeField] private AudioClip pressClip;
        [SerializeField] private AudioClip confirmClip;
        [SerializeField] private AudioClip backClip;
        [SerializeField] private AudioClip panelOpenClip;
        [SerializeField] private AudioClip panelCloseClip;
        [SerializeField] private AudioClip toggleOnClip;
        [SerializeField] private AudioClip toggleOffClip;
        [SerializeField] private AudioClip sliderTickClip;
        [SerializeField] private AudioClip disabledClip;
        [SerializeField] private AudioClip startAdventureClip;

        private AudioSource ambienceSource;
        private AudioSource hoverSource;
        private AudioSource sfxSource;

        // Lightweight event hook for recording audio-synced demos & verification (clipName, pitch, gain)
        public static event System.Action<string, float, float> OnUiSfxTriggered;

        private float ambienceFade = 0f;
        private float targetAmbienceFade = 1f;
        private float lastHoverTime = -1f;
        private float lastTickTime = -1f;
        private int hoverStepCursor;

        public AudioClip ActiveBgmClip => SagaraMusicService.ActiveClip ? SagaraMusicService.ActiveClip : bgmClip;
        public AudioClip ActiveAmbienceClip => ambienceSource ? ambienceSource.clip : ambienceClip;
        public bool IsBgmPlaying => SagaraMusicService.IsPlaying;
        public bool IsAmbiencePlaying => ambienceSource && ambienceSource.isPlaying;

        public void ConfigureClips(AudioClip bgm, AudioClip ambience)
        {
            bgmClip = bgm;
            ambienceClip = ambience;
        }

        public void ConfigureUiSfx(
            AudioClip[] hovers,
            AudioClip press,
            AudioClip confirm,
            AudioClip back,
            AudioClip panelOpen,
            AudioClip panelClose,
            AudioClip toggleOn,
            AudioClip toggleOff,
            AudioClip sliderTick,
            AudioClip disabled,
            AudioClip startAdventure)
        {
            hoverClips = hovers;
            pressClip = press;
            confirmClip = confirm;
            backClip = back;
            panelOpenClip = panelOpen;
            panelCloseClip = panelClose;
            toggleOnClip = toggleOn;
            toggleOffClip = toggleOff;
            sliderTickClip = sliderTick;
            disabledClip = disabled;
            startAdventureClip = startAdventure;
        }

        private void Awake()
        {
            SagaraGameSettings.EnsureInitialized();

            ambienceSource = CreateLoopSource("Ambience_Source", ambienceClip);
            hoverSource = CreateOneShotSource("UI_Hover_Source");
            sfxSource = CreateOneShotSource("UI_SFX_Source");

            SagaraGameSettings.OnSettingsChanged += ApplyVolumes;
            ApplyVolumes();
        }

        private void OnDestroy()
        {
            SagaraGameSettings.OnSettingsChanged -= ApplyVolumes;
        }

        private void Start()
        {
            // Play SAGARA Main Theme cleanly from the beginning via SagaraMusicService
            if (bgmClip)
            {
                SagaraMusicService.PlayFromStart(bgmClip, bgmMaxVolume);
            }
            if (ambienceSource && ambienceSource.clip && ambienceMaxVolume > 0.001f)
            {
                ambienceSource.Play();
            }
            targetAmbienceFade = 1f;
        }

        private void Update()
        {
            float speed = targetAmbienceFade > ambienceFade ? 0.85f : 1.65f;
            ambienceFade = Mathf.MoveTowards(ambienceFade, targetAmbienceFade, Time.unscaledDeltaTime * speed);
            ApplyVolumes();
        }

        /// <summary>
        /// Smoothly fades out both Main Menu ambience and soundtrack when starting gameplay so
        /// DermagaV2 begins the soundtrack fresh from 0.00s after the loading screen!
        /// </summary>
        public void SetFadeOut()
        {
            targetAmbienceFade = 0f;
            SagaraMusicService.FadeOutAndStop(0.55f);
        }

        public void PlayHover(int stepIndex = -1)
        {
            if (Time.unscaledTime - lastHoverTime < 0.065f) return;
            lastHoverTime = Time.unscaledTime;
            if (!hoverSource || hoverClips == null || hoverClips.Length == 0) return;

            int idx = stepIndex >= 0
                ? stepIndex % hoverClips.Length
                : (hoverStepCursor++) % hoverClips.Length;
            var clip = hoverClips[idx];
            if (!clip) return;

            float p = Random.Range(0.992f, 1.008f);
            float vol = 0.42f * SagaraGameSettings.SfxVolume;
            hoverSource.Stop();
            hoverSource.clip = clip;
            hoverSource.pitch = p;
            hoverSource.volume = vol;
            hoverSource.Play();
            OnUiSfxTriggered?.Invoke(clip.name, p, vol);
        }

        public void PlayPressDown()
        {
            PlayOneShotClip(pressClip, 0.56f, Random.Range(0.975f, 1.025f));
        }

        public void PlayClick()
        {
            PlayOneShotClip(confirmClip, 0.62f, Random.Range(0.988f, 1.012f));
        }

        public void PlayPanelOpen()
        {
            PlayOneShotClip(panelOpenClip ? panelOpenClip : confirmClip, 0.56f, 1.0f);
        }

        public void PlayPanelClose()
        {
            PlayOneShotClip(panelCloseClip ? panelCloseClip : backClip, 0.54f, 1.0f);
        }

        public void PlayClose()
        {
            PlayOneShotClip(backClip, 0.58f, 1.0f);
        }

        public void PlayToggle(bool isOn)
        {
            PlayOneShotClip(isOn ? toggleOnClip : toggleOffClip, 0.58f, 1.0f);
        }

        public void PlaySliderTick(float normalizedValue)
        {
            if (Time.unscaledTime - lastTickTime < 0.052f) return;
            lastTickTime = Time.unscaledTime;
            float p = Mathf.Lerp(0.86f, 1.22f, Mathf.Clamp01(normalizedValue));
            PlayOneShotClip(sliderTickClip, 0.36f, p);
        }

        public void PlayDisabled()
        {
            PlayOneShotClip(disabledClip, 0.46f, 1.0f);
        }

        public void PlayLaunchChime()
        {
            PlayOneShotClip(startAdventureClip, 0.78f, 1.0f);
        }

        private void PlayOneShotClip(AudioClip clip, float baseVolume, float pitch)
        {
            if (!sfxSource || !clip) return;
            float vol = baseVolume * SagaraGameSettings.SfxVolume;
            sfxSource.pitch = pitch;
            sfxSource.PlayOneShot(clip, vol);
            OnUiSfxTriggered?.Invoke(clip.name, pitch, vol);
        }

        private void ApplyVolumes()
        {
            AudioListener.volume = SagaraGameSettings.MasterVolume;
            if (ambienceSource) ambienceSource.volume = ambienceMaxVolume * SagaraGameSettings.SfxVolume * ambienceFade;
        }

        private AudioSource CreateLoopSource(string name, AudioClip clip)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.volume = 0f;
            return src;
        }

        private AudioSource CreateOneShotSource(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = false;
            src.spatialBlend = 0f;
            return src;
        }
    }
}
