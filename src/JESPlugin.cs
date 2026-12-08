using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

namespace JustEnoughSurvivors
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class JESPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.jes.mod";
        public const string PluginName = "Just Enough Survivors";
        public const string PluginVersion = "1.0.1";

        public static JESPlugin Instance { get; private set; }
        public static ManualLogSource Log { get; private set; }

        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;
            Log = Logger;

            JESConfig.Bind(Config);
            JESLocalization.Load();

            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll(Assembly.GetExecutingAssembly());

            int patchedCount = _harmony.GetPatchedMethods().Count();
            Log.LogInfo($"{PluginName} v{PluginVersion} loaded ({patchedCount} methods patched).");
        }
    }
}
