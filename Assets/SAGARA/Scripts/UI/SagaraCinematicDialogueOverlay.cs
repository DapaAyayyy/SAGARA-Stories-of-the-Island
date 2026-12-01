using System;
using System.Collections;
using Sagara.Village.Festival;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;
using UIImage = UnityEngine.UIElements.Image;

namespace Sagara.UI
{
    /// <summary>
    /// Reusable Cinematic Dialogue presenter matching SAGARA's established Festival Bahari
    /// cinematic visual language: slim top bar, feathered dark editorial bottom scrim,
    /// bottom-edge-flush 2D portrait via PortraitFramingUtility, golden diamond speaker header,
    /// typewriter body text, and crisp [E / Enter] continuation pill.
    /// Used for opening narrative monologues and personal story moments.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SagaraCinematicDialogueOverlay : MonoBehaviour
    {
        private const float TypeSpeed = 44f;

        private static readonly Color GoldAccent = new Color(0.99f, 0.86f, 0.48f, 1f);
        private static readonly Color BodyIvory = new Color(1f, 0.99f, 0.96f, 1f);

        private UIDocument uiDoc;
        private FontAsset displayFont;
        private FontAsset bodyFont;

        private VisualElement root;
        private VisualElement topBar;
        private VisualElement scrim;
        private UIImage portraitImage;
        private VisualElement dialogueBox;
        private Label speakerLabel;
        private VisualElement speakerRule;
        private Label bodyLabel;
        private VisualElement hintRow;

        private Texture2D activePortrait;
        private string fullText = string.Empty;
        private float typedChars;
        private bool isVisible;
        private float fadeAlpha;
        private float targetAlpha;
        private float portraitSettle;
        private Action onContinueRequested;

        public bool IsVisible => isVisible;
        public bool IsLineComplete => string.IsNullOrEmpty(fullText) || typedChars >= fullText.Length;

        public void EnsureBuilt(PanelSettings sharedPanelSettings = null, FontAsset display = null, FontAsset body = null)
        {
            if (root != null)
            {
                return;
            }

            displayFont = display;
            bodyFont = body;

            uiDoc = GetComponent<UIDocument>();
            if (!uiDoc)
            {
                uiDoc = gameObject.AddComponent<UIDocument>();
            }

            if (uiDoc.panelSettings == null)
            {
                PanelSettings resolved = ResolveValidPanelSettings(sharedPanelSettings);
                if (resolved != null)
                {
                    uiDoc.panelSettings = resolved;
                }
                else
                {
                    var ps = ScriptableObject.CreateInstance<PanelSettings>();
                    ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                    ps.referenceResolution = new Vector2Int(1920, 1080);
                    ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                    ps.match = 0.5f;
                    uiDoc.panelSettings = ps;
                }
            }

            uiDoc.sortingOrder = 140;
            LoadFallbackFonts();
            BuildHierarchy();
        }

        private PanelSettings ResolveValidPanelSettings(PanelSettings preferred)
        {
            if (preferred != null && preferred.themeStyleSheet != null) return preferred;
            foreach (UIDocument doc in FindObjectsByType<UIDocument>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (doc != null && doc != uiDoc && doc.panelSettings != null && doc.panelSettings.themeStyleSheet != null)
                {
                    return doc.panelSettings;
                }
            }
            foreach (PanelSettings ps in Resources.FindObjectsOfTypeAll<PanelSettings>())
            {
                if (ps != null && ps.themeStyleSheet != null) return ps;
            }
            return preferred;
        }

        private void LoadFallbackFonts()
        {
#if UNITY_EDITOR
            if (!displayFont)
            {
                displayFont = UnityEditor.AssetDatabase.LoadAssetAtPath<FontAsset>(
                    "Assets/SAGARA/Blockout/DermagaV2/016_SteamPolish/Fonts/Fredoka_SDF.asset");
            }
            if (!bodyFont)
            {
                bodyFont = UnityEditor.AssetDatabase.LoadAssetAtPath<FontAsset>(
                    "Assets/SAGARA/Blockout/DermagaV2/016_SteamPolish/Fonts/Nunito_SDF.asset");
            }
#endif
            if (!displayFont || !bodyFont)
            {
                foreach (FontAsset fa in Resources.FindObjectsOfTypeAll<FontAsset>())
                {
                    if (!displayFont && fa.name.IndexOf("Fredoka", StringComparison.OrdinalIgnoreCase) >= 0)
                        displayFont = fa;
                    if (!bodyFont && fa.name.IndexOf("Nunito", StringComparison.OrdinalIgnoreCase) >= 0)
                        bodyFont = fa;
                }
            }
        }

        private void BuildHierarchy()
        {
            VisualElement docRoot = uiDoc.rootVisualElement;
            docRoot.pickingMode = PickingMode.Ignore;
            docRoot.StretchToParentSize();

            root = new VisualElement { name = "SagaraCinematicDialogueRoot", pickingMode = PickingMode.Position };
            root.StretchToParentSize();
            root.style.display = DisplayStyle.None;
            root.style.opacity = 0f;
            if (bodyFont) root.style.unityFontDefinition = FontDefinition.FromSDFFont(bodyFont);
            root.RegisterCallback<GeometryChangedEvent>(_ => RefreshPortraitLayout());
            root.RegisterCallback<ClickEvent>(_ => RequestAdvanceOrComplete());

            // Subtle slim top cinematic framing bar (keeps personal monologue airy & intimate)
            topBar = new VisualElement { pickingMode = PickingMode.Ignore };
            topBar.style.position = Position.Absolute;
            topBar.style.left = 0;
            topBar.style.right = 0;
            topBar.style.top = 0;
            topBar.style.height = Length.Percent(4.2f);
            topBar.style.backgroundColor = new Color(0.03f, 0.02f, 0.03f, 0.92f);
            root.Add(topBar);

            // Soft feathered dark editorial scrim along bottom third (identical to FestivalFlowController)
            scrim = new VisualElement { pickingMode = PickingMode.Ignore };
            scrim.style.position = Position.Absolute;
            scrim.style.left = 0;
            scrim.style.right = 0;
            scrim.style.bottom = 0;
            scrim.style.height = Length.Percent(34f);
            scrim.generateVisualContent += DrawFadeScrim;
            root.Add(scrim);

            // Portrait flush to bottom-left viewport edge
            portraitImage = new UIImage { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            portraitImage.style.position = Position.Absolute;
            root.Add(portraitImage);

            // Dialogue editorial text column
            dialogueBox = new VisualElement { pickingMode = PickingMode.Ignore };
            dialogueBox.style.position = Position.Absolute;
            dialogueBox.style.left = Length.Percent(31.5f);
            dialogueBox.style.right = Length.Percent(6.5f);
            dialogueBox.style.bottom = Length.Percent(3.4f);
            dialogueBox.style.alignItems = Align.FlexStart;
            dialogueBox.style.justifyContent = Justify.Center;
            dialogueBox.style.minHeight = 108;
            root.Add(dialogueBox);

            var speakerRow = new VisualElement { pickingMode = PickingMode.Ignore };
            speakerRow.style.flexDirection = FlexDirection.Row;
            speakerRow.style.alignItems = Align.Center;
            speakerRow.style.marginBottom = 5;
            dialogueBox.Add(speakerRow);

            var diamond = new VisualElement { pickingMode = PickingMode.Ignore };
            diamond.style.width = 14;
            diamond.style.height = 14;
            diamond.style.marginRight = 8;
            diamond.generateVisualContent += DrawDiamond;
            speakerRow.Add(diamond);

            speakerLabel = MakeLabel("Sagara", 18f, GoldAccent, useDisplay: true);
            speakerLabel.style.letterSpacing = 1.4f;
            speakerRow.Add(speakerLabel);

            speakerRule = new VisualElement { pickingMode = PickingMode.Ignore };
            speakerRule.style.width = 52;
            speakerRule.style.height = 1.5f;
            speakerRule.style.backgroundColor = new Color(GoldAccent.r, GoldAccent.g, GoldAccent.b, 0.58f);
            speakerRule.style.marginBottom = 8;
            dialogueBox.Add(speakerRule);

            bodyLabel = MakeLabel(string.Empty, 23.5f, BodyIvory, useDisplay: false);
            bodyLabel.style.unityTextAlign = TextAnchor.UpperLeft;
            bodyLabel.style.whiteSpace = WhiteSpace.Normal;
            dialogueBox.Add(bodyLabel);

            hintRow = new VisualElement { pickingMode = PickingMode.Ignore };
            hintRow.style.flexDirection = FlexDirection.Row;
            hintRow.style.alignItems = Align.Center;
            hintRow.style.alignSelf = Align.FlexEnd;
            hintRow.style.marginTop = 9;
            hintRow.style.opacity = 0f;
            dialogueBox.Add(hintRow);

            var key = MakeLabel("E / Enter", 11.5f, Color.white, useDisplay: true);
            key.style.backgroundColor = new Color(1f, 1f, 1f, 0.16f);
            key.style.paddingLeft = 8;
            key.style.paddingRight = 8;
            key.style.paddingTop = 2;
            key.style.paddingBottom = 2;
            key.style.borderTopLeftRadius = 5;
            key.style.borderTopRightRadius = 5;
            key.style.borderBottomLeftRadius = 5;
            key.style.borderBottomRightRadius = 5;
            var rim = new Color(1f, 1f, 1f, 0.72f);
            key.style.borderTopWidth = 1f;
            key.style.borderBottomWidth = 1.6f;
            key.style.borderLeftWidth = 1f;
            key.style.borderRightWidth = 1f;
            key.style.borderTopColor = rim;
            key.style.borderBottomColor = rim;
            key.style.borderLeftColor = rim;
            key.style.borderRightColor = rim;
            key.style.marginRight = 8;
            hintRow.Add(key);

            hintRow.Add(MakeLabel("Lanjutkan", 13.5f, new Color(1f, 1f, 1f, 0.92f), useDisplay: true));

            docRoot.Add(root);
        }

        public void ShowLine(string speaker, string text, Texture2D portrait, Action onContinue, Color? accent = null)
        {
            EnsureBuilt();
            Color accentColor = accent ?? GoldAccent;
            bool portraitChanged = activePortrait != portrait;

            speakerLabel.text = string.IsNullOrEmpty(speaker) ? "Sagara" : speaker;
            speakerLabel.style.color = accentColor;
            speakerRule.style.backgroundColor = new Color(accentColor.r, accentColor.g, accentColor.b, 0.58f);

            activePortrait = portrait;
            fullText = text ?? string.Empty;
            typedChars = 0f;
            bodyLabel.text = string.Empty;
            hintRow.style.opacity = 0f;
            onContinueRequested = onContinue;

            bool hasPortrait = portrait != null;
            dialogueBox.style.left = Length.Percent(hasPortrait ? 31.5f : 10f);
            RefreshPortraitLayout();

            if (!isVisible)
            {
                isVisible = true;
                fadeAlpha = 0f;
                targetAlpha = 1f;
                root.style.display = DisplayStyle.Flex;
                root.style.opacity = 0f;
                portraitSettle = 1f;
            }
            else if (portraitChanged && hasPortrait)
            {
                portraitSettle = 0.65f;
            }
        }

        /// <summary>
        /// If the line is still typing, reveals the full line cleanly first.
        /// Otherwise invokes the registered continuation callback.
        /// </summary>
        public void RequestAdvanceOrComplete()
        {
            if (!isVisible) return;

            if (!IsLineComplete)
            {
                typedChars = fullText.Length;
                bodyLabel.text = fullText;
                hintRow.style.opacity = 0.94f;
                return;
            }

            Action cb = onContinueRequested;
            cb?.Invoke();
        }

        public void Hide(bool immediate = false)
        {
            onContinueRequested = null;
            targetAlpha = 0f;
            if (immediate || root == null)
            {
                isVisible = false;
                fadeAlpha = 0f;
                activePortrait = null;
                if (root != null)
                {
                    root.style.opacity = 0f;
                    root.style.display = DisplayStyle.None;
                }
            }
        }

        private void Update()
        {
            if (root == null) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

            if (isVisible || fadeAlpha > 0.001f)
            {
                fadeAlpha = Mathf.MoveTowards(fadeAlpha, targetAlpha, dt * (targetAlpha > fadeAlpha ? 3.2f : 3.8f));
                root.style.opacity = fadeAlpha;
                if (targetAlpha <= 0f && fadeAlpha <= 0.001f)
                {
                    isVisible = false;
                    activePortrait = null;
                    root.style.display = DisplayStyle.None;
                    return;
                }
            }

            if (!isVisible) return;

            if (!IsLineComplete)
            {
                typedChars = Mathf.Min(fullText.Length, typedChars + TypeSpeed * dt);
                bodyLabel.text = fullText.Substring(0, Mathf.FloorToInt(typedChars));
                if (IsLineComplete)
                {
                    hintRow.style.opacity = 0.94f;
                }
            }

            if (portraitSettle > 0f)
            {
                portraitSettle = Mathf.MoveTowards(portraitSettle, 0f, dt * 3.8f);
                float slideX = -portraitSettle * 18f;
                float scaleBump = 1f + Mathf.Sin(portraitSettle * Mathf.PI) * 0.02f;
                portraitImage.style.translate = new Translate(slideX, 0f, 0f);
                portraitImage.style.scale = new Scale(new Vector3(scaleBump, scaleBump, 1f));
            }
            else if (portraitImage != null)
            {
                portraitImage.style.translate = new Translate(0f, 0f, 0f);
                portraitImage.style.scale = new Scale(Vector3.one);
            }
        }

        private void RefreshPortraitLayout()
        {
            if (root == null || portraitImage == null) return;
            float viewH = root.layout.height > 10f ? root.layout.height : 720f;
            PortraitFramingUtility.ApplyCinematicPortrait(portraitImage, activePortrait, viewH, 0.62f, 2.6f);
        }

        private Label MakeLabel(string text, float size, Color col, bool useDisplay)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            l.style.fontSize = size;
            l.style.color = col;
            l.style.marginTop = 0;
            l.style.marginBottom = 0;
            l.style.marginLeft = 0;
            l.style.marginRight = 0;
            l.style.paddingTop = 0;
            l.style.paddingBottom = 0;
            l.style.paddingLeft = 0;
            l.style.paddingRight = 0;
            l.style.textShadow = new TextShadow
            {
                offset = new Vector2(0f, 2f),
                blurRadius = 5f,
                color = new Color(0.02f, 0.01f, 0.02f, 0.88f)
            };
            if (useDisplay && displayFont) l.style.unityFontDefinition = FontDefinition.FromSDFFont(displayFont);
            else if (!useDisplay && bodyFont) l.style.unityFontDefinition = FontDefinition.FromSDFFont(bodyFont);
            return l;
        }

        private static void DrawFadeScrim(MeshGenerationContext ctx)
        {
            Rect r = ctx.visualElement.contentRect;
            if (r.width < 10f || r.height < 10f) return;
            var mesh = ctx.Allocate(6, 12);
            var top = new Color32(6, 10, 18, 0);
            var mid = new Color32(6, 10, 18, 132);
            var bot = new Color32(6, 10, 18, 220);
            float my = r.height * 0.42f;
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

        private static void DrawDiamond(MeshGenerationContext ctx)
        {
            Rect r = ctx.visualElement.contentRect;
            float cx = r.width * 0.5f;
            float cy = r.height * 0.5f;
            float s = Mathf.Min(cx, cy) - 0.5f;
            var p = ctx.painter2D;
            p.fillColor = GoldAccent;
            p.BeginPath();
            p.MoveTo(new Vector2(cx, cy - s));
            p.LineTo(new Vector2(cx + s, cy));
            p.LineTo(new Vector2(cx, cy + s));
            p.LineTo(new Vector2(cx - s, cy));
            p.ClosePath();
            p.Fill();
        }
    }
}
