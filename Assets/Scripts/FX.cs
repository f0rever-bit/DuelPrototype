// ============================================================
// FX.cs — візуальні та звукові ефекти БЕЗ жодних імпортових ассетів:
//   • Sparks()/ElectricBurst()/GroundDust() — справжні частинки
//   • SpawnBeam/Reverse — блискавка: промінь зверху та відбій у боса
//   • HitStop() — коротке "замилення часу" при парируванні (Sekiro-стиль)
//   • AddShake() — тряска камери
//   • MetalClank/Thud/Zap — звуки, синтезовані кодом при запуску
// ============================================================
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class FX : MonoBehaviour
{
    [Header("Звук")]
    [Range(0f, 1f)]
    public float volume = 0.8f;

    AudioSource clankSource;
    AudioSource thudSource;
    AudioSource zapSource;
    bool hitStopping;

    void Start()
    {
        Time.timeScale = 1f;   // страховка після рестарту сцени

        clankSource = gameObject.AddComponent<AudioSource>();
        thudSource = gameObject.AddComponent<AudioSource>();
        zapSource = gameObject.AddComponent<AudioSource>();
        clankSource.clip = MakeClank();
        thudSource.clip = MakeThud();
        zapSource.clip = MakeZap();
        foreach (var src in new[] { clankSource, thudSource, zapSource })
        {
            src.playOnAwake = false;
            src.spatialBlend = 0f;   // 2D-звук — чітко і просто
            src.volume = volume;
        }
    }

    public void MetalClank() { if (clankSource != null) clankSource.Play(); }
    public void Thud()       { if (thudSource != null) thudSource.Play(); }
    public void Zap()        { if (zapSource != null) zapSource.Play(); }

    // ---------- Hit-stop: коротке замилення часу ----------
    public void HitStop(float duration = 0.09f, float scale = 0.05f)
    {
        if (hitStopping) return;
        StartCoroutine(HitStopRoutine(duration, scale));
    }

    IEnumerator HitStopRoutine(float duration, float scale)
    {
        hitStopping = true;
        float previous = Time.timeScale;
        Time.timeScale = scale;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
        Time.timeScale = previous;
        hitStopping = false;
    }

    // ---------- Тряска камери ----------
    public void AddShake(float amount)
    {
        if (CameraShake.Instance != null) CameraShake.Instance.AddShake(amount);
    }

    // ---------- Короткий "пінч" зуму камери (ефект удару) ----------
    public void PunchFOV(float amount)
    {
        if (CameraShake.Instance != null) CameraShake.Instance.PunchFOV(amount);
    }

    // Пил з-під ніг боса під час руху
    public void SmallDust(Vector3 pos)
    {
        Burst(pos + Vector3.up * 0.1f, new Color(0.45f, 0.44f, 0.48f), new Color(0.3f, 0.3f, 0.34f), 6, 1.6f, 0.1f, 0.35f, 1.5f);
    }

    // ---------- Ударна хвиля-кільце на землі (слем блискавки, добивання) ----------
    public void SpawnRing(Vector3 pos, Color c, float maxDiameter, float duration)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(go.GetComponent<Collider>());
        go.name = "ShockRing";
        var r = go.GetComponent<Renderer>();
        var m = new Material(VertexColorShader());
        SetColor(m, c);
        r.material = m;
        go.transform.position = pos + new Vector3(0f, 0.06f, 0f);   // трохи над підлогою
        go.transform.localScale = new Vector3(maxDiameter * 0.25f, 0.05f, maxDiameter * 0.25f);
        StartCoroutine(RingRoutine(go, m, c, maxDiameter, duration));
    }

    IEnumerator RingRoutine(GameObject go, Material m, Color c, float maxDiameter, float duration)
    {
        float t = 0f;
        while (t < 1f && go != null)
        {
            t += Time.deltaTime / Mathf.Max(0.01f, duration);
            float k = Mathf.Min(t, 1f);
            float e = 1f - (1f - k) * (1f - k);                     // ease-out: швидко розлітається
            float d = Mathf.Lerp(maxDiameter * 0.25f, maxDiameter, e);
            go.transform.localScale = new Vector3(d, 0.05f, d);
            Color cc = c; cc.a = 1f - k;                            // і зникає
            SetColor(m, cc);
            yield return null;
        }
        if (go != null) Destroy(go);
    }

    // ---------- Іскри при парируванні ----------
    public void Sparks(Vector3 pos)
    {
        Burst(pos, new Color(1f, 0.85f, 0.35f), new Color(1f, 0.4f, 0.05f), 26, 5.5f, 0.09f, 0.35f, 0.5f);
        FlashLight(pos, new Color(1f, 0.8f, 0.3f), 7f, 7f, 0.25f);
    }

    // Електричний спалах (електрошок гравцю / влучання у боса)
    public void ElectricBurst(Vector3 pos)
    {
        Burst(pos, new Color(0.7f, 0.95f, 1f), new Color(0.2f, 0.6f, 1f), 30, 6.5f, 0.10f, 0.3f, 0f);
        FlashLight(pos, Color.cyan, 8f, 6f, 0.3f);
    }

    // Пил з-під землі, коли блискавка влучає в арену
    public void GroundDust(Vector3 pos)
    {
        Burst(pos + Vector3.up * 0.15f, new Color(0.55f, 0.55f, 0.62f), new Color(0.35f, 0.35f, 0.42f), 24, 5f, 0.14f, 0.5f, 0.5f);
        FlashLight(pos, new Color(0.6f, 0.8f, 1f), 9f, 5f, 0.25f);
    }

    // ---------- Універсальний вибух частинок ----------
    void Burst(Vector3 pos, Color c1, Color c2, int count, float speed, float size, float life, float gravity)
    {
        GameObject go = new GameObject("Burst");
        go.transform.position = pos;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 0.6f;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life * 1.3f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.6f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size * 1.4f);
        main.startColor = new ParticleSystem.MinMaxGradient(c1, c2);
        main.gravityModifier = new ParticleSystem.MinMaxCurve(gravity);
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var em = ps.emission;
        em.enabled = true;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.12f;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(fade);

        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        var m = new Material(VertexColorShader());
        SetColor(m, Color.white);
        renderer.material = m;

        Destroy(go, life + 0.8f);
        ps.Play();
    }

    // Швидкий спалах світла з затуханням
    void FlashLight(Vector3 pos, Color c, float range, float intensity, float life)
    {
        GameObject go = new GameObject("FlashLight");
        go.transform.position = pos;
        Light l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = c;
        l.range = range;
        l.intensity = intensity;
        l.shadows = LightShadows.None;
        StartCoroutine(FadeLight(go, intensity, life));
    }

    IEnumerator FadeLight(GameObject go, float startIntensity, float life)
    {
        float t = 0f;
        while (t < 1f && go != null)
        {
            t += Time.deltaTime / life;
            Light l = go.GetComponent<Light>();
            if (l != null) l.intensity = Mathf.Lerp(startIntensity, 0f, t);
            yield return null;
        }
        if (go != null) Destroy(go);
    }

    // ---------- Блискавка ----------
    // Промінь з'являється зверху над позицією гравця і б'є вниз.
    public GameObject SpawnBeam(Vector3 groundPos, float descendTime)
    {
        GameObject beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(beam.GetComponent<Collider>());
        beam.name = "LightningBeam";
        beam.transform.localScale = new Vector3(0.35f, 7f, 0.35f);
        beam.transform.position = groundPos + new Vector3(0f, 10f, 0f);  // низ променя на висоті ~3
        MakeBright(beam, new Color(0.6f, 0.95f, 1.3f));
        AddLight(beam, Color.cyan, 12f, 5f);
        StartCoroutine(StrikeDown(beam, groundPos, descendTime));
        return beam;
    }

    IEnumerator StrikeDown(GameObject beam, Vector3 groundPos, float dur)
    {
        Vector3 from = beam.transform.position;
        Vector3 to = groundPos + new Vector3(0f, 7f, 0f);   // центр так, щоб низ торкнувся землі
        float t = 0f;
        while (t < 1f && beam != null)
        {
            t += Time.deltaTime / Mathf.Max(0.01f, dur);
            beam.transform.position = Vector3.Lerp(from, to, t);
            yield return null;
        }
    }

    // Блискавка летить назад у боса
    public void ReverseBeam(GameObject beam, Vector3 bossPos)
    {
        if (beam == null) return;
        StartCoroutine(ReverseRoutine(beam, bossPos));
    }

    IEnumerator ReverseRoutine(GameObject beam, Vector3 bossPos)
    {
        Vector3 from = beam.transform.position;
        Vector3 startScale = beam.transform.localScale;
        float t = 0f;
        while (t < 1f && beam != null)
        {
            t += Time.deltaTime / 0.22f;
            beam.transform.position = Vector3.Lerp(from, bossPos, t);
            beam.transform.localScale = Vector3.Lerp(startScale, new Vector3(0.15f, 2.5f, 0.15f), t);
            yield return null;
        }
        ElectricBurst(bossPos);
        if (beam != null) Destroy(beam);
    }

    // Промінь просто зникає (гравця вдарило струмом)
    public void VanishBeam(GameObject beam, float delay)
    {
        if (beam == null) return;
        StartCoroutine(VanishRoutine(beam, delay));
    }

    IEnumerator VanishRoutine(GameObject beam, float delay)
    {
        yield return new WaitForSeconds(delay * 0.5f);
        if (beam != null) ElectricBurst(beam.transform.position - Vector3.up * 6f);
        float t = 0f;
        Vector3 startScale = beam.transform.localScale;
        while (t < 1f && beam != null)
        {
            t += Time.deltaTime / Mathf.Max(0.05f, delay * 0.5f);
            beam.transform.localScale = Vector3.Lerp(startScale, new Vector3(0.05f, startScale.y, 0.05f), t);
            yield return null;
        }
        if (beam != null) Destroy(beam);
    }

    // ---------- Числа шкоди, що вилітають над бійцями ----------
    Canvas popupCanvas;
    Camera mainCam;

    public void DamageText(string msg, Vector3 worldPos, Color color, float size = 34f)
    {
        EnsurePopupCanvas();
        if (mainCam == null) mainCam = Camera.main;
        if (mainCam == null || popupCanvas == null) return;

        GameObject go = new GameObject("FX_Popup", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(popupCanvas.transform, false);
        var rt = (RectTransform)go.transform;
        rt.sizeDelta = new Vector2(420f, 90f);

        Text t = go.GetComponent<Text>();
        t.font = GetFont();
        t.fontSize = Mathf.RoundToInt(size);
        t.fontStyle = FontStyle.Bold;
        t.color = color;
        t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        t.text = msg;

        // Чорна обводка — щоб текст читався на будь-якому фоні
        var outline = go.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
        outline.effectDistance = new Vector2(2.5f, -2.5f);

        var popup = go.AddComponent<DamagePopup>();
        popup.Init(rt, t, worldPos, color, mainCam);
    }

    void EnsurePopupCanvas()
    {
        if (popupCanvas != null) return;
        GameObject go = new GameObject("FX_PopupCanvas");
        popupCanvas = go.AddComponent<Canvas>();
        popupCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        popupCanvas.sortingOrder = 20;   // поверх основного UI
    }

    static Font GetFont()
    {
        Font f = null;
        try { f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { f = null; }
        if (f == null) f = Font.CreateDynamicFontFromOSFont("Arial", 20);
        return f;
    }

    // ---------- Синтез звуків ----------
    AudioClip MakeClip(string name, float duration, System.Func<float, float> sample)
    {
        int rate = 44100;
        int samples = Mathf.CeilToInt(duration * rate);
        float[] data = new float[samples];
        for (int i = 0; i < samples; i++)
            data[i] = Mathf.Clamp(sample(i / (float)rate), -1f, 1f);
        AudioClip clip = AudioClip.Create(name, samples, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    AudioClip MakeClank() => MakeClip("clank", 0.25f, t =>
    {
        float env = Mathf.Exp(-t * 28f);                                   // швидке згасання
        float noise = (Random.value * 2f - 1f) * Mathf.Exp(-t * 70f);      // шум удару
        return (0.55f * Mathf.Sin(2f * Mathf.PI * 1750f * t)
              + 0.35f * Mathf.Sin(2f * Mathf.PI * 2600f * t)
              + 0.7f * noise) * env;
    });

    AudioClip MakeThud() => MakeClip("thud", 0.3f, t =>
    {
        float env = Mathf.Exp(-t * 14f);
        float noise = (Random.value * 2f - 1f) * Mathf.Exp(-t * 40f);
        return (Mathf.Sin(2f * Mathf.PI * 90f * t) * 0.9f + 0.3f * noise) * env;
    });

    AudioClip MakeZap() => MakeClip("zap", 0.5f, t =>
    {
        float env = Mathf.Exp(-t * 5f);
        float tremolo = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 25f * t);   // "тремтіння" струму
        float noise = (Random.value * 2f - 1f);
        return (0.6f * noise + 0.5f * Mathf.Sin(2f * Mathf.PI * 55f * t)) * env * tremolo;
    });

    // ---------- Допоміжне ----------
    void AddLight(GameObject go, Color color, float range, float intensity)
    {
        Light l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.range = range;
        l.intensity = intensity;
        l.shadows = LightShadows.None;
    }

    void MakeBright(GameObject go, Color c)
    {
        var r = go.GetComponent<Renderer>();
        var m = new Material(PickShader());
        SetColor(m, c);
        r.material = m;
    }

    static Shader PickShader()
    {
        Shader s = Shader.Find("Universal Render Pipeline/Unlit");
        if (s == null) s = Shader.Find("Unlit/Color");
        return s;
    }

    // Шейдер, що підтримує кольори вершин (для частинок і trail)
    public static Shader VertexColorShader()
    {
        Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (s == null) s = Shader.Find("Sprites/Default");
        return s;
    }

    static void SetColor(Material m, Color c)
    {
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        else if (m.HasProperty("_Color")) m.SetColor("_Color", c);
    }
}

// Один вилітаючий напис шкоди: пливе вгору, пульсує розміром, зникає
public class DamagePopup : MonoBehaviour
{
    RectTransform rt;
    Text text;
    Vector3 worldPos;
    Color color;
    Camera cam;
    float age;
    float ttl = 0.9f;

    public void Init(RectTransform rect, Text t, Vector3 spawnWorldPos, Color c, Camera mainCam)
    {
        rt = rect;
        text = t;
        worldPos = spawnWorldPos;
        color = c;
        cam = mainCam;
        rt.position = cam.WorldToScreenPoint(worldPos);
    }

    void Update()
    {
        age += Time.deltaTime;
        worldPos += Vector3.up * 1.6f * Time.deltaTime;          // спливає вгору
        rt.position = cam.WorldToScreenPoint(worldPos);

        float k = age / ttl;
        float a = k > 0.6f ? 1f - (k - 0.6f) / 0.4f : 1f;         // зникає в кінці
        Color c = color; c.a = a;
        text.color = c;

        float punch = 1f + 0.5f * Mathf.Exp(-age * 8f);           // сплеск розміру на старті
        rt.localScale = Vector3.one * punch;

        if (age >= ttl) Destroy(gameObject);
    }
}
