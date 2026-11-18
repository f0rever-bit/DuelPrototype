// ============================================================
// PostureUI.cs — інтерфейс: шкала Posture боса, HP гравця,
// спалах червоним при отриманні шкоди, повідомлення в центрі.
// Всі елементи створюються автоматично скриптом DuelSceneBuilder.
// ============================================================
using UnityEngine;
using UnityEngine.UI;

public class PostureUI : MonoBehaviour
{
    [Header("Посилання (заповнюються автоматично)")]
    public Image postureFill;    // оранжева шкала зламу боса
    public Image hpFill;         // зелена шкала здоров'я гравця
    public Image damageFlash;    // червоний спалах на весь екран
    public Text centerText;      // великий текст у центрі (перемога/поразка)
    public Text hintText;        // підказка з керуванням знизу

    float flashAlpha;

    // Оновити шкалу Posture (від 0 до 1). На 100% стає золотою.
    public void SetPosture(float normalized)
    {
        normalized = Mathf.Clamp01(normalized);
        postureFill.fillAmount = normalized;
        postureFill.color = normalized >= 0.999f
            ? new Color(1f, 0.84f, 0.25f)      // золото — бос оглушений
            : new Color(1f, 0.55f, 0.10f);     // оранжевий — накопичується
    }

    // Оновити здоров'я гравця
    public void SetHP(int current, int max)
    {
        hpFill.fillAmount = Mathf.Clamp01(current / (float)max);
    }

    // Короткий червоний спалах екрана (гравець отримав шкоду)
    public void FlashDamage()
    {
        flashAlpha = 0.45f;
    }

    // Показати повідомлення по центру екрана
    public void ShowCenter(string message, Color color)
    {
        centerText.text = message;
        centerText.color = color;
    }

    // Сховати центр message
    public void HideCenter()
    {
        centerText.text = "";
    }

    void Update()
    {
        // Плавне згасання червоного спалаху
        if (flashAlpha > 0f)
        {
            flashAlpha = Mathf.Max(0f, flashAlpha - Time.deltaTime * 1.4f);
            damageFlash.color = new Color(0.8f, 0.05f, 0.05f, flashAlpha);
        }
    }
}
