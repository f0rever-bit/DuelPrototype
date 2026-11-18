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
    AudioClip bladeClashClip;
    AudioSource thudSource;
    AudioSource zapSource;
    AudioSource swingSource;
    public static readonly Color LightningBlue = new Color(0.35f, 0.8f, 1f);

    bool hitStopping;
    float savedTimeScale;
    Material beamMaterial, particleMaterial, ringMaterial;

    void Start()
    {
        Time.timeScale = 1f;   // страховка після рестарту сцени

        clankSource = gameObject.AddComponent<AudioSource>();
        thudSource = gameObject.AddComponent<AudioSource>();
        zapSource = gameObject.AddComponent<AudioSource>();
        swingSource = gameObject.AddComponent<AudioSource>();
        clankSource.clip = MakeClank();
        bladeClashClip = MakeBladeClash();
        thudSource.clip = MakeThud();
        zapSource.clip = MakeZap();
        swingSource.clip = MakeSwordSwing();
        foreach (var src in new[] { clankSource, thudSource, zapSource, swingSource })
        {
            src.playOnAwake = false;
            src.spatialBlend = 0f;   // 2D-звук — чітко і просто
            src.volume = volume;
        }
    }

    public void MetalClank() { if (clankSource != null) clankSource.Play(); }
    public void Thud()       { if (thudSource != null) thudSource.Play(); }
    public void Zap()        { if (zapSource != null) zapSource.Play(); }

    public void SwordSwing()
    {
        if (swingSource != null) swingSource.Play();
    }

    // ---------- Hit-stop: коротке замилення часу ----------
    public void HitStop(float duration = 0.09f, float scale = 0.05f)
    {
        if (hitStopping) return;
        StartCoroutine(HitStopRoutine(duration, scale));
    }

    IEnumerator HitStopRoutine(float duration, float scale)
    {
        hitStopping = true;
        savedTimeScale = Time.timeScale;
        Time.timeScale = scale;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
        Time.timeScale = savedTimeScale;
        hitStopping = false;
    }

    void OnDestroy()
    {
        if (hitStopping) Time.timeScale = savedTimeScale;
        Destroy(beamMaterial);
        Destroy(particleMaterial);
        Destroy(ringMaterial);
        if (clankSource != null) Destroy(clankSource.clip);
        if (bladeClashClip != null) Destroy(bladeClashClip);
        if (thudSource != null) Destroy(thudSource.clip);
        if (zapSource != null) Destroy(zapSource.clip);
        if (swingSource != null) Destroy(swingSource.clip);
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
    public void SpawnRing(Vector3 pos, Color color, float maxDiameter, float duration)
    {
        var ring = new GameObject("ShockRing").AddComponent<LineRenderer>();
        ring.transform.position = new Vector3(pos.x, 0.035f, pos.z);
        ring.transform.SetParent(transform, true);
        ring.useWorldSpace = false;
        ring.loop = true;
        ring.alignment = LineAlignment.TransformZ;
        ring.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        ring.widthMultiplier = 0.055f;
        if (ringMaterial == null) ringMaterial = new Material(Shader.Find("Sprites/Default"));
        ring.sharedMaterial = ringMaterial;

        var unitCircle = new Vector3[48];
        for (int i = 0; i < unitCircle.Length; i++)
        {
            float angle = i * 2f * Mathf.PI / unitCircle.Length;
            unitCircle[i] = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
        }

        ring.positionCount = unitCircle.Length;
        StartCoroutine(RingRoutine(ring, unitCircle, color, maxDiameter, duration));
    }

    IEnumerator RingRoutine(LineRenderer ring, Vector3[] circle, Color color, float diameter, float duration)
    {
        float start = Time.time;
        var points = new Vector3[circle.Length];
        while (ring != null)
        {
            float t = Mathf.Clamp01((Time.time - start) / duration);
            float radius = diameter * 0.5f * Mathf.Lerp(0.2f, 1f, 1f - (1f - t) * (1f - t));
            for (int i = 0; i < points.Length; i++) points[i] = circle[i] * radius;
            ring.SetPositions(points);
            color.a = 1f - t;
            ring.startColor = ring.endColor = color;
            if (t >= 1f) break;
            yield return null;
        }
        if (ring != null) Destroy(ring.gameObject);
    }

    // ---------- Іскри при парируванні ----------
    public void Sparks(Vector3 pos)
    {
        Burst(pos, new Color(1f, 0.85f, 0.35f), new Color(1f, 0.4f, 0.05f), 26, 5.5f, 0.09f, 0.35f, 0.5f);
        FlashLight(pos, new Color(1f, 0.8f, 0.3f), 7f, 7f, 0.25f);
    }

    public void BladeClash(Vector3 contact, Vector3 direction)
    {
        if (clankSource != null && bladeClashClip != null) clankSource.PlayOneShot(bladeClashClip);
        Burst(contact, new Color(1f, 0.97f, 0.80f), new Color(1f, 0.48f, 0.08f),
              34, 7.8f, 0.085f, 0.30f, 0.75f, direction);
        FlashLight(contact, new Color(1f, 0.88f, 0.55f), 5f, 8f, 0.16f);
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
    void Burst(Vector3 pos, Color c1, Color c2, int count, float speed, float size, float life, float gravity, Vector3 direction = default)
    {
        GameObject go = new GameObject("Burst");
        go.transform.position = pos;
        go.transform.SetParent(transform, true);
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
        bool directional = direction.sqrMagnitude > 0.001f;
        shape.shapeType = directional ? ParticleSystemShapeType.Cone : ParticleSystemShapeType.Sphere;
        shape.radius = directional ? 0.045f : 0.12f;
        if (directional)
        {
            shape.angle = 34f;
            go.transform.rotation = Quaternion.LookRotation(direction);
        }

        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(fade);

        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        if (particleMaterial == null)
            particleMaterial = new Material(Shader.Find("Sprites/Default"));
        renderer.sharedMaterial = particleMaterial;

        Destroy(go, life + 0.8f);
        ps.Play();
    }

    // Швидкий спалах світла з затуханням
    void FlashLight(Vector3 pos, Color c, float range, float intensity, float life)
    {
        GameObject go = new GameObject("FlashLight");
        go.transform.position = pos;
        go.transform.SetParent(transform, true);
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
    public GameObject SpawnBeam(Vector3 ground)
    {
        GameObject beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        var collider = beam.GetComponent<Collider>();
        collider.enabled = false;
        Destroy(collider);
        beam.name = "LightningBeam";
        beam.transform.SetParent(transform, true);
        beam.transform.localScale = new Vector3(0.22f, 5f, 0.22f);
        PlaceBeam(beam, ground + Vector3.up * 3.5f);
        if (beamMaterial == null)
        {
            beamMaterial = new Material(PickShader());
            SetColor(beamMaterial, new Color(0.6f, 0.95f, 1.5f));
        }
        beam.GetComponent<Renderer>().sharedMaterial = beamMaterial;
        AddLight(beam, Color.cyan, 11f, 5f);
        return beam;
    }

    public void PlaceBeam(GameObject beam, Vector3 tip)
    {
        if (beam != null) beam.transform.position = tip + Vector3.up * beam.transform.localScale.y;
    }

    public GameObject SpawnBladeCharge(Transform blade)
    {
        if (blade == null) return null;
        var charge = new GameObject("BladeCharge");
        charge.transform.SetParent(blade, false);
        var glow = MakeArc(charge.transform, "ChargeGlow", new Color(0.12f, 0.72f, 1f, 0.75f), 0.105f, false);
        var core = MakeArc(charge.transform, "ChargeCore", new Color(0.82f, 0.98f, 1f), 0.045f, false);
        var light = charge.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = LightningBlue;
        light.range = 2.2f;
        StartCoroutine(ChargeRoutine(charge.transform, glow, core, light));
        return charge;
    }

    IEnumerator ChargeRoutine(Transform charge, LineRenderer glow, LineRenderer core, Light light)
    {
        var points = new Vector3[15];
        Vector3 scale = charge.lossyScale;
        while (charge != null)
        {
            float time = Time.time;
            for (int i = 0; i < points.Length; i++)
            {
                float along = i / (points.Length - 1f);
                float phase = along * Mathf.PI * 5f - time * 27f;
                float spread = 0.10f + 0.035f * Mathf.Sin(phase * 3f);
                points[i] = new Vector3(Mathf.Cos(phase) * spread / scale.x,
                    Mathf.Sin(phase) * spread / scale.y, Mathf.Lerp(-0.53f, 0.55f, along));
            }
            glow.SetPositions(points);
            core.SetPositions(points);
            light.intensity = 2.7f + 1.1f * Mathf.Sin(time * 36f);
            yield return null;
        }
    }

    public void LaunchLightning(Vector3 origin, Vector3 heading, Vector3 target, System.Action onImpact)
    {
        ElectricBurst(origin);
        var bolt = new GameObject("ReturnedLightning");
        bolt.transform.SetParent(transform, false);
        var glow = MakeArc(bolt.transform, "BoltGlow", new Color(0.12f, 0.72f, 1f, 0.72f), 0.22f, true);
        var core = MakeArc(bolt.transform, "BoltCore", new Color(0.89f, 0.99f, 1f), 0.075f, true);
        StartCoroutine(FlightRoutine(origin, heading, target, glow, core, onImpact));
    }

    IEnumerator FlightRoutine(Vector3 origin, Vector3 heading, Vector3 target, LineRenderer glow,
                              LineRenderer core, System.Action onImpact)
    {
        Vector3 direction = (target - origin).normalized;
        Vector3 side = Vector3.Cross(direction, Vector3.up).normalized;
        Vector3 control = origin + heading * 1.05f + Vector3.up * 0.36f;
        float start = Time.time;
        const float travelTime = 0.20f;
        var points = new Vector3[11];
        while (core != null)
        {
            float elapsed = Time.time - start;
            float lead = Mathf.Clamp01(elapsed / travelTime);
            float tail = Mathf.Clamp01((elapsed - 0.075f) / travelTime);
            for (int i = 0; i < points.Length; i++)
            {
                float along = i / (points.Length - 1f);
                float t = Mathf.Lerp(tail, lead, along);
                Vector3 arc = Vector3.Lerp(Vector3.Lerp(origin, control, t), Vector3.Lerp(control, target, t), t);
                float jitter = Mathf.Sin(along * Mathf.PI) * Mathf.Clamp01((lead - tail) * 9f);
                points[i] = arc + jitter * (side * Mathf.Sin(i * 9.13f + elapsed * 70f) * 0.13f
                               + Vector3.up * Mathf.Cos(i * 4.83f - elapsed * 63f) * 0.10f);
            }
            glow.SetPositions(points);
            core.SetPositions(points);
            if (lead >= 1f) break;
            yield return null;
        }
        if (core == null) yield break;
        ElectricBurst(target);
        onImpact?.Invoke();
        Destroy(core.transform.parent.gameObject);
    }

    LineRenderer MakeArc(Transform parent, string name, Color color, float width, bool worldSpace)
    {
        var line = new GameObject(name).AddComponent<LineRenderer>();
        line.transform.SetParent(parent, false);
        if (ringMaterial == null) ringMaterial = new Material(Shader.Find("Sprites/Default"));
        line.sharedMaterial = ringMaterial;
        line.useWorldSpace = worldSpace;
        line.widthMultiplier = width;
        line.startColor = line.endColor = color;
        line.positionCount = worldSpace ? 11 : 15;
        return line;
    }

    public void VanishBeam(GameObject beam, float duration)
    {
        if (beam != null) StartCoroutine(VanishRoutine(beam, duration));
    }

    IEnumerator VanishRoutine(GameObject beam, float duration)
    {
        Vector3 scale = beam.transform.localScale;
        ElectricBurst(beam.transform.position - Vector3.up * scale.y);
        float start = Time.time;
        while (beam != null)
        {
            float t = Mathf.Clamp01((Time.time - start) / duration);
            beam.transform.localScale = Vector3.Lerp(scale, new Vector3(0.01f, scale.y, 0.01f), t);
            if (t >= 1f) break;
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

    AudioClip MakeSwordSwing()
    {
        const float duration = 0.20f;
        float air = 0f;
        return MakeClip("sword swing", duration, t =>
        {
            air = Mathf.Lerp(air, Random.value * 2f - 1f, 0.24f);
            float envelope = Mathf.Sin(Mathf.PI * t / duration);
            float edge = Mathf.Sin(2f * Mathf.PI * (680f * t - 950f * t * t));
            return envelope * envelope * (air * 0.72f + edge * 0.14f);
        });
    }

    AudioClip MakeBladeClash() => MakeClip("blade clash", 0.29f, t =>
    {
        float attack = (Random.value * 2f - 1f) * Mathf.Exp(-t * 145f);
        float steel = 0.47f * Mathf.Sin(t * 2f * Mathf.PI * 1530f)
                    + 0.30f * Mathf.Sin(t * 2f * Mathf.PI * 2490f)
                    + 0.19f * Mathf.Sin(t * 2f * Mathf.PI * 3770f);
        return attack * 0.48f + steel * Mathf.Exp(-t * 24f);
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
