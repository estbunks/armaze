using System.Collections;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Editor Play 模式测试器。
/// 无需 Vuforia / 真机，在 Unity 编辑器里验证：
/// 1. 迷宫随机生成
/// 2. 托盘重力（模拟打印目标图倾斜）
///
/// 用法：挂到场景中任意物体（建议与 GameManager 同级），Play 后按屏幕提示操作。
/// </summary>
[DefaultExecutionOrder(-50)]
public class EditorMazePlayTester : MonoBehaviour
{
    [Header("开关")]
    [Tooltip("仅在 Unity Editor 的 Play 模式下启用")]
    [SerializeField] private bool enableInEditor = true;

    [Tooltip("进入 Play 后自动开始第 1 关（默认关闭，按 Enter 才开始）")]
    [SerializeField] private bool autoStartOnPlay = false;

    [Header("引用（可留空，会自动查找/创建）")]
    [SerializeField] private LevelManager levelManager;
    [SerializeField] private Transform editorTrayTransform;

    [Header("托盘模拟")]
    [Tooltip("键盘/鼠标倾斜速度（度/秒）")]
    [SerializeField] private float tiltSpeed = 45f;

    [Tooltip("最大倾斜角度（度）")]
    [SerializeField] private float maxTiltAngle = 35f;

    [Header("相机")]
    [Tooltip("Play 时自动把 Main Camera 对准迷宫")]
    [SerializeField] private bool autoSetupCamera = true;

    [SerializeField] private Vector3 cameraLocalOffset = new Vector3(0f, 0.45f, -0.35f);

    private Vector2 currentTiltAngles;
    private bool isActive;
    private bool editorGameStarted;

    private void Awake()
    {
        isActive = ShouldRun();
        if (!isActive)
        {
            enabled = false;
            return;
        }

        EnsureTrayTransform();
        WireLevelManager();
    }

    private void Start()
    {
        if (!isActive)
            return;

        StartCoroutine(InitializeAfterFrame());
    }

    private IEnumerator InitializeAfterFrame()
    {
        // 等 LevelManager.Start 完成后再自动开局，避免 UI 状态被覆盖
        yield return null;

        if (autoSetupCamera)
            SetupCamera();

        if (autoStartOnPlay && levelManager != null)
        {
            levelManager.StartGame();
            editorGameStarted = true;
        }

        Debug.Log("[EditorMazePlayTester] Editor 测试模式已启动。按 Enter 开始游戏，或看 Game 视图左上角说明。");
    }

    private void Update()
    {
        if (!isActive || editorTrayTransform == null)
            return;

        HandleKeyboardTilt();
        HandleMouseTilt();
        ApplyTrayRotation();
        HandleShortcutKeys();
        HandleEditorStartInput();
    }

    /// <summary>
    /// Editor 测试模式下，按 Enter 才开始游戏（避免一 Play 就直接进关卡）。
    /// </summary>
    private void HandleEditorStartInput()
    {
        if (editorGameStarted || levelManager == null)
            return;

        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            levelManager.StartGame();
            editorGameStarted = true;
        }
    }

    private void OnGUI()
    {
        if (!isActive)
            return;

        const int boxWidth = 420;
        GUI.Box(new Rect(10, 10, boxWidth, 200), "Editor 迷宫 / 重力测试");

        GUILayout.BeginArea(new Rect(20, 35, boxWidth - 20, 180));
        GUILayout.Label("模拟【手持打印目标图倾斜】（不是倾斜手机）");
        GUILayout.Label("W / S 或 ↑ / ↓  ：前后倾斜");
        GUILayout.Label("A / D 或 ← / →  ：左右倾斜");
        GUILayout.Label("按住鼠标右键拖动 ：自由倾斜");
        GUILayout.Label("R ：重新生成本关迷宫");
        GUILayout.Label("N ：下一关    P ：上一关");
        GUILayout.Label("1 ~ 5 ：跳转到对应关卡");
        GUILayout.Label("Space ：小球回到出生点");
        GUILayout.Label("Home ：托盘恢复水平");
        if (!editorGameStarted)
            GUILayout.Label("Enter ：开始游戏");
        GUILayout.EndArea();
    }

    private bool ShouldRun()
    {
#if UNITY_EDITOR
        return Application.isPlaying && enableInEditor;
#else
        return false;
#endif
    }

    /// <summary>
    /// 创建或获取模拟托盘 Transform（代替 Image Target）。
    /// </summary>
    private void EnsureTrayTransform()
    {
        if (editorTrayTransform != null)
            return;

        GameObject trayObject = GameObject.Find("EditorTraySimulator");
        if (trayObject == null)
        {
            trayObject = new GameObject("EditorTraySimulator");
            trayObject.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        }

        editorTrayTransform = trayObject.transform;
        CreateTrayVisual(editorTrayTransform);
    }

    /// <summary>
    /// 创建一块可视化底板，方便在 Scene 里看到“托盘”范围。
    /// </summary>
    private void CreateTrayVisual(Transform parent)
    {
        if (parent.Find("TrayVisual") != null)
            return;

        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Quad);
        visual.name = "TrayVisual";
        visual.transform.SetParent(parent, false);
        visual.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

        float mazeSize = GameConstants.LevelSizes[GameConstants.LevelSizes.Length - 1] * GameConstants.CellSize;
        visual.transform.localScale = new Vector3(mazeSize * 1.2f, mazeSize * 1.2f, 1f);
        visual.transform.localPosition = new Vector3(0f, -0.001f, 0f);

        Collider col = visual.GetComponent<Collider>();
        if (col != null)
            Destroy(col);

        Renderer renderer = visual.GetComponent<Renderer>();
        if (renderer != null)
        {
            Material mat = new Material(Shader.Find("Standard"));
            mat.color = new Color(0.3f, 0.55f, 0.85f, 0.25f);
            mat.SetFloat("_Mode", 3f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.renderQueue = 3000;
            renderer.material = mat;
        }
    }

    private void WireLevelManager()
    {
        if (levelManager == null)
            levelManager = FindObjectOfType<LevelManager>();

        if (levelManager == null)
        {
            Debug.LogError("[EditorMazePlayTester] 场景中未找到 LevelManager，请创建 GameManager 并挂载 LevelManager + MazeGenerator。");
            return;
        }

        levelManager.SetImageTargetTransform(editorTrayTransform);
        levelManager.SetWaitForImageTarget(false);
    }

    private void SetupCamera()
    {
        Camera cam = Camera.main;
        if (cam == null || editorTrayTransform == null)
            return;

        cam.transform.SetPositionAndRotation(
            editorTrayTransform.TransformPoint(cameraLocalOffset),
            Quaternion.LookRotation(editorTrayTransform.position - cam.transform.position, editorTrayTransform.up)
        );
    }

    private void HandleKeyboardTilt()
    {
        float pitchInput = Input.GetAxisRaw("Vertical");
        float rollInput = -Input.GetAxisRaw("Horizontal");

        if (Mathf.Abs(pitchInput) > 0.01f || Mathf.Abs(rollInput) > 0.01f)
        {
            currentTiltAngles.x += pitchInput * tiltSpeed * Time.deltaTime;
            currentTiltAngles.y += rollInput * tiltSpeed * Time.deltaTime;
            ClampTiltAngles();
        }
    }

    private void HandleMouseTilt()
    {
        if (!Input.GetMouseButton(1))
            return;

        currentTiltAngles.y += Input.GetAxis("Mouse X") * tiltSpeed * 0.05f;
        currentTiltAngles.x -= Input.GetAxis("Mouse Y") * tiltSpeed * 0.05f;
        ClampTiltAngles();
    }

    private void ClampTiltAngles()
    {
        currentTiltAngles.x = Mathf.Clamp(currentTiltAngles.x, -maxTiltAngle, maxTiltAngle);
        currentTiltAngles.y = Mathf.Clamp(currentTiltAngles.y, -maxTiltAngle, maxTiltAngle);
    }

    private void ApplyTrayRotation()
    {
        editorTrayTransform.rotation = Quaternion.Euler(currentTiltAngles.x, 0f, currentTiltAngles.y);
    }

    private void HandleShortcutKeys()
    {
        if (levelManager == null)
            return;

        if (Input.GetKeyDown(KeyCode.R))
            levelManager.RestartCurrentLevel();

        if (Input.GetKeyDown(KeyCode.N))
            levelManager.GoToNextLevel();

        if (Input.GetKeyDown(KeyCode.P))
            levelManager.GoToPreviousLevel();

        if (Input.GetKeyDown(KeyCode.Space))
            levelManager.ResetBallToSpawn();

        if (Input.GetKeyDown(KeyCode.Home))
        {
            currentTiltAngles = Vector2.zero;
            ApplyTrayRotation();
        }

        for (int i = 0; i < GameConstants.LevelSizes.Length; i++)
        {
            if (Input.GetKeyDown(KeyCode.Alpha1 + i))
                levelManager.StartLevelByIndex(i);
        }
    }
}

#if UNITY_EDITOR
/// <summary>
/// 一键创建 Editor 测试场景结构的菜单项。
/// </summary>
public static class EditorMazeTestMenu
{
    [MenuItem("GameObject/AR Gravity Maze/Create Editor Test Rig", false, 10)]
    private static void CreateEditorTestRig()
    {
        Transform tray = EnsureTraySimulator();
        LevelManager levelManager = EnsureGameManager(tray);

        EditorMazePlayTester tester = Object.FindObjectOfType<EditorMazePlayTester>();
        if (tester == null)
        {
            GameObject testerObject = new GameObject("EditorMazePlayTester");
            tester = testerObject.AddComponent<EditorMazePlayTester>();
        }

        SerializedObject so = new SerializedObject(tester);
        so.FindProperty("levelManager").objectReferenceValue = levelManager;
        so.FindProperty("editorTrayTransform").objectReferenceValue = tray;
        so.ApplyModifiedPropertiesWithoutUndo();

        EnsureMainCamera();

        Selection.activeGameObject = tester.gameObject;
        Debug.Log("[AR Gravity Maze] Editor 测试环境已创建。请将 LevelManager 的 Image Target Transform 设为 EditorTraySimulator，然后点击 Play。");
    }

    private static Transform EnsureTraySimulator()
    {
        GameObject trayObject = GameObject.Find("EditorTraySimulator");
        if (trayObject == null)
            trayObject = new GameObject("EditorTraySimulator");

        trayObject.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        return trayObject.transform;
    }

    private static LevelManager EnsureGameManager(Transform tray)
    {
        LevelManager levelManager = Object.FindObjectOfType<LevelManager>();
        if (levelManager != null)
        {
            SerializedObject lmSo = new SerializedObject(levelManager);
            lmSo.FindProperty("imageTargetTransform").objectReferenceValue = tray;
            lmSo.ApplyModifiedPropertiesWithoutUndo();
            return levelManager;
        }

        GameObject managerObject = new GameObject("GameManager");
        levelManager = managerObject.AddComponent<LevelManager>();
        managerObject.AddComponent<MazeGenerator>();

        SerializedObject so = new SerializedObject(levelManager);
        so.FindProperty("imageTargetTransform").objectReferenceValue = tray;
        so.ApplyModifiedPropertiesWithoutUndo();

        return levelManager;
    }

    private static void EnsureMainCamera()
    {
        if (Camera.main != null)
            return;

        GameObject cameraObject = new GameObject("Main Camera");
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.tag = "MainCamera";
        cameraObject.AddComponent<AudioListener>();
        cameraObject.transform.position = new Vector3(0f, 0.5f, -0.4f);
        cameraObject.transform.LookAt(Vector3.zero);
    }
}
#endif
