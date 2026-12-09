using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace JustEnoughSurvivors.Patches
{
    [HarmonyPatch(typeof(WorldGeneration), nameof(WorldGeneration.DistributeEntities))]
    public static class SpawnPatches
    {
        private static readonly Vector2Int[] CampfireOffsets =
        {
            new Vector2Int(2, 0),
            new Vector2Int(-2, 0),
            new Vector2Int(3, 0),
            new Vector2Int(-3, 0)
        };

        private static bool ShouldIntercept(WorldGeneration world, GameObject basObj, out int oneBasedLayer)
        {
            oneBasedLayer = 0;
            if (world == null || basObj == null)
            {
                return false;
            }

            if (world.biomeOverride != WorldGeneration.OverrideSceneType.None)
            {
                return false;
            }

            if (!basObj.TryGetComponent<CorpseScript>(out var corpseTemplate) || corpseTemplate.animalCorpse)
            {
                return false;
            }

            oneBasedLayer = world.biomeDepth + 1;
            return oneBasedLayer >= 1 && oneBasedLayer <= JESConfig.MaxSpawnLayer.Value;
        }

        [HarmonyPrefix]
        public static void Prefix(WorldGeneration __instance, GameObject basObj, out HashSet<CorpseScript> __state)
        {
            if (!ShouldIntercept(__instance, basObj, out _))
            {
                __state = null;
                return;
            }

            __state = new HashSet<CorpseScript>(Object.FindObjectsOfType<CorpseScript>());
        }

        [HarmonyPostfix]
        public static void Postfix(WorldGeneration __instance, GameObject basObj, HashSet<CorpseScript> __state)
        {
            if (__state == null || !ShouldIntercept(__instance, basObj, out int layer))
            {
                return;
            }

            float aliveChance = JESConfig.BaseAliveChance.Value * (9f - layer) / 8f;
            if (aliveChance <= 0f)
            {
                return;
            }

            float minSpacing = JESConfig.MinSurvivorSpacingTiles.Value;
            List<Vector2> alivePositions = CollectAliveTraderPositions();

            CorpseScript[] allCorpses = Object.FindObjectsOfType<CorpseScript>();
            foreach (CorpseScript corpse in allCorpses)
            {
                if (corpse == null || corpse.animalCorpse || __state.Contains(corpse))
                {
                    continue;
                }

                Vector3 spawnPos = corpse.transform.position;
                if (IsInLiquid(__instance, spawnPos))
                {
                    continue;
                }

                if (IsTooCloseToAliveSurvivor(spawnPos, alivePositions, minSpacing))
                {
                    continue;
                }

                if (Random.value > aliveChance)
                {
                    continue;
                }

                if (TryReplaceWithSurvivor(__instance, corpse, spawnPos, out Vector2 placedPos))
                {
                    alivePositions.Add(placedPos);
                }
            }
        }

        private static List<Vector2> CollectAliveTraderPositions()
        {
            var positions = new List<Vector2>();
            TraderScript[] traders = Object.FindObjectsOfType<TraderScript>();
            foreach (TraderScript trader in traders)
            {
                if (trader == null)
                {
                    continue;
                }
                // Seems like the reason that the game freezes at loading screen
                // The full release of CU: use getters and setter, demo is public variables
                BuildingEntity build = trader.GetComponent<BuildingEntity>();
                if (build != null && JESCompat.GetHealth(build) > JESSurvivorBehaviour.VanillaDeadHealthThreshold)
                {
                    positions.Add(trader.transform.position);
                }
            }
            return positions;
        }

        private static bool IsInLiquid(WorldGeneration world, Vector3 worldPos)
        {
            if (FluidManager.main == null || FluidManager.main.fluid == null)
            {
                return false;
            }

            Vector2Int blockPos = world.WorldToBlockPos(worldPos);
            return FluidManager.main.HasLiquid(blockPos) ||
                   FluidManager.main.HasLiquid(blockPos + Vector2Int.up);
        }

        private static bool IsTooCloseToAliveSurvivor(Vector3 candidate, List<Vector2> alivePositions, float minSpacing)
        {
            float sqrMin = minSpacing * minSpacing;
            Vector2 c2 = candidate;
            foreach (Vector2 pos in alivePositions)
            {
                if ((pos - c2).sqrMagnitude < sqrMin)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool TryReplaceWithSurvivor(WorldGeneration world, CorpseScript corpse, Vector3 spawnPos, out Vector2 placedPos)
        {
            placedPos = spawnPos;
            SurvivorType type = RollSurvivorType();
            Object traderPrefab = LoadTraderPrefabForType(type, out string prefabName);
            if (traderPrefab == null)
            {
                JESPlugin.Log?.LogWarning($"Could not load trader prefab '{prefabName}'.");
                return false;
            }

            Object.Destroy(corpse.gameObject);

            GameObject traderObj = Object.Instantiate(traderPrefab, spawnPos, Quaternion.identity) as GameObject;
            if (traderObj == null)
            {
                return false;
            }

            var jes = traderObj.AddComponent<JESSurvivorBehaviour>();
            jes.Initialize(type);

            if (type == SurvivorType.Camper && Random.value < JESConfig.CamperCampfireSpawnChance.Value)
            {
                TrySpawnCampfireNearby(world, spawnPos);
            }

            return true;
        }

        internal static Object LoadTraderPrefabForType(SurvivorType type, out string prefabName)
        {
            var candidates = new List<(string name, Object prefab)>(3);
            for (int i = 1; i <= 3; i++)
            {
                string candidateName = "trader" + i;
                Object loaded = Resources.Load(candidateName);
                if (loaded == null)
                {
                    continue;
                }

                if (type == SurvivorType.Depressed && loaded is GameObject go &&
                    go.TryGetComponent<TraderScript>(out var trader) && trader.character == 2)
                {
                    continue;
                }

                candidates.Add((candidateName, loaded));
            }

            if (candidates.Count == 0)
            {
                prefabName = "trader1";
                return Resources.Load(prefabName);
            }

            var chosen = candidates[Random.Range(0, candidates.Count)];
            prefabName = chosen.name;
            return chosen.prefab;
        }

        private static SurvivorType RollSurvivorType()
        {
            int roll = Random.Range(0, 3);
            return roll switch
            {
                0 => SurvivorType.Injured,
                1 => SurvivorType.Depressed,
                _ => SurvivorType.Camper
            };
        }

        internal static void TrySpawnCampfireNearby(WorldGeneration world, Vector3 traderPos)
        {
            Vector2Int originBlock = world.WorldToBlockPos(traderPos + Vector3.up * 0.5f);

            foreach (Vector2Int offset in CampfireOffsets)
            {
                for (int dy = 1; dy >= -2; dy--)
                {
                    Vector2Int candidate = new Vector2Int(originBlock.x + offset.x, originBlock.y + dy);
                    if (candidate.x <= 1 || candidate.x >= world.width - 2 ||
                        candidate.y <= 1 || candidate.y >= world.height - 2)
                    {
                        continue;
                    }

                    ushort here = world.GetBlock(candidate);
                    ushort below = world.GetBlock(candidate + Vector2Int.down);
                    if (here != 0 || below == 0)
                    {
                        continue;
                    }

                    if (FluidManager.main != null && FluidManager.main.HasLiquid(candidate))
                    {
                        continue;
                    }

                    Vector2 worldSpot = world.BlockToWorldPos(candidate);
                    Utils.Create("campfire", worldSpot, 0f);
                    return;
                }
            }
        }
    }
}
