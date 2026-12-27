using System;
using System.Collections.Generic;
using UnityEngine;

namespace JustEnoughSurvivors
{
    public static class JESItemScoring
    {
        private static readonly Dictionary<string, float> BandageHealAmounts = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase)
        {
            ["plasticbandage"] = 180f,
            ["sterilizedbandage"] = 150f,
            ["alginate"] = 150f,
            ["medicalsuture"] = 140f,
            ["analgesicgauze"] = 130f,
            ["bandage"] = 120f,
            ["adhesivebandage"] = 80f,
            ["rippeddressing"] = 60f,
            ["rag"] = 60f,
            ["clottingmush"] = 60f, // Not sure
            ["bulbskin"] = 60f,
            ["musharm"] = 50f,
            ["lrd"] = 300f,
            ["woundglue"] = 150f, // not sure
        };
        // Effective time = 60s
        private static readonly Dictionary<string, float> AssistHealItems = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase)
        {
            ["autopump"] = 1.0f,
            ["bloodbag"] = 0.25f,
            ["saline"] = 0.25f,
            ["ringersolution"] = 0.15f,
            ["bloodcrystalshard"] = 0.1f,
            ["tourniquet"] = 0.25f,
        };

        private static readonly Dictionary<string, float> MoodItemWeights = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase)
        {
            ["antidepressants"] = 35f,
            ["soothingcrystalshard"] = 32f,
            ["morphine"] = 28f,
            ["fentanyl"] = 28f,
            ["opium"] = 25f,
            ["sleepingpills"] = 22f,
            ["painkillers"] = 20f
        };

        public static bool TryGetMedicalHealAmount(Item item, out float healAmount)
        {
            healAmount = 0f;
            if (item == null || string.IsNullOrEmpty(item.id) || item.GetComponent<BoughtItem>())
            {
                return false;
            }

            if (!BandageHealAmounts.TryGetValue(item.id, out float baseHeal))
            {
                if (item.Stats != null && item.Stats.HasTag("dressing"))
                {
                    baseHeal = 100f;
                }
                else
                {
                    return false;
                }
            }

            if (item.TryGetComponent<WaterContainerItem>(out var water) && !HasOnlyOriginalFluid(item, water))
            {
                return false;
            }

            float fillRatio = GetFillOrConditionScale(item, out bool hasContent);
            if (!hasContent)
            {
                return false;
            }

            healAmount = Mathf.Max(40f, Mathf.Round(baseHeal * fillRatio));
            return true;
        }

        public static bool TryGetAssistDecayReduction(Item item, out float reduction)
        {
            reduction = 0f;
            if (item == null || string.IsNullOrEmpty(item.id) || item.GetComponent<BoughtItem>())
            {
                return false;
            }

            if (!AssistHealItems.TryGetValue(item.id, out float baseReduction))
            {
                return false;
            }

            if (item.TryGetComponent<WaterContainerItem>(out var water) && !HasOnlyOriginalFluid(item, water))
            {
                return false;
            }

            float fillRatio = GetFillOrConditionScale(item, out bool hasContent);
            if (!hasContent)
            {
                return false;
            }

            reduction = Mathf.Clamp01(baseReduction * fillRatio);
            return true;
        }

        private static bool HasOnlyOriginalFluid(Item item, WaterContainerItem water)
        {
            if (water == null || water.stack == null || water.stack.Count == 0)
            {
                return false;
            }

            if (!(item.Stats is LiquidItemInfo liquidInfo) || liquidInfo.defaultContents == null || liquidInfo.defaultContents.Count == 0)
            {
                return false;
            }

            bool hasMatchingFluid = false;
            for (int i = 0; i < water.stack.Count; i++)
            {
                LiquidStack entry = water.stack[i];
                if (entry == null || entry.amount <= 0f)
                {
                    continue;
                }

                bool allowed = false;
                for (int j = 0; j < liquidInfo.defaultContents.Count; j++)
                {
                    LiquidStack expected = liquidInfo.defaultContents[j];
                    if (expected != null && string.Equals(entry.liquidId, expected.liquidId, StringComparison.OrdinalIgnoreCase))
                    {
                        allowed = true;
                        break;
                    }
                }

                if (!allowed)
                {
                    return false;
                }

                hasMatchingFluid = true;
            }

            return hasMatchingFluid;
        }

        public static bool TryScoreMoodItem(Item item, out float moodGain)
        {
            moodGain = 0f;
            if (item == null || string.IsNullOrEmpty(item.id) || item.GetComponent<BoughtItem>())
            {
                return false;
            }

            if (!MoodItemWeights.TryGetValue(item.id, out float baseGain))
            {
                return false;
            }

            float fillRatio = GetFillOrConditionScale(item, out bool hasContent);
            if (!hasContent)
            {
                return false;
            }

            moodGain = Mathf.Max(15f, Mathf.Round(baseGain * fillRatio));
            return true;
        }

        private static float GetFillOrConditionScale(Item item, out bool hasContent)
        {
            hasContent = true;
            float scale = Mathf.Clamp(item.condition, 0.35f, 1f);

            if (item.TryGetComponent<WaterContainerItem>(out var water))
            {
                if (water.CurrentTotal <= 0.1f)
                {
                    hasContent = false;
                    return 0f;
                }

                float cap = Mathf.Max(1f, water.Capacity);
                float fill = Mathf.Clamp(water.CurrentTotal / cap, 0.35f, 1f);
                scale = Mathf.Max(scale * 0.5f, fill);
            }

            return scale;
        }
    }
}
