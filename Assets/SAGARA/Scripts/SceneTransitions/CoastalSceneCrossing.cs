using System;
using System.Collections;
using Sagara.DermagaV2;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Sagara.SceneTransitions
{
    [DefaultExecutionOrder(500)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider), typeof(Rigidbody))]
    public sealed class CoastalSceneCrossing : MonoBehaviour
    {
        private const float FadeSeconds = 0.42f;
        private const float MaximumFadeFrameTime = 0.05f;
        private static readonly int IsWalking = Animator.StringToHash("isWalking");
        private static string pendingScene;
        public static bool ReturnedFromDermagaBeforeFestival { get; private set; }

        [SerializeField] private string destinationScene;
        [SerializeField] private string festivalDestinationScene = "Assets/SAGARA/Scenes/MainVillage_Festival.unity";
        [SerializeField] private float loadingScreenSeconds = 4.0f;
        [SerializeField] private Transform arrival;
        [SerializeField] private CharacterController player;
        [SerializeField] private PlayerMovement movement;
        [SerializeField] private Behaviour[] interactions;
        [SerializeField] private DermagaIntroProgress dermagaQuest;

        private Image fade;
        private bool[] interactionStates;
        private bool arriving;
        private bool movementState;
        private bool questLockState;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetTransfer()
        {
            pendingScene = null;
            ReturnedFromDermagaBeforeFestival = false;
        }

        public static bool IsArrivingScene(string scenePath) => !string.IsNullOrEmpty(scenePath) && pendingScene == scenePath;

        private void Awake()
        {
            if (pendingScene != gameObject.scene.path)
            {
                return;
            }

            arriving = true;
            if (!SagaraSceneTransition.IsTransitioning)
            {
                SetFade(1f);
            }
            LockControls();
            player.enabled = false;
            player.transform.SetPositionAndRotation(arrival.position, arrival.rotation);
            player.enabled = true;
            Physics.SyncTransforms();
        }

        private IEnumerator Start()
        {
            if (arriving)
            {
                // Allow scene Start and the follow camera's first LateUpdate under the opaque cover.
                yield return new WaitForEndOfFrame();
                bool universalCoverActive = SagaraSceneTransition.IsTransitioning;
                var arrivalDrone = FindFirstObjectByType<DermagaOpeningDroneCinematic>();
                if (arrivalDrone && arrivalDrone.ShouldPlayOpeningDrone)
                {
                    // Cleanly hand off control locks under the black cover so the fade reveals Shot 1 directly.
                    UnlockControls();
                    arrivalDrone.PlayIntroDrone();
                    if (!universalCoverActive) yield return Fade(0f);
                    yield break;
                }
                if (!universalCoverActive)
                {
                    yield return Fade(0f);
                }
                else
                {
                    while (SagaraSceneTransition.IsTransitioning)
                    {
                        yield return null;
                    }
                }
                UnlockControls();
            }
        }

        private void OnTriggerStay(Collider other)
        {
            if (other != player || pendingScene != null || SagaraSceneTransition.IsTransitioning || !movement.isActiveAndEnabled)
            {
                return;
            }

            // Trigger smoothly as soon as the player enters the crossing zone moving toward the exit.
            float along = Vector3.Dot(player.transform.position - transform.position, transform.forward);
            float speedForward = Vector3.Dot(player.velocity, transform.forward);
            if (along < -1.1f || (along < -0.15f && speedForward <= 0.01f))
            {
                return;
            }

            bool isFestivalReady = dermagaQuest && dermagaQuest.FestivalUnlocked
                && !string.IsNullOrEmpty(festivalDestinationScene);
            string targetScene = isFestivalReady ? festivalDestinationScene : destinationScene;
            ReturnedFromDermagaBeforeFestival = dermagaQuest != null && !isFestivalReady;

            int index = SceneUtility.GetBuildIndexByScenePath(targetScene);
            if (index < 0)
            {
                enabled = false;
                Debug.LogError($"Scene crossing destination is absent from the build scene list: {targetScene}", this);
                return;
            }

            pendingScene = targetScene;
            LockControls();
            if (!SagaraSceneTransition.LoadSceneByBuildIndex(index, minLoadingSeconds: loadingScreenSeconds,
                onBeforeReveal: () =>
                {
                    if (pendingScene == targetScene && !FindFirstObjectByType<CoastalSceneCrossing>())
                    {
                        pendingScene = null;
                    }
                }))
            {
                StartCoroutine(Depart(index));
            }
        }

        private IEnumerator Depart(int index)
        {
            yield return Fade(1f);

            AsyncOperation load = null;
            try
            {
                load = SceneManager.LoadSceneAsync(index, LoadSceneMode.Single);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }

            if (load == null)
            {
                yield return Fade(0f);
                UnlockControls();
                yield break;
            }

            // The destination consumes the pending path and fades its own fully opaque cover.
            yield return load;
        }

        private void LockControls()
        {
            movementState = movement.enabled;
            if (dermagaQuest)
            {
                questLockState = dermagaQuest.OverlayControlsHeld;
                dermagaQuest.OverlayControlsHeld = true;
            }

            interactionStates = new bool[interactions.Length];
            for (int i = 0; i < interactions.Length; i++)
            {
                interactionStates[i] = interactions[i].enabled;
                interactions[i].enabled = false;
            }

            movement.enabled = false;
            var animator = player.GetComponentInChildren<Animator>();
            if (animator)
            {
                animator.SetBool(IsWalking, false);
            }
        }

        private void UnlockControls()
        {
            for (int i = 0; i < interactions.Length; i++)
            {
                interactions[i].enabled = interactionStates[i];
            }

            if (dermagaQuest)
            {
                dermagaQuest.OverlayControlsHeld = questLockState;
            }
            movement.enabled = movementState;
            pendingScene = null;
        }

        private IEnumerator Fade(float target)
        {
            SetFade(fade ? fade.color.a : 0f);
            float from = fade.color.a;
            float elapsed = 0f;

            while (elapsed < FadeSeconds)
            {
                yield return null;
                // A loading hitch can leave the first frame with an oversized delta.
                elapsed += Mathf.Min(Time.unscaledDeltaTime, MaximumFadeFrameTime);
                float progress = Mathf.Clamp01(elapsed / FadeSeconds);
                SetFade(Mathf.SmoothStep(from, target, progress));
            }

            SetFade(target);
        }

        private void SetFade(float alpha)
        {
            if (!fade)
            {
                var cover = new GameObject("Coastal crossing fade", typeof(RectTransform), typeof(Canvas),
                    typeof(GraphicRaycaster));
                SceneManager.MoveGameObjectToScene(cover, gameObject.scene);
                var canvas = cover.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = short.MaxValue;

                var panel = new GameObject("Black cover", typeof(RectTransform), typeof(Image));
                panel.transform.SetParent(cover.transform, false);
                fade = panel.GetComponent<Image>();
                var rect = fade.rectTransform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
            }

            fade.color = new Color(0f, 0f, 0f, alpha);
            fade.transform.parent.gameObject.SetActive(alpha > 0f);
        }
    }
}
