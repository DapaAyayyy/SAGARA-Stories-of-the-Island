using System;
using System.Collections;
using Sagara.DermagaV2;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;
using UIImage = UnityEngine.UIElements.Image;

namespace Sagara.Village.Festival
{
    public sealed partial class FestivalFlowController
    {
        // =====================================================================
        // TAHAP 2 — SAMBUTAN PEMBUKA BU RATNA (CINEMATIC DIALOGUE)
        // =====================================================================

        private IEnumerator RunOpeningSpeechSequence()
        {
            BeginSequence();
            StageVerandaForSpeech();
            StageCrowdForSpeech(instant: false);
            yield return new WaitForSecondsRealtime(0.25f);

            MoveCamera(new Vector3(-1.35f, 11.4f, 5.2f), new Vector3(0.05f, 1.85f, 16.5f), orthoSize: 4.35f, duration: 1.45f);
            yield return ShowBars(4.8f, 0f, 0.55f);

            PlayActorAnim(buRatnaAnimator, "Talk", 0.78f);
            PlayActorAnim(mcAnimator, "Idle", 1.0f);

            var lines = new (string speaker, Color col, Texture2D tex, string text, int shot, bool clap, bool sparkles)[]
            {
                ("Bu Ratna · Kepala Desa", BuRatnaPink, buRatnaSenang,
                    "Selamat malam, warga Desa Lembayung tercinta! Akhirnya, malam Festival Bahari yang kita nantikan tiba juga.",
                    0, false, false),
                ("Bu Ratna · Kepala Desa", BuRatnaPink, buRatnaRamah,
                    "Beberapa waktu lalu, badai hampir memadamkan sinar desa, kebun, dermaga, hingga terumbu karang di pesisir kita.",
                    1, false, false),
                ("Bu Ratna · Kepala Desa", BuRatnaPink, buRatnaBangga,
                    "Namun berkat gotong royong kita semua—dan kerja keras Sagara yang pulang merawat pulau ini sepenuh hati—Lembayung kembali bersinar!",
                    2, true, true),
                ("Bu Ratna · Kepala Desa", BuRatnaPink, buRatnaSenang,
                    "Malam ini, mari kita rayakan kebersamaan! Ikan bakar segar Pak Darma sudah siap di sisi kiri alun-alun, dan minuman dingin menunggu di sisi kanan.",
                    3, true, false),
                ("Bu Ratna · Kepala Desa", BuRatnaPink, buRatnaRamah,
                    "Ayo, Sagara—bantu Pak Darma membakar ikan dulu, lalu kita nikmati hidangan malam hangat bersama seluruh warga!",
                    0, false, false),
            };

            yield return ShowCinematicSpeechLines(lines);

            SetAllCrowdClapping(false);
            PlayActorAnim(buRatnaAnimator, "Idle", 1.0f);
            yield return ShowBars(0f, 0f, 0.45f);

            StageCrowdForFestivalActivities(instant: false);
            PlacePlayer(new Vector3(0.0f, GroundY, 13.4f), 180f);
            CurrentStage = FestivalStage.BakarIkanPakDarma;
            EndSequence(restoreCamera: true);

            if (villageHud)
            {
                villageHud.ShowNotice("Sambutan selesai! Bantu Pak Darma membakar ikan di sisi kiri alun-alun.", 4.2f);
            }
        }

        // =====================================================================
        // TAHAP 3 — BAKAR IKAN BERSAMA PAK DARMA (NORMAL DIALOGUE + CLAY MINIGAME)
        // =====================================================================

        private IEnumerator RunGrillStageSequence()
        {
            BeginSequence();
            Vector3 gPos = grillStation ? grillStation.position : new Vector3(-8.5f, GroundY, 0.4f);

            PlacePlayer(gPos + new Vector3(1.55f, 0f, -0.55f), 285f);
            if (pakDarmaTransform)
            {
                var agent = pakDarmaTransform.GetComponent<FestivalCrowdAgent>();
                if (agent) agent.CommandStage(gPos + new Vector3(1.55f, 0f, 0.72f), 255f, CrowdActivity.TendStall, instant: true);
            }

            // Kamera fokus hangat ke lapak panggangan (tanpa letterbox sinematik karena ini dialog & aktivitas normal!)
            MoveCamera(gPos + new Vector3(5.4f, 6.0f, -5.8f), gPos + new Vector3(0.30f, 1.15f, 0.05f), orthoSize: 3.75f, duration: 1.0f);
            yield return new WaitForSecondsRealtime(0.22f);

            // STYLE A: Normal Dialogue (Panel Krem Dermaga + PakDarma-Nameplate + Potret Terjangkar Rapi!)
            var intro = new (string name, string role, Texture2D tagTex, Color tagFallback, Color outlineCol, Texture2D portrait, string text)[]
            {
                ("Pak Darma", "Nelayan Pesisir", normalPakDarmaNameTagTex, new Color(0.14f, 0.34f, 0.48f), new Color(0.06f, 0.16f, 0.26f),
                    pakDarmaHappy,
                    "Wah, akhirnya kamu mampir juga, Nak! Tiga ekor ikan segar tangkapan dermaga tadi baru saja kutaruh di atas bara."),
                ("Pak Darma", "Nelayan Pesisir", normalPakDarmaNameTagTex, new Color(0.14f, 0.34f, 0.48f), new Color(0.06f, 0.16f, 0.26f),
                    pakDarmaNeutral ? pakDarmaNeutral : pakDarmaHappy,
                    "Ayo bantu aku membaliknya tepat saat penanda berada di zona bara keemasan—biar matang merata dan harum semerbak!"),
            };
            yield return ShowNormalDialogueLines(intro);

            // Jalankan aktivitas interaktif bakar ikan dengan UI kayu-arang gelap hangat yang diperhalus (mekanik 100% dipertahankan!)
            bool done = false;
            yield return grillActivity.RunGrillSequence(grillStation, playerMovement ? playerMovement.transform : null, mcAnimator, () => done = true);
            while (!done) yield return null;

            var outro = new (string name, string role, Texture2D tagTex, Color tagFallback, Color outlineCol, Texture2D portrait, string text)[]
            {
                ("Pak Darma", "Nelayan Pesisir", normalPakDarmaNameTagTex, new Color(0.14f, 0.34f, 0.48f), new Color(0.06f, 0.16f, 0.26f),
                    pakDarmaHappy,
                    "Mantap sekali! Aromanya sampai ke Balai Desa! Sekarang ambil Es Kelapa Muda segar di lapak Bu Sari di sisi kanan, ya!"),
            };
            yield return ShowNormalDialogueLines(outro);

            PlayActorAnim(mcAnimator, "Idle", 1.0f);
            PlacePlayer(gPos + new Vector3(2.35f, 0f, -0.3f), 90f);
            CurrentStage = FestivalStage.HidanganDanMinuman;
            EndSequence(restoreCamera: true);

            if (villageHud)
            {
                villageHud.ShowNotice("Ikan bakar matang sempurna! Ambil Es Kelapa Muda di sisi kanan alun-alun.", 4.2f);
            }
        }

        // =====================================================================
        // TAHAP 4 — HIDANGAN & MINUMAN (NORMAL DIALOGUE)
        // =====================================================================

        private IEnumerator RunDrinkPickupSequence()
        {
            BeginSequence();
            Vector3 dPos = drinkStation ? drinkStation.position : new Vector3(8.5f, GroundY, 0.4f);

            PlacePlayer(dPos + new Vector3(-1.65f, 0f, -0.25f), 82f);
            if (buSariTransform)
            {
                var agent = buSariTransform.GetComponent<FestivalCrowdAgent>();
                if (agent) agent.CommandStage(dPos + new Vector3(-1.55f, 0f, 0.85f), 110f, CrowdActivity.TendStall, instant: true);
            }

            MoveCamera(dPos + new Vector3(-5.4f, 6.0f, -5.8f), dPos + new Vector3(-0.30f, 1.15f, 0.05f), orthoSize: 3.75f, duration: 0.95f);
            yield return new WaitForSecondsRealtime(0.20f);

            // STYLE A: Normal Dialogue (tanpa letterbox sinematik, dengan potret 2D asli Bu Sari!)
            var lines = new (string name, string role, Texture2D tagTex, Color tagFallback, Color outlineCol, Texture2D portrait, string text)[]
            {
                ("Bu Sari", "Warga Desa", normalBuRatnaNameTagTex, new Color(0.76f, 0.34f, 0.28f), new Color(0.42f, 0.14f, 0.10f),
                    buSariHappy ? buSariHappy : buSariNeutral,
                    "Ini dia Es Kelapa Muda segar khusus untuk pahlawan Desa Lembayung! Dingin dan manis, pas sekali menemani ikan bakar hangat Pak Darma."),
                ("Sagara", "Pendatang yang Pulang", normalPakDarmaNameTagTex, new Color(0.18f, 0.42f, 0.48f), new Color(0.08f, 0.20f, 0.26f),
                    mcHappy,
                    "Terima kasih banyak, Bu Sari! Baunya segar sekali—aku langsung bawa ke meja makan selatan bersama warga!"),
            };
            PlayActorAnim(mcAnimator, "Talk", 1.0f);
            yield return ShowNormalDialogueLines(lines);

            DermagaUiAudio.PlayClingSparkle(1.06f);
            PlayActorAnim(mcAnimator, "Idle", 1.0f);
            PlacePlayer(dPos + new Vector3(-2.35f, 0f, -0.4f), 220f);
            CurrentStage = FestivalStage.GabungMejaMakan;
            EndSequence(restoreCamera: true);

            if (villageHud)
            {
                villageHud.ShowNotice("Es Kelapa Muda diambil! Gabung bersama warga di meja makan selatan.", 4.2f);
            }
        }

        // =====================================================================
        // TAHAP 5 — MALAM KEBERSAMAAN (SINEMATIK 3D IN-ENGINE HIDUP)
        // =====================================================================

        private IEnumerator RunMalamKebersamaanSequence()
        {
            BeginSequence();
            SpawnCelebrationSparkles();

            StageCrowdForCelebration();
            yield return ShowBars(5.5f, 5.5f, 0.65f);

            Show(captionStage, true);
            captionStage.style.opacity = 0f;

            Vector3 dPos = diningArea ? diningArea.position : new Vector3(-0.6f, GroundY, -8.3f);
            Vector3 gPos = grillStation ? grillStation.position : new Vector3(-8.5f, GroundY, 0.4f);
            Vector3 bPos = drinkStation ? drinkStation.position : new Vector3(8.5f, GroundY, 0.4f);

            var shots = new (Vector3 startPos, Vector3 endPos, Vector3 lookA, Vector3 lookB, float fov, float dur, string eyebrow, string body)[]
            {
                (
                    dPos + new Vector3(-8.5f, 4.8f, -8.2f),
                    dPos + new Vector3(6.8f, 5.4f, -8.8f),
                    dPos + new Vector3(-2.4f, 1.1f, 0.2f),
                    dPos + new Vector3(1.4f, 1.1f, 0.0f),
                    39f, 5.4f,
                    "MALAM KEBERSAMAAN",
                    "Tawa hangat mengalir di meja makan bersama, ditemani aroma ikan bakar dan segarnya kelapa muda."
                ),
                (
                    gPos + new Vector3(7.2f, 4.5f, -6.2f),
                    gPos + new Vector3(7.8f, 5.6f, 4.4f),
                    gPos + new Vector3(0.4f, 1.15f, 0.0f),
                    gPos + new Vector3(0.8f, 1.25f, 0.4f),
                    38f, 5.0f,
                    "BERKAH PESISIR PULAU SAGARA",
                    "Dari dermaga dan karang yang kembali hidup, laut mempersembahkan berkah terbaiknya malam ini."
                ),
                (
                    bPos + new Vector3(-8.0f, 5.4f, -6.8f),
                    new Vector3(1.5f, 7.2f, -10.0f),
                    bPos + new Vector3(-0.5f, 1.2f, 0.0f),
                    new Vector3(0.0f, 1.8f, 2.0f),
                    40f, 5.0f,
                    "CAHAYA DI ALUN-ALUN LEMBAYUNG",
                    "Setiap lentera hangat dan bendera yang berkibar menjadi saksi persatuan seluruh warga desa."
                ),
                (
                    new Vector3(-11.0f, 11.2f, -14.2f),
                    new Vector3(5.2f, 14.0f, -16.0f),
                    new Vector3(0.0f, 1.8f, 6.5f),
                    new Vector3(0.0f, 2.4f, 12.5f),
                    41f, 5.4f,
                    "RUMAH YANG KITA JAGA BERSAMA",
                    "Semua kerja keras terasa terbayar lunas. Kini, Bu Ratna menunggumu di teras Balai Desa."
                ),
            };

            Camera cam = Camera.main;
            if (cam) cam.orthographic = false;

            for (int i = 0; i < shots.Length; i++)
            {
                var s = shots[i];
                captionEyebrow.text = s.eyebrow;
                captionBody.text = s.body;
                captionHint.style.opacity = 0.72f;

                float elapsed = 0f;
                bool skipped = false;
                while (elapsed < s.dur && !skipped)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float u = Mathf.Clamp01(elapsed / s.dur);
                    float e = Mathf.SmoothStep(0f, 1f, u);

                    if (cam)
                    {
                        cam.fieldOfView = s.fov;
                        Vector3 p = Vector3.Lerp(s.startPos, s.endPos, e);
                        Vector3 l = Vector3.Lerp(s.lookA, s.lookB, e);
                        cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(l - p, Vector3.up));
                    }

                    float alpha = Mathf.Min(Mathf.Clamp01(elapsed / 0.65f), Mathf.Clamp01((s.dur - elapsed) / 0.55f));
                    captionStage.style.opacity = alpha;

                    if (elapsed > 0.7f && AdvancePressed()) skipped = true;
                    yield return null;
                }
            }

            captionStage.style.opacity = 0f;
            Show(captionStage, false);
            yield return ShowBars(0f, 0f, 0.55f);

            StageCrowdForPreClosing(instant: true);
            PlacePlayer(new Vector3(0.0f, GroundY, 12.2f), 0f);
            PlayActorAnim(mcAnimator, "Idle", 1.0f);
            CurrentStage = FestivalStage.SebuahAwalBaru;
            EndSequence(restoreCamera: true);

            if (villageHud)
            {
                villageHud.ShowNotice("Malam yang hangat! Temui Bu Ratna di teras Balai Desa untuk penutup.", 4.4f);
            }
        }

        // =====================================================================
        // TAHAP 6 — SEBUAH AWAL BARU (CINEMATIC DIALOGUE: BU RATNA + MC)
        // =====================================================================

        private IEnumerator RunClosingSpeechSequence()
        {
            BeginSequence();
            StageVerandaForSpeech();
            StageCrowdForSpeech(instant: false);
            SpawnCelebrationSparkles();
            yield return new WaitForSecondsRealtime(0.25f);

            MoveCamera(new Vector3(-1.35f, 11.4f, 5.2f), new Vector3(0.05f, 1.85f, 16.5f), orthoSize: 4.35f, duration: 1.45f);
            yield return ShowBars(4.8f, 0f, 0.55f);

            PlayActorAnim(buRatnaAnimator, "Talk", 0.76f);
            PlayActorAnim(mcAnimator, "Idle", 1.0f);

            var closingLines = new (string speaker, Color col, Texture2D tex, string text, int shot, bool clap, bool sparkles)[]
            {
                ("Bu Ratna · Kepala Desa", BuRatnaPink, buRatnaRamah,
                    "Sagara, terima kasih telah meluangkan malam yang begitu hangat bersama seluruh warga Desa Lembayung.",
                    0, false, false),
                ("Bu Ratna · Kepala Desa", BuRatnaPink, buRatnaSerius ? buRatnaSerius : buRatnaRamah,
                    "Malam ini bukanlah akhir cerita kita. Laut, hutan bakau, kebun, dan desa ini adalah amanah yang harus terus kita jaga setiap hari.",
                    1, false, false),
                ("Bu Ratna · Kepala Desa", BuRatnaPink, buRatnaBangga,
                    "Melihat anak muda sepertimu pulang dan peduli, hati kami semua penuh harapan baru untuk masa depan Pulau Sagara.",
                    2, false, false),
                ("Bu Ratna · Kepala Desa", BuRatnaPink, buRatnaSenang,
                    "Pintu Desa Lembayung selalu terbuka untukmu. Mari kita melangkah menuju sebuah awal yang baru—bersama-sama!",
                    3, true, true),
            };

            yield return ShowCinematicSpeechLines(closingLines);

            PlayActorAnim(buRatnaAnimator, "Idle", 1.0f);
            PlayActorAnim(mcAnimator, "Talk", 1.0f);
            SetAllCrowdClapping(false);

            var mcLines = new (string speaker, Color col, Texture2D tex, string text, int shot, bool clap, bool sparkles)[]
            {
                ("Sagara", McGold, mcNeutral,
                    "Awalnya, aku hanya ingin kembali ke tempat yang pernah kusebut rumah. Namun perjalanan ini mengajariku makna merawat dan menjaga bersama.",
                    2, false, false),
                ("Sagara", McGold, mcHappy,
                    "Mulai malam ini, di sinilah aku ingin memulai cerita baruku—bersama Desa Lembayung.",
                    3, true, true),
            };

            yield return ShowCinematicSpeechLines(mcLines, celebrateLastWithMcVictory: true);

            // Return MC & Bu Ratna cleanly to calm Idle (stops looping Victory/Talk gesture during ending & credits!)
            if (mcAnimator) mcAnimator.SetBool("isWalking", false);
            PlayActorAnim(mcAnimator, "Idle", 1.0f);
            PlayActorAnim(buRatnaAnimator, "Idle", 1.0f);
            SetAllCrowdClapping(false);

            StageCrowdForEndingLinger();
            yield return ShowBars(0f, 0f, 0.55f);

            CurrentStage = FestivalStage.EndingDanKredit;
            if (festivalEnding)
            {
                festivalEnding.StartInEngineEnding();
            }
        }

    }
}
