using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine.UI;

namespace JustEnoughSurvivors
{
    public static class JESCompat
    {
        // Getters / Setters for BuildingEntity.health
        private static readonly Func<BuildingEntity, float> HealthGetter;
        private static readonly Action<BuildingEntity, float> HealthSetter;
        private static readonly AccessTools.FieldRef<BuildingEntity, float> HealthFieldRef;
        private static readonly AccessTools.FieldRef<PlayerCamera, Button> TradeHugButtonRef;
        private static readonly MethodInfo SteamUnlockMethod;
        private static PlayerCamera _cachedHugCam;
        private static Button _cachedHugButton;

        public static bool HasHealthProperty { get; }
        public static bool HasHealthField { get; }
        public static bool HasTradeHugButton { get; }
        public static bool HasSteamAchievements => SteamUnlockMethod != null;

        static JESCompat()
        {
            PropertyInfo healthProp = AccessTools.Property(typeof(BuildingEntity), "health");
            if (healthProp != null)
            {
                MethodInfo getter = healthProp.GetGetMethod(true);
                MethodInfo setter = healthProp.GetSetMethod(true);
                if (getter != null)
                {
                    HealthGetter = (Func<BuildingEntity, float>)Delegate.CreateDelegate(typeof(Func<BuildingEntity, float>), getter);
                }
                if (setter != null)
                {
                    HealthSetter = (Action<BuildingEntity, float>)Delegate.CreateDelegate(typeof(Action<BuildingEntity, float>), setter);
                }
                HasHealthProperty = HealthGetter != null && HealthSetter != null;
            }

            if (!HasHealthProperty)
            {
                FieldInfo healthField = AccessTools.Field(typeof(BuildingEntity), "health");
                if (healthField != null && healthField.FieldType == typeof(float))
                {
                    HealthFieldRef = AccessTools.FieldRefAccess<BuildingEntity, float>(healthField);
                    HasHealthField = true;
                }
            }

            FieldInfo hugButtonField = AccessTools.Field(typeof(PlayerCamera), "tradeHugButton");
            if (hugButtonField != null && typeof(Button).IsAssignableFrom(hugButtonField.FieldType))
            {
                TradeHugButtonRef = AccessTools.FieldRefAccess<PlayerCamera, Button>(hugButtonField);
                HasTradeHugButton = true;
            }

            Type steamType = AccessTools.TypeByName("SteamManager");
            if (steamType != null)
            {
                SteamUnlockMethod = AccessTools.Method(steamType, "TryUnlockAchievement", new[] { typeof(string) });
            }
        }

        public static float GetHealth(BuildingEntity build)
        {
            if (build == null) return 0f;
            if (HasHealthProperty) return HealthGetter(build);
            if (HasHealthField) return HealthFieldRef(build);
            return 0f;
        }

        public static void SetHealth(BuildingEntity build, float value)
        {
            if (build == null) return;
            if (HasHealthProperty) HealthSetter(build, value);
            else if (HasHealthField) HealthFieldRef(build) = value;
        }

        public static string DescribeHealthMode() =>
            HasHealthProperty ? "property" : (HasHealthField ? "field" : "missing");

        public static Button GetTradeHugButton(PlayerCamera cam)
        {
            if (cam == null)
            {
                return null;
            }

            if (HasTradeHugButton)
            {
                return TradeHugButtonRef(cam);
            }

            if (_cachedHugCam == cam && _cachedHugButton != null)
            {
                return _cachedHugButton;
            }

            Button existing = FindExistingHugButton(cam);
            if (existing != null)
            {
                _cachedHugCam = cam;
                _cachedHugButton = existing;
                JESPlugin.Log?.LogInfo("[JES] Found existing Demo Trader Hug button via TraderTryHug listener.");
            }
            return existing;
        }
        // Throws warns and won't work, but just leave it.
        public static void TryUnlockAchievement(string achievementId)
        {
            if (SteamUnlockMethod == null || string.IsNullOrEmpty(achievementId))
            {
                return;
            }

            try
            {
                SteamUnlockMethod.Invoke(null, new object[] { achievementId });
            }
            catch
            {
            }
        }

        private static Button FindExistingHugButton(PlayerCamera cam)
        {
            if (cam.tradeMenu == null)
            {
                return null;
            }

            foreach (Button btn in cam.tradeMenu.GetComponentsInChildren<Button>(true))
            {
                if (btn == null || btn.onClick == null)
                {
                    continue;
                }

                int count = btn.onClick.GetPersistentEventCount();
                for (int i = 0; i < count; i++)
                {
                    if (string.Equals(btn.onClick.GetPersistentMethodName(i), "TraderTryHug", StringComparison.Ordinal))
                    {
                        return btn;
                    }
                }
            }
            return null;
        }
    }
}
