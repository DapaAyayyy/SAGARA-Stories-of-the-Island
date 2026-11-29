using System;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace Sagara.MainMenu
{
    /// <summary>
    /// Second-order damped harmonic oscillator (Hooke's Law spring) for tactile, interruptible UI motion.
    /// Runs strictly on unscaled time so feel remains identical across framerates and pause states,
    /// with restrained damping that eliminates excessive bouncing or state drift during rapid inputs.
    /// </summary>
    public struct UiSpring
    {
        public float Value;
        public float Target;
        public float Velocity;
        public float Stiffness;
        public float Damping;

        public UiSpring(float initial, float stiffness = 360f, float damping = 26f)
        {
            Value = initial;
            Target = initial;
            Velocity = 0f;
            Stiffness = stiffness;
            Damping = damping;
        }

        public void Snap(float value)
        {
            Value = value;
            Target = value;
            Velocity = 0f;
        }

        public void Impulse(float velocityDelta)
        {
            Velocity += velocityDelta;
        }

        public float Step(float unscaledDt)
        {
            float dt = Mathf.Min(unscaledDt, 0.033f);
            if (dt <= 0f) return Value;

            const int subSteps = 2;
            float h = dt / subSteps;
            for (int i = 0; i < subSteps; i++)
            {
                float force = (Target - Value) * Stiffness;
                float damp = -Velocity * Damping;
                Velocity += (force + damp) * h;
                Value += Velocity * h;
            }
            return Value;
        }
    }

    /// <summary>
    /// Loads and caches SAGARA's refined two-part sculpted bisque-clay UI suite from Resources/MainMenuUI/.
    /// Separating stationary extruded clay base walls from movable sculpted top caps enables authentic
    /// physical button depression where exposed 3D thickness literally collapses into the base on press.
    /// </summary>
    public sealed class SagaraClayAssets
    {
        // Main Menu plaque caps & stationary 3D base walls (518x80 inside 518x86 physical seat)
        public Texture2D PlaqueIdle { get; }
        public Texture2D PlaquePrimaryIdle { get; }
        public Texture2D PlaqueSelected { get; }
        public Texture2D PlaquePressed { get; }
        public Texture2D PlaqueDisabled { get; }
        public Texture2D PlaqueBaseIdle { get; }
        public Texture2D PlaqueBasePrimaryIdle { get; }
        public Texture2D PlaqueBaseSelected { get; }
        public Texture2D PlaqueBaseDisabled { get; }

        // Modal action caps & stationary 3D base walls (292x62 inside 292x68 physical seat)
        public Texture2D ActionIdle { get; }
        public Texture2D ActionSelected { get; }
        public Texture2D ActionCaution { get; }
        public Texture2D ActionDisabled { get; }
        public Texture2D ActionBaseIdle { get; }
        public Texture2D ActionBaseSelected { get; }
        public Texture2D ActionBaseCaution { get; }
        public Texture2D ActionBaseDisabled { get; }

        // Resolution pebble caps & stationary 3D base walls (54x44 inside 54x48 physical seat)
        public Texture2D PebbleIdle { get; }
        public Texture2D PebbleSelected { get; }
        public Texture2D PebbleBaseIdle { get; }
        public Texture2D PebbleBaseSelected { get; }

        // Refined single-bevel sculpted clay boards & carved controls
        public Texture2D PanelSettings { get; }
        public Texture2D PanelCredits { get; }
        public Texture2D PanelCompact { get; }
        public Texture2D RecessTray { get; }
        public Texture2D TrackSegmented { get; }
        public Texture2D TrackToggle { get; }
        public Texture2D TrackValuePill { get; }
        public Texture2D SegmentActive { get; }

        public Texture2D SliderGroove { get; }
        public Texture2D SliderFill { get; }
        public Texture2D SliderKnob { get; }

        public Texture2D Frangipani { get; }
        public Texture2D SoftShadow { get; }
        public Texture2D Sheen { get; }
        public Texture2D LeftStageScrim { get; }

        public SagaraClayAssets()
        {
            PlaqueIdle = Resources.Load<Texture2D>("MainMenuUI/UI_ClayPlaque_Idle");
            PlaquePrimaryIdle = Resources.Load<Texture2D>("MainMenuUI/UI_ClayPlaque_PrimaryIdle");
            PlaqueSelected = Resources.Load<Texture2D>("MainMenuUI/UI_ClayPlaque_Selected");
            PlaquePressed = Resources.Load<Texture2D>("MainMenuUI/UI_ClayPlaque_Pressed");
            PlaqueDisabled = Resources.Load<Texture2D>("MainMenuUI/UI_ClayPlaque_Disabled");
            PlaqueBaseIdle = Resources.Load<Texture2D>("MainMenuUI/UI_ClayPlaque_BaseIdle");
            PlaqueBasePrimaryIdle = Resources.Load<Texture2D>("MainMenuUI/UI_ClayPlaque_BasePrimaryIdle");
            PlaqueBaseSelected = Resources.Load<Texture2D>("MainMenuUI/UI_ClayPlaque_BaseSelected");
            PlaqueBaseDisabled = Resources.Load<Texture2D>("MainMenuUI/UI_ClayPlaque_BaseDisabled");

            ActionIdle = Resources.Load<Texture2D>("MainMenuUI/UI_ClayAction_Idle");
            ActionSelected = Resources.Load<Texture2D>("MainMenuUI/UI_ClayAction_Selected");
            ActionCaution = Resources.Load<Texture2D>("MainMenuUI/UI_ClayAction_Caution");
            ActionDisabled = Resources.Load<Texture2D>("MainMenuUI/UI_ClayAction_Disabled");
            ActionBaseIdle = Resources.Load<Texture2D>("MainMenuUI/UI_ClayAction_BaseIdle");
            ActionBaseSelected = Resources.Load<Texture2D>("MainMenuUI/UI_ClayAction_BaseSelected");
            ActionBaseCaution = Resources.Load<Texture2D>("MainMenuUI/UI_ClayAction_BaseCaution");
            ActionBaseDisabled = Resources.Load<Texture2D>("MainMenuUI/UI_ClayAction_BaseDisabled");

            PebbleIdle = Resources.Load<Texture2D>("MainMenuUI/UI_ClayPebble_Idle");
            PebbleSelected = Resources.Load<Texture2D>("MainMenuUI/UI_ClayPebble_Selected");
            PebbleBaseIdle = Resources.Load<Texture2D>("MainMenuUI/UI_ClayPebble_BaseIdle");
            PebbleBaseSelected = Resources.Load<Texture2D>("MainMenuUI/UI_ClayPebble_BaseSelected");

            PanelSettings = Resources.Load<Texture2D>("MainMenuUI/UI_ClayPanel_Settings");
            PanelCredits = Resources.Load<Texture2D>("MainMenuUI/UI_ClayPanel_Credits");
            PanelCompact = Resources.Load<Texture2D>("MainMenuUI/UI_ClayPanel_Compact");
            RecessTray = Resources.Load<Texture2D>("MainMenuUI/UI_ClayRecess_Tray");
            TrackSegmented = Resources.Load<Texture2D>("MainMenuUI/UI_ClayTrack_Segmented");
            TrackToggle = Resources.Load<Texture2D>("MainMenuUI/UI_ClayTrack_Toggle");
            TrackValuePill = Resources.Load<Texture2D>("MainMenuUI/UI_ClayTrack_ValuePill");
            SegmentActive = Resources.Load<Texture2D>("MainMenuUI/UI_ClaySegment_Active");

            SliderGroove = Resources.Load<Texture2D>("MainMenuUI/UI_ClaySlider_Groove");
            SliderFill = Resources.Load<Texture2D>("MainMenuUI/UI_ClaySlider_Fill");
            SliderKnob = Resources.Load<Texture2D>("MainMenuUI/UI_ClaySliderKnob");

            Frangipani = Resources.Load<Texture2D>("MainMenuUI/UI_ClayFrangipani");
            SoftShadow = Resources.Load<Texture2D>("MainMenuUI/UI_ClaySoftShadow");
            Sheen = Resources.Load<Texture2D>("MainMenuUI/UI_Ribbon_Sheen");
            LeftStageScrim = Resources.Load<Texture2D>("MainMenuUI/UI_LeftStageScrim");
        }
    }

    public enum ClayButtonVariant
    {
        MainMenuPrimary,   // Start Adventure: subtle warm sand-honey idle -> baked terracotta active
        MainMenuStandard,  // Settings / Credits / Exit Game: ivory-clay idle -> baked terracotta active
        ModalPrimary,      // Back / Cancel: warm terracotta primary emphasis
        ModalSecondary,    // Reset to Default: ivory-clay idle -> baked terracotta active, limestone disabled
        ModalCaution,      // Exit Game confirm: serene ivory idle -> restrained warm chestnut-sienna active
        SmallPebble        // Compact < > resolution steppers
    }

    /// <summary>
    /// Physical 3D two-part sculpted matte-clay keycap button:
    /// - Grounded contact shadow remains on the background plane and contracts/darkens as the keycap descends.
    /// - Stationary extruded 3D clay base wall anchors depth on the surface.
    /// - Raised sculpted top face cap elevates subtly on hover/focus and physically depresses INTO its base
    ///   wall when pressed (collapsing visible 3D rim thickness from ~6px to ~1.4px), recovering smoothly
    ///   without cartoon bounce.
    /// </summary>
    public sealed class SculptedClayButton
    {
        public VisualElement Root { get; }
        public Label Label { get; }
        public int Index { get; }

        private readonly VisualElement contactShadow;
        private readonly VisualElement baseLipStack;
        private readonly VisualElement baseIdleLayer;
        private readonly VisualElement baseSelectedLayer;
        private readonly VisualElement baseDisabledLayer;

        private readonly VisualElement faceCapStack;
        private readonly VisualElement capIdleLayer;
        private readonly VisualElement capSelectedLayer;
        private readonly VisualElement capPressedLayer;
        private readonly VisualElement capDisabledLayer;
        private readonly VisualElement sheenLayer;

        private readonly float slideOnHoverPx;
        private readonly float lipDepthPx;
        private readonly float pressTravelPx;
        private readonly float hoverElevatePx;
        private readonly bool alwaysWarmPrimary;

        private readonly Color idleTextColor;
        private readonly Color activeTextColor;
        private readonly Color disabledTextColor;
        private readonly TextShadow idleShadow;
        private readonly TextShadow activeShadow;

        private UiSpring activeSpring = new UiSpring(0f, stiffness: 310f, damping: 25f);
        private UiSpring pressSpring = new UiSpring(0f, stiffness: 560f, damping: 32f);
        private UiSpring slideXSpring = new UiSpring(0f, stiffness: 320f, damping: 25f);
        private UiSpring capYSpring = new UiSpring(0f, stiffness: 430f, damping: 28f);
        private UiSpring scaleSpring = new UiSpring(1f, stiffness: 420f, damping: 29f);
        private UiSpring sheenXSpring = new UiSpring(-42f, stiffness: 165f, damping: 22f);

        private bool hovered;
        private bool focused;
        private bool pressed;
        private bool disabled;
        private float sheenFlashTimer;

        public float CurrentCapY => capYSpring.Value;
        public float CurrentSlideX => slideXSpring.Value;
        public bool IsPressed => pressed;
        public bool IsDisabled => disabled;
        public bool IsActive => !disabled && (hovered || focused);

        private readonly Action onClick;
        private readonly Action onHoverAudio;
        private readonly Action onPressAudio;
        private readonly Action onConfirmAudio;
        private readonly Action onDisabledAudio;

        public event Action<SculptedClayButton> OnMouseHoverEnter;
        public event Action<SculptedClayButton> OnPressedStateChanged;
        public event Action<SculptedClayButton> OnActivated;

        public SculptedClayButton(
            int index,
            string name,
            string text,
            ClayButtonVariant variant,
            SagaraClayAssets assets,
            FontAsset font,
            float width,
            float height,
            float fontSize,
            float slideOnHoverPx,
            bool leftAlignLabel,
            Action onClick,
            Action onHoverAudio,
            Action onPressAudio,
            Action onConfirmAudio,
            Action onDisabledAudio = null)
        {
            Index = index;
            this.slideOnHoverPx = slideOnHoverPx;
            this.onClick = onClick;
            this.onHoverAudio = onHoverAudio;
            this.onPressAudio = onPressAudio;
            this.onConfirmAudio = onConfirmAudio;
            this.onDisabledAudio = onDisabledAudio;

            alwaysWarmPrimary = variant == ClayButtonVariant.ModalPrimary;

            float cornerRadius;
            Texture2D capIdle, capSel, capPress, capDis;
            Texture2D baseIdle, baseSel, baseDis;

            switch (variant)
            {
                case ClayButtonVariant.MainMenuPrimary:
                    lipDepthPx = 6f;
                    pressTravelPx = 4.6f;
                    hoverElevatePx = 2.2f;
                    cornerRadius = 18f;
                    capIdle = assets.PlaquePrimaryIdle;
                    capSel = assets.PlaqueSelected;
                    capPress = assets.PlaquePressed;
                    capDis = assets.PlaqueDisabled;
                    baseIdle = assets.PlaqueBasePrimaryIdle;
                    baseSel = assets.PlaqueBaseSelected;
                    baseDis = assets.PlaqueBaseDisabled;
                    idleTextColor = new Color(0.310f, 0.175f, 0.095f, 1f);
                    activeTextColor = new Color(1.000f, 0.990f, 0.968f, 1f);
                    disabledTextColor = new Color(0.490f, 0.445f, 0.400f, 0.78f);
                    break;
                case ClayButtonVariant.ModalPrimary:
                    lipDepthPx = 5.5f;
                    pressTravelPx = 4.0f;
                    hoverElevatePx = 1.9f;
                    cornerRadius = 16f;
                    capIdle = assets.ActionSelected;
                    capSel = assets.ActionSelected;
                    capPress = assets.ActionSelected;
                    capDis = assets.ActionDisabled;
                    baseIdle = assets.ActionBaseSelected;
                    baseSel = assets.ActionBaseSelected;
                    baseDis = assets.ActionBaseDisabled;
                    idleTextColor = new Color(1.000f, 0.988f, 0.958f, 1f);
                    activeTextColor = Color.white;
                    disabledTextColor = new Color(0.490f, 0.445f, 0.400f, 0.78f);
                    break;
                case ClayButtonVariant.ModalCaution:
                    lipDepthPx = 5.5f;
                    pressTravelPx = 4.0f;
                    hoverElevatePx = 1.9f;
                    cornerRadius = 16f;
                    capIdle = assets.ActionIdle;
                    capSel = assets.ActionCaution;
                    capPress = assets.ActionCaution;
                    capDis = assets.ActionDisabled;
                    baseIdle = assets.ActionBaseIdle;
                    baseSel = assets.ActionBaseCaution;
                    baseDis = assets.ActionBaseDisabled;
                    idleTextColor = new Color(0.345f, 0.210f, 0.145f, 1f);
                    activeTextColor = new Color(1.000f, 0.988f, 0.962f, 1f);
                    disabledTextColor = new Color(0.490f, 0.445f, 0.400f, 0.78f);
                    break;
                case ClayButtonVariant.ModalSecondary:
                    lipDepthPx = 5.5f;
                    pressTravelPx = 4.0f;
                    hoverElevatePx = 1.9f;
                    cornerRadius = 16f;
                    capIdle = assets.ActionIdle;
                    capSel = assets.ActionSelected;
                    capPress = assets.ActionSelected;
                    capDis = assets.ActionDisabled;
                    baseIdle = assets.ActionBaseIdle;
                    baseSel = assets.ActionBaseSelected;
                    baseDis = assets.ActionBaseDisabled;
                    idleTextColor = new Color(0.305f, 0.195f, 0.125f, 1f);
                    activeTextColor = new Color(1.000f, 0.990f, 0.968f, 1f);
                    disabledTextColor = new Color(0.485f, 0.445f, 0.405f, 0.80f);
                    break;
                case ClayButtonVariant.SmallPebble:
                    lipDepthPx = 4.0f;
                    pressTravelPx = 3.0f;
                    hoverElevatePx = 1.5f;
                    cornerRadius = 13f;
                    capIdle = assets.PebbleIdle;
                    capSel = assets.PebbleSelected;
                    capPress = assets.PebbleSelected;
                    capDis = assets.PebbleIdle;
                    baseIdle = assets.PebbleBaseIdle;
                    baseSel = assets.PebbleBaseSelected;
                    baseDis = assets.PebbleBaseIdle;
                    idleTextColor = new Color(0.305f, 0.195f, 0.125f, 1f);
                    activeTextColor = new Color(1.000f, 0.990f, 0.968f, 1f);
                    disabledTextColor = new Color(0.485f, 0.445f, 0.405f, 0.75f);
                    break;
                default: // MainMenuStandard
                    lipDepthPx = 6f;
                    pressTravelPx = 4.6f;
                    hoverElevatePx = 2.2f;
                    cornerRadius = 18f;
                    capIdle = assets.PlaqueIdle;
                    capSel = assets.PlaqueSelected;
                    capPress = assets.PlaquePressed;
                    capDis = assets.PlaqueDisabled;
                    baseIdle = assets.PlaqueBaseIdle;
                    baseSel = assets.PlaqueBaseSelected;
                    baseDis = assets.PlaqueBaseDisabled;
                    idleTextColor = new Color(0.295f, 0.188f, 0.118f, 1f);
                    activeTextColor = new Color(1.000f, 0.990f, 0.968f, 1f);
                    disabledTextColor = new Color(0.490f, 0.445f, 0.400f, 0.78f);
                    break;
            }

            float capHeight = Mathf.Max(20f, height - lipDepthPx);

            idleShadow = new TextShadow { offset = new Vector2(0f, 0.8f), blurRadius = 0.5f, color = new Color(1f, 0.98f, 0.93f, 0.42f) };
            activeShadow = new TextShadow { offset = new Vector2(0f, 1.5f), blurRadius = 2.8f, color = new Color(0.28f, 0.11f, 0.04f, 0.48f) };

            Root = new VisualElement { name = name };
            Root.style.width = width;
            Root.style.height = height;
            Root.style.overflow = Overflow.Visible;

            // 1. Grounded contact shadow resting directly on the background surface
            //    (Disabled on compact SmallPebble 3D keycaps like ESC and < > where the 3D clay base wall alone looks sharpest!)
            contactShadow = new VisualElement { name = "ContactShadow", pickingMode = PickingMode.Ignore };
            contactShadow.style.position = Position.Absolute;
            contactShadow.style.left = -10f;
            contactShadow.style.width = width + 20f;
            contactShadow.style.height = capHeight + 10f;
            contactShadow.style.top = lipDepthPx + 1f;
            if (assets.SoftShadow)
            {
                contactShadow.style.backgroundImage = Background.FromTexture2D(assets.SoftShadow);
                contactShadow.style.backgroundSize = new BackgroundSize(Length.Percent(100f), Length.Percent(100f));
            }
            contactShadow.style.opacity = variant == ClayButtonVariant.SmallPebble ? 0f : 0.72f;
            if (variant == ClayButtonVariant.SmallPebble) contactShadow.style.display = DisplayStyle.None;
            Root.Add(contactShadow);

            // 2. Stationary extruded 3D clay base wall (anchors thickness while cap moves into it!)
            baseLipStack = new VisualElement { name = "ClayBaseWall", pickingMode = PickingMode.Ignore };
            baseLipStack.style.position = Position.Absolute;
            baseLipStack.style.left = 0f;
            baseLipStack.style.top = lipDepthPx;
            baseLipStack.style.width = width;
            baseLipStack.style.height = capHeight;
            Root.Add(baseLipStack);

            baseIdleLayer = CreateSpriteLayer("BaseIdle", baseIdle, alwaysWarmPrimary ? 0f : 1f);
            baseLipStack.Add(baseIdleLayer);

            baseSelectedLayer = CreateSpriteLayer("BaseSelected", baseSel, alwaysWarmPrimary ? 1f : 0f);
            baseLipStack.Add(baseSelectedLayer);

            baseDisabledLayer = CreateSpriteLayer("BaseDisabled", baseDis, 0f);
            baseLipStack.Add(baseDisabledLayer);

            // 3. Movable sculpted top clay face cap (elevates on hover, physically plunges into base on press!)
            faceCapStack = new VisualElement { name = "ClayFaceCap", pickingMode = PickingMode.Ignore };
            faceCapStack.style.position = Position.Absolute;
            faceCapStack.style.left = 0f;
            faceCapStack.style.top = 0f;
            faceCapStack.style.width = width;
            faceCapStack.style.height = capHeight;
            faceCapStack.style.alignItems = leftAlignLabel ? Align.FlexStart : Align.Center;
            faceCapStack.style.justifyContent = Justify.Center;
            faceCapStack.style.overflow = Overflow.Hidden;
            faceCapStack.style.borderTopLeftRadius = cornerRadius;
            faceCapStack.style.borderTopRightRadius = cornerRadius;
            faceCapStack.style.borderBottomLeftRadius = cornerRadius;
            faceCapStack.style.borderBottomRightRadius = cornerRadius;
            Root.Add(faceCapStack);

            capIdleLayer = CreateSpriteLayer("CapIdle", capIdle, alwaysWarmPrimary ? 0f : 1f);
            faceCapStack.Add(capIdleLayer);

            capSelectedLayer = CreateSpriteLayer("CapSelected", capSel, alwaysWarmPrimary ? 1f : 0f);
            faceCapStack.Add(capSelectedLayer);

            capPressedLayer = CreateSpriteLayer("CapPressed", capPress, 0f);
            faceCapStack.Add(capPressedLayer);

            capDisabledLayer = CreateSpriteLayer("CapDisabled", capDis, 0f);
            faceCapStack.Add(capDisabledLayer);

            // Subtle warm sunlit sheen gliding across the bisque-clay top plateau
            sheenLayer = new VisualElement { name = "SunlitSheen", pickingMode = PickingMode.Ignore };
            sheenLayer.style.position = Position.Absolute;
            sheenLayer.style.left = Length.Percent(-42f);
            sheenLayer.style.top = 0f;
            sheenLayer.style.width = Length.Percent(48f);
            sheenLayer.style.height = Length.Percent(100f);
            sheenLayer.style.opacity = 0f;
            if (assets.Sheen)
            {
                sheenLayer.style.backgroundImage = Background.FromTexture2D(assets.Sheen);
                sheenLayer.style.backgroundSize = new BackgroundSize(Length.Percent(100f), Length.Percent(100f));
            }
            faceCapStack.Add(sheenLayer);

            // Optically centered label riding strictly on the moving top face cap!
            Label = new Label(text) { pickingMode = PickingMode.Ignore };
            if (font) Label.style.unityFontDefinition = FontDefinition.FromSDFFont(font);
            Label.style.fontSize = fontSize;
            Label.style.unityFontStyleAndWeight = FontStyle.Bold;
            Label.style.letterSpacing = variant == ClayButtonVariant.MainMenuPrimary ? 0.65f : 0.45f;
            Label.style.color = idleTextColor;
            Label.style.textShadow = alwaysWarmPrimary ? activeShadow : idleShadow;
            Label.style.unityTextAlign = leftAlignLabel ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
            if (leftAlignLabel) Label.style.paddingLeft = 52f;
            Label.style.paddingBottom = variant == ClayButtonVariant.SmallPebble ? 3f : 2f;
            Label.style.marginTop = 0;
            Label.style.marginBottom = 0;
            faceCapStack.Add(Label);

            WirePointers();
        }

        private static VisualElement CreateSpriteLayer(string name, Texture2D tex, float initialOpacity)
        {
            var el = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            el.StretchToParentSize();
            if (tex)
            {
                el.style.backgroundImage = Background.FromTexture2D(tex);
                el.style.backgroundSize = new BackgroundSize(Length.Percent(100f), Length.Percent(100f));
            }
            el.style.opacity = initialOpacity;
            return el;
        }

        private void WirePointers()
        {
            Root.RegisterCallback<MouseEnterEvent>(_ =>
            {
                if (disabled) return;
                hovered = true;
                TriggerHoverLift();
                onHoverAudio?.Invoke();
                OnMouseHoverEnter?.Invoke(this);
            });

            Root.RegisterCallback<MouseLeaveEvent>(_ =>
            {
                hovered = false;
                if (pressed)
                {
                    pressed = false;
                    OnPressedStateChanged?.Invoke(this);
                }
            });

            Root.RegisterCallback<PointerDownEvent>(evt =>
            {
                evt.StopPropagation();
                if (disabled)
                {
                    slideXSpring.Impulse(-65f);
                    onDisabledAudio?.Invoke();
                    return;
                }
                pressed = true;
                Root.CapturePointer(evt.pointerId);
                capYSpring.Impulse(26f);
                onPressAudio?.Invoke();
                OnPressedStateChanged?.Invoke(this);
            });

            Root.RegisterCallback<PointerUpEvent>(evt =>
            {
                evt.StopPropagation();
                if (Root.HasPointerCapture(evt.pointerId)) Root.ReleasePointer(evt.pointerId);
                if (!pressed) return;
                pressed = false;
                OnPressedStateChanged?.Invoke(this);
                if (disabled) return;

                bool inside = Root.localBound.Contains(evt.localPosition) || hovered;
                TriggerTactileRelease();
                if (inside)
                {
                    onConfirmAudio?.Invoke();
                    OnActivated?.Invoke(this);
                    onClick?.Invoke();
                }
            });

            Root.RegisterCallback<PointerCaptureOutEvent>(_ =>
            {
                if (pressed)
                {
                    pressed = false;
                    OnPressedStateChanged?.Invoke(this);
                }
            });

            Root.RegisterCallback<ClickEvent>(evt => evt.StopPropagation());
        }

        private void TriggerHoverLift()
        {
            capYSpring.Impulse(-12f);
            sheenXSpring.Snap(-42f);
            sheenXSpring.Target = 128f;
        }

        private void TriggerTactileRelease()
        {
            sheenFlashTimer = 0.22f;
            sheenXSpring.Snap(-36f);
            sheenXSpring.Target = 132f;
            capYSpring.Impulse(-22f);
        }

        public void SetFocused(bool isFocused, bool playAudio = false)
        {
            if (disabled) isFocused = false;
            if (focused == isFocused) return;
            focused = isFocused;
            if (focused)
            {
                TriggerHoverLift();
                if (playAudio) onHoverAudio?.Invoke();
            }
        }

        public void SetDisabled(bool isDisabled)
        {
            disabled = isDisabled;
            if (disabled)
            {
                hovered = false;
                focused = false;
                pressed = false;
            }
        }

        public void SetHoveredProgrammatic(bool isHovered, bool playAudio = true)
        {
            if (disabled || hovered == isHovered) return;
            hovered = isHovered;
            if (hovered)
            {
                TriggerHoverLift();
                if (playAudio) onHoverAudio?.Invoke();
            }
        }

        public void SetPressedProgrammatic(bool isPressed, bool playAudio = true)
        {
            if (disabled)
            {
                if (isPressed)
                {
                    slideXSpring.Impulse(-65f);
                    if (playAudio) onDisabledAudio?.Invoke();
                }
                return;
            }
            if (isPressed && !pressed)
            {
                pressed = true;
                capYSpring.Impulse(26f);
                if (playAudio) onPressAudio?.Invoke();
                OnPressedStateChanged?.Invoke(this);
            }
            else if (!isPressed && pressed)
            {
                pressed = false;
                OnPressedStateChanged?.Invoke(this);
                TriggerTactileRelease();
            }
        }

        public void TriggerKeyboardActivate()
        {
            if (disabled)
            {
                slideXSpring.Impulse(-65f);
                onDisabledAudio?.Invoke();
                return;
            }
            onPressAudio?.Invoke();
            capYSpring.Value = pressTravelPx;
            TriggerTactileRelease();
            onConfirmAudio?.Invoke();
            OnActivated?.Invoke(this);
            onClick?.Invoke();
        }

        public void UpdateSpring(float dt)
        {
            bool active = !disabled && (hovered || focused);
            activeSpring.Target = active ? 1f : 0f;
            pressSpring.Target = (!disabled && pressed) ? 1f : 0f;

            if (disabled)
            {
                slideXSpring.Target = 0f;
                capYSpring.Target = lipDepthPx * 0.45f; // Sits flatter & inert in its limestone seat
                scaleSpring.Target = 1f;
            }
            else if (pressed)
            {
                slideXSpring.Target = slideOnHoverPx * 0.72f;
                capYSpring.Target = pressTravelPx; // Physically plunges INTO stationary base wall!
                scaleSpring.Target = 0.996f;       // Dignified ceramic rigidity — zero rubbery squishing
            }
            else if (active)
            {
                slideXSpring.Target = slideOnHoverPx;
                capYSpring.Target = -hoverElevatePx; // Crisp elevation off base seat!
                scaleSpring.Target = 1.014f;
            }
            else
            {
                slideXSpring.Target = 0f;
                capYSpring.Target = 0f;
                scaleSpring.Target = 1f;
            }

            if (sheenFlashTimer > 0f) sheenFlashTimer = Mathf.Max(0f, sheenFlashTimer - dt);

            float a = Mathf.Clamp01(activeSpring.Step(dt));
            float p = Mathf.Clamp01(pressSpring.Step(dt));
            float sx = slideXSpring.Step(dt);
            float cy = capYSpring.Step(dt);
            float sc = scaleSpring.Step(dt);
            float shX = sheenXSpring.Step(dt);

            // Base wall slides horizontally with button and scales gently, staying vertically anchored on ground plane!
            baseLipStack.style.translate = new Translate(sx, 0f, 0f);
            baseLipStack.style.scale = new Scale(new Vector3(sc, sc, 1f));

            // Top face cap moves vertically relative to the stationary base wall -> genuine 3D clay thickness change!
            faceCapStack.style.translate = new Translate(sx, cy, 0f);
            faceCapStack.style.scale = new Scale(new Vector3(sc, sc, 1f));

            // Crossfade both top cap and base wall materials seamlessly!
            if (disabled)
            {
                capIdleLayer.style.opacity = 0f;
                capSelectedLayer.style.opacity = 0f;
                capPressedLayer.style.opacity = 0f;
                capDisabledLayer.style.opacity = 1f;

                baseIdleLayer.style.opacity = 0f;
                baseSelectedLayer.style.opacity = 0f;
                baseDisabledLayer.style.opacity = 1f;
            }
            else
            {
                capDisabledLayer.style.opacity = 0f;
                baseDisabledLayer.style.opacity = 0f;

                float selWeight = alwaysWarmPrimary ? 1f : a;
                capIdleLayer.style.opacity = alwaysWarmPrimary ? 0f : (1f - selWeight * 0.96f) * (1f - p);
                capSelectedLayer.style.opacity = alwaysWarmPrimary ? (1f - p * 0.20f) : selWeight * (1f - p * 0.85f);
                capPressedLayer.style.opacity = alwaysWarmPrimary ? (p * 0.25f) : p;

                baseIdleLayer.style.opacity = alwaysWarmPrimary ? 0f : (1f - selWeight * 0.96f);
                baseSelectedLayer.style.opacity = selWeight;
            }

            // Grounded contact shadow responds physically to cap elevation vs compression:
            // Hover lift -> shadow softens & spreads slightly; Press -> shadow tightens & darkens directly underneath!
            float liftNorm = Mathf.Clamp(-cy / Mathf.Max(1f, hoverElevatePx), -1.6f, 1.2f);
            contactShadow.style.translate = new Translate(sx * 0.92f, liftNorm > 0f ? liftNorm * 1.6f : cy * 0.12f, 0f);
            contactShadow.style.scale = new Scale(new Vector3(
                1f + liftNorm * 0.028f - p * 0.030f,
                1f + liftNorm * 0.055f - p * 0.085f,
                1f));
            contactShadow.style.opacity = disabled
                ? 0.36f
                : Mathf.Clamp01(0.72f - liftNorm * 0.14f + p * 0.18f);

            // Restrained warm sunlit sheen across the raised plateau
            float sheenAlpha = disabled ? 0f : Mathf.Clamp01(a * 0.44f + (sheenFlashTimer > 0f ? 0.34f : 0f)) * (1f - p * 0.72f);
            sheenLayer.style.opacity = sheenAlpha;
            sheenLayer.style.left = Length.Percent(shX);

            // Typography color & shadow track active/pressed state cleanly
            if (disabled)
            {
                Label.style.color = disabledTextColor;
                Label.style.textShadow = idleShadow;
            }
            else
            {
                float textActive = alwaysWarmPrimary ? 1f : Mathf.Max(a, p);
                Label.style.color = Color.Lerp(idleTextColor, activeTextColor, textActive);
                Label.style.textShadow = textActive > 0.45f ? activeShadow : idleShadow;
            }
        }
    }
}
