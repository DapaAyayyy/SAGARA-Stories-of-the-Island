using System;
using System.Collections;
using Sagara.Audio;
using Sagara.Dermaga.Fishing;
using Sagara.MainMenu;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Sagara.DermagaV2
{
    /// <summary>
    /// Cozy Coastal Audio Director for DermagaV2 (016_SteamPolish — Final Balanced Edition).
    /// - Continues the approved SAGARA Main Theme seamlessly via SagaraMusicService (zero restarts,
    ///   zero duplicate sources, smooth dialogue/minigame/overlay ducking, live Master & Music sync).
    /// - Creates a subtle, living island soundscape using gentle tropical wind & palm leaf rustle
    ///   paired with naturally spaced, stereo-panned tropical bird chirps/calls (ZERO ocean waves/surf!).
    /// - Drives multi-variant organic surface footsteps (wood/sand/grass), cozy NPC dialogue murmurs,
    ///   and balanced acoustic F-Major gameplay SFX (pickups, dock hammer, mangrove bloom, fishing,
    ///   quests, and boat expedition) all obeying SagaraGameSettings (Master / Music / SFX).
    /// </summary>
    [DefaultExecutionOrder(280)]
    [DisallowMultipleComponent]
    public sealed class DermagaAudioDirector : MonoBehaviour
    {
        public static DermagaAudioDirector Instance { get; private set; }
        public static event Action<string, float, float> OnGameplaySfxTriggered;

        [Header("Scene References")]
        [SerializeField] private CharacterController player;
        [SerializeField] private DermagaIntroProgress quest;
        [SerializeField] private FishingSession fishing;
        [SerializeField] private PlayerNpcInteraction dialogue;
        [SerializeField] private DermagaCoralExpedition expedition;

        [Header("Seamless Soundtrack (Shared via SagaraMusicService)")]
        [SerializeField] private AudioClip bgmClip;
        [SerializeField, Range(0f, 1f)] private float bgmVolume = 0.42f;

        [Header("Natural Island Ambience (Gentle Wind & Birds — No Ocean Waves)")]
        [SerializeField] private AudioClip windAmbienceClip;
        [SerializeField] private AudioClip[] birdCallClips;
        [SerializeField, Range(0f, 1f)] private float windAmbienceVolume = 0.24f;
        [SerializeField, Range(0f, 1f)] private float birdBaseVolume = 0.28f;
        [SerializeField] private float birdMinIntervalSeconds = 4.8f;
        [SerializeField] private float birdMaxIntervalSeconds = 11.2f;

        [Header("Surface Footsteps (Multi-Variant Organic Foley)")]
        [SerializeField] private AudioClip footstepWood;
        [SerializeField] private AudioClip footstepSand;
        [SerializeField] private AudioClip footstepGrass;
        [SerializeField] private AudioClip[] footstepWoodVariants;
        [SerializeField] private AudioClip[] footstepSandVariants;
        [SerializeField] private AudioClip[] footstepGrassVariants;

        [Header("Gameplay & World SFX")]
        [SerializeField] private AudioClip pickupTrash;
        [SerializeField] private AudioClip pickupWood;
        [SerializeField] private AudioClip hammerRepair;
        [SerializeField] private AudioClip mangrovePlant;
        [SerializeField] private AudioClip questComplete;
        [SerializeField] private AudioClip dialogVoice;
        [SerializeField] private AudioClip[] dialogVoiceVariants;
        [SerializeField] private AudioClip fishingCast;
        [SerializeField] private AudioClip fishingSplash;
        [SerializeField] private AudioClip boatBoard;
        [SerializeField] private AudioClip boatEngineLoop;
        [SerializeField] private AudioClip boatHorn;

        private AudioSource windSource;
        private AudioSource birdSource;
        private AudioSource footstepSource;
        private AudioSource sfxSource;
        private AudioSource boatEngineSource;

        private bool boatEngineActive;
        private float currentBoatEngineVol;
        private float windFade = 0f;
        private float nextBirdTimer;
        private int lastBirdIndex = -1;
        private float lastBirdPan = 0f;
        private bool pendingAnswerBird;
        private int lastWoodStepIdx = -1;
        private int lastSandStepIdx = -1;
        private int lastGrassStepIdx = -1;
        private int lastVoiceIdx = -1;

        private float stepTimer;
        private float lastDialogVoiceTime = -1f;
        private int lastTrash;
        private int lastWood;
        private int lastDock;
        private int lastMangrove;
        private int lastCoralSupply;
        private DermagaQuestPhase lastPhase;
        private FishingState lastFishState = FishingState.Idle;
        private bool wasTalking;
        private bool stateInitialized;

        public bool IsWindPlaying => windSource != null && windSource.isPlaying;
        public AudioClip ActiveWindClip => windSource != null ? windSource.clip : windAmbienceClip;
        public int BirdClipCount => birdCallClips != null ? birdCallClips.Length : 0;

        private void Awake()
        {
            if (MainMenuLiveEnvironment.IsMainMenuPreviewActive)
            {
                enabled = false;
                return;
            }
            Instance = this;
            SagaraGameSettings.EnsureInitialized();

            if (!player) player = FindFirstObjectByType<CharacterController>();
            if (!quest) quest = FindFirstObjectByType<DermagaIntroProgress>();
            if (!fishing) fishing = FindFirstObjectByType<FishingSession>();
            if (!dialogue) dialogue = FindFirstObjectByType<PlayerNpcInteraction>();
            if (!expedition) expedition = FindFirstObjectByType<DermagaCoralExpedition>();

            windSource = CreateSource("TropicalWindAmbience", loop: true, volume: 0f);
            birdSource = CreateSource("NaturalBirdCalls", loop: false, volume: 1f);
            footstepSource = CreateSource("SurfaceFootsteps", loop: false, volume: 1f);
            sfxSource = CreateSource("GameplaySFX", loop: false, volume: 1f);
            boatEngineSource = CreateSource("BoatEngine", loop: true, volume: 0f);

            // Ensure top-right Settings & Exit button overlay is always present in DermagaV2
            if (!FindFirstObjectByType<DermagaPauseSettingsUi>())
            {
                var pauseGo = new GameObject("Dermaga_PauseSettingsUI");
                pauseGo.AddComponent<DermagaPauseSettingsUi>();
            }
        }

        private void Start()
        {
            // Start approved SAGARA Main Theme fresh from 0.00s upon entering Dermaga gameplay!
            if (bgmClip)
            {
                SagaraMusicService.PlayFromStart(bgmClip, bgmVolume);
            }

            // Gentle tropical island wind + palm leaf rustle (NO ocean waves/surf!)
            if (windAmbienceClip && windAmbienceVolume > 0.001f)
            {
                windSource.clip = windAmbienceClip;
                windSource.Play();
            }

            if (boatEngineLoop)
            {
                boatEngineSource.clip = boatEngineLoop;
            }

            nextBirdTimer = UnityEngine.Random.Range(1.8f, 4.2f); // Warm natural greeting chirp shortly after arriving
            SyncObservedState();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private AudioSource CreateSource(string label, bool loop, float volume)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0f;
            src.volume = volume;
            return src;
        }

        private void SyncObservedState()
        {
            if (quest)
            {
                lastTrash = quest.CollectedCount;
                lastWood = quest.BranchesCollected;
                lastDock = quest.DockRepairsCompleted;
                lastMangrove = quest.MangrovesPlanted;
                lastCoralSupply = quest.CoralSuppliesCollected;
                lastPhase = quest.Phase;
            }
            if (fishing) lastFishState = fishing.State;
            wasTalking = dialogue && dialogue.IsTalking;
            stateInitialized = true;
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            UpdateMix(dt);
            UpdateNaturalBirds(dt);
            UpdateFootsteps(Time.deltaTime);
            UpdateGameplayObservers();
        }

        private void UpdateMix(float dt)
        {
            bool talking = dialogue && dialogue.IsTalking;
            bool minigame = fishing && fishing.State == FishingState.Minigame;
            bool overlayOpen = expedition && expedition.OverlayOpen;
            bool cutsceneActive = DermagaCoral3DCutscene.IsPlaying || DermagaCoralVideoCutscene.IsPlaying;

            // Smooth soundtrack ducking during focused gameplay interactions
            float duck = cutsceneActive ? 0.52f : ((talking || minigame || overlayOpen) ? 0.72f : 1f);
            SagaraMusicService.SetDuckMultiplier(duck);

            // Subtle environmental breeze modulation: slightly leafier up near village/trees (z > 10), calmer during menus
            windFade = Mathf.MoveTowards(windFade, 1f, dt * 0.55f);
            float treeFactor = 1f;
            if (player)
            {
                float z = player.transform.position.z;
                treeFactor = Mathf.Lerp(0.88f, 1.15f, Mathf.InverseLerp(-4f, 22f, z));
            }
            float uiAtten = (overlayOpen || cutsceneActive) ? 0.55f : (talking ? 0.75f : 1f);
            float targetWind = windAmbienceVolume * windFade * treeFactor * uiAtten * SagaraGameSettings.SfxVolume;
            if (windSource && windSource.isPlaying)
            {
                windSource.volume = Mathf.MoveTowards(windSource.volume, targetWind, dt * 0.30f);
            }

            // Boat engine smoothly fades & strictly obeys SagaraGameSettings.SfxVolume (0% = true silence!)
            float targetEngine = boatEngineActive ? (0.34f * SagaraGameSettings.SfxVolume) : 0f;
            currentBoatEngineVol = Mathf.MoveTowards(currentBoatEngineVol, targetEngine, dt * 0.65f);
            if (boatEngineSource)
            {
                boatEngineSource.volume = currentBoatEngineVol;
                if (!boatEngineActive && currentBoatEngineVol <= 0.001f && boatEngineSource.isPlaying)
                {
                    boatEngineSource.Stop();
                }
            }
        }

        private void UpdateNaturalBirds(float dt)
        {
            if (birdCallClips == null || birdCallClips.Length == 0 || !birdSource) return;

            bool cutsceneActive = DermagaCoral3DCutscene.IsPlaying || DermagaCoralVideoCutscene.IsPlaying;
            if (cutsceneActive) return;

            nextBirdTimer -= dt;
            if (nextBirdTimer > 0f) return;

            // Choose a non-repeating organic bird call
            int idx = UnityEngine.Random.Range(0, birdCallClips.Length);
            if (birdCallClips.Length > 1 && idx == lastBirdIndex)
            {
                idx = (idx + 1 + UnityEngine.Random.Range(0, birdCallClips.Length - 1)) % birdCallClips.Length;
            }
            lastBirdIndex = idx;
            AudioClip clip = birdCallClips[idx];

            if (clip != null)
            {
                // Natural spatial placement in trees around the village
                float pan;
                if (pendingAnswerBird)
                {
                    // Distant answering bird perches on the opposite side of the canopy
                    pan = -Mathf.Sign(lastBirdPan == 0f ? 1f : lastBirdPan) * UnityEngine.Random.Range(0.32f, 0.78f);
                    pendingAnswerBird = false;
                }
                else
                {
                    pan = UnityEngine.Random.Range(-0.76f, 0.76f);
                }
                lastBirdPan = pan;

                bool talking = dialogue && dialogue.IsTalking;
                bool overlayOpen = expedition && expedition.OverlayOpen;
                float contextScale = (talking || overlayOpen) ? 0.55f : 1f;
                float distanceFeel = UnityEngine.Random.Range(0.58f, 1.00f);
                float pitch = UnityEngine.Random.Range(0.93f, 1.07f);
                float vol = birdBaseVolume * distanceFeel * contextScale * SagaraGameSettings.SfxVolume;

                birdSource.panStereo = pan;
                birdSource.pitch = pitch;
                birdSource.PlayOneShot(clip, vol);
                OnGameplaySfxTriggered?.Invoke(clip.name, pitch, vol);
            }

            // 24% chance of a gentle answering call from another tree 1.6-2.9s later; otherwise peaceful natural gap
            if (!pendingAnswerBird && UnityEngine.Random.value < 0.24f)
            {
                pendingAnswerBird = true;
                nextBirdTimer = UnityEngine.Random.Range(1.6f, 2.9f);
            }
            else
            {
                pendingAnswerBird = false;
                nextBirdTimer = UnityEngine.Random.Range(birdMinIntervalSeconds, birdMaxIntervalSeconds);
            }
        }

        private void UpdateFootsteps(float dt)
        {
            if (!player || !player.enabled || !player.isGrounded)
            {
                stepTimer = 0.08f;
                return;
            }
            Vector3 horiz = new Vector3(player.velocity.x, 0f, player.velocity.z);
            float speed = horiz.magnitude;
            if (speed < 0.65f)
            {
                stepTimer = 0.06f;
                return;
            }

            stepTimer -= dt;
            if (stepTimer > 0f) return;

            bool running = speed > 4.2f;
            stepTimer = running ? 0.28f : 0.39f;

            AudioClip clip = PickFootstepClip(player.transform.position);
            if (clip)
            {
                float vol = (running ? 0.32f : 0.24f) * UnityEngine.Random.Range(0.90f, 1.08f);
                float pitch = UnityEngine.Random.Range(0.94f, 1.06f);
                PlayFootstep(clip, vol, pitch);
            }
        }

        private AudioClip PickFootstepClip(Vector3 footPos)
        {
            if (Physics.Raycast(footPos + Vector3.up * 0.45f, Vector3.down, out RaycastHit hit, 1.6f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                string n = hit.collider.name.ToLowerInvariant();
                string p = hit.collider.transform.parent ? hit.collider.transform.parent.name.ToLowerInvariant() : "";
                if (n.Contains("lantai") || n.Contains("dock") || n.Contains("board") || n.Contains("plank")
                    || n.Contains("ramp") || n.Contains("stair") || n.Contains("tangga") || n.Contains("wood")
                    || p.Contains("dock") || p.Contains("boardwalk") || p.Contains("repaired"))
                {
                    return PickVariant(footstepWoodVariants, footstepWood, ref lastWoodStepIdx);
                }
                if (n.Contains("beach") || n.Contains("sand") || n.Contains("mud") || n.Contains("silt") || n.Contains("shore"))
                {
                    return PickVariant(footstepSandVariants, footstepSand, ref lastSandStepIdx);
                }
            }
            return PickVariant(footstepGrassVariants, footstepGrass ? footstepGrass : footstepSand, ref lastGrassStepIdx);
        }

        private static AudioClip PickVariant(AudioClip[] variants, AudioClip fallback, ref int lastIdx)
        {
            if (variants != null && variants.Length > 0)
            {
                int idx = UnityEngine.Random.Range(0, variants.Length);
                if (variants.Length > 1 && idx == lastIdx)
                {
                    idx = (idx + 1) % variants.Length;
                }
                lastIdx = idx;
                if (variants[idx] != null) return variants[idx];
            }
            return fallback;
        }

        private void UpdateGameplayObservers()
        {
            if (!stateInitialized)
            {
                SyncObservedState();
                return;
            }

            if (quest)
            {
                if (quest.CollectedCount > lastTrash)
                {
                    lastTrash = quest.CollectedCount;
                    PlayOneShot(pickupTrash, 0.46f, UnityEngine.Random.Range(0.97f, 1.05f));
                }
                if (quest.BranchesCollected > lastWood)
                {
                    lastWood = quest.BranchesCollected;
                    PlayOneShot(pickupWood, 0.46f, UnityEngine.Random.Range(0.97f, 1.05f));
                }
                if (quest.DockRepairsCompleted > lastDock)
                {
                    lastDock = quest.DockRepairsCompleted;
                    PlayOneShot(hammerRepair, 0.54f, UnityEngine.Random.Range(0.96f, 1.04f));
                }
                if (quest.MangrovesPlanted > lastMangrove)
                {
                    lastMangrove = quest.MangrovesPlanted;
                    PlayOneShot(mangrovePlant, 0.52f, UnityEngine.Random.Range(0.98f, 1.03f));
                }
                if (quest.CoralSuppliesCollected > lastCoralSupply)
                {
                    lastCoralSupply = quest.CoralSuppliesCollected;
                    PlayOneShot(pickupWood, 0.46f, UnityEngine.Random.Range(1.02f, 1.08f));
                }
                if (quest.Phase != lastPhase)
                {
                    var prev = lastPhase;
                    lastPhase = quest.Phase;
                    if (prev != DermagaQuestPhase.MeetPakDarma || quest.Phase != DermagaQuestPhase.MeetPakDarma)
                    {
                        PlayOneShot(questComplete, 0.52f, 1.0f);
                    }
                }
            }

            if (fishing && fishing.State != lastFishState)
            {
                FishingState next = fishing.State;
                if (next == FishingState.Casting)
                {
                    PlayOneShot(fishingCast, 0.44f, UnityEngine.Random.Range(0.95f, 1.05f));
                    StartCoroutine(DelayedSplash(0.38f, 0.48f));
                }
                else if (next == FishingState.CatchSuccess)
                {
                    PlayOneShot(fishingSplash, 0.50f, UnityEngine.Random.Range(1.00f, 1.08f));
                }
                lastFishState = next;
            }

            if (dialogue)
            {
                bool talking = dialogue.IsTalking;
                if (talking && !wasTalking)
                {
                    PlayDialogueSyllable(0.30f);
                }
                else if (talking)
                {
                    var kb = Keyboard.current;
                    var ms = Mouse.current;
                    if ((kb != null && (kb.eKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame))
                        || (ms != null && ms.leftButton.wasPressedThisFrame))
                    {
                        PlayDialogueSyllable(0.25f);
                    }
                }
                wasTalking = talking;
            }
        }

        private void PlayDialogueSyllable(float baseVol)
        {
            if (Time.unscaledTime - lastDialogVoiceTime < 0.09f) return;
            lastDialogVoiceTime = Time.unscaledTime;
            var clip = PickVariant(dialogVoiceVariants, dialogVoice, ref lastVoiceIdx);
            PlayOneShot(clip, baseVol, UnityEngine.Random.Range(0.95f, 1.06f));
        }

        private IEnumerator DelayedSplash(float delay, float vol)
        {
            yield return new WaitForSeconds(delay);
            PlayOneShot(fishingSplash, vol, UnityEngine.Random.Range(0.95f, 1.05f));
        }

        private void PlayFootstep(AudioClip clip, float volume, float pitch)
        {
            if (!footstepSource || !clip) return;
            float vol = volume * SagaraGameSettings.SfxVolume;
            footstepSource.pitch = pitch;
            footstepSource.PlayOneShot(clip, vol);
            OnGameplaySfxTriggered?.Invoke(clip.name, pitch, vol);
        }

        private void PlayOneShot(AudioClip clip, float volume, float pitch)
        {
            if (!sfxSource || !clip) return;
            float vol = volume * SagaraGameSettings.SfxVolume;
            sfxSource.pitch = pitch;
            sfxSource.PlayOneShot(clip, vol);
            OnGameplaySfxTriggered?.Invoke(clip.name, pitch, vol);
        }

        // Public hooks for Restoration Boat Boarding, Sailing & Cutscenes
        public static void PlayBoatBoard()
        {
            if (Instance) Instance.PlayOneShot(Instance.boatBoard, 0.50f, UnityEngine.Random.Range(0.96f, 1.04f));
        }

        public static void PlayBoatHorn()
        {
            if (Instance) Instance.PlayOneShot(Instance.boatHorn, 0.44f, 1.0f);
        }

        public static void PlayWaterSplash()
        {
            if (Instance) Instance.PlayOneShot(Instance.fishingSplash, 0.50f, UnityEngine.Random.Range(0.94f, 1.04f));
        }

        public static void SetBoatEngine(bool active)
        {
            if (!Instance || !Instance.boatEngineSource || !Instance.boatEngineLoop) return;
            Instance.boatEngineActive = active;
            if (active && !Instance.boatEngineSource.isPlaying)
            {
                Instance.boatEngineSource.volume = 0f;
                Instance.boatEngineSource.Play();
            }
        }
    }
}
