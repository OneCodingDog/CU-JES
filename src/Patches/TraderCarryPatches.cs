using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace JustEnoughSurvivors.Patches
{
    [HarmonyPatch]
    public static class TraderCarryPatches
    {
        private static readonly AccessTools.FieldRef<TurretScript, float> TurretBeepTimeRef =
            AccessTools.FieldRefAccess<TurretScript, float>("beepTime");

        private static readonly AccessTools.FieldRef<TurretScript, SpriteRenderer> TurretSprRef =
            AccessTools.FieldRefAccess<TurretScript, SpriteRenderer>("spr");

        private static readonly AccessTools.FieldRef<Talker, string> TalkerCurrentStringRef =
            AccessTools.FieldRefAccess<Talker, string>("currentString");

        private static bool HasActiveLivingRagdoll()
        {
            foreach (JESRagdoll r in JESRagdoll.TrackedRagdolls)
            {
                if (r != null && r.IsRagdolled && r.Owner != null && r.Owner.State != EncounterState.Dead)
                {
                    return true;
                }
            }
            return false;
        }

        [HarmonyPatch(typeof(PlayerCamera), "HandleThrowLine")]
        [HarmonyPostfix]
        public static void ThrowLinePostfix(PlayerCamera __instance)
        {
            if (!JESCarryManager.isCarrying)
            {
                return;
            }
            if (JESCarryManager.isCarrying && JESCarryManager.ThrowHoldTime >= 0.15f)
            {
                __instance.throwRenderer.enabled = true;
                Vector2 vel = JESCarryManager.calThrowVel(Mathf.Clamp01(JESCarryManager.ThrowHoldTime * 2f));
                Vector2 pos = JESCarryManager.currentCarryingTrader.transform.position;
                for (int i = 0; i < __instance.throwRenderer.positionCount; i++)
                {
                    pos += vel * Time.fixedDeltaTime;
                    vel += Physics2D.gravity * Time.fixedDeltaTime;
                    __instance.throwRenderer.SetPosition(i, pos);
                }
            }
            else
            {
                __instance.throwRenderer.enabled = false;
            }

        }

        [HarmonyPatch(typeof(WorldGeneration), nameof(WorldGeneration.CreateExplosion))]
        [HarmonyPostfix]
        public static void CreateExplosionPostfix(ExplosionParams param)
        {
            if (param == null || JESRagdoll.TrackedRagdolls.Count == 0)
            {
                return;
            }

            var snapshot = new List<JESRagdoll>(JESRagdoll.TrackedRagdolls);
            float radius = Mathf.Max(2f, param.range + 0.75f);
            foreach (JESRagdoll ragdoll in snapshot)
            {
                if (ragdoll == null || ragdoll.Owner == null) continue;
                if (ragdoll.Owner.Type != SurvivorType.Injured || !ragdoll.Owner.IsPreRescueCrisis || ragdoll.Owner.State == EncounterState.Dead) continue;
                if (!ragdoll.IsRagdolled && Time.time > ragdoll.ThrownUntil) continue;
                if (Vector2.Distance(param.position, ragdoll.CurrentCenterPosition) > radius) continue;

                ragdoll.ApplyExplosionBlast(param.position, param.velocity);
                ragdoll.Owner.KillByThrownTrap("Mine/Explosion");
            }
        }

        [HarmonyPatch(typeof(SpikeStabberScript), nameof(SpikeStabberScript.CheckStab))]
        [HarmonyPostfix]
        public static void SpikeCheckStabPostfix(SpikeStabberScript __instance)
        {
            if (__instance == null || JESRagdoll.TrackedRagdolls.Count == 0)
            {
                return;
            }

            RaycastHit2D[] hits = Physics2D.RaycastAll(__instance.transform.position, __instance.transform.up, 6f);
            HashSet<JESRagdoll> hitRagdolls = null;
            for (int i = 0; i < hits.Length; i++)
            {
                RaycastHit2D hit = hits[i];
                if (hit.collider == null || hit.transform == __instance.transform) continue;
                if (!hit.collider.TryGetComponent<JESRagdollLimbSensor>(out var sensor) || sensor.Owner == null) continue;
                JESRagdoll ragdoll = sensor.Owner;
                if (!ragdoll.IsRagdolled || ragdoll.Owner == null || ragdoll.Owner.State == EncounterState.Dead) continue;

                if (hit.rigidbody != null)
                {
                    hit.rigidbody.AddForce(__instance.transform.up * 260f * __instance.damageMult, ForceMode2D.Impulse);
                }
                hitRagdolls ??= new HashSet<JESRagdoll>();
                hitRagdolls.Add(ragdoll);
            }

            if (hitRagdolls != null && hitRagdolls.Count > 0)
            {
                Sound.Play("loudStab", __instance.transform.position);
                if (__instance.spikeRenderer != null && __instance.hitSpikeSprite != null)
                {
                    __instance.spikeRenderer.sprite = __instance.hitSpikeSprite;
                }
                PlayerCamera.main?.shaker?.Shake(35f);
                foreach (JESRagdoll ragdoll in hitRagdolls)
                {
                    ragdoll.Owner.KillByThrownTrap("SpikeStabber");
                }
            }
        }

        [HarmonyPatch(typeof(TurretScript), nameof(TurretScript.Shoot))]
        [HarmonyPostfix]
        public static void TurretShootPostfix(FireInfo info)
        {
            if (JESRagdoll.TrackedRagdolls.Count == 0)
            {
                return;
            }

            RaycastHit2D[] hits = Physics2D.RaycastAll(info.pos, info.dir, 200f, LayerMask.GetMask("Ground", "Body", "Limb"));
            HashSet<JESRagdoll> hitRagdolls = null;
            for (int i = 0; i < hits.Length; i++)
            {
                RaycastHit2D hit = hits[i];
                if (hit.collider == null || hit.transform == info.ignoreTrans) continue;
                if (hit.collider.gameObject.layer == 6) break;
                if (!hit.collider.TryGetComponent<JESRagdollLimbSensor>(out var sensor) || sensor.Owner == null) continue;
                JESRagdoll ragdoll = sensor.Owner;
                if (!ragdoll.IsRagdolled || ragdoll.Owner == null || ragdoll.Owner.State == EncounterState.Dead) continue;

                if (hit.rigidbody != null)
                {
                    hit.rigidbody.velocity += info.dir.normalized * 12f;
                }
                hitRagdolls ??= new HashSet<JESRagdoll>();
                hitRagdolls.Add(ragdoll);
            }

            if (hitRagdolls != null)
            {
                foreach (JESRagdoll ragdoll in hitRagdolls)
                {
                    ragdoll.Owner.KillByThrownTrap("Gunmine/Turret");
                }
            }
        }

        [HarmonyPatch(typeof(TurretScript), "Update")]
        [HarmonyPostfix]
        public static void TurretUpdatePostfix(TurretScript __instance)
        {
            if (__instance == null || __instance.didBeep || __instance.barrel == null || !HasActiveLivingRagdoll())
            {
                return;
            }
            if (PlayerCamera.main == null || PlayerCamera.main.body == null ||
                Vector2.SqrMagnitude(__instance.transform.position - PlayerCamera.main.body.transform.position) >= 10000f)
            {
                return;
            }

            RaycastHit2D[] hits = Physics2D.RaycastAll(
                __instance.barrel.position,
                __instance.transform.right * __instance.transform.localScale.x,
                200f,
                LayerMask.GetMask("Ground", "Body", "Limb"));
            for (int i = 0; i < hits.Length; i++)
            {
                RaycastHit2D hit = hits[i];
                if (hit.collider == null || hit.transform == __instance.transform) continue;
                if (hit.collider.gameObject.layer == 6) break;
                if (hit.collider.TryGetComponent<JESRagdollLimbSensor>(out var sensor) &&
                    sensor.Owner != null &&
                    sensor.Owner.IsRagdolled &&
                    sensor.Owner.Owner != null &&
                    sensor.Owner.Owner.State != EncounterState.Dead)
                {
                    Sound.Play("turretsee", __instance.transform.position, twoDimensional: true, pitchShift: false);
                    SpriteRenderer spr = TurretSprRef(__instance);
                    TurretBeepTimeRef(__instance) = (spr != null && spr.isVisible) ? 0f : -0.5f;
                    __instance.didBeep = true;
                    break;
                }
            }
        }

        [HarmonyPatch(typeof(Talker), nameof(Talker.Talk), new[] { typeof(List<string>), typeof(Limb), typeof(bool), typeof(bool) })]
        [HarmonyPostfix]
        public static void TalkUnderwaterMaskPostfix(Talker __instance)
        {
            if (__instance == null || __instance.body != null || __instance.trader == null)
            {
                return;
            }

            bool headSubmerged = false;
            if (__instance.trader.TryGetComponent<JESRagdoll>(out var ragdoll) && ragdoll.IsRagdolled)
            {
                headSubmerged = ragdoll.IsHeadInWater;
            }
            else if (JESCarryManager.currentCarryingTrader == __instance.trader &&
                     __instance.trader.head != null &&
                     FluidManager.main != null &&
                     WorldGeneration.world != null)
            {
                headSubmerged = FluidManager.main.WaterInfo(
                    WorldGeneration.world.WorldToBlockPos(__instance.trader.head.position)).type > 0;
            }

            if (!headSubmerged)
            {
                return;
            }

            ref string currentString = ref TalkerCurrentStringRef(__instance);
            if (string.IsNullOrEmpty(currentString) || currentString[0] == '(' || currentString[0] == '*')
            {
                return;
            }

            if (Talker.underwaterChars == null || Talker.underwaterChars.Length == 0)
            {
                return;
            }

            StringBuilder sb = new StringBuilder(currentString);
            for (int i = 0; i < sb.Length; i++)
            {
                if (char.IsLetter(sb[i]))
                {
                    sb[i] = Talker.underwaterChars[Random.Range(0, Talker.underwaterChars.Length)];
                }
            }
            currentString = sb.ToString();
        }
    }
}