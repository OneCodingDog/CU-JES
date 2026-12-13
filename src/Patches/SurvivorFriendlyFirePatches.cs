using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace JustEnoughSurvivors.Patches
{
    [HarmonyPatch(typeof(Body), nameof(Body.Attack))]
    public static class SurvivorsFFPatches
    {
        public struct ProtectionList
        {
            public List<(BuildingEntity build, bool original_value)> list;
        }

        [HarmonyPrefix]
        public static void Prefix(Body __instance, out ProtectionList __state)
        {
            __state = default;

            if (PlayerCamera.main == null || __instance != PlayerCamera.main.body)
            {
                return;
            }

            if (!__instance.conscious || __instance.attackCooldown > 0f)
            {
                return;
            }

            __state = BuildProtectionList(__instance);
        }

        private static ProtectionList BuildProtectionList(Body __instance)
        {
            var state = new ProtectionList
            {
                list = new List<(BuildingEntity, bool)>()
            };

            var cursorPos = __instance.targetLookPos;
            var hits = Physics2D.OverlapPointAll(cursorPos);

            var hovered = new HashSet<JESSurvivorBehaviour>();
            foreach (Collider2D hit in hits)
            {
                var jes = hit.GetComponentInParent<JESSurvivorBehaviour>();
                if (jes != null)
                {
                    hovered.Add(jes);
                }
            }
            // IF the game got lagging, 80%+ is due to foreach searching
            // Normally, level 1 has the most JES spawned than other layers
            foreach (var jes in JESSurvivorBehaviour.ListofJES)
            {
                if (jes == null || jes.State == EncounterState.Dead)
                {
                    continue;
                }

                // Survivors under the cursor stay damageable.
                if (hovered.Contains(jes))
                {
                    continue;
                }

                var build = jes.GetComponent<BuildingEntity>();
                if (build == null || build.cantHit)
                {
                    continue;
                }

                state.list.Add((build, build.cantHit));
                build.cantHit = true;
            }

            return state;
        }

        public static void Restore(ProtectionList state)
        {
            if (state.list == null)
            {
                return;
            }

            foreach (var (build, original) in state.list)
            {
                if (build != null)
                {
                    build.cantHit = original;
                }
            }
        }

        [HarmonyFinalizer]
        public static System.Exception Finalizer(System.Exception __exception, ProtectionList __state)
        {
            Restore(__state);
            return __exception;
        }
    }
}
