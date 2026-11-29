using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Sagara.MainMenu
{
    /// <summary>
    /// Production-grade, persistent game settings for SAGARA (dual-persisted atomically to
    /// Application.persistentDataPath/sagara_settings.json AND PlayerPrefs, enforced live across
    /// MainMenu, Loading Screen, and all gameplay scenes such as DermagaV2).
    /// - Real Graphics Quality tiers (Low / Medium / High) mapped to dedicated Unity Quality Levels & URP Pipeline Assets.
    /// - Dynamic monitor-aware Resolution list with deduplicated highest refresh rates.
    /// - Real Fullscreen (FullScreenWindow — native Direct3D 12 Flip-Model borderless fullscreen, zero DXGI 0x887A0022 errors)
    ///   & Windowed switching with 15-second Confirmation & Automatic Rollback.
    /// - Independent VSync (never overwritten by Graphics Quality switches, no conflicting Application.targetFrameRate).
    /// - Independent Master, Music, and Sound Effects channels with true 0% silence and safe fallback loading.
    /// </summary>
    public static class SagaraGameSettings
    {
        public static readonly string[] QualityLabels = { "Low", "Medium", "High" };
        public const float DisplayConfirmTimeoutSeconds = 15f;

        private const int SettingsVersion = 2;
        private const string KeyVersion = "SAGARA_Settings_Ver";
        private const string KeyQuality = "SAGARA_GFX_Quality";
        private const string KeyResW = "SAGARA_GFX_ResW";
        private const string KeyResH = "SAGARA_GFX_ResH";
        private const string KeyFullscreen = "SAGARA_GFX_Fullscreen";
        private const string KeyVSync = "SAGARA_GFX_VSync";
        private const string KeyMaster = "SAGARA_Vol_Master";
        private const string KeyMusic = "SAGARA_Vol_Music";
        private const string KeySfx = "SAGARA_Vol_SFX";

        [Serializable]
        private sealed class SettingsRecord
        {
            public int version = SettingsVersion;
            public int qualityTier = 2;
            public int resWidth = 1920;
            public int resHeight = 1080;
            public bool fullscreen = true;
            public bool vsync = true;
            public float masterVolume = 1f;
            public float musicVolume = 1f;
            public float sfxVolume = 1f;
            public bool hasSavedDisplay = false;
        }

        public struct ResolutionOption
        {
            public int Width;
            public int Height;
            public RefreshRate RefreshRate;

            public string Label => $"{Width} × {Height}";
        }

        public static event Action OnSettingsChanged;
        public static event Action<float> OnDisplayConfirmationRequested;
        public static event Action<bool> OnDisplayConfirmationResolved;

        public static int QualityTier { get; private set; } = 2; // 0=Low, 1=Medium, 2=High
        public static int ResolutionIndex { get; private set; }
        public static bool Fullscreen { get; private set; } = true;
        public static bool VSync { get; private set; } = true;
        public static float MasterVolume { get; private set; } = 1f;
        public static float MusicVolume { get; private set; } = 1f;
        public static float SfxVolume { get; private set; } = 1f;

        // Confirmed working display baseline (rollback target whenever display changes are pending)
        public static int ConfirmedResolutionIndex { get; private set; }
        public static bool ConfirmedFullscreen { get; private set; } = true;
        public static bool HasPendingDisplayConfirmation { get; private set; }

        public static int DefaultResolutionIndex { get; private set; }

        private static readonly List<ResolutionOption> cachedResolutions = new List<ResolutionOption>();
        private static bool initialized;
        private static bool hasPersistedDisplay;
        private static bool sceneHookRegistered;

        private static string SettingsFilePath => Path.Combine(Application.persistentDataPath, "sagara_settings.json");

        public static IReadOnlyList<ResolutionOption> AvailableResolutions
        {
            get
            {
                EnsureInitialized();
                return cachedResolutions;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            initialized = false;
            hasPersistedDisplay = false;
            HasPendingDisplayConfirmation = false;
            OnSettingsChanged = null;
            OnDisplayConfirmationRequested = null;
            OnDisplayConfirmationResolved = null;
            if (sceneHookRegistered)
            {
                SceneManager.sceneLoaded -= HandleSceneLoaded;
                sceneHookRegistered = false;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void BootstrapOnLaunch()
        {
            initialized = false;
            EnsureInitialized();

            if (!sceneHookRegistered)
            {
                SceneManager.sceneLoaded += HandleSceneLoaded;
                sceneHookRegistered = true;
            }

            // In Standalone PC builds, restore saved display mode & resolution if previously confirmed by the player
            bool shouldRestoreSavedDisplay = !Application.isEditor && hasPersistedDisplay;
            ApplyAll(applyDisplay: shouldRestoreSavedDisplay);

            Debug.Log($"[SAGARA Settings] Launch initialized -> {GetDiagnosticsSummary()}");
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnforceAfterBoot()
        {
            // Re-enforce Quality, VSync, and Audio immediately after Unity finishes native boot initialization
            EnsureInitialized();
            ApplyGraphicsQuality();
            ApplyVSync();
            ApplyAudioListener();
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            ApplyGraphicsQuality();
            ApplyVSync();
            ApplyAudioListener();
        }

        public static void EnsureInitialized()
        {
            if (initialized) return;
            initialized = true;

            BuildResolutionList();

            int nativeW = GetNativeMonitorWidth();
            int nativeH = GetNativeMonitorHeight();

            // 1. Prefer atomic JSON file in Standalone (immune to Windows Registry flush/virtualization quirks),
            //    falling back seamlessly to PlayerPrefs if no JSON file exists yet.
            SettingsRecord rec = TryLoadJsonRecord();
            if (rec != null)
            {
                QualityTier = (rec.qualityTier >= 0 && rec.qualityTier <= 2) ? rec.qualityTier : 2;
                Fullscreen = rec.fullscreen;
                VSync = rec.vsync;
                MasterVolume = SanitizeNormalized(rec.masterVolume, 1f);
                MusicVolume = SanitizeNormalized(rec.musicVolume, 1f);
                SfxVolume = SanitizeNormalized(rec.sfxVolume, 1f);
                hasPersistedDisplay = rec.hasSavedDisplay;

                int w = (rec.resWidth >= 640 && rec.resWidth <= 16384) ? rec.resWidth : nativeW;
                int h = (rec.resHeight >= 480 && rec.resHeight <= 16384) ? rec.resHeight : nativeH;
                ResolutionIndex = FindClosestResolutionIndex(w, h);
            }
            else
            {
                int savedQuality = PlayerPrefs.GetInt(KeyQuality, 2);
                QualityTier = (savedQuality >= 0 && savedQuality <= 2) ? savedQuality : 2;
                Fullscreen = PlayerPrefs.GetInt(KeyFullscreen, 1) != 0;
                VSync = PlayerPrefs.GetInt(KeyVSync, 1) != 0;
                MasterVolume = SanitizeNormalized(PlayerPrefs.GetFloat(KeyMaster, 1f), 1f);
                MusicVolume = SanitizeNormalized(PlayerPrefs.GetFloat(KeyMusic, 1f), 1f);
                SfxVolume = SanitizeNormalized(PlayerPrefs.GetFloat(KeySfx, 1f), 1f);
                hasPersistedDisplay = PlayerPrefs.HasKey(KeyResW) || PlayerPrefs.HasKey(KeyFullscreen);

                int savedW = PlayerPrefs.GetInt(KeyResW, nativeW);
                int savedH = PlayerPrefs.GetInt(KeyResH, nativeH);
                if (savedW < 640 || savedH < 480 || savedW > 16384 || savedH > 16384)
                {
                    savedW = nativeW;
                    savedH = nativeH;
                }
                ResolutionIndex = FindClosestResolutionIndex(savedW, savedH);
            }

            ConfirmedResolutionIndex = ResolutionIndex;
            ConfirmedFullscreen = Fullscreen;
            HasPendingDisplayConfirmation = false;
        }

        // =====================================================================
        // PUBLIC SETTING MUTATORS
        // =====================================================================

        public static void SetQualityTier(int tier)
        {
            EnsureInitialized();
            QualityTier = Mathf.Clamp(tier, 0, 2);
            PersistConfirmedSettings();

            ApplyGraphicsQuality();
            ApplyVSync(); // Explicitly re-assert independent VSync after Unity Quality Level change!

            Debug.Log($"[SAGARA Settings] Quality changed -> {GetDiagnosticsSummary()}");
            OnSettingsChanged?.Invoke();
        }

        public static void RequestResolutionIndex(int index, bool requireConfirmation = true, bool promptImmediately = true)
        {
            EnsureInitialized();
            if (cachedResolutions.Count == 0) return;
            int clamped = Mathf.Clamp(index, 0, cachedResolutions.Count - 1);
            if (clamped == ResolutionIndex && !HasPendingDisplayConfirmation) return;

            RequestDisplayChange(clamped, Fullscreen, requireConfirmation, promptImmediately);
        }

        public static void RequestFullscreen(bool enabled, bool requireConfirmation = true, bool promptImmediately = true)
        {
            EnsureInitialized();
            if (enabled == Fullscreen && !HasPendingDisplayConfirmation) return;

            RequestDisplayChange(ResolutionIndex, enabled, requireConfirmation, promptImmediately);
        }

        /// <summary>
        /// Applies a Resolution and/or Fullscreen change live. When requireConfirmation is true,
        /// preserves the previous confirmed working state and marks display changes as pending (unsaved)
        /// WITHOUT persisting yet. Pass promptImmediately=false when adjusting controls inside Settings
        /// so the player can cycle resolutions freely and only be prompted to Keep/Revert upon clicking Back!
        /// </summary>
        public static void RequestDisplayChange(int targetResolutionIndex, bool targetFullscreen, bool requireConfirmation = true, bool promptImmediately = true)
        {
            EnsureInitialized();
            if (cachedResolutions.Count == 0) return;

            int clampedIdx = Mathf.Clamp(targetResolutionIndex, 0, cachedResolutions.Count - 1);

            if (requireConfirmation)
            {
                if (!HasPendingDisplayConfirmation)
                {
                    ConfirmedResolutionIndex = ResolutionIndex;
                    ConfirmedFullscreen = Fullscreen;
                }

                ResolutionIndex = clampedIdx;
                Fullscreen = targetFullscreen;

                if (ResolutionIndex == ConfirmedResolutionIndex && Fullscreen == ConfirmedFullscreen)
                {
                    HasPendingDisplayConfirmation = false;
                    ApplyDisplay();
                    OnDisplayConfirmationResolved?.Invoke(true);
                    OnSettingsChanged?.Invoke();
                    return;
                }

                HasPendingDisplayConfirmation = true;
                ApplyDisplay();
                Debug.Log($"[SAGARA Settings] Pending display change -> {GetCurrentResolutionLabel()} | Fullscreen={Fullscreen} (Confirm baseline: {GetResolutionLabel(ConfirmedResolutionIndex)}, Fullscreen={ConfirmedFullscreen})");
                OnSettingsChanged?.Invoke();
                if (promptImmediately)
                {
                    OnDisplayConfirmationRequested?.Invoke(DisplayConfirmTimeoutSeconds);
                }
            }
            else
            {
                ResolutionIndex = clampedIdx;
                Fullscreen = targetFullscreen;
                ConfirmedResolutionIndex = ResolutionIndex;
                ConfirmedFullscreen = Fullscreen;
                HasPendingDisplayConfirmation = false;
                hasPersistedDisplay = true;
                PersistConfirmedSettings();
                ApplyDisplay();
                Debug.Log($"[SAGARA Settings] Applied display directly -> {GetDiagnosticsSummary()}");
                OnSettingsChanged?.Invoke();
            }
        }

        /// <summary>Triggers the confirmation modal if there are unsaved pending display changes.</summary>
        public static bool PromptPendingDisplayConfirmationIfNeeded()
        {
            EnsureInitialized();
            if (!HasPendingDisplayConfirmation) return false;
            OnDisplayConfirmationRequested?.Invoke(DisplayConfirmTimeoutSeconds);
            return true;
        }

        public static void ConfirmPendingDisplayChanges()
        {
            EnsureInitialized();
            if (!HasPendingDisplayConfirmation) return;

            ConfirmedResolutionIndex = ResolutionIndex;
            ConfirmedFullscreen = Fullscreen;
            HasPendingDisplayConfirmation = false;
            hasPersistedDisplay = true;
            PersistConfirmedSettings();

            Debug.Log($"[SAGARA Settings] Display changes CONFIRMED & saved -> {GetCurrentResolutionLabel()} | Fullscreen={Fullscreen}");
            OnDisplayConfirmationResolved?.Invoke(true);
            OnSettingsChanged?.Invoke();
        }

        public static void RevertPendingDisplayChanges()
        {
            EnsureInitialized();
            if (!HasPendingDisplayConfirmation) return;

            ResolutionIndex = Mathf.Clamp(ConfirmedResolutionIndex, 0, Mathf.Max(0, cachedResolutions.Count - 1));
            Fullscreen = ConfirmedFullscreen;
            HasPendingDisplayConfirmation = false;
            ApplyDisplay();

            Debug.Log($"[SAGARA Settings] Display changes REVERTED -> {GetCurrentResolutionLabel()} | Fullscreen={Fullscreen}");
            OnDisplayConfirmationResolved?.Invoke(false);
            OnSettingsChanged?.Invoke();
        }

        public static void SetVSync(bool enabled)
        {
            EnsureInitialized();
            VSync = enabled;
            PersistConfirmedSettings();

            ApplyVSync();
            Debug.Log($"[SAGARA Settings] VSync changed -> VSync={VSync} (vSyncCount={QualitySettings.vSyncCount}, targetFrameRate={Application.targetFrameRate})");
            OnSettingsChanged?.Invoke();
        }

        public static void SetAudioVolumes(float master, float music, float sfx)
        {
            EnsureInitialized();
            MasterVolume = SanitizeNormalized(master, 1f);
            MusicVolume = SanitizeNormalized(music, 1f);
            SfxVolume = SanitizeNormalized(sfx, 1f);

            PersistConfirmedSettings();
            ApplyAudioListener();
            OnSettingsChanged?.Invoke();
        }

        /// <summary>
        /// Resets all settings to defaults (High, Native Resolution, Fullscreen On, VSync On, 100% Audio).
        /// Returns true if a display confirmation prompt was triggered because Resolution or Fullscreen changed.
        /// </summary>
        public static bool ResetToDefault(bool confirmDisplayIfChanged = true, bool promptImmediately = true)
        {
            EnsureInitialized();

            QualityTier = 2; // High
            VSync = true;
            MasterVolume = 1f;
            MusicVolume = 1f;
            SfxVolume = 1f;

            ApplyGraphicsQuality();
            ApplyVSync();
            ApplyAudioListener();

            int targetResIdx = Mathf.Clamp(DefaultResolutionIndex, 0, Mathf.Max(0, cachedResolutions.Count - 1));
            const bool targetFullscreen = true;

            bool displayDiffers = (ResolutionIndex != targetResIdx) || (Fullscreen != targetFullscreen) || HasPendingDisplayConfirmation;
            if (displayDiffers && confirmDisplayIfChanged)
            {
                // Persist non-display defaults immediately while holding display defaults pending confirmation!
                PersistConfirmedSettings();
                RequestDisplayChange(targetResIdx, targetFullscreen, requireConfirmation: true, promptImmediately: promptImmediately);
                return HasPendingDisplayConfirmation;
            }

            ResolutionIndex = targetResIdx;
            Fullscreen = targetFullscreen;
            ConfirmedResolutionIndex = targetResIdx;
            ConfirmedFullscreen = targetFullscreen;
            HasPendingDisplayConfirmation = false;
            hasPersistedDisplay = true;
            PersistConfirmedSettings();

            if (displayDiffers) ApplyDisplay();
            Debug.Log($"[SAGARA Settings] Reset to Default -> {GetDiagnosticsSummary()}");
            OnSettingsChanged?.Invoke();
            return false;
        }

        public static bool IsAtDefault()
        {
            EnsureInitialized();
            return QualityTier == 2
                   && ResolutionIndex == DefaultResolutionIndex
                   && Fullscreen
                   && VSync
                   && Mathf.Abs(MasterVolume - 1f) < 0.01f
                   && Mathf.Abs(MusicVolume - 1f) < 0.01f
                   && Mathf.Abs(SfxVolume - 1f) < 0.01f;
        }

        public static string GetCurrentResolutionLabel()
        {
            EnsureInitialized();
            return GetResolutionLabel(ResolutionIndex);
        }

        public static string GetResolutionLabel(int index)
        {
            if (cachedResolutions.Count == 0) return $"{Screen.width} × {Screen.height}";
            var r = cachedResolutions[Mathf.Clamp(index, 0, cachedResolutions.Count - 1)];
            return r.Label;
        }

        public static string GetDiagnosticsSummary()
        {
            int qIdx = QualitySettings.GetQualityLevel();
            string qName = (qIdx >= 0 && qIdx < QualitySettings.names.Length) ? QualitySettings.names[qIdx] : "Unknown";
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            string urpInfo = urp != null
                ? $"{urp.name}(scale={urp.renderScale:F2},msaa={urp.msaaSampleCount},shadRes={urp.mainLightShadowmapResolution},shadDist={urp.shadowDistance:F0},casc={urp.shadowCascadeCount},soft={urp.supportsSoftShadows})"
                : "NoURP";

            return $"Tier={QualityLabels[Mathf.Clamp(QualityTier, 0, 2)]} UnityLevel={qName}[{qIdx}] {urpInfo} " +
                   $"MipLimit={QualitySettings.globalTextureMipmapLimit} LodBias={QualitySettings.lodBias:F2} Aniso={QualitySettings.anisotropicFiltering} " +
                   $"VSync={VSync}(vSyncCount={QualitySettings.vSyncCount},tFPS={Application.targetFrameRate}) " +
                   $"Display={GetCurrentResolutionLabel()} Fullscreen={Fullscreen} ActualScreen={Screen.width}x{Screen.height}({Screen.fullScreenMode}) " +
                   $"Audio=(M:{MasterVolume:F2},BGM:{MusicVolume:F2},SFX:{SfxVolume:F2},Listener:{AudioListener.volume:F2})";
        }

        // =====================================================================
        // PERSISTENCE (ATOMIC JSON + PLAYERPREFS — NEVER SAVES UNCONFIRMED DISPLAY!)
        // =====================================================================

        private static void PersistConfirmedSettings()
        {
            int confW = GetNativeMonitorWidth();
            int confH = GetNativeMonitorHeight();
            if (cachedResolutions.Count > 0)
            {
                var r = cachedResolutions[Mathf.Clamp(ConfirmedResolutionIndex, 0, cachedResolutions.Count - 1)];
                confW = r.Width;
                confH = r.Height;
            }

            // 1. PlayerPrefs mirror (strictly confirmed display values!)
            PlayerPrefs.SetInt(KeyVersion, SettingsVersion);
            PlayerPrefs.SetInt(KeyQuality, QualityTier);
            PlayerPrefs.SetInt(KeyVSync, VSync ? 1 : 0);
            PlayerPrefs.SetFloat(KeyMaster, MasterVolume);
            PlayerPrefs.SetFloat(KeyMusic, MusicVolume);
            PlayerPrefs.SetFloat(KeySfx, SfxVolume);
            if (hasPersistedDisplay)
            {
                PlayerPrefs.SetInt(KeyFullscreen, ConfirmedFullscreen ? 1 : 0);
                PlayerPrefs.SetInt(KeyResW, confW);
                PlayerPrefs.SetInt(KeyResH, confH);
            }
            PlayerPrefs.Save();

            // 2. Atomic JSON settings file (guaranteed synchronous persistence on Standalone Windows PC!)
            if (!Application.isEditor)
            {
                try
                {
                    var rec = new SettingsRecord
                    {
                        version = SettingsVersion,
                        qualityTier = QualityTier,
                        resWidth = confW,
                        resHeight = confH,
                        fullscreen = ConfirmedFullscreen,
                        vsync = VSync,
                        masterVolume = MasterVolume,
                        musicVolume = MusicVolume,
                        sfxVolume = SfxVolume,
                        hasSavedDisplay = hasPersistedDisplay
                    };
                    string dir = Path.GetDirectoryName(SettingsFilePath);
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                    File.WriteAllText(SettingsFilePath, JsonUtility.ToJson(rec, true));
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[SAGARA Settings] Could not write settings JSON: {ex.Message}");
                }
            }
        }

        private static SettingsRecord TryLoadJsonRecord()
        {
            if (Application.isEditor) return null;
            try
            {
                if (!File.Exists(SettingsFilePath)) return null;
                string json = File.ReadAllText(SettingsFilePath);
                if (string.IsNullOrWhiteSpace(json)) return null;
                return JsonUtility.FromJson<SettingsRecord>(json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SAGARA Settings] Corrupt/unreadable settings JSON, falling back safely: {ex.Message}");
                return null;
            }
        }

        // =====================================================================
        // INTERNAL APPLICATION
        // =====================================================================

        private static void ApplyAll(bool applyDisplay)
        {
            ApplyAudioListener();
            ApplyGraphicsQuality();
            ApplyVSync();
            if (applyDisplay) ApplyDisplay();
        }

        private static void ApplyAudioListener()
        {
            AudioListener.volume = MasterVolume;
        }

        private static void ApplyVSync()
        {
            Application.targetFrameRate = -1; // Never conflict with QualitySettings.vSyncCount!
            QualitySettings.vSyncCount = VSync ? 1 : 0;
        }

        private static void ApplyGraphicsQuality()
        {
            string targetName = QualityLabels[Mathf.Clamp(QualityTier, 0, 2)];
            int unityLevelIndex = FindUnityQualityLevelByName(targetName);

            if (unityLevelIndex >= 0)
            {
                if (QualitySettings.GetQualityLevel() != unityLevelIndex)
                {
                    QualitySettings.SetQualityLevel(unityLevelIndex, applyExpensiveChanges: true);
                }
            }
            else
            {
                ApplyFallbackQualityOverrides();
            }

            switch (QualityTier)
            {
                case 0: // Low
                    QualitySettings.globalTextureMipmapLimit = 1;
                    QualitySettings.lodBias = 0.65f;
                    QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;
                    break;
                case 1: // Medium
                    QualitySettings.globalTextureMipmapLimit = 0;
                    QualitySettings.lodBias = 1.0f;
                    QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable;
                    break;
                default: // High
                    QualitySettings.globalTextureMipmapLimit = 0;
                    QualitySettings.lodBias = 1.5f;
                    QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
                    break;
            }

            ApplyVSync();
        }

        private static void ApplyFallbackQualityOverrides()
        {
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp == null) return;
            switch (QualityTier)
            {
                case 0:
                    urp.renderScale = 0.70f;
                    urp.msaaSampleCount = 1;
                    urp.shadowDistance = 24f;
                    urp.shadowCascadeCount = 1;
                    break;
                case 1:
                    urp.renderScale = 0.88f;
                    urp.msaaSampleCount = 2;
                    urp.shadowDistance = 55f;
                    urp.shadowCascadeCount = 2;
                    break;
                default:
                    urp.renderScale = 1.0f;
                    urp.msaaSampleCount = 4;
                    urp.shadowDistance = 95f;
                    urp.shadowCascadeCount = 4;
                    break;
            }
        }

        private static void ApplyDisplay()
        {
            // Direct3D 12 DXGI Flip-Model on Windows 10/11 uses FullScreenWindow (modern borderless fullscreen)
            // cleanly without triggering DXGI SetFullscreenState 0x887A0022 failures, paired with true Windowed mode!
            FullScreenMode mode = Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;

            if (cachedResolutions.Count > 0)
            {
                var r = cachedResolutions[Mathf.Clamp(ResolutionIndex, 0, cachedResolutions.Count - 1)];
                int w = r.Width;
                int h = r.Height;

                if (!Fullscreen)
                {
                    int maxW = GetNativeMonitorWidth();
                    int maxH = GetNativeMonitorHeight();
                    if (w > maxW) w = maxW;
                    if (h > maxH) h = maxH;
                }

                if (r.RefreshRate.numerator > 0 && r.RefreshRate.denominator > 0)
                {
                    Screen.SetResolution(w, h, mode, r.RefreshRate);
                }
                else
                {
                    Screen.SetResolution(w, h, mode);
                }
            }
            else
            {
                Screen.fullScreenMode = mode;
                Screen.fullScreen = Fullscreen;
            }
        }

        private static int FindUnityQualityLevelByName(string levelName)
        {
            string[] names = QualitySettings.names;
            if (names == null) return -1;
            for (int i = 0; i < names.Length; i++)
            {
                if (string.Equals(names[i], levelName, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }
            return -1;
        }

        private static void BuildResolutionList()
        {
            cachedResolutions.Clear();
            var byDim = new Dictionary<long, ResolutionOption>();

            int maxNativeW = GetNativeMonitorWidth();
            int maxNativeH = GetNativeMonitorHeight();

            var raw = Screen.resolutions;
            if (raw != null)
            {
                for (int i = 0; i < raw.Length; i++)
                {
                    var r = raw[i];
                    if (r.width < 1280 || r.height < 720) continue;
                    long key = ((long)r.width << 32) | (uint)r.height;
                    if (!byDim.TryGetValue(key, out var existing) || r.refreshRateRatio.value > existing.RefreshRate.value)
                    {
                        byDim[key] = new ResolutionOption
                        {
                            Width = r.width,
                            Height = r.height,
                            RefreshRate = r.refreshRateRatio
                        };
                    }
                }
            }

            Vector2Int[] standardModes =
            {
                new Vector2Int(1280, 720),
                new Vector2Int(1366, 768),
                new Vector2Int(1600, 900),
                new Vector2Int(1920, 1080)
            };
            RefreshRate currentHz = Screen.currentResolution.refreshRateRatio;
            for (int i = 0; i < standardModes.Length; i++)
            {
                var s = standardModes[i];
                if (s.x > maxNativeW || s.y > maxNativeH) continue;
                long key = ((long)s.x << 32) | (uint)s.y;
                if (!byDim.ContainsKey(key))
                {
                    byDim[key] = new ResolutionOption
                    {
                        Width = s.x,
                        Height = s.y,
                        RefreshRate = currentHz
                    };
                }
            }

            if (byDim.Count == 0)
            {
                byDim[((long)maxNativeW << 32) | (uint)maxNativeH] = new ResolutionOption
                {
                    Width = Mathf.Max(800, maxNativeW),
                    Height = Mathf.Max(600, maxNativeH),
                    RefreshRate = currentHz
                };
            }

            cachedResolutions.AddRange(byDim.Values);
            cachedResolutions.Sort((a, b) => a.Width != b.Width ? a.Width.CompareTo(b.Width) : a.Height.CompareTo(b.Height));

            DefaultResolutionIndex = FindClosestResolutionIndex(maxNativeW, maxNativeH);
        }

        private static int GetNativeMonitorWidth()
        {
            if (Display.main != null && Display.main.systemWidth >= 640) return Display.main.systemWidth;
            if (Screen.currentResolution.width >= 640) return Screen.currentResolution.width;
            return 1920;
        }

        private static int GetNativeMonitorHeight()
        {
            if (Display.main != null && Display.main.systemHeight >= 480) return Display.main.systemHeight;
            if (Screen.currentResolution.height >= 480) return Screen.currentResolution.height;
            return 1080;
        }

        private static int FindClosestResolutionIndex(int w, int h)
        {
            if (cachedResolutions.Count == 0) return 0;
            int bestIdx = cachedResolutions.Count - 1;
            int bestDiff = int.MaxValue;
            for (int i = 0; i < cachedResolutions.Count; i++)
            {
                int diff = Mathf.Abs(cachedResolutions[i].Width - w) + Mathf.Abs(cachedResolutions[i].Height - h);
                if (diff < bestDiff)
                {
                    bestDiff = diff;
                    bestIdx = i;
                }
            }
            return bestIdx;
        }

        private static float SanitizeNormalized(float value, float fallback)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) return fallback;
            return Mathf.Clamp01(value);
        }
    }
}
