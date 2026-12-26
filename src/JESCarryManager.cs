using HarmonyLib;
using UnityEngine;

namespace JustEnoughSurvivors
{
    public static class JESCarryManager
    {
        public static bool isCarrying => currentCarrying != null;
        public static JESSurvivorBehaviour currentCarrying;
        public static TraderScript currentCarryingTrader => currentCarrying != null ? currentCarrying.GetComponent<TraderScript>() : null;
        private static readonly AccessTools.FieldRef<TraderScript, Vector2> _desiredPosRef = AccessTools.FieldRefAccess<TraderScript, Vector2>("desiredPos");
        public static float ThrowHoldTime;
        private static KeyCode _throwKey = KeyBinds.GetBind("throw");
        public static void StartCarring(JESSurvivorBehaviour jes)
        {
            if (isCarrying) { return; }
            JESPlugin.Log.LogInfo($"[JES-CarryManager] Player is trying to carry {jes} with canCarried = {jes.CanBeCarried}");
            if (jes == null) { JESPlugin.Log.LogWarning("Unable to carry: jes is null"); return; }
            // Double check if the jes is valid for carrying
            if (!jes.CanBeCarried) { JESPlugin.Log.LogWarning($"Can't carry jes : {jes} as it can't be carried"); return; }

            PlayerCamera cam = PlayerCamera.main;
            if (cam == null) { JESPlugin.Log.LogWarning("Failed to get player's camera"); return; }
            // Check if player is valid for carrying
            Body body = cam.body;
            if (body == null) { JESPlugin.Log.LogWarning("Failed to get player's body"); return; }
            if (!body.alive || !body.conscious) { JESPlugin.Log.LogWarning("Unable to carry due to player's condition"); return; }

            currentCarrying = jes;
            if (jes.TryGetComponent<JESRagdoll>(out var ragdoll) && ragdoll.IsRagdolled)
            {
                ragdoll.CancelForCarry();
            }
            if (cam.tradeMenu != null && cam.tradeMenu.activeSelf)
            {
                cam.ToggleTradeMenu();
            }

            cam.currentTrader = null;
            foreach (Collider2D c in jes.GetComponents<Collider2D>())
            {
                c.enabled = false;
            }
            foreach (Rigidbody2D rb in jes.GetComponents<Rigidbody2D>())
            {
                rb.simulated = false;
            }
            TraderScript trader = currentCarrying.GetComponent<TraderScript>();
            LookTarget lookTarget = trader.head.GetComponent<LookTarget>();
            if (trader == null || lookTarget == null)
            {
                JESPlugin.Log.LogWarning("Failed to get target's trader script or looktarget");
                return;
            }
            lookTarget.enabled = false;

        }

        public static void StopCarring(bool isWorldClear = false, bool isThrow = false, Vector2? throwVel = null)
        {
            if (!isCarrying || currentCarrying == null)
            {
                JESPlugin.Log.LogWarning("Can't execute StopCarring function, as no npc is carrying right now");
                return;
            }
            JESSurvivorBehaviour jes = currentCarrying;

            currentCarrying = null;
            ThrowHoldTime = 0f;
            if (isWorldClear)
            {
                return;
            }

            foreach (Collider2D c in jes.GetComponents<Collider2D>())
            {
                c.enabled = true;
            }
            foreach (Rigidbody2D rb in jes.GetComponents<Rigidbody2D>())
            {
                rb.simulated = true;
                rb.bodyType = RigidbodyType2D.Static;
            }

            TraderScript trader = jes.GetComponent<TraderScript>();
            LookTarget lookTarget = trader.head.GetComponent<LookTarget>();
            if (trader == null || lookTarget == null)
            {
                JESPlugin.Log.LogWarning("Failed to get target's trader script or looktarget");
                return;
            }
            lookTarget.enabled = true;
            Body body = PlayerCamera.main.body;
            Vector3 origin = body.transform.position;
            if (!isThrow)
            {
                // RaycastHit2D ray = Physics2D.Raycast(origin, Vector2.down, 4f, LayerMask.GetMask("Ground"));
                // Vector2 landing = ray.point;
                // if (ray.collider == null)
                // {
                //     JESPlugin.Log.LogWarning("Raycast hit nothing");
                //     landing = (Vector2) origin;
                // }
                // JESPlugin.Log.LogInfo($"Raycast result = {landing} | distance = {ray.distance}");
                // jes.transform.position = new Vector3(landing.x, landing.y, jes.transform.position.z);
                // _desiredPosRef(trader) = landing;
                JESRagdoll ragdoll = jes.GetComponent<JESRagdoll>() ?? jes.gameObject.AddComponent<JESRagdoll>();
                ragdoll.Launch(origin, Vector2.zero, spin: false, thrownByPlayer: false);
                return;
            }
            if (isThrow)
            {
                if (!throwVel.HasValue)
                {
                    JESPlugin.Log.LogWarning("[JES-CarryManager] Failed to throw the npc, as no throw vel is given");
                    return;
                }
                PlayerCamera.main.body.rb.velocity += (PlayerCamera.main.body.rb.velocity - throwVel.Value) * 0.1f;
                JESRagdoll ragdoll = jes.GetComponent<JESRagdoll>() ?? jes.gameObject.AddComponent<JESRagdoll>();
                ragdoll.Launch(origin, throwVel.Value, spin: true, thrownByPlayer: true);
                return;
            }



        }

        public static void Update(PlayerCamera cam)
        {
            if (!isCarrying || currentCarrying == null)
            {
                return;
            }
            Body body = cam.body;
            if (currentCarrying.State == EncounterState.Dead || !body.conscious)
            {
                StopCarring();
                return;
            }
            Vector2 contact = body.limbs[1].transform.position;
            float facing_dir = body.isRight ? 1f : -1f;
            currentCarrying.transform.position = contact + new Vector2(-facing_dir, -0.95f);
        }
        public static float calculateCarryingTraderWeight(TraderScript trader)
        {
            if (trader == null)
            {
                return 0f;
            }

            // For expie
            if (trader.character == 0)
            {
                // What should expie weighted?
                return JESConfig.InjuredExpieWeight.Value;
            }

            if (trader.character == 1)
            {
                // What should milky be weighted?
                return JESConfig.InjuredMilkyWeight.Value;
            }

            if (trader.character == 2)
            {
                // What should dune be weighted?
                return JESConfig.InjuredDuneWeight.Value;
            }


            // In case there is a custom character
            JESPlugin.Log.LogWarning($"Unknown character type: {trader.character}");
            return JESConfig.InjuredCustomNPCWeight.Value;
        }

        public static void HandleThrowInput(PlayerCamera cam)
        {
            if (!isCarrying)
            {
                ThrowHoldTime = 0f;
                return;
            }
            if (PauseHandler.paused || cam.craftingPanel.activeSelf || cam.tradeMenu.activeSelf || MinigameBase.main?.currentMinigame != null)
            {
                ThrowHoldTime = 0f;
                cam.timeHeldThrow = 0f;
                return;
            }
            if (JESCompat.GetKeyUp(_throwKey) && Time.timeScale <= 5f)
            {
                if (ThrowHoldTime >= 0.15f)
                {
                    // Throw
                    float force = Mathf.Clamp01(ThrowHoldTime * 2f);
                    JESPlugin.Log.LogInfo($"[JES-CarryManager] Long press throwing with force = {force}");
                    ThrowHoldTime = 0f;
                    cam.timeHeldThrow = 0f;
                    Vector2 vel = calThrowVel(force);
                    StopCarring(isWorldClear: false, isThrow: true, throwVel: vel);
                }
                else
                {
                    // Drop
                    ThrowHoldTime = 0f;
                    cam.timeHeldThrow = 0f;
                    JESPlugin.Log.LogInfo("[JES-CarryManager] Dropping npc");
                    StopCarring();
                }
            }
            else if (JESCompat.GetKey(_throwKey))
            {
                ThrowHoldTime += Time.deltaTime * 0.8f;
                cam.timeHeldThrow = ThrowHoldTime;
            }
            else
            {
                ThrowHoldTime = 0f;
                cam.timeHeldThrow = 0f;
            }

        }
        public static Vector2 calThrowVel(float force)
        {
            Body body = PlayerCamera.main.body;
            float w = calculateCarryingTraderWeight(currentCarryingTrader);
            Vector2 vel = (body.targetLookPos - currentCarryingTrader.transform.position).normalized
            * body.actualJumpSpeed * 2.5f * Mathf.Clamp(1f + body.skills.STRFrom10 * 0.1f, 0.33f, 6f)
            * (force / Mathf.Clamp(Mathf.Lerp(w, 1f, 0.6f), 0.8f, 6f)) + (Vector3)body.rb.velocity;

            return vel;
        }
    }
}