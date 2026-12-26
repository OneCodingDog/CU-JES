using System;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace JustEnoughSurvivors.Patches
{
    [HarmonyPatch]
    public static class TraderUIPatches
    {
        private static float _lastUiRefreshTime;
        private static UITooltip FindHaggleTooltip(PlayerCamera cam)
        {
            if (cam.traderHagglebutton != null && cam.traderHagglebutton.transform.parent != null &&
                cam.traderHagglebutton.transform.parent.TryGetComponent<UITooltip>(out var iconParentTip))
            {
                return iconParentTip;
            }

            if (cam.tradeHaggleButton != null && cam.tradeHaggleButton.TryGetComponent<UITooltip>(out var btnTip))
            {
                return btnTip;
            }

            return null;
        }

        private static UITooltip FindTraderMoveTooltip(PlayerCamera cam)
        {
            if (cam != null && cam.traderMoveButon != null)
            {
                UITooltip tooltip = cam.traderMoveButon.GetComponent<UITooltip>();
                return tooltip;
            }
            return null;
        }

        public static void RefreshButtonsForCurrentTrader(PlayerCamera cam)
        {
            if (cam == null || !cam.tradeMenu.activeSelf || cam.currentTrader == null)
            {
                return;
            }

            var jes = cam.currentTrader.GetComponent<JESSurvivorBehaviour>();
            bool isPreRescueCrisis = jes != null && jes.IsPreRescueCrisis;
            bool isDepressedCrisis = isPreRescueCrisis && jes.Type == SurvivorType.Depressed;
            bool showSocialButtons = !isPreRescueCrisis || isDepressedCrisis;
            bool CanBeCarried = jes != null && jes.CanBeCarried;

            if (cam.tradeHaggleButton != null)
            {
                cam.tradeHaggleButton.gameObject.SetActive(showSocialButtons);
                UITooltip tip = FindHaggleTooltip(cam);
                if (isDepressedCrisis)
                {
                    if (cam.traderHagglebutton != null)
                    {
                        cam.traderHagglebutton.sprite = Resources.Load<Sprite>("Sprites/haggleIcon");
                    }
                    if (tip != null)
                    {
                        tip.skipLocale = true;
                        tip.tipName = JESLocalization.GetUI("ui_talk");
                        tip.tipDesc = JESLocalization.GetUI("ui_talk_desc");
                    }
                }
                else
                {
                    bool isDune = cam.currentTrader.character == 2;
                    if (cam.traderHagglebutton != null)
                    {
                        cam.traderHagglebutton.sprite = Resources.Load<Sprite>(isDune ? "Sprites/dunehaggle" : "Sprites/haggleIcon");
                    }
                    if (tip != null)
                    {
                        tip.skipLocale = true;
                        tip.tipName = Locale.GetOther(isDune ? "haggledune" : "haggle");
                        tip.tipDesc = Locale.GetOther(isDune ? "haggledunedsc" : "haggledsc");
                    }
                }
            }

            if (cam.tradeThreatenButton != null)
            {
                cam.tradeThreatenButton.gameObject.SetActive(showSocialButtons);
            }

            if (cam.tradeSleepButton != null)
            {
                cam.tradeSleepButton.gameObject.SetActive(!isPreRescueCrisis);
            }
            if (cam.traderMoveButon != null)
            {
                UITooltip tip = FindTraderMoveTooltip(cam);
                if (isPreRescueCrisis && CanBeCarried && !JESCarryManager.isCarrying)
                {
                    cam.traderMoveButon.gameObject.SetActive(true);
                    if (tip != null)
                    {
                        tip.skipLocale = true;
                        tip.tipName = JESLocalization.GetUI("ui_carry");
                        tip.tipDesc = JESLocalization.GetUI("ui_carry_desc");
                    }
                }
                else
                {
                    cam.traderMoveButon.gameObject.SetActive(!isPreRescueCrisis && cam.currentTrader.farEnoughToMove && !cam.currentTrader.didMove);
                    if (tip != null)
                    {
                        tip.skipLocale = true;
                        tip.tipName = Locale.GetOther("tradermove");
                        tip.tipDesc = Locale.GetOther("tradermovedsc");
                    }
                }
            }

            Button hugButton = JESCompat.GetTradeHugButton(cam);
            if (hugButton != null)
            {
                hugButton.gameObject.SetActive(showSocialButtons);
            }
        }

        [HarmonyPatch(typeof(PlayerCamera), nameof(PlayerCamera.TraderTryMove))]
        [HarmonyPrefix]
        public static bool CarryTraderPrefix(PlayerCamera __instance)
        {
            if (__instance == null)
            {
                return true;
            } 
            if (__instance.currentTrader == null)
            {
                return true;
            }
            var jes = __instance.currentTrader.GetComponent<JESSurvivorBehaviour>();
            if (jes == null || !jes.CanBeCarried)
            {
                return true;
            }
            JESCarryManager.StartCarring(jes);
            return false;
        }
        [HarmonyPatch(typeof(PlayerCamera), "Update")]
        [HarmonyPostfix]
        public static void JESCarryManagerUpdate(PlayerCamera __instance)
        {
            JESCarryManager.Update(__instance);
        }

        [HarmonyPatch(typeof(Body), nameof(Body.ThrowItem))]
        [HarmonyPrefix]
        public static bool JESHandleThrow(Body __instance)
        {
            if (JESCarryManager.isCarrying)
            {
                return false;
            }
            return true;
        }
        [HarmonyPatch(typeof(Body), nameof(Body.DropItem), new[] {typeof(int)})]
        [HarmonyPrefix]
        public static bool JESHandleDrop(Body __instance)
        {
            if (!JESCarryManager.isCarrying)
            {
                return true;
            }
            return false;
        }

        [HarmonyPatch(typeof(Body), nameof(Body.GetTotalEncumberance))]
        [HarmonyPostfix]
        public static void JESAddEmcumberance(Body __instance, ref float __result)
        {
            if (JESCarryManager.isCarrying && JESCarryManager.currentCarrying != null && PlayerCamera.main != null && __instance == PlayerCamera.main.body)
            {
                TraderScript trader = JESCarryManager.currentCarrying.GetComponent<TraderScript>();
                __result += JESCarryManager.calculateCarryingTraderWeight(trader);
            }
            // Meaningless, as the postfix will do the substracting jobs, if not carry -> not adding, if carrying -> add weight every 0.5s
            // if (_lastCarriedJES != null)
            // {
            //     if (!JESCarryManager.isCarrying)
            //     {
            //         __instance.totalEncumberance -= _lastCarriedJESWeight;
            //         _lastCarriedJES = null;
            //         _lastCarriedJESWeight = 0f;
            //     }
            // }
        }

        [HarmonyPatch(typeof(PlayerCamera), nameof(PlayerCamera.ToggleTradeMenu))]
        [HarmonyPostfix]
        public static void ToggleTradeMenuPostfix(PlayerCamera __instance)
        {
            if (__instance == null)
            {
                return;
            }

            if (__instance.tradeMenu.activeSelf && __instance.currentTrader != null)
            {
                RefreshButtonsForCurrentTrader(__instance);
                var jes = __instance.currentTrader.GetComponent<JESSurvivorBehaviour>();
                if (jes != null && jes.IsPreRescueCrisis && __instance.traderNameText != null &&
                    __instance.traderNameText.TryGetComponent<UITooltip>(out var nameTooltip))
                {
                    nameTooltip.skipLocale = true;
                    string titleKey = jes.Type == SurvivorType.Injured ? "injured_title" : "depressed_title";
                    string descKey = jes.Type == SurvivorType.Injured ? "injured_desc" : "depressed_desc";
                    nameTooltip.tipName = JESLocalization.GetUI(titleKey);
                    nameTooltip.tipDesc = JESLocalization.GetUI(descKey);
                }
                __instance.UpdateTradeTexts();
                __instance.RefreshTraderInventories();
            }
        }

        [HarmonyPatch(typeof(PlayerCamera), "HandleTradeMenu")]
        [HarmonyPostfix]
        public static void HandleTradeMenuPostfix(PlayerCamera __instance)
        {
            if (__instance == null || !__instance.tradeMenu.activeSelf || __instance.currentTrader == null)
            {
                return;
            }

            Button hugButton = JESCompat.GetTradeHugButton(__instance);
            bool canHugChar = __instance.body == null || __instance.body.charType != 2;

            var jes = __instance.currentTrader.GetComponent<JESSurvivorBehaviour>();
            if (jes == null || !jes.IsPreRescueCrisis)
            {
                if (!JESCompat.HasTradeHugButton && hugButton != null)
                {
                    hugButton.interactable = canHugChar;
                }
                return;
            }

            bool isDepressedCrisis = jes.Type == SurvivorType.Depressed;
            bool blockedBySuicide = jes.IsCommittingSuicide;

            if (__instance.tradeHaggleButton != null)
            {
                __instance.tradeHaggleButton.interactable = isDepressedCrisis && !blockedBySuicide && jes.TalkCooldown <= 0f;
            }

            if (hugButton != null)
            {
                hugButton.interactable = isDepressedCrisis && !blockedBySuicide && jes.HugCooldown <= 0f && canHugChar;
            }

            if (__instance.tradeThreatenButton != null)
            {
                __instance.tradeThreatenButton.interactable = isDepressedCrisis && !blockedBySuicide;
            }

            if (Time.unscaledTime - _lastUiRefreshTime >= 0.25f)
            {
                _lastUiRefreshTime = Time.unscaledTime;
                __instance.UpdateTradeTexts();
            }
        }

        [HarmonyPatch(typeof(PlayerCamera), nameof(PlayerCamera.UpdateTradeTexts))]
        [HarmonyPostfix]
        public static void UpdateTradeTextsPostfix(PlayerCamera __instance)
        {
            if (__instance == null || __instance.currentTrader == null)
            {
                return;
            }

            var jes = __instance.currentTrader.GetComponent<JESSurvivorBehaviour>();
            if (jes == null || !jes.IsPreRescueCrisis)
            {
                return;
            }

            if (jes.Type == SurvivorType.Injured)
            {
                if (__instance.traderNameText != null)
                {
                    __instance.traderNameText.text = JESLocalization.GetUI("injured_title");
                }
                if (__instance.traderRepText != null)
                {
                    __instance.traderRepText.text = $"HP: {Mathf.CeilToInt(jes.EffectiveHP)}/{Mathf.CeilToInt(JESConfig.InjuredRescueHP.Value)}";
                }
                if (__instance.traderValueText != null)
                {
                    int needed = Mathf.CeilToInt(Mathf.Max(0f, JESConfig.InjuredRescueHP.Value - jes.EffectiveHP));
                    __instance.traderValueText.text = JESLocalization.GetUIFormatted("ui_med_progress", needed);
                }
                if (__instance.traderRepBar != null)
                {
                    float frac = Mathf.Clamp01(jes.EffectiveHP / Mathf.Max(1f, JESConfig.InjuredRescueHP.Value));
                    __instance.traderRepBar.fillAmount = frac;
                    var img = __instance.traderRepBar.GetComponent<Image>();
                    if (img != null) img.color = Color.Lerp(Color.red, new Color(1f, 0.45f, 0.2f), frac);
                }
            }
            else if (jes.Type == SurvivorType.Depressed)
            {
                if (__instance.traderNameText != null)
                {
                    __instance.traderNameText.text = JESLocalization.GetUI("depressed_title");
                }
                if (__instance.traderRepText != null)
                {
                    __instance.traderRepText.text = JESLocalization.GetUIFormatted("ui_npc_mood", jes.GetMoodStateLabel());
                }
                if (__instance.traderValueText != null)
                {
                    __instance.traderValueText.text = $"{Mathf.RoundToInt(jes.NpcMood)} / {Mathf.RoundToInt(JESConfig.DepressedRescueMoodThreshold.Value)}";
                }
                if (__instance.traderRepBar != null)
                {
                    float frac = Mathf.Clamp01((jes.NpcMood + 100f) / 100f);
                    __instance.traderRepBar.fillAmount = frac;
                    var img = __instance.traderRepBar.GetComponent<Image>();
                    if (img != null) img.color = Color.Lerp(new Color(0.35f, 0.25f, 0.55f), new Color(0.4f, 0.75f, 0.9f), frac);
                }
            }
        }

        [HarmonyPatch(typeof(PlayerCamera), nameof(PlayerCamera.RefreshTraderInventories))]
        [HarmonyPostfix]
        public static void RefreshTraderInventoriesPostfix(PlayerCamera __instance)
        {
            if (__instance == null || !__instance.tradeMenu.activeSelf || __instance.currentTrader == null)
            {
                return;
            }

            var jes = __instance.currentTrader.GetComponent<JESSurvivorBehaviour>();
            if (jes == null || !jes.IsPreRescueCrisis || __instance.traderInventory == null)
            {
                return;
            }

            foreach (Transform child in __instance.traderInventory)
            {
                if (child.childCount > 6 && child.GetChild(6).TryGetComponent<Button>(out var purchaseButton))
                {
                    purchaseButton.interactable = false;
                }
            }
        }
    }
}
