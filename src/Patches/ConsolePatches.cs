using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace JustEnoughSurvivors.Patches
{
    [HarmonyPatch]
    public static class ConsolePatches
    {
        private static readonly MethodInfo LogToConsoleMethod =
            AccessTools.Method(typeof(ConsoleScript), "LogToConsole", new[] { typeof(string) });

        private static readonly MethodInfo CheckForWorldMethod =
            AccessTools.Method(typeof(ConsoleScript), "CheckForWorld");

        private static readonly MethodInfo ParsePositionMethod =
            AccessTools.Method(typeof(ConsoleScript), "ParsePosition", new[] { typeof(string) });

        [HarmonyPatch(typeof(ConsoleScript), nameof(ConsoleScript.RegisterAllCommands))]
        [HarmonyPostfix]
        public static void RegisterAllCommandsPostfix(ConsoleScript __instance)
        {
            EnsureCommandsRegistered(__instance);
        }

        [HarmonyPatch(typeof(ConsoleScript), nameof(ConsoleScript.ToggleActiveState))]
        [HarmonyPostfix]
        public static void ToggleActiveStatePostfix(ConsoleScript __instance)
        {
            EnsureCommandsRegistered(__instance);
        }

        private static void EnsureCommandsRegistered(ConsoleScript console)
        {
            bool added = false;

            if (ConsoleScript.SearchExact("spawnjes") == null)
            {
                var autofill = new Dictionary<int, List<string>>
                {
                    { 0, new List<string> { "injured", "depressed", "camper", "random" } }
                };

                ConsoleScript.Commands.Add(new Command(
                    "spawnjes",
                    "Spawns a JES survivor (injured, depressed, camper, or random) at cursor or given position.",
                    delegate(string[] args) { ExecuteSpawnJes(console, args); },
                    autofill,
                    ("string type", "injured, depressed, camper, or random (defaults to random)"),
                    ("position", "Optional spawn position (defaults to cursor)"),
                    ("bool campfire", "Optional (camper only): force campfire spawn")));
                added = true;
            }

            if (ConsoleScript.SearchExact("jesinfo") == null)
            {
                ConsoleScript.Commands.Add(new Command(
                    "jesinfo",
                    "Lists all JES survivors in the current layer with their state, distance, and HP/mood.",
                    delegate { ExecuteJesInfo(console); },
                    null));
                added = true;
            }

            if (added)
            {
                JESPlugin.Log?.LogInfo("[JES-Console] Registered JES console commands (spawnjes, jesinfo).");
            }
        }

        private static void ExecuteSpawnJes(ConsoleScript console, string[] args)
        {
            CheckForWorld(console);

            string typeArg = args.Length > 1 ? args[1].ToLowerInvariant() : "random";
            SurvivorType type;
            switch (typeArg)
            {
                case "injured":
                    type = SurvivorType.Injured;
                    break;
                case "depressed":
                    type = SurvivorType.Depressed;
                    break;
                case "camper":
                    type = SurvivorType.Camper;
                    break;
                case "random":
                    int roll = UnityEngine.Random.Range(0, 3);
                    type = roll == 0 ? SurvivorType.Injured : (roll == 1 ? SurvivorType.Depressed : SurvivorType.Camper);
                    break;
                default:
                    throw new Exception($"Unknown JES survivor type \"{typeArg}\". Expected: injured, depressed, camper, or random.");
            }

            Vector2 pos = ParsePosition(console, args.Length > 2 ? args[2] : "cursor");

            UnityEngine.Object traderPrefab = SpawnPatches.LoadTraderPrefabForType(type, out string prefabName);
            if (traderPrefab == null)
            {
                throw new Exception($"Could not load vanilla prefab \"{prefabName}\".");
            }

            GameObject traderObj = UnityEngine.Object.Instantiate(traderPrefab, pos, Quaternion.identity) as GameObject;
            if (traderObj == null)
            {
                throw new Exception("Failed to instantiate trader object.");
            }

            if (traderObj.TryGetComponent<BuildingEntity>(out var build) && WorldGeneration.world != null)
            {
                build.blockPlacedOn = WorldGeneration.world.WorldToBlockPos(pos + Vector2.down);
            }

            var jes = traderObj.AddComponent<JESSurvivorBehaviour>();
            jes.Initialize(type);

            bool spawnedCampfire = false;
            if (type == SurvivorType.Camper && WorldGeneration.world != null)
            {
                bool forceCampfire;
                if (args.Length > 3)
                {
                    if (!bool.TryParse(args[3], out forceCampfire))
                    {
                        throw new Exception($"Invalid bool \"{args[3]}\" for campfire argument.");
                    }
                }
                else
                {
                    forceCampfire = UnityEngine.Random.value < JESConfig.CamperCampfireSpawnChance.Value;
                }

                if (forceCampfire)
                {
                    SpawnPatches.TrySpawnCampfireNearby(WorldGeneration.world, pos);
                    spawnedCampfire = true;
                }
            }

            string charName = traderObj.TryGetComponent<TraderScript>(out var spawnedTrader)
                ? JESLocalization.GetCharacterName(spawnedTrader.character)
                : prefabName;
            string extra = type == SurvivorType.Camper && spawnedCampfire ? " (with campfire attempt)" : "";
            LogToConsole(console, $"Spawned JES {type} survivor ({charName} / {prefabName}){extra} at {pos}.");
        }

        private static void ExecuteJesInfo(ConsoleScript console)
        {
            CheckForWorld(console);

            JESSurvivorBehaviour[] survivors = UnityEngine.Object.FindObjectsOfType<JESSurvivorBehaviour>();
            if (survivors.Length == 0)
            {
                LogToConsole(console, "No JES survivors found in the current layer.");
                return;
            }

            Body body = PlayerCamera.main != null ? PlayerCamera.main.body : null;
            var sb = new StringBuilder();
            sb.AppendLine($"JES survivors ({survivors.Length}):");

            foreach (JESSurvivorBehaviour s in survivors)
            {
                if (s == null) continue;
                TraderScript t = s.GetComponent<TraderScript>();
                string charLabel = t != null ? JESLocalization.GetCharacterName(t.character) : "?";
                float dist = body != null ? Vector2.Distance(s.transform.position, body.transform.position) : -1f;
                string metric = s.Type switch
                {
                    SurvivorType.Injured => $"HP={s.EffectiveHP:F0}/{JESConfig.InjuredRescueHP.Value:F0}",
                    SurvivorType.Depressed => $"Mood={s.NpcMood:F1}/{JESConfig.DepressedRescueMoodThreshold.Value:F0}",
                    _ => "Camper"
                };
                int itemCount = t != null && t.items != null ? t.items.Count : 0;
                string statusTag = s.IsCommittingSuicide
                    ? " [SUICIDE]"
                    : (s.IsDuneProvoked ? (s.IsDuneNearDeath ? " [NEAR-DEATH]" : " [PROVOKED]") : "");
                sb.AppendLine($"- {s.Type} ({charLabel}) [{s.State}{statusTag}] | {metric} | Items={itemCount} | dist={dist:F1} | pos=({s.transform.position.x:F1}, {s.transform.position.y:F1})");
            }

            LogToConsole(console, sb.ToString().TrimEnd());
        }

        private static void CheckForWorld(ConsoleScript console)
        {
            try
            {
                CheckForWorldMethod?.Invoke(console, null);
            }
            catch (TargetInvocationException ex) when (ex.InnerException != null)
            {
                throw ex.InnerException;
            }
        }

        private static Vector2 ParsePosition(ConsoleScript console, string arg)
        {
            try
            {
                return (Vector2)ParsePositionMethod.Invoke(console, new object[] { arg });
            }
            catch (TargetInvocationException ex) when (ex.InnerException != null)
            {
                throw ex.InnerException;
            }
        }

        private static void LogToConsole(ConsoleScript console, string message)
        {
            LogToConsoleMethod?.Invoke(console, new object[] { message });
        }
    }
}
