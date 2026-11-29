using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Sagara.MainMenu
{
    /// <summary>
    /// Renders the real, live 3D DermagaV2 island environment directly behind the Main Menu UI
    /// at full native resolution & live URP Quality (zero video compression artifacts!).
    /// Loads DermagaV2 additively as a living backdrop stage, strips gameplay HUD/input/duplicate audio,
    /// and glides smoothly across 3 handcrafted island vistas with subtle 3D pointer parallax.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MainMenuLiveEnvironment : MonoBehaviour
    {
        public const string PreviewScenePath = "Assets/SAGARA/Scenes/DermagaV2.unity";
        public static bool IsMainMenuPreviewActive { get; private set; }

        public event Action OnLiveEnvironmentReady;
        public event Action<float> OnTransitionVeilAlphaChanged;

        private struct CameraSpot
        {
            public Vector3 startPos;
            public Vector3 endPos;
            public Vector3 startLook;
            public Vector3 endLook;
            public float duration;
            public float fov;
        }

        // Exact approved 3-spot drone views from the SAGARA showcase video — now rendered LIVE in native HD 3D!
        private static readonly CameraSpot[] Spots =
        {
            // Spot 1: Animal Crossing Cozy Cottage, Pak Darma, Flowers & Hopping Bunny
            new CameraSpot
            {
                startPos  = new Vector3(-12.4f, 9.2f, -0.8f),
                endPos    = new Vector3( -8.8f, 8.6f, -1.8f),
                startLook = new Vector3( -8.2f, 2.9f, 10.3f),
                endLook   = new Vector3( -7.4f, 2.8f, 10.0f),
                duration  = 6.8f,
                fov       = 37f
            },
            // Spot 2: Dermaga Pier, Hero Boat, Turquoise Ocean & Harbor Village
            new CameraSpot
            {
                startPos  = new Vector3(19.2f, 8.8f, -15.8f),
                endPos    = new Vector3(13.8f, 8.1f, -17.0f),
                startLook = new Vector3( 1.2f, 1.2f,   1.2f),
                endLook   = new Vector3(-0.6f, 1.4f,   2.6f),
                duration  = 7.0f,
                fov       = 39f
            },
            // Spot 3: Sunlit Beach, Sandcastle, Coastal Stairs, Palm & Pier
            new CameraSpot
            {
                startPos  = new Vector3(-18.6f, 8.8f, -11.4f),
                endPos    = new Vector3(-13.6f, 8.2f, -12.6f),
                startLook = new Vector3( -4.0f, 1.6f,   4.4f),
                endLook   = new Vector3( -1.8f, 1.5f,   3.8f),
                duration  = 7.0f,
                fov       = 39f
            }
        };

        private Camera menuCamera;
        private Scene previewScene;
        private bool isReady;
        private int spotIndex;
        private float spotElapsed;
        private Vector2 smoothedMouse;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            IsMainMenuPreviewActive = false;
        }

        public static void ClearPreviewFlag()
        {
            IsMainMenuPreviewActive = false;
        }

        private void Awake()
        {
            menuCamera = GetComponent<Camera>();
            if (!menuCamera) menuCamera = Camera.main;
        }

        private void Start()
        {
            StartCoroutine(LoadLiveWorldRoutine());
        }

        private void OnDestroy()
        {
            IsMainMenuPreviewActive = false;
        }

        private IEnumerator LoadLiveWorldRoutine()
        {
            int buildIdx = SceneUtility.GetBuildIndexByScenePath(PreviewScenePath);
            if (buildIdx < 0)
            {
                Debug.LogWarning("[MainMenuLiveEnvironment] DermagaV2 not in Build Settings; falling back to video backdrop.");
                yield break;
            }

            IsMainMenuPreviewActive = true;
            AsyncOperation op = SceneManager.LoadSceneAsync(buildIdx, LoadSceneMode.Additive);
            if (op == null)
            {
                IsMainMenuPreviewActive = false;
                yield break;
            }

            while (!op.isDone) yield return null;

            previewScene = SceneManager.GetSceneByBuildIndex(buildIdx);
            if (!previewScene.IsValid() || !previewScene.isLoaded)
            {
                IsMainMenuPreviewActive = false;
                yield break;
            }

            // Use DermagaV2's sunlit skybox, directional sun, fog & URP ambient lighting!
            SceneManager.SetActiveScene(previewScene);

            // Disable all gameplay HUD, cameras, input, duplicate audio, and player control inside the additive stage
            StripGameplaySystemsFromPreviewScene(previewScene);
            ExtendOceanHorizonForPreview(previewScene);

            // Configure Main Menu camera for razor-sharp live 3D rendering (with URP post-processing & warm sunlit sky!)
            if (menuCamera)
            {
                menuCamera.clearFlags = CameraClearFlags.SolidColor;
                menuCamera.backgroundColor = new Color(0.56f, 0.80f, 0.88f, 1f); // Warm sunlit tropical sky (zero grey void!)
                menuCamera.cullingMask = ~0;
                menuCamera.nearClipPlane = 0.25f;
                menuCamera.farClipPlane = 1200f;
                menuCamera.enabled = true;
                ApplySpotPose(0, 0f);
            }

            // Wait 1 settled frame so lighting & shaders draw cleanly before hiding video fallback
            yield return null;
            StripGameplaySystemsFromPreviewScene(previewScene);

            isReady = true;
            OnLiveEnvironmentReady?.Invoke();
        }

        private void Update()
        {
            if (!isReady || !menuCamera || !IsMainMenuPreviewActive) return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            var spot = Spots[spotIndex];
            spotElapsed += dt;

            if (spotElapsed >= spot.duration)
            {
                spotElapsed = 0f;
                spotIndex = (spotIndex + 1) % Spots.Length;
                spot = Spots[spotIndex];
            }

            // Subtle warm atmospheric blink (max 0.42 opacity, 0.36s total) across spot cuts — zero harsh white flash!
            const float fadeWindow = 0.28f;
            float veil = 0f;
            if (spotElapsed < fadeWindow)
            {
                float u = 1f - (spotElapsed / fadeWindow);
                veil = u * u * 0.48f;
            }
            else if (spotElapsed > spot.duration - fadeWindow)
            {
                float u = (spotElapsed - (spot.duration - fadeWindow)) / fadeWindow;
                veil = u * u * 0.48f;
            }
            OnTransitionVeilAlphaChanged?.Invoke(veil);

            // Smooth 3D pointer parallax
            Vector2 targetMouse = Vector2.zero;
            if (Mouse.current != null && Screen.width > 0 && Screen.height > 0)
            {
                Vector2 m = Mouse.current.position.ReadValue();
                targetMouse = new Vector2(
                    Mathf.Clamp((m.x / Screen.width) * 2f - 1f, -1f, 1f),
                    Mathf.Clamp((m.y / Screen.height) * 2f - 1f, -1f, 1f));
            }
            smoothedMouse = Vector2.Lerp(smoothedMouse, targetMouse, 1f - Mathf.Exp(-3.0f * dt));

            float t = Mathf.Clamp01(spotElapsed / Mathf.Max(0.1f, spot.duration));
            // Smooth ease-in-out drift
            float smoothT = t * t * (3f - 2f * t);
            ApplySpotPose(spotIndex, smoothT);
        }

        private void ApplySpotPose(int idx, float u)
        {
            var spot = Spots[idx];
            Vector3 pos = Vector3.Lerp(spot.startPos, spot.endPos, u);
            Vector3 look = Vector3.Lerp(spot.startLook, spot.endLook, u);

            // Gentle real-time 3D parallax offset
            Vector3 right = Vector3.Cross(Vector3.up, (look - pos).normalized).normalized;
            pos += right * (smoothedMouse.x * 0.42f) + Vector3.up * (-smoothedMouse.y * 0.22f);

            menuCamera.fieldOfView = spot.fov;
            menuCamera.transform.position = pos;
            menuCamera.transform.LookAt(look, Vector3.up);
        }

        private static void ExtendOceanHorizonForPreview(Scene scene)
        {
            // Expand ONLY the actual blue sea surface mesh (BO_SeaSurface_NonWalkable) so the ocean reaches
            // the horizon cleanly with its real TropicalSurface water shader — NEVER touching sand/beach meshes!
            var roots = scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                foreach (var mr in roots[r].GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (!mr) continue;
                    if (string.Equals(mr.name, "BO_SeaSurface_NonWalkable", StringComparison.OrdinalIgnoreCase))
                    {
                        Vector3 ls = mr.transform.localScale;
                        mr.transform.localScale = new Vector3(ls.x * 6f, ls.y, ls.z * 6f);
                        return;
                    }
                }
            }
        }

        private static void StripGameplaySystemsFromPreviewScene(Scene scene)
        {
            var roots = scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                var root = roots[r];
                if (!root) continue;

                // Disable any gameplay cameras & audio listeners so MainMenu's camera & audio stay sole owners
                foreach (var cam in root.GetComponentsInChildren<Camera>(true)) cam.enabled = false;
                foreach (var al in root.GetComponentsInChildren<AudioListener>(true)) al.enabled = false;
                foreach (var src in root.GetComponentsInChildren<AudioSource>(true))
                {
                    src.Stop();
                    src.enabled = false;
                }

                // Hide all gameplay UI (minimap, quest tracker, Jurnal, dialogue, fishing HUD, canvases)
                foreach (var ui in root.GetComponentsInChildren<UnityEngine.UIElements.UIDocument>(true))
                {
                    if (ui.rootVisualElement != null) ui.rootVisualElement.style.display = UnityEngine.UIElements.DisplayStyle.None;
                    ui.enabled = false;
                }
                foreach (var c in root.GetComponentsInChildren<Canvas>(true)) c.enabled = false;

                // Disable player movement, interaction prompts, cinematics & quest guidance during Main Menu preview
                foreach (var cc in root.GetComponentsInChildren<CharacterController>(true)) cc.enabled = false;
                foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (!mb) continue;
                    string tn = mb.GetType().Name;
                    if (tn.Contains("Player") ||
                        tn.Contains("Input") ||
                        tn.Contains("Camera") ||
                        tn.Contains("Cinemachine") ||
                        tn.Contains("Hud") ||
                        tn.Contains("Overlay") ||
                        tn.Contains("Dialog") ||
                        tn.Contains("Fishing") ||
                        tn.Contains("Quest") ||
                        tn.Contains("Guidance") ||
                        tn.Contains("Expedition") ||
                        tn.Contains("Cutscene") ||
                        tn.Contains("Drone") ||
                        tn.Contains("AudioDirector") ||
                        tn.Contains("PauseSettings") ||
                        tn.Contains("Prompt") ||
                        tn.Contains("Minimap") ||
                        tn.Contains("Interaction") ||
                        tn.Contains("Interact"))
                    {
                        mb.enabled = false;
                    }
                }
            }
        }
    }
}
