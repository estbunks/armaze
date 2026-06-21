using UnityEngine;

/// <summary>
/// 游戏状态枚举。
/// </summary>
public enum GameState
{
    /// <summary>开始界面，等待玩家点击开始</summary>
    MainMenu,

    /// <summary>游戏中</summary>
    Playing,

    /// <summary>当前关卡已完成</summary>
    LevelComplete,

    /// <summary>全部关卡通关</summary>
    AllComplete
}

/// <summary>
/// 关卡管理器（游戏核心逻辑）。
/// 负责：多关卡切换、迷宫生成、小球创建、通关判定。
/// </summary>
public class LevelManager : MonoBehaviour
{
    [Header("场景引用")]
    [Tooltip("Vuforia Image Target 对象，迷宫会作为它的子物体生成")]
    [SerializeField] private Transform imageTargetTransform;

    [Tooltip("迷宫生成器组件")]
    [SerializeField] private MazeGenerator mazeGenerator;

    [Tooltip("UI 管理器")]
    [SerializeField] private GameUIManager uiManager;

    [Header("小球设置")]
    [Tooltip("小球颜色")]
    [SerializeField] private Color ballColor = new Color(0.9f, 0.2f, 0.2f);

    [Header("Vuforia")]
    [Tooltip("是否等待识别到 Image Target 后再生成迷宫")]
    [SerializeField] private bool waitForImageTarget = true;

    [Tooltip("留空则自动从 Image Target 上查找")]
    [SerializeField] private VuforiaTargetGate targetGate;

    /// <summary>当前关卡索引（0 开始，对应 5x5 为第一关）</summary>
    private int currentLevelIndex;

    /// <summary>当前游戏状态</summary>
    private GameState currentState = GameState.MainMenu;

    /// <summary>当前迷宫根节点</summary>
    private GameObject currentMazeRoot;

    /// <summary>当前小球对象</summary>
    private GameObject currentBall;

    /// <summary>小球控制器</summary>
    private BallGravityController ballController;

    /// <summary>当前关卡小球出生点（世界坐标）</summary>
    private Vector3 currentSpawnWorldPosition;

    /// <summary>已点击开始但尚未识别到目标图</summary>
    private bool pendingLevelStart;

    private void Awake()
    {
        // 强制回到主菜单状态，避免场景里 Panel 保存为激活导致一 Play 就进游戏
        currentState = GameState.MainMenu;
        currentLevelIndex = 0;
        pendingLevelStart = false;
    }

    private void Start()
    {
        // 初始化 UI，显示开始界面（Editor 纯测试模式可不绑 UI）
        if (uiManager != null)
        {
            uiManager.Initialize(this);
            uiManager.ShowMainMenu();
        }

        if (imageTargetTransform == null)
        {
            Debug.LogError("LevelManager: 请在 Inspector 中绑定 Image Target Transform！");
        }

        if (mazeGenerator == null)
        {
            mazeGenerator = GetComponent<MazeGenerator>();
            if (mazeGenerator == null)
            {
                Debug.LogError("LevelManager: 未找到 MazeGenerator 组件！");
            }
        }

        SetupTargetGate();
    }

    private void EnsureMazeObserverHandler()
    {
        if (imageTargetTransform == null)
            return;

        if (imageTargetTransform.GetComponent<MazeObserverEventHandler>() != null)
            return;

        DefaultObserverEventHandler defaultHandler =
            imageTargetTransform.GetComponent<DefaultObserverEventHandler>();

        if (defaultHandler == null)
            return;

        Destroy(defaultHandler);

        MazeObserverEventHandler mazeHandler =
            imageTargetTransform.gameObject.AddComponent<MazeObserverEventHandler>();

        // 移动端更容易出现 LIMITED 状态，放宽追踪过滤
        mazeHandler.StatusFilter =
            DefaultObserverEventHandler.TrackingStatusFilter.Tracked_ExtendedTracked_Limited;
    }

    private void SetupTargetGate()
    {
        EnsureMazeObserverHandler();

        if (targetGate == null && imageTargetTransform != null)
            targetGate = imageTargetTransform.GetComponent<VuforiaTargetGate>();

        if (targetGate == null && imageTargetTransform != null)
            targetGate = imageTargetTransform.gameObject.AddComponent<VuforiaTargetGate>();

        if (targetGate != null)
        {
            targetGate.RebindObserver();
            targetGate.TargetFound += OnImageTargetFound;
            targetGate.TargetLost += OnImageTargetLost;
            targetGate.RefreshTargetVisibility(false);
        }
    }

    private void Update()
    {
        if (pendingLevelStart && targetGate != null)
        {
            targetGate.RefreshTargetVisibility(false);
            if (targetGate.IsTargetVisible)
                TryBeginPendingLevel();
        }

        if (currentState == GameState.Playing)
            EnsureGameplayContentEnabled();
    }

    private void EnsureGameplayContentEnabled()
    {
        if (currentBall != null)
            SetPhysicsContentEnabled(currentBall, true);

        if (currentMazeRoot != null)
            SetPhysicsContentEnabled(currentMazeRoot, true);
    }

    private static void SetPhysicsContentEnabled(GameObject root, bool enabled)
    {
        Collider[] colliders = root.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
            colliders[i].enabled = enabled;

        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
            renderers[i].enabled = enabled;
    }

    private void OnDestroy()
    {
        if (targetGate != null)
        {
            targetGate.TargetFound -= OnImageTargetFound;
            targetGate.TargetLost -= OnImageTargetLost;
        }
    }

    private void OnImageTargetFound()
    {
        if (targetGate != null)
            targetGate.EnsurePreviewHidden();

        if (!pendingLevelStart)
        {
            if (currentState == GameState.Playing && uiManager != null)
                uiManager.HideTrackingHint();
            return;
        }

        TryBeginPendingLevel();
    }

    private void TryBeginPendingLevel()
    {
        if (!pendingLevelStart)
            return;

        pendingLevelStart = false;

        if (uiManager != null)
            uiManager.HideTrackingHint();

        StartCurrentLevel();
        Debug.Log("Image Target 已识别，迷宫已生成。");
    }

    private void OnImageTargetLost()
    {
        if (currentState == GameState.Playing && uiManager != null)
            uiManager.ShowTrackingHint("目标图丢失，请重新对准打印的识别图");
    }

    /// <summary>
    /// 供 EditorMazePlayTester 注入模拟托盘 Transform。
    /// </summary>
    public void SetImageTargetTransform(Transform target)
    {
        imageTargetTransform = target;
    }

    /// <summary>
    /// Editor 测试时可关闭等待 Vuforia 识别。
    /// </summary>
    public void SetWaitForImageTarget(bool wait)
    {
        waitForImageTarget = wait;
    }

    /// <summary>
    /// 玩家点击“开始游戏”按钮时调用。
    /// </summary>
    public void StartGame()
    {
        Debug.Log("[LevelManager] StartGame 被调用");
        currentLevelIndex = 0;
        TryStartCurrentLevel();
    }

    /// <summary>
    /// 尝试开始当前关卡；若 Vuforia 尚未识别到目标图则等待。
    /// </summary>
    private void TryStartCurrentLevel()
    {
        if (waitForImageTarget && targetGate != null)
            targetGate.RefreshTargetVisibility(false);

        if (waitForImageTarget && targetGate != null && !targetGate.IsTargetVisible)
        {
            pendingLevelStart = true;
            currentState = GameState.Playing;

            if (uiManager != null)
            {
                uiManager.ShowTrackingHint("请将摄像头对准【打印的识别图】，识别成功后自动生成迷宫");
            }

            Debug.Log("等待 Image Target 识别……");
            return;
        }

        pendingLevelStart = false;
        StartCurrentLevel();
    }

    /// <summary>
    /// 开始当前关卡：生成迷宫 + 创建小球。
    /// </summary>
    public void StartCurrentLevel()
    {
        ClearCurrentLevel();

        int mazeSize = GameConstants.LevelSizes[currentLevelIndex];
        currentState = GameState.Playing;

        // 生成迷宫（作为 Image Target 子物体）
        MazeBuildResult result = mazeGenerator.BuildMaze(imageTargetTransform, mazeSize);
        currentMazeRoot = result.MazeRoot;
        currentSpawnWorldPosition = result.SpawnWorldPosition;

        CreateBall(result);

        if (targetGate != null)
            targetGate.EnsurePreviewHidden();

        // 更新 UI
        if (uiManager != null)
        {
            uiManager.ShowGameplayUI(currentLevelIndex + 1, GameConstants.LevelSizes.Length);
        }

        Debug.Log($"关卡 {currentLevelIndex + 1} 开始，迷宫尺寸：{mazeSize}x{mazeSize}");
    }

    /// <summary>
    /// 动态创建小球（带 Rigidbody 和 BallGravityController）。
    /// 小球挂在迷宫根节点下，使用迷宫本地坐标出生，避免一出现就滑落。
    /// </summary>
    private void CreateBall(MazeBuildResult mazeResult)
    {
        currentBall = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        currentBall.name = "Ball";
        currentBall.tag = GameConstants.BallTag;
        // 挂在 Image Target 下（与迷宫同级），避免 MazeRoot 层级干扰物理坐标
        currentBall.transform.SetParent(imageTargetTransform, false);
        currentBall.transform.localPosition = mazeResult.SpawnLocalPosition;
        currentBall.transform.localScale = Vector3.one * (GameConstants.BallRadius * 2f);

        Renderer renderer = currentBall.GetComponent<Renderer>();
        if (renderer != null)
        {
            Material mat = new Material(Shader.Find("Standard"));
            mat.color = ballColor;
            renderer.material = mat;
        }

        Rigidbody rb = currentBall.AddComponent<Rigidbody>();
        rb.mass = 0.05f;
        rb.drag = 0.5f;
        rb.angularDrag = 0.5f;
        rb.useGravity = false;
        rb.sleepThreshold = 0f;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

        SphereCollider collider = currentBall.GetComponent<SphereCollider>();
        PhysicMaterial physicMaterial = new PhysicMaterial("BallMaterial")
        {
            dynamicFriction = 0.15f,
            staticFriction = 0.15f,
            bounciness = 0.05f
        };
        collider.material = physicMaterial;

        ballController = currentBall.AddComponent<BallGravityController>();
        ballController.SetTrayReference(imageTargetTransform);
        ballController.SetMazeBounds(mazeResult.MazeHalfExtent);
        ballController.SetControlEnabled(true);

        Physics.SyncTransforms();
        currentSpawnWorldPosition = currentBall.transform.position;
    }

    /// <summary>
    /// 小球到达出口时由 ExitTrigger 调用。
    /// </summary>
    public void OnLevelComplete()
    {
        if (currentState != GameState.Playing)
            return;

        // 停止小球控制
        if (ballController != null)
            ballController.SetControlEnabled(false);

        bool isLastLevel = currentLevelIndex >= GameConstants.LevelSizes.Length - 1;

        if (isLastLevel)
        {
            currentState = GameState.AllComplete;
            if (uiManager != null)
                uiManager.ShowAllCompleteUI();
        }
        else
        {
            currentState = GameState.LevelComplete;
            if (uiManager != null)
                uiManager.ShowLevelCompleteUI(currentLevelIndex + 1);
        }

        Debug.Log(isLastLevel ? "恭喜！全部关卡通关！" : $"关卡 {currentLevelIndex + 1} 通关！");
    }

    /// <summary>
    /// 进入下一关（UI 按钮调用）。
    /// </summary>
    public void GoToNextLevel()
    {
        if (currentLevelIndex < GameConstants.LevelSizes.Length - 1)
        {
            currentLevelIndex++;
            TryStartCurrentLevel();
        }
    }

    /// <summary>
    /// 返回上一关（Editor 测试快捷键用）。
    /// </summary>
    public void GoToPreviousLevel()
    {
        if (currentLevelIndex > 0)
        {
            currentLevelIndex--;
            TryStartCurrentLevel();
        }
    }

    /// <summary>
    /// 直接开始指定关卡（Editor 测试用，索引 0 开始）。
    /// </summary>
    public void StartLevelByIndex(int levelIndex)
    {
        if (levelIndex < 0 || levelIndex >= GameConstants.LevelSizes.Length)
            return;

        currentLevelIndex = levelIndex;
        TryStartCurrentLevel();
    }

    /// <summary>
    /// 把小球重置到当前关卡出生点（Editor 测试用）。
    /// </summary>
    public void ResetBallToSpawn()
    {
        if (ballController == null || currentBall == null)
            return;

        ballController.ResetBall(currentSpawnWorldPosition);
    }

    /// <summary>
    /// 重新开始当前关卡（UI 按钮调用）。
    /// </summary>
    public void RestartCurrentLevel()
    {
        TryStartCurrentLevel();
    }

    /// <summary>
    /// 返回主菜单。
    /// </summary>
    public void ReturnToMainMenu()
    {
        pendingLevelStart = false;
        ClearCurrentLevel();
        currentState = GameState.MainMenu;
        currentLevelIndex = 0;

        if (uiManager != null)
            uiManager.ShowMainMenu();
    }

    /// <summary>
    /// 清理当前关卡的迷宫和小球。
    /// </summary>
    private void ClearCurrentLevel()
    {
        if (ballController != null)
            ballController.SetControlEnabled(false);

        if (currentBall != null)
            Destroy(currentBall);

        ballController = null;
        currentBall = null;
        currentMazeRoot = null;

        DestroyAllLevelContentOnTarget();
    }

    /// <summary>
    /// 删除 Image Target 下迷宫与小球，避免重复生成残留。
    /// </summary>
    private void DestroyAllLevelContentOnTarget()
    {
        if (imageTargetTransform == null)
            return;

        for (int i = imageTargetTransform.childCount - 1; i >= 0; i--)
        {
            Transform child = imageTargetTransform.GetChild(i);
            if (child.name == "MazeRoot" || child.name == "Ball")
                Destroy(child.gameObject);
        }
    }

    /// <summary>获取当前游戏状态（供 UI 查询）</summary>
    public GameState GetCurrentState()
    {
        return currentState;
    }

    /// <summary>获取当前关卡编号（1 开始，供 UI 显示）</summary>
    public int GetCurrentLevelNumber()
    {
        return currentLevelIndex + 1;
    }
}
