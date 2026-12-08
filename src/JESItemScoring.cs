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
            ["bulbskin"] = 60f,
            ["musharm"] = 50f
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

            float fillRatio = GetFillOrConditionScale(item, out bool hasContent);
            if (!hasContent)
            {
                return false;
            }

            healAmount = Mathf.Max(40f, Mathf.Round(baseHeal * fillRatio));
            return true;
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
