// ============================================================
// BossAI.cs — штучний інтелект боса:
//   • Цикл: 3 швидкі удари → важка грозова атака (блискавка)
//   • Перед кожним ударом — телеграф (підсвітка, щоб зчитати ритм)
//   • Posture (шкала зламу): парирування +25%, відбита блискавка +45%
//   • 100% Posture → оглушення (Stagger) → гравець добиває ЛКМ
//   • Якщо не добити за stunDuration секунд — бос відновлюється
// Усі таймінги налаштовуються в інспекторі.
// ============================================================
using System.Collections;
using UnityEngine;

public class BossAI : MonoBehaviour
{
    [Header("Посилання (заповнюються автоматично)")]
    public PlayerCombat player;
    public PostureUI ui;
    public FX fx;
    public Transform weaponPivot;     // вісь "зброї" (куба)
    public Renderer weaponRenderer;   // колір зброї (телеграфи)
    public Renderer bossRenderer;     // колір тіла боса
    public TrailRenderer weaponTrail; // слід за замахом (juice)
    public Animator anim;             // аніматор моделі (Mixamo), заповнюється білдером

    [Header("Posture (шкала зламу)")]
    [Tooltip("Скільки Posture дає одне парирування (за ТЗ ~25%)")]
    public float parryPostureGain = 25f;
    [Tooltip("Скільки Posture дає відбита блискавка (за ТЗ 40–50%)")]
    public float lightningPostureGain = 45f;
    [Tooltip("Posture, що залишається, якщо не встиг добити")]
    public float postureRecoverValue = 50f;

    [Header("Таймінги атак")]
    [Tooltip("Скільки секунд ПУЛЬСУЄ червоний телеграф перед замахом (удар долітає через telegraphTime + swingTime)")]
    public float telegraphTime = 0.8f;
    [Tooltip("Тривалість останнього ривка-удару")]
    public float swingTime = 0.2f;
    [Tooltip("Білий спалах безпосередньо перед ударом (Sekiro-стиль). Саме в нього потрібно тиснути ПКМ — це останні частки секунди перед влучанням")]
    public float parryFlashTime = 0.28f;
    [Tooltip("Пауза між звичайними ударами")]
    public float attackCooldown = 1.6f;
    [Tooltip("Телеграф перед блискавкою (за ТЗ 0.5–0.8 с)")]
    public float lightningTelegraphTime = 1.2f;
    [Tooltip("Скільки секунд блискавка летить до землі")]
    public float beamWindup = 0.35f;
    [Tooltip("Скільки секунд бос стоїть оглушений")]
    public float stunDuration = 5f;

    [Header("Рух і дистанції")]
    [Tooltip("На якій відстані бос зупиняється перед гравцем")]
    public float standDistance = 2.9f;
    [Tooltip("Швидкість руху боса")]
    public float moveSpeed = 3f;

    [Header("Кольори телеграфів")]
    public Color attackTelegraphColor = new Color(1f, 0.2f, 0.15f);  // червоний
    public Color lightningColor = new Color(0.35f, 0.80f, 1f);       // синій
    public Color stunColor = new Color(1f, 0.84f, 0.3f);             // золото

    [Header("Криві анімацій (easing)")]
    [Tooltip("Крива замаху/удару — різкий старт, м'який фініш")]
    public AnimationCurve strikeEase;
    [Tooltip("Крива повернення у вихідну позу")]
    public AnimationCurve returnEase;

    // --- стан (не налаштовувати) ---
    public bool stunned;
    public bool dead;
    public bool playerAlive = true;
    float posture;
    Coroutine battleRoutine;
    Coroutine stunRoutine;
    Color baseBossColor, baseWeaponColor;
    Vector3 baseScale;

    void Start()
    {
        baseBossColor = bossRenderer.material.color;
        baseWeaponColor = weaponRenderer.material.color;
        baseScale = transform.localScale;
        if (strikeEase == null || strikeEase.length == 0) strikeEase = MakeEaseOut();
        if (returnEase == null || returnEase.length == 0) returnEase = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        if (anim == null) anim = GetComponentInChildren<Animator>();
        if (anim != null) anim.CrossFade("Idle", 0.3f);
        if (ui != null) ui.SetPosture(0f);
        battleRoutine = StartCoroutine(BattleLoop());
    }

    void Update()
    {
        if (dead) return;
        // Під час оглушення бос пульсує золотом
        if (stunned)
        {
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 9f);
            bossRenderer.material.color = stunColor * pulse;
        }
    }

    bool CanContinue() => !dead && playerAlive && !stunned;

    // ------- Головний цикл бою -------
    IEnumerator BattleLoop()
    {
        yield return new WaitForSeconds(1f);   // стартова пауза
        while (CanContinue())
        {
            // Три швидкі звичайні удари
            for (int i = 0; i < 3; i++)
            {
                yield return NormalAttack(i);
                if (!CanContinue()) yield break;
                yield return new WaitForSeconds(attackCooldown);
                if (!CanContinue()) yield break;
            }
            // Важка грозова атака
            yield return LightningAttack();
            if (!CanContinue()) yield break;
            yield return new WaitForSeconds(1.4f);
        }
    }

    // Підійти до гравця на потрібну дистанцію
    IEnumerator Approach()
    {
        float stepDist = 0f;
        Vector3 lastPos = transform.position;
        bool walking = false;
        while (CanContinue())
        {
            Vector3 toPlayer = player.transform.position - transform.position;
            toPlayer.y = 0f;
            if (toPlayer.magnitude <= standDistance) break;
            if (!walking)
            {
                walking = true;
                if (anim != null) anim.CrossFade("Walk", 0.25f);
            }
            transform.position += toPlayer.normalized * moveSpeed * Time.deltaTime;
            transform.position = new Vector3(transform.position.x, 0f, transform.position.z);

            // Пил з-під ніг, поки бос крокує до гравця
            stepDist += Vector3.Distance(lastPos, transform.position);
            lastPos = transform.position;
            if (stepDist >= 1.3f)
            {
                stepDist = 0f;
                fx.SmallDust(transform.position + Vector3.down * 0.05f);
            }
            yield return null;
        }
        if (walking && anim != null) anim.CrossFade("Idle", 0.2f);
    }

    // ------- Звичайний удар: пульсуючий телеграф → замах → удар -------
    IEnumerator NormalAttack(int idx)
    {
        yield return Approach();
        if (!CanContinue()) yield break;

        // Анімація замаху стартує разом із телеграфом
        // (три різні удари, щоб бій не виглядав механічним)
        string attackState = (idx % 3 == 0) ? "Slash1" : (idx % 3 == 1) ? "Slash2" : "Spin";
        if (anim != null) anim.CrossFade(attackState, 0.1f);

        // ТЕЛЕГРАФ у дві фази (як у Sekiro):
        //  ФАЗА 1 — червоний пульс (повідомий, 4 Гц): "приготуйся"
        //  ФАЗА 2 — БІЛИЙ СПАЛАХ (останні parryFlashTime секунд ДО влучання):
        //           "ТИСНИ ПКМ ЗАРАЗ". Білий тримається крізь весь ривок.
        //  Червоне кільце на підлозі розширюється рівно до моменту удару.
        weaponRenderer.material.color = attackTelegraphColor;
        if (fx != null) fx.SpawnRing(transform.position + Vector3.down * 0.05f, attackTelegraphColor, 2.6f, telegraphTime + swingTime);

        // Моментом удару є кінець ривка: telegraphTime + swingTime
        float flashStart = Mathf.Max(0f, telegraphTime + swingTime - parryFlashTime);

        float t = 0f;
        while (t < telegraphTime)
        {
            if (t < flashStart)
            {
                // ФАЗА 1: червоний повільний пульс
                float pulse = 0.45f + 0.4f * Mathf.PingPong(t * 4f, 1f); // 0.45..0.85, ~2 Гц
                bossRenderer.material.color = Color.Lerp(baseBossColor, attackTelegraphColor, pulse);
                weaponRenderer.material.color = Color.Lerp(baseWeaponColor, attackTelegraphColor, 0.65f + 0.3f * Mathf.PingPong(t * 4f, 1f));
            }
            else
            {
                // ФАЗА 2: білий спалах — візуальна підказка для парирування
                float k = Mathf.SmoothStep(0.15f, 1f, (t - flashStart) / Mathf.Max(0.01f, telegraphTime - flashStart));
                bossRenderer.material.color = Color.Lerp(baseBossColor, Color.white, k);
                weaponRenderer.material.color = Color.Lerp(baseWeaponColor, Color.white, k);
            }
            yield return null;
            t += Time.deltaTime;
        }
        if (!CanContinue()) { RestoreColors(); yield break; }

        // Білий тримається крізь весь ривок — після спалаху гравець не мусить гадати
        bossRenderer.material.color = Color.white;
        weaponRenderer.material.color = Color.white;

        // Останній ривок до гравця (з trail) — удар "пришитий" до кінця ривка,
        // тобто до моменту, коли меч у кліпі реально опускається
        if (weaponTrail != null) weaponTrail.emitting = true;
        Vector3 startPos = transform.position;
        Vector3 lungeEnd = startPos + ForwardToPlayer() * 0.55f;
        yield return TweenBody(startPos, lungeEnd, transform.localScale, transform.localScale, swingTime, strikeEase);
        if (CanContinue() && player != null) player.ReceiveMeleeHit();
        if (weaponTrail != null) weaponTrail.emitting = false;

        // Повернення на вихідну позицію + відновлення кольорів (і тіла, і меча!)
        RestoreColors();
        yield return TweenBody(lungeEnd, startPos, transform.localScale, transform.localScale, 0.3f, returnEase);
    }

    // ------- Блискавка: синій телеграф → промінь зверху на гравця -------
    IEnumerator LightningAttack()
    {
        yield return Approach();
        if (!CanContinue()) yield break;

        bossRenderer.material.color = lightningColor;
        weaponRenderer.material.color = lightningColor;

        // Анімація касту під час синього телеграфу
        if (anim != null) anim.CrossFade("CastSpell", 0.15f);
        yield return new WaitForSeconds(lightningTelegraphTime);
        if (!CanContinue()) { RestoreColors(); ResetScale(); yield break; }

        // Промінь б'є точно в поточну позицію гравця
        Vector3 ground = player.transform.position;
        ground.y = 0f;
        GameObject beam = fx.SpawnBeam(ground, beamWindup);

        yield return new WaitForSeconds(beamWindup * 0.8f);
        if (!CanContinue()) { RestoreColors(); ResetScale(); if (beam != null) fx.VanishBeam(beam, 0.1f); yield break; }

        // Блискавка торкається землі
        fx.GroundDust(ground);
        fx.AddShake(0.6f);
        fx.SpawnRing(ground, lightningColor, 3.6f, 0.45f);   // ударна хвиля по землі
        fx.PunchFOV(2.2f);

        bool reversed = player.ReceiveLightningHit();
        if (reversed)
        {
            // Блискавка летить назад у боса — велика шкода Posture
            fx.ReverseBeam(beam, transform.position + Vector3.up * 1.5f);
            fx.Zap();
            fx.AddShake(0.45f);
            fx.DamageText("+" + lightningPostureGain.ToString("0") + " ПОСТУРА",
                          player.transform.position + Vector3.up * 2.2f, lightningColor, 36f);
            fx.PunchFOV(2.5f);
            AddPosture(lightningPostureGain);
        }
        else
        {
            fx.VanishBeam(beam, 0.3f);
        }

        // Випрямлення назад
        RestoreColors();
        if (anim != null) anim.CrossFade("Idle", 0.25f);
    }

    void RestoreColors()
    {
        bossRenderer.material.color = baseBossColor;
        weaponRenderer.material.color = baseWeaponColor;
    }

    // Напрямок до гравця по горизонталі
    Vector3 ForwardToPlayer()
    {
        Vector3 d = player.transform.position - transform.position;
        d.y = 0f;
        return d.normalized;
    }

    // Одночасний рух позиції та масштабу (випад з розтягом)
    IEnumerator TweenBody(Vector3 fromPos, Vector3 toPos, Vector3 fromScale, Vector3 toScale, float duration, AnimationCurve ease = null)
    {
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(0.01f, duration);
            float k = ApplyEase(Mathf.Min(t, 1f), ease);
            transform.position = Vector3.Lerp(fromPos, toPos, k);
            transform.localScale = Vector3.Lerp(fromScale, toScale, k);
            yield return null;
        }
        transform.position = toPos;
        transform.localScale = toScale;
    }

    // Застосувати криву easing до прогресу 0..1 (без кривої — лінійно)
    static float ApplyEase(float k, AnimationCurve ease)
    {
        return (ease != null && ease.length > 0) ? ease.Evaluate(k) : k;
    }

    // Крива "різкий старт, м'який фініш" для ударів
    static AnimationCurve MakeEaseOut()
    {
        return new AnimationCurve(
            new Keyframe(0f, 0f),
            new Keyframe(0.3f, 0.85f),
            new Keyframe(1f, 1f));
    }

    void ResetScale()
    {
        transform.localScale = baseScale;
    }

    // ------- Posture та оглушення -------
    public void AddPosture(float amount)
    {
        if (dead) return;
        posture = Mathf.Clamp(posture + amount, 0f, postureMax());
        if (ui != null) ui.SetPosture(posture / postureMax());
        if (posture >= postureMax()) TriggerStun();
    }

    float postureMax() { return 100f; }

    void TriggerStun()
    {
        if (stunned || dead) return;
        stunned = true;
        if (weaponTrail != null) weaponTrail.emitting = false;
        ResetScale();
        if (anim != null) anim.CrossFade("Stagger", 0.15f);   // сгорблена поза оглушення
        if (battleRoutine != null) StopCoroutine(battleRoutine);
        stunRoutine = StartCoroutine(StunTimer());
        if (ui != null) ui.ShowCenter("ОГЛУШЕННЯ!\nДобий боса — ЛКМ", stunColor);
    }

    IEnumerator StunTimer()
    {
        yield return new WaitForSeconds(stunDuration);
        if (dead) yield break;
        stunned = false;
        posture = postureRecoverValue;
        if (ui != null) { ui.SetPosture(posture / postureMax()); ui.HideCenter(); }
        RestoreColors();
        if (anim != null) anim.CrossFade("Idle", 0.25f);
        battleRoutine = StartCoroutine(BattleLoop());
    }

    // Фінальний удар гравця (ЛКМ під час оглушення)
    public void Execute()
    {
        if (!stunned || dead) return;
        dead = true;
        if (weaponTrail != null) weaponTrail.emitting = false;
        ResetScale();
        fx.AddShake(0.7f);
        fx.HitStop(0.45f, 0.08f);   // довге кінематографічне слоу-мо на добиванні
        fx.PunchFOV(4.5f);
        fx.SpawnRing(transform.position + Vector3.down * 1.45f, stunColor, 4.5f, 0.6f);
        fx.DamageText("ДОБИТО!", transform.position + Vector3.up * 3.2f, stunColor, 46f);
        if (ui != null) ui.ShowCenter("ПЕРЕМОГА!\nНатисни R — заново", new Color(0.4f, 1f, 0.5f));
        RestoreColors();
        bossRenderer.material.color = new Color(0.25f, 0.2f, 0.2f);
        if (anim != null) anim.CrossFade("Death", 0.1f);   // анімація смерті (падає на землю)
        else StartCoroutine(FallRoutine());
    }

    IEnumerator FallRoutine()
    {
        Quaternion start = transform.rotation;
        Quaternion target = Quaternion.Euler(0f, -90f, -80f);
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / 0.7f;
            transform.rotation = Quaternion.Slerp(start, target, t);
            yield return null;
        }
    }

    // Гравець загинув — боївський цикл зупиняється
    public void OnPlayerDefeated()
    {
        playerAlive = false;
    }
}
