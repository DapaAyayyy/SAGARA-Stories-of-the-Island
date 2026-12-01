using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Sagara.SceneTransitions
{
    /// <summary>
    /// Universal cozy loading screen transition for SAGARA (used by MainMenu -> Gameplay and all map crossings).
    /// Fades smoothly to black, displays the running SAGARA chibi character + 3 sequentially pulsing warm dots
    /// in the bottom-right corner, loads the target scene asynchronously, and fades cleanly into the new scene.
    /// Automatically supports both multi-frame GIF frame sequences and single-frame sprites placed in
    /// Assets/SAGARA/Resources/LoadingScreen/.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SagaraSceneTransition : MonoBehaviour
    {
        private const string ResourcesFolder = "LoadingScreen";
        private const float FadeInSeconds = 0.45f;
        private const float FadeOutSeconds = 0.55f;
        private const float MultiFrameFps = 7f; // Cozy relaxed jog pace (~1.14s per full 8-frame cycle)

        private static SagaraSceneTransition instance;
        public static bool IsTransitioning { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            instance = null;
            IsTransitioning = false;
        }

        private CanvasGroup rootCanvasGroup;
        private CanvasGroup runnerGroup;
        private RawImage runnerImage;
        private RectTransform runnerRect;
        private Image[] dotImages;
        private RectTransform[] dotRects;

        private Texture2D[] loadedFrames;
        private Sprite circleSprite;
        private float animTime;
        private bool animatingRunner;

        private static readonly Color DotActiveColor = new Color(1.00f, 0.94f, 0.80f, 1f);  // Warm sunlit cream
        private static readonly Color DotIdleColor = new Color(0.38f, 0.29f, 0.21f, 0.88f); // Soft cocoa

        /// <summary>Loads a scene by Assets-relative path using SAGARA's universal bottom-right chibi loading screen.</summary>
        public static bool LoadScene(string scenePath, float minLoadingSeconds = 4.5f, Action onBeforeReveal = null, string spawnId = null)
        {
            if (IsTransitioning) return false;

            int buildIndex = SceneUtility.GetBuildIndexByScenePath(scenePath);
            if (buildIndex < 0)
            {
                // Also support short scene name lookups (e.g. "MainVillage" or "RumahDanKebun")
                for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
                {
                    string candidate = SceneUtility.GetScenePathByBuildIndex(i);
                    if (string.Equals(System.IO.Path.GetFileNameWithoutExtension(candidate), scenePath, StringComparison.OrdinalIgnoreCase))
                    {
                        buildIndex = i;
                        break;
                    }
                }
            }
            if (buildIndex < 0)
            {
                Debug.LogError($"[SagaraSceneTransition] Scene not found in Build Settings: {scenePath}");
                return false;
            }

            EnsureInstance().StartCoroutine(instance.TransitionRoutine(buildIndex, minLoadingSeconds, onBeforeReveal, spawnId));
            return true;
        }

        /// <summary>Loads a scene by Build Settings index using SAGARA's universal bottom-right chibi loading screen.</summary>
        public static bool LoadSceneByBuildIndex(int buildIndex, float minLoadingSeconds = 4.5f, Action onBeforeReveal = null, string spawnId = null)
        {
            if (IsTransitioning) return false;
            if (buildIndex < 0 || buildIndex >= SceneManager.sceneCountInBuildSettings)
            {
                Debug.LogError($"[SagaraSceneTransition] Invalid scene build index: {buildIndex}");
                return false;
            }

            EnsureInstance().StartCoroutine(instance.TransitionRoutine(buildIndex, minLoadingSeconds, onBeforeReveal, spawnId));
            return true;
        }

        private static SagaraSceneTransition EnsureInstance()
        {
            if (instance) return instance;

            var go = new GameObject("Sagara_UniversalLoadingScreen");
            if (Application.isPlaying)
            {
                DontDestroyOnLoad(go);
            }
            instance = go.AddComponent<SagaraSceneTransition>();
            instance.BuildOverlayCanvas();
            return instance;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
            if (circleSprite)
            {
                if (circleSprite.texture) Destroy(circleSprite.texture);
                Destroy(circleSprite);
            }
        }

        private void Update()
        {
            if (!animatingRunner) return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            animTime += dt;

            // Animate runner frames (true multi-frame GIF sequence if multiple frames exist, or lively bouncy run for 1 frame)
            if (loadedFrames != null && loadedFrames.Length > 1 && runnerImage)
            {
                int idx = Mathf.FloorToInt(animTime * MultiFrameFps) % loadedFrames.Length;
                runnerImage.texture = loadedFrames[idx];
                if (runnerRect)
                {
                    runnerRect.anchoredPosition = Vector2.zero;
                    runnerRect.localScale = Vector3.one;
                    runnerRect.localRotation = Quaternion.identity;
                }
            }
            else if (runnerRect)
            {
                float stride = animTime * 9.0f;
                float hop = Mathf.Abs(Mathf.Sin(stride)) * 7.5f;
                float stretchY = 1f + Mathf.Sin(stride * 2f) * 0.04f;
                float squashX = 1f - Mathf.Sin(stride * 2f) * 0.03f;
                float leanDeg = -2.5f + Mathf.Sin(stride) * 3.2f;

                runnerRect.anchoredPosition = new Vector2(0f, hop);
                runnerRect.localScale = new Vector3(squashX, stretchY, 1f);
                runnerRect.localRotation = Quaternion.Euler(0f, 0f, leanDeg);
            }

            // Animate the 3 cozy fallback dots ONLY when using a single static frame (multi-frame GIF already animates its own dots)
            bool usingMultiFrameGif = loadedFrames != null && loadedFrames.Length > 1;
            if (!usingMultiFrameGif && dotImages != null)
            {
                float cycle = Mathf.Repeat(animTime * 2.5f, 3.6f);
                for (int i = 0; i < dotImages.Length; i++)
                {
                    float dist = Mathf.Abs(cycle - i);
                    float glow = Mathf.Clamp01(1f - dist * 1.15f);
                    glow = glow * glow * (3f - 2f * glow);

                    dotImages[i].color = Color.Lerp(DotIdleColor, DotActiveColor, glow);
                    float sc = Mathf.Lerp(0.88f, 1.24f, glow);
                    dotRects[i].localScale = Vector3.one * sc;
                    dotRects[i].anchoredPosition = new Vector2(dotRects[i].anchoredPosition.x, glow * 3.5f);
                }
            }
        }

        private IEnumerator TransitionRoutine(int buildIndex, float minLoadingSeconds, Action onBeforeReveal, string spawnId)
        {
            IsTransitioning = true;
            animTime = 0f;
            animatingRunner = true;

            void PlacePlayerAtSpawn(Scene loaded, LoadSceneMode mode)
            {
                if (!string.IsNullOrWhiteSpace(spawnId) && loaded.buildIndex == buildIndex)
                {
                    SceneSpawnPoint.TryPlacePlayer(loaded, spawnId);
                }
            }

            ReloadFramesIfNeeded();
            gameObject.SetActive(true);
            rootCanvasGroup.blocksRaycasts = true;
            rootCanvasGroup.alpha = 0f;
            runnerGroup.alpha = 0f;

            // 1. Smooth transition to pure black + reveal bottom-right chibi runner
            float t = 0f;
            while (t < FadeInSeconds)
            {
                t += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                float u = Mathf.Clamp01(t / FadeInSeconds);
                float ease = u * u * (3f - 2f * u);
                rootCanvasGroup.alpha = ease;
                runnerGroup.alpha = Mathf.Clamp01((u - 0.25f) / 0.75f);
                yield return null;
            }
            rootCanvasGroup.alpha = 1f;
            runnerGroup.alpha = 1f;

            // 2. Load destination scene asynchronously while tracking SMOOTH visible run time (clamped per frame so asset load hitches don't eat the loading screen!)
            float visibleRunSeconds = 0f;
            SceneManager.sceneLoaded += PlacePlayerAtSpawn;
            try
            {
                AsyncOperation loadOp = SceneManager.LoadSceneAsync(buildIndex, LoadSceneMode.Single);
                if (loadOp != null)
                {
                    loadOp.allowSceneActivation = false;
                    while (loadOp.progress < 0.9f)
                    {
                        visibleRunSeconds += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                        yield return null;
                    }

                    // Guarantee full smooth visible chibi animation cycles before activating the destination scene
                    while (visibleRunSeconds < minLoadingSeconds)
                    {
                        visibleRunSeconds += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                        yield return null;
                    }

                    loadOp.allowSceneActivation = true;
                    while (!loadOp.isDone)
                    {
                        yield return null;
                    }
                }
            }
            finally
            {
                SceneManager.sceneLoaded -= PlacePlayerAtSpawn;
            }

            // Let the destination scene's Start() & first camera update settle cleanly under the black cover
            yield return null;
            onBeforeReveal?.Invoke();
            yield return new WaitForEndOfFrame();

            // 3. Smoothly fade out chibi runner & black cover to reveal the new scene
            t = 0f;
            while (t < FadeOutSeconds)
            {
                t += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                float u = Mathf.Clamp01(t / FadeOutSeconds);
                float ease = u * u * (3f - 2f * u);
                runnerGroup.alpha = 1f - Mathf.Clamp01(u * 1.9f);
                rootCanvasGroup.alpha = 1f - ease;
                yield return null;
            }

            rootCanvasGroup.alpha = 0f;
            runnerGroup.alpha = 0f;
            rootCanvasGroup.blocksRaycasts = false;
            animatingRunner = false;
            IsTransitioning = false;
        }

        private void ReloadFramesIfNeeded()
        {
            if (loadedFrames != null && loadedFrames.Length > 0) return;

            loadedFrames = Resources.LoadAll<Texture2D>(ResourcesFolder);
            if (loadedFrames != null && loadedFrames.Length > 1)
            {
                Array.Sort(loadedFrames, (a, b) => string.CompareOrdinal(a.name, b.name));
            }

            if (runnerImage && loadedFrames != null && loadedFrames.Length > 0)
            {
                runnerImage.texture = loadedFrames[0];
                runnerImage.color = Color.white;
                float aspect = loadedFrames[0].width / (float)Mathf.Max(1, loadedFrames[0].height);
                const float targetHeight = 258f;
                runnerRect.sizeDelta = new Vector2(targetHeight * aspect, targetHeight);

                // Multi-frame GIF already includes its native animated 3-dot indicator, so hide the fallback dots and right-align cleanly
                bool hasNativeMultiFrame = loadedFrames.Length > 1;
                if (dotImages != null)
                {
                    for (int i = 0; i < dotImages.Length; i++)
                    {
                        if (dotImages[i]) dotImages[i].gameObject.SetActive(!hasNativeMultiFrame);
                    }
                }

                if (hasNativeMultiFrame && runnerRect.parent is RectTransform holderRt)
                {
                    holderRt.anchorMin = new Vector2(1f, 0f);
                    holderRt.anchorMax = new Vector2(1f, 0f);
                    holderRt.pivot = new Vector2(1f, 0f);
                    holderRt.anchoredPosition = Vector2.zero;
                    holderRt.sizeDelta = runnerRect.sizeDelta;
                }
            }
        }

        private void BuildOverlayCanvas()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MaxValue;

            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            gameObject.AddComponent<GraphicRaycaster>();
            rootCanvasGroup = gameObject.AddComponent<CanvasGroup>();
            rootCanvasGroup.alpha = 0f;
            rootCanvasGroup.blocksRaycasts = false;

            // Pure black full-screen cover
            var bgGo = new GameObject("BlackBackdrop", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(transform, false);
            var bgImg = bgGo.GetComponent<Image>();
            bgImg.color = Color.black;
            var bgRect = bgImg.rectTransform;
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = Vector2.zero;
            bgRect.offsetMax = Vector2.zero;

            // Bottom-Right Runner + 3 Dots Cluster (matched to user mockup proportions & corner margins)
            var clusterGo = new GameObject("BottomRightLoadingCluster", typeof(RectTransform), typeof(CanvasGroup));
            clusterGo.transform.SetParent(transform, false);
            runnerGroup = clusterGo.GetComponent<CanvasGroup>();
            runnerGroup.alpha = 0f;
            var clusterRect = clusterGo.GetComponent<RectTransform>();
            clusterRect.anchorMin = new Vector2(1f, 0f);
            clusterRect.anchorMax = new Vector2(1f, 0f);
            clusterRect.pivot = new Vector2(1f, 0f);
            clusterRect.anchoredPosition = new Vector2(-78f, 68f);
            clusterRect.sizeDelta = new Vector2(316f, 268f);

            // Chibi Runner Container (left side of the bottom-right cluster)
            var runnerHolder = new GameObject("RunnerHolder", typeof(RectTransform));
            runnerHolder.transform.SetParent(clusterGo.transform, false);
            var holderRect = runnerHolder.GetComponent<RectTransform>();
            holderRect.anchorMin = new Vector2(0f, 0f);
            holderRect.anchorMax = new Vector2(0f, 0f);
            holderRect.pivot = new Vector2(0.5f, 0f);
            holderRect.anchoredPosition = new Vector2(104f, 0f);
            holderRect.sizeDelta = new Vector2(210f, 260f);

            var runnerGo = new GameObject("ChibiRunner", typeof(RectTransform), typeof(RawImage));
            runnerGo.transform.SetParent(runnerHolder.transform, false);
            runnerImage = runnerGo.GetComponent<RawImage>();
            runnerImage.color = Color.clear;
            runnerRect = runnerImage.rectTransform;
            runnerRect.anchorMin = new Vector2(0.5f, 0f);
            runnerRect.anchorMax = new Vector2(0.5f, 0f);
            runnerRect.pivot = new Vector2(0.5f, 0f);
            runnerRect.anchoredPosition = Vector2.zero;
            runnerRect.sizeDelta = new Vector2(200f, 250f);

            // 3 Sequential Pulsing Dots (neatly beside the runner's feet, bottom-right!)
            circleSprite = CreateCrispCircleSprite(32);
            dotImages = new Image[3];
            dotRects = new RectTransform[3];
            for (int i = 0; i < 3; i++)
            {
                var dotGo = new GameObject($"LoadingDot_{i}", typeof(RectTransform), typeof(Image));
                dotGo.transform.SetParent(clusterGo.transform, false);
                var img = dotGo.GetComponent<Image>();
                img.sprite = circleSprite;
                img.color = DotIdleColor;
                var dr = img.rectTransform;
                dr.anchorMin = new Vector2(1f, 0f);
                dr.anchorMax = new Vector2(1f, 0f);
                dr.pivot = new Vector2(0.5f, 0.5f);
                dr.sizeDelta = new Vector2(15f, 15f);
                dr.anchoredPosition = new Vector2(-72f + i * 28f, 18f);
                dotImages[i] = img;
                dotRects[i] = dr;
            }

            ReloadFramesIfNeeded();
        }

        private static Sprite CreateCrispCircleSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f;
                    float v = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float t = Mathf.Clamp01((r - 0.80f) / 0.16f);
                    float a = 1f - t * t * (3f - 2f * t);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }
    }
}
