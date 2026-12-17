using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace JustEnoughSurvivors
{
    public enum SurvivorType
    {
        Injured,
        Depressed,
        Camper
    }

    public enum EncounterState
    {
        Dormant,
        Active,
        Rescued,
        Dead,
        Null
    }

    public enum DeathCause
    {
        MurderedBeforeRescue,
        BetrayalKill,
        BledOut,
        Abandoned,
        Suicide
    }

    public class JESSurvivorBehaviour : MonoBehaviour
    {
        public const float VanillaDeadHealthThreshold = 200f;
        public const float DuneNearDeathHPFraction = 0.20f;
        public const int InjuredMurderHitThreshold = 3;

        private static readonly AccessTools.FieldRef<TraderScript, bool> DidDeathMoodDebuffRef =
            AccessTools.FieldRefAccess<TraderScript, bool>("didDeathMoodDebuff");

        private static readonly AccessTools.FieldRef<TraderScript, Material> MatRef =
            AccessTools.FieldRefAccess<TraderScript, Material>("mat");

        private static readonly AccessTools.FieldRef<TraderScript, float> StandAmountRef =
            AccessTools.FieldRefAccess<TraderScript, float>("standAmount");

        private static readonly AccessTools.FieldRef<TraderScript, float> SitTimeRef =
            AccessTools.FieldRefAccess<TraderScript, float>("sitTime");

        private static readonly AccessTools.FieldRef<TraderScript, int> HostileLineTimeRef =
            AccessTools.FieldRefAccess<TraderScript, int>("hostileLineTime");

        private static readonly AccessTools.FieldRef<TraderScript, float[]> BonusArmRotRef =
            AccessTools.FieldRefAccess<TraderScript, float[]>("bonusArmRot");

        private static readonly AccessTools.FieldRef<Talker, string> TalkerCurrentStringRef =
            AccessTools.FieldRefAccess<Talker, string>("currentString");

        public SurvivorType Type { get; private set; }
        public EncounterState State { get; private set; } = EncounterState.Dormant;
        public bool EverRescued { get; private set; }
        public bool HasRequestedMeds { get; private set; }
        public bool WasAttackedDuringCrisis { get; private set; }
        public int CrisisHitCount { get; private set; }

        public float NpcMood { get; private set; }
        public float GraceTimer { get; private set; }
        public float AbandonmentTimer { get; private set; }
        public float TalkCooldown { get; private set; }
        public float HugCooldown { get; private set; }

        public bool PendingReturnCorpseReaction { get; private set; }
        public bool DiedFromAbandonment { get; private set; }
        public bool DiedFromIndirectSuicide { get; private set; }
        public bool DiedFromMurderBeforeRescue { get; private set; }
        public bool IsDuneProvoked { get; private set; }
        public bool IsCommittingSuicide { get; private set; }

        private TraderScript _trader;
        private BuildingEntity _build;
        private bool _initialized;
        private bool _postStartApplied;
        private bool _isInternalHealthChange;
        private float _lastTrackedHealth;
        private int _lastAttackFrame = -1;
        private Coroutine _hurtMedsCoroutine;
        private Coroutine _suicideCoroutine;
        private bool _spokeSuicideLineInSequence;
        private bool _inventoryTrimmed;
        private int _talkAttempts;
        private float _activeElapsed;
        private float _ambientTalkTimer;
        private int _totalItemsGivenCount;
        private string _lastPleaLine;
        private bool _duneCollapsedNearDeath;

        public float EffectiveHP => _build != null ? Mathf.Max(0f, JESCompat.GetHealth(_build) - VanillaDeadHealthThreshold) : 0f;
        public bool IsDune => _trader != null && _trader.character == 2;
        public float DuneNearDeathHPThreshold => JESConfig.InjuredRescueHP.Value * DuneNearDeathHPFraction;
        public bool IsDuneNearDeath => IsDune && EffectiveHP <= DuneNearDeathHPThreshold;
        public bool IsDuneFightingBack => IsDune && IsDuneProvoked && State != EncounterState.Dead && !IsDuneNearDeath;

        public bool IsPreRescueCrisis =>
            (Type == SurvivorType.Injured || Type == SurvivorType.Depressed) &&
            (State == EncounterState.Dormant || State == EncounterState.Active);

        public bool CanBeCarried =>
            _initialized &&
            Type == SurvivorType.Injured &&
            IsPreRescueCrisis &&
            !IsDuneProvoked &&
            State != EncounterState.Dead;

        public bool IsFightBackDisabled =>
            (Type == SurvivorType.Injured || Type == SurvivorType.Depressed) && !IsDuneFightingBack;

        public bool IsLivingCamper =>
            Type == SurvivorType.Camper && State != EncounterState.Dead && _build != null && JESCompat.GetHealth(_build) > VanillaDeadHealthThreshold;

        private Body PlayerBody => PlayerCamera.main != null ? PlayerCamera.main.body : null;
        private int NpcCharIndex => _trader != null ? _trader.character : 0;
        private static int GetPlayerCharIndex(Body body) => body != null ? body.charType : 0;


        public static readonly HashSet<JESSurvivorBehaviour> ListofJES = new();
        private void Awake()
        {
            _trader = GetComponent<TraderScript>();
            _build = GetComponent<BuildingEntity>();
        }

        public void Initialize(SurvivorType type)
        {
            _trader = _trader ?? GetComponent<TraderScript>();
            _build = _build ?? GetComponent<BuildingEntity>();

            if (type == SurvivorType.Depressed && _trader != null && _trader.character == 2)
            {
                JESPlugin.Log?.LogWarning("[JES] Dune (char 2) cannot spawn as Depressed; converting to Injured.");
                type = SurvivorType.Injured;
            }

            Type = type;
            _initialized = true;
            _postStartApplied = false;

            if (_trader != null)
            {
                float x = transform.position.x;
                _trader.MoveRange = new RangeF(x - 4f, x + 4f);
            }

            if (type == SurvivorType.Injured)
            {
                State = EncounterState.Dormant;
                GraceTimer = JESConfig.InjuredDecayGraceSeconds.Value;
                AbandonmentTimer = 0f;
                if (_build != null)
                {
                    _build.cantHit = false;
                    _build.skipDescriptionSet = true;
                    SetInternalHealth(VanillaDeadHealthThreshold + JESConfig.InjuredInitialHP.Value);
                    ListofJES.Add(this);
                }
            }
            else if (type == SurvivorType.Depressed)
            {
                State = EncounterState.Dormant;
                float minMood = Mathf.Min(JESConfig.DepressedStartingMoodMin.Value, JESConfig.DepressedStartingMoodMax.Value);
                float maxMood = Mathf.Max(JESConfig.DepressedStartingMoodMin.Value, JESConfig.DepressedStartingMoodMax.Value);
                NpcMood = UnityEngine.Random.Range(minMood, maxMood);
                GraceTimer = JESConfig.DepressedDecayGraceSeconds.Value;
                _ambientTalkTimer = UnityEngine.Random.Range(8f, 16f);

                if (_build != null)
                {
                    _build.cantHit = false;
                    _build.skipDescriptionSet = true;
                    SetInternalHealth(VanillaDeadHealthThreshold + 600f);
                    ListofJES.Add(this);
                }
            }
            else
            {
                State = EncounterState.Dormant;
                if (_trader != null)
                {
                    float x = transform.position.x;
                    _trader.MoveRange = new RangeF(x - 4f, x + 4f);
                }
                if (_build != null)
                {
                    ListofJES.Add(this);
                }
            }
        }

        private void Start()
        {
            if (_initialized)
            {
                ApplyPostStartSetup();
            }
        }

        public void ApplyPostStartSetup()
        {
            if (!_initialized || _postStartApplied)
            {
                return;
            }

            _postStartApplied = true;
            _trader = _trader ?? GetComponent<TraderScript>();
            _build = _build ?? GetComponent<BuildingEntity>();

            if (Type == SurvivorType.Injured)
            {
                if (_build != null)
                {
                    _build.cantHit = false;
                    _build.skipDescriptionSet = true;
                    SetInternalHealth(VanillaDeadHealthThreshold + JESConfig.InjuredInitialHP.Value);
                    ApplyCrisisTooltip();
                }

                if (_trader != null)
                {
                    _trader.standTarget = 0f;
                    _trader.hostility = 0f;
                    _trader.reputation = 60f;
                    StandAmountRef(_trader) = 0f;
                    ApplyBloodyVisuals();
                }
            }
            else if (Type == SurvivorType.Depressed)
            {
                if (_build != null)
                {
                    _build.cantHit = false;
                    _build.skipDescriptionSet = true;
                    SetInternalHealth(VanillaDeadHealthThreshold + 600f);
                    ApplyCrisisTooltip();
                }

                if (_trader != null)
                {
                    _trader.standTarget = 0f;
                    _trader.hostility = 0f;
                    _trader.reputation = 60f;
                    StandAmountRef(_trader) = 0f;
                }
            }
            else
            {
                if (_trader != null)
                {
                    float x = transform.position.x;
                    _trader.MoveRange = new RangeF(x - 4f, x + 4f);
                }
            }

            TrimInventoryForJes();
        }

        public void ApplyCrisisTooltip()
        {
            if (_build == null || !IsPreRescueCrisis)
            {
                return;
            }

            _build.skipDescriptionSet = true;
            if (Type == SurvivorType.Injured)
            {
                _build.fullName = JESLocalization.GetUI("injured_title");
                _build.description = JESLocalization.GetUI("injured_desc");
            }
            else if (Type == SurvivorType.Depressed)
            {
                _build.fullName = JESLocalization.GetUI("depressed_title");
                _build.description = JESLocalization.GetUI("depressed_desc");
            }
        }

        public void ApplyBloodyVisuals()
        {
            if (_trader == null || Type != SurvivorType.Injured || !IsPreRescueCrisis)
            {
                return;
            }

            Material mat = MatRef(_trader);
            if (mat != null)
            {
                float ratio = Mathf.Clamp01(EffectiveHP / Mathf.Max(1f, JESConfig.InjuredRescueHP.Value));
                mat.SetFloat("_SkinDamage", Mathf.Lerp(95f, 15f, ratio));
            }
        }

        private void Update()
        {
            if (!_initialized)
            {
                return;
            }

            if (WorldGeneration.world == null || WorldGeneration.world.generatingWorld)
            {
                return;
            }

            Body body = PlayerBody;
            if (body == null)
            {
                return;
            }

            if (!_postStartApplied)
            {
                ApplyPostStartSetup();
            }

            float dist = Vector2.Distance(transform.position, body.transform.position);
            float encounterRadius = JESConfig.EncounterRadiusTiles.Value;

            if (Type == SurvivorType.Camper)
            {
                if (State == EncounterState.Dormant && dist <= encounterRadius)
                {
                    State = EncounterState.Active;
                }
                if (_build != null && JESCompat.GetHealth(_build) < VanillaDeadHealthThreshold)
                {
                    State = EncounterState.Dead;
                }
                return;
            }

            if (State == EncounterState.Dead)
            {
                if (PendingReturnCorpseReaction && dist < 7f)
                {
                    PendingReturnCorpseReaction = false;
                    ApplyCorpseSightMoodAndTalk(body, DiedFromAbandonment);
                }
                return;
            }

            if (_build != null)
            {
                OnExternalHealthChanged(JESCompat.GetHealth(_build));
            }

            if (IsFightBackDisabled && _trader != null)
            {
                _trader.hostility = 0f;
            }

            if (State == EncounterState.Dormant)
            {
                if (_trader != null)
                {
                    _trader.standTarget = 0f;
                    SitTimeRef(_trader) = Time.time;
                }

                bool consoleOpen = ConsoleScript.instance != null && ConsoleScript.instance.active;
                if (!consoleOpen && dist <= encounterRadius)
                {
                    ActivateEncounter();
                }
                return;
            }

            if (State == EncounterState.Active)
            {
                if (Type == SurvivorType.Injured)
                {
                    UpdateActiveInjured(dist, encounterRadius);
                }
                else if (Type == SurvivorType.Depressed)
                {
                    UpdateActiveDepressed(dist, encounterRadius);
                }
                return;
            }

            if (State == EncounterState.Rescued)
            {
                if (_build != null)
                {
                    _build.cantHit = false;
                    if (JESCompat.GetHealth(_build) < VanillaDeadHealthThreshold)
                    {
                        HandleDeath(DeathCause.BetrayalKill);
                        return;
                    }
                }

                if (IsDune && IsDuneProvoked && IsDuneNearDeath)
                {
                    CollapseNearDeathDune();
                }
            }
        }

        private void OnDestroy()
        {
            ListofJES.Remove(this);

            if (!_initialized || State == EncounterState.Dead || Type == SurvivorType.Camper ||
                _build == null || !gameObject.scene.isLoaded)
            {
                return;
            }

            if (WorldGeneration.world != null && WorldGeneration.world.generatingWorld)
            {
                return;
            }

            if (JESCompat.GetHealth(_build) < 0.5f)
            {
                OnVanillaDeathThresholdReached();
            }
        }

        private void ActivateEncounter()
        {
            State = EncounterState.Active;
            _activeElapsed = 0f;
            AbandonmentTimer = 0f;

            if (_trader != null)
            {
                _trader.startedConvo = true;
                SitTimeRef(_trader) = Time.time;
            }

            if (Type == SurvivorType.Injured)
            {
                GraceTimer = JESConfig.InjuredDecayGraceSeconds.Value;
                _ambientTalkTimer = UnityEngine.Random.Range(14f, 18f);
                if (_trader != null && _trader.talker != null)
                {
                    float RNGVanillaOrCustomizedLines = UnityEngine.Random.value;
                    //JESPlugin.Log.LogInfo($"Rolled {RNGVanillaOrCustomizedLines} for char {_trader.character}");
                    string line =  RNGVanillaOrCustomizedLines < 0.5f
                        ? JESLocalization.PickVanillaCharacterLine("lastmoments", _trader.character)
                        : JESLocalization.GetDialogue("Injured_Call_Help", NpcCharIndex);
                    _trader.talker.Talk(line, null, true);
                    JESPlugin.Log?.LogInfo($"[JES] Injured survivor activated (HP={EffectiveHP:F0}): \"{line}\"");
                }
            }
            else if (Type == SurvivorType.Depressed)
            {
                GraceTimer = JESConfig.DepressedDecayGraceSeconds.Value;
                if (_trader != null && _trader.talker != null)
                {
                    string key = NpcMood <= -75f ? "miserable" : "depressed";
                    string line = JESLocalization.PickVanillaCharacterLine(key, _trader.character);
                    _trader.talker.Talk(line, null, true);
                    JESPlugin.Log?.LogInfo($"[JES] Depressed survivor activated (Mood={NpcMood:F1}): \"{line}\"");
                }
            }
        }

        private void UpdateActiveInjured(float dist, float encounterRadius)
        {
            bool duneCombatActive = IsDuneFightingBack;
            if (IsDune && IsDuneProvoked && IsDuneNearDeath)
            {
                CollapseNearDeathDune();
            }
            else if (_trader != null && !duneCombatActive)
            {
                _trader.standTarget = 0.05f;
                SitTimeRef(_trader) = Time.time;
            }

            _activeElapsed += Time.deltaTime;

            if (dist <= encounterRadius)
            {
                AbandonmentTimer = 0f;
                if (!(IsDune && IsDuneProvoked))
                {
                    if (!HasRequestedMeds && _activeElapsed >= 4.0f &&
                        _trader != null && _trader.talker != null && _trader.talker.FinishedTalking())
                    {
                        HasRequestedMeds = true;
                        _ambientTalkTimer = UnityEngine.Random.Range(14f, 20f);
                        string line = IsDune
                            ? JESLocalization.PickVanillaCharacterLine("cantBreathe", _trader.character)
                            : JESLocalization.GetDialogue("Injured_Request_Meds", NpcCharIndex);
                        _trader.talker.Talk(line);
                        JESPlugin.Log?.LogInfo($"[JES] Injured survivor requested meds: \"{line}\"");
                    }
                    else if (HasRequestedMeds)
                    {
                        _ambientTalkTimer -= Time.deltaTime;
                        if (_ambientTalkTimer <= 0f && _hurtMedsCoroutine == null &&
                            _trader != null && _trader.talker != null && _trader.talker.FinishedTalking())
                        {
                            float criticalThreshold = JESConfig.InjuredRescueHP.Value * 0.25f;
                            bool isCritical = EffectiveHP <= criticalThreshold;
                            string line = PickInjuredPleaLine(isCritical);
                            _lastPleaLine = line;
                            _trader.talker.Talk(line);
                            JESPlugin.Log?.LogInfo($"[JES] Injured survivor desperate plea (HP={EffectiveHP:F0}, critical={isCritical}): \"{line}\"");
                            _ambientTalkTimer = isCritical ? UnityEngine.Random.Range(9f, 13f) : UnityEngine.Random.Range(14f, 20f);
                        }
                    }
                }
            }
            else
            {
                if (_totalItemsGivenCount == 0)
                {
                    AbandonmentTimer += Time.deltaTime;
                    if (AbandonmentTimer >= JESConfig.InjuredAbandonmentSeconds.Value)
                    {
                        HandleDeath(WasAttackedDuringCrisis ? DeathCause.MurderedBeforeRescue : DeathCause.Abandoned);
                        return;
                    }
                }
            }

            if (GraceTimer > 0f)
            {
                GraceTimer -= Time.deltaTime;
            }
            else if (_build != null)
            {
                SetInternalHealth(JESCompat.GetHealth(_build) - JESConfig.InjuredDecayPerSecond.Value * Time.deltaTime);
                ApplyBloodyVisuals();
            }

            if (_build != null && JESCompat.GetHealth(_build) <= VanillaDeadHealthThreshold)
            {
                HandleDeath(WasAttackedDuringCrisis ? DeathCause.MurderedBeforeRescue : DeathCause.BledOut);
            }
        }

        private void UpdateActiveDepressed(float dist, float encounterRadius)
        {
            if (IsCommittingSuicide)
            {
                return;
            }

            if (_trader != null)
            {
                _trader.standTarget = 0f;
                SitTimeRef(_trader) = Time.time;
            }

            if (TalkCooldown > 0f) TalkCooldown = Mathf.Max(0f, TalkCooldown - Time.deltaTime);
            if (HugCooldown > 0f) HugCooldown = Mathf.Max(0f, HugCooldown - Time.deltaTime);

            if (dist <= encounterRadius)
            {
                _ambientTalkTimer -= Time.deltaTime;
                if (_ambientTalkTimer <= 0f)
                {
                    _ambientTalkTimer = UnityEngine.Random.Range(18f, 26f);
                    if (_trader != null && _trader.talker != null && _trader.talker.FinishedTalking())
                    {
                        string key = NpcMood <= -75f ? "miserable" : "depressed";
                        _trader.talker.Talk(JESLocalization.PickVanillaCharacterLine(key, _trader.character));
                    }
                }
            }

            if (GraceTimer > 0f)
            {
                GraceTimer -= Time.deltaTime;
            }
            else
            {
                NpcMood -= JESConfig.DepressedMoodDecayPerSecond.Value * Time.deltaTime;
            }

            if (NpcMood <= -100f)
            {
                BeginSuicideSequence();
            }
        }

        private void SetInternalHealth(float value)
        {
            if (_build == null)
            {
                return;
            }

            _isInternalHealthChange = true;
            try
            {
                JESCompat.SetHealth(_build, value);
                _lastTrackedHealth = JESCompat.GetHealth(_build);
            }
            finally
            {
                _isInternalHealthChange = false;
            }
        }

        public void OnExternalHealthChanged(float currentHealth)
        {
            if (_isInternalHealthChange || !_initialized || State == EncounterState.Dead || Type == SurvivorType.Camper)
            {
                return;
            }

            if (currentHealth < _lastTrackedHealth - 0.01f)
            {
                _lastTrackedHealth = currentHealth;
                OnAttackedByPlayer();
            }
        }

        public void OnAttackedByPlayer()
        {
            if (!_initialized || State == EncounterState.Dead || Type == SurvivorType.Camper)
            {
                return;
            }

            if (_lastAttackFrame == Time.frameCount)
            {
                return;
            }
            _lastAttackFrame = Time.frameCount;

            if (_build != null)
            {
                _lastTrackedHealth = JESCompat.GetHealth(_build);
            }

            if (_trader != null && (!IsDune || IsDuneNearDeath))
            {
                _trader.hostility = 0f;
            }

            if (State == EncounterState.Dormant)
            {
                State = EncounterState.Active;
                if (_trader != null)
                {
                    _trader.startedConvo = true;
                }
            }

            if (State == EncounterState.Rescued)
            {
                if (_build != null && JESCompat.GetHealth(_build) < VanillaDeadHealthThreshold)
                {
                    HandleDeath(DeathCause.BetrayalKill);
                    return;
                }

                if (IsDune)
                {
                    ProvokeDune();
                    return;
                }

                if (_trader != null && _trader.talker != null)
                {
                    string line = JESLocalization.PickVanillaCharacterLine("bigpain", _trader.character);
                    _trader.talker.Talk(line, null, true);
                    JESPlugin.Log?.LogInfo($"[JES] Rescued survivor attacked (HP={EffectiveHP:F0}): \"{line}\"");
                }
                return;
            }

            if (Type == SurvivorType.Injured)
            {
                CrisisHitCount++;
                if (CrisisHitCount >= InjuredMurderHitThreshold)
                {
                    WasAttackedDuringCrisis = true;
                }

                if (_build != null && JESCompat.GetHealth(_build) < VanillaDeadHealthThreshold)
                {
                    HandleDeath(DeathCause.MurderedBeforeRescue);
                    return;
                }

                if (IsDune)
                {
                    ProvokeDune();
                    RefreshUI();
                    return;
                }

                if (_trader != null && _trader.talker != null)
                {
                    string line = JESLocalization.PickVanillaCharacterLine("bigpain", _trader.character);
                    _trader.talker.Talk(line, null, true);
                    JESPlugin.Log?.LogInfo($"[JES] Injured survivor attacked (hits={CrisisHitCount}/{InjuredMurderHitThreshold}, HP={EffectiveHP:F0}/{JESConfig.InjuredRescueHP.Value:F0}): \"{line}\"");
                    if (_hurtMedsCoroutine != null)
                    {
                        StopCoroutine(_hurtMedsCoroutine);
                    }
                    _ambientTalkTimer = UnityEngine.Random.Range(14f, 20f);
                    _hurtMedsCoroutine = StartCoroutine(DelayedHurtMedsPrompt());
                }
                RefreshUI();
            }
            else if (Type == SurvivorType.Depressed)
            {
                WasAttackedDuringCrisis = true;
                NpcMood -= 15f;

                if (_build != null && JESCompat.GetHealth(_build) < VanillaDeadHealthThreshold)
                {
                    if (_suicideCoroutine != null)
                    {
                        StopCoroutine(_suicideCoroutine);
                        _suicideCoroutine = null;
                    }
                    IsCommittingSuicide = false;
                    HandleDeath(DeathCause.MurderedBeforeRescue);
                    return;
                }

                if (IsCommittingSuicide)
                {
                    return;
                }

                if (NpcMood <= -100f)
                {
                    BeginSuicideSequence();
                    return;
                }

                if (_trader != null && _trader.talker != null)
                {
                    string line = JESLocalization.PickVanillaCharacterLine("selfharm", _trader.character);
                    _trader.talker.Talk(line, null, true);
                    JESPlugin.Log?.LogInfo($"[JES] Depressed survivor attacked (HP={EffectiveHP:F0}, Mood={NpcMood:F1}): \"{line}\"");
                }
                RefreshUI();
            }
        }

        public void ProvokeDune()
        {
            if (!IsDune || State == EncounterState.Dead)
            {
                return;
            }

            if (PlayerCamera.main != null && PlayerCamera.main.currentTrader == _trader)
            {
                if (PlayerCamera.main.tradeMenu.activeSelf)
                {
                    PlayerCamera.main.ToggleTradeMenu();
                }
                PlayerCamera.main.currentTrader = null;
            }

            if (_trader != null && Mathf.Approximately(_trader.MoveRange.min, 0f) && Mathf.Approximately(_trader.MoveRange.max, 0f))
            {
                float x = transform.position.x;
                _trader.MoveRange = new RangeF(x - 4f, x + 4f);
            }

            StopHurtMedsCoroutine();

            bool firstProvoke = !IsDuneProvoked;
            IsDuneProvoked = true;

            if (IsDuneNearDeath)
            {
                CollapseNearDeathDune();
                return;
            }

            if (_trader != null)
            {
                _trader.hostility = 100f;
                _trader.reputation = 0f;
                HostileLineTimeRef(_trader) = 3;
                _trader.standTarget = Mathf.Clamp01(_build != null ? JESCompat.GetHealth(_build) / 400f : 1f);

                if (_trader.eyes != null && _trader.eyeSprites != null && _trader.eyeSprites.Length > 2)
                {
                    _trader.eyes.sprite = _trader.eyeSprites[2];
                }

                if (firstProvoke)
                {
                    _trader.talker?.Talk(JESLocalization.GetVanillaCharacterLines("tradercombat", _trader.character), null, true);
                    JESPlugin.Log?.LogInfo($"[JES] Dune provoked (State={State}, HP={EffectiveHP:F0}); fighting back!");
                }
            }
        }

        private void CollapseNearDeathDune()
        {
            if (_trader != null)
            {
                _trader.hostility = 0f;
                _trader.standTarget = 0.05f;
                SitTimeRef(_trader) = Time.time;

                if (_trader.eyes != null && _trader.eyeSprites != null && _trader.eyeSprites.Length > 0)
                {
                    _trader.eyes.sprite = _trader.eyeSprites[0];
                }
            }

            if (!_duneCollapsedNearDeath)
            {
                _duneCollapsedNearDeath = true;
                JESPlugin.Log?.LogInfo($"[JES] Provoked Dune dropped to near-death HP (HP={EffectiveHP:F0}); stopped attacking without begging for mercy.");
            }
        }

        private string PickInjuredPleaLine(bool isCritical)
        {
            if (_trader == null)
            {
                return null;
            }

            string line = null;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                if (isCritical)
                {
                    if (UnityEngine.Random.value < 0.5f)
                    {
                        line = JESLocalization.PickVanillaCharacterLine("lastmoments", _trader.character, isCritical);
                    }
                    else if (NpcCharIndex == 1)
                    {
                        line = JESLocalization.GetDialogue("Injured_Plea_Critical", 1);
                    }
                    else
                    {
                        line = JESLocalization.PickVanillaCharacterLine("bleedingheavy", _trader.character, isCritical);
                    }
                }
                else
                {
                    line = JESLocalization.PickVanillaCharacterLine("bleeding", _trader.character);
                }

                if (!string.IsNullOrEmpty(line) && line != _lastPleaLine)
                {
                    return line;
                }
            }
            return line;
        }

        private IEnumerator DelayedHurtMedsPrompt()
        {
            yield return new WaitForSeconds(1.5f);
            yield return new WaitUntil(() => _trader == null || _trader.talker == null || _trader.talker.FinishedTalking());
            _hurtMedsCoroutine = null;
            if (this != null && State == EncounterState.Active && _trader != null && _trader.talker != null)
            {
                HasRequestedMeds = true;
                string line = JESLocalization.GetDialogue("Injured_Request_Meds_Hurt", NpcCharIndex);
                _trader.talker.Talk(line, null, true);
                JESPlugin.Log?.LogInfo($"[JES] Injured survivor hurt-meds prompt: \"{line}\"");
            }
        }

        public void OnVanillaDeathThresholdReached()
        {
            if (!_initialized || State == EncounterState.Dead || Type == SurvivorType.Camper)
            {
                return;
            }

            if (State == EncounterState.Rescued || EverRescued)
            {
                HandleDeath(DeathCause.BetrayalKill);
            }
            else
            {
                HandleDeath(DeathCause.MurderedBeforeRescue);
            }
        }

        public void TryGiveItem(Item item)
        {
            if (item == null || !IsPreRescueCrisis || _trader == null || IsCommittingSuicide)
            {
                return;
            }
            // bool isJustBought = item.GetComponent<BoughtItem>() != null ? true : false;
            // float itemCondition = item.condition;
            // var itemName = item.fullName;

            // JESPlugin.Log.LogInfo($"Player trying to give item ({itemName}) | {itemCondition} | Just bought? = {isJustBought}");

            if (item.TryGetComponent<Container>(out var container) && container.GetHoldingWeight() > 0f)
            {
                PlayerCamera.main?.DoAlert(Locale.GetOther("alertsellcontainer"));
                return;
            }

            if (item.GetComponent<BoughtItem>())
            {
                return;
            }

            if (Type == SurvivorType.Injured)
            {
                if (!JESItemScoring.TryGetMedicalHealAmount(item, out float healAmount))
                {
                    _trader.talker?.Talk(JESLocalization.GetVanillaCharacterLines("tradergiveitemrefuse", _trader.character));
                    PlayerCamera.main?.PlayUISound(PlayerCamera.UISoundType.Deny);
                    return;
                }

                _totalItemsGivenCount++;
                AbandonmentTimer = 0f;
                GraceTimer = JESConfig.InjuredDecayGraceSeconds.Value;

                if (_build != null)
                {
                    float rescueInternal = VanillaDeadHealthThreshold + JESConfig.InjuredRescueHP.Value;
                    SetInternalHealth(Mathf.Min(rescueInternal, JESCompat.GetHealth(_build) + healAmount));
                    ApplyBloodyVisuals();
                }

                Destroy(item.gameObject);
                PlayerCamera.main?.PlayUISound(PlayerCamera.UISoundType.Click);

                if (EffectiveHP >= JESConfig.InjuredRescueHP.Value - 0.5f)
                {
                    CompleteInjuredRescue();
                }
                else
                {
                    _ambientTalkTimer = UnityEngine.Random.Range(14f, 20f);
                    _trader.talker?.Talk(JESLocalization.GetVanillaCharacterLines("tradergiveitem", _trader.character));
                    RefreshUI();
                }
            }
            else if (Type == SurvivorType.Depressed)
            {
                if (!JESItemScoring.TryScoreMoodItem(item, out float moodGain))
                {
                    _trader.talker?.Talk(JESLocalization.GetVanillaCharacterLines("tradergiveitemrefuse", _trader.character));
                    PlayerCamera.main?.PlayUISound(PlayerCamera.UISoundType.Deny);
                    return;
                }

                _totalItemsGivenCount++;
                NpcMood = Mathf.Clamp(NpcMood + moodGain, -100f, 100f);
                GraceTimer = JESConfig.DepressedDecayGraceSeconds.Value;

                Destroy(item.gameObject);
                PlayerCamera.main?.PlayUISound(PlayerCamera.UISoundType.Click);

                if (NpcMood > JESConfig.DepressedRescueMoodThreshold.Value)
                {
                    CompleteDepressedRescue();
                }
                else
                {
                    _trader.talker?.Talk(JESLocalization.GetVanillaCharacterLines("tradergiveitem", _trader.character));
                    RefreshUI();
                }
            }
        }

        private static void ComputeSoothingFactors(Body body, out float intScore, out float moodScore)
        {
            int playerInt = body != null && body.skills != null ? body.skills.INT : 7;
            float playerMood = body != null ? body.totalHappiness : 0f;
            intScore = Mathf.Clamp((playerInt - 7f) / 10f, -0.7f, 1.0f);
            moodScore = Mathf.Clamp(playerMood / 100f, -1.0f, 1.0f);
        }

        public void TryTalkAction()
        {
            if (Type != SurvivorType.Depressed || State != EncounterState.Active || _trader == null)
            {
                return;
            }

            if (TalkCooldown > 0f || IsCommittingSuicide)
            {
                PlayerCamera.main?.PlayUISound(PlayerCamera.UISoundType.Deny);
                return;
            }

            Body body = PlayerBody;
            ComputeSoothingFactors(body, out float intScore, out float moodScore);
            float successChance = Mathf.Clamp(0.70f + intScore * 0.70f + moodScore * 0.50f - _talkAttempts * 0.05f, 0.05f, 0.98f);
            bool success = UnityEngine.Random.value < successChance;

            _talkAttempts++;
            TalkCooldown = JESConfig.DepressedTalkCooldownSeconds.Value;
            PlayerCamera.main?.PlayUISound(PlayerCamera.UISoundType.MiniClick);

            int playerInt = body != null && body.skills != null ? body.skills.INT : 7;
            float playerMood = body != null ? body.totalHappiness : 0f;

            if (success)
            {
                float mult = Mathf.Clamp(1.0f + intScore * 0.75f + moodScore * 0.60f, 0.25f, 2.20f);
                float diminish = 1f / (1f + (_talkAttempts - 1) * 0.15f);
                float gain = UnityEngine.Random.Range(8f, 12f) * mult * diminish;
                GraceTimer = JESConfig.DepressedDecayGraceSeconds.Value;
                NpcMood = Mathf.Clamp(NpcMood + gain, -100f, 100f);
                body?.skills?.AddExp(2, 1.5f);

                JESPlugin.Log?.LogInfo($"[JES] Depressed Talk succeeded (chance={successChance:P0}, INT={playerInt}, playerMood={playerMood:F1}, gain=+{gain:F1}, npcMood={NpcMood:F1}).");

                if (NpcMood > JESConfig.DepressedRescueMoodThreshold.Value)
                {
                    CompleteDepressedRescue();
                }
                else
                {
                    StartCoroutine(DelayedDepressedTalkResponse(failed: false));
                    RefreshUI();
                }
            }
            else
            {
                float loss = UnityEngine.Random.Range(3f, 6f);
                GraceTimer = Mathf.Max(GraceTimer, 4f);
                NpcMood = Mathf.Clamp(NpcMood - loss, -100f, 100f);

                JESPlugin.Log?.LogInfo($"[JES] Depressed Talk failed (chance={successChance:P0}, INT={playerInt}, playerMood={playerMood:F1}, loss=-{loss:F1}, npcMood={NpcMood:F1}).");

                if (NpcMood <= -100f)
                {
                    BeginSuicideSequence();
                }
                else
                {
                    StartCoroutine(DelayedDepressedTalkResponse(failed: true));
                    RefreshUI();
                }
            }
        }

        private IEnumerator DelayedDepressedTalkResponse(bool failed)
        {
            yield return new WaitForSeconds(0.35f);
            if (this != null && State == EncounterState.Active && !IsCommittingSuicide && _trader != null && _trader.talker != null)
            {
                if (failed)
                {
                    _trader.talker.Talk(JESLocalization.PickVanillaCharacterLine("miserable", _trader.character));
                }
                else
                {
                    _trader.talker.Talk(JESLocalization.GetDialogue("Depressed_Talk_Response", NpcCharIndex));
                }
            }
        }

        public void TryHugAction()
        {
            if (Type != SurvivorType.Depressed || State != EncounterState.Active || _trader == null)
            {
                return;
            }

            if (HugCooldown > 0f || IsCommittingSuicide)
            {
                PlayerCamera.main?.PlayUISound(PlayerCamera.UISoundType.Deny);
                return;
            }

            Body body = PlayerBody;
            if (body != null && body.charType == 2)
            {
                PlayerCamera.main?.PlayUISound(PlayerCamera.UISoundType.Deny);
                return;
            }

            if (body != null && body.charType == 1 && body.happiness > -50f)
            {
                PlayerCamera.main?.PlayUISound(PlayerCamera.UISoundType.Deny);
                return;
            }

            HugCooldown = JESConfig.DepressedHugCooldownSeconds.Value;
            PlayerCamera.main?.PlayUISound(PlayerCamera.UISoundType.MiniClick);

            ComputeSoothingFactors(body, out float intScore, out float moodScore);
            float baseChance = NpcMood < JESConfig.DepressedHugScareThreshold.Value ? 0.30f : 0.75f;
            float dirtyPenalty = body != null && body.dirtyness > 50f ? 0.35f : 0f;
            float successChance = Mathf.Clamp(baseChance + intScore * 0.45f + moodScore * 0.50f - dirtyPenalty, 0.02f, 0.98f);
            bool success = UnityEngine.Random.value < successChance;

            int playerInt = body != null && body.skills != null ? body.skills.INT : 7;
            float playerMood = body != null ? body.totalHappiness : 0f;

            if (success)
            {
                float mult = Mathf.Clamp(1.0f + intScore * 0.55f + moodScore * 0.70f, 0.30f, 2.20f);
                float gain = UnityEngine.Random.Range(16f, 22f) * mult;
                GraceTimer = JESConfig.DepressedDecayGraceSeconds.Value;
                NpcMood = Mathf.Clamp(NpcMood + gain, -100f, 100f);
                if (body != null && body.charType != 2)
                {
                    body.happiness += 2.5f;
                }
                Sound.Play("combine", transform.position);

                JESPlugin.Log?.LogInfo($"[JES] Depressed Hug succeeded (chance={successChance:P0}, INT={playerInt}, playerMood={playerMood:F1}, gain=+{gain:F1}, npcMood={NpcMood:F1}).");

                if (NpcMood > JESConfig.DepressedRescueMoodThreshold.Value)
                {
                    CompleteDepressedRescue();
                }
                else
                {
                    _trader.talker?.Talk(JESLocalization.GetVanillaCharacterLines("traderhugsuccess", _trader.character));
                    RefreshUI();
                }
            }
            else
            {
                float loss = UnityEngine.Random.Range(4f, 8f);
                NpcMood = Mathf.Clamp(NpcMood - loss, -100f, 100f);
                if (body != null && body.charType != 2)
                {
                    body.happiness -= 2.5f;
                }
                _trader.talker?.Talk(JESLocalization.GetVanillaCharacterLines("traderhugfail", _trader.character));
                Sound.Play("BSSwing1", transform.position);
                _trader.hostility = 0f;

                JESPlugin.Log?.LogInfo($"[JES] Depressed Hug failed (chance={successChance:P0}, INT={playerInt}, playerMood={playerMood:F1}, loss=-{loss:F1}, npcMood={NpcMood:F1}).");

                if (NpcMood <= -100f)
                {
                    BeginSuicideSequence();
                }
                else
                {
                    RefreshUI();
                }
            }
        }

        public void TryThreatenDepressed()
        {
            if (Type != SurvivorType.Depressed || State != EncounterState.Active || _trader == null || IsCommittingSuicide)
            {
                PlayerCamera.main?.PlayUISound(PlayerCamera.UISoundType.Deny);
                return;
            }

            WasAttackedDuringCrisis = true;

            Body body = PlayerBody;
            if (body != null && body.charType != 2)
            {
                body.happiness -= 5f;
                body.traumaAmount += 5f;
            }

            float drop = 25f;
            if (body != null && body.HoldingItem(body.handSlot) && body.GetItem(body.handSlot).Stats.HasTag("gun"))
            {
                drop = 35f;
            }
            else if (body != null && body.charType == 2)
            {
                drop = 30f;
            }

            GraceTimer = 0f;
            _trader.hostility = 0f;
            NpcMood = Mathf.Clamp(NpcMood - drop, -100f, 100f);
            PlayerCamera.main?.PlayUISound(PlayerCamera.UISoundType.MiniClick);

            JESPlugin.Log?.LogInfo($"[JES] Depressed survivor threatened (drop=-{drop:F0}, npcMood={NpcMood:F1}).");

            if (NpcMood <= -100f)
            {
                BeginSuicideSequence();
            }
            else
            {
                _trader.talker?.Talk(JESLocalization.GetVanillaCharacterLines("miserable", _trader.character), null, true);
                RefreshUI();
            }
        }

        private void CompleteInjuredRescue()
        {
            State = EncounterState.Rescued;
            EverRescued = true;

            if (_build != null)
            {
                _build.skipDescriptionSet = false;
                _build.fullName = Locale.GetBuilding(_build.id);
                _build.description = Locale.GetBuilding(_build.id + "dsc");
                SetInternalHealth(Mathf.Max(JESCompat.GetHealth(_build), VanillaDeadHealthThreshold + JESConfig.InjuredRescueHP.Value));
                _build.cantHit = false;
            }

            if (_trader != null)
            {
                _trader.hostility = 0f;
                _trader.reputation = JESConfig.InjuredRescueReputation.Value;
                _trader.valueGiven = JESConfig.InjuredRescuePurchaseValue.Value;
                _trader.totalValueGiven = 0;
                _trader.standTarget = 0.95f;
                string line = JESLocalization.GetDialogue("D3_Successful_Rescue", NpcCharIndex);
                _trader.talker?.Talk(line, null, true);
                JESPlugin.Log?.LogInfo($"[JES] Injured survivor rescued (HP={EffectiveHP:F0}/{JESConfig.InjuredRescueHP.Value:F0}): \"{line}\"");

                Material mat = MatRef(_trader);
                if (mat != null)
                {
                    mat.SetFloat("_SkinDamage", Mathf.Max(0f, (800f - (_build != null ? JESCompat.GetHealth(_build) : 600f)) * 0.125f));
                }
            }

            if (PlayerBody != null)
            {
                PlayerBody.happiness += 12f;
            }

            RefreshUI();
            if (PlayerCamera.main != null && PlayerCamera.main.tradeMenu.activeSelf && PlayerCamera.main.currentTrader == _trader)
            {
                Patches.TraderUIPatches.RefreshButtonsForCurrentTrader(PlayerCamera.main);
            }
        }

        private void CompleteDepressedRescue()
        {
            State = EncounterState.Rescued;
            EverRescued = true;

            if (_build != null)
            {
                _build.skipDescriptionSet = false;
                _build.fullName = Locale.GetBuilding(_build.id);
                _build.description = Locale.GetBuilding(_build.id + "dsc");
                _build.cantHit = false;
            }

            if (_trader != null)
            {
                float repMin = Mathf.Min(JESConfig.DepressedRescueReputationMin.Value, JESConfig.DepressedRescueReputationMax.Value);
                float repMax = Mathf.Max(JESConfig.DepressedRescueReputationMin.Value, JESConfig.DepressedRescueReputationMax.Value);
                int valMin = Mathf.Min(JESConfig.DepressedRescuePurchaseMin.Value, JESConfig.DepressedRescuePurchaseMax.Value);
                int valMax = Mathf.Max(JESConfig.DepressedRescuePurchaseMin.Value, JESConfig.DepressedRescuePurchaseMax.Value);

                _trader.hostility = 0f;
                _trader.reputation = UnityEngine.Random.Range(repMin, repMax);
                _trader.valueGiven = UnityEngine.Random.Range(valMin, valMax + 1);
                _trader.totalValueGiven = 0;
                _trader.standTarget = 0.95f;
                string line = JESLocalization.GetDialogue("A1_Soothing_Success", NpcCharIndex);
                _trader.talker?.Talk(line, null, true);
                JESPlugin.Log?.LogInfo($"[JES] Depressed survivor rescued (Mood={NpcMood:F1}): \"{line}\"");
            }

            if (PlayerBody != null)
            {
                PlayerBody.happiness += 12f;
            }

            RefreshUI();
            if (PlayerCamera.main != null && PlayerCamera.main.tradeMenu.activeSelf && PlayerCamera.main.currentTrader == _trader)
            {
                Patches.TraderUIPatches.RefreshButtonsForCurrentTrader(PlayerCamera.main);
            }
        }

        public void HandleDeath(DeathCause cause)
        {
            if (State == EncounterState.Dead)
            {
                return;
            }

            if (_suicideCoroutine != null)
            {
                StopCoroutine(_suicideCoroutine);
                _suicideCoroutine = null;
            }
            IsCommittingSuicide = false;

            State = EncounterState.Dead;
            DiedFromAbandonment = cause == DeathCause.Abandoned;
            DiedFromIndirectSuicide = cause == DeathCause.Suicide && WasAttackedDuringCrisis;
            DiedFromMurderBeforeRescue = cause == DeathCause.MurderedBeforeRescue;

            if (_trader != null)
            {
                DidDeathMoodDebuffRef(_trader) = true;
                _trader.standTarget = -0.1f;
                SitTimeRef(_trader) = Time.time;
                if (_trader.eyeSprites != null && _trader.eyeSprites.Length > 0 && _trader.eyes != null)
                {
                    _trader.eyes.sprite = _trader.eyeSprites[0];
                }
                _trader.DropInventory();
            }

            if (cause == DeathCause.Suicide)
            {
                StopHurtMedsCoroutine();
            }
            else
            {
                SilenceNpcTalker();
            }

            if (_build != null)
            {
                if (JESCompat.GetHealth(_build) >= VanillaDeadHealthThreshold)
                {
                    SetInternalHealth(199f);
                }

                _build.cantHit = false;
                _build.skipDescriptionSet = true;
                _build.fullName = Locale.GetBuilding("corpseseen");
                _build.description = cause == DeathCause.MurderedBeforeRescue || cause == DeathCause.BetrayalKill
                    ? Locale.GetBuilding("traderdscdead")
                    : Locale.GetBuilding("corpsedsc");
            }

            JESPlugin.Log?.LogInfo($"[JES] {Type} survivor died (cause={cause}, indirect={DiedFromIndirectSuicide}, nearby={PlayerBody != null && Vector2.Distance(transform.position, PlayerBody.transform.position) <= JESConfig.EncounterRadiusTiles.Value + 2f}).");

            var usable = GetComponent<UsableObject>();
            if (usable != null)
            {
                Destroy(usable);
            }

            if (PlayerCamera.main != null && PlayerCamera.main.tradeMenu.activeSelf && PlayerCamera.main.currentTrader == _trader)
            {
                PlayerCamera.main.currentTrader = null;
                PlayerCamera.main.ToggleTradeMenu();
            }

            Body body = PlayerBody;
            if (body == null)
            {
                return;
            }

            float dist = Vector2.Distance(transform.position, body.transform.position);
            bool playerNearby = dist <= JESConfig.EncounterRadiusTiles.Value + 2f;

            switch (cause)
            {
                case DeathCause.MurderedBeforeRescue:
                    if (playerNearby)
                    {
                        ApplyMurderEffects(body, isBetrayal: false);
                    }
                    else
                    {
                        PendingReturnCorpseReaction = true;
                    }
                    break;

                case DeathCause.BetrayalKill:
                    ApplyMurderEffects(body, isBetrayal: true);
                    break;

                case DeathCause.BledOut:
                    if (playerNearby)
                    {
                        ApplyCorpseMoodDrop(body);
                        if (_totalItemsGivenCount > 0)
                        {
                            SpeakPlayerLine(body, JESLocalization.GetDialogue("D3_Too_Late", GetPlayerCharIndex(body)));
                        }
                        else
                        {
                            PlayStandardCorpseSightTalk(body);
                        }
                    }
                    else
                    {
                        PendingReturnCorpseReaction = true;
                    }
                    break;

                case DeathCause.Abandoned:
                    if (playerNearby)
                    {
                        ApplyCorpseMoodDrop(body);
                        SpeakPlayerLine(body, JESLocalization.GetDialogue("E2_Return_See_Dead", GetPlayerCharIndex(body)));
                    }
                    else
                    {
                        PendingReturnCorpseReaction = true;
                    }
                    break;

                case DeathCause.Suicide:
                    if (!_spokeSuicideLineInSequence)
                    {
                        _trader?.talker?.Talk(JESLocalization.GetVanillaCharacterLines("suicide", _trader.character), null, true);
                    }
                    Sound.Play("gore", transform.position);
                    Instantiate(Resources.Load("BloodExplosion"), transform.position, Quaternion.identity);
                    if (playerNearby)
                    {
                        if (DiedFromIndirectSuicide)
                        {
                            ApplyIndirectSuicideMoodPenalty(body);
                            StartCoroutine(DelayedIndirectDeathTalk(body));
                        }
                        else
                        {
                            ApplyCorpseMoodDrop(body);
                            StartCoroutine(DelayedCorpseSightTalk(body));
                        }
                    }
                    else
                    {
                        PendingReturnCorpseReaction = true;
                    }
                    break;
            }
        }

        private IEnumerator DelayedCorpseSightTalk(Body body)
        {
            yield return new WaitForSeconds(2f);
            if (body != null && body.alive)
            {
                PlayStandardCorpseSightTalk(body);
            }
        }

        private IEnumerator DelayedIndirectDeathTalk(Body body)
        {
            yield return new WaitForSeconds(1.5f);
            if (body != null && body.alive)
            {
                SpeakPlayerLine(body, JESLocalization.GetDialogue("Depressed_Indirect_Death", GetPlayerCharIndex(body)));
            }
        }

        public void TrimInventoryForJes()
        {
            if (_inventoryTrimmed || !_initialized || _trader == null || _trader.items == null)
            {
                return;
            }

            _inventoryTrimmed = true;
            int before = _trader.items.Count;

            if (!JESConfig.AllowJesFirearmLoot.Value)
            {
                _trader.items.RemoveAll(item =>
                {
                    if (item == null || string.IsNullOrEmpty(item.id)) return false;
                    if (string.Equals(item.id, "pistol", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(item.id, "rifle", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(item.id, "shotgun", StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                    var info = Item.GetItem(item.id);
                    return info != null && info.HasTag("gun");
                });
            }

            int targetCount = Type switch
            {
                SurvivorType.Injured => UnityEngine.Random.Range(2, Mathf.Max(3, JESConfig.InjuredMaxLootItems.Value + 1)),
                SurvivorType.Depressed => UnityEngine.Random.Range(2, Mathf.Max(3, JESConfig.DepressedMaxLootItems.Value + 1)),
                _ => UnityEngine.Random.Range(3, Mathf.Max(4, JESConfig.CamperMaxLootItems.Value + 1))
            };

            if (IsDune)
            {
                targetCount = Mathf.Max(2, Mathf.RoundToInt(targetCount * 0.66f));
            }

            if (_trader.items.Count > targetCount)
            {
                var pool = new List<TraderItem>(_trader.items);
                var kept = new List<TraderItem>(targetCount);
                for (int i = 0; i < targetCount && pool.Count > 0; i++)
                {
                    int idx = UnityEngine.Random.Range(0, pool.Count);
                    kept.Add(pool[idx]);
                    pool.RemoveAt(idx);
                }
                kept.Sort((a, b) => ((int)a.preference).CompareTo((int)b.preference));
                _trader.items = kept;
            }

            JESPlugin.Log?.LogInfo($"[JES] Trimmed {Type} ({JESLocalization.GetCharacterName(NpcCharIndex)}) inventory: {before} -> {_trader.items.Count} items.");
        }

        private void BeginSuicideSequence()
        {
            if (IsCommittingSuicide || State == EncounterState.Dead)
            {
                return;
            }

            if (PlayerCamera.main != null && PlayerCamera.main.currentTrader == _trader)
            {
                if (PlayerCamera.main.tradeMenu.activeSelf)
                {
                    PlayerCamera.main.ToggleTradeMenu();
                }
                PlayerCamera.main.currentTrader = null;
            }

            Body body = PlayerBody;
            float dist = body != null ? Vector2.Distance(transform.position, body.transform.position) : float.MaxValue;
            if (body == null || dist > JESConfig.EncounterRadiusTiles.Value + 2f)
            {
                HandleDeath(DeathCause.Suicide);
                return;
            }

            IsCommittingSuicide = true;
            _spokeSuicideLineInSequence = true;
            _suicideCoroutine = StartCoroutine(SuicideSequenceCoroutine());
        }

        private IEnumerator SuicideSequenceCoroutine()
        {
            JESPlugin.Log?.LogInfo($"[JES] Depressed survivor began suicide sequence (Mood={NpcMood:F1}, indirect={WasAttackedDuringCrisis}).");

            if (_trader != null)
            {
                if (_trader.eyes != null && _trader.eyeSprites != null && _trader.eyeSprites.Length > 2)
                {
                    _trader.eyes.sprite = _trader.eyeSprites[2];
                }
                if (_trader.head != null && _trader.head.TryGetComponent<LookTarget>(out var lookTarget))
                {
                    lookTarget.scaredFace = true;
                }
                _trader.talker?.Talk(JESLocalization.GetVanillaCharacterLines("suicide", _trader.character), null, true);
            }
            Sound.Play("harmSting", Vector2.zero, twoDimensional: true, pitchShift: false, null, 0.5f, 0.85f);

            float t = 0f;
            while (t < 1.7f && State == EncounterState.Active)
            {
                if (_trader != null)
                {
                    _trader.standTarget = 0.35f;
                    SitTimeRef(_trader) = Time.time;
                    _trader.bonusRot = Mathf.Sin(t * 28f) * 6f;
                }
                t += Time.deltaTime;
                yield return null;
            }

            while (t < 3.3f && State == EncounterState.Active)
            {
                if (_trader != null)
                {
                    _trader.standTarget = 0.5f;
                    SitTimeRef(_trader) = Time.time;
                    _trader.bonusRot = Mathf.Sin(t * 42f) * 12f;
                    float[] armRot = BonusArmRotRef(_trader);
                    if (armRot != null && armRot.Length >= 2)
                    {
                        armRot[0] = 65f;
                        armRot[1] = -65f;
                    }
                }
                t += Time.deltaTime;
                yield return null;
            }

            if (State == EncounterState.Active && _trader != null)
            {
                if (_trader.eyes != null && _trader.eyeSprites != null && _trader.eyeSprites.Length > 0)
                {
                    _trader.eyes.sprite = _trader.eyeSprites[0];
                }
                float[] armRot = BonusArmRotRef(_trader);
                if (armRot != null && armRot.Length >= 2)
                {
                    armRot[0] = 115f;
                    armRot[1] = -115f;
                }
                GameObject clawPrefab = Resources.Load<GameObject>("ClawAnimSlow");
                if (clawPrefab != null)
                {
                    Vector3 clawPos = _trader.torso != null ? _trader.torso.position : transform.position;
                    GameObject claw = Instantiate(clawPrefab, clawPos, Quaternion.identity);
                    Destroy(claw, 5f);
                }
                Sound.Play("suicide", transform.position);
                Sound.Play("harmSting", Vector2.zero, twoDimensional: true, pitchShift: false, null, 0.9f, 0.7f);
                Material mat = MatRef(_trader);
                if (mat != null)
                {
                    mat.SetFloat("_SkinDamage", 90f);
                }
                _trader.standTarget = -0.1f;
                _trader.bonusRot = 24f;
            }

            yield return new WaitForSeconds(0.7f);

            IsCommittingSuicide = false;
            _suicideCoroutine = null;
            if (State != EncounterState.Dead)
            {
                HandleDeath(DeathCause.Suicide);
            }
        }

        private void ApplyMurderEffects(Body body, bool isBetrayal)
        {
            if (isBetrayal)
            {
                if (body.charType != 2)
                {
                    body.traumaAmount += 35f;
                    body.sicknessAmount += 30f * (body.mindWipe ? 0.5f : 1f);
                    body.happiness -= 45f;
                    int safety = 0;
                    while (body.totalHappiness > -55f && body.happiness > -100f && safety++ < 10)
                    {
                        body.happiness = Mathf.Max(-100f, body.happiness - 15f);
                    }
                    body.StartCoroutine(body.Cry());
                }
                string line = JESLocalization.GetDialogue("Betrayal_Kill", GetPlayerCharIndex(body));
                SpeakPlayerLine(body, line);
                JESPlugin.Log?.LogInfo($"[JES] Player betrayal kill line: \"{line}\"");
            }
            else
            {
                bool wasLowMood = body.totalHappiness < -30f;
                if (body.charType != 2)
                {
                    body.happiness -= 10f;
                    body.traumaAmount += 30f;
                    body.sicknessAmount += 30f * (body.mindWipe ? 0.5f : 1f);
                    body.StartCoroutine(body.Cry());
                }

                string lineKey = wasLowMood ? "seecorpsesuicidal" : "murderregret";
                SpeakPlayerLines(body, Locale.GetCharacter(lineKey));
                JESPlugin.Log?.LogInfo($"[JES] Player murder reaction ({lineKey}, wasLowMood={wasLowMood}).");
            }

            JESCompat.TryUnlockAchievement("MYSURVIVALOVERYOURS");
        }

        private void ApplyIndirectSuicideMoodPenalty(Body body)
        {
            if (body.charType != 2)
            {
                body.happiness -= 10f;
                body.traumaAmount += 20f;
                body.sicknessAmount += 15f * (body.mindWipe ? 0.5f : 1f);
                body.StartCoroutine(body.Cry());
            }
            body.desensitizedMult *= 0.9f;
            body.corpsesSeen++;
        }

        private void ApplyCorpseMoodDrop(Body body)
        {
            if (body.charType != 2)
            {
                body.happiness -= 3.5f * body.desensitizedMult;
                body.sicknessAmount += 6f * body.desensitizedMult;
            }
            body.desensitizedMult *= 0.9f;
            body.corpsesSeen++;
        }

        private void ApplyCorpseSightMoodAndTalk(Body body, bool abandoned)
        {
            if (DiedFromMurderBeforeRescue)
            {
                ApplyMurderEffects(body, isBetrayal: false);
                return;
            }

            if (DiedFromIndirectSuicide)
            {
                ApplyIndirectSuicideMoodPenalty(body);
                SpeakPlayerLine(body, JESLocalization.GetDialogue("Depressed_Indirect_Death", GetPlayerCharIndex(body)));
                return;
            }

            ApplyCorpseMoodDrop(body);
            if (Type == SurvivorType.Injured && _totalItemsGivenCount > 0)
            {
                SpeakPlayerLine(body, JESLocalization.GetDialogue("D3_Too_Late", GetPlayerCharIndex(body)));
            }
            else if (abandoned)
            {
                SpeakPlayerLine(body, JESLocalization.GetDialogue("E2_Return_See_Dead", GetPlayerCharIndex(body)));
            }
            else
            {
                PlayStandardCorpseSightTalk(body);
            }
        }

        private void PlayStandardCorpseSightTalk(Body body)
        {
            if (body.totalHappiness < -55f)
            {
                SpeakPlayerLines(body, Locale.GetCharacter("seecorpsesuicidal"));
            }
            else if (body.corpsesSeen < 9)
            {
                SpeakPlayerLines(body, Locale.GetCharacter("seecorpse"));
            }
            else
            {
                SpeakPlayerLines(body, Locale.GetCharacter("seecorpsedesensitized"));
            }
        }

        private static void SpeakPlayerLines(Body body, List<string> lines)
        {
            if (lines == null || lines.Count == 0)
            {
                return;
            }
            SpeakPlayerLine(body, lines[UnityEngine.Random.Range(0, lines.Count)]);
        }

        private static void SpeakPlayerLine(Body body, string line)
        {
            if (body == null || body.talker == null || string.IsNullOrEmpty(line))
            {
                return;
            }

            Patches.TraderPatches.IsJesSpeakingPlayerLine = true;
            try
            {
                body.talker.Talk(line, null, true, true);
                Patches.TraderPatches.PlayerTalkProtectedUntil =
                    Time.unscaledTime + Mathf.Clamp(line.Length / 18f + 2.5f, 3.5f, 8.0f);
            }
            finally
            {
                Patches.TraderPatches.IsJesSpeakingPlayerLine = false;
            }
        }

        public void ConvertToVanillaCorpse()
        {
            if (State != EncounterState.Dormant)
            {
                return;
            }

            Vector3 pos = transform.position;
            Quaternion rot = transform.rotation;

            if (_trader != null)
            {
                DidDeathMoodDebuffRef(_trader) = true;
            }
            SilenceNpcTalker();

            if (PlayerCamera.main != null && PlayerCamera.main.currentTrader == _trader)
            {
                if (PlayerCamera.main.tradeMenu.activeSelf)
                {
                    PlayerCamera.main.ToggleTradeMenu();
                }
                PlayerCamera.main.currentTrader = null;
            }

            Destroy(gameObject);

            UnityEngine.Object corpsePrefab = Resources.Load("corpse");
            if (corpsePrefab != null)
            {
                Instantiate(corpsePrefab, pos, rot);
            }
        }

        public string GetMoodStateLabel()
        {
            if (NpcMood <= -75f) return Locale.GetMoodle("depression4");
            if (NpcMood < -50f) return Locale.GetMoodle("depression3");
            if (NpcMood < -30f) return Locale.GetMoodle("depression2");
            return Locale.GetMoodle("depression1");
        }

        private void StopHurtMedsCoroutine()
        {
            if (_hurtMedsCoroutine != null)
            {
                StopCoroutine(_hurtMedsCoroutine);
                _hurtMedsCoroutine = null;
            }
        }

        private void SilenceNpcTalker()
        {
            StopHurtMedsCoroutine();
            if (_trader == null)
            {
                return;
            }

            _trader.talkTime = 0f;
            if (_trader.talker != null)
            {
                TalkerCurrentStringRef(_trader.talker) = "";
                _trader.talker.lastStringProgress = -1;
                if (_trader.talker.text != null)
                {
                    _trader.talker.text.text = "";
                }
            }
        }

        private void RefreshUI()
        {
            if (PlayerCamera.main != null && PlayerCamera.main.currentTrader == _trader)
            {
                PlayerCamera.main.UpdateTradeTexts();
                PlayerCamera.main.RefreshTraderInventories();
            }
        }
    }
}
