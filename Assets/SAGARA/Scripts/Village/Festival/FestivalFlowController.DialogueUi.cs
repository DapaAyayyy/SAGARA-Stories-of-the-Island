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
        // STYLE A: NORMAL DIALOGUE RUNNER (GAYA ASLI DERMAGA / STORY OF SEASONS)
        // =====================================================================

        private IEnumerator ShowNormalDialogueLines(
            (string name, string role, Texture2D tagTex, Color tagFallback, Color outlineCol, Texture2D portrait, string text)[] lines)
        {
            Show(normalStage, true);
            normalStage.style.opacity = 0f;
            ApplyNormalLineVisual(lines[0]);
            normalTextLabel.text = string.Empty;
            normalNextMark.style.opacity = 0f;

            yield return Animate(0.24f, t => normalStage.style.opacity = t);

            for (int i = 0; i < lines.Length; i++)
            {
                if (i > 0) ApplyNormalLineVisual(lines[i]);
                normalNextMark.style.opacity = 0f;
                yield return TypeLabel(normalTextLabel, lines[i].text);
                normalNextMark.style.opacity = 1f;
                yield return WaitForAdvance(6.5f);
            }

            yield return Animate(0.22f, t => normalStage.style.opacity = 1f - t);
            activeNormalPortrait = null;
            Show(normalStage, false);
        }

        private void ApplyNormalLineVisual(
            (string name, string role, Texture2D tagTex, Color tagFallback, Color outlineCol, Texture2D portrait, string text) line)
        {
            normalNameLabel.text = line.name;
            normalNameLabel.style.unityTextOutlineColor = line.outlineCol;
            normalRoleLabel.text = line.role;
            normalRoleLabel.style.display = string.IsNullOrEmpty(line.role) ? DisplayStyle.None : DisplayStyle.Flex;

            if (line.tagTex != null)
            {
                normalNameTag.style.backgroundImage = new StyleBackground(line.tagTex);
                normalNameTag.style.backgroundColor = Color.clear;
                normalNameTag.style.unitySliceLeft = 40;
                normalNameTag.style.unitySliceRight = 40;
                normalNameTag.style.unitySliceTop = 0;
                normalNameTag.style.unitySliceBottom = 0;
                normalNameTag.style.borderTopWidth = 0;
                normalNameTag.style.borderBottomWidth = 0;
                normalNameTag.style.borderLeftWidth = 0;
                normalNameTag.style.borderRightWidth = 0;
            }
            else
            {
                normalNameTag.style.backgroundImage = StyleKeyword.None;
                normalNameTag.style.backgroundColor = line.tagFallback;
                normalNameTag.style.borderTopLeftRadius = 26;
                normalNameTag.style.borderTopRightRadius = 26;
                normalNameTag.style.borderBottomLeftRadius = 26;
                normalNameTag.style.borderBottomRightRadius = 26;
                normalNameTag.style.borderTopWidth = 3;
                normalNameTag.style.borderBottomWidth = 3;
                normalNameTag.style.borderLeftWidth = 3;
                normalNameTag.style.borderRightWidth = 3;
                normalNameTag.style.borderTopColor = Color.white;
                normalNameTag.style.borderBottomColor = Color.white;
                normalNameTag.style.borderLeftColor = Color.white;
                normalNameTag.style.borderRightColor = Color.white;
            }

            activeNormalPortrait = line.portrait;
            float viewH = rootContainer != null && rootContainer.layout.height > 10f ? rootContainer.layout.height : 720f;
            PortraitFramingUtility.ApplyNormalDialoguePortrait(normalPortraitImage, activeNormalPortrait, viewH, 0.28f, 4.2f);
        }

        // =====================================================================
        // STYLE B: CINEMATIC DIALOGUE RUNNER (PIDATO BU RATNA & MC)
        // =====================================================================

        private IEnumerator ShowCinematicSpeechLines(
            (string speaker, Color col, Texture2D tex, string text, int shot, bool clap, bool sparkles)[] lines,
            bool celebrateLastWithMcVictory = false)
        {
            Show(speechStage, true);
            speechStage.style.opacity = 0f;
            ApplyCinematicLineVisual(lines[0].speaker, lines[0].col, lines[0].tex, animatePop: false);
            bodyLabel.text = string.Empty;
            hintRow.style.opacity = 0f;

            yield return Animate(0.38f, t =>
            {
                speechStage.style.opacity = t;
                portraitImage.style.translate = new Translate((1f - t) * -22f, 0f, 0f);
            });

            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                if (i > 0) ApplyCinematicLineVisual(line.speaker, line.col, line.tex, animatePop: true);
                if (line.shot >= 0) StartSpeechCameraShot(line.shot);
                if (line.clap) SetAllCrowdClapping(true);
                if (line.sparkles) SpawnCelebrationSparkles();

                if (celebrateLastWithMcVictory && i == lines.Length - 1)
                {
                    PlayActorAnim(mcAnimator, "Victory", 1.0f);
                }

                hintRow.style.opacity = 0f;
                yield return TypeLabel(bodyLabel, line.text);
                hintRow.style.opacity = 0.94f;
                yield return WaitForAdvance(5.4f);
            }

            yield return Animate(0.35f, t => speechStage.style.opacity = 1f - t);
            activeCinematicPortrait = null;
            Show(speechStage, false);
        }

        private void ApplyCinematicLineVisual(string speaker, Color accentColor, Texture2D tex, bool animatePop)
        {
            speakerLabel.text = speaker;
            speakerLabel.style.color = accentColor;
            speakerRule.style.backgroundColor = new Color(accentColor.r, accentColor.g, accentColor.b, 0.55f);

            bool changed = activeCinematicPortrait != tex;
            activeCinematicPortrait = tex;
            float viewH = rootContainer != null && rootContainer.layout.height > 10f ? rootContainer.layout.height : 720f;
            PortraitFramingUtility.ApplyCinematicPortrait(portraitImage, activeCinematicPortrait, viewH, 0.63f, 2.6f);

            bool hasTex = tex != null;
            dialogueBox.style.left = Length.Percent(hasTex ? 31.5f : 10f);

            // Subtle horizontal/scale settle only (NEVER lifting off bottom viewport edge!)
            if (animatePop && changed && hasTex)
            {
                if (portraitPopRoutine != null) StopCoroutine(portraitPopRoutine);
                portraitPopRoutine = StartCoroutine(Animate(0.24f, t =>
                {
                    float s = 1f + Mathf.Sin(t * Mathf.PI) * 0.025f;
                    portraitImage.style.scale = new Scale(new Vector3(s, s, 1f));
                    portraitImage.style.translate = new Translate(0f, 0f, 0f);
                }));
            }
        }

        private void RefreshResponsivePortraits()
        {
            if (rootContainer == null || rootContainer.layout.height <= 10f) return;
            float viewH = rootContainer.layout.height;
            if (activeCinematicPortrait != null && speechStage != null && speechStage.style.display == DisplayStyle.Flex)
            {
                PortraitFramingUtility.ApplyCinematicPortrait(portraitImage, activeCinematicPortrait, viewH, 0.63f, 2.6f);
            }
            if (activeNormalPortrait != null && normalStage != null && normalStage.style.display == DisplayStyle.Flex)
            {
                PortraitFramingUtility.ApplyNormalDialoguePortrait(normalPortraitImage, activeNormalPortrait, viewH, 0.28f, 4.2f);
            }
        }


        // =====================================================================
        // PEMBANGUNAN UI (CINEMATIC DIALOGUE + NORMAL DIALOGUE + CAPTIONS + GRILL)
        // =====================================================================

        private void BuildUi()
        {
            rootContainer = new VisualElement { name = "FestivalFlowRoot", pickingMode = PickingMode.Ignore };
            rootContainer.StretchToParentSize();
            if (bodyFont) rootContainer.style.unityFontDefinition = FontDefinition.FromSDFFont(bodyFont);
            rootContainer.RegisterCallback<GeometryChangedEvent>(_ => RefreshResponsivePortraits());

            barTop = MakeBar(true);
            barBottom = MakeBar(false);

            BuildCinematicDialogueUi();
            BuildNormalDialogueUi();
            BuildMalamKebersamaanCaptionUi();

            grillActivity.BuildOverlay(rootContainer, displayFont, bodyFont);

            Show(speechStage, false);
            Show(normalStage, false);
            Show(captionStage, false);
        }

        private void BuildCinematicDialogueUi()
        {
            speechStage = MakeFill(rootContainer);
            speechScrim = MakeBox(speechStage);
            speechScrim.style.position = Position.Absolute;
            speechScrim.style.left = 0;
            speechScrim.style.right = 0;
            speechScrim.style.bottom = 0;
            speechScrim.style.height = Length.Percent(34f);
            speechScrim.generateVisualContent += DrawSpeechFadeScrim;

            portraitImage = new UIImage { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            portraitImage.style.position = Position.Absolute;
            speechStage.Add(portraitImage);

            dialogueBox = MakeBox(speechStage);
            dialogueBox.style.position = Position.Absolute;
            dialogueBox.style.left = Length.Percent(31.5f);
            dialogueBox.style.right = Length.Percent(6.5f);
            dialogueBox.style.bottom = Length.Percent(3.2f);
            dialogueBox.style.alignItems = Align.FlexStart;
            dialogueBox.style.justifyContent = Justify.Center;
            dialogueBox.style.minHeight = 104;

            var speakerRow = MakeBox(dialogueBox);
            speakerRow.style.flexDirection = FlexDirection.Row;
            speakerRow.style.alignItems = Align.Center;
            speakerRow.style.marginBottom = 5;
            var diamond = MakeBox(speakerRow);
            diamond.style.width = 14;
            diamond.style.height = 14;
            diamond.style.marginRight = 8;
            diamond.generateVisualContent += DrawDiamondIcon;

            speakerLabel = MakeText(speakerRow, "Bu Ratna · Kepala Desa", 17, BuRatnaPink, true);
            speakerLabel.style.letterSpacing = 1.4f;

            speakerRule = MakeBox(dialogueBox);
            speakerRule.style.width = 48;
            speakerRule.style.height = 1.5f;
            speakerRule.style.backgroundColor = new Color(1f, 0.72f, 0.80f, 0.55f);
            speakerRule.style.marginBottom = 7;

            bodyLabel = MakeText(dialogueBox, "", 23, new Color(1f, 0.99f, 0.96f), false);
            bodyLabel.style.unityTextAlign = TextAnchor.UpperLeft;
            bodyLabel.style.whiteSpace = WhiteSpace.Normal;

            hintRow = MakeBox(dialogueBox);
            hintRow.style.flexDirection = FlexDirection.Row;
            hintRow.style.alignItems = Align.Center;
            hintRow.style.alignSelf = Align.FlexEnd;
            hintRow.style.marginTop = 8;
            hintRow.style.opacity = 0f;

            var key = MakeText(hintRow, "Enter", 11, Color.white, true);
            key.style.backgroundColor = new Color(1f, 1f, 1f, 0.16f);
            key.style.paddingLeft = 7;
            key.style.paddingRight = 7;
            key.style.paddingTop = 2;
            key.style.paddingBottom = 2;
            key.style.borderTopLeftRadius = 5;
            key.style.borderTopRightRadius = 5;
            key.style.borderBottomLeftRadius = 5;
            key.style.borderBottomRightRadius = 5;
            var kRim = new Color(1f, 1f, 1f, 0.72f);
            key.style.borderTopWidth = 1f;
            key.style.borderBottomWidth = 1.6f;
            key.style.borderLeftWidth = 1f;
            key.style.borderRightWidth = 1f;
            key.style.borderTopColor = kRim;
            key.style.borderBottomColor = kRim;
            key.style.borderLeftColor = kRim;
            key.style.borderRightColor = kRim;
            key.style.marginRight = 8;
            MakeText(hintRow, "Lanjutkan", 13, new Color(1f, 1f, 1f, 0.92f), true);
        }

        private void BuildNormalDialogueUi()
        {
            normalStage = MakeFill(rootContainer);

            // Potret di kanan, duduk menyatu persis di belakang garis tepi atas kotak dialog krem (sama seperti NpcDialogueUI Dermaga!)
            normalPortraitImage = new UIImage { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            normalPortraitImage.style.position = Position.Absolute;
            normalStage.Add(normalPortraitImage);

            // Kotak krem penuh gaya Story of Seasons / Dermaga Pak Darma
            var box = new UIImage { image = normalDialogBoxTex, scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore };
            box.style.position = Position.Absolute;
            box.style.left = 0;
            box.style.right = 0;
            box.style.bottom = 0;
            box.style.height = Length.Percent(28f);
            if (!normalDialogBoxTex) box.style.backgroundColor = NormalCream;

            if (normalDialogOrnamentTex)
            {
                for (int side = 0; side < 2; side++)
                {
                    var orn = new UIImage { image = normalDialogOrnamentTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    orn.style.position = Position.Absolute;
                    orn.style.top = 14;
                    orn.style.width = 210;
                    orn.style.height = 116;
                    if (side == 0) orn.style.left = 14;
                    else { orn.style.right = 14; orn.style.scale = new Scale(new Vector3(-1f, 1f, 1f)); }
                    box.Add(orn);
                }
            }

            normalTextLabel = new Label { pickingMode = PickingMode.Ignore };
            normalTextLabel.style.position = Position.Absolute;
            normalTextLabel.style.left = Length.Percent(11.5f);
            normalTextLabel.style.right = Length.Percent(14f);
            normalTextLabel.style.top = 44;
            normalTextLabel.style.fontSize = 27;
            normalTextLabel.style.whiteSpace = WhiteSpace.Normal;
            normalTextLabel.style.color = NormalInk;
            normalTextLabel.style.unityFontStyleAndWeight = FontStyle.Italic;
            if (bodyFont) normalTextLabel.style.unityFontDefinition = FontDefinition.FromSDFFont(bodyFont);
            box.Add(normalTextLabel);

            normalNextMark = new UIImage { image = normalDialogNextTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            normalNextMark.style.position = Position.Absolute;
            normalNextMark.style.right = Length.Percent(8.5f);
            normalNextMark.style.bottom = 16;
            normalNextMark.style.width = 36;
            normalNextMark.style.height = 36;
            box.Add(normalNextMark);

            var hint = new Label("E / Enter: lanjut") { pickingMode = PickingMode.Ignore };
            hint.style.position = Position.Absolute;
            hint.style.right = Length.Percent(12.2f);
            hint.style.bottom = 24;
            hint.style.fontSize = 13.5f;
            hint.style.color = NormalSoftInk;
            if (bodyFont) hint.style.unityFontDefinition = FontDefinition.FromSDFFont(bodyFont);
            box.Add(hint);

            normalStage.Add(box);

            // Papan nama 9-slice duduk di garis atas kotak dialog krem (sama seperti Pak Darma di DermagaV2!)
            var nameRow = MakeBox(normalStage);
            nameRow.style.position = Position.Absolute;
            nameRow.style.left = Length.Percent(11.5f);
            nameRow.style.bottom = Length.Percent(28f);
            nameRow.style.translate = new Translate(0, Length.Percent(50));
            nameRow.style.flexDirection = FlexDirection.Row;
            nameRow.style.alignItems = Align.Center;

            normalNameTag = MakeBox(nameRow);
            normalNameTag.style.flexDirection = FlexDirection.Row;
            normalNameTag.style.alignItems = Align.Center;
            normalNameTag.style.height = 54;
            normalNameTag.style.paddingLeft = 26;
            normalNameTag.style.paddingRight = 26;
            normalNameTag.style.paddingBottom = 3;

            normalNameLabel = new Label("Pak Darma") { pickingMode = PickingMode.Ignore };
            normalNameLabel.style.fontSize = 28;
            normalNameLabel.style.color = Color.white;
            normalNameLabel.style.unityTextOutlineWidth = 1.4f;
            normalNameLabel.style.unityTextOutlineColor = new Color(0.08f, 0.18f, 0.28f);
            if (displayFont) normalNameLabel.style.unityFontDefinition = FontDefinition.FromSDFFont(displayFont);

            normalRoleLabel = new Label("Nelayan Pesisir") { pickingMode = PickingMode.Ignore };
            normalRoleLabel.style.fontSize = 15;
            normalRoleLabel.style.marginLeft = 10;
            normalRoleLabel.style.marginTop = 6;
            normalRoleLabel.style.color = new Color(0.95f, 0.96f, 0.98f, 0.92f);
            if (displayFont) normalRoleLabel.style.unityFontDefinition = FontDefinition.FromSDFFont(displayFont);

            normalNameTag.Add(normalNameLabel);
            normalNameTag.Add(normalRoleLabel);
        }

        private void BuildMalamKebersamaanCaptionUi()
        {
            captionStage = MakeFill(rootContainer);
            captionScrim = MakeBox(captionStage);
            captionScrim.style.position = Position.Absolute;
            captionScrim.style.left = 0;
            captionScrim.style.right = 0;
            captionScrim.style.bottom = 0;
            captionScrim.style.height = Length.Percent(28f);
            captionScrim.generateVisualContent += DrawSpeechFadeScrim;

            var capBox = MakeBox(captionStage);
            capBox.style.position = Position.Absolute;
            capBox.style.left = Length.Percent(12f);
            capBox.style.right = Length.Percent(12f);
            capBox.style.bottom = Length.Percent(7.2f);
            capBox.style.alignItems = Align.Center;

            captionEyebrow = MakeText(capBox, "MALAM KEBERSAMAAN", 14, PakDarmaGold, true);
            captionEyebrow.style.letterSpacing = 2.8f;
            captionEyebrow.style.marginBottom = 5;

            captionBody = MakeText(capBox, "", 22, new Color(1f, 0.98f, 0.93f), false);
            captionBody.style.unityTextAlign = TextAnchor.MiddleCenter;
            captionBody.style.whiteSpace = WhiteSpace.Normal;

            captionHint = MakeText(captionStage, "Tekan Enter / E untuk lanjut", 12, new Color(1f, 1f, 1f, 0.65f), false);
            captionHint.style.position = Position.Absolute;
            captionHint.style.right = 28;
            captionHint.style.bottom = 22;
        }


        private static void DrawSpeechFadeScrim(MeshGenerationContext ctx) =>
            Sagara.UI.SagaraUiDrawing.DrawFadeScrim(ctx);

        private static void DrawDiamondIcon(MeshGenerationContext ctx) =>
            Sagara.UI.SagaraUiDrawing.DrawDiamondIcon(ctx, 6.5f, 2.8f);
    }
}
