using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace JustEnoughSurvivors.Patches
{
    [HarmonyPatch]
    public static class TraderPatches
    {
        internal static bool IsJesSpeakingPlayerLine;
        internal static float PlayerTalkProtectedUntil;

        public struct RenderState
        {
            public bool HadJes;
            public bool SuppressHostility;
            public float OriginalReputation;
            public bool RestoredStartedConvo;
            public bool OriginalStartedConvo;
        }

        [HarmonyPatch(typeof(TraderScript), "OnWillRenderObject")]
        [HarmonyPrefix]
        public static bool OnWillRenderObjectPrefix(TraderScript __instance, out RenderState __state)
        {
            __state = default;
           
            if (!Application.isPlaying || __instance == null)
            {
                return true;
            }

            var jes = __instance.GetComponent<JESSurvivorBehaviour>();

            if (JESCarryManager.isCarrying)
            {
                if (jes == JESCarryManager.currentCarrying)
                {
                    return false;  
                }
                
            }

            if (jes == null || jes.Type == SurvivorType.Camper)
            {
                return true;
            }
            JESRagdoll ragdoll = jes.GetComponent<JESRagdoll>();
            if (ragdoll != null && (ragdoll.IsRagdolled || ragdoll.IsDeadSettled))
            {
                if (ragdoll.IsRagdolled && ragdoll.IsInWater && jes.State != EncounterState.Dead && !__instance.hostile &&
                    PlayerCamera.main != null && PlayerCamera.main.body != null &&
                    Vector2.Distance(__instance.transform.position, PlayerCamera.main.body.transform.position) < 6f)
                {
                    PlayerCamera.main.currentTrader = __instance;
                    PlayerCamera.main.lastTrader = __instance;
                }
                return false;
            }

            __state.HadJes = true;

            if (jes.IsFightBackDisabled)
            {
                __state.SuppressHostility = true;
                __state.OriginalReputation = __instance.reputation;
                __instance.hostility = 0f;
                if (__instance.reputation < 30f)
                {
                    __instance.reputation = 30f;
                }
            }

            if (jes.State == EncounterState.Dormant)
            {
                __state.RestoredStartedConvo = true;
                __state.OriginalStartedConvo = __instance.startedConvo;
                __instance.startedConvo = true;
            }

            var build = __instance.GetComponent<BuildingEntity>();
            if (build != null && JESCompat.GetHealth(build) < JESSurvivorBehaviour.VanillaDeadHealthThreshold &&
                jes.State != EncounterState.Dead)
            {
                jes.OnVanillaDeathThresholdReached();
            }
            return true;
        }

        [HarmonyPatch(typeof(TraderScript), "OnWillRenderObject")]
        [HarmonyPostfix]
        public static void OnWillRenderObjectPostfix(TraderScript __instance, RenderState __state)
        {
            if (!Application.isPlaying || !__state.HadJes || __instance == null)
            {
                return;
            }

            if (__state.SuppressHostility)
            {
                __instance.hostility = 0f;
                __instance.reputation = __state.OriginalReputation;
            }

            if (__state.RestoredStartedConvo)
            {
                __instance.startedConvo = __state.OriginalStartedConvo;
            }

            var jes = __instance.GetComponent<JESSurvivorBehaviour>();
            jes?.ApplyBloodyVisuals();
        }

        [HarmonyPatch(typeof(TraderScript), "Swing")]
        [HarmonyPrefix]
        public static bool SwingPrefix(TraderScript __instance)
        {
            var jes = __instance.GetComponent<JESSurvivorBehaviour>();
            return jes == null || !jes.IsFightBackDisabled;
        }

        [HarmonyPatch(typeof(TraderScript), nameof(TraderScript.OnUse))]
        [HarmonyPrefix]
        public static bool OnUsePrefix(TraderScript __instance)
        {
            var jes = __instance != null ? __instance.GetComponent<JESSurvivorBehaviour>() : null;
            if (jes != null && (jes.IsDuneProvoked || jes.IsCommittingSuicide))
            {
                PlayerCamera.main?.PlayUISound(PlayerCamera.UISoundType.Deny);
                return false;
            }
            return true;
        }

        [HarmonyPatch(typeof(TraderScript), nameof(TraderScript.TryHaggle))]
        [HarmonyPrefix]
        public static bool TryHagglePrefix(TraderScript __instance)
        {
            var jes = __instance != null ? __instance.GetComponent<JESSurvivorBehaviour>() : null;
            if (jes == null || !jes.IsPreRescueCrisis)
            {
                return true;
            }

            if (jes.Type == SurvivorType.Depressed)
            {
                jes.TryTalkAction();
            }
            else
            {
                PlayerCamera.main?.PlayUISound(PlayerCamera.UISoundType.Deny);
            }
            return false;
        }

        [HarmonyPatch(typeof(TraderScript), nameof(TraderScript.Threaten))]
        [HarmonyPrefix]
        public static bool ThreatenPrefix(TraderScript __instance)
        {
            var jes = __instance.GetComponent<JESSurvivorBehaviour>();
            if (jes == null || !jes.IsFightBackDisabled)
            {
                return true;
            }

            if (jes.IsPreRescueCrisis)
            {
                if (jes.Type == SurvivorType.Depressed)
                {
                    jes.TryThreatenDepressed();
                }
                else
                {
                    PlayerCamera.main?.PlayUISound(PlayerCamera.UISoundType.Deny);
                }
                return false;
            }

            if (jes.IsDune && jes.State == EncounterState.Rescued)
            {
                return true;
            }

            __instance.hostility = 0f;
            __instance.talker?.Talk(JESLocalization.PickVanillaCharacterLine("bigpain", __instance.character), null, true);
            PlayerCamera.main?.PlayUISound(PlayerCamera.UISoundType.Deny);
            return false;
        }

        [HarmonyPatch(typeof(TraderScript), nameof(TraderScript.Threaten))]
        [HarmonyPostfix]
        public static void ThreatenPostfix(TraderScript __instance)
        {
            var jes = __instance != null ? __instance.GetComponent<JESSurvivorBehaviour>() : null;
            if (jes != null && jes.IsDune && __instance.hostility >= 100f)
            {
                jes.ProvokeDune();
            }
        }

        [HarmonyPatch(typeof(TraderScript), nameof(TraderScript.AnimalHit))]
        [HarmonyPostfix]
        public static void AnimalHitPostfix(TraderScript __instance)
        {
            var jes = __instance.GetComponent<JESSurvivorBehaviour>();
            jes?.OnAttackedByPlayer();
        }

        [HarmonyPatch(typeof(TraderScript), nameof(TraderScript.GiveItem))]
        [HarmonyPrefix]
        public static bool GiveItemPrefix(TraderScript __instance, Item item)
        {
            var jes = __instance.GetComponent<JESSurvivorBehaviour>();
            if (jes != null && jes.IsPreRescueCrisis)
            {
                jes.TryGiveItem(item);
                return false;
            }
            return true;
        }

        [HarmonyPatch(typeof(TraderScript), nameof(TraderScript.TryPurchase))]
        [HarmonyPrefix]
        public static bool TryPurchasePrefix(TraderScript __instance)
        {
            var jes = __instance.GetComponent<JESSurvivorBehaviour>();
            if (jes != null && jes.IsPreRescueCrisis)
            {
                PlayerCamera.main?.PlayUISound(PlayerCamera.UISoundType.Deny);
                return false;
            }
            return true;
        }

        [HarmonyPatch(typeof(TraderScript), nameof(TraderScript.TryHug))]
        [HarmonyPrefix]
        public static bool TryHugPrefix(TraderScript __instance)
        {
            var jes = __instance.GetComponent<JESSurvivorBehaviour>();
            if (jes == null || !jes.IsPreRescueCrisis)
            {
                return true;
            }

            if (jes.Type == SurvivorType.Depressed)
            {
                jes.TryHugAction();
            }
            else
            {
                PlayerCamera.main?.PlayUISound(PlayerCamera.UISoundType.Deny);
            }
            return false;
        }

        [HarmonyPatch(typeof(TraderScript), nameof(TraderScript.TryHug))]
        [HarmonyPostfix]
        public static void TryHugPostfix(TraderScript __instance)
        {
            var jes = __instance.GetComponent<JESSurvivorBehaviour>();
            if (jes != null && jes.IsFightBackDisabled)
            {
                __instance.hostility = 0f;
            }
        }

        [HarmonyPatch(typeof(BuildingEntity), "Start")]
        [HarmonyPostfix]
        public static void BuildingStartPostfix(BuildingEntity __instance)
        {
            var jes = __instance.GetComponent<JESSurvivorBehaviour>();
            if (jes != null && jes.IsPreRescueCrisis)
            {
                jes.ApplyCrisisTooltip();
            }
        }

        [HarmonyPatch(typeof(BuildingEntity), nameof(BuildingEntity.fullNameDisplay), MethodType.Getter)]
        [HarmonyPostfix]
        public static void FullNameDisplayPostfix(BuildingEntity __instance, ref string __result)
        {
            var jes = __instance.GetComponent<JESSurvivorBehaviour>();
            if (jes == null || jes.Type == SurvivorType.Camper || jes.State == EncounterState.Dead)
            {
                return;
            }

            __result = __instance.fullName + " (" + Mathf.RoundToInt(jes.EffectiveHP) + ")";
        }

        [HarmonyPatch(typeof(Talker), nameof(Talker.Talk), new[] { typeof(List<string>), typeof(Limb), typeof(bool), typeof(bool) })]
        [HarmonyPrefix]
        public static bool TalkListPrefix(Talker __instance)
        {
            if (__instance != null && __instance.body != null && !IsJesSpeakingPlayerLine &&
                Time.unscaledTime < PlayerTalkProtectedUntil && !__instance.FinishedTalking())
            {
                return false;
            }
            return true;
        }

        [HarmonyPatch(typeof(TraderScript), nameof(TraderScript.PromptResponse))]
        [HarmonyPrefix]
        public static bool PromptResponsePrefix(TraderScript __instance)
        {
            var jes = __instance != null ? __instance.GetComponent<JESSurvivorBehaviour>() : null;
            return jes == null || !jes.IsPreRescueCrisis;
        }

        [HarmonyPatch(typeof(TraderScript), nameof(TraderScript.MeetPlayer))]
        [HarmonyPrefix]
        public static bool MeetPlayerPrefix(TraderScript __instance)
        {
            var jes = __instance != null ? __instance.GetComponent<JESSurvivorBehaviour>() : null;
            return jes == null || !jes.IsPreRescueCrisis;
        }

        [HarmonyPatch(typeof(TraderScript), nameof(TraderScript.DoWakeUpGreet))]
        [HarmonyPrefix]
        public static bool DoWakeUpGreetPrefix(TraderScript __instance)
        {
            var jes = __instance != null ? __instance.GetComponent<JESSurvivorBehaviour>() : null;
            return jes == null || !jes.IsPreRescueCrisis;
        }

        [HarmonyPatch(typeof(TraderScript), nameof(TraderScript.GenerateInventory))]
        [HarmonyPostfix]
        public static void GenerateInventoryPostfix(TraderScript __instance)
        {
            var jes = __instance != null ? __instance.GetComponent<JESSurvivorBehaviour>() : null;
            jes?.TrimInventoryForJes();
        }

        [HarmonyPatch(typeof(TraderScript), nameof(TraderScript.OnUse))]
        [HarmonyPrefix]
        public static bool CarryBlockOpenMenu(TraderScript __instance)
        {
            if (JESCarryManager.isCarrying)
            {
                JESPlugin.Log.LogInfo("[JES-TraderPatches] Can't open trader menu while carrying a survivor");
                return false;
            }
            return true;
        }
        [HarmonyPatch(typeof(WorldGeneration), nameof(WorldGeneration.Clear))]
        [HarmonyPrefix]
        public static void WorldClearPrefix(WorldGeneration __instance)
        {
            if (JESCarryManager.isCarrying)
            {
                JESCarryManager.StopCarring(true);
            }
        }
        [HarmonyPatch(typeof(PlayerCamera), nameof(PlayerCamera.HandleInput))]
        [HarmonyPostfix]
        public static void HandleInputPostFix(PlayerCamera __instance)
        {
            JESCarryManager.HandleThrowInput(__instance);
        }
    }
}
