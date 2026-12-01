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
        private void StartSpeechCameraShot(int shot)
        {
            switch (shot)
            {
                case 0:
                    MoveCamera(new Vector3(-1.35f, 11.4f, 5.2f), new Vector3(0.05f, 1.85f, 16.5f), 4.35f, 1.55f);
                    break;
                case 1:
                    MoveCamera(new Vector3(-2.6f, 12.2f, -2.5f), new Vector3(0.0f, 1.25f, 11.5f), 5.45f, 2.3f);
                    break;
                case 2:
                    MoveCamera(new Vector3(-1.9f, 15.6f, -3.2f), new Vector3(0.0f, 1.55f, 12.8f), 6.95f, 2.6f);
                    break;
                default:
                    MoveCamera(new Vector3(2.2f, 13.8f, -1.8f), new Vector3(0.0f, 1.65f, 13.5f), 6.2f, 2.5f);
                    break;
            }
        }

        private void MoveCamera(Vector3 targetPos, Vector3 lookTarget, float orthoSize, float duration)
        {
            if (cameraRoutine != null) StopCoroutine(cameraRoutine);
            cameraRoutine = StartCoroutine(MoveCameraRoutine(targetPos, lookTarget, orthoSize, duration));
        }

        private IEnumerator MoveCameraRoutine(Vector3 targetPos, Vector3 lookTarget, float orthoSize, float duration)
        {
            Camera cam = Camera.main;
            if (!cam) yield break;
            cam.orthographic = true;

            Vector3 startPos = cam.transform.position;
            Quaternion startRot = cam.transform.rotation;
            Quaternion endRot = Quaternion.LookRotation(lookTarget - targetPos, Vector3.up);
            float startOrtho = cam.orthographicSize;

            float t = 0f;
            while (t < 1f && cam)
            {
                t = Mathf.Min(1f, t + Time.unscaledDeltaTime / Mathf.Max(0.05f, duration));
                float e = Mathf.SmoothStep(0f, 1f, t);
                cam.transform.SetPositionAndRotation(Vector3.Lerp(startPos, targetPos, e), Quaternion.Slerp(startRot, endRot, e));
                cam.orthographicSize = Mathf.Lerp(startOrtho, orthoSize, e);
                yield return null;
            }
        }

        // =====================================================================
        // KOREOGRAFI 3 WARGA PLAZA UNIK (PAK DARMA, BU SARI, KAK NAYA — 0 KLON!)
        // =====================================================================

        private void StageVerandaForSpeech()
        {
            PlacePlayer(new Vector3(-0.92f, TerraceY, 16.45f), 180f);
            if (buRatnaTransform)
            {
                buRatnaTransform.SetPositionAndRotation(new Vector3(0.78f, TerraceY, 16.82f), Quaternion.Euler(0f, 180f, 0f));
            }
        }

        private void StageCrowdForArrival(bool instant)
        {
            Vector3 gPos = grillStation ? grillStation.position : new Vector3(-8.5f, GroundY, 0.4f);
            Vector3 dPos = drinkStation ? drinkStation.position : new Vector3(8.5f, GroundY, 0.4f);

            var plan = new (Vector3 pos, float yaw, CrowdActivity act, Vector3? patrol)[]
            {
                // 0: Pak Darma — menyiapkan bara panggangan ikan di sisi kiri
                (gPos + new Vector3(1.55f, 0f, 0.72f), 255f, CrowdActivity.TendStall, null),
                // 1: Bu Sari — menyiapkan Es Kelapa Muda di lapak kanan
                (dPos + new Vector3(-1.55f, 0f, 0.72f), 105f, CrowdActivity.TendStall, null),
                // 2: Kak Naya — berjalan santai menikmati suasana alun-alun & meja makan
                (new Vector3(-2.6f, GroundY, -5.8f), 40f, CrowdActivity.Stroll, new Vector3(3.4f, GroundY, -4.8f)),
            };

            ApplyCrowdPlan(plan, instant);
        }

        private void StageCrowdForSpeech(bool instant)
        {
            // Ketiga warga unik berkumpul hangat di ruang terbuka depan tangga Balai Desa (bebas dari pot bunga!)
            var plan = new (Vector3 pos, float yaw, CrowdActivity act, Vector3? patrol)[]
            {
                (new Vector3(-2.45f, GroundY, 11.15f), 14f, CrowdActivity.ListenSpeech, null),
                (new Vector3( 2.45f, GroundY, 11.20f), 346f, CrowdActivity.ListenSpeech, null),
                (new Vector3( 0.10f, GroundY, 10.45f), 358f, CrowdActivity.ListenSpeech, null),
            };

            ApplyCrowdPlan(plan, instant);
        }

        private void StageCrowdForFestivalActivities(bool instant)
        {
            Vector3 gPos = grillStation ? grillStation.position : new Vector3(-8.5f, GroundY, 0.4f);
            Vector3 dPos = drinkStation ? drinkStation.position : new Vector3(8.5f, GroundY, 0.4f);

            var plan = new (Vector3 pos, float yaw, CrowdActivity act, Vector3? patrol)[]
            {
                (gPos + new Vector3(1.55f, 0f, 0.72f), 255f, CrowdActivity.TendStall, null),
                (dPos + new Vector3(-1.55f, 0f, 0.72f), 105f, CrowdActivity.TendStall, null),
                (new Vector3(-2.55f, GroundY, -7.05f), 175f, CrowdActivity.Dine, null),
            };

            ApplyCrowdPlan(plan, instant);
        }

        private void StageCrowdForCelebration()
        {
            Vector3 gPos = grillStation ? grillStation.position : new Vector3(-8.5f, GroundY, 0.4f);
            Vector3 dPos = drinkStation ? drinkStation.position : new Vector3(8.5f, GroundY, 0.4f);

            PlacePlayer(new Vector3(-4.25f, GroundY, -6.95f), 165f);
            PlayActorAnim(mcAnimator, "Talk", 0.88f);

            if (buRatnaTransform)
            {
                buRatnaTransform.SetPositionAndRotation(new Vector3(0.45f, TerraceY, 16.60f), Quaternion.Euler(0f, 180f, 0f));
                PlayActorAnim(buRatnaAnimator, "Idle", 1.0f);
            }

            var plan = new (Vector3 pos, float yaw, CrowdActivity act, Vector3? patrol)[]
            {
                // Pak Darma memanggang ikan segar di lapak kiri
                (gPos + new Vector3(1.55f, 0f, 0.72f), 255f, CrowdActivity.TendStall, null),
                // Bu Sari meracik kelapa muda & menyapa di lapak kanan
                (dPos + new Vector3(-1.55f, 0f, 0.72f), 105f, CrowdActivity.TendStall, null),
                // Kak Naya duduk/berbincang hangat bersama MC di meja makan selatan
                (new Vector3(-2.95f, GroundY, -7.05f), 205f, CrowdActivity.Dine, null),
            };

            ApplyCrowdPlan(plan, instant: true);
        }

        private void StageCrowdForPreClosing(bool instant)
        {
            var plan = new (Vector3 pos, float yaw, CrowdActivity act, Vector3? patrol)[]
            {
                (new Vector3(-3.6f, GroundY, 7.6f), 28f, CrowdActivity.IdleChat, null),
                (new Vector3( 3.6f, GroundY, 7.6f), 332f, CrowdActivity.IdleChat, null),
                (new Vector3(-1.2f, GroundY, 8.8f), 8f, CrowdActivity.IdleChat, null),
            };

            ApplyCrowdPlan(plan, instant);
        }

        private void StageCrowdForEndingLinger()
        {
            StageCrowdForFestivalActivities(instant: false);
            SetAllCrowdClapping(false);
        }

        private void ApplyCrowdPlan((Vector3 pos, float yaw, CrowdActivity act, Vector3? patrol)[] plan, bool instant)
        {
            if (crowdAgents == null) return;
            for (int i = 0; i < crowdAgents.Length && i < plan.Length; i++)
            {
                if (!crowdAgents[i]) continue;
                var p = plan[i];
                crowdAgents[i].CommandStage(p.pos, p.yaw, p.act, instant, p.patrol);
            }
        }

        private void SetAllCrowdClapping(bool clapping)
        {
            if (crowdAgents == null) return;
            for (int i = 0; i < crowdAgents.Length; i++)
            {
                if (crowdAgents[i]) crowdAgents[i].SetClapping(clapping);
            }
        }

        // =====================================================================
        // KONTROL LOCK GAMEPLAY & PEMULIHAN KAMERA
        // =====================================================================

        private void BeginSequence()
        {
            IsSequenceActive = true;
            AutoBindMissingReferences();

            if (playerMovement)
            {
                playerMovement.enabled = false;
                if (mcAnimator) mcAnimator.SetBool("isWalking", false);
            }

            if (playerNpc) playerNpc.enabled = false;
            if (playerBoard) playerBoard.enabled = false;

            Camera cam = Camera.main;
            if (cam)
            {
                var follow = cam.GetComponent<PlayerCameraFollow>();
                if (follow) follow.enabled = false;
                var pres = cam.GetComponent<DermagaCameraPresentation>();
                if (pres) pres.enabled = false;

                if (!savedGameplayCam)
                {
                    savedGameplayCam = true;
                    savedCamOrtho = cam.orthographic;
                    savedCamOrthoSize = cam.orthographicSize;
                    savedCamFov = cam.fieldOfView;
                    savedCamPos = cam.transform.position;
                    savedCamRot = cam.transform.rotation;
                }
            }
        }

        private void EndSequence(bool restoreCamera)
        {
            if (cameraRoutine != null)
            {
                StopCoroutine(cameraRoutine);
                cameraRoutine = null;
            }

            if (restoreCamera)
            {
                Camera cam = Camera.main;
                if (cam)
                {
                    if (savedGameplayCam)
                    {
                        cam.orthographic = savedCamOrtho;
                        cam.orthographicSize = savedCamOrthoSize;
                        cam.fieldOfView = savedCamFov;
                        cam.transform.rotation = savedCamRot;
                    }
                    var follow = cam.GetComponent<PlayerCameraFollow>();
                    if (follow)
                    {
                        follow.enabled = true;
                        follow.RestoreGameplayCamera(snapPosition: false, resetZoomToDefault: false);
                    }
                    var pres = cam.GetComponent<DermagaCameraPresentation>();
                    if (pres) pres.enabled = true;
                }
            }

            if (playerMovement) playerMovement.enabled = true;
            if (playerNpc) playerNpc.enabled = true;
            if (playerBoard) playerBoard.enabled = true;
            IsSequenceActive = false;
        }

        private void PlacePlayer(Vector3 pos, float yaw)
        {
            if (!playerMovement) return;
            var cc = playerMovement.GetComponent<CharacterController>();
            if (cc) cc.enabled = false;
            playerMovement.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            if (cc) cc.enabled = true;
            Physics.SyncTransforms();
        }

        private static void PlayActorAnim(Animator anim, string stateName, float speed)
        {
            if (!anim) return;
            int hash = Animator.StringToHash(stateName);
            if (anim.HasState(0, hash))
            {
                anim.CrossFadeInFixedTime(hash, 0.22f, 0);
                anim.speed = speed;
            }
        }

        private void SpawnCelebrationSparkles()
        {
            if (celebrationSparkles != null) return;
            celebrationSparkles = new GameObject("_FestivalCelebrationSparkles");
            celebrationSparkles.transform.position = new Vector3(0f, 1.3f, 5.0f);
            var ps = celebrationSparkles.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.6f, 5.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 0.85f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.30f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 0.90f, 0.50f, 0.72f),
                new Color(1f, 0.76f, 0.40f, 0.62f));
            main.gravityModifier = -0.05f;
            main.maxParticles = 70;
            var em = ps.emission;
            em.rateOverTime = 11f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(20f, 1.4f, 22f);
            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.92f, 0.58f), 0f), new GradientColorKey(new Color(1f, 0.78f, 0.42f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.8f, 0.25f), new GradientAlphaKey(0.65f, 0.72f), new GradientAlphaKey(0f, 1f) });
            colOverLife.color = grad;

            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = CreateSoftGlowParticleMaterial(new Color(1f, 0.90f, 0.55f, 1f));
            ps.Play();
        }

        internal static Material CreateSoftGlowParticleMaterial(Color baseColor)
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = r >= 1f ? 0f : Mathf.Pow(1f - r, 2.4f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();

            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var mat = new Material(sh);
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", baseColor);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 2f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;
            return mat;
        }

    }
}
