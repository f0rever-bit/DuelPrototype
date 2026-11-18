// ============================================================
// CameraShake.cs — тряска камери ("trauma"-модель: чим сильніший
// удар, тим довше і сильніше трясе). Викликається через FX.AddShake().
// ============================================================
using UnityEngine;

public class CameraShake : MonoBehaviour
{
    public static CameraShake Instance;

    Vector3 basePos;
    Quaternion baseRot;
    float trauma;   // 0..1

    void Awake()
    {
        Instance = this;
        basePos = transform.position;
        baseRot = transform.rotation;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void AddShake(float amount)
    {
        trauma = Mathf.Clamp01(trauma + amount);
    }

    void LateUpdate()
    {
        if (trauma <= 0f) return;

        // Затухання трясіння (в реальному часі, щоб жило під час hit-stop)
        trauma = Mathf.Max(0f, trauma - Time.unscaledDeltaTime * 1.5f);
        float s = trauma * trauma;   // квадрат = м'якший старт, різкий хвіст

        float x = (Mathf.PerlinNoise(Time.unscaledTime * 25f, 0.5f) - 0.5f) * 2f;
        float y = (Mathf.PerlinNoise(0.5f, Time.unscaledTime * 25f) - 0.5f) * 2f;
        float roll = (Mathf.PerlinNoise(Time.unscaledTime * 22f, 3.7f) - 0.5f) * 2f;

        transform.position = basePos + new Vector3(x, y, 0f) * (s * 0.45f);
        transform.rotation = baseRot * Quaternion.Euler(0f, 0f, roll * s * 5f);

        if (trauma <= 0f)
        {
            transform.position = basePos;
            transform.rotation = baseRot;
        }
    }
}
