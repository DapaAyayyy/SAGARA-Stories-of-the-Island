using Sagara.MainMenu;
using UnityEngine;

namespace Sagara.DermagaV2
{
    /// <summary>
    /// Cohesive warm acoustic UI & fishing-minigame feedback audio for DermagaV2.
    /// Loads studio-produced F-Major acoustic marimba/harp/parchment WAV assets from
    /// Resources/DermagaAudio/ (matching Main Menu's sonic identity) and strictly obeys
    /// SagaraGameSettings.SfxVolume & MasterVolume (0% = true digital silence).
    /// </summary>
    internal static class DermagaUiAudio
    {
        private const string ResPrefix = "DermagaAudio/";

        private static AudioSource source;
        private static AudioClip hoverClip;
        private static AudioClip clickClip;
        private static AudioClip pageClip;
        private static AudioClip openClip;
        private static AudioClip lockedClip;
        private static AudioClip fishHitClip;
        private static AudioClip fishMissClip;
        private static AudioClip fishBiteClip;
        private static AudioClip fishThresholdClip;
        private static AudioClip fishCatchClip;
        private static AudioClip clingSparkleClip;
        private static float lastHoverTime = -1f;
        private static float lastClickTime = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            source = null;
            hoverClip = null;
            clickClip = null;
            pageClip = null;
            openClip = null;
            lockedClip = null;
            fishHitClip = null;
            fishMissClip = null;
            fishBiteClip = null;
            fishThresholdClip = null;
            fishCatchClip = null;
            clingSparkleClip = null;
            lastHoverTime = -1f;
            lastClickTime = -1f;
        }

        internal static void PlayHover()
        {
            if (Time.unscaledTime - lastHoverTime < 0.065f) return;
            lastHoverTime = Time.unscaledTime;
            PlayScaled(EnsureAndGet(ref hoverClip, "SFX_UI_Hover"), 0.30f, Random.Range(0.985f, 1.015f));
        }

        internal static void PlayClick()
        {
            if (Time.unscaledTime - lastClickTime < 0.045f) return;
            lastClickTime = Time.unscaledTime;
            PlayScaled(EnsureAndGet(ref clickClip, "SFX_UI_Click"), 0.42f, Random.Range(0.985f, 1.015f));
        }

        internal static void PlayPageTurn()
        {
            PlayScaled(EnsureAndGet(ref pageClip, "SFX_UI_PageTurn"), 0.44f, Random.Range(0.96f, 1.05f));
        }

        internal static void PlayOpenBook()
        {
            PlayScaled(EnsureAndGet(ref openClip, "SFX_UI_OpenBook"), 0.42f, 1.0f);
        }

        internal static void PlayLocked()
        {
            PlayScaled(EnsureAndGet(ref lockedClip, "SFX_UI_Locked"), 0.38f, Random.Range(0.97f, 1.03f));
        }

        internal static void PlayFishHit(int streak)
        {
            float semitones = Mathf.Clamp(streak, 0, 8) * 0.65f;
            PlayScaled(EnsureAndGet(ref fishHitClip, "SFX_Fish_Hit"), 0.46f, Mathf.Pow(2f, semitones / 12f));
        }

        internal static void PlayFishMiss()
        {
            PlayScaled(EnsureAndGet(ref fishMissClip, "SFX_Fish_Miss"), 0.40f, Random.Range(0.95f, 1.02f));
        }

        internal static void PlayFishBite()
        {
            PlayScaled(EnsureAndGet(ref fishBiteClip, "SFX_Fish_Bite"), 0.50f, 1.0f);
        }

        internal static void PlayFishThreshold()
        {
            PlayScaled(EnsureAndGet(ref fishThresholdClip, "SFX_Fish_Threshold"), 0.48f, 1.0f);
        }

        internal static void PlayFishCatch(bool legendary)
        {
            PlayScaled(EnsureAndGet(ref fishCatchClip, "SFX_Fish_Catch"), legendary ? 0.56f : 0.48f, legendary ? 1.08f : 1.0f);
        }

        internal static void PlayClingSparkle(float pitch = 1.0f)
        {
            PlayScaled(EnsureAndGet(ref clingSparkleClip, "SFX_Cling_Sparkle"), 0.42f, Mathf.Clamp(pitch, 0.85f, 1.25f));
        }

        private static AudioClip EnsureAndGet(ref AudioClip cache, string resourceName)
        {
            EnsureSource();
            if (!cache) cache = Resources.Load<AudioClip>(ResPrefix + resourceName);
            return cache;
        }

        private static void PlayScaled(AudioClip clip, float baseVolume, float pitch)
        {
            if (!source || !clip) return;
            float vol = baseVolume * SagaraGameSettings.SfxVolume;
            if (vol <= 0.0001f) return;
            source.pitch = pitch;
            source.PlayOneShot(clip, vol);
        }

        private static void EnsureSource()
        {
            if (source) return;
            SagaraGameSettings.EnsureInitialized();
            var go = new GameObject("DermagaUiAudio") { hideFlags = HideFlags.DontSave };
            source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
        }
    }
}
