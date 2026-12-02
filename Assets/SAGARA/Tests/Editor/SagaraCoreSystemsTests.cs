using System;
using NUnit.Framework;
using Sagara.DebugTools;
using Sagara.Dermaga.Fishing;
using Sagara.DermagaV2;
using Sagara.MainMenu;
using Sagara.UI;
using UnityEngine;

namespace Sagara.Tests.Editor
{
    public sealed class SagaraCoreSystemsTests
    {
        private const int AllDebris = (1 << DermagaIntroProgress.DebrisCount) - 1;
        private const int AllBranches = (1 << DermagaIntroProgress.BranchCount) - 1;
        private const int AllDockRepairs = (1 << DermagaIntroProgress.DockRepairCount) - 1;
        private const int AllMangroves = (1 << DermagaIntroProgress.MangroveCount) - 1;
        private const int AllCoralSupplies = (1 << DermagaIntroProgress.CoralSupplyCount) - 1;

        private string previousQuestLogJson;

        [SetUp]
        public void SetUp()
        {
            previousQuestLogJson = QuestLog.SerializeToJson();
            ClearQuestLogInMemory();
        }

        [TearDown]
        public void TearDown()
        {
            if (!string.IsNullOrEmpty(previousQuestLogJson))
            {
                QuestLog.TryLoadFromJson(previousQuestLogJson);
            }
            else
            {
                ClearQuestLogInMemory();
            }
        }

        private static void ClearQuestLogInMemory()
        {
            QuestLog.TryLoadFromJson("{\"schemaVersion\":1,\"quests\":[]}");
        }

        // =====================================================================
        // FISHING CONFIGURATION, RULES & ROUND
        // =====================================================================

        [Test]
        public void FishingConfiguration_DefaultInstance_IsValid()
        {
            var config = ScriptableObject.CreateInstance<FishingConfiguration>();
            try
            {
                Assert.IsTrue(config.IsValid);
                Assert.AreEqual(5, config.rarities.Length);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void FishingConfiguration_InvalidWeightsOrScore_ReturnsInvalid()
        {
            var config = ScriptableObject.CreateInstance<FishingConfiguration>();
            try
            {
                for (int i = 0; i < config.rarities.Length; i++)
                {
                    config.rarities[i].weight = 0f;
                }
                Assert.IsFalse(config.IsValid, "Zero total weight must be invalid.");

                config.rarities[0].weight = 10f;
                config.rarities[0].minimumScore = 105;
                Assert.IsFalse(config.IsValid, "Minimum score above 100 must be invalid.");

                config.rarities = new[] { config.rarities[0] };
                Assert.IsFalse(config.IsValid, "Rarity table with fewer than 5 entries must be invalid.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void FishingRules_Roll_IsDeterministicAndSkipsZeroWeights()
        {
            var config = ScriptableObject.CreateInstance<FishingConfiguration>();
            try
            {
                var rngA = new System.Random(808);
                var rngB = new System.Random(808);
                for (int i = 0; i < 25; i++)
                {
                    Assert.AreEqual(
                        FishingRules.Roll(rngA, config.rarities),
                        FishingRules.Roll(rngB, config.rarities));
                }

                var rareOnly = new[]
                {
                    new RaritySettings(FishRarity.Common, 0f, 50, Color.white),
                    new RaritySettings(FishRarity.Uncommon, 0f, 60, Color.green),
                    new RaritySettings(FishRarity.Rare, 15f, 70, Color.blue),
                    new RaritySettings(FishRarity.Epic, 0f, 80, Color.magenta),
                    new RaritySettings(FishRarity.Legendary, 0f, 90, Color.yellow),
                };

                var rng = new System.Random(42);
                for (int i = 0; i < 20; i++)
                {
                    Assert.AreEqual((int)FishRarity.Rare, FishingRules.Roll(rng, rareOnly));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void FishingRules_Roll_ThrowsOnNonPositiveTotalWeight()
        {
            var zeroWeights = new[]
            {
                new RaritySettings(FishRarity.Common, 0f, 50, Color.white),
                new RaritySettings(FishRarity.Uncommon, -5f, 60, Color.green),
            };

            Assert.Throws<ArgumentException>(() => FishingRules.Roll(new System.Random(1), zeroWeights));
        }

        [Test]
        public void FishingRules_SequenceAndSucceeds_BehaveDeterministically()
        {
            FishingDirection[] seqA = FishingRules.Sequence(new System.Random(1337));
            FishingDirection[] seqB = FishingRules.Sequence(new System.Random(1337));

            Assert.AreEqual(FishingRules.Slots, seqA.Length);
            CollectionAssert.AreEqual(seqA, seqB);

            Assert.IsTrue(FishingRules.Succeeds(70, 70));
            Assert.IsTrue(FishingRules.Succeeds(95, 70));
            Assert.IsFalse(FishingRules.Succeeds(69, 70));
        }

        [Test]
        public void FishingRound_ScoresHitsMissesAndLocksAfter20Slots()
        {
            FishingDirection[] sequence = FishingRules.Sequence(new System.Random(2026));
            var round = new FishingRound(sequence);

            for (int i = 0; i < 15; i++)
            {
                Assert.IsTrue(round.Consume(sequence[i]));
                Assert.AreEqual(1, round.outcomes[i]);
            }

            for (int i = 15; i < 20; i++)
            {
                FishingDirection wrong = (FishingDirection)(((int)sequence[i] + 1) % 4);
                Assert.IsFalse(round.Consume(wrong));
                Assert.AreEqual(-1, round.outcomes[i]);
            }

            Assert.IsTrue(round.Complete);
            Assert.AreEqual(20, round.Cursor);
            Assert.AreEqual(75, round.Score);

            // Extra inputs after completion are ignored cleanly.
            Assert.IsFalse(round.Consume(sequence[0]));
            Assert.AreEqual(20, round.Cursor);
            Assert.AreEqual(75, round.Score);

            var result = new FishingResult("ikan_kakap", FishRarity.Rare, round.Score, 70, "dock_spot_1");
            Assert.IsTrue(result.success);

            Assert.Throws<ArgumentException>(() => new FishingRound(new FishingDirection[19]));
            Assert.Throws<ArgumentException>(() => new FishingRound(null));
        }

        // =====================================================================
        // DERMAGA QUEST SAVE MIGRATION (v1 -> v2 -> v3 -> v4) & VALIDATION
        // =====================================================================

        [Test]
        public void DermagaSnapshot_UpgradesV1CleanBeachToV4()
        {
            var snap = new DermagaQuestSnapshot
            {
                schemaVersion = 1,
                phase = (int)DermagaQuestPhase.CleanBeach,
                trashMask = 0b001,
                branchMask = 0,
                repairMask = 0,
                mangroveMask = 0,
            };

            snap.Upgrade();

            Assert.AreEqual(DermagaQuestSnapshot.CurrentVersion, snap.schemaVersion);
            Assert.AreEqual((int)DermagaQuestPhase.CleanBeach, snap.phase);
            Assert.AreEqual(0b001, snap.trashMask);
            Assert.AreEqual(0, snap.coralSupplyMask);
            Assert.AreEqual(0, snap.festivalFishCaught);
            Assert.IsNotNull(snap.discoveredFish);
            Assert.IsNotNull(snap.discoveredCorals);
            Assert.IsTrue(snap.IsValid());
        }

        [Test]
        public void DermagaSnapshot_UpgradesV2PartialWoodToV4PrioritizingMangroves()
        {
            var snap = new DermagaQuestSnapshot
            {
                schemaVersion = 2,
                phase = (int)DermagaQuestPhase.CollectWood,
                trashMask = AllDebris,
                branchMask = 0b0011,
                repairMask = 0,
                mangroveMask = 0,
                coralSupplyMask = 0,
                discoveredFish = Array.Empty<string>(),
                discoveredCorals = Array.Empty<string>(),
            };

            snap.Upgrade();

            Assert.AreEqual(DermagaQuestSnapshot.CurrentVersion, snap.schemaVersion);
            Assert.AreEqual((int)DermagaQuestPhase.PlantMangroves, snap.phase);
            Assert.AreEqual((int)DermagaQuestPhase.CollectWood, snap.resumeAfterMangroves);
            Assert.AreEqual(0b0011, snap.branchMask);
            Assert.AreEqual(0, snap.festivalFishCaught);
            Assert.IsTrue(snap.IsValid());
        }

        [Test]
        public void DermagaSnapshot_UpgradesV2FishingUnlockedPreservingDiscoveries()
        {
            var snap = new DermagaQuestSnapshot
            {
                schemaVersion = 2,
                phase = (int)DermagaQuestPhase.FishingUnlocked,
                trashMask = AllDebris,
                branchMask = AllBranches,
                repairMask = AllDockRepairs,
                mangroveMask = 0,
                coralSupplyMask = 0,
                discoveredFish = new[] { "kakap_merah", "kerapu" },
                discoveredCorals = Array.Empty<string>(),
            };

            snap.Upgrade();

            Assert.AreEqual(DermagaQuestSnapshot.CurrentVersion, snap.schemaVersion);
            Assert.AreEqual((int)DermagaQuestPhase.PlantMangroves, snap.phase);
            Assert.AreEqual((int)DermagaQuestPhase.FishingUnlocked, snap.resumeAfterMangroves);
            CollectionAssert.AreEquivalent(new[] { "kakap_merah", "kerapu" }, snap.discoveredFish);
            Assert.IsTrue(snap.IsValid());
        }

        [Test]
        public void DermagaSnapshot_UpgradesV3CoralRestoredToV4()
        {
            var snap = new DermagaQuestSnapshot
            {
                schemaVersion = 3,
                phase = (int)DermagaQuestPhase.CoralRestored,
                trashMask = AllDebris,
                branchMask = AllBranches,
                repairMask = AllDockRepairs,
                mangroveMask = AllMangroves,
                coralSupplyMask = AllCoralSupplies,
                discoveredFish = new[] { "kakap_merah" },
                discoveredCorals = new[] { "karang_meja" },
            };

            snap.Upgrade();

            Assert.AreEqual(DermagaQuestSnapshot.CurrentVersion, snap.schemaVersion);
            Assert.AreEqual(0, snap.festivalFishCaught);
            Assert.IsTrue(snap.IsValid());
        }

        [Test]
        public void DermagaSnapshot_RejectsCorruptAndObsoleteStates()
        {
            var earlyTrash = new DermagaQuestSnapshot
            {
                schemaVersion = DermagaQuestSnapshot.CurrentVersion,
                phase = (int)DermagaQuestPhase.MeetPakDarma,
                trashMask = 1,
                branchMask = 0,
                repairMask = 0,
                mangroveMask = 0,
                coralSupplyMask = 0,
                festivalFishCaught = 0,
                discoveredFish = Array.Empty<string>(),
                discoveredCorals = Array.Empty<string>(),
            };
            Assert.IsFalse(earlyTrash.IsValid(), "Trash collected before CleanBeach must be rejected.");

            var obsoletePhase = new DermagaQuestSnapshot
            {
                schemaVersion = DermagaQuestSnapshot.CurrentVersion,
                phase = (int)DermagaQuestPhase.MangrovesComplete,
                trashMask = AllDebris,
                branchMask = AllBranches,
                repairMask = AllDockRepairs,
                mangroveMask = AllMangroves,
                coralSupplyMask = 0,
                festivalFishCaught = 0,
                discoveredFish = Array.Empty<string>(),
                discoveredCorals = Array.Empty<string>(),
            };
            Assert.IsFalse(obsoletePhase.IsValid(), "Obsolete MangrovesComplete phase must be rejected in v4.");

            var duplicateFish = new DermagaQuestSnapshot
            {
                schemaVersion = DermagaQuestSnapshot.CurrentVersion,
                phase = (int)DermagaQuestPhase.CatchFestivalFish,
                trashMask = AllDebris,
                branchMask = AllBranches,
                repairMask = AllDockRepairs,
                mangroveMask = AllMangroves,
                coralSupplyMask = AllCoralSupplies,
                festivalFishCaught = 1,
                discoveredFish = new[] { "kakap", "kakap" },
                discoveredCorals = new[] { "karang_meja" },
            };
            Assert.IsFalse(duplicateFish.IsValid(), "Duplicate discovery IDs must be rejected.");
        }

        [Test]
        public void DermagaSnapshot_IncludesDetectsMonotonicProgressAndRegression()
        {
            var earlier = new DermagaQuestSnapshot
            {
                schemaVersion = DermagaQuestSnapshot.CurrentVersion,
                phase = (int)DermagaQuestPhase.CleanBeach,
                trashMask = 0b001,
                branchMask = 0,
                repairMask = 0,
                mangroveMask = 0,
                coralSupplyMask = 0,
                festivalFishCaught = 0,
                discoveredFish = Array.Empty<string>(),
                discoveredCorals = Array.Empty<string>(),
            };

            var later = new DermagaQuestSnapshot
            {
                schemaVersion = DermagaQuestSnapshot.CurrentVersion,
                phase = (int)DermagaQuestPhase.ReportToPakDarma,
                trashMask = AllDebris,
                branchMask = 0,
                repairMask = 0,
                mangroveMask = 0,
                coralSupplyMask = 0,
                festivalFishCaught = 0,
                discoveredFish = Array.Empty<string>(),
                discoveredCorals = Array.Empty<string>(),
            };

            Assert.IsTrue(earlier.IsValid());
            Assert.IsTrue(later.IsValid());
            Assert.IsTrue(later.Includes(earlier));
            Assert.IsFalse(earlier.Includes(later));
        }

        // =====================================================================
        // QUESTLOG JSON PERSISTENCE (RUMAH DAN KEBUN + MAIN VILLAGE)
        // =====================================================================

        [Test]
        public void QuestLog_JsonRoundTrip_PreservesStatusesAndProgress()
        {
            QuestLog.Mulai(QuestLog.IdSambutan, QuestLog.JudulSambutan, QuestLog.TujuanSambutan, string.Empty, QuestLog.IdSambutan, 1);
            QuestLog.Selesaikan(QuestLog.IdSambutan);

            QuestLog.Mulai("BersihkanAlunAlun", "Bersihkan Alun-Alun", "Pungut sampah desa", "Lapor ke Bu Ratna", QuestLog.JenisSampah, 5);
            QuestLog.Laporkan(QuestLog.JenisSampah, 2);

            QuestLog.Mulai("KebunUntukDesa", "Kebun Untuk Desa", "Panen wortel", "Serahkan ke Bu Ratna", QuestLog.JenisPanen, 4);
            QuestLog.Laporkan(QuestLog.JenisPanen, 4);

            string json = QuestLog.SerializeToJson();
            ClearQuestLogInMemory();
            Assert.AreEqual(0, QuestLog.Semua.Count);

            bool restored = QuestLog.TryLoadFromJson(json);

            Assert.IsTrue(restored);
            Assert.AreEqual(3, QuestLog.Semua.Count);
            Assert.AreEqual(QuestStatus.Selesai, QuestLog.StatusDari(QuestLog.IdSambutan));

            QuestData sampah = QuestLog.Cari("BersihkanAlunAlun");
            Assert.IsNotNull(sampah);
            Assert.AreEqual(QuestStatus.Aktif, sampah.Status);
            Assert.AreEqual(2, sampah.Progres);
            Assert.AreEqual(5, sampah.Target);

            QuestData kebun = QuestLog.Cari("KebunUntukDesa");
            Assert.IsNotNull(kebun);
            Assert.AreEqual(QuestStatus.SiapDilaporkan, kebun.Status);
            Assert.AreEqual(4, kebun.Progres);
            Assert.IsTrue(QuestLog.KebunTerbuka);
        }

        [Test]
        public void QuestLog_TryLoadFromJson_RejectsCorruptPayloadWithoutClobberingState()
        {
            QuestLog.Mulai("BersihkanAlunAlun", "Bersihkan Alun-Alun", "Pungut sampah", "Lapor", QuestLog.JenisSampah, 5);

            Assert.IsFalse(QuestLog.TryLoadFromJson(string.Empty));
            Assert.IsFalse(QuestLog.TryLoadFromJson("{not-valid-json"));
            Assert.IsFalse(QuestLog.TryLoadFromJson("{\"schemaVersion\":99,\"quests\":[]}"));
            Assert.IsFalse(QuestLog.TryLoadFromJson(
                "{\"schemaVersion\":1,\"quests\":[{\"id\":\"dup\",\"target\":1,\"progres\":0,\"status\":1},{\"id\":\"dup\",\"target\":1,\"progres\":0,\"status\":1}]}"));
            Assert.IsFalse(QuestLog.TryLoadFromJson(
                "{\"schemaVersion\":1,\"quests\":[{\"id\":\"bad_status\",\"target\":1,\"progres\":0,\"status\":99}]}"));

            // Existing in-memory state remains intact after rejected payloads.
            Assert.AreEqual(1, QuestLog.Semua.Count);
            Assert.AreEqual(QuestStatus.Aktif, QuestLog.StatusDari("BersihkanAlunAlun"));
        }

        // =====================================================================
        // UI SPRING (SYMPLECTIC EULER DAMPED HARMONIC OSCILLATOR)
        // =====================================================================

        [Test]
        public void UiSpring_ConvergesSmoothlyToTarget()
        {
            var spring = new UiSpring(0f, stiffness: 360f, damping: 26f) { Target = 1f };

            for (int i = 0; i < 90; i++)
            {
                spring.Step(1f / 60f);
            }

            Assert.That(spring.Value, Is.EqualTo(1f).Within(0.002f));
            Assert.That(Mathf.Abs(spring.Velocity), Is.LessThan(0.02f));
        }

        [Test]
        public void UiSpring_SnapAndImpulse_UpdateStatePredictably()
        {
            var spring = new UiSpring(0f, stiffness: 300f, damping: 25f);
            spring.Snap(2.5f);
            Assert.AreEqual(2.5f, spring.Value);
            Assert.AreEqual(2.5f, spring.Target);
            Assert.AreEqual(0f, spring.Velocity);

            spring.Impulse(10f);
            Assert.AreEqual(10f, spring.Velocity);

            float next = spring.Step(1f / 60f);
            Assert.Greater(next, 2.5f, "Positive velocity impulse must move spring above resting target.");
        }

        [Test]
        public void UiSpring_LargeFrameHitch_RemainsFiniteAndStable()
        {
            var spring = new UiSpring(0f, stiffness: 560f, damping: 32f) { Target = 10f };

            for (int i = 0; i < 20; i++)
            {
                float v = spring.Step(2.0f); // extreme 2-second frame hitch (clamped to 0.033s)
                Assert.IsFalse(float.IsNaN(v) || float.IsInfinity(v), "Spring diverged under large dt.");
                Assert.That(Mathf.Abs(v), Is.LessThan(20f), "Spring overshoot exceeded stability bound.");
            }
        }

        [Test]
        public void UiSpring_NonPositiveDeltaTime_DoesNotMutateState()
        {
            var spring = new UiSpring(1f, stiffness: 360f, damping: 26f) { Target = 5f, Velocity = 3f };

            Assert.AreEqual(1f, spring.Step(0f));
            Assert.AreEqual(1f, spring.Step(-0.05f));
            Assert.AreEqual(3f, spring.Velocity);
        }

        // =====================================================================
        // WAYPOINT PROJECTION & L-INFINITY SCREEN BORDER CLAMPING
        // =====================================================================

        [Test]
        public void SagaraUiDrawing_OnscreenWaypoint_ReturnsCenteredOffset()
        {
            Vector2 dir = SagaraUiDrawing.ProjectWaypointDirection(
                viewportPoint: new Vector3(0.70f, 0.30f, 12f),
                cameraLocalOffset: new Vector3(4f, -3f, 12f),
                out bool offscreen);

            Assert.IsFalse(offscreen);
            Assert.That(dir.x, Is.EqualTo(0.20f).Within(1e-4f));
            Assert.That(dir.y, Is.EqualTo(0.20f).Within(1e-4f));
        }

        [Test]
        public void SagaraUiDrawing_OffscreenWaypoint_ClampsToLInfBorder()
        {
            const float hLim = 0.43f;
            const float vLim = 0.41f;

            Vector2 dir = SagaraUiDrawing.ProjectWaypointDirection(
                viewportPoint: new Vector3(1.40f, 0.65f, 8f),
                cameraLocalOffset: new Vector3(10f, 2f, 8f),
                out bool offscreen,
                horizontalLimit: hLim,
                verticalLimit: vLim);

            Assert.IsTrue(offscreen);
            Assert.That(Mathf.Abs(dir.x), Is.LessThanOrEqualTo(hLim + 1e-4f));
            Assert.That(Mathf.Abs(dir.y), Is.LessThanOrEqualTo(vLim + 1e-4f));
            Assert.That(
                Mathf.Max(Mathf.Abs(dir.x) / hLim, Mathf.Abs(dir.y) / vLim),
                Is.EqualTo(1f).Within(1e-3f),
                "Offscreen marker must lie exactly on the L-infinity border.");
        }

        [Test]
        public void SagaraUiDrawing_BehindCameraWaypoint_PreservesHorizontalDirectionWithoutFlip()
        {
            Vector2 dir = SagaraUiDrawing.ProjectWaypointDirection(
                viewportPoint: new Vector3(-0.8f, 0.5f, -5f), // negative Z behind camera
                cameraLocalOffset: new Vector3(6f, 0f, -5f),   // target is strictly to the camera's right
                out bool offscreen);

            Assert.IsTrue(offscreen);
            Assert.That(dir.x, Is.EqualTo(0.43f).Within(1e-3f), "Behind-camera target to the right must clamp to right edge.");
            Assert.That(dir.y, Is.EqualTo(0f).Within(1e-3f));
        }

        [Test]
        public void SagaraUiDrawing_ClampOffscreenDirectionLInf_ZeroVectorFallsBackCleanly()
        {
            Vector2 clamped = SagaraUiDrawing.ClampOffscreenDirectionLInf(Vector2.zero, 0.43f, 0.41f);

            Assert.IsFalse(float.IsNaN(clamped.x) || float.IsNaN(clamped.y));
            Assert.That(clamped.x, Is.EqualTo(0f).Within(1e-4f));
            Assert.That(clamped.y, Is.EqualTo(0.41f).Within(1e-4f));
        }

        // =====================================================================
        // QUEST SKIP MENU SNAPSHOT VALIDATION (ALL 17 DERMAGA PHASES + 2/3 FISH)
        // =====================================================================

        [Test]
        public void QuestSkipMenu_AllDermagaFlowSnapshots_AreValidAndMonotonic()
        {
            DermagaQuestSnapshot previous = null;
            foreach (DermagaQuestPhase phase in SagaraQuestSkipMenu.DermagaFlowOrder)
            {
                DermagaQuestSnapshot snap = SagaraQuestSkipMenu.BuildDermagaSnapshot(phase, 0);
                Assert.IsTrue(snap.IsValid(), $"Generated skip snapshot for phase {phase} failed IsValid().");

                if (previous != null)
                {
                    Assert.IsTrue(snap.Includes(previous), $"Phase {phase} must monotonically include previous phase {(DermagaQuestPhase)previous.phase}.");
                }
                previous = snap;
            }
        }

        [Test]
        public void QuestSkipMenu_FestivalFishPartialPreset_IsValidAndClamped()
        {
            DermagaQuestSnapshot twoOfThree = SagaraQuestSkipMenu.BuildDermagaSnapshot(DermagaQuestPhase.CatchFestivalFish, 2);
            Assert.IsTrue(twoOfThree.IsValid());
            Assert.AreEqual(2, twoOfThree.festivalFishCaught);

            DermagaQuestSnapshot overflow = SagaraQuestSkipMenu.BuildDermagaSnapshot(DermagaQuestPhase.CatchFestivalFish, 99);
            Assert.IsTrue(overflow.IsValid(), "Overflow festival fish count must clamp safely below FestivalFishCount.");
            Assert.AreEqual(DermagaIntroProgress.FestivalFishCount - 1, overflow.festivalFishCaught);
        }
    }
}
