using HarmonyLib;
using UnityEngine;

namespace JustEnoughSurvivors.Patches
{
    [HarmonyPatch]
    public static class Layer5BossPatches
    {
        private static bool _convertedThisLayer;

        [HarmonyPatch(typeof(WorldGeneration), nameof(WorldGeneration.Clear))]
        [HarmonyPrefix]
        public static void ClearPrefix()
        {
            _convertedThisLayer = false;
        }

        [HarmonyPatch(typeof(WorldGeneration), "InstantiateWorld")]
        [HarmonyPrefix]
        public static void InstantiateWorldPrefix()
        {
            _convertedThisLayer = false;
        }

        [HarmonyPatch(typeof(MoodleManager), "AddAllMoodles")]
        [HarmonyPostfix]
        public static void AddAllMoodlesPostfix()
        {
            if (_convertedThisLayer)
            {
                return;
            }

            if (WorldGeneration.world == null || WorldGeneration.world.biomeDepth != 4)
            {
                return;
            }

            if (PlayerCamera.main == null || PlayerCamera.main.body == null)
            {
                return;
            }

            Body body = PlayerCamera.main.body;
            if (body.horrifiedLevel <= 0f && body.focusedLevel <= 0f)
            {
                return;
            }

            _convertedThisLayer = true;

            JESSurvivorBehaviour[] survivors = Object.FindObjectsOfType<JESSurvivorBehaviour>();
            int converted = 0;
            foreach (JESSurvivorBehaviour survivor in survivors)
            {
                if (survivor != null && survivor.State == EncounterState.Dormant)
                {
                    survivor.ConvertToVanillaCorpse();
                    converted++;
                }
            }

            if (converted > 0)
            {
                JESPlugin.Log?.LogInfo($"[JES-Layer5Boss] Layer 5 boss moodle triggered: converted {converted} unencountered JES survivor(s) into corpses.");
            }
        }
    }
}
