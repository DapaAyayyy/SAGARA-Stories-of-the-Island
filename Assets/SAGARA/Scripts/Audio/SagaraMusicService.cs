using UnityEngine;
using UnityEngine.SceneManagement;
using Sagara.MainMenu;

namespace Sagara.Audio
{
    /// <summary>
    /// Persistent soundtrack service for SAGARA (DontDestroyOnLoad).
    /// Guarantees a single music AudioSource and single enabled AudioListener across all scenes,
    /// supports clean fade-out on scene departure and fresh start from 0.00s when entering gameplay
    /// (Start Adventure -> DermagaV2), smooth dialogue/pause ducking, and 100% live sync with
    /// SagaraGameSettings (Master Volume & Music Volume, true 0% silence).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SagaraMusicService : MonoBehaviour
    {
        private static SagaraMusicService instance;

        private AudioSource musicSource;
        private float currentBaseVolume = 0f;
        private float targetBaseVolume = 0.50f;
        private float currentDuck = 1f;
        private float targetDuck = 1f;
        private bool fadingOutToStop;
        private float fadeOutSpeed = 1.6f;

        public static SagaraMusicService Instance => instance;
        public static bool IsPlaying => instance != null && instance.musicSource != null && instance.musicSource.isPlaying;
        public static AudioClip ActiveClip => instance != null && instance.musicSource != null ? instance.musicSource.clip : null;
        public static float PlaybackTime => instance != null && instance.musicSource != null ? instance.musicSource.time : 0f;
        public static float EffectiveVolume => instance != null && instance.musicSource != null ? instance.musicSource.volume : 0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            instance = null;
        }

        private static SagaraMusicService EnsureInstance()
        {
            if (instance != null) return instance;

            var existing = FindFirstObjectByType<SagaraMusicService>();
            if (existing != null)
            {
                instance = existing;
                return instance;
            }

            var go = new GameObject("Sagara_MusicService");
            if (Application.isPlaying)
            {
                DontDestroyOnLoad(go);
            }
            instance = go.AddComponent<SagaraMusicService>();
            return instance;
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            if (Application.isPlaying)
            {
                DontDestroyOnLoad(gameObject);
            }

            SagaraGameSettings.EnsureInitialized();

            musicSource = gameObject.AddComponent<AudioSource>();
            musicSource.playOnAwake = false;
            musicSource.loop = true;
            musicSource.spatialBlend = 0f;
            musicSource.ignoreListenerPause = false;
            musicSource.priority = 0;
            musicSource.volume = 0f;

            SagaraGameSettings.OnSettingsChanged += ApplyVolumeImmediate;
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDestroy()
        {
            SagaraGameSettings.OnSettingsChanged -= ApplyVolumeImmediate;
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (instance == this) instance = null;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            targetDuck = 1f;
            EnsureSingleAudioListener();
            ApplyVolumeImmediate();
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

            if (fadingOutToStop)
            {
                currentBaseVolume = Mathf.MoveTowards(currentBaseVolume, 0f, dt * fadeOutSpeed);
                ApplyVolumeImmediate();
                if (currentBaseVolume <= 0.0005f)
                {
                    fadingOutToStop = false;
                    if (musicSource != null && musicSource.isPlaying)
                    {
                        musicSource.Stop();
                        musicSource.time = 0f;
                    }
                }
                return;
            }

            float baseSpeed = targetBaseVolume > currentBaseVolume ? 0.65f : 0.50f;
            currentBaseVolume = Mathf.MoveTowards(currentBaseVolume, targetBaseVolume, dt * baseSpeed);
            currentDuck = Mathf.MoveTowards(currentDuck, targetDuck, dt * 0.90f);
            ApplyVolumeImmediate();
        }

        /// <summary>
        /// Starts the soundtrack cleanly from 0.00s with a smooth fade-in (used when entering Main Menu
        /// or starting gameplay in DermagaV2 so the theme always opens cleanly from its intro!).
        /// </summary>
        public static void PlayFromStart(AudioClip clip, float sceneBaseVolume)
        {
            if (clip == null) return;
            var svc = EnsureInstance();
            svc.fadingOutToStop = false;
            svc.targetBaseVolume = Mathf.Clamp01(sceneBaseVolume);
            svc.targetDuck = 1f;
            svc.currentDuck = 1f;
            svc.currentBaseVolume = 0f;

            svc.musicSource.Stop();
            svc.musicSource.clip = clip;
            svc.musicSource.loop = true;
            svc.musicSource.time = 0f;
            svc.ApplyVolumeImmediate();
            svc.musicSource.Play();
        }

        /// <summary>Smoothly fades out and stops the active soundtrack (e.g., on Start Adventure -> loading screen).</summary>
        public static void FadeOutAndStop(float durationSeconds = 0.55f)
        {
            if (instance == null || instance.musicSource == null) return;
            instance.fadingOutToStop = true;
            instance.targetBaseVolume = 0f;
            float dur = Mathf.Max(0.10f, durationSeconds);
            instance.fadeOutSpeed = Mathf.Max(0.25f, instance.currentBaseVolume / dur);
        }

        /// <summary>Ensures playback continues if already playing the same clip (kept for within-scene callers).</summary>
        public static void EnsurePlaying(AudioClip clip, float sceneBaseVolume)
        {
            if (clip == null) return;
            var svc = EnsureInstance();
            if (!svc.fadingOutToStop && svc.musicSource.clip == clip && svc.musicSource.isPlaying)
            {
                svc.targetBaseVolume = Mathf.Clamp01(sceneBaseVolume);
                svc.targetDuck = 1f;
                svc.ApplyVolumeImmediate();
                return;
            }
            PlayFromStart(clip, sceneBaseVolume);
        }

        public static void SetDuckMultiplier(float multiplier)
        {
            if (instance == null) return;
            instance.targetDuck = Mathf.Clamp(multiplier, 0.15f, 1f);
        }

        public static void SetSceneBaseVolume(float sceneBaseVolume)
        {
            if (instance == null) return;
            instance.targetBaseVolume = Mathf.Clamp01(sceneBaseVolume);
        }

        private void ApplyVolumeImmediate()
        {
            AudioListener.volume = SagaraGameSettings.MasterVolume;
            if (musicSource != null)
            {
                musicSource.volume = currentBaseVolume * currentDuck * SagaraGameSettings.MusicVolume;
            }
        }

        private static void EnsureSingleAudioListener()
        {
            var listeners = FindObjectsByType<AudioListener>(FindObjectsSortMode.None);
            if (listeners == null || listeners.Length <= 1) return;

            bool keptPrimary = false;
            var mainCam = Camera.main;
            for (int i = 0; i < listeners.Length; i++)
            {
                var l = listeners[i];
                if (!l || !l.enabled) continue;
                if (mainCam != null && l.gameObject == mainCam.gameObject && !keptPrimary)
                {
                    keptPrimary = true;
                    continue;
                }
                if (!keptPrimary && mainCam == null)
                {
                    keptPrimary = true;
                    continue;
                }
                l.enabled = false;
            }
        }
    }
}
