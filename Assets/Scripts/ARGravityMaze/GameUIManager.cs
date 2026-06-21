using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 游戏 UI 管理器。
/// 负责：开始界面、游戏中关卡显示、通关提示界面。
/// </summary>
public class GameUIManager : MonoBehaviour
{
    [Header("面板")]
    [Tooltip("开始界面面板")]
    [SerializeField] private GameObject mainMenuPanel;

    [Tooltip("游戏中 HUD 面板")]
    [SerializeField] private GameObject gameplayPanel;

    [Tooltip("单关通关面板")]
    [SerializeField] private GameObject levelCompletePanel;

    [Tooltip("全部通关面板")]
    [SerializeField] private GameObject allCompletePanel;

    [Header("文字")]
    [Tooltip("显示当前关卡，例如：关卡 1 / 5")]
    [SerializeField] private Text levelInfoText;

    [Tooltip("通关面板上的提示文字")]
    [SerializeField] private Text levelCompleteText;

    [Tooltip("AR 提示文字（可选），例如：请对准识别图")]
    [SerializeField] private Text trackingHintText;

    [Header("按钮")]
    [SerializeField] private Button startButton;
    [SerializeField] private Button nextLevelButton;
    [SerializeField] private Button restartButton;
    [SerializeField] private Button mainMenuButton;
    [SerializeField] private Button playAgainButton;

    private LevelManager levelManager;

    /// <summary>
    /// 由 LevelManager 在 Start 时调用，完成按钮绑定。
    /// </summary>
    public void Initialize(LevelManager manager)
    {
        levelManager = manager;
        ApplyChineseFont();
        ImproveTouchTargets();
        BindButtons();
        ForceMainMenuState();
        HideTrackingHint();
    }

    /// <summary>
    /// 扩大按钮点击区域，关闭全屏面板对射线的拦截。
    /// </summary>
    private void ImproveTouchTargets()
    {
        if (mainMenuPanel != null)
        {
            Image panelBackground = mainMenuPanel.GetComponent<Image>();
            if (panelBackground != null)
                panelBackground.raycastTarget = false;
        }

        EnlargeButtonHitArea(startButton, new Vector2(280f, 72f));
        EnlargeButtonHitArea(playAgainButton, new Vector2(280f, 72f));
    }

    private static void EnlargeButtonHitArea(Button button, Vector2 size)
    {
        if (button == null)
            return;

        RectTransform rect = button.GetComponent<RectTransform>();
        if (rect != null)
            rect.sizeDelta = size;
    }

    /// <summary>
    /// 强制显示主菜单、隐藏其他面板（修正场景中 Panel 默认激活的问题）。
    /// </summary>
    public void ForceMainMenuState()
    {
        SetPanelActive(mainMenuPanel, true);
        SetPanelActive(gameplayPanel, false);
        SetPanelActive(levelCompletePanel, false);
        SetPanelActive(allCompletePanel, false);
        SetPanelBackgroundVisible(gameplayPanel, false);
    }

    /// <summary>
    /// 把本 Canvas 下所有 Text / TMP 设为中文字体。
    /// </summary>
    private void ApplyChineseFont()
    {
        UIFontInitializer initializer = GetComponent<UIFontInitializer>();
        if (initializer == null)
            initializer = gameObject.AddComponent<UIFontInitializer>();

        initializer.ApplyFonts();
    }

    private void SetLegacyText(Text textComponent, string content)
    {
        if (textComponent == null)
            return;

        textComponent.text = content;
    }

    private void RefreshDynamicFonts(string dynamicText)
    {
        UIFontInitializer.EnsureTmpCharacters(dynamicText);
        ApplyChineseFont();
    }

    /// <summary>
    /// 绑定所有 UI 按钮的点击事件。
    /// </summary>
    private void BindButtons()
    {
        if (startButton != null)
        {
            startButton.onClick.RemoveListener(OnStartButtonClicked);
            startButton.onClick.AddListener(OnStartButtonClicked);
        }

        if (nextLevelButton != null)
        {
            nextLevelButton.onClick.RemoveListener(OnNextLevelButtonClicked);
            nextLevelButton.onClick.AddListener(OnNextLevelButtonClicked);
        }

        if (restartButton != null)
        {
            restartButton.onClick.RemoveListener(OnRestartButtonClicked);
            restartButton.onClick.AddListener(OnRestartButtonClicked);
        }

        if (mainMenuButton != null)
        {
            mainMenuButton.onClick.RemoveListener(OnMainMenuButtonClicked);
            mainMenuButton.onClick.AddListener(OnMainMenuButtonClicked);
        }

        if (playAgainButton != null)
        {
            playAgainButton.onClick.RemoveListener(OnPlayAgainButtonClicked);
            playAgainButton.onClick.AddListener(OnPlayAgainButtonClicked);
        }
    }

    /// <summary>
    /// 显示开始界面。
    /// </summary>
    public void ShowMainMenu()
    {
        SetPanelActive(mainMenuPanel, true);
        SetPanelActive(gameplayPanel, false);
        SetPanelActive(levelCompletePanel, false);
        SetPanelActive(allCompletePanel, false);
        HideTrackingHint();
    }

    /// <summary>
    /// 显示游戏中 HUD（透明背景，不遮挡 AR 摄像头画面）。
    /// </summary>
    public void ShowGameplayUI(int currentLevel, int totalLevels)
    {
        SetPanelActive(mainMenuPanel, false);
        SetPanelActive(gameplayPanel, true);
        SetPanelActive(levelCompletePanel, false);
        SetPanelActive(allCompletePanel, false);

        // 游戏中 HUD 不应有全屏遮罩，否则会挡住 AR 画面
        SetPanelBackgroundVisible(gameplayPanel, false);

        if (levelInfoText != null)
        {
            int mazeSize = GameConstants.LevelSizes[currentLevel - 1];
            string info = $"关卡 {currentLevel} / {totalLevels}  ({mazeSize}x{mazeSize})";
            SetLegacyText(levelInfoText, info);
            RefreshDynamicFonts(info);
        }
    }

    /// <summary>
    /// 等待 Vuforia 识别到目标图时显示的提示。
    /// </summary>
    public void ShowTrackingHint(string message)
    {
        SetPanelActive(mainMenuPanel, false);
        SetPanelActive(gameplayPanel, true);
        SetPanelBackgroundVisible(gameplayPanel, false);

        if (trackingHintText != null)
        {
            trackingHintText.gameObject.SetActive(true);
            SetLegacyText(trackingHintText, message);
            RefreshDynamicFonts(message);
        }
        else if (levelInfoText != null)
        {
            SetLegacyText(levelInfoText, message);
            RefreshDynamicFonts(message);
        }
    }

    public void HideTrackingHint()
    {
        if (trackingHintText != null)
            trackingHintText.gameObject.SetActive(false);
    }

    /// <summary>
    /// 显示单关通关界面。
    /// </summary>
    public void ShowLevelCompleteUI(int completedLevel)
    {
        SetPanelActive(levelCompletePanel, true);
        SetPanelBackgroundVisible(levelCompletePanel, true);

        if (levelCompleteText != null)
        {
            string message = $"关卡 {completedLevel} 通关！";
            SetLegacyText(levelCompleteText, message);
            RefreshDynamicFonts(message);
        }
    }

    /// <summary>
    /// 显示全部通关界面。
    /// </summary>
    public void ShowAllCompleteUI()
    {
        SetPanelActive(levelCompletePanel, false);
        SetPanelActive(allCompletePanel, true);
        SetPanelBackgroundVisible(allCompletePanel, true);
    }

    private void SetPanelActive(GameObject panel, bool active)
    {
        if (panel != null)
            panel.SetActive(active);
    }

    /// <summary>
    /// 控制面板背景 Image 是否显示（全屏半透明底会挡住 AR 画面）。
    /// </summary>
    private void SetPanelBackgroundVisible(GameObject panel, bool visible)
    {
        if (panel == null)
            return;

        Image background = panel.GetComponent<Image>();
        if (background != null)
            background.enabled = visible;
    }

    // ---- 按钮回调 ----

    private void OnStartButtonClicked()
    {
        Debug.Log("[GameUIManager] 开始按钮被点击");

        if (levelManager == null)
        {
            Debug.LogWarning("GameUIManager: LevelManager 尚未初始化，请检查场景引用。");
            return;
        }

        levelManager.StartGame();
    }

    private void OnNextLevelButtonClicked()
    {
        if (levelManager != null)
            levelManager.GoToNextLevel();
    }

    private void OnRestartButtonClicked()
    {
        if (levelManager != null)
            levelManager.RestartCurrentLevel();
    }

    private void OnMainMenuButtonClicked()
    {
        if (levelManager != null)
            levelManager.ReturnToMainMenu();
    }

    private void OnPlayAgainButtonClicked()
    {
        if (levelManager != null)
            levelManager.StartGame();
    }
}
