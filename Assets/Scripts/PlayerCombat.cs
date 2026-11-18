// ============================================================
// PlayerCombat.cs — боєва логіка гравця:
//   • ПКМ        — парирування (суворе вікно 0.18 с)
//   • Пробіл     — стрибок
//   • ЛКМ у повітрі — перенаправлення блискавки
//   • ЛКМ (бос оглушений) — добивання (Execution)
//   • R          — швидкий рестарт сцени
// Усі таймінги виносяться у публічні поля — налаштовуй їх
// в інспекторі Unity, код змінювати не треба.
// ============================================================
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class PlayerCombat : MonoBehaviour
{
    [Header("Посилання (заповнюються автоматично)")]
    public BossAI boss;
    public FX fx;
    public PostureUI ui;
    public Animator anim;          // аніматор моделі (Mixamo), заповнюється білдером

    [Header("Баланс бойової системи")]
    [Tooltip("Вікно ідеального парирування, секунд (за ТЗ — 0.18)")]
    public float parryWindow = 0.18f;
    [Tooltip("Шкода від звичайного удару боса")]
    public int hitDamage = 25;
    [Tooltip("Електрична шкода, якщо не відбив блискавку")]
    public int lightningDamage = 40;
    [Tooltip("Максимальне здоров'я гравця")]
    public int maxHealth = 100;
    [Tooltip("Сила стрибка")]
    public float jumpForce = 6.2f;

    // --- службові поля (не налаштовувати) ---
    Rigidbody rb;
    Renderer rend;
    Color baseColor;
    int hp;
    float parryTimer;        // скільки ще діє вікно парирування
    float hurtFlashTimer;    // підсвітка червоним після влучання
    bool airAttackQueued;    // ЛКМ натиснута в повітрі (для блискавки)
    public bool alive = true;
    Vector3 baseScale;       // вихідний масштаб (для fake-анімацій)
    Coroutine punchRoutine;  // активна анімація стиснення/розтягу
    bool wasAirborne;        // щоб зловити момент приземлення

    // Модель має корінь "в стопах", тому земля ≈ y = 0
    bool Grounded => transform.position.y <= 0.08f;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        rend = GetComponentInChildren<Renderer>();   // модель: меш знаходиться у дітях (SkinnedMeshRenderer)
        baseColor = rend.material.color;
        baseScale = transform.localScale;
        hp = maxHealth;
        if (ui != null) ui.SetHP(hp, maxHealth);
        if (anim == null) anim = GetComponentInChildren<Animator>();
        if (anim != null) anim.CrossFade("Idle", 0.25f);
    }

    void Update()
    {
        // Швидкий рестарт працює завжди
        if (GameInput.RestartPressed)
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            return;
        }
        if (!alive) return;

        if (parryTimer > 0f) parryTimer -= Time.deltaTime;

        // Капсула стоїть на арені, коли її центр приблизно на висоті 1
        bool grounded = Grounded;

        // ПКМ — відкрити вікно парирування
        if (GameInput.ParryPressed)
        {
            parryTimer = parryWindow;
            if (anim != null)
            {
                anim.CrossFade("Parry", 0.05f);          // поза блоку
                StartCoroutine(BackToIdle(0.35f));        // швидке повернення в Idle
            }
        }

        // Пробіл — стрибок (тільки з землі)
        if (GameInput.JumpPressed && grounded)
        {
            rb.linearVelocity = Vector3.up * jumpForce;
            airAttackQueued = false;
            if (anim != null) anim.CrossFade("Jump", 0.05f);   // анімація стрибка
            ScalePunch(new Vector3(0.92f, 1.14f, 0.92f), 0.2f);   // розтяг вгору
        }

        // ЛКМ — добивання оглушеного боса, або повітряна контратака
        if (GameInput.AttackPressed)
        {
            if (boss != null && boss.stunned && !boss.dead)
                boss.Execute();
            else if (!grounded)
                airAttackQueued = true;
        }

        // Момент приземлення — коротке "плюх" стиснення
        if (grounded && wasAirborne)
        {
            wasAirborne = false;
            ScalePunch(new Vector3(1.10f, 0.85f, 1.10f), 0.22f);
        }
        else if (!grounded)
        {
            wasAirborne = true;
        }

        UpdateVisualColor();
    }

    // Бос вдарив звичайним ударом (викликає BossAI)
    public void ReceiveMeleeHit()
    {
        if (!alive) return;
        if (parryTimer > 0f)
        {
            // ІДЕАЛЬНЕ ПАРИРУВАННЯ: нуль шкоди + іскри + звук + Posture босу
            fx.MetalClank();
            Vector3 sparkPos = transform.position + transform.forward * 1.4f + Vector3.up * 1.2f;
            fx.Sparks(sparkPos);
            fx.HitStop(0.09f, 0.05f);                       // "замилення часу" — секрет Sekiro
            fx.AddShake(0.3f);                              // легка тряска камери
            ScalePunch(new Vector3(1.12f, 1.12f, 1.12f), 0.18f);
            boss.AddPosture(boss.parryPostureGain);

            // Числа, ударна хвиля та "пінч" зуму (juice)
            fx.DamageText("ПАРИРУВАННЯ!", transform.position + Vector3.up * 1.7f, Color.white, 40f);
            fx.DamageText("+" + boss.parryPostureGain.ToString("0"),
                          boss.transform.position + Vector3.up * 2.8f,
                          new Color(1f, 0.84f, 0.3f), 34f);
            fx.SpawnRing(transform.position + Vector3.down * 0.94f, new Color(1f, 0.84f, 0.3f), 2.4f, 0.35f);
            fx.PunchFOV(3f);
        }
        else
        {
            // Промах/запізніла блок — отримуємо шкоду
            TakeDamage(hitDamage, false);
        }
    }

    // Бос вдарив блискавкою. Повертає true, якщо гравець відбив її у повітрі.
    public bool ReceiveLightningHit()
    {
        if (!alive) return false;
        bool grounded = Grounded;
        if (!grounded && airAttackQueued)
        {
            airAttackQueued = false;
            if (anim != null) anim.CrossFade("Reverse", 0.05f);   // контратака руками
            return true;   // блискавка летить назад у боса
        }
        // Стояв на землі або не встиг натиснути ЛКМ — електрична шкода
        TakeDamage(lightningDamage, true);
        return false;
    }

    void TakeDamage(int amount, bool electric)
    {
        if (!alive) return;
        hp -= amount;
        hurtFlashTimer = 0.25f;
        if (ui != null) { ui.SetHP(hp, maxHealth); ui.FlashDamage(); }
        if (electric) fx.Zap(); else fx.Thud();
        fx.AddShake(0.5f);   // тряска при влучанні
        fx.DamageText("-" + amount, transform.position + Vector3.up * 1.5f,
                      electric ? new Color(0.35f, 0.8f, 1f) : new Color(1f, 0.35f, 0.3f), 36f);
        fx.PunchFOV(1.6f);
        if (anim != null)
        {
            anim.CrossFade("Flinch", 0.05f);          // здригнення від удару
            StartCoroutine(BackToIdle(0.55f));
        }
        if (hp <= 0) Die();
    }

    void Die()
    {
        alive = false;
        if (boss != null) boss.OnPlayerDefeated();
        if (ui != null) ui.ShowCenter("ПОРАЗКА\nНатисни R — заново", new Color(1f, 0.3f, 0.25f));
        if (anim != null) anim.CrossFade("Death", 0.1f);   // анімація смерті (падає на землю)
        else
        {
            // Запасний варіант без аніматора — повільне падіння капсули
            float yaw = transform.rotation.eulerAngles.y;
            StartCoroutine(FallRoutine(Quaternion.Euler(0f, yaw, -85f)));
        }
    }

    // Підсвітка капсули: біла під час вікна парирування, червона після влучання
    void UpdateVisualColor()
    {
        if (hurtFlashTimer > 0f)
        {
            hurtFlashTimer -= Time.deltaTime;
            rend.material.color = Color.Lerp(baseColor, Color.red, 0.75f);
        }
        else if (parryTimer > 0f)
        {
            float k = parryTimer / parryWindow;
            rend.material.color = Color.Lerp(baseColor, Color.white, k * 0.85f);
        }
        else
        {
            rend.material.color = baseColor;
        }
    }

    // Fake-анімація: короткий "пінч" масштабу (стиснення/розтяг з поверненням)
    void ScalePunch(Vector3 target, float dur)
    {
        if (punchRoutine != null) StopCoroutine(punchRoutine);
        punchRoutine = StartCoroutine(ScalePunchRoutine(target, dur));
    }

    IEnumerator ScalePunchRoutine(Vector3 target, float dur)
    {
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(0.01f, dur);
            transform.localScale = Vector3.LerpUnclamped(baseScale, target, Mathf.Sin(t * Mathf.PI));
            yield return null;
        }
        transform.localScale = baseScale;
        punchRoutine = null;
    }

    IEnumerator FallRoutine(Quaternion target)
    {
        Quaternion start = transform.rotation;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / 0.6f;
            transform.rotation = Quaternion.Slerp(start, target, t);
            yield return null;
        }
    }

    // Після короткої дії (парирування/флінч) повернутись в Idle
    IEnumerator BackToIdle(float delay)
    {
        yield return new WaitForSeconds(delay);
        if (alive && anim != null && Grounded) anim.CrossFade("Idle", 0.2f);
    }
}
