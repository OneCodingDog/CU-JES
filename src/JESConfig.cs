using BepInEx.Configuration;

namespace JustEnoughSurvivors
{
    public static class JESConfig
    {
        // Spawning
        public static ConfigEntry<float> BaseAliveChance { get; private set; }
        public static ConfigEntry<float> MinSurvivorSpacingTiles { get; private set; }
        public static ConfigEntry<int> MaxSpawnLayer { get; private set; }
        public static ConfigEntry<float> EncounterRadiusTiles { get; private set; }

        // Injured
        public static ConfigEntry<float> InjuredInitialHP { get; private set; }
        public static ConfigEntry<float> InjuredRescueHP { get; private set; }
        public static ConfigEntry<float> InjuredDecayPerSecond { get; private set; }
        public static ConfigEntry<float> InjuredDecayGraceSeconds { get; private set; }
        public static ConfigEntry<float> InjuredAbandonmentSeconds { get; private set; }
        public static ConfigEntry<int> InjuredRescuePurchaseValue { get; private set; }
        public static ConfigEntry<float> InjuredRescueReputation { get; private set; }

        // Depressed
        public static ConfigEntry<float> DepressedStartingMoodMin { get; private set; }
        public static ConfigEntry<float> DepressedStartingMoodMax { get; private set; }
        public static ConfigEntry<float> DepressedMoodDecayPerSecond { get; private set; }
        public static ConfigEntry<float> DepressedDecayGraceSeconds { get; private set; }
        public static ConfigEntry<float> DepressedRescueMoodThreshold { get; private set; }
        public static ConfigEntry<float> DepressedHugScareThreshold { get; private set; }
        public static ConfigEntry<float> DepressedTalkCooldownSeconds { get; private set; }
        public static ConfigEntry<float> DepressedHugCooldownSeconds { get; private set; }
        public static ConfigEntry<float> DepressedRescueReputationMin { get; private set; }
        public static ConfigEntry<float> DepressedRescueReputationMax { get; private set; }
        public static ConfigEntry<int> DepressedRescuePurchaseMin { get; private set; }
        public static ConfigEntry<int> DepressedRescuePurchaseMax { get; private set; }

        // Camper
        public static ConfigEntry<float> CamperCampfireSpawnChance { get; private set; }

        // Loot
        public static ConfigEntry<int> InjuredMaxLootItems { get; private set; }
        public static ConfigEntry<int> DepressedMaxLootItems { get; private set; }
        public static ConfigEntry<int> CamperMaxLootItems { get; private set; }
        public static ConfigEntry<bool> AllowJesFirearmLoot { get; private set; }

        // Carry
        public static ConfigEntry<float> InjuredExpieWeight {get; private set; }
        public static ConfigEntry<float> InjuredMilkyWeight { get; private set; }
        public static ConfigEntry<float> InjuredDuneWeight { get; private set; }
        public static ConfigEntry<float> InjuredCustomNPCWeight { get; private set; }
        public static ConfigEntry<float> CarrySafeImpactSpeed { get; private set; }
        public static ConfigEntry<float> CarryImpactDamagePerSpeed { get; private set; }
        public static ConfigEntry<float> CarryDrowningDrainPerSecond { get; private set; }

        // Debug
        public static ConfigEntry<bool> DebugDialoguePrefix { get; private set; }

        public static void Bind(ConfigFile config)
        {
            BaseAliveChance = config.Bind("Spawning", "BaseAliveChance", 0.75f,
                "Layer 1 probability to replace a corpse with an alive JES survivor.");
            MinSurvivorSpacingTiles = config.Bind("Spawning", "MinSurvivorSpacingTiles", 50f,
                "Minimum tile distance from any existing alive survivor.");
            MaxSpawnLayer = config.Bind("Spawning", "MaxSpawnLayer", 8,
                "Deepest 1-based layer where JES alive survivors can spawn.");
            EncounterRadiusTiles = config.Bind("Spawning", "EncounterRadiusTiles", 15f,
                "Distance / sight radius that activates dormant Injured/Depressed NPCs.");

            InjuredInitialHP = config.Bind("Injured", "InitialWoundedHP", 300f,
                "Starting displayed HP of a wounded Injured survivor (above the 200 vanilla Trader death threshold).");
            InjuredRescueHP = config.Bind("Injured", "RescueTargetHP", 600f,
                "Displayed HP required to stabilize and rescue an Injured survivor.");
            InjuredDecayPerSecond = config.Bind("Injured", "DecayPerSecond", 4.0f,
                "HP lost per second after grace period.");
            InjuredDecayGraceSeconds = config.Bind("Injured", "DecayGraceSeconds", 10.0f,
                "Seconds after activation or receiving medical aid before decay resumes.");
            InjuredAbandonmentSeconds = config.Bind("Injured", "AbandonmentSeconds", 60.0f,
                "Seconds outside encounter radius before an Injured survivor dies.");
            InjuredRescuePurchaseValue = config.Bind("Injured", "RescueCredit", 25,
                "Initial Trader purchase credit granted on Injured rescue.");
            InjuredRescueReputation = config.Bind("Injured", "RescueReputation", 150f,
                "Initial Trader reputation granted on rescue.");

            DepressedStartingMoodMin = config.Bind("Depressed", "StartingMoodMin", -60f,
                "Minimum initial NPC Mood roll.");
            DepressedStartingMoodMax = config.Bind("Depressed", "StartingMoodMax", -40f,
                "Maximum initial NPC Mood roll.");
            DepressedMoodDecayPerSecond = config.Bind("Depressed", "MoodDecayPerSecond", 1.0f,
                "Mood lost per second after grace period.");
            DepressedDecayGraceSeconds = config.Bind("Depressed", "DecayGraceSeconds", 10.0f,
                "Seconds after activation or a soothing action before decay resumes.");
            DepressedRescueMoodThreshold = config.Bind("Depressed", "RescueMoodThreshold", -30f,
                "NPC Mood required to rise above Gloomy (depression2 < -30) and complete rescue.");
            DepressedHugScareThreshold = config.Bind("Depressed", "HugScareThreshold", -45f,
                "Below this mood, Hug fails/scares the NPC.");
            DepressedTalkCooldownSeconds = config.Bind("Depressed", "TalkCooldownSeconds", 6.0f,
                "Cooldown between Talk actions.");
            DepressedHugCooldownSeconds = config.Bind("Depressed", "HugCooldownSeconds", 12.0f,
                "Cooldown between Hug actions.");
            DepressedRescueReputationMin = config.Bind("Depressed", "RescueReputationMin", 120f,
                "Minimum initial Trader reputation granted on soothing.");
            DepressedRescueReputationMax = config.Bind("Depressed", "RescueReputationMax", 150f,
                "Maximum initial Trader reputation granted on soothing.");
            DepressedRescuePurchaseMin = config.Bind("Depressed", "RescueCreditMin", 15,
                "Minimum initial Trader purchase credit granted on soothing.");
            DepressedRescuePurchaseMax = config.Bind("Depressed", "RescueCreditMax", 30,
                "Maximum initial Trader purchase credit granted on soothing.");

            CamperCampfireSpawnChance = config.Bind("Camper", "CampfireSpawnChance", 0.50f,
                "Probability to spawn a lit campfire near a Camper.");

            InjuredMaxLootItems = config.Bind("Loot", "InjuredMaxLootItems", 4,
                "Maximum inventory items kept on Injured JES survivors (trimmed below vanilla Traders).");
            DepressedMaxLootItems = config.Bind("Loot", "DepressedMaxLootItems", 5,
                "Maximum inventory items kept on Depressed JES survivors (trimmed below vanilla Traders).");
            CamperMaxLootItems = config.Bind("Loot", "CamperMaxLootItems", 7,
                "Maximum inventory items kept on Camper JES survivors (trimmed below vanilla Traders).");
            AllowJesFirearmLoot = config.Bind("Loot", "AllowJesFirearmLoot", false,
                "Whether JES survivors may keep guaranteed firearms (pistol/rifle/shotgun) in inventory.");

            InjuredExpieWeight = config.Bind("Carrying", "InjuredExpieWeight", 9.0f, "The weight of expie when carrying by the player.");
            InjuredMilkyWeight = config.Bind("Carrying", "InjuredMilkyWeight", 8.5f, "The weight of milky when carrying by the player.");
            InjuredDuneWeight = config.Bind("Carrying", "InjuredDuneWeight", 10.0f, "The weight of dune when carrying by the player.");
            InjuredCustomNPCWeight = config.Bind("Carrying", "InjuredCustomNPCWeight", 9.0f, "The weight of customized npc (if any) when carrying by the player.");
            CarrySafeImpactSpeed = config.Bind("Carrying", "SafeImpactSpeed", 25.0f, "Minimum ragdoll collision speed before a dropped or thrown survivor takes impact damage.");
            CarryImpactDamagePerSpeed = config.Bind("Carrying", "ImpactDamagePerSpeed", 3.0f, "HP damage dealt per unit of impact speed above SafeImpactSpeed.");
            CarryDrowningDrainPerSecond = config.Bind("Carrying", "DrowningDrainPerSecond", 3.0f, "Additional HP lost per second while a ragdolled survivor's head is submerged in fluid.");
            
            DebugDialoguePrefix = config.Bind("Debug", "DebugDialoguePrefix", false,
                "Prefix customized JES dialogue lines with '[JES] ' for easy in-game debugging.");
        }
    }
}
