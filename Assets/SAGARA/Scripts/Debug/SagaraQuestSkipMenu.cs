using System;
using Sagara.DermagaV2;
using Sagara.SceneTransitions;
using Sagara.UI;
using Sagara.Village.Festival;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Sagara.DebugTools
{
    /// <summary>
    /// Standalone, zero-scene-impact Quest Skip &amp; Chapter QA overlay for testing and demos.
    /// Completely dormant and invisible unless the user presses F9 (open/close panel) or F10 (skip current quest).
    /// Every jump writes a schema-validated JSON snapshot and cleanly reloads the target scene through
    /// <see cref="SagaraSceneTransition"/> so world state, NPC dialogues, cameras, and animations stay 100% synced.
    /// </summary>
    public sealed class SagaraQuestSkipMenu : MonoBehaviour
    {
        private const string SceneMainMenu = "Assets/SAGARA/Scenes/MainMenu.unity";
        private const string SceneRumahDanKebun = "Assets/SAGARA/Scenes/RumahDanKebun.unity";
        private const string SceneMainVillage = "Assets/SAGARA/Scenes/MainVillage.unity";
        private const string SceneDermaga = "Assets/SAGARA/Scenes/DermagaV2.unity";
        private const string SceneFestival = "Assets/SAGARA/Scenes/MainVillage_Festival.unity";

        private const int AllDebris = (1 << DermagaIntroProgress.DebrisCount) - 1;
        private const int AllBranches = (1 << DermagaIntroProgress.BranchCount) - 1;
        private const int AllDockRepairs = (1 << DermagaIntroProgress.DockRepairCount) - 1;
        private const int AllMangroves = (1 << DermagaIntroProgress.MangroveCount) - 1;
        private const int AllCoralSupplies = (1 << DermagaIntroProgress.CoralSupplyCount) - 1;

        internal static readonly DermagaQuestPhase[] DermagaFlowOrder =
        {
            DermagaQuestPhase.MeetPakDarma,
            DermagaQuestPhase.CleanBeach,
            DermagaQuestPhase.ReportToPakDarma,
            DermagaQuestPhase.PlantMangroves,
            DermagaQuestPhase.ReportMangroves,
            DermagaQuestPhase.CollectWood,
            DermagaQuestPhase.ReportWood,
            DermagaQuestPhase.RepairDock,
            DermagaQuestPhase.ReportDock,
            DermagaQuestPhase.FishingUnlocked,
            DermagaQuestPhase.CollectCoralSupplies,
            DermagaQuestPhase.ReportCoralSupplies,
            DermagaQuestPhase.BoardRestorationBoat,
            DermagaQuestPhase.CoralRestored,
            DermagaQuestPhase.CatchFestivalFish,
            DermagaQuestPhase.ReportFestivalFish,
            DermagaQuestPhase.GoToFestival,
        };

        private static readonly string[] DermagaPhaseLabels =
        {
            "01. Temui Pak Darma",
            "02. Bersihkan Pantai (0/3)",
            "03. Lapor Bersih Pantai",
            "04. Tanam Mangrove (0/4)",
            "05. Lapor Mangrove",
            "06. Kumpulkan Kayu (0/4)",
            "07. Lapor Kayu",
            "08. Perbaiki Dermaga (0/3)",
            "09. Lapor Dermaga",
            "10. Mancing Terbuka (Demo Fishing)",
            "11. Kumpul Bahan Karang (0/3)",
            "12. Lapor Bahan Karang",
            "13. Naik Perahu Ekspedisi Karang",
            "14. Terumbu Karang Pulih",
            "15. Tangkap Ikan Festival (0/3)",
            "16. Lapor Ikan Festival",
            "17. Berangkat ke Festival",
        };

        private static SagaraQuestSkipMenu instance;

        private bool panelOpen;
        private int activeTab;
        private Vector2 scrollPos;
        private string feedbackText;
        private float feedbackUntil;

        private GUIStyle panelStyle;
        private GUIStyle headerStyle;
        private GUIStyle subHeaderStyle;
        private GUIStyle buttonStyle;
        private GUIStyle accentButtonStyle;
        private GUIStyle tabActiveStyle;
        private GUIStyle tabIdleStyle;
        private GUIStyle badgeStyle;
        private Texture2D panelBgTex;
        private Texture2D btnBgTex;
        private Texture2D btnHoverTex;
        private Texture2D accentBgTex;
        private Texture2D accentHoverTex;
        private Texture2D tabActiveTex;
        private Texture2D tabIdleTex;

        public static bool IsPanelOpen => instance != null && instance.panelOpen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureSpawned()
        {
            if (instance != null) return;
            var go = new GameObject("Sagara_QuestSkipMenu");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<SagaraQuestSkipMenu>();
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
            DestroyTex(ref panelBgTex);
            DestroyTex(ref btnBgTex);
            DestroyTex(ref btnHoverTex);
            DestroyTex(ref accentBgTex);
            DestroyTex(ref accentHoverTex);
            DestroyTex(ref tabActiveTex);
            DestroyTex(ref tabIdleTex);
        }

        private static void DestroyTex(ref Texture2D tex)
        {
            if (tex != null)
            {
                Destroy(tex);
                tex = null;
            }
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (kb.f9Key.wasPressedThisFrame)
            {
                panelOpen = !panelOpen;
                if (panelOpen)
                {
                    SyncTabToActiveScene();
                    Cursor.visible = true;
                    Cursor.lockState = CursorLockMode.None;
                }
            }
            else if (kb.f10Key.wasPressedThisFrame && !SagaraSceneTransition.IsTransitioning)
            {
                SkipCurrentQuestToNext();
            }
        }

        private void SyncTabToActiveScene()
        {
            string sceneName = SceneManager.GetActiveScene().name;
            if (sceneName.IndexOf("Dermaga", StringComparison.OrdinalIgnoreCase) >= 0) activeTab = 1;
            else if (sceneName.IndexOf("Festival", StringComparison.OrdinalIgnoreCase) >= 0) activeTab = 2;
            else activeTab = 0;
        }

        // =====================================================================
        // VALIDATED SNAPSHOT FACTORY (SHARED WITH EDITMODE UNIT TESTS)
        // =====================================================================

        internal static DermagaQuestSnapshot BuildDermagaSnapshot(DermagaQuestPhase phase, int festivalFishCaught = 0)
        {
            if (phase == DermagaQuestPhase.MangrovesComplete)
            {
                phase = DermagaQuestPhase.FishingUnlocked;
            }

            int rank = DermagaQuestSnapshot.Order((int)phase);

            int trashMask = MaskForStage(AllDebris, rank, 1);
            int mangroveMask = MaskForStage(AllMangroves, rank, 3);
            int branchMask = MaskForStage(AllBranches, rank, 5);
            int repairMask = MaskForStage(AllDockRepairs, rank, 7);
            int coralSupplyMask = MaskForStage(AllCoralSupplies, rank, 11);

            int clampedFish;
            if (phase < DermagaQuestPhase.CatchFestivalFish)
            {
                clampedFish = 0;
            }
            else if (phase == DermagaQuestPhase.CatchFestivalFish)
            {
                clampedFish = Mathf.Clamp(festivalFishCaught, 0, DermagaIntroProgress.FestivalFishCount - 1);
            }
            else
            {
                clampedFish = DermagaIntroProgress.FestivalFishCount;
            }

            string[] fish = rank >= DermagaQuestSnapshot.Order((int)DermagaQuestPhase.FishingUnlocked)
                ? (clampedFish > 0 ? new[] { "kakap_merah", "kerapu" } : Array.Empty<string>())
                : Array.Empty<string>();

            string[] corals = phase >= DermagaQuestPhase.CoralRestored
                ? new[] { "branching_coral_observation", "plate_coral_observation" }
                : Array.Empty<string>();

            return new DermagaQuestSnapshot
            {
                schemaVersion = DermagaQuestSnapshot.CurrentVersion,
                phase = (int)phase,
                trashMask = trashMask,
                branchMask = branchMask,
                repairMask = repairMask,
                mangroveMask = mangroveMask,
                coralSupplyMask = coralSupplyMask,
                festivalFishCaught = clampedFish,
                resumeAfterMangroves = 0,
                discoveredFish = fish,
                discoveredCorals = corals,
            };
        }

        private static int MaskForStage(int fullMask, int currentRank, int collectingRank)
        {
            if (currentRank <= collectingRank) return 0;
            return fullMask;
        }

        // =====================================================================
        // ONE-CLICK "SKIP CURRENT QUEST -> NEXT" DISPATCHER
        // =====================================================================

        private void SkipCurrentQuestToNext()
        {
            string sceneName = SceneManager.GetActiveScene().name;

            if (sceneName.IndexOf("MainMenu", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                JumpVillageStage(0);
                return;
            }

            if (sceneName.IndexOf("RumahDanKebun", StringComparison.OrdinalIgnoreCase) >= 0
                || string.Equals(sceneName, "MainVillage", StringComparison.OrdinalIgnoreCase))
            {
                QuestStatus sambutan = QuestLog.StatusDari(QuestLog.IdSambutan);
                QuestStatus sampah = QuestLog.StatusDari("BersihkanAlunAlun");
                QuestStatus kebun = QuestLog.StatusDari("KebunUntukDesa");

                if (sambutan == QuestStatus.BelumDiambil)
                {
                    JumpVillageStage(1); // Temui Bu Ratna di MainVillage
                }
                else if (sampah == QuestStatus.BelumDiambil)
                {
                    JumpVillageStage(2); // Bersihkan Alun-Alun 0/5
                }
                else if (sampah == QuestStatus.Aktif)
                {
                    JumpVillageStage(3); // Bersihkan Alun-Alun 5/5 Siap Lapor
                }
                else if (sampah == QuestStatus.SiapDilaporkan || kebun == QuestStatus.BelumDiambil)
                {
                    JumpVillageStage(4); // Kebun Untuk Desa 0/20 (di RumahDanKebun)
                }
                else if (kebun == QuestStatus.Aktif)
                {
                    JumpVillageStage(5); // Kebun Untuk Desa 20/20 Siap Lapor Bu Ratna
                }
                else if (kebun == QuestStatus.SiapDilaporkan)
                {
                    JumpVillageStage(6); // Semua Quest Desa Selesai
                }
                else
                {
                    JumpDermagaPhase(DermagaQuestPhase.MeetPakDarma);
                }
                return;
            }

            if (sceneName.IndexOf("Dermaga", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                var progress = FindFirstObjectByType<DermagaIntroProgress>();
                DermagaQuestPhase current = progress != null ? progress.Phase : DermagaQuestPhase.MeetPakDarma;
                int idx = Array.IndexOf(DermagaFlowOrder, current);
                if (idx < 0)
                {
                    JumpDermagaPhase(DermagaQuestPhase.MeetPakDarma);
                }
                else if (idx + 1 < DermagaFlowOrder.Length)
                {
                    JumpDermagaPhase(DermagaFlowOrder[idx + 1]);
                }
                else
                {
                    JumpFestivalStage(FestivalStage.MalamPenuhKebahagiaan);
                }
                return;
            }

            if (sceneName.IndexOf("Festival", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                var flow = FestivalFlowController.Active;
                FestivalStage cur = flow != null ? flow.CurrentStage : FestivalStage.MalamPenuhKebahagiaan;
                switch (cur)
                {
                    case FestivalStage.MalamPenuhKebahagiaan:
                        JumpFestivalStage(FestivalStage.BakarIkanPakDarma);
                        break;
                    case FestivalStage.SambutanBuRatna:
                        JumpFestivalStage(FestivalStage.BakarIkanPakDarma);
                        break;
                    case FestivalStage.BakarIkanPakDarma:
                        JumpFestivalStage(FestivalStage.HidanganDanMinuman);
                        break;
                    case FestivalStage.HidanganDanMinuman:
                        JumpFestivalStage(FestivalStage.GabungMejaMakan);
                        break;
                    case FestivalStage.GabungMejaMakan:
                        JumpFestivalStage(FestivalStage.SebuahAwalBaru);
                        break;
                    case FestivalStage.MalamKebersamaan:
                        JumpFestivalStage(FestivalStage.SebuahAwalBaru);
                        break;
                    case FestivalStage.SebuahAwalBaru:
                        JumpFestivalStage(FestivalStage.EndingDanKredit);
                        break;
                    default:
                        JumpToMainMenuReset();
                        break;
                }
            }
        }

        // =====================================================================
        // SAFE SNAPSHOT + RELOAD JUMP ACTIONS
        // =====================================================================

        private void JumpVillageStage(int stageIndex)
        {
            if (SagaraSceneTransition.IsTransitioning) return;

            FestivalFlowController.PendingDemoStage = null;
            CoastalSceneCrossing.ResetTransfer();
            QuestLog.ResetUntukPermainanBaru();
            DermagaQuestSave.ResetProgressForNewAdventure();
            DermagaOpeningDroneCinematic.ResetForNewAdventure();
            SagaraQuestCinematicDirector.ResetForNewAdventure();

            string targetScene = SceneMainVillage;
            string spawnId = null;
            string label = "Desa & Kebun";

            switch (stageIndex)
            {
                case 0: // Fresh RumahDanKebun intro
                    targetScene = SceneRumahDanKebun;
                    label = "Intro Rumah & Kebun (Fresh)";
                    break;
                case 1: // Sambutan aktif -> MainVillage
                    QuestLog.Mulai(QuestLog.IdSambutan, QuestLog.JudulSambutan, QuestLog.TujuanSambutan, string.Empty, QuestLog.IdSambutan, 1);
                    targetScene = SceneMainVillage;
                    label = "MainVillage: Temui Bu Ratna";
                    break;
                case 2: // BersihkanAlunAlun 0/5 Aktif
                    SeedWelcomeCompleted();
                    QuestLog.Mulai("BersihkanAlunAlun", "Wajah Baru Lembayung",
                        "Kumpulkan sampah yang berserakan di sekitar desa.", "Kembali ke Bu Ratna di Balai Desa.",
                        QuestLog.JenisSampah, 5);
                    targetScene = SceneMainVillage;
                    label = "MainVillage: Bersihkan Alun-Alun (0/5)";
                    break;
                case 3: // BersihkanAlunAlun 5/5 SiapDilaporkan
                    SeedWelcomeCompleted();
                    QuestLog.Mulai("BersihkanAlunAlun", "Wajah Baru Lembayung",
                        "Kumpulkan sampah yang berserakan di sekitar desa.", "Kembali ke Bu Ratna di Balai Desa.",
                        QuestLog.JenisSampah, 5);
                    QuestLog.Laporkan(QuestLog.JenisSampah, 5);
                    targetScene = SceneMainVillage;
                    label = "MainVillage: Alun-Alun Beres (Siap Lapor)";
                    break;
                case 4: // KebunUntukDesa 0/20 di RumahDanKebun
                    SeedWelcomeAndTrashCompleted();
                    QuestLog.Mulai("KebunUntukDesa", "Panen Pertama",
                        "Tanam, siram, lalu panen wortel di kebun dekat rumah.", "Kembali ke Bu Ratna di Balai Desa.",
                        QuestLog.JenisPanen, 20);
                    targetScene = SceneRumahDanKebun;
                    spawnId = "FromVillage";
                    label = "RumahDanKebun: Panen Wortel (0/20)";
                    break;
                case 5: // KebunUntukDesa 20/20 SiapDilaporkan di MainVillage
                    SeedWelcomeAndTrashCompleted();
                    QuestLog.Mulai("KebunUntukDesa", "Panen Pertama",
                        "Tanam, siram, lalu panen wortel di kebun dekat rumah.", "Kembali ke Bu Ratna di Balai Desa.",
                        QuestLog.JenisPanen, 20);
                    QuestLog.Laporkan(QuestLog.JenisPanen, 20);
                    targetScene = SceneMainVillage;
                    label = "MainVillage: Panen Beres (Siap Lapor)";
                    break;
                default: // Semua quest desa selesai
                    SeedAllVillageQuestsCompleted();
                    targetScene = SceneMainVillage;
                    label = "MainVillage: Semua Quest Desa Selesai";
                    break;
            }

            panelOpen = false;
            ShowFeedback("Lompat ke: " + label);
            SagaraSceneTransition.LoadScene(targetScene, minLoadingSeconds: 0.6f, onBeforeReveal: null, spawnId: spawnId);
        }

        private void JumpDermagaPhase(DermagaQuestPhase phase, int festivalFishCaught = 0)
        {
            if (SagaraSceneTransition.IsTransitioning) return;

            FestivalFlowController.PendingDemoStage = null;
            CoastalSceneCrossing.ResetTransfer();
            SeedAllVillageQuestsCompleted();

            DermagaQuestSnapshot snap = BuildDermagaSnapshot(phase, festivalFishCaught);
            if (!DermagaQuestSave.WritePresetSnapshot(snap))
            {
                ShowFeedback("Gagal menulis snapshot Dermaga!");
                return;
            }

            panelOpen = false;
            string extra = phase == DermagaQuestPhase.CatchFestivalFish && festivalFishCaught > 0
                ? $" ({festivalFishCaught}/{DermagaIntroProgress.FestivalFishCount})"
                : string.Empty;
            ShowFeedback($"Lompat Dermaga: {phase}{extra}");
            SagaraSceneTransition.LoadScene(SceneDermaga, minLoadingSeconds: 0.6f);
        }

        private void JumpFestivalStage(FestivalStage stage)
        {
            if (SagaraSceneTransition.IsTransitioning) return;

            CoastalSceneCrossing.ResetTransfer();
            SeedAllVillageQuestsCompleted();
            DermagaQuestSave.WritePresetSnapshot(BuildDermagaSnapshot(DermagaQuestPhase.GoToFestival));
            FestivalFlowController.PendingDemoStage = stage;

            panelOpen = false;
            ShowFeedback("Lompat Festival: " + stage);
            SagaraSceneTransition.LoadScene(SceneFestival, minLoadingSeconds: 0.6f);
        }

        private void JumpToMainMenuReset()
        {
            if (SagaraSceneTransition.IsTransitioning) return;

            FestivalFlowController.PendingDemoStage = null;
            CoastalSceneCrossing.ResetTransfer();
            QuestLog.ResetUntukPermainanBaru();
            DermagaQuestSave.ResetProgressForNewAdventure();
            DermagaOpeningDroneCinematic.ResetForNewAdventure();
            SagaraQuestCinematicDirector.ResetForNewAdventure();

            panelOpen = false;
            ShowFeedback("Reset total & kembali ke Main Menu");
            SagaraSceneTransition.LoadScene(SceneMainMenu, minLoadingSeconds: 0.6f);
        }

        private static void SeedWelcomeCompleted()
        {
            QuestLog.Mulai(QuestLog.IdSambutan, QuestLog.JudulSambutan, QuestLog.TujuanSambutan, string.Empty, QuestLog.IdSambutan, 1);
            QuestLog.Selesaikan(QuestLog.IdSambutan);
        }

        private static void SeedWelcomeAndTrashCompleted()
        {
            SeedWelcomeCompleted();
            QuestLog.Mulai("BersihkanAlunAlun", "Wajah Baru Lembayung",
                "Kumpulkan sampah yang berserakan di sekitar desa.", "Kembali ke Bu Ratna di Balai Desa.",
                QuestLog.JenisSampah, 5);
            QuestLog.Selesaikan("BersihkanAlunAlun");
        }

        private static void SeedAllVillageQuestsCompleted()
        {
            QuestLog.ResetUntukPermainanBaru();
            SeedWelcomeAndTrashCompleted();
            QuestLog.Mulai("KebunUntukDesa", "Panen Pertama",
                "Tanam, siram, lalu panen wortel di kebun dekat rumah.", "Kembali ke Bu Ratna di Balai Desa.",
                QuestLog.JenisPanen, 20);
            QuestLog.Selesaikan("KebunUntukDesa");
        }

        private void ShowFeedback(string text)
        {
            feedbackText = text;
            feedbackUntil = Time.unscaledTime + 3.2f;
        }

        private string GetLiveStatusText()
        {
            string scene = SceneManager.GetActiveScene().name;
            if (scene.IndexOf("Dermaga", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                var p = FindFirstObjectByType<DermagaIntroProgress>();
                return p != null ? $"Scene: {scene}  |  Phase: {p.Phase}" : $"Scene: {scene}";
            }

            if (scene.IndexOf("Festival", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                var f = FestivalFlowController.Active;
                return f != null ? $"Scene: {scene}  |  Stage: {f.CurrentStage}" : $"Scene: {scene}";
            }

            QuestData q = QuestLog.QuestBerjalan;
            string qText = q != null ? $"{q.Judul} ({q.Progres}/{q.Target} · {q.Status})" : "Tidak ada quest aktif";
            return $"Scene: {scene}  |  {qText}";
        }

        // =====================================================================
        // SELF-CONTAINED IMGUI OVERLAY (ZERO SCENE / ASSET DEPENDENCIES)
        // =====================================================================

        private void EnsureStyles()
        {
            if (panelStyle != null) return;

            panelBgTex = MakeSolid(new Color(0.08f, 0.13f, 0.17f, 0.94f));
            btnBgTex = MakeSolid(new Color(0.16f, 0.24f, 0.30f, 0.96f));
            btnHoverTex = MakeSolid(new Color(0.24f, 0.36f, 0.44f, 1f));
            accentBgTex = MakeSolid(new Color(0.18f, 0.56f, 0.44f, 1f));
            accentHoverTex = MakeSolid(new Color(0.24f, 0.68f, 0.54f, 1f));
            tabActiveTex = MakeSolid(new Color(0.76f, 0.46f, 0.20f, 1f));
            tabIdleTex = MakeSolid(new Color(0.13f, 0.19f, 0.24f, 0.96f));

            panelStyle = new GUIStyle(GUI.skin.box)
            {
                padding = new RectOffset(14, 14, 12, 12),
            };
            panelStyle.normal.background = panelBgTex;

            headerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
            };
            headerStyle.normal.textColor = new Color(1f, 0.91f, 0.64f);

            subHeaderStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                wordWrap = true,
            };
            subHeaderStyle.normal.textColor = new Color(0.84f, 0.92f, 0.95f);

            buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 13,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(10, 10, 6, 6),
                margin = new RectOffset(0, 0, 3, 3),
            };
            buttonStyle.normal.background = btnBgTex;
            buttonStyle.normal.textColor = Color.white;
            buttonStyle.hover.background = btnHoverTex;
            buttonStyle.hover.textColor = Color.white;
            buttonStyle.active.background = btnHoverTex;
            buttonStyle.active.textColor = Color.white;

            accentButtonStyle = new GUIStyle(buttonStyle)
            {
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(10, 10, 8, 8),
            };
            accentButtonStyle.normal.background = accentBgTex;
            accentButtonStyle.hover.background = accentHoverTex;
            accentButtonStyle.active.background = accentHoverTex;

            tabActiveStyle = new GUIStyle(buttonStyle)
            {
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
            };
            tabActiveStyle.normal.background = tabActiveTex;
            tabActiveStyle.hover.background = tabActiveTex;

            tabIdleStyle = new GUIStyle(buttonStyle)
            {
                alignment = TextAnchor.MiddleCenter,
            };
            tabIdleStyle.normal.background = tabIdleTex;

            badgeStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(12, 12, 6, 6),
            };
            badgeStyle.normal.background = panelBgTex;
            badgeStyle.normal.textColor = new Color(0.98f, 0.88f, 0.52f);
        }

        private static Texture2D MakeSolid(Color col)
        {
            var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            tex.SetPixel(0, 0, col);
            tex.Apply();
            return tex;
        }

        private void OnGUI()
        {
            bool showToast = !string.IsNullOrEmpty(feedbackText) && Time.unscaledTime < feedbackUntil;
            if (!panelOpen && !showToast) return;

            EnsureStyles();
            GUI.depth = -1000;

            if (showToast && !panelOpen)
            {
                Rect toastRect = new Rect((Screen.width - 380f) * 0.5f, 18f, 380f, 34f);
                GUI.Box(toastRect, feedbackText, badgeStyle);
            }

            if (!panelOpen) return;

            float width = Mathf.Min(430f, Screen.width - 28f);
            float height = Mathf.Min(590f, Screen.height - 28f);
            Rect rect = new Rect(14f, 14f, width, height);

            GUILayout.BeginArea(rect, panelStyle);

            GUILayout.BeginHorizontal();
            GUILayout.Label("SAGARA · Quest Skip & QA Menu", headerStyle);
            if (GUILayout.Button("Tutup [F9]", tabIdleStyle, GUILayout.Width(90f), GUILayout.Height(24f)))
            {
                panelOpen = false;
            }
            GUILayout.EndHorizontal();

            GUILayout.Label(GetLiveStatusText(), subHeaderStyle);
            GUILayout.Space(6f);

            if (GUILayout.Button("[F10] Skip Quest Sekarang  ->  Tahap Berikutnya", accentButtonStyle, GUILayout.Height(34f)))
            {
                SkipCurrentQuestToNext();
            }

            GUILayout.Space(8f);
            GUILayout.BeginHorizontal();
            string[] tabs = { "Desa & Kebun", "Dermaga (17)", "Festival (7)", "Reset" };
            for (int i = 0; i < tabs.Length; i++)
            {
                if (GUILayout.Button(tabs[i], activeTab == i ? tabActiveStyle : tabIdleStyle, GUILayout.Height(28f)))
                {
                    activeTab = i;
                    scrollPos = Vector2.zero;
                }
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(6f);

            scrollPos = GUILayout.BeginScrollView(scrollPos);
            switch (activeTab)
            {
                case 0: DrawVillageTab(); break;
                case 1: DrawDermagaTab(); break;
                case 2: DrawFestivalTab(); break;
                default: DrawResetTab(); break;
            }
            GUILayout.EndScrollView();

            GUILayout.Space(4f);
            GUILayout.Label("Shortcut: F9 buka/tutup menu  ·  F10 skip 1 tahap (reload scene bersih)", subHeaderStyle);
            GUILayout.EndArea();
        }

        private void DrawVillageTab()
        {
            if (GUILayout.Button("01. Rumah & Kebun — Intro Fresh (Surat Pembuka)", buttonStyle)) JumpVillageStage(0);
            if (GUILayout.Button("02. Main Village — Temui Bu Ratna (Selamat Datang)", buttonStyle)) JumpVillageStage(1);
            if (GUILayout.Button("03. Main Village — Bersihkan Alun-Alun (0/5)", buttonStyle)) JumpVillageStage(2);
            if (GUILayout.Button("04. Main Village — Alun-Alun Beres (5/5 Siap Lapor)", buttonStyle)) JumpVillageStage(3);
            if (GUILayout.Button("05. Rumah & Kebun — Panen Wortel (0/20 Kebun Terbuka)", buttonStyle)) JumpVillageStage(4);
            if (GUILayout.Button("06. Main Village — Panen Beres (20/20 Siap Lapor)", buttonStyle)) JumpVillageStage(5);
            if (GUILayout.Button("07. Main Village — Semua Quest Desa Selesai (Ke Dermaga)", buttonStyle)) JumpVillageStage(6);
        }

        private void DrawDermagaTab()
        {
            for (int i = 0; i < DermagaFlowOrder.Length; i++)
            {
                DermagaQuestPhase phase = DermagaFlowOrder[i];
                if (GUILayout.Button(DermagaPhaseLabels[i], buttonStyle))
                {
                    JumpDermagaPhase(phase, 0);
                }

                if (phase == DermagaQuestPhase.CatchFestivalFish)
                {
                    if (GUILayout.Button("15b. Tangkap Ikan Festival (2/3 — Tinggal 1 Ikan!)", buttonStyle))
                    {
                        JumpDermagaPhase(DermagaQuestPhase.CatchFestivalFish, 2);
                    }
                }
            }
        }

        private void DrawFestivalTab()
        {
            if (GUILayout.Button("01. Tiba di Festival (Temui Bu Ratna)", buttonStyle)) JumpFestivalStage(FestivalStage.MalamPenuhKebahagiaan);
            if (GUILayout.Button("02. Langsung Pidato Pembuka Bu Ratna", buttonStyle)) JumpFestivalStage(FestivalStage.SambutanBuRatna);
            if (GUILayout.Button("03. Bakar Ikan Bersama Pak Darma", buttonStyle)) JumpFestivalStage(FestivalStage.BakarIkanPakDarma);
            if (GUILayout.Button("04. Ambil Es Kelapa Muda (Lapak Kanan)", buttonStyle)) JumpFestivalStage(FestivalStage.HidanganDanMinuman);
            if (GUILayout.Button("05. Gabung Meja Makan Selatan", buttonStyle)) JumpFestivalStage(FestivalStage.GabungMejaMakan);
            if (GUILayout.Button("06. Langsung Malam Kebersamaan (Cutscene)", buttonStyle)) JumpFestivalStage(FestivalStage.MalamKebersamaan);
            if (GUILayout.Button("07. Pidato Penutup (Temui Bu Ratna di Teras)", buttonStyle)) JumpFestivalStage(FestivalStage.SebuahAwalBaru);
            if (GUILayout.Button("08. Langsung Drone Ending & Kredit 3D", buttonStyle)) JumpFestivalStage(FestivalStage.EndingDanKredit);
        }

        private void DrawResetTab()
        {
            if (GUILayout.Button("Reset Semua Progress & Kembali ke Main Menu", accentButtonStyle, GUILayout.Height(34f)))
            {
                JumpToMainMenuReset();
            }
            GUILayout.Space(6f);
            if (GUILayout.Button("Reset Semua Progress & Mulai RumahDanKebun Fresh", buttonStyle))
            {
                JumpVillageStage(0);
            }
        }
    }
}
