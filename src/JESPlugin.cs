using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace JustEnoughSurvivors
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class JESPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.jes.mod";
        public const string PluginName = "Just Enough Survivors";
        public const string PluginVersion = "1.1.0";

        public static JESPlugin Instance { get; private set; }
        public static ManualLogSource Log { get; private set; }

        public static string CurrentCUVersion { get; private set; }

        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;
            Log = Logger;

            CurrentCUVersion = Application.version;
            // 7.0.1 For lastest demo on steam
            // 1.1.0 For lastest full release on steam
            Log.LogInfo($"[JES-Plugin] Game: {Application.productName} v{CurrentCUVersion} (health={JESCompat.DescribeHealthMode()}, hugButton={JESCompat.HasTradeHugButton}, steam={JESCompat.HasSteamAchievements})");

            JESConfig.Bind(Config);
            JESLocalization.Load();

            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll(Assembly.GetExecutingAssembly());

            int patchedCount = _harmony.GetPatchedMethods().Count();
            Log.LogInfo($"[JES-Plugin] {PluginName} v{PluginVersion} loaded ({patchedCount} methods patched).");
        }
    }
}
