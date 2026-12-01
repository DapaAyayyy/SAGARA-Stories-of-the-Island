using System;
using System.Collections;
using System.Collections.Generic;
using Sagara.DermagaV2;
using Sagara.SceneTransitions;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace Sagara.UI
{
    /// <summary>
    /// Reusable in-engine 3D quest cinematic & aerial drone director for RumahDanKebun and MainVillage.
    /// Complements DermagaOpeningDroneCinematic and FestivalFlowController so every major chapter beat
    /// across the complete SAGARA adventure has intentional, non-repeating cinematic presentation:
    ///   1. MainVillage Arrival (Balai Desa & Alun-Alun reveal before meeting Bu Ratna)
    ///   2. MainVillage Cleanup Complete (Wajah Baru Lembayung — sunlit clean plaza celebration)
    ///   3. RumahDanKebun First Harvest Complete (Panen Pertama — garden harvest celebration)
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SagaraQuestCinematicDirector : MonoBehaviour
    {
        public enum SceneMode
        {
            MainVillage,
            RumahDanKebun
        }

        private struct Shot
        {
            public Vector3 startPos;
            public Vector3 endPos;
            public Vector3 lookStart;
            public Vector3 lookEnd;
            public float fov;
            public float duration;
            public string kicker;
            public string caption;
            public bool sparkles;
        }

        private static readonly HashSet<string> PlayedBeats = new HashSet<string>();

        public static bool IsAnyPlaying { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            IsAnyPlaying = false;
            PlayedBeats.Clear();
        }

        public static void ResetForNewAdventure()
        {
            IsAnyPlaying = false;
            PlayedBeats.Clear();
        }

        [SerializeField] private SceneMode sceneMode = SceneMode.MainVillage;

        private UIDocument uiDoc;
        private VisualElement root;
        private VisualElement barTop;
        private VisualElement barBottom;
        private VisualElement captionCard;
        private Label kickerLabel;
        private Label captionLabel;
        private Label skipHint;
        private FontAsset displayFont;
        private FontAsset bodyFont;

        private readonly List<Behaviour> pausedBehaviours = new List<Behaviour>();
        private Coroutine playRoutine;
        private bool skipRequested;
        private ParticleSystem sparkleSystem;
        private bool villageArrivalChecked;
        private QuestStatus lastTrashStatus;
        private QuestStatus lastFarmStatus;

        private void Awake()
        {
            lastTrashStatus = QuestLog.StatusDari("BersihkanAlunAlun");
            lastFarmStatus = QuestLog.StatusDari("KebunUntukDesa");
        }

        private void OnEnable()
        {
            QuestLog.Berubah += OnQuestLogChanged;
        }

        private void OnDisable()
        {
            QuestLog.Berubah -= OnQuestLogChanged;
            if (playRoutine != null)
            {
                StopCoroutine(playRoutine);
                playRoutine = null;
            }
            RestoreControlState();
            if (sparkleSystem != null)
            {
                Destroy(sparkleSystem.gameObject);
                sparkleSystem = null;
            }
            IsAnyPlaying = false;
        }

        private void Start()
        {
            if (sceneMode == SceneMode.MainVillage)
            {
                StartCoroutine(CheckMainVillageArrivalRoutine());
            }
        }

        private IEnumerator CheckMainVillageArrivalRoutine()
        {
            // Wait cleanly until transition fade clears
            yield return new WaitForSecondsRealtime(0.25f);
            while (SagaraSceneTransition.IsTransitioning || SceneTransitionFade.IsTransitioning)
            {
                yield return null;
            }

            if (villageArrivalChecked) yield break;
            villageArrivalChecked = true;

            if (PlayedBeats.Contains("MV_Arrival")) yield break;
            if (Sagara.Village.Festival.FestivalFlowController.Active != null) yield break;
            if (QuestLog.StatusDari("BersihkanAlunAlun") != QuestStatus.BelumDiambil) yield break;
            if (CoastalSceneCrossing.ReturnedFromDermagaBeforeFestival) yield break;

            // Only reveal Desa Lembayung & storm-aftermath areas on first arrival (matching Dermaga intro grammar)
            PlayedBeats.Add("MV_Arrival");
            var shots = new[]
            {
                new Shot
                {
                    startPos = new Vector3(14.5f, 8.2f, -9.2f),
                    endPos = new Vector3(-9.5f, 8.6f, -11.5f),
                    lookStart = new Vector3(6.5f, 0.7f, 0.5f),
                    lookEnd = new Vector3(-7.5f, 0.7f, -0.5f),
                    fov = 40f,
                    duration = 3.8f,
                    kicker = "DESA LEMBAYUNG",
                    caption = "Sisa badai masih meninggalkan sampah berserakan di sekitar alun-alun dan tepi jalan desa...",
                    sparkles = false
                },
                new Shot
                {
                    startPos = new Vector3(-8.5f, 9.2f, -10.8f),
                    endPos = new Vector3(4.2f, 8.6f, -5.8f),
                    lookStart = new Vector3(0.0f, 1.6f, 4.5f),
                    lookEnd = new Vector3(0.0f, 2.4f, 15.2f),
                    fov = 40f,
                    duration = 3.6f,
                    kicker = "BALAI DESA LEMBAYUNG",
                    caption = "Temui Bu Ratna di teras Balai Desa untuk mulai memulihkan desa bersama.",
                    sparkles = false
                }
            };
            StartShots(shots);
        }

        private void OnQuestLogChanged()
        {
            if (IsAnyPlaying || playRoutine != null) return;

            QuestStatus trashNow = QuestLog.StatusDari("BersihkanAlunAlun");
            QuestStatus farmNow = QuestLog.StatusDari("KebunUntukDesa");

            if (sceneMode == SceneMode.MainVillage
                && lastTrashStatus == QuestStatus.BelumDiambil
                && trashNow == QuestStatus.Aktif
                && !PlayedBeats.Contains("MV_CleanupStart"))
            {
                PlayedBeats.Add("MV_CleanupStart");
                StartCoroutine(DelayedTriggerCleanupBeforeDrone());
            }
            else if (sceneMode == SceneMode.MainVillage
                && lastTrashStatus != QuestStatus.SiapDilaporkan
                && trashNow == QuestStatus.SiapDilaporkan
                && !PlayedBeats.Contains("MV_CleanupDone"))
            {
                PlayedBeats.Add("MV_CleanupDone");
                StartCoroutine(DelayedTriggerCleanupCelebrate());
            }
            else if (sceneMode == SceneMode.RumahDanKebun
                && lastFarmStatus != QuestStatus.SiapDilaporkan
                && farmNow == QuestStatus.SiapDilaporkan
                && !PlayedBeats.Contains("Kebun_HarvestDone"))
            {
                PlayedBeats.Add("Kebun_HarvestDone");
                StartCoroutine(DelayedTriggerHarvestCelebrate());
            }

            lastTrashStatus = trashNow;
            lastFarmStatus = farmNow;
        }

        private IEnumerator DelayedTriggerCleanupBeforeDrone()
        {
            // Wait cleanly until dialogue with Bu Ratna closes (exact same pattern as Dermaga milestone drone!)
            yield return new WaitForSecondsRealtime(0.45f);
            while (IsPlayerBusy()) yield return null;
            if (IsAnyPlaying) yield break;

            var shots = new[]
            {
                new Shot
                {
                    // Shot 1: Eastern & Southern Alun-Alun trash clusters: (9.2, 4.1), (8.0, -1.6), (1.6, -10.2)
                    startPos = new Vector3(16.2f, 6.8f, 7.6f),
                    endPos = new Vector3(9.4f, 6.6f, -15.4f),
                    lookStart = new Vector3(8.6f, 0.5f, 1.5f),
                    lookEnd = new Vector3(2.2f, 0.5f, -9.2f),
                    fov = 39f,
                    duration = 3.8f,
                    kicker = "MISI · BERSIHKAN ALUN-ALUN",
                    caption = "Tumpukan kantong sampah dan kardus berserakan di sisi timur dan selatan alun-alun.",
                    sparkles = false
                },
                new Shot
                {
                    // Shot 2: Western Plaza & Kebun Road trash bottles: (-8.8, 1.4), (-15.4, -3.2)
                    startPos = new Vector3(-4.2f, 6.6f, -7.8f),
                    endPos = new Vector3(-19.5f, 6.8f, -10.8f),
                    lookStart = new Vector3(-8.8f, 0.4f, 1.2f),
                    lookEnd = new Vector3(-15.0f, 0.4f, -3.0f),
                    fov = 39f,
                    duration = 3.6f,
                    kicker = "MISI · BERSIHKAN JALUR DESA",
                    caption = "Pungut juga botol-botol yang tersebar di sisi barat alun-alun dan jalur desa.",
                    sparkles = false
                }
            };
            StartShots(shots);
        }

        private IEnumerator DelayedTriggerCleanupCelebrate()
        {
            // Let pickup animation & sound complete cleanly first
            yield return new WaitForSecondsRealtime(1.1f);
            while (IsPlayerBusy()) yield return null;
            if (IsAnyPlaying) yield break;

            // AFTER Cleanup Drone: matches exact same east/south -> west/Balai Desa areas now sparkling clean!
            var shots = new[]
            {
                new Shot
                {
                    startPos = new Vector3(15.6f, 7.0f, 7.2f),
                    endPos = new Vector3(8.8f, 6.8f, -14.8f),
                    lookStart = new Vector3(8.4f, 0.6f, 1.4f),
                    lookEnd = new Vector3(1.8f, 0.6f, -8.8f),
                    fov = 39f,
                    duration = 3.5f,
                    kicker = "ALUN-ALUN KEMBALI BERSIH!",
                    caption = "Sisi timur dan selatan alun-alun kini bersih berkilau tanpa sampah tersisa.",
                    sparkles = true
                },
                new Shot
                {
                    startPos = new Vector3(-17.8f, 7.2f, -10.2f),
                    endPos = new Vector3(-4.5f, 9.2f, -7.5f),
                    lookStart = new Vector3(-11.5f, 0.6f, -0.8f),
                    lookEnd = new Vector3(0.0f, 2.0f, 13.5f),
                    fov = 40f,
                    duration = 3.8f,
                    kicker = "WAJAH BARU LEMBAYUNG",
                    caption = "Seluruh sudut Desa Lembayung kembali bersih dan asri! Laporkan kabar baik ini kepada Bu Ratna.",
                    sparkles = true
                }
            };
            StartShots(shots);
        }

        private IEnumerator DelayedTriggerHarvestCelebrate()
        {
            yield return new WaitForSecondsRealtime(1.1f);
            while (IsPlayerBusy()) yield return null;
            if (IsAnyPlaying) yield break;

            var shots = new[]
            {
                new Shot
                {
                    startPos = new Vector3(-13.8f, 6.2f, -5.8f),
                    endPos = new Vector3(-2.6f, 7.6f, -4.4f),
                    lookStart = new Vector3(-7.2f, 0.8f, 1.0f),
                    lookEnd = new Vector3(-9.6f, 2.1f, 12.0f),
                    fov = 40f,
                    duration = 4.2f,
                    kicker = "PANEN PERTAMA SELESAI",
                    caption = "Dua puluh wortel segar siap untuk hidangan Festival Bahari! Bawa hasil panenmu ke Balai Desa.",
                    sparkles = true
                }
            };
            StartShots(shots);
        }

        private static bool IsPlayerBusy()
        {
            var npc = FindFirstObjectByType<PlayerNpcInteraction>();
            if (npc != null && npc.IsTalking) return true;
            var farm = FindFirstObjectByType<PlayerFarmingInteraction>();
            if (farm != null && farm.IsHarvesting) return true;
            var water = FindFirstObjectByType<PlayerWateringInteraction>();
            if (water != null && water.IsBusy) return true;
            var trash = FindFirstObjectByType<PlayerTrashInteraction>();
            if (trash != null && trash.IsPickingUp) return true;
            return SagaraSceneTransition.IsTransitioning || SceneTransitionFade.IsTransitioning || HomeOpening.IsAnyInSequence;
        }

        private void StartShots(Shot[] shots)
        {
            if (shots == null || shots.Length == 0) return;
            EnsureUiBuilt();
            if (playRoutine != null) StopCoroutine(playRoutine);
            playRoutine = StartCoroutine(RunShotsRoutine(shots));
        }

        private void Update()
        {
            if (!IsAnyPlaying) return;
            Keyboard kb = Keyboard.current;
            if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame))
            {
                skipRequested = true;
            }
        }

        private IEnumerator RunShotsRoutine(Shot[] shots)
        {
            IsAnyPlaying = true;
            skipRequested = false;
            LockControlState();

            Camera cam = Camera.main;
            if (cam == null)
            {
                RestoreControlState();
                IsAnyPlaying = false;
                playRoutine = null;
                yield break;
            }

            root.style.display = DisplayStyle.Flex;
            root.style.opacity = 1f;

            // Smooth letterbox entrance
            yield return AnimateBars(0f, 5.2f, 0.45f);

            cam.orthographic = false;
            for (int i = 0; i < shots.Length; i++)
            {
                if (skipRequested) break;
                Shot s = shots[i];
                kickerLabel.text = s.kicker;
                captionLabel.text = s.caption;
                if (s.sparkles)
                {
                    SpawnCelebrationMotes(Vector3.Lerp(s.lookStart, s.lookEnd, 0.5f));
                    DermagaUiAudio.PlayClingSparkle(1.06f);
                }

                float elapsed = 0f;
                while (elapsed < s.duration && !skipRequested)
                {
                    elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                    float u = Mathf.Clamp01(elapsed / s.duration);
                    float e = u * u * (3f - 2f * u);

                    cam.fieldOfView = s.fov;
                    Vector3 pos = Vector3.Lerp(s.startPos, s.endPos, e);
                    Vector3 look = Vector3.Lerp(s.lookStart, s.lookEnd, e);
                    cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos, Vector3.up));

                    float alpha = Mathf.Min(Mathf.Clamp01(elapsed / 0.55f), Mathf.Clamp01((s.duration - elapsed) / 0.45f));
                    captionCard.style.opacity = alpha;
                    skipHint.style.opacity = alpha * 0.80f;
                    yield return null;
                }
            }

            captionCard.style.opacity = 0f;
            skipHint.style.opacity = 0f;
            yield return AnimateBars(5.2f, 0f, 0.40f);

            root.style.display = DisplayStyle.None;
            if (sparkleSystem != null)
            {
                sparkleSystem.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                Destroy(sparkleSystem.gameObject, 2.5f);
                sparkleSystem = null;
            }

            RestoreControlState();
            IsAnyPlaying = false;
            playRoutine = null;
        }

        private IEnumerator AnimateBars(float fromPct, float toPct, float dur)
        {
            for (float t = 0f; t < dur; t += Mathf.Min(Time.unscaledDeltaTime, 0.05f))
            {
                float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / dur));
                float v = Mathf.Lerp(fromPct, toPct, e);
                barTop.style.height = Length.Percent(v);
                barBottom.style.height = Length.Percent(v);
                yield return null;
            }
            barTop.style.height = Length.Percent(toPct);
            barBottom.style.height = Length.Percent(toPct);
        }

        private void LockControlState()
        {
            pausedBehaviours.Clear();
            PauseOfType<PlayerMovement>();
            PauseOfType<PlayerNpcInteraction>();
            PauseOfType<PlayerTrashInteraction>();
            PauseOfType<PlayerFarmingInteraction>();
            PauseOfType<PlayerInfoBoardInteraction>();
            PauseOfType<PlayerCameraFollow>();
            PauseOfType<DermagaCameraPresentation>();

            var pm = FindFirstObjectByType<PlayerMovement>();
            if (pm != null)
            {
                var anim = pm.GetComponentInChildren<Animator>();
                if (anim != null && anim.isInitialized) anim.SetBool("isWalking", false);
            }
        }

        private void RestoreControlState()
        {
            for (int i = 0; i < pausedBehaviours.Count; i++)
            {
                if (pausedBehaviours[i] != null) pausedBehaviours[i].enabled = true;
            }
            pausedBehaviours.Clear();

            Camera cam = Camera.main;
            if (cam != null)
            {
                var follow = cam.GetComponent<PlayerCameraFollow>();
                if (follow != null)
                {
                    follow.enabled = true;
                    follow.RestoreGameplayCamera(snapPosition: true, resetZoomToDefault: false);
                }
            }
        }

        private void PauseOfType<T>() where T : Behaviour
        {
            var b = FindFirstObjectByType<T>();
            if (b != null && b.enabled)
            {
                pausedBehaviours.Add(b);
                b.enabled = false;
            }
        }

        private void SpawnCelebrationMotes(Vector3 center)
        {
            if (sparkleSystem != null) Destroy(sparkleSystem.gameObject);
            var go = new GameObject("_QuestCinematicSparkles");
            go.transform.position = center + Vector3.up * 0.8f;
            sparkleSystem = go.AddComponent<ParticleSystem>();
            var main = sparkleSystem.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.24f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 0.93f, 0.56f, 0.82f),
                new Color(0.98f, 0.82f, 0.40f, 0.72f));
            main.gravityModifier = -0.06f;
            main.maxParticles = 45;
            var em = sparkleSystem.emission;
            em.rateOverTime = 14f;
            var shape = sparkleSystem.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(14f, 1.4f, 14f);

            var rend = sparkleSystem.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = Sagara.Village.Festival.FestivalFlowController.CreateSoftGlowParticleMaterial(
                new Color(1f, 0.92f, 0.58f, 1f));
            sparkleSystem.Play();
        }

        private void EnsureUiBuilt()
        {
            if (root != null) return;
            uiDoc = GetComponent<UIDocument>();
            if (!uiDoc) uiDoc = gameObject.AddComponent<UIDocument>();
            if (uiDoc.panelSettings == null)
            {
                PanelSettings valid = null;
                foreach (UIDocument doc in FindObjectsByType<UIDocument>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (doc != null && doc != uiDoc && doc.panelSettings != null && doc.panelSettings.themeStyleSheet != null)
                    {
                        valid = doc.panelSettings;
                        break;
                    }
                }
                if (valid == null)
                {
                    foreach (PanelSettings ps in Resources.FindObjectsOfTypeAll<PanelSettings>())
                    {
                        if (ps != null && ps.themeStyleSheet != null) { valid = ps; break; }
                    }
                }
                uiDoc.panelSettings = valid;
            }
            uiDoc.sortingOrder = 135;

            foreach (FontAsset fa in Resources.FindObjectsOfTypeAll<FontAsset>())
            {
                if (!displayFont && fa.name.IndexOf("Fredoka", StringComparison.OrdinalIgnoreCase) >= 0) displayFont = fa;
                if (!bodyFont && fa.name.IndexOf("Nunito", StringComparison.OrdinalIgnoreCase) >= 0) bodyFont = fa;
            }
#if UNITY_EDITOR
            if (!displayFont) displayFont = UnityEditor.AssetDatabase.LoadAssetAtPath<FontAsset>("Assets/SAGARA/Blockout/DermagaV2/016_SteamPolish/Fonts/Fredoka_SDF.asset");
            if (!bodyFont) bodyFont = UnityEditor.AssetDatabase.LoadAssetAtPath<FontAsset>("Assets/SAGARA/Blockout/DermagaV2/016_SteamPolish/Fonts/Nunito_SDF.asset");
#endif

            VisualElement docRoot = uiDoc.rootVisualElement;
            docRoot.pickingMode = PickingMode.Ignore;
            docRoot.StretchToParentSize();

            root = new VisualElement { name = "SagaraQuestCinematicRoot", pickingMode = PickingMode.Ignore };
            root.StretchToParentSize();
            root.style.display = DisplayStyle.None;
            docRoot.Add(root);

            barTop = MakeBar(true);
            barBottom = MakeBar(false);
            root.Add(barTop);
            root.Add(barBottom);

            // Soft feathered dark gradient scrim above the bottom bar so daytime drone captions read crisply over sunlit ground!
            var captionScrim = new VisualElement { pickingMode = PickingMode.Ignore };
            captionScrim.style.position = Position.Absolute;
            captionScrim.style.left = 0;
            captionScrim.style.right = 0;
            captionScrim.style.bottom = Length.Percent(5.0f);
            captionScrim.style.height = Length.Percent(24f);
            captionScrim.generateVisualContent += DrawCaptionScrim;
            root.Add(captionScrim);

            captionCard = new VisualElement { pickingMode = PickingMode.Ignore };
            captionCard.style.position = Position.Absolute;
            captionCard.style.left = Length.Percent(16f);
            captionCard.style.right = Length.Percent(16f);
            captionCard.style.bottom = Length.Percent(8.5f);
            captionCard.style.alignItems = Align.Center;
            captionCard.style.opacity = 0f;
            root.Add(captionCard);

            kickerLabel = new Label { pickingMode = PickingMode.Ignore };
            kickerLabel.style.fontSize = 14f;
            kickerLabel.style.letterSpacing = 2.6f;
            kickerLabel.style.color = new Color(1f, 0.87f, 0.50f, 1f);
            kickerLabel.style.marginBottom = 6;
            kickerLabel.style.textShadow = new TextShadow { offset = new Vector2(0, 2), blurRadius = 6, color = new Color(0, 0, 0, 0.9f) };
            if (displayFont) kickerLabel.style.unityFontDefinition = FontDefinition.FromSDFFont(displayFont);
            captionCard.Add(kickerLabel);

            captionLabel = new Label { pickingMode = PickingMode.Ignore };
            captionLabel.style.fontSize = 22f;
            captionLabel.style.color = new Color(1f, 0.985f, 0.95f, 1f);
            captionLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            captionLabel.style.whiteSpace = WhiteSpace.Normal;
            captionLabel.style.textShadow = new TextShadow { offset = new Vector2(0, 2), blurRadius = 7, color = new Color(0, 0, 0, 0.92f) };
            if (bodyFont) captionLabel.style.unityFontDefinition = FontDefinition.FromSDFFont(bodyFont);
            captionCard.Add(captionLabel);

            skipHint = new Label("Space / Esc · Lewati") { pickingMode = PickingMode.Ignore };
            skipHint.style.position = Position.Absolute;
            skipHint.style.right = 32;
            skipHint.style.bottom = Length.Percent(6.8f);
            skipHint.style.fontSize = 13f;
            skipHint.style.color = new Color(1f, 0.96f, 0.88f, 0.82f);
            skipHint.style.opacity = 0f;
            if (displayFont) skipHint.style.unityFontDefinition = FontDefinition.FromSDFFont(displayFont);
            root.Add(skipHint);
        }

        private static VisualElement MakeBar(bool top)
        {
            var bar = new VisualElement { pickingMode = PickingMode.Ignore };
            bar.style.position = Position.Absolute;
            bar.style.left = 0;
            bar.style.right = 0;
            bar.style.height = 0;
            bar.style.backgroundColor = new Color(0.03f, 0.02f, 0.03f, 0.96f);
            if (top) bar.style.top = 0; else bar.style.bottom = 0;
            return bar;
        }

        private static void DrawCaptionScrim(MeshGenerationContext ctx)
        {
            Rect r = ctx.visualElement.contentRect;
            if (r.width < 10f || r.height < 10f) return;
            var mesh = ctx.Allocate(6, 12);
            var top = new Color32(6, 10, 18, 0);
            var mid = new Color32(6, 10, 18, 120);
            var bot = new Color32(6, 10, 18, 204);
            float my = r.height * 0.45f;
            mesh.SetNextVertex(new Vertex { position = new Vector3(0f, 0f, Vertex.nearZ), tint = top });
            mesh.SetNextVertex(new Vertex { position = new Vector3(r.width, 0f, Vertex.nearZ), tint = top });
            mesh.SetNextVertex(new Vertex { position = new Vector3(0f, my, Vertex.nearZ), tint = mid });
            mesh.SetNextVertex(new Vertex { position = new Vector3(r.width, my, Vertex.nearZ), tint = mid });
            mesh.SetNextVertex(new Vertex { position = new Vector3(0f, r.height, Vertex.nearZ), tint = bot });
            mesh.SetNextVertex(new Vertex { position = new Vector3(r.width, r.height, Vertex.nearZ), tint = bot });
            mesh.SetNextIndex(0); mesh.SetNextIndex(1); mesh.SetNextIndex(3);
            mesh.SetNextIndex(0); mesh.SetNextIndex(3); mesh.SetNextIndex(2);
            mesh.SetNextIndex(2); mesh.SetNextIndex(3); mesh.SetNextIndex(5);
            mesh.SetNextIndex(2); mesh.SetNextIndex(5); mesh.SetNextIndex(4);
        }
    }
}
