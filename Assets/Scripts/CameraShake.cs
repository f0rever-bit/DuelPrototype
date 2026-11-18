// ============================================================
// CameraShake.cs — тряска камери ("trauma"-модель: чим сильніший
// удар, тим довше і сильніше трясе). Викликається через FX.AddShake().
// ============================================================
using System.Collections;
using UnityEngine;

public class CameraShake : MonoBehaviour
{
    public static CameraShake Instance;

    Vector3 basePos;
    Quaternion baseRot;
    float trauma;   // 0..1
    Transform player, boss;
    float groundHeight;
    static readonly Vector3 ViewOffset = new Vector3(0f, 0.28f, -1f).normalized;

    void Awake()
    {
        Instance = this;
        basePos = transform.position;
        baseRot = transform.rotation;
        camComponent = GetComponent<Camera>();
        if (camComponent != null) baseFov = camComponent.fieldOfView;
    }

    void Start()
    {
        var fighter = FindAnyObjectByType<PlayerCombat>();
        if (fighter == null || fighter.boss == null || camComponent == null) return;
        player = fighter.transform;
        boss = fighter.boss.transform;
        groundHeight = player.position.y;
        UpdateFraming(1f);
        transform.SetPositionAndRotation(basePos, baseRot);
    }

    void UpdateFraming(float blend)
    {
        Vector3 focus = (player.position + boss.position) * 0.5f;
        focus.y = groundHeight + 1.35f + Mathf.Clamp(player.position.y - groundHeight, 0f, 2f) * 0.24f;
        float halfSpan = Mathf.Abs(boss.position.x - player.position.x) * 0.5f;
        float horizontalSlope = Mathf.Tan(baseFov * 0.5f * Mathf.Deg2Rad) * camComponent.aspect;
        float distance = Mathf.Max(5.3f, (halfSpan + 2.05f) / Mathf.Max(0.4f, horizontalSlope * 0.83f));
        basePos = Vector3.Lerp(basePos, focus + ViewOffset * distance, blend);
        baseRot = Quaternion.LookRotation(-ViewOffset);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void AddShake(float amount)
    {
        trauma = Mathf.Clamp01(trauma + amount);
    }

    // ---------- Короткий "пінч" зуму (FOV) — ефект удару камерою ----------
    Camera camComponent;
    float baseFov = -1f;
    Coroutine fovRoutine;

    public void PunchFOV(float amount)
    {
        if (camComponent == null) camComponent = GetComponent<Camera>();
        if (camComponent == null) return;
        if (baseFov < 0f) baseFov = camComponent.fieldOfView;
        if (fovRoutine != null) StopCoroutine(fovRoutine);
        fovRoutine = StartCoroutine(FovRoutine(amount));
    }

    IEnumerator FovRoutine(float amount)
    {
        camComponent.fieldOfView = baseFov - amount;      // різкий "вкид" зуму
        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / 0.35f;          // плавне повернення в реальному часі
            float k = 1f - (1f - Mathf.Clamp01(t)) * (1f - Mathf.Clamp01(t));
            camComponent.fieldOfView = Mathf.Lerp(baseFov - amount, baseFov, k);
            yield return null;
        }
        camComponent.fieldOfView = baseFov;
        fovRoutine = null;
    }

    void LateUpdate()
    {
        if (player != null && boss != null)
            UpdateFraming(1f - Mathf.Exp(-Time.unscaledDeltaTime * 7f));

        if (trauma <= 0f)
        {
            transform.SetPositionAndRotation(basePos, baseRot);
            return;
        }

        // Затухання трясіння (в реальному часі, щоб жило під час hit-stop)
        trauma = Mathf.Max(0f, trauma - Time.unscaledDeltaTime * 1.5f);
        float s = trauma * trauma;   // квадрат = м'якший старт, різкий хвіст

        float x = (Mathf.PerlinNoise(Time.unscaledTime * 25f, 0.5f) - 0.5f) * 2f;
        float y = (Mathf.PerlinNoise(0.5f, Time.unscaledTime * 25f) - 0.5f) * 2f;
        float roll = (Mathf.PerlinNoise(Time.unscaledTime * 22f, 3.7f) - 0.5f) * 2f;

        transform.position = basePos + baseRot * new Vector3(x, y, 0f) * (s * 0.23f);
        transform.rotation = baseRot * Quaternion.Euler(0f, 0f, roll * s * 3f);

        if (trauma <= 0f)
        {
            transform.position = basePos;
            transform.rotation = baseRot;
        }
    }
}
