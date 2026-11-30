using System;
using System.Collections;
using Sagara.DermagaV2;
using Sagara.MainMenu;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace Sagara.Village.Festival
{
    /// <summary>
    /// Aktivitas interaktif "Bakar Ikan Bersama Pak Darma" di Festival Bahari.
    /// Mempertahankan 100% mekanik timing, zona matang, input, progresi 3 ikan, dan audio yang sudah teruji,
    /// sambil menyempurnakan estetika UI kayu-arang gelap hangat sebelumnya menjadi antarmuka handcrafted
    /// bertema bara panggangan malam yang kohesif dengan bahasa visual HUD SAGARA.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FestivalGrillActivity : MonoBehaviour
    {
        private const int TargetFishCount = 3;

        // Warm smoked-teak & glowing charcoal-ember palette (matching nighttime festival & SAGARA coastal HUD)
        private static readonly Color SmokedTeakBg   = new Color(0.115f, 0.082f, 0.068f, 0.92f);
        private static readonly Color SmokedTeakRim  = new Color(0.955f, 0.765f, 0.430f, 0.62f);
        private static readonly Color WarmGoldTitle  = new Color(0.995f, 0.845f, 0.465f, 1.00f);
        private static readonly Color WarmCreamText  = new Color(0.975f, 0.945f, 0.885f, 0.94f);
        private static readonly Color MutedSubText   = new Color(0.840f, 0.765f, 0.655f, 0.85f);
        private static readonly Color CharcoalBed    = new Color(0.075f, 0.048f, 0.038f, 0.98f);
        private static readonly Color IronGrateRib   = new Color(0.320f, 0.220f, 0.165f, 0.42f);
        private static readonly Color EmberOuter     = new Color(0.820f, 0.340f, 0.125f, 0.92f);
        private static readonly Color EmberCore      = new Color(0.985f, 0.665f, 0.215f, 0.95f);
        private static readonly Color EmberHotCenter = new Color(1.000f, 0.895f, 0.560f, 0.72f);
        private static readonly Color SuccessMint    = new Color(0.580f, 0.945f, 0.640f, 1.00f);
        private static readonly Color MissCoral      = new Color(1.000f, 0.655f, 0.475f, 1.00f);

        private VisualElement rootOverlay;
        private VisualElement cardWrap;
        private VisualElement cardPanel;
        private Label titleLabel;
        private Label feedbackLabel;
        private VisualElement keyCapFace;
        private VisualElement trackCanvas;
        private VisualElement pointerKnob;
        private readonly VisualElement[] fishPips = new VisualElement[TargetFishCount];
        private readonly UiSpring[] pipSprings = new UiSpring[TargetFishCount];

        private UiSpring cardScaleSpring = new UiSpring(1f, stiffness: 360f, damping: 24f);
        private UiSpring cardShakeSpring = new UiSpring(0f, stiffness: 520f, damping: 18f);
        private UiSpring keyPressSpring  = new UiSpring(0f, stiffness: 560f, damping: 30f);

        private bool isRunning;
        private float cursorPos;
        private float cursorDir = 1f;
        private float cursorSpeed = 0.82f;
        private float sweetMin = 0.34f;
        private float sweetMax = 0.66f;
        private int cookedCount;
        private float hitFlash;
        private ParticleSystem sizzleBurst;

        public bool IsRunning => isRunning;

        public void BuildOverlay(VisualElement parent, FontAsset displayFont, FontAsset bodyFont)
        {
            if (rootOverlay != null) return;

            rootOverlay = new VisualElement { name = "FestivalGrillUI", pickingMode = PickingMode.Ignore };
            rootOverlay.style.position = Position.Absolute;
            rootOverlay.style.left = 0;
            rootOverlay.style.right = 0;
            rootOverlay.style.top = 0;
            rootOverlay.style.bottom = 0;
            rootOverlay.style.justifyContent = Justify.FlexEnd;
            rootOverlay.style.alignItems = Align.Center;
            rootOverlay.style.paddingBottom = 30;
            rootOverlay.style.display = DisplayStyle.None;
            if (bodyFont) rootOverlay.style.unityFontDefinition = FontDefinition.FromSDFFont(bodyFont);

            // Compact, refined smoked-teak evening grill card leaving the 3D grill & fish completely unobstructed
            cardWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            cardWrap.style.width = 492;
            cardWrap.style.alignItems = Align.Stretch;

            cardPanel = new VisualElement { pickingMode = PickingMode.Ignore };
            cardPanel.style.paddingTop = 16;
            cardPanel.style.paddingBottom = 16;
            cardPanel.style.paddingLeft = 24;
            cardPanel.style.paddingRight = 24;
            cardPanel.generateVisualContent += DrawSmokedTeakPanel;

            // --- Header Row: Warm Gold Title + Subtle Subtitle + 3 Sculpted Ember Medallion Pips ---
            var headRow = new VisualElement { pickingMode = PickingMode.Ignore };
            headRow.style.flexDirection = FlexDirection.Row;
            headRow.style.alignItems = Align.Center;
            headRow.style.justifyContent = Justify.SpaceBetween;
            headRow.style.marginBottom = 11;

            var titleGroup = new VisualElement { pickingMode = PickingMode.Ignore };
            titleGroup.style.flexDirection = FlexDirection.Row;
            titleGroup.style.alignItems = Align.Center;

            var diamond = new VisualElement { pickingMode = PickingMode.Ignore };
            diamond.style.width = 12;
            diamond.style.height = 12;
            diamond.style.marginRight = 8;
            diamond.generateVisualContent += DrawGoldDiamond;
            titleGroup.Add(diamond);

            titleLabel = new Label("BAKAR IKAN") { pickingMode = PickingMode.Ignore };
            titleLabel.style.fontSize = 15.5f;
            titleLabel.style.letterSpacing = 1.6f;
            titleLabel.style.color = WarmGoldTitle;
            titleLabel.style.textShadow = new TextShadow { offset = new Vector2(0f, 1.5f), blurRadius = 3f, color = new Color(0f, 0f, 0f, 0.75f) };
            if (displayFont) titleLabel.style.unityFontDefinition = FontDefinition.FromSDFFont(displayFont);
            titleGroup.Add(titleLabel);

            var subTag = new Label("· Pak Darma") { pickingMode = PickingMode.Ignore };
            subTag.style.fontSize = 13f;
            subTag.style.marginLeft = 7;
            subTag.style.color = MutedSubText;
            titleGroup.Add(subTag);

            headRow.Add(titleGroup);

            var pipsRow = new VisualElement { pickingMode = PickingMode.Ignore };
            pipsRow.style.flexDirection = FlexDirection.Row;
            pipsRow.style.alignItems = Align.Center;
            for (int i = 0; i < TargetFishCount; i++)
            {
                int idx = i;
                pipSprings[idx] = new UiSpring(1f, stiffness: 420f, damping: 22f);
                var pip = new VisualElement { pickingMode = PickingMode.Ignore };
                pip.style.width = 20;
                pip.style.height = 20;
                pip.style.marginLeft = 7;
                pip.generateVisualContent += ctx => DrawEmberMedallionPip(ctx, idx);
                fishPips[idx] = pip;
                pipsRow.Add(pip);
            }
            headRow.Add(pipsRow);
            cardPanel.Add(headRow);

            // --- Handcrafted Charcoal Brazier & Iron Grate Timing Gauge ---
            var trackWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            trackWrap.style.height = 30;
            trackWrap.style.justifyContent = Justify.Center;
            trackWrap.style.marginBottom = 11;
            trackWrap.style.overflow = Overflow.Visible;

            trackCanvas = new VisualElement { pickingMode = PickingMode.Ignore };
            trackCanvas.style.position = Position.Absolute;
            trackCanvas.style.left = 0;
            trackCanvas.style.right = 0;
            trackCanvas.style.top = 2;
            trackCanvas.style.bottom = 2;
            trackCanvas.generateVisualContent += DrawCharcoalBrazierTrack;
            trackWrap.Add(trackCanvas);

            pointerKnob = new VisualElement { pickingMode = PickingMode.Ignore };
            pointerKnob.style.position = Position.Absolute;
            pointerKnob.style.width = 16;
            pointerKnob.style.height = 36;
            pointerKnob.style.top = -3;
            pointerKnob.style.marginLeft = -8;
            pointerKnob.style.left = Length.Percent(10f);
            pointerKnob.generateVisualContent += DrawFacetedPointerNeedle;
            trackWrap.Add(pointerKnob);

            cardPanel.Add(trackWrap);

            // --- Minimal Footer Row: Dynamic Status Feedback + Tactile Dark-Glass Keycap ---
            var footRow = new VisualElement { pickingMode = PickingMode.Ignore };
            footRow.style.flexDirection = FlexDirection.Row;
            footRow.style.justifyContent = Justify.SpaceBetween;
            footRow.style.alignItems = Align.Center;

            feedbackLabel = new Label("Balik saat penanda di bara keemasan") { pickingMode = PickingMode.Ignore };
            feedbackLabel.style.fontSize = 13.5f;
            feedbackLabel.style.color = WarmCreamText;
            footRow.Add(feedbackLabel);

            var hintGroup = new VisualElement { pickingMode = PickingMode.Ignore };
            hintGroup.style.flexDirection = FlexDirection.Row;
            hintGroup.style.alignItems = Align.Center;

            var keySeat = new VisualElement { pickingMode = PickingMode.Ignore };
            keySeat.style.marginRight = 8;
            keySeat.style.paddingBottom = 2;
            keySeat.style.backgroundColor = new Color(0.95f, 0.78f, 0.46f, 0.35f);
            SetRadius(keySeat, 6);

            keyCapFace = new VisualElement { pickingMode = PickingMode.Ignore };
            keyCapFace.style.backgroundColor = new Color(0.24f, 0.17f, 0.13f, 0.96f);
            keyCapFace.style.paddingLeft = 9;
            keyCapFace.style.paddingRight = 9;
            keyCapFace.style.paddingTop = 2;
            keyCapFace.style.paddingBottom = 2;
            keyCapFace.style.borderTopWidth = 1f;
            keyCapFace.style.borderBottomWidth = 1.2f;
            keyCapFace.style.borderLeftWidth = 1f;
            keyCapFace.style.borderRightWidth = 1f;
            var kRim = new Color(0.98f, 0.85f, 0.60f, 0.65f);
            keyCapFace.style.borderTopColor = kRim;
            keyCapFace.style.borderLeftColor = kRim;
            keyCapFace.style.borderRightColor = kRim;
            keyCapFace.style.borderBottomColor = new Color(0.65f, 0.48f, 0.28f, 0.85f);
            SetRadius(keyCapFace, 5);

            var keyLbl = new Label("E / Spasi") { pickingMode = PickingMode.Ignore };
            keyLbl.style.fontSize = 11.5f;
            keyLbl.style.color = Color.white;
            if (displayFont) keyLbl.style.unityFontDefinition = FontDefinition.FromSDFFont(displayFont);
            keyCapFace.Add(keyLbl);
            keySeat.Add(keyCapFace);
            hintGroup.Add(keySeat);

            var actionLbl = new Label("Balik Ikan") { pickingMode = PickingMode.Ignore };
            actionLbl.style.fontSize = 13f;
            actionLbl.style.color = WarmCreamText;
            if (displayFont) actionLbl.style.unityFontDefinition = FontDefinition.FromSDFFont(displayFont);
            hintGroup.Add(actionLbl);

            footRow.Add(hintGroup);
            cardPanel.Add(footRow);

            cardWrap.Add(cardPanel);
            rootOverlay.Add(cardWrap);
            parent.Add(rootOverlay);
        }

        public IEnumerator RunGrillSequence(Transform grillStation, Transform player, Animator mcAnimator, Action onCompleted)
        {
            isRunning = true;
            cookedCount = 0;
            cursorPos = 0.08f;
            cursorDir = 1f;
            hitFlash = 0f;
            cardScaleSpring.Snap(0.94f);
            cardScaleSpring.Target = 1f;
            cardShakeSpring.Snap(0f);
            keyPressSpring.Snap(0f);
            ConfigureRound(0);

            if (grillStation) EnsureSizzleParticles(grillStation);

            if (rootOverlay != null)
            {
                rootOverlay.style.display = DisplayStyle.Flex;
                rootOverlay.style.opacity = 1f;
            }

            RepaintAll();
            feedbackLabel.text = "Balik saat penanda di bara keemasan";
            feedbackLabel.style.color = WarmCreamText;

            // Jeda singkat agar tombol E pemicu interaksi tidak langsung terhitung sebagai input pertama
            yield return new WaitForSecondsRealtime(0.28f);

            while (cookedCount < TargetFishCount)
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                cursorPos += cursorDir * cursorSpeed * dt;
                if (cursorPos >= 0.96f) { cursorPos = 0.96f; cursorDir = -1f; }
                else if (cursorPos <= 0.04f) { cursorPos = 0.04f; cursorDir = 1f; }

                pointerKnob.style.left = Length.Percent(cursorPos * 100f);
                hitFlash = Mathf.MoveTowards(hitFlash, 0f, dt * 2.4f);
                StepSprings(dt);
                pointerKnob.MarkDirtyRepaint();
                trackCanvas.MarkDirtyRepaint();

                Keyboard kb = Keyboard.current;
                bool flipPressed = kb != null && (kb.spaceKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame);
                if (flipPressed)
                {
                    keyPressSpring.Snap(2.2f);
                    keyPressSpring.Target = 0f;

                    if (cursorPos >= sweetMin - 0.03f && cursorPos <= sweetMax + 0.03f)
                    {
                        int flippedIdx = cookedCount;
                        cookedCount++;
                        hitFlash = 1f;
                        cardScaleSpring.Impulse(0.90f);
                        if (flippedIdx < pipSprings.Length) pipSprings[flippedIdx].Impulse(6.5f);

                        if (cookedCount >= TargetFishCount) DermagaUiAudio.PlayFishCatch(true);
                        else DermagaUiAudio.PlayFishHit(cookedCount);

                        if (sizzleBurst) sizzleBurst.Emit(20);
                        if (mcAnimator)
                        {
                            int talkHash = Animator.StringToHash("Talk");
                            if (mcAnimator.HasState(0, talkHash))
                                mcAnimator.CrossFadeInFixedTime(talkHash, 0.15f, 0);
                        }

                        RepaintAll();
                        if (cookedCount < TargetFishCount)
                        {
                            feedbackLabel.text = $"Harum! Ikan {cookedCount}/{TargetFishCount} matang pas";
                            feedbackLabel.style.color = SuccessMint;
                            ConfigureRound(cookedCount);
                            float pause = 0.44f;
                            while (pause > 0f)
                            {
                                float pdt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                                pause -= pdt;
                                hitFlash = Mathf.MoveTowards(hitFlash, 0f, pdt * 2.4f);
                                StepSprings(pdt);
                                trackCanvas.MarkDirtyRepaint();
                                yield return null;
                            }
                            feedbackLabel.text = $"Ikan {cookedCount + 1}/{TargetFishCount} — balik di bara keemasan";
                            feedbackLabel.style.color = WarmCreamText;
                        }
                        else
                        {
                            feedbackLabel.text = "Semua ikan bakar matang sempurna!";
                            feedbackLabel.style.color = WarmGoldTitle;
                            if (mcAnimator)
                            {
                                int vicHash = Animator.StringToHash("Victory");
                                if (mcAnimator.HasState(0, vicHash))
                                    mcAnimator.CrossFadeInFixedTime(vicHash, 0.2f, 0);
                            }
                            float endPause = 1.05f;
                            while (endPause > 0f)
                            {
                                float pdt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                                endPause -= pdt;
                                hitFlash = Mathf.MoveTowards(hitFlash, 0f, pdt * 2.0f);
                                StepSprings(pdt);
                                trackCanvas.MarkDirtyRepaint();
                                yield return null;
                            }
                        }
                    }
                    else
                    {
                        DermagaUiAudio.PlayFishMiss();
                        cardShakeSpring.Impulse(cursorPos < sweetMin ? -105f : 105f);
                        feedbackLabel.text = "Hampir pas—tunggu di zona bara keemasan!";
                        feedbackLabel.style.color = MissCoral;
                    }
                }

                yield return null;
            }

            if (rootOverlay != null) rootOverlay.style.display = DisplayStyle.None;
            isRunning = false;
            onCompleted?.Invoke();
        }

        private void StepSprings(float dt)
        {
            float sc = cardScaleSpring.Step(dt);
            float sh = cardShakeSpring.Step(dt);
            float kp = keyPressSpring.Step(dt);
            cardWrap.style.scale = new Scale(new Vector3(sc, sc, 1f));
            cardWrap.style.translate = new Translate(sh, 0f, 0f);
            if (keyCapFace != null) keyCapFace.style.translate = new Translate(0f, kp, 0f);

            for (int i = 0; i < TargetFishCount; i++)
            {
                float ps = pipSprings[i].Step(dt);
                if (fishPips[i] != null)
                {
                    fishPips[i].style.scale = new Scale(new Vector3(ps, ps, 1f));
                }
            }
        }

        private void ConfigureRound(int roundIndex)
        {
            switch (roundIndex)
            {
                case 0:  sweetMin = 0.34f; sweetMax = 0.66f; cursorSpeed = 0.82f; break;
                case 1:  sweetMin = 0.42f; sweetMax = 0.70f; cursorSpeed = 0.98f; break;
                default: sweetMin = 0.28f; sweetMax = 0.56f; cursorSpeed = 1.12f; break;
            }
            trackCanvas?.MarkDirtyRepaint();
        }

        private void RepaintAll()
        {
            cardPanel?.MarkDirtyRepaint();
            trackCanvas?.MarkDirtyRepaint();
            pointerKnob?.MarkDirtyRepaint();
            for (int i = 0; i < fishPips.Length; i++) fishPips[i]?.MarkDirtyRepaint();
        }

        // =====================================================================
        // HANDCRAFTED SMOKED-TEAK & CHARCOAL-EMBER PAINTER2D VISUALS
        // =====================================================================

        private static void DrawSmokedTeakPanel(MeshGenerationContext ctx)
        {
            float w = ctx.visualElement.resolvedStyle.width;
            float h = ctx.visualElement.resolvedStyle.height;
            if (float.IsNaN(w) || float.IsNaN(h) || w < 30f || h < 20f) return;
            var r = new Rect(0f, 0f, w, h);
            var p = ctx.painter2D;

            // Grounded ambient drop shadow
            p.fillColor = new Color(0.02f, 0.01f, 0.01f, 0.50f);
            RoundedRect(p, new Rect(r.x + 2f, r.y + 5f, r.width - 2f, r.height - 1f), 16f);
            p.Fill();

            // Main dark smoked-teak wood panel body
            p.fillColor = SmokedTeakBg;
            RoundedRect(p, r, 15f);
            p.Fill();

            // Subtle warm bronze inner bevel along upper edge
            p.strokeColor = new Color(1f, 0.84f, 0.54f, 0.22f);
            p.lineWidth = 1.4f;
            p.BeginPath();
            p.MoveTo(new Vector2(r.x + 18f, r.y + 1.5f));
            p.LineTo(new Vector2(r.xMax - 18f, r.y + 1.5f));
            p.Stroke();

            // Outer handcrafted fine golden rim
            p.strokeColor = SmokedTeakRim;
            p.lineWidth = 1.5f;
            RoundedRect(p, new Rect(r.x + 0.75f, r.y + 0.75f, r.width - 1.5f, r.height - 1.5f), 14.5f);
            p.Stroke();

            // Subtle dark carved inner inset hairline
            p.strokeColor = new Color(0.04f, 0.02f, 0.01f, 0.55f);
            p.lineWidth = 1.0f;
            RoundedRect(p, new Rect(r.x + 4.5f, r.y + 4.5f, r.width - 9f, r.height - 9f), 11f);
            p.Stroke();

            // Four subtle bronze corner rivets inside the carved frame
            p.fillColor = new Color(0.95f, 0.77f, 0.45f, 0.36f);
            const float ri = 9.5f;
            Vector2[] rivets =
            {
                new Vector2(r.x + ri, r.y + ri),
                new Vector2(r.xMax - ri, r.y + ri),
                new Vector2(r.x + ri, r.yMax - ri),
                new Vector2(r.xMax - ri, r.yMax - ri),
            };
            for (int i = 0; i < rivets.Length; i++)
            {
                p.BeginPath();
                p.Arc(rivets[i], 1.7f, 0f, 360f);
                p.ClosePath();
                p.Fill();
            }
        }

        private void DrawCharcoalBrazierTrack(MeshGenerationContext ctx)
        {
            Rect r = ctx.visualElement.contentRect;
            if (r.width < 20f || r.height < 8f) return;
            var p = ctx.painter2D;
            float rad = r.height * 0.5f;
            bool inZone = cursorPos >= sweetMin - 0.03f && cursorPos <= sweetMax + 0.03f;

            // 1. Deep recessed smoked-charcoal bed
            p.fillColor = CharcoalBed;
            RoundedRect(p, r, rad);
            p.Fill();

            // 2. Subtle etched forged-iron grate vertical ribs echoing the 3D grill above
            p.strokeColor = IronGrateRib;
            p.lineWidth = 1.2f;
            const int ribCount = 16;
            for (int i = 1; i < ribCount; i++)
            {
                float rx = r.x + r.width * (i / (float)ribCount);
                p.BeginPath();
                p.MoveTo(new Vector2(rx, r.y + 4f));
                p.LineTo(new Vector2(rx, r.yMax - 4f));
                p.Stroke();
            }

            // 3. Layered Glowing Charcoal-Ember Sweet-Spot Band
            float sx0 = r.x + r.width * sweetMin;
            float sx1 = r.x + r.width * sweetMax;
            float sw = Mathf.Max(10f, sx1 - sx0);

            var outerBand = new Rect(sx0, r.y + 2.5f, sw, r.height - 5f);
            p.fillColor = Color.Lerp(EmberOuter, EmberCore, (inZone ? 0.35f : 0f) + hitFlash * 0.5f);
            RoundedRect(p, outerBand, outerBand.height * 0.5f);
            p.Fill();

            float midPad = sw * 0.08f;
            var midBand = new Rect(sx0 + midPad, r.y + 4.5f, Mathf.Max(6f, sw - midPad * 2f), r.height - 9f);
            p.fillColor = Color.Lerp(EmberCore, WarmGoldTitle, (inZone ? 0.38f : 0f) + hitFlash * 0.55f);
            RoundedRect(p, midBand, midBand.height * 0.5f);
            p.Fill();

            float hotPad = sw * 0.22f;
            var hotBand = new Rect(sx0 + hotPad, r.y + 7.5f, Mathf.Max(4f, sw - hotPad * 2f), r.height - 15f);
            p.fillColor = new Color(EmberHotCenter.r, EmberHotCenter.g, EmberHotCenter.b, (inZone ? 0.90f : 0.62f) + hitFlash * 0.25f);
            RoundedRect(p, hotBand, hotBand.height * 0.5f);
            p.Fill();

            // Crisp warm-gold target boundary ticks framing the ember zone
            p.strokeColor = new Color(1f, 0.90f, 0.58f, 0.85f);
            p.lineWidth = 1.6f;
            p.BeginPath();
            p.MoveTo(new Vector2(sx0 + 1f, r.y + 2f));
            p.LineTo(new Vector2(sx0 + 1f, r.yMax - 2f));
            p.MoveTo(new Vector2(sx1 - 1f, r.y + 2f));
            p.LineTo(new Vector2(sx1 - 1f, r.yMax - 2f));
            p.Stroke();

            // 4. Outer metallic warm-bronze track rim
            p.strokeColor = new Color(0.88f, 0.68f, 0.40f, 0.45f);
            p.lineWidth = 1.4f;
            RoundedRect(p, new Rect(r.x + 0.7f, r.y + 0.7f, r.width - 1.4f, r.height - 1.4f), rad - 0.7f);
            p.Stroke();
        }

        private void DrawFacetedPointerNeedle(MeshGenerationContext ctx)
        {
            Rect r = ctx.visualElement.contentRect;
            if (r.width < 4f || r.height < 10f) return;
            var p = ctx.painter2D;
            bool inZone = cursorPos >= sweetMin - 0.03f && cursorPos <= sweetMax + 0.03f;
            float cx = r.center.x;

            // Grounded shadow behind pointer
            p.fillColor = new Color(0f, 0f, 0f, 0.48f);
            RoundedRect(p, new Rect(cx - 4.2f + 1.5f, r.y + 3f, 8.4f, r.height - 4f), 4f);
            p.Fill();

            // Top & bottom golden chevron cap tips framing the vertical ivory needle
            p.fillColor = inZone ? WarmGoldTitle : new Color(0.99f, 0.96f, 0.90f, 1f);
            p.strokeColor = new Color(0.24f, 0.14f, 0.06f, 0.95f);
            p.lineWidth = 1.5f;
            p.lineJoin = LineJoin.Round;

            p.BeginPath();
            p.MoveTo(new Vector2(cx, r.y + 1f));
            p.LineTo(new Vector2(cx + 5.2f, r.y + 7f));
            p.LineTo(new Vector2(cx + 3.6f, r.yMax - 7f));
            p.LineTo(new Vector2(cx, r.yMax - 1f));
            p.LineTo(new Vector2(cx - 3.6f, r.yMax - 7f));
            p.LineTo(new Vector2(cx - 5.2f, r.y + 7f));
            p.ClosePath();
            p.Fill();
            p.Stroke();

            // Crisp warm-gold center ridge line
            p.strokeColor = inZone ? new Color(1f, 0.98f, 0.88f, 0.95f) : new Color(0.95f, 0.76f, 0.42f, 0.75f);
            p.lineWidth = 1.6f;
            p.BeginPath();
            p.MoveTo(new Vector2(cx, r.y + 7f));
            p.LineTo(new Vector2(cx, r.yMax - 7f));
            p.Stroke();
        }

        private void DrawEmberMedallionPip(MeshGenerationContext ctx, int index)
        {
            Rect r = ctx.visualElement.contentRect;
            Vector2 c = r.center;
            float rad = Mathf.Min(r.width, r.height) * 0.5f - 1.5f;
            var p = ctx.painter2D;
            bool done = index < cookedCount;

            if (done)
            {
                // Soft warm outer glow ring
                p.fillColor = new Color(1f, 0.74f, 0.28f, 0.25f);
                p.BeginPath();
                p.Arc(c, rad + 1.5f, 0f, 360f);
                p.Fill();

                // Glowing amber-gold medallion
                p.fillColor = EmberCore;
                p.strokeColor = WarmGoldTitle;
                p.lineWidth = 1.5f;
                p.BeginPath();
                p.Arc(c, rad, 0f, 360f);
                p.Fill();
                p.Stroke();

                // Crisp dark-espresso checkmark inside cooked medallion
                p.strokeColor = new Color(0.18f, 0.09f, 0.03f, 0.95f);
                p.lineWidth = 2.1f;
                p.lineCap = LineCap.Round;
                p.lineJoin = LineJoin.Round;
                p.BeginPath();
                p.MoveTo(c + new Vector2(-3.8f, 0.2f));
                p.LineTo(c + new Vector2(-1.0f, 3.2f));
                p.LineTo(c + new Vector2(4.2f, -2.8f));
                p.Stroke();
            }
            else
            {
                p.fillColor = CharcoalBed;
                p.strokeColor = new Color(0.92f, 0.74f, 0.44f, 0.48f);
                p.lineWidth = 1.4f;
                p.BeginPath();
                p.Arc(c, rad, 0f, 360f);
                p.Fill();
                p.Stroke();

                // Small muted inner dot
                p.fillColor = new Color(0.92f, 0.74f, 0.44f, 0.22f);
                p.BeginPath();
                p.Arc(c, 2.6f, 0f, 360f);
                p.Fill();
            }
        }

        private static void DrawGoldDiamond(MeshGenerationContext ctx)
        {
            Vector2 c = ctx.visualElement.contentRect.center;
            var p = ctx.painter2D;
            p.fillColor = WarmGoldTitle;
            p.strokeColor = new Color(0.32f, 0.18f, 0.05f, 0.95f);
            p.lineWidth = 1.2f;
            p.BeginPath();
            p.MoveTo(c + Vector2.up * 5.2f);
            p.LineTo(c + Vector2.right * 5.2f);
            p.LineTo(c - Vector2.up * 5.2f);
            p.LineTo(c - Vector2.right * 5.2f);
            p.ClosePath();
            p.Fill();
            p.Stroke();
        }

        private static void RoundedRect(Painter2D p, Rect rect, float radius)
        {
            float rad = Mathf.Min(radius, Mathf.Min(rect.width, rect.height) * 0.5f);
            p.BeginPath();
            p.MoveTo(new Vector2(rect.xMin + rad, rect.yMin));
            p.LineTo(new Vector2(rect.xMax - rad, rect.yMin));
            p.Arc(new Vector2(rect.xMax - rad, rect.yMin + rad), rad, 270f, 360f, ArcDirection.Clockwise);
            p.LineTo(new Vector2(rect.xMax, rect.yMax - rad));
            p.Arc(new Vector2(rect.xMax - rad, rect.yMax - rad), rad, 0f, 90f, ArcDirection.Clockwise);
            p.LineTo(new Vector2(rect.xMin + rad, rect.yMax));
            p.Arc(new Vector2(rect.xMin + rad, rect.yMax - rad), rad, 90f, 180f, ArcDirection.Clockwise);
            p.LineTo(new Vector2(rect.xMin, rect.yMin + rad));
            p.Arc(new Vector2(rect.xMin + rad, rect.yMin + rad), rad, 180f, 270f, ArcDirection.Clockwise);
            p.ClosePath();
        }

        private static void SetRadius(VisualElement e, float r)
        {
            e.style.borderTopLeftRadius = r;
            e.style.borderTopRightRadius = r;
            e.style.borderBottomLeftRadius = r;
            e.style.borderBottomRightRadius = r;
        }

        private void EnsureSizzleParticles(Transform grillStation)
        {
            if (sizzleBurst != null) return;
            var go = new GameObject("_GrillSizzleSparks");
            go.transform.SetParent(grillStation, false);
            go.transform.localPosition = new Vector3(-0.78f, 1.12f, -0.45f);
            sizzleBurst = go.AddComponent<ParticleSystem>();
            var main = sizzleBurst.main;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.65f, 1.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.22f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 0.84f, 0.36f, 0.95f),
                new Color(1f, 0.50f, 0.18f, 0.90f));
            main.gravityModifier = -0.15f;
            var em = sizzleBurst.emission;
            em.enabled = false;
            var shape = sizzleBurst.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(1.1f, 0.1f, 0.45f);
            var rend = sizzleBurst.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = FestivalFlowController.CreateSoftGlowParticleMaterial(new Color(1f, 0.84f, 0.42f, 1f));
        }
    }
}
