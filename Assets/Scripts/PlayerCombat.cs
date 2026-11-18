using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
public class PlayerCombat : MonoBehaviour
{
    public static bool TrainingMode { get; private set; } = true;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void DefaultMode() => TrainingMode = true;

    [Header("Посилання")]
    public BossAI boss;
    public FX fx;
    public PostureUI ui;
    public Animator anim;

    [Header("Баланс")]
    [Min(0.01f)] public float parryWindow = 0.18f;
    [Min(0)] public int hitDamage = 25;
    [Min(0)] public int lightningDamage = 40;
    [Min(1)] public int maxHealth = 100;
    [Min(0.1f)] public float jumpForce = 6.2f;

    public bool alive { get; private set; } = true;
    public bool HasLightning { get; private set; }
    public bool IsThrowingLightning { get; private set; }
    public int Health { get; private set; }
    public bool IsAirborne => !Grounded;

    Rigidbody body;
    Renderer mesh;
    Material bodyMaterial;
    Color bodyColor;
    Transform weaponGrip, blade;
    GameObject bladeCharge;
    Quaternion gripRest, gripContact;
    float gripReleaseAt = float.NegativeInfinity;
    bool wasAirborne;
    bool poseNeedsIdle;
    bool executing;
    bool groundAttacking;
    bool groundSlashCanParry;
    bool groundSlashParried;
    float slashParryPressedAt = float.NegativeInfinity;
    float poseEndsAt;
    float parryPressedAt = float.NegativeInfinity;
    float hurtUntil;
    float arenaHeight;

    const float GroundTolerance = 0.045f;
    bool ParryActive => Time.time - parryPressedAt <= parryWindow;
    bool Grounded => body.position.y <= arenaHeight + GroundTolerance && body.linearVelocity.y <= 0.1f;

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        body.constraints = RigidbodyConstraints.FreezeRotation |
                           RigidbodyConstraints.FreezePositionX | RigidbodyConstraints.FreezePositionZ;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        arenaHeight = body.position.y;
        mesh = GetComponentInChildren<SkinnedMeshRenderer>();
        if (mesh == null) mesh = GetComponentInChildren<Renderer>();
        if (mesh != null)
        {
            bodyMaterial = mesh.material;
            bodyColor = bodyMaterial.color;
        }

        if (anim == null) anim = GetComponentInChildren<Animator>();
        if (anim != null)
        {
            anim.applyRootMotion = false;
            if (anim.avatar != null && anim.isHuman)
                weaponGrip = anim.GetBoneTransform(HumanBodyBones.RightHand)?.Find("WeaponPivot");
            if (weaponGrip != null)
            {
                gripRest = weaponGrip.localRotation;
                blade = weaponGrip.Find("Weapon");
            }
        }
        Health = maxHealth;
    }

    void Start()
    {
        ui?.SetHP(Health, maxHealth);
        PlayPose("Idle", 0.08f);
    }

    void Update()
    {
        bool switchMode = GameInput.SwitchModePressed;
        if (switchMode || GameInput.RestartPressed)
        {
            Scene active = SceneManager.GetActiveScene();
            if (active.buildIndex >= 0)
            {
                if (switchMode) TrainingMode = !TrainingMode;
                SceneManager.LoadScene(active.buildIndex);
            }
            return;
        }

        if (!alive || executing || (boss != null && boss.dead)) return;
        if (groundAttacking)
        {
            if (GameInput.ParryPressed)
            {
                if (groundSlashCanParry)
                {
                    groundSlashParried = true;
                    BeginParry(Time.time);
                }
                else
                {
                    slashParryPressedAt = Time.time;
                }
            }
            if (Grounded && GameInput.AttackPressed) boss?.TryQueueCounter(ParryActive);
            return;
        }

        if (Grounded && wasAirborne)
        {
            wasAirborne = false;
            fx?.SmallDust(transform.position);
            if (HasLightning)
            {
                fx?.ElectricBurst(transform.position + Vector3.up * 0.45f);
                ClearLightningCharge();
                boss?.LoseLightning();
                TakeDamage(lightningDamage, true);
                if (!alive) return;
            }
        }

        if (poseNeedsIdle && Grounded && Time.time >= poseEndsAt)
            PlayPose("Idle", 0.12f);

        if (GameInput.JumpPressed && Grounded)
        {
            body.linearVelocity = Vector3.up * jumpForce;
            wasAirborne = true;
            PlayPose("Jump", 0.05f, 0.2f);
        }

        if (GameInput.ParryPressed) BeginParry(Time.time);

        if (HasLightning && !Grounded && GameInput.AttackReleased)
            StartCoroutine(ThrowLightning());
        else if (Grounded && boss != null && (GameInput.AttackPressed || boss.HasQueuedCounterReady))
        {
            if (boss.TryBeginExecution())
                StartCoroutine(Execute());
            else
            {
                var attack = boss.BeginGroundAttack(ParryActive);
                if (attack != BossAI.GroundAttack.Unavailable)
                    StartCoroutine(GroundSlash(attack));
            }
        }

        if (bodyMaterial != null)
        {
            Color cue = HasLightning ? FX.LightningBlue : Color.white;
            float strength = HasLightning ? 0.85f : Mathf.Clamp01(1f - (Time.time - parryPressedAt) / parryWindow);
            bodyMaterial.color = Time.time < hurtUntil
                ? Color.Lerp(bodyColor, Color.red, 0.75f)
                : Color.Lerp(bodyColor, cue, strength * 0.85f);
        }
    }

    void BeginParry(float pressedAt)
    {
        parryPressedAt = pressedAt;
        if (Grounded) PlayPose("Parry", 0.04f, 0.36f);
    }

    public bool ReceiveMeleeHit(Transform strikingBlade = null)
    {
        if (!alive) return false;

        bool parried = ParryActive;
        parryPressedAt = float.NegativeInfinity;
        if (!parried)
        {
            TakeDamage(hitDamage, false);
            return false;
        }

        Vector3 clash = Vector3.Lerp(transform.position, boss.transform.position, 0.48f) + Vector3.up * 1.25f;
        bool bladesMeet = TryMeetBlade(strikingBlade, out Vector3 contact, out Vector3 sparkDirection);
        if (fx != null)
        {
            if (bladesMeet)
            {
                fx.BladeClash(contact, sparkDirection);
            }
            else
            {
                fx.MetalClank();
                fx.Sparks(clash);
            }

            fx.HitStop(bladesMeet ? 0.095f : 0.075f, 0.08f);
            fx.AddShake(bladesMeet ? 0.34f : 0.27f);
            fx.PunchFOV(2.2f);
            Vector3 cuePosition = transform.position + Vector3.up * (bladesMeet ? 2.7f : 2f);
            fx.DamageText("ПАРИРУВАННЯ!", cuePosition, Color.white, bladesMeet ? 18f : 36f);
            fx.SpawnRing(transform.position, new Color(1f, 0.84f, 0.3f), 2.4f, 0.35f);
        }
        boss.AddPosture(boss.parryPostureGain);
        return true;
    }

    bool TryMeetBlade(Transform strikingBlade, out Vector3 contact, out Vector3 sparks)
    {
        contact = Vector3.zero;
        sparks = Vector3.up;
        int guard = PoseKey("Parry");
        if (strikingBlade == null || weaponGrip == null || guard == 0) return false;

        anim.Play(guard, 0, 0.32f);
        anim.Update(0f);
        poseNeedsIdle = true;
        poseEndsAt = Time.time + 0.25f;

        // Контакт ближче до гарди боса, щоб клинок гравця міг дотягнутися зі стійки.
        contact = strikingBlade.TransformPoint(new Vector3(0f, 0f, -0.38f));
        Vector3 guardDirection = contact - weaponGrip.position;
        if (blade == null) return false;

        float reach = Vector3.Distance(weaponGrip.position, blade.TransformPoint(Vector3.forward * 0.5f));
        if (guardDirection.sqrMagnitude > reach * reach || guardDirection.sqrMagnitude < 0.01f) return false;

        weaponGrip.rotation = Quaternion.FromToRotation(weaponGrip.forward, guardDirection) * weaponGrip.rotation;
        gripContact = weaponGrip.localRotation;
        gripReleaseAt = Time.time + 0.028f;
        sparks = (Vector3.ProjectOnPlane(strikingBlade.forward, Vector3.up) + Vector3.up * 0.85f).normalized;
        return true;
    }

    void LateUpdate()
    {
        if (weaponGrip == null || float.IsNegativeInfinity(gripReleaseAt)) return;

        float recoil = Mathf.Clamp01((Time.time - gripReleaseAt) / 0.14f);
        weaponGrip.localRotation = Quaternion.Slerp(gripContact, gripRest, recoil);
        if (recoil >= 1f) gripReleaseAt = float.NegativeInfinity;
    }

    public bool CatchLightning()
    {
        if (!alive) return false;
        if (Grounded || !GameInput.AttackHeld)
        {
            TakeDamage(lightningDamage, true);
            return false;
        }

        HasLightning = true;
        PlayPose("Parry", 0.05f, 0.35f, 0.12f);
        if (fx != null)
        {
            bladeCharge = fx.SpawnBladeCharge(blade);
            fx.ElectricBurst(blade != null ? blade.position : transform.position + Vector3.up);
        }
        return true;
    }

    IEnumerator ThrowLightning()
    {
        HasLightning = false;
        IsThrowingLightning = true;
        poseNeedsIdle = false;
        boss?.BeginLightningThrow();

        // У цьому кадрі клинок спрямований уперед після короткого замаху.
        const float launchFrame = 0.22f;
        float windup = 0.105f;
        float fallSpeed = -body.linearVelocity.y;
        if (fallSpeed > 0.1f)
        {
            float heightAboveGround = body.position.y - arenaHeight - GroundTolerance;
            windup = Mathf.Clamp(heightAboveGround / fallSpeed - Time.fixedDeltaTime, 0f, windup);
        }
        int pose = PoseKey("Reverse");
        if (pose != 0) anim.speed = 0f;
        float start = Time.time;
        while (Time.time < start + windup)
        {
            float t = Mathf.Clamp01((Time.time - start) / windup);
            if (pose != 0) anim.Play(pose, 0, Mathf.Lerp(0.14f, launchFrame, t));
            yield return null;
        }
        if (pose != 0)
        {
            anim.Play(pose, 0, launchFrame);
            anim.Update(0f);
            anim.speed = 1f;
            poseNeedsIdle = true;
            poseEndsAt = Time.time + 0.28f;
        }

        Vector3 origin = blade != null ? blade.TransformPoint(Vector3.forward * 0.5f) : transform.position + Vector3.up;
        Vector3 direction = blade != null ? blade.forward : transform.forward;
        ClearLightningCharge();
        IsThrowingLightning = false;
        if (alive) boss?.ReverseLightning(origin, direction);
    }

    void ClearLightningCharge()
    {
        HasLightning = false;
        if (bladeCharge != null) Destroy(bladeCharge);
        bladeCharge = null;
    }

    IEnumerator GroundSlash(BossAI.GroundAttack attack)
    {
        groundAttacking = true;
        groundSlashCanParry = false;
        groundSlashParried = false;
        slashParryPressedAt = float.NegativeInfinity;
        poseNeedsIdle = false;
        parryPressedAt = float.NegativeInfinity;
        int hpAtStart = Health;
        bool counter = attack == BossAI.GroundAttack.Counter;
        int pose = PoseKey("Execute");
        if (pose != 0) anim.speed = 0f;

        Vector3 origin = body.position;
        Vector3 toBoss = boss.transform.position - origin;
        toBoss.y = 0f;
        float advance = counter ? Mathf.Max(0f, toBoss.magnitude - 1.72f) : 0.48f;
        Vector3 strikePosition = origin + toBoss.normalized * advance;
        float windup = counter ? 0.24f : 0.14f;
        float start = Time.time;
        while (Health == hpAtStart && Time.time < start + windup)
        {
            float t = Mathf.Clamp01((Time.time - start) / windup);
            if (pose != 0) anim.Play(pose, 0, Mathf.Lerp(0.12f, 0.5f, t));
            body.position = Vector3.Lerp(origin, strikePosition, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }

        if (Health == hpAtStart)
        {
            body.position = strikePosition;
            if (pose != 0)
            {
                anim.Play(pose, 0, 0.5f);
                anim.Update(0f);
                anim.speed = 1f;
            }
            Vector3 tip = blade != null ? blade.TransformPoint(Vector3.forward * 0.5f) : transform.position + Vector3.up;
            boss.ResolveGroundAttack(attack, tip);
            if (!counter) PlayPose("Flinch", 0.06f, 0.29f, 0.12f);

            groundSlashCanParry = true;
            if (Time.time - slashParryPressedAt <= parryWindow)
            {
                groundSlashParried = true;
                BeginParry(slashParryPressedAt);
            }

            float returnAt = Time.time;
            const float returnTime = 0.24f;
            while (Health == hpAtStart && Time.time < returnAt + returnTime)
            {
                float t = Mathf.Clamp01((Time.time - returnAt) / returnTime);
                body.position = Vector3.Lerp(strikePosition, origin, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
        }

        body.position = new Vector3(origin.x, body.position.y, origin.z);
        if (Health == hpAtStart && !groundSlashParried) PlayPose("Idle", 0.14f);
        if (counter) boss.EndCounter();
        groundAttacking = false;
    }

    IEnumerator Execute()
    {
        executing = true;
        if (bodyMaterial != null) bodyMaterial.color = bodyColor;
        int key = PoseKey("Execute");
        bool canAnimate = key != 0;
        if (canAnimate)
        {
            anim.speed = 0f;
            anim.Play(key, 0, 0f);
        }

        Vector3 from = body.position;
        Vector3 direction = boss.transform.position - from;
        direction.y = 0f;
        Vector3 to = from + direction.normalized * Mathf.Max(0f, direction.magnitude - 1.65f);
        float start = Time.time;
        const float impactDelay = 0.38f;
        while (Time.time < start + impactDelay)
        {
            float phase = (Time.time - start) / impactDelay;
            if (canAnimate) anim.Play(key, 0, phase * 0.5f);
            body.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, phase));
            yield return null;
        }
        body.position = to;
        if (canAnimate)
        {
            anim.Play(key, 0, 0.5f);
            anim.speed = 1f;
        }
        boss.FinishExecution();
        yield return new WaitForSeconds(0.55f);
        PlayPose("Idle", 0.16f);
    }

    void TakeDamage(int amount, bool electric)
    {
        Health = Mathf.Max(0, Health - amount);
        hurtUntil = Time.time + 0.25f;
        ui?.SetHP(Health, maxHealth);
        ui?.FlashDamage();
        if (fx != null)
        {
            if (electric) fx.Zap(); else fx.Thud();
            fx.AddShake(0.42f);
            fx.PunchFOV(1.4f);
            fx.DamageText("-" + amount, transform.position + Vector3.up * 1.7f,
                          electric ? FX.LightningBlue : new Color(1f, 0.35f, 0.3f), 34f);
        }

        if (Health > 0)
        {
            PlayPose("Flinch", 0.05f, 0.52f, 0.07f);
            return;
        }

        alive = false;
        ClearLightningCharge();
        if (bodyMaterial != null) bodyMaterial.color = bodyColor;
        boss?.OnPlayerDefeated();
        ui?.ShowCenter("ПОРАЗКА\nНатисни R — заново", new Color(1f, 0.3f, 0.25f));
        PlayPose("Death", 0.1f);
    }

    int PoseKey(string state)
    {
        int key = Animator.StringToHash("Base Layer." + state);
        return anim != null && anim.runtimeAnimatorController != null && anim.HasState(0, key) ? key : 0;
    }

    void OnDestroy()
    {
        if (bodyMaterial != null) Destroy(bodyMaterial);
    }

    void PlayPose(string state, float blend, float duration = 0f, float offsetSeconds = 0f)
    {
        int key = PoseKey(state);
        if (key == 0) return;
        anim.speed = 1f;
        anim.CrossFadeInFixedTime(key, blend, 0, offsetSeconds);
        poseNeedsIdle = duration > 0f;
        poseEndsAt = Time.time + duration;
    }
}
