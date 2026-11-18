using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class BossAI : MonoBehaviour
{
    [Header("Посилання")]
    public PlayerCombat player;
    public PostureUI ui;
    public FX fx;
    public Renderer weaponRenderer;
    public Renderer bossRenderer;
    public TrailRenderer weaponTrail;
    public Animator anim;

    [Header("Posture")]
    [Min(0f)] public float parryPostureGain = 25f;
    [Min(0f)] public float lightningPostureGain = 45f;
    [Min(0f)] public float counterPostureGain = 12f;
    [Range(0f, 99f)] public float postureRecoverValue = 50f;
    [Min(0f)] public float postureRecoveryRate = 18f;
    [Min(0f)] public float postureRecoveryDelay = 0.22f;

    [Header("Таймінги")]
    [Min(0.2f)] public float telegraphTime = 0.64f;
    [Min(0.05f)] public float swingTime = 0.2f;
    [Min(0f)] public float delayedWindupExtra = 0.25f;
    [Min(0f)] public float spinWindupReduction = 0.13f;
    [Min(0f)] public float attackCooldown = 0.65f;
    [Min(0.1f)] public float counterWindowDuration = 1.0f;
    [Min(0f)] public float counterResetDelay = 0.45f;
    [Range(0.5f, 0.8f)] public float lightningTelegraphTime = 0.75f;
    [Min(0.05f)] public float beamWindup = 0.2f;
    [Min(0.1f)] public float stunDuration = 5f;

    [Header("Рух")]
    [Min(1f)] public float standDistance = 2.75f;
    [Min(0.1f)] public float moveSpeed = 3f;
    [Min(0f)] public float retreatDistance = 0.85f;
    [Min(0.1f)] public float retreatDuration = 0.42f;
    public AnimationCurve strikeEase;
    public AnimationCurve returnEase;

    [Header("Кольори")]
    public Color attackTelegraphColor = new Color(1f, 0.2f, 0.15f);
    public Color lightningColor = FX.LightningBlue;
    public Color stunColor = new Color(1f, 0.84f, 0.3f);

    public bool stunned { get; private set; }
    public bool dead { get; private set; }
    public float Posture { get; private set; }
    public bool CounterWindowOpen { get; private set; }
    public bool HasQueuedCounterReady => CounterWindowOpen && counterQueued;

    public enum GroundAttack { Unavailable, Counter, Deflected }

    // Кадри замаху й контакту визначені за траєкторією леза в кожному кліпі.
    static readonly (string state, float contact, float ready, float raisePortion, float lunge, float recoil)[] Swings =
    {
        ("Slash1", 0.50f, 0.39f, 0.74f, 0.42f, 0.42f),
        ("Slash2", 0.42f, 0.28f, 0.52f, 0.48f, 0.48f),
        ("Spin",   0.60f, 0.51f, 1.00f, 0.44f, 0.51f)
    };
    static readonly int[][] Combos =
    {
        new[] { 0, 1, 2 },
        new[] { 2, 0, 1 }
    };

    const string Idle = "Idle";
    Material bodyMaterial, bladeMaterial;
    Color baseBody, baseBlade;
    GameObject lightningBeam;
    Coroutine battle, stunTimer;
    bool executing;
    bool lightningInFlight;
    bool lightningReversed;
    bool preparingMelee;
    bool deflectedThisSwing;
    bool counterInProgress;
    bool counterPreparing;
    bool counterQueued;
    float counterResetAt;
    int parryStreak;
    int nextComboIndex;
    const int ParriesBeforeRetreat = 2;

    bool CanFight => !dead && !stunned && player != null && player.alive;

    void Awake()
    {
        var body = GetComponent<Rigidbody>();
        body.useGravity = false;
        body.isKinematic = true;

        if (anim == null) anim = GetComponentInChildren<Animator>();
        if (anim != null) anim.applyRootMotion = false;
        if (bossRenderer != null)
        {
            bodyMaterial = bossRenderer.material;
            baseBody = bodyMaterial.color;
        }
        if (weaponRenderer != null)
        {
            bladeMaterial = weaponRenderer.material;
            baseBlade = bladeMaterial.color;
        }

        if (strikeEase == null || strikeEase.length == 0)
            strikeEase = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        if (returnEase == null || returnEase.length == 0)
            returnEase = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    }

    void Start()
    {
        PlayPose(Idle, 0.1f);
        ui?.SetPosture(0f);
        battle = StartCoroutine(BattleLoop());
    }

    void LateUpdate()
    {
        if (stunned && !dead && bodyMaterial != null)
            bodyMaterial.color = Color.Lerp(baseBody, stunColor, 0.75f + 0.25f * Mathf.Sin(Time.time * 9f));
    }

    IEnumerator BattleLoop()
    {
        yield return new WaitForSeconds(0.65f);
        while (CanFight)
        {
            int[] combo = Combos[nextComboIndex];
            nextComboIndex = (nextComboIndex + 1) % Combos.Length;
            foreach (int swingIndex in combo)
            {
                if (!CanFight) yield break;
                yield return Approach();
                if (!CanFight) yield break;
                yield return MeleeAttack(swingIndex);
                if (!CanFight) yield break;
                if (parryStreak == ParriesBeforeRetreat)
                {
                    yield return Retreat();
                    if (!CanFight) yield break;
                    yield return CounterOpening();
                }
                else
                {
                    yield return WaitBetweenAttacks(attackCooldown, parryStreak == 0);
                }
            }

            if (!CanFight) yield break;
            yield return Approach();
            if (!CanFight) yield break;
            parryStreak = 0;
            lightningReversed = false;
            yield return LightningAttack();
            if (!CanFight) yield break;
            yield return WaitBetweenAttacks(0.85f, !lightningReversed);
        }
    }

    IEnumerator Retreat()
    {
        if (retreatDistance <= 0f) yield break;

        int walk = FindPose("Walk");
        Vector3 origin = transform.position;
        Vector3 end = origin - transform.forward * retreatDistance;
        float start = Time.time;
        float t = 0f;
        while (CanFight && t < 1f)
        {
            t = Mathf.Clamp01((Time.time - start) / retreatDuration);
            transform.position = Vector3.Lerp(origin, end, Mathf.SmoothStep(0f, 1f, t));
            SamplePose(walk, Mathf.Lerp(0.85f, 0.20f, t));
            yield return null;
        }
        if (CanFight)
        {
            fx?.SmallDust(end);
            PlayPose(Idle, 0.12f);
        }
    }

    IEnumerator CounterOpening()
    {
        counterResetAt = 0f;
        counterPreparing = false;
        CounterWindowOpen = true;
        ui?.SetCombatCue("КОНТРАТАКА  ·  ЛКМ", stunColor);
        float closesAt = Time.time + counterWindowDuration;
        while (CanFight && (Time.time < closesAt || counterInProgress || Time.time < counterResetAt))
        {
            if (Time.time >= closesAt) CloseCounterWindow();
            yield return null;
        }
        CloseCounterWindow();
        if (counterResetAt > 0f) ui?.ClearCombatCue();
        counterResetAt = 0f;
    }

    void CloseCounterWindow()
    {
        if (!CounterWindowOpen) return;
        CounterWindowOpen = false;
        counterQueued = false;
        ui?.ClearCombatCue();
    }

    public GroundAttack BeginGroundAttack(bool parryActive)
    {
        if (!CanFight) return GroundAttack.Unavailable;
        if (CounterWindowOpen)
        {
            CloseCounterWindow();
            counterInProgress = true;
            return GroundAttack.Counter;
        }
        if (TryQueueCounter(parryActive) || parryActive || !preparingMelee || deflectedThisSwing)
            return GroundAttack.Unavailable;

        deflectedThisSwing = true;
        return GroundAttack.Deflected;
    }

    public bool TryQueueCounter(bool parryActive)
    {
        if (!CanFight) return false;
        if (!counterPreparing && !CounterWindowOpen && !(preparingMelee && parryActive && parryStreak == ParriesBeforeRetreat - 1))
            return false;

        counterQueued = true;
        return true;
    }

    public void ResolveGroundAttack(GroundAttack attack, Vector3 playerBladeTip)
    {
        if (!CanFight) return;

        if (attack == GroundAttack.Counter && counterInProgress)
        {
            Vector3 impact = Vector3.Lerp(transform.position + Vector3.up * 1.3f, playerBladeTip, 0.35f);
            fx?.BladeClash(impact, (transform.position - player.transform.position + Vector3.up).normalized);
            fx?.HitStop(0.075f, 0.13f);
            fx?.AddShake(0.3f);
            fx?.DamageText("КОНТРАТАКА!", transform.position + Vector3.up * 2.9f, stunColor, 22f);
            AddPosture(counterPostureGain);
            if (CanFight)
            {
                PlayPose("Stagger", 0.07f);
                ui?.SetCombatCue("БОС ЗБИТИЙ З РИТМУ", stunColor);
            }
        }
        else if (attack == GroundAttack.Deflected && preparingMelee)
        {
            fx?.BladeClash(playerBladeTip, (player.transform.position - transform.position + Vector3.up).normalized);
            fx?.HitStop(0.055f, 0.18f);
            fx?.AddShake(0.17f);
            fx?.DamageText("БОС ВІДБИВ УДАР", player.transform.position + Vector3.up * 2.5f, Color.white, 18f);
        }
    }

    public void EndCounter()
    {
        if (!counterInProgress) return;
        counterInProgress = false;
        counterResetAt = Time.time + counterResetDelay;
        if (CanFight) PlayPose(Idle, 0.12f);
    }

    IEnumerator WaitBetweenAttacks(float duration, bool canRecover)
    {
        if (!canRecover || Posture <= 0f || postureRecoveryRate <= 0f || duration <= postureRecoveryDelay)
        {
            yield return new WaitForSeconds(duration);
            yield break;
        }

        float startPosture = Posture;
        float recoveryAt = Time.time + postureRecoveryDelay;
        float endsAt = Time.time + duration;
        while (CanFight && Time.time < endsAt)
        {
            if (Time.time >= recoveryAt)
            {
                Posture = Mathf.Max(0f, startPosture - (Time.time - recoveryAt) * postureRecoveryRate);
                ui?.SetPosture(Posture / 100f, Posture > 0f);
            }
            yield return null;
        }
        if (CanFight)
        {
            Posture = Mathf.Max(0f, startPosture - (duration - postureRecoveryDelay) * postureRecoveryRate);
            ui?.SetPosture(Posture / 100f);
        }
    }

    IEnumerator Approach()
    {
        Vector3 target = player.transform.position;
        target.y = transform.position.y;
        Vector3 direction = target - transform.position;
        if (direction.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.LookRotation(direction);
        if (direction.magnitude <= standDistance + 0.02f) yield break;

        Vector3 end = target - direction.normalized * standDistance;
        PlayPose("Walk", 0.16f);
        while (CanFight && (end - transform.position).sqrMagnitude > 0.0001f)
        {
            transform.position = Vector3.MoveTowards(transform.position, end, moveSpeed * Time.deltaTime);
            yield return null;
        }
    }

    IEnumerator MeleeAttack(int index)
    {
        var move = Swings[index];
        int pose = FindPose(move.state);
        float windup = index switch
        {
            1 => telegraphTime + delayedWindupExtra,
            2 => Mathf.Max(0.2f, telegraphTime - spinWindupReduction),
            _ => telegraphTime
        };
        float duration = windup + swingTime;
        float impactAt = Time.time + duration;
        float swingStart = impactAt - swingTime;
        float parryStart = impactAt - player.parryWindow;
        bool showParryCue = PlayerCombat.TrainingMode;
        bool swingStarted = false;
        Vector3 origin = transform.position;
        Vector3 end = origin + transform.forward * move.lunge;

        preparingMelee = true;
        deflectedThisSwing = false;
        if (showParryCue) fx?.SpawnRing(origin, attackTelegraphColor, 3.4f, duration);
        while (Time.time < impactAt && CanFight)
        {
            float elapsed = duration - (impactAt - Time.time);
            float progress = elapsed < windup
                ? Mathf.SmoothStep(0f, move.ready, Mathf.InverseLerp(0f, windup * move.raisePortion, elapsed))
                : Mathf.SmoothStep(move.ready, move.contact, Mathf.InverseLerp(windup, duration, elapsed));
            SamplePose(pose, progress);
            if (showParryCue)
            {
                if (Time.time >= parryStart)
                    Tint(Color.white, 0.95f);
                else
                    Tint(attackTelegraphColor, 0.5f + 0.32f * Mathf.PingPong(elapsed * 7f, 1f));
            }

            if (Time.time >= swingStart)
            {
                if (!swingStarted)
                {
                    swingStarted = true;
                    fx?.SwordSwing();
                    SetTrail(true);
                }
                float t = Mathf.InverseLerp(swingStart, impactAt, Time.time);
                transform.position = Vector3.Lerp(origin, end, strikeEase.Evaluate(t));
            }
            yield return null;
        }

        if (!CanFight) yield break;
        preparingMelee = false;
        SamplePose(pose, move.contact);
        transform.position = end;

        // Оновити кістки в кадрі влучання, перш ніж вимірювати положення леза.
        Transform strikingBlade = null;
        if (pose != 0 && weaponRenderer != null)
        {
            anim.Update(0f);
            strikingBlade = weaponRenderer.transform;
        }

        bool parried = player.ReceiveMeleeHit(strikingBlade);
        if (!CanFight) yield break;
        parryStreak = parried ? parryStreak + 1 : 0;
        counterPreparing = parryStreak == ParriesBeforeRetreat;
        if (counterPreparing) ui?.SetCombatCue("КОНТРАТАКА  ·  ЛКМ", stunColor);
        else counterQueued = false;

        if (parried)
        {
            SetTrail(false);
            yield return new WaitForSeconds(0.028f);
            if (!CanFight) yield break;
        }

        RestoreColors();
        if (parried) PlayPose("Stagger", 0.07f);
        const float recoverTime = 0.38f;
        float recoverAt = Time.time + recoverTime;
        while (Time.time < recoverAt && CanFight)
        {
            float t = 1f - (recoverAt - Time.time) / recoverTime;
            if (!parried) SamplePose(pose, Mathf.Lerp(move.contact, 1f, t));
            SetTrail(!parried && t < 0.2f);
            transform.position = Vector3.Lerp(end, origin, returnEase.Evaluate(t));
            if (parried)
                transform.position -= transform.forward * (move.recoil * Mathf.Sin(t * Mathf.PI));
            yield return null;
        }
        if (!CanFight) yield break;
        transform.position = origin;
        SetTrail(false);
        PlayPose(Idle, 0.14f);
    }

    IEnumerator LightningAttack()
    {
        int pose = FindPose("CastSpell");
        const float releaseFrame = 0.60f;
        const float strikeFrame = 0.73f;
        float castAt = Time.time;
        float releaseAt = castAt + lightningTelegraphTime;
        Vector3 ground = player.transform.position;
        ground.y = transform.position.y;

        ui?.SetCombatCue("БЛИСКАВКА  ·  СТРИБНИ Й ЗАТИСНИ ЛКМ", lightningColor);
        fx?.SpawnRing(ground, lightningColor, 3.4f, lightningTelegraphTime + beamWindup);
        while (Time.time < releaseAt && CanFight)
        {
            float t = Mathf.InverseLerp(castAt, releaseAt, Time.time);
            SamplePose(pose, t * releaseFrame);
            Tint(lightningColor, 0.65f + 0.35f * Mathf.PingPong(t * 4f, 1f));
            yield return null;
        }
        if (!CanFight) yield break;

        lightningBeam = fx?.SpawnBeam(ground);
        float beamStart = Time.time;
        float strikeAt = beamStart + beamWindup;
        while (Time.time < strikeAt && CanFight)
        {
            float t = Mathf.InverseLerp(beamStart, strikeAt, Time.time);
            SamplePose(pose, Mathf.Lerp(releaseFrame, strikeFrame, t));
            fx?.PlaceBeam(lightningBeam, ground + Vector3.up * Mathf.Lerp(3.5f, 0f, t));
            yield return null;
        }
        if (!CanFight) yield break;

        SamplePose(pose, strikeFrame);
        fx?.AddShake(0.45f);
        if (player.CatchLightning())
        {
            if (lightningBeam != null) Destroy(lightningBeam);
            lightningBeam = null;
            ui?.SetCombatCue("СПІЙМАНО  ·  ВІДПУСТИ ЛКМ ДО ПРИЗЕМЛЕННЯ", lightningColor);
        }
        else
        {
            Vector3 impact = player.IsAirborne ? player.transform.position + Vector3.up : ground;
            fx?.PlaceBeam(lightningBeam, impact);
            if (!player.IsAirborne) fx?.GroundDust(ground);
            LoseLightning();
        }

        if (!CanFight) yield break;
        const float recovery = 0.38f;
        float recoverAt = Time.time + recovery;
        while (Time.time < recoverAt && CanFight)
        {
            float t = 1f - (recoverAt - Time.time) / recovery;
            SamplePose(pose, Mathf.Lerp(strikeFrame, 1f, t));
            yield return null;
        }
        if (!CanFight) yield break;

        RestoreColors();
        PlayPose(Idle, 0.12f);
        while (CanFight && (player.HasLightning || player.IsThrowingLightning || lightningInFlight)) yield return null;
    }

    public void BeginLightningThrow()
    {
        ui?.ClearCombatCue();
    }

    public void ReverseLightning(Vector3 origin, Vector3 direction)
    {
        if (!CanFight) return;
        lightningInFlight = true;
        if (fx != null)
            fx.LaunchLightning(origin, direction, transform.position + Vector3.up * 1.45f, OnLightningImpact);
        else
            OnLightningImpact();
    }

    void OnLightningImpact()
    {
        lightningInFlight = false;
        if (!CanFight) return;
        lightningReversed = true;
        fx?.Zap();
        fx?.AddShake(0.38f);
        fx?.DamageText("БЛИСКАВКУ ВІДБИТО!", transform.position + Vector3.up * 2.9f, lightningColor, 24f);
        AddPosture(lightningPostureGain);
    }

    public void LoseLightning()
    {
        fx?.VanishBeam(lightningBeam, 0.26f);
        lightningBeam = null;
        ui?.ClearCombatCue();
    }

    public void AddPosture(float amount)
    {
        if (!CanFight) return;
        Posture = Mathf.Clamp(Posture + amount, 0f, 100f);
        ui?.SetPosture(Posture / 100f);
        if (Posture < 100f) return;

        stunned = true;
        StopBattle();
        PlayPose("Stagger", 0.09f);
        stunTimer = StartCoroutine(StunTimer());
        ui?.ShowCenter("ОГЛУШЕННЯ!\nДобий боса — ЛКМ", stunColor);
    }

    IEnumerator StunTimer()
    {
        yield return new WaitForSeconds(stunDuration);
        stunTimer = null;
        stunned = false;
        parryStreak = 0;
        Posture = postureRecoverValue;
        ui?.SetPosture(Posture / 100f);
        ui?.HideCenter();
        RestoreColors();
        PlayPose(Idle, 0.17f);
        if (CanFight) battle = StartCoroutine(BattleLoop());
    }

    public bool TryBeginExecution()
    {
        if (!stunned || dead || executing || !player.alive) return false;
        executing = true;
        if (stunTimer != null) StopCoroutine(stunTimer);
        stunTimer = null;
        ui?.HideCenter();
        return true;
    }

    public void FinishExecution()
    {
        if (!executing || dead) return;
        dead = true;
        stunned = false;
        executing = false;
        if (bodyMaterial != null) bodyMaterial.color = new Color(0.29f, 0.20f, 0.20f);
        PlayPose("Death", 0.09f);
        fx?.AddShake(0.62f);
        fx?.HitStop(0.13f, 0.16f);
        fx?.PunchFOV(3.2f);
        fx?.SpawnRing(transform.position, stunColor, 4.2f, 0.55f);
        ui?.ShowCenter("ПЕРЕМОГА!\nНатисни R — заново", new Color(0.4f, 1f, 0.5f));
    }

    public void OnPlayerDefeated()
    {
        StopBattle();
        if (stunTimer != null) StopCoroutine(stunTimer);
        stunTimer = null;
        stunned = false;
        PlayPose(Idle, 0.15f);
    }

    void StopBattle()
    {
        if (battle != null) StopCoroutine(battle);
        battle = null;
        preparingMelee = false;
        counterInProgress = false;
        counterPreparing = false;
        counterQueued = false;
        counterResetAt = 0f;
        CloseCounterWindow();
        SetTrail(false);
        LoseLightning();
        ui?.SetPosture(Posture / 100f);
        RestoreColors();
    }

    int FindPose(string state)
    {
        int key = Animator.StringToHash("Base Layer." + state);
        return anim != null && anim.runtimeAnimatorController != null && anim.HasState(0, key) ? key : 0;
    }

    void SamplePose(int key, float progress)
    {
        if (key == 0) return;
        anim.speed = 0f;
        anim.Play(key, 0, Mathf.Clamp01(progress));
    }

    void PlayPose(string state, float blend)
    {
        int key = FindPose(state);
        if (key == 0) return;
        anim.speed = 1f;
        anim.CrossFadeInFixedTime(key, blend, 0);
    }

    void SetTrail(bool emitting)
    {
        if (weaponTrail != null) weaponTrail.emitting = emitting;
    }

    void Tint(Color color, float strength)
    {
        if (bodyMaterial != null) bodyMaterial.color = Color.Lerp(baseBody, color, strength);
        if (bladeMaterial != null) bladeMaterial.color = Color.Lerp(baseBlade, color, strength);
    }

    void OnDestroy()
    {
        if (bodyMaterial != null) Destroy(bodyMaterial);
        if (bladeMaterial != null) Destroy(bladeMaterial);
    }

    void RestoreColors()
    {
        if (bodyMaterial != null) bodyMaterial.color = baseBody;
        if (bladeMaterial != null) bladeMaterial.color = baseBlade;
    }
}
