using System;
using Sagara.Dermaga.Fishing;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace Sagara.DermagaV2
{
    public sealed partial class DermagaFishingHud
    {
        private static void GetCoralMeta(string coralId, out string sci, out string habitat)
        {
            switch (coralId)
            {
                case "branching_coral_observation":
                    sci = "Acropora cervicornis";
                    habitat = "Terumbu Dangkal";
                    return;
                case "plate_coral_observation":
                    sci = "Acropora hyacinthus";
                    habitat = "Lereng Terumbu";
                    return;
                case "massive_coral_observation":
                    sci = "Diploria labyrinthiformis";
                    habitat = "Zona Ombak";
                    return;
                case "seafan_coral_observation":
                    sci = "Gorgonia ventalina";
                    habitat = "Arus Lepas Pantai";
                    return;
                case "anemone_coral_observation":
                    sci = "Entacmaea quadricolor";
                    habitat = "Celah Terumbu";
                    return;
                default:
                    sci = "Anthozoa marina";
                    habitat = "Terumbu Pesisir";
                    return;
            }
        }

        private static void ApplyRarityStyleDark(Label badge, FishRarity rarity)
        {
            Color bright = RarityBright(rarity);
            Color deep = RarityAccent(rarity);
            badge.text = RarityIndo(rarity);
            badge.style.backgroundColor = new Color(deep.r, deep.g, deep.b, 0.34f);
            badge.style.borderTopColor = new Color(bright.r, bright.g, bright.b, 0.78f);
            badge.style.borderBottomColor = new Color(bright.r, bright.g, bright.b, 0.78f);
            badge.style.borderLeftColor = new Color(bright.r, bright.g, bright.b, 0.78f);
            badge.style.borderRightColor = new Color(bright.r, bright.g, bright.b, 0.78f);
            badge.style.color = new Color(1f, 0.99f, 0.94f, 1f);
        }

        private static string RarityIndo(FishRarity rarity)
        {
            switch (rarity)
            {
                case FishRarity.Uncommon: return "Uncommon";
                case FishRarity.Rare: return "Rare";
                case FishRarity.Epic: return "Epic";
                case FishRarity.Legendary: return "Legendary";
                default: return "Common";
            }
        }

        private static Color RarityAccent(FishRarity rarity)
        {
            switch (rarity)
            {
                case FishRarity.Uncommon: return new Color(0.20f, 0.56f, 0.40f);
                case FishRarity.Rare: return new Color(0.24f, 0.44f, 0.70f);
                case FishRarity.Epic: return new Color(0.58f, 0.34f, 0.64f);
                case FishRarity.Legendary: return new Color(0.80f, 0.54f, 0.18f);
                default: return new Color(0.22f, 0.54f, 0.52f);
            }
        }

        private static Color RarityBright(FishRarity rarity)
        {
            switch (rarity)
            {
                case FishRarity.Uncommon: return new Color(0.46f, 0.90f, 0.64f);
                case FishRarity.Rare: return new Color(0.46f, 0.78f, 1.00f);
                case FishRarity.Epic: return new Color(0.86f, 0.62f, 0.98f);
                case FishRarity.Legendary: return new Color(1.00f, 0.84f, 0.34f);
                default: return new Color(0.56f, 0.92f, 0.86f);
            }
        }

        private static void GetFishMeta(string fishId, string fallbackName,
            out string indoName, out string sci, out string habitat)
        {
            switch (fishId)
            {
                case "prototype_fish_common":
                    indoName = "Ikan Badut";
                    sci = "Amphiprion ocellaris";
                    habitat = "Dermaga Pesisir";
                    return;
                case "prototype_fish_uncommon":
                    indoName = "Kakap Merah";
                    sci = "Lutjanus malabaricus";
                    habitat = "Tepi Dermaga";
                    return;
                case "prototype_fish_rare":
                    indoName = "Kerapu Karang";
                    sci = "Cephalopholis miniata";
                    habitat = "Celah Terumbu";
                    return;
                case "prototype_fish_epic":
                    indoName = "Gramma Ungu";
                    sci = "Gramma loreto";
                    habitat = "Lereng Terumbu";
                    return;
                case "prototype_fish_legendary":
                    indoName = "Ikan Lepu Ayam";
                    sci = "Pterois volitans";
                    habitat = "Terumbu Luar";
                    return;
                default:
                    indoName = fallbackName;
                    sci = "Species marina";
                    habitat = "Dermaga Pesisir";
                    return;
            }
        }

    }
}
