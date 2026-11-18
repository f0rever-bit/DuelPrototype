// ============================================================
// DuelSceneBuilder.cs — РЕДАКТОРСЬКИЙ скрипт (лягає в папку Editor).
// Меню: Tools → "1 — Зібрати арену дуелі (один клік)".
// Сам створює арену, гравця, боса, зброю, UI, світло, камеру,
// з'єднує всі скрипти і зберігає сцену Assets/Scenes/DuelScene.
// Тобі НЕ треба нічого ставити на сцену руками.
// ============================================================
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class DuelSceneBuilder
{
    [MenuItem("Tools/1 — Зібрати арену дуелі (один клік)")]
    public static void Build()
    {
        // Ця гілка проєкту збирає арену з Mixamo-моделей
        if (!Directory.Exists("Assets/Models/Mixamo"))
        {
            EditorUtility.DisplayDialog("Немає Mixamo-моделей",
                "Папка Assets/Models/Mixamo відсутня.\n" +
                "Скопіюй туди Y Bot.fbx та файли анімацій з mixamo.com.", "OK");
            return;
        }

        ClearOld();

        SetupCameraAndLight();

        // ---------- Арена ----------
        Color floorColor = new Color(0.23f, 0.23f, 0.26f);
        Color wallColor = new Color(0.16f, 0.16f, 0.19f);
        Color pillarColor = new Color(0.30f, 0.18f, 0.14f);

        Prim(PrimitiveType.Plane, "Arena_Floor", new Vector3(0f, 0f, 0f), new Vector3(1.5f, 1f, 1.5f), floorColor, null);
        Prim(PrimitiveType.Cube, "Wall_N", new Vector3(0f, 0.4f, 7.75f), new Vector3(15.5f, 0.8f, 0.5f), wallColor, null);
        Prim(PrimitiveType.Cube, "Wall_S", new Vector3(0f, 0.4f, -7.75f), new Vector3(15.5f, 0.8f, 0.5f), wallColor, null);
        Prim(PrimitiveType.Cube, "Wall_E", new Vector3(7.75f, 0.4f, 0f), new Vector3(0.5f, 0.8f, 15.5f), wallColor, null);
        Prim(PrimitiveType.Cube, "Wall_W", new Vector3(-7.75f, 0.4f, 0f), new Vector3(0.5f, 0.8f, 15.5f), wallColor, null);
        Prim(PrimitiveType.Cube, "Pillar_NE", new Vector3(6.5f, 1.5f, 6.5f), new Vector3(0.8f, 3f, 0.8f), pillarColor, null);
        Prim(PrimitiveType.Cube, "Pillar_NW", new Vector3(-6.5f, 1.5f, 6.5f), new Vector3(0.8f, 3f, 0.8f), pillarColor, null);
        Prim(PrimitiveType.Cube, "Pillar_SE", new Vector3(6.5f, 1.5f, -6.5f), new Vector3(0.8f, 3f, 0.8f), pillarColor, null);
        Prim(PrimitiveType.Cube, "Pillar_SW", new Vector3(-6.5f, 1.5f, -6.5f), new Vector3(0.8f, 3f, 0.8f), pillarColor, null);

        // ---------- Mixamo: риги + контролери анімації ----------
        PrepareMixamo();
        var bossCtrl = MakeController("Assets/Models/DuelBoss.controller", BossStates());
        var playerCtrl = MakeController("Assets/Models/DuelPlayer.controller", PlayerStates());

        // ---------- Гравець (модель Y Bot, дивиться на боса) ----------
        GameObject playerGO = SpawnCharacter("Y Bot.fbx", "Player", new Vector3(-5f, 0f, 0f), 90f, Vector3.one, new Color(0.75f, 0.85f, 1f));
        Rigidbody rb = playerGO.AddComponent<Rigidbody>();
        rb.constraints = RigidbodyConstraints.FreezeRotation | RigidbodyConstraints.FreezePositionX | RigidbodyConstraints.FreezePositionZ;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        CapsuleCollider pc = playerGO.AddComponent<CapsuleCollider>();
        pc.center = new Vector3(0f, 0.9f, 0f); pc.radius = 0.35f; pc.height = 1.8f;
        PlayerCombat player = playerGO.AddComponent<PlayerCombat>();
        player.anim = SetupAnimator(playerGO, playerCtrl);

        // Катана гравця (менша, у праву руку)
        Transform pHand = FindDeep(playerGO.transform, "mixamorig:RightHand");
        if (pHand != null) MakeKatana(pHand, 0.65f, new Color(0.85f, 0.85f, 0.9f));

        // ---------- Бос (модель Y Bot ×1.5, дивиться на гравця) ----------
        GameObject bossGO = SpawnCharacter("Y Bot.fbx", "Boss", new Vector3(5f, 0f, 0f), -90f, Vector3.one * 1.5f, new Color(0.55f, 0.18f, 0.15f));
        Rigidbody brb = bossGO.AddComponent<Rigidbody>();
        brb.isKinematic = true;
        brb.useGravity = false;
        CapsuleCollider bc = bossGO.AddComponent<CapsuleCollider>();
        bc.center = new Vector3(0f, 0.9f, 0f); bc.radius = 0.35f; bc.height = 1.8f;
        Animator bAnim = SetupAnimator(bossGO, bossCtrl);

        // Катана боса в праву руку (телеграфи фарбують лезо)
        Transform bHand = FindDeep(bossGO.transform, "mixamorig:RightHand");
        GameObject weapon = MakeKatana(bHand != null ? bHand : bossGO.transform, 1f, new Color(0.75f, 0.75f, 0.8f));

        BossAI boss = bossGO.AddComponent<BossAI>();

        // ---------- Ефекти та звук ----------
        FX fx = new GameObject("FX").AddComponent<FX>();

        // ---------- Інтерфейс ----------
        PostureUI ui = BuildUI();

        // ---------- З'єднання скриптів між собою ----------
        player.boss = boss;
        player.fx = fx;
        player.ui = ui;

        boss.player = player;
        boss.ui = ui;
        boss.fx = fx;
        boss.anim = bAnim;
        boss.weaponRenderer = weapon.GetComponent<Renderer>();
        boss.bossRenderer = bossGO.GetComponentInChildren<SkinnedMeshRenderer>();
        boss.weaponTrail = SetupWeaponTrail(weapon);

        // ---------- Juice: туман та bloom (світіння телеграфів/блискавки) ----------
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogColor = new Color(0.07f, 0.08f, 0.11f);
        RenderSettings.fogDensity = 0.022f;
        AddBloomToGlobalVolume();
        AssetDatabase.SaveAssets();

        // ---------- Зберегти сцену і додати в Build Settings ----------
        Directory.CreateDirectory("Assets/Scenes");
        string path = "Assets/Scenes/DuelScene.unity";
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), path);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(path, true) };

        Debug.Log("[DuelSceneBuilder] Арена готова! Натисни Play.");
        // Модальне вікно прибрано: воно блокує головний потік редактора
        // і не дає MCP-мосту (і автотестам) продовжити роботу після збірки.
    }

    // Видалити об'єкти від попереднього запуску (щоб можна было запускати повторно)
    static void ClearOld()
    {
        string[] names =
        {
            "Player", "Boss", "WeaponPivot", "FX", "UI", "FX_PopupCanvas",
            "Arena_Floor", "Wall_N", "Wall_S", "Wall_E", "Wall_W",
            "Pillar_NE", "Pillar_NW", "Pillar_SE", "Pillar_SW", "EventSystem_Duel"
        };
        foreach (var n in names)
        {
            GameObject go = GameObject.Find(n);
            if (go != null) Object.DestroyImmediate(go);
        }
    }

    static void SetupCameraAndLight()
    {
        Camera cam = Object.FindAnyObjectByType<Camera>();
        if (cam == null)
        {
            GameObject go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            cam = go.AddComponent<Camera>();
            go.AddComponent<AudioListener>();
        }
        cam.transform.position = new Vector3(-2.5f, 3.5f, -9f);
        cam.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 1.4f, 0f) - cam.transform.position);
        cam.fieldOfView = 55f;
        if (cam.gameObject.GetComponent<CameraShake>() == null)
            cam.gameObject.AddComponent<CameraShake>();

        Light light = Object.FindAnyObjectByType<Light>();
        if (light == null)
        {
            GameObject go = new GameObject("Directional Light");
            light = go.AddComponent<Light>();
            light.type = LightType.Directional;
        }
        if (light.type == LightType.Directional)
        {
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            light.intensity = Mathf.Max(light.intensity, 1f);
        }
    }

    // ---------- UI ----------
    static PostureUI BuildUI()
    {
        GameObject canvasGO = new GameObject("UI");
        Canvas canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGO.AddComponent<GraphicRaycaster>();

        EnsureEventSystem();

        // Червоний спалах шкоди (на весь екран, нижній шар)
        Image flash = NewImage(canvasGO.transform, "DamageFlash", new Color(0.8f, 0.05f, 0.05f, 0f));
        Stretch(flash.rectTransform, Vector2.zero, Vector2.zero);

        // Шкала Posture боса (зверху по центру)
        Image postureBG = NewImage(canvasGO.transform, "PostureBG", new Color(0.08f, 0.08f, 0.10f, 0.92f));
        Anchor(postureBG.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(700f, 46f));
        Image postureFill = NewImage(postureBG.transform, "PostureFill", new Color(1f, 0.55f, 0.10f));
        Stretch(postureFill.rectTransform, new Vector2(4f, 4f), new Vector2(-4f, -4f));
        postureFill.type = Image.Type.Filled;
        postureFill.fillMethod = Image.FillMethod.Horizontal;
        postureFill.fillAmount = 0f;
        Text postureLabel = NewText(postureBG.transform, "PostureLabel", "POSTURE БОСА", 22, Color.white);
        Stretch(postureLabel.rectTransform, Vector2.zero, Vector2.zero);

        // HP гравця (знизу зліва)
        Image hpBG = NewImage(canvasGO.transform, "HPBG", new Color(0.08f, 0.08f, 0.10f, 0.92f));
        Anchor(hpBG.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(24f, 24f), new Vector2(420f, 36f));
        Image hpFill = NewImage(hpBG.transform, "HPFill", new Color(0.30f, 0.90f, 0.35f));
        Stretch(hpFill.rectTransform, new Vector2(4f, 4f), new Vector2(-4f, -4f));
        hpFill.type = Image.Type.Filled;
        hpFill.fillMethod = Image.FillMethod.Horizontal;
        hpFill.fillAmount = 1f;
        Text hpLabel = NewText(hpBG.transform, "HPLabel", "HP ГРАВЦЯ", 20, Color.white);
        Stretch(hpLabel.rectTransform, Vector2.zero, Vector2.zero);

        // Великий текст у центрі (перемога / поразка / оглушення)
        Text center = NewText(canvasGO.transform, "CenterText", "", 46, Color.white);
        Stretch(center.rectTransform, Vector2.zero, Vector2.zero);

        // Підказка з керуванням (знизу по центру)
        Text hint = NewText(canvasGO.transform, "HintText",
            "ПКМ — парирування  |  ПРОБІЛ — стрибок  |  Затисни й відпусти ЛКМ — відбій  |  R — рестарт",
            21, new Color(0.85f, 0.85f, 0.90f));
        Anchor(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(1600f, 44f));

        PostureUI ui = canvasGO.AddComponent<PostureUI>();
        ui.postureFill = postureFill;
        ui.hpFill = hpFill;
        ui.damageFlash = flash;
        ui.centerText = center;
        ui.hintText = hint;
        return ui;
    }

    static void EnsureEventSystem()
    {
        if (Object.FindAnyObjectByType<EventSystem>() != null) return;
        GameObject es = new GameObject("EventSystem_Duel");
        es.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
        es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
        es.AddComponent<StandaloneInputModule>();
#endif
    }

    // ---------- Допоміжні методи створення об'єктів ----------
    static GameObject Prim(PrimitiveType type, string name, Vector3 pos, Vector3 scale, Color color, Transform parent)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        if (parent != null)
        {
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
        }
        else
        {
            go.transform.position = pos;
        }
        go.transform.localScale = scale;
        var m = new Material(PickShader());
        SetColor(m, color);
        go.GetComponent<Renderer>().material = m;
        return go;
    }

    static Image NewImage(Transform parent, string name, Color color)
    {
        GameObject go = new GameObject(name, typeof(Image));
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    static Text NewText(Transform parent, string name, string content, int size, Color color)
    {
        GameObject go = new GameObject(name, typeof(Text));
        go.transform.SetParent(parent, false);
        Text t = go.GetComponent<Text>();
        t.font = GetFont();
        t.fontSize = size;
        t.color = color;
        t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        t.text = content;
        return t;
    }

    static Font GetFont()
    {
        Font f = null;
        try { f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { f = null; }
        if (f == null) f = Font.CreateDynamicFontFromOSFont("Arial", 20);
        return f;
    }

    // Розтягнути по батьківському rect з відступами
    static void Stretch(RectTransform rt, Vector2 offsetMin, Vector2 offsetMax)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;
    }

    // Прив'язати до однієї точки-анкора
    static void Anchor(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 anchoredPos, Vector2 size)
    {
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;
    }

    static Shader PickShader()
    {
        Shader s = Shader.Find("Universal Render Pipeline/Unlit");
        if (s == null) s = Shader.Find("Unlit/Color");
        return s;
    }

    static void SetColor(Material m, Color c)
    {
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        else if (m.HasProperty("_Color")) m.SetColor("_Color", c);
    }

    // Слід за замахом зброї (TrailRenderer з градієнтом)
    static TrailRenderer SetupWeaponTrail(GameObject weapon)
    {
        var trail = weapon.GetComponent<TrailRenderer>();
        if (trail == null) trail = weapon.AddComponent<TrailRenderer>();
        trail.time = 0.15f;
        trail.minVertexDistance = 0.04f;
        trail.numCapVertices = 2;
        trail.alignment = LineAlignment.View;
        trail.widthCurve = AnimationCurve.Constant(0f, 1f, 0.2f);
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(new Color(1f, 0.85f, 0.4f), 0f), new GradientColorKey(new Color(1f, 0.45f, 0.1f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        trail.colorGradient = g;
        var m = new Material(FX.VertexColorShader());
        SetColor(m, Color.white);
        trail.material = m;
        trail.emitting = false;
        return trail;
    }

    // Додати bloom у профіль Global Volume (світіння яскравих кольорів)
    static void AddBloomToGlobalVolume()
    {
        var volume = Object.FindAnyObjectByType<Volume>();
        if (volume == null || volume.sharedProfile == null) return;
        var profile = volume.sharedProfile;
        if (!profile.Has<Bloom>())
        {
            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 3.2f;
            bloom.threshold.overrideState = true;
            bloom.threshold.value = 0.75f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.7f;
            EditorUtility.SetDirty(profile);
        }
    }

    // ============================================================
    //                    MIXAMO-МОДЕЛІ ТА АНІМАЦІЇ
    // ============================================================

    // Налаштувати всі FBX у Assets/Models/Mixamo як Humanoid (один раз)
    static void PrepareMixamo()
    {
        foreach (string f in Directory.GetFiles("Assets/Models/Mixamo", "*.fbx"))
        {
            string p = f.Replace('\\', '/');
            var imp = AssetImporter.GetAtPath(p) as ModelImporter;
            if (imp != null && imp.animationType != ModelImporterAnimationType.Human)
            {
                imp.animationType = ModelImporterAnimationType.Human;
                imp.SaveAndReimport();
            }
        }
    }

    // Опис одного стану аніматора: ім'я стану, FBX-файл, швидкість
    struct AnimState
    {
        public string state, file;
        public float speed;
        public AnimState(string s, string f, float sp) { state = s; file = f; speed = sp; }
    }

    // Стани боса
    static AnimState[] BossStates() => new AnimState[]
    {
        new AnimState("Idle",      "great sword idle.fbx",            1f),
        new AnimState("Walk",      "great sword walk.fbx",            1f),
        new AnimState("Slash1",    "great sword slash.fbx",           0.85f),
        new AnimState("Slash2",    "great sword slash (3).fbx",       0.85f),
        new AnimState("Spin",      "great sword high spin attack.fbx",0.7f),
        new AnimState("CastSpell", "Standing 2H Cast Spell 01.fbx",   0.9f),
        new AnimState("Stagger",   "great sword impact.fbx",          0.8f),
        new AnimState("Death",     "two handed sword death.fbx",      1f),
    };

    // Стани гравця
    static AnimState[] PlayerStates() => new AnimState[]
    {
        new AnimState("Idle",    "Y Bot@Breathing Idle.fbx",           1f),
        new AnimState("Jump",    "great sword jump.fbx",               1.2f),
        new AnimState("Parry",   "great sword blocking (2).fbx",       1.6f),
        new AnimState("Flinch",  "great sword impact (2).fbx",         1.2f),
        new AnimState("Reverse", "Standing 2H Magic Attack 01.fbx",    1.1f),
        new AnimState("Execute", "great sword slash.fbx",              1.4f),
        new AnimState("Death",   "two handed sword death (2).fbx",     1f),
    };

    // Створити AnimatorController з перелічених станів
    static RuntimeAnimatorController MakeController(string assetPath, AnimState[] states)
    {
        if (AssetDatabase.LoadAssetAtPath<Object>(assetPath) != null)
            AssetDatabase.DeleteAsset(assetPath);

        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(assetPath);
        var sm = ctrl.layers[0].stateMachine;
        bool first = true;
        int i = 0;
        foreach (var s in states)
        {
            string clipPath = "Assets/Models/Mixamo/" + s.file;
            var clip = System.Array.Find(AssetDatabase.LoadAllAssetsAtPath(clipPath),
                asset => asset is AnimationClip animation && !animation.name.StartsWith("__preview__")) as AnimationClip;
            if (clip == null)
            {
                Debug.LogWarning("[Builder] Не знайдено кліп: " + clipPath);
                continue;
            }
            var st = sm.AddState(s.state, new Vector3(20f + 140f * (i % 4), 20f + 80f * (i / 4), 0f));
            st.motion = clip;
            st.speed = s.speed;
            if (first) { sm.defaultState = st; first = false; }
            i++;
        }
        AssetDatabase.SaveAssets();
        return ctrl;
    }

    // Поставити модель Y Bot на сцену, перекрасити в URP-матеріал
    static GameObject SpawnCharacter(string fileName, string goName, Vector3 pos, float yawDeg, Vector3 scale, Color tint)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Mixamo/" + fileName);
        GameObject go = (GameObject)Object.Instantiate(prefab, pos, Quaternion.Euler(0f, yawDeg, 0f));
        go.name = goName;
        go.transform.localScale = scale;

        // Стандартний шейдер Mixamo рожевий у URP — ставимо URP/Lit
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null) lit = PickShader();
        var mat = new Material(lit);
        SetColor(mat, tint);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.15f);
        foreach (var r in go.GetComponentsInChildren<Renderer>())
            r.sharedMaterial = mat;
        return go;
    }

    // Додати Animator з аватаром Y Bot (без нього Humanoid-анімації не пойдуть)
    // ВАЖЛИВО: у Unity 6 інстанс FBX вже має компонент Animator — використовуємо його
    static Animator SetupAnimator(GameObject go, RuntimeAnimatorController ctrl)
    {
        var a = go.GetComponent<Animator>();
        if (a == null) a = go.AddComponent<Animator>();
        a.runtimeAnimatorController = ctrl;
        a.avatar = LoadAvatar("Assets/Models/Mixamo/Y Bot.fbx");
        a.applyRootMotion = false;
        return a;
    }

    static Avatar LoadAvatar(string fbxPath)
    {
        foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
            if (obj is Avatar av) return av;
        return null;
    }

    // Знайти трансформ на будь-якій глибині по імені (кістка "mixamorig:RightHand")
    static Transform FindDeep(Transform parent, string name)
    {
        if (parent.name == name) return parent;
        foreach (Transform child in parent)
        {
            var r = FindDeep(child, name);
            if (r != null) return r;
        }
        return null;
    }

    // Катана з трьох примітивів у праву руку (лезо + гарда + руків'я)
    // s — множник розміру (бос 1.0, гравець 0.65)
    static GameObject MakeKatana(Transform hand, float s, Color steel)
    {
        GameObject pivot = new GameObject("WeaponPivot");
        pivot.transform.SetParent(hand, false);
        pivot.transform.localPosition = Vector3.zero;
        pivot.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);   // лезо вздовж кисті

        GameObject weapon = Prim(PrimitiveType.Cube, "Weapon",
            new Vector3(0f, 0f, 1.25f * s), new Vector3(0.18f * s, 0.18f * s, 1.8f * s), steel, pivot.transform);

        Prim(PrimitiveType.Cube, "Weapon_Guard",
            new Vector3(0f, 0f, 0.55f * s), new Vector3(0.3f * s, 0.3f * s, 0.07f * s), new Color(0.65f, 0.5f, 0.2f), pivot.transform);

        GameObject handle = Prim(PrimitiveType.Cylinder, "Weapon_Handle",
            new Vector3(0f, 0f, 0.25f * s), new Vector3(0.12f * s, 0.45f * s, 0.12f * s), new Color(0.25f, 0.13f, 0.1f), pivot.transform);
        handle.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);   // вздовж леза

        // КРИТИЧНО: зброю не має колайдерів, інакше вона ФІЗИЧНО штовхає
        // суперника і конфліктує з тілом власника (ламає стрибок)
        foreach (var c in pivot.GetComponentsInChildren<Collider>())
            Object.DestroyImmediate(c);

        return weapon;
    }
}
