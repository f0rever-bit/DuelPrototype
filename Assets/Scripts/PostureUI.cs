using UnityEngine;
using UnityEngine.UI;

public class PostureUI : MonoBehaviour
{
    public Image postureFill;
    public Image hpFill;
    public Image damageFlash;
    public Text centerText;
    public Text hintText;

    Sprite fillSprite;
    Text postureLabel, hpLabel;
    string help;
    Color helpColor;
    float flashAlpha;

    void Awake()
    {
        fillSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));
        postureLabel = PrepareBar(postureFill);
        hpLabel = PrepareBar(hpFill);
        StyleLabel(postureLabel, 28);
        StyleLabel(hpLabel, 26);
        StyleLabel(hintText, 27);
        CreateModeLabel();
        if (hintText != null) hintText.rectTransform.anchoredPosition = new Vector2(0f, 23f);
        if (hintText != null)
        {
            help = "ПКМ — парирувати  ·  ПРОБІЛ — стрибнути  ·  Затисни й відпусти ЛКМ — відбій  ·  R — рестарт";
            helpColor = hintText.color;
            hintText.text = help;
        }
    }

    void CreateModeLabel()
    {
        if (hintText == null) return;

        var label = new GameObject("CombatMode", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        label.transform.SetParent(transform, false);
        var rect = label.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
        rect.sizeDelta = new Vector2(432f, 62f);
        rect.anchoredPosition = new Vector2(-26f, -16f);
        label.font = hintText.font;
        label.alignment = TextAnchor.UpperRight;
        label.raycastTarget = false;
        label.color = new Color(0.92f, 0.94f, 0.98f);
        label.text = (PlayerCombat.TrainingMode ? "ТРЕНУВАННЯ" : "ДУЕЛЬ") + "\nTab — змінити й почати заново";
        StyleLabel(label, 24);
    }

    static void StyleLabel(Text label, int size)
    {
        if (label == null) return;
        label.fontSize = size;
        label.fontStyle = FontStyle.Bold;
        var outline = label.GetComponent<Outline>();
        if (outline == null) outline = label.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.03f, 0.04f, 0.06f, 0.9f);
        outline.effectDistance = new Vector2(1.7f, -1.7f);
    }

    Text PrepareBar(Image bar)
    {
        if (bar == null) return null;
        if (bar.sprite == null) bar.sprite = fillSprite;
        return bar.transform.parent.GetComponentInChildren<Text>();
    }

    void OnDestroy()
    {
        Destroy(fillSprite);
    }

    public void SetPosture(float normalized, bool recovering = false)
    {
        normalized = Mathf.Clamp01(normalized);
        if (postureFill != null)
        {
            postureFill.fillAmount = normalized;
            postureFill.color = normalized >= 1f
                ? new Color(1f, 0.84f, 0.25f)
                : recovering ? new Color(0.85f, 0.52f, 0.28f) : new Color(1f, 0.55f, 0.10f);
        }
        if (postureLabel != null)
        {
            string label = recovering ? "БОС ВІДНОВЛЮЄТЬСЯ" : "POSTURE БОСА";
            postureLabel.text = $"{label}  {Mathf.RoundToInt(normalized * 100f)}%";
        }
    }

    public void SetHP(int current, int max)
    {
        if (hpFill != null) hpFill.fillAmount = Mathf.Clamp01(current / (float)Mathf.Max(1, max));
        if (hpLabel != null) hpLabel.text = $"HP  {current} / {max}";
    }

    public void SetCombatCue(string message, Color color)
    {
        if (hintText == null) return;
        hintText.text = message;
        hintText.color = color;
    }

    public void ClearCombatCue() => SetCombatCue(help, helpColor);

    public void FlashDamage()
    {
        flashAlpha = 0.40f;
        UpdateFlash();
    }

    public void ShowCenter(string message, Color color)
    {
        if (centerText == null) return;
        centerText.text = message;
        centerText.color = color;
    }

    public void HideCenter()
    {
        if (centerText != null) centerText.text = "";
    }

    void Update()
    {
        if (flashAlpha <= 0f) return;
        flashAlpha = Mathf.Max(0f, flashAlpha - Time.unscaledDeltaTime * 1.6f);
        UpdateFlash();
    }

    void UpdateFlash()
    {
        if (damageFlash != null)
            damageFlash.color = new Color(0.8f, 0.05f, 0.05f, flashAlpha);
    }
}
