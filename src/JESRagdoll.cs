using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace JustEnoughSurvivors
{
    public class JESRagdoll : MonoBehaviour
    {
        private struct LimbData
        {
            public Transform transform;
            public Transform origParent;
            public Vector3 origLocalPos;
            public Quaternion origLocalRot;
            public Vector3 origLocalScale;
            public int origLayer;

            public Rigidbody2D rb;
            public BoxCollider2D col;
            public HingeJoint2D joint;
            public JESRagdollLimbSensor sensor;
            public LiquidAffect liquidAffect;
        }

        public static readonly HashSet<JESRagdoll> TrackedRagdolls = new HashSet<JESRagdoll>();

        private static readonly AccessTools.FieldRef<TraderScript, Vector2> DesiredPosRef =
            AccessTools.FieldRefAccess<TraderScript, Vector2>("desiredPos");

        private static readonly AccessTools.FieldRef<BearTrap, bool> BearTrapActivatedRef =
            AccessTools.FieldRefAccess<BearTrap, bool>("activated");

        public bool IsRagdolled { get; private set; }
        public bool IsDeadSettled { get; private set; }
        public bool IsInWater { get; private set; }
        public bool IsHeadInWater { get; private set; }
        public JESSurvivorBehaviour Owner => _jes;
        public float ThrownUntil { get; private set; }
        public Vector2 CurrentCenterPosition =>
            (IsRagdolled && _limbs != null && _limbs.Length > 0 && _limbs[0].rb != null)
                ? _limbs[0].rb.position
                : (Vector2)transform.position + Vector2.up;

        private TraderScript _trader;
        private JESSurvivorBehaviour _jes;
        private GameObject _ragdollRig;
        private LimbData[] _limbs;
        private float _launchTime;
        private float _settleTimer;
        private float _lastCollisionTime = -999f;
        private bool _launchedByThrow;
        private Rigidbody2D _frozenTrapLimb;
        private float _frozenTrapUntil;

        private void Awake()
        {
            _trader = GetComponent<TraderScript>();
            _jes = GetComponent<JESSurvivorBehaviour>();
            TrackedRagdolls.Add(this);
        }

        private void CacheLimbs()
        {
            if (_limbs != null || _trader == null)
            {
                return;
            }

            Transform[] ordered =
            {
                _trader.torso,
                _trader.head,
                _trader.lArm,
                _trader.rArm,
                _trader.lThigh,
                _trader.rThigh,
                _trader.lFoot,
                _trader.rFoot
            };

            _limbs = new LimbData[ordered.Length];
            for (int i = 0; i < ordered.Length; i++)
            {
                Transform t = ordered[i];
                if (t == null) continue;

                _limbs[i] = new LimbData
                {
                    transform = t,
                    origParent = t.parent,
                    origLocalPos = t.localPosition,
                    origLocalRot = t.localRotation,
                    origLocalScale = t.localScale,
                    origLayer = t.gameObject.layer
                };
            }
        }

        public void Launch(Vector2 origin, Vector2 launchVel, bool spin = true, bool thrownByPlayer = true)
        {
            if (_trader == null)
            {
                JESPlugin.Log.LogWarning("JESRagdoll: missing TraderScript");
                return;
            }

            CacheLimbs();

            foreach (Collider2D c in GetComponents<Collider2D>())
            {
                c.enabled = false;
            }
            foreach (Rigidbody2D rb in GetComponents<Rigidbody2D>())
            {
                rb.simulated = false;
            }
            if (_trader.head != null && _trader.head.TryGetComponent<LookTarget>(out var lookTarget))
            {
                lookTarget.enabled = false;
            }

            transform.position = new Vector3(origin.x, origin.y - 3.44f * _trader.heightMult, transform.position.z);

            Vector2 headOffset = _trader.shiftface ? Vector2.right * 0.125f : Vector2.zero;
            SetLocalPose(_trader.head, new Vector2(0f, 4.9f) + headOffset, 0f);
            SetLocalPose(_trader.torso, new Vector2(0f, 3.44f), 0f);
            SetLocalPose(_trader.lThigh, new Vector2(-0.4f, 2.11f), 0f);
            SetLocalPose(_trader.rThigh, new Vector2(0.4f, 2.11f), 0f);
            SetLocalPose(_trader.lFoot, new Vector2(-0.34f, 0.74f), 0f);
            SetLocalPose(_trader.rFoot, new Vector2(0.34f, 0.74f), 0f);
            SetLocalPose(_trader.lArm, new Vector2(-0.3f, 0.422f), -10f);
            SetLocalPose(_trader.rArm, new Vector2(0.3f, 0.422f), 10f);

            if (_trader.lerptrans != null)
            {
                foreach (Transform lt in _trader.lerptrans)
                {
                    if (lt == null) continue;
                    lt.localPosition = new Vector3(
                        lt.localPosition.x,
                        Mathf.LerpUnclamped(lt.localPosition.y, 0f, 1f - _trader.heightMult),
                        lt.localPosition.z);
                }
            }

            if (_ragdollRig != null)
            {
                Destroy(_ragdollRig);
            }
            _ragdollRig = new GameObject($"JES_RagdollRig_{gameObject.GetInstanceID()}");

            int limbLayer = LayerMask.NameToLayer("Limb");

            for (int i = 0; i < _limbs.Length; i++)
            {
                Transform t = _limbs[i].transform;
                if (t == null) continue;

                t.SetParent(_ragdollRig.transform, worldPositionStays: true);
                if (limbLayer >= 0)
                {
                    t.gameObject.layer = limbLayer;
                }

                Rigidbody2D rb = t.GetComponent<Rigidbody2D>() ?? t.gameObject.AddComponent<Rigidbody2D>();
                rb.bodyType = RigidbodyType2D.Dynamic;
                rb.mass = (i == 0) ? 3.0f : (i == 1 ? 1.1f : 0.7f);
                rb.drag = 0.1f;
                rb.angularDrag = 1.5f;
                rb.gravityScale = 1f;
                rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
                rb.velocity = launchVel;

                if (i == 0 && spin)
                {
                    rb.angularVelocity = Random.Range(-200f, 200f);
                }

                BoxCollider2D col = t.GetComponent<BoxCollider2D>() ?? t.gameObject.AddComponent<BoxCollider2D>();
                SizeColliderFromSprite(t, col);
                col.enabled = true;

                JESRagdollLimbSensor sensor = t.GetComponent<JESRagdollLimbSensor>() ?? t.gameObject.AddComponent<JESRagdollLimbSensor>();
                sensor.Owner = this;

                LiquidAffect liquidAffect = t.GetComponent<LiquidAffect>() ?? t.gameObject.AddComponent<LiquidAffect>();

                _limbs[i].rb = rb;
                _limbs[i].col = col;
                _limbs[i].sensor = sensor;
                _limbs[i].liquidAffect = liquidAffect;
            }
            
            Rigidbody2D torsoRb = _limbs[0].rb;
            AttachHinge(1, torsoRb, GetSpriteAnchor(_limbs[1].transform, top: false, new Vector2(0f, -0.25f)), -45f, 45f);
            AttachHinge(2, torsoRb, GetSpriteAnchor(_limbs[2].transform, top: true, new Vector2(0f, 0.2f)), -120f, 120f);
            AttachHinge(3, torsoRb, GetSpriteAnchor(_limbs[3].transform, top: true, new Vector2(0f, 0.2f)), -120f, 120f);
            AttachHinge(4, torsoRb, GetSpriteAnchor(_limbs[4].transform, top: true, new Vector2(0f, 0.25f)), -100f, 100f);
            AttachHinge(5, torsoRb, GetSpriteAnchor(_limbs[5].transform, top: true, new Vector2(0f, 0.25f)), -100f, 100f);
            AttachHinge(6, _limbs[4].rb, GetSpriteAnchor(_limbs[6].transform, top: true, new Vector2(0f, 0.22f)), -70f, 70f);
            AttachHinge(7, _limbs[5].rb, GetSpriteAnchor(_limbs[7].transform, top: true, new Vector2(0f, 0.22f)), -70f, 70f);

            for (int i = 0; i < _limbs.Length; i++)
            {
                if (_limbs[i].col == null) continue;
                for (int j = i + 1; j < _limbs.Length; j++)
                {
                    if (_limbs[j].col != null)
                    {
                        Physics2D.IgnoreCollision(_limbs[i].col, _limbs[j].col, true);
                    }
                }
            }

            Body playerBody = PlayerCamera.main != null ? PlayerCamera.main.body : null;
            if (playerBody != null)
            {
                Collider2D[] playerCols = playerBody.GetComponentsInChildren<Collider2D>(true);
                for (int i = 0; i < _limbs.Length; i++)
                {
                    if (_limbs[i].col == null) continue;
                    foreach (Collider2D pCol in playerCols)
                    {
                        if (pCol != null)
                        {
                            Physics2D.IgnoreCollision(_limbs[i].col, pCol, true);
                        }
                    }
                }
            }

            _launchTime = Time.time;
            _settleTimer = 0f;
            _lastCollisionTime = -999f;
            _frozenTrapLimb = null;
            _frozenTrapUntil = 0f;
            _launchedByThrow = thrownByPlayer;
            if (thrownByPlayer)
            {
                ThrownUntil = Time.time + 4.5f;
            }
            IsDeadSettled = false;
            IsInWater = false;
            IsHeadInWater = false;
            IsRagdolled = true;
            JESPlugin.Log.LogInfo($"[JES-Ragdoll] Launched 8-limb ragdoll with vel = {launchVel}");
        }

        private void Update()
        {
            if (!IsRagdolled || _limbs == null || _limbs.Length == 0)
            {
                return;
            }

            Rigidbody2D torsoRb = _limbs[0].rb;
            if (torsoRb == null)
            {
                RecoverToSeatedPose();
                return;
            }

            transform.position = new Vector3(torsoRb.position.x, torsoRb.position.y - 1.0f, transform.position.z);

            if (_trader != null)
            {
                _trader.talkTime -= Time.unscaledDeltaTime;
                if (_trader.headRender != null && _trader.headSprites != null && _trader.headSprites.Length >= 2)
                {
                    _trader.headRender.sprite = _trader.talkTime > 0f ? _trader.headSprites[1] : _trader.headSprites[0];
                }
            }

            if (_frozenTrapLimb != null && Time.time >= _frozenTrapUntil)
            {
                _frozenTrapLimb.constraints = RigidbodyConstraints2D.None;
                _frozenTrapLimb = null;
            }

            int headFluidType = 0;
            int torsoFluidType = 0;
            if (_trader != null && FluidManager.main != null && WorldGeneration.world != null)
            {
                if (_trader.head != null)
                {
                    headFluidType = FluidManager.main.WaterInfo(WorldGeneration.world.WorldToBlockPos(_trader.head.position)).type;
                }
                if (_trader.torso != null)
                {
                    torsoFluidType = FluidManager.main.WaterInfo(WorldGeneration.world.WorldToBlockPos(_trader.torso.position)).type;
                }
            }
            bool headInWater = headFluidType > 0;
            IsHeadInWater = headInWater;
            bool inWater = headInWater || torsoFluidType > 0;
            if (inWater != IsInWater)
            {
                IsInWater = inWater;
                foreach (Collider2D rootCol in GetComponents<Collider2D>())
                {
                    rootCol.enabled = inWater;
                    if (inWater)
                    {
                        for (int i = 0; i < _limbs.Length; i++)
                        {
                            if (_limbs[i].col != null)
                            {
                                Physics2D.IgnoreCollision(rootCol, _limbs[i].col, true);
                            }
                        }
                    }
                }
            }
            if (headInWater && _jes != null && _jes.State != EncounterState.Dead)
            {
                float drainMult = headFluidType == 6 ? 3.0f : 1.0f;
                _jes.ApplyDrowningDrain(JESConfig.CarryDrowningDrainPerSecond.Value * drainMult * Time.deltaTime);
            }

            bool settledEnough = !inWater &&
                                 Time.time - _launchTime >= 0.5f &&
                                 torsoRb.velocity.magnitude < 0.75f &&
                                 Mathf.Abs(torsoRb.angularVelocity) < 30f;

            _settleTimer = settledEnough ? _settleTimer + Time.deltaTime : 0f;

            if (_jes != null && _jes.State == EncounterState.Dead)
            {
                if (_settleTimer >= 1.2f || Time.time - _launchTime >= 4.0f)
                {
                    FreezeDeadRagdoll(torsoRb.position);
                }
            }
            else if (_settleTimer >= 0.65f)
            {
                RecoverToSeatedPose();
            }
        }

        public void OnLimbCollisionEnter2D(string limbName, Collision2D collision)
        {
            if (!IsRagdolled || collision == null || collision.collider == null)
            {
                return;
            }

            if (Time.time - _launchTime < 0.08f || Time.time - _lastCollisionTime < 0.3f)
            {
                return;
            }

            _lastCollisionTime = Time.time;
            string hitName = collision.collider.gameObject.name;
            string hitLayer = LayerMask.LayerToName(collision.collider.gameObject.layer);
            float speed = collision.relativeVelocity.magnitude;

            JESPlugin.Log.LogInfo($"[JES-Ragdoll] {limbName} hit '{hitName}' (layer={hitLayer}, speed={speed:F1})");

            float safeSpeed = JESConfig.CarrySafeImpactSpeed.Value;
            if (_jes != null && _jes.State != EncounterState.Dead && speed >= safeSpeed)
            {
                float damage = (speed - safeSpeed) * JESConfig.CarryImpactDamagePerSpeed.Value;
                Sound.Play(damage >= 45f ? "gore" : "BSSwing1", transform.position);
                _jes.ApplyImpactDamage(damage, speed, _launchedByThrow);
            }
        }

        public void OnLimbTriggerEnter2D(Collider2D other, Rigidbody2D limbRb)
        {
            if (!IsRagdolled || other == null || _jes == null || _jes.State == EncounterState.Dead)
            {
                return;
            }

            BearTrap bearTrap = other.GetComponentInParent<BearTrap>();
            if (bearTrap != null && !BearTrapActivatedRef(bearTrap))
            {
                BearTrapActivatedRef(bearTrap) = true;
                if (bearTrap.TryGetComponent<SpriteRenderer>(out var trapSr) && bearTrap.closeSprite != null)
                {
                    trapSr.sprite = bearTrap.closeSprite;
                }
                if (bearTrap.transform.childCount > 0)
                {
                    Destroy(bearTrap.transform.GetChild(0).gameObject);
                }
                Sound.Play("beartrap", bearTrap.transform.position, twoDimensional: false, pitchShift: false);
                Sound.Play("gore", limbRb != null ? (Vector3)limbRb.position : bearTrap.transform.position);
                PlayerCamera.main?.shaker?.Shake(35f);
                if (limbRb != null)
                {
                    limbRb.constraints = RigidbodyConstraints2D.FreezeAll;
                    _frozenTrapLimb = limbRb;
                    _frozenTrapUntil = Time.time + 0.35f;
                }
                _jes.KillByThrownTrap("BearTrap");
                return;
            }
        }

        public void ApplyExplosionBlast(Vector2 explosionPos, float blastVelocity)
        {
            float power = Mathf.Max(15f, blastVelocity * 0.5f);
            if (!IsRagdolled)
            {
                Vector2 center = (Vector2)transform.position + Vector2.up;
                Vector2 dir = (center - explosionPos).normalized;
                if (dir.sqrMagnitude < 0.01f)
                {
                    dir = Vector2.up;
                }
                Launch(center, (dir + Vector2.up * 0.35f).normalized * power, spin: true, thrownByPlayer: false);
                return;
            }

            if (_limbs == null)
            {
                return;
            }

            for (int i = 0; i < _limbs.Length; i++)
            {
                Rigidbody2D rb = _limbs[i].rb;
                if (rb == null) continue;
                Vector2 dir = rb.position - explosionPos;
                dir = dir.sqrMagnitude < 0.01f ? Vector2.up : dir.normalized;
                rb.velocity += (dir + Vector2.up * 0.35f).normalized * power;
                rb.angularVelocity += Random.Range(-300f, 300f);
            }
        }

        public void CancelForCarry()
        {
            if (_limbs != null)
            {
                for (int i = 0; i < _limbs.Length; i++)
                {
                    if (_limbs[i].joint != null) { Destroy(_limbs[i].joint); _limbs[i].joint = null; }
                    if (_limbs[i].sensor != null) { Destroy(_limbs[i].sensor); _limbs[i].sensor = null; }
                    if (_limbs[i].liquidAffect != null) { Destroy(_limbs[i].liquidAffect); _limbs[i].liquidAffect = null; }
                    if (_limbs[i].col != null) { Destroy(_limbs[i].col); _limbs[i].col = null; }
                    if (_limbs[i].rb != null) { Destroy(_limbs[i].rb); _limbs[i].rb = null; }

                    Transform t = _limbs[i].transform;
                    if (t != null)
                    {
                        if (_limbs[i].origParent != null)
                        {
                            t.SetParent(_limbs[i].origParent, worldPositionStays: true);
                        }
                        t.gameObject.layer = _limbs[i].origLayer;
                        t.localScale = _limbs[i].origLocalScale;
                        t.localPosition = _limbs[i].origLocalPos;
                        t.localRotation = _limbs[i].origLocalRot;
                    }
                }
            }

            if (_ragdollRig != null)
            {
                Destroy(_ragdollRig);
                _ragdollRig = null;
            }

            _frozenTrapLimb = null;
            IsRagdolled = false;
            IsInWater = false;
            IsHeadInWater = false;
        }

        public void RecoverToSeatedPose()
        {
            Rigidbody2D torsoRb = (_limbs != null && _limbs.Length > 0) ? _limbs[0].rb : null;
            Vector2 torsoPos = torsoRb != null ? torsoRb.position : (Vector2)transform.position + Vector2.up;

            RaycastHit2D hit = Physics2D.Raycast(torsoPos, Vector2.down, 4f, LayerMask.GetMask("Ground"));
            Vector2 settledPos = hit.collider != null ? hit.point : torsoPos - Vector2.up;

            if (_limbs != null)
            {
                for (int i = 0; i < _limbs.Length; i++)
                {
                    if (_limbs[i].joint != null) { Destroy(_limbs[i].joint); _limbs[i].joint = null; }
                    if (_limbs[i].sensor != null) { Destroy(_limbs[i].sensor); _limbs[i].sensor = null; }
                    if (_limbs[i].liquidAffect != null) { Destroy(_limbs[i].liquidAffect); _limbs[i].liquidAffect = null; }
                    if (_limbs[i].col != null) { Destroy(_limbs[i].col); _limbs[i].col = null; }
                    if (_limbs[i].rb != null) { Destroy(_limbs[i].rb); _limbs[i].rb = null; }

                    Transform t = _limbs[i].transform;
                    if (t != null)
                    {
                        if (_limbs[i].origParent != null)
                        {
                            t.SetParent(_limbs[i].origParent, worldPositionStays: true);
                        }
                        t.gameObject.layer = _limbs[i].origLayer;
                        t.localScale = _limbs[i].origLocalScale;
                        t.localPosition = _limbs[i].origLocalPos;
                        t.localRotation = _limbs[i].origLocalRot;
                    }
                }
            }

            if (_ragdollRig != null)
            {
                Destroy(_ragdollRig);
                _ragdollRig = null;
            }

            transform.position = new Vector3(settledPos.x, settledPos.y, transform.position.z);
            if (_trader != null)
            {
                DesiredPosRef(_trader) = settledPos;
                _trader.MoveRange = new RangeF(settledPos.x - 4f, settledPos.x + 4f);
                if (_trader.head != null && _trader.head.TryGetComponent<LookTarget>(out var lookTarget))
                {
                    lookTarget.enabled = true;
                }
            }

            foreach (Collider2D c in GetComponents<Collider2D>())
            {
                c.enabled = true;
            }
            foreach (Rigidbody2D rb in GetComponents<Rigidbody2D>())
            {
                rb.simulated = true;
                rb.bodyType = RigidbodyType2D.Static;
            }

            IsRagdolled = false;
            IsInWater = false;
            IsHeadInWater = false;
            JESPlugin.Log.LogInfo($"[JES-Ragdoll] Recovered to seated pose at {settledPos}");
        }

        private void FreezeDeadRagdoll(Vector2 torsoPos)
        {
            if (_limbs != null)
            {
                for (int i = 0; i < _limbs.Length; i++)
                {
                    if (_limbs[i].joint != null) { Destroy(_limbs[i].joint); _limbs[i].joint = null; }
                    if (_limbs[i].sensor != null) { Destroy(_limbs[i].sensor); _limbs[i].sensor = null; }
                    if (_limbs[i].liquidAffect != null) { Destroy(_limbs[i].liquidAffect); _limbs[i].liquidAffect = null; }
                    if (_limbs[i].col != null) { _limbs[i].col.enabled = false; }
                    if (_limbs[i].rb != null)
                    {
                        _limbs[i].rb.velocity = Vector2.zero;
                        _limbs[i].rb.angularVelocity = 0f;
                        _limbs[i].rb.bodyType = RigidbodyType2D.Static;
                    }
                }
            }

            transform.position = new Vector3(torsoPos.x, torsoPos.y - 1.0f, transform.position.z);
            foreach (Collider2D c in GetComponents<Collider2D>())
            {
                c.enabled = true;
            }

            IsRagdolled = false;
            IsInWater = false;
            IsHeadInWater = false;
            IsDeadSettled = true;
            JESPlugin.Log.LogInfo($"[JES-Ragdoll] Froze dead ragdoll at {torsoPos}");
        }

        private void AttachHinge(int limbIndex, Rigidbody2D targetRb, Vector2 localAnchor, float minAngle, float maxAngle)
        {
            Transform t = _limbs[limbIndex].transform;
            if (t == null || targetRb == null)
            {
                return;
            }

            HingeJoint2D joint = t.GetComponent<HingeJoint2D>() ?? t.gameObject.AddComponent<HingeJoint2D>();
            joint.connectedBody = targetRb;
            joint.autoConfigureConnectedAnchor = false;
            joint.anchor = localAnchor;
            joint.connectedAnchor = targetRb.transform.InverseTransformPoint(t.TransformPoint(localAnchor));
            joint.useLimits = true;
            joint.limits = new JointAngleLimits2D { min = minAngle, max = maxAngle };
            joint.enableCollision = false;

            _limbs[limbIndex].joint = joint;
        }

        private static Vector2 GetSpriteAnchor(Transform t, bool top, Vector2 fallback)
        {
            if (t != null && t.TryGetComponent<SpriteRenderer>(out var sr) && sr.sprite != null)
            {
                Bounds b = sr.sprite.bounds;
                return new Vector2(b.center.x, top ? b.max.y : b.min.y);
            }
            return fallback;
        }

        private static void SizeColliderFromSprite(Transform t, BoxCollider2D col)
        {
            if (t.TryGetComponent<SpriteRenderer>(out var sr) && sr.sprite != null)
            {
                Bounds b = sr.sprite.bounds;
                col.offset = b.center;
                col.size = new Vector2(
                    Mathf.Clamp(b.size.x * 0.85f, 0.22f, 2.2f),
                    Mathf.Clamp(b.size.y * 0.85f, 0.22f, 2.5f));
            }
            else
            {
                col.offset = Vector2.zero;
                col.size = new Vector2(0.4f, 0.6f);
            }
        }

        private static void SetLocalPose(Transform t, Vector2 localPos, float zDeg)
        {
            if (t == null) return;
            t.localPosition = new Vector3(localPos.x, localPos.y, t.localPosition.z);
            t.localEulerAngles = new Vector3(0f, 0f, zDeg);
        }

        private void OnDestroy()
        {
            TrackedRagdolls.Remove(this);
            if (_ragdollRig != null)
            {
                Destroy(_ragdollRig);
                _ragdollRig = null;
            }
        }
    }

    public class JESRagdollLimbSensor : MonoBehaviour
    {
        public JESRagdoll Owner;
        private Rigidbody2D _rb;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            Owner?.OnLimbCollisionEnter2D(gameObject.name, collision);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            Owner?.OnLimbTriggerEnter2D(other, _rb);
        }
    }
}
