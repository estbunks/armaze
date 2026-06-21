using UnityEngine;

/// <summary>
/// 出口触发器。
/// 当小球进入出口 Trigger 区域时，通知 LevelManager 通关。
/// </summary>
[RequireComponent(typeof(Collider))]
public class ExitTrigger : MonoBehaviour
{
    private LevelManager levelManager;
    private bool hasTriggered;

    private void Awake()
    {
        // 从场景中查找 LevelManager
        levelManager = FindObjectOfType<LevelManager>();
        if (levelManager == null)
        {
            Debug.LogError("ExitTrigger: 场景中未找到 LevelManager！");
        }
    }

    /// <summary>
    /// 由 MazeGenerator 在创建出口时调用（预留扩展接口）。
    /// </summary>
    public void Initialize(MazeGenerator generator)
    {
        // 出口创建时刷新 LevelManager 引用
        if (levelManager == null)
            levelManager = FindObjectOfType<LevelManager>();
    }

    private void OnTriggerEnter(Collider other)
    {
        // 防止重复触发
        if (hasTriggered)
            return;

        // 检测是否是小球（通过 Tag 判断）
        if (!other.CompareTag(GameConstants.BallTag))
            return;

        if (levelManager == null)
            return;

        hasTriggered = true;
        levelManager.OnLevelComplete();
    }

    /// <summary>
    /// 新关卡开始时重置触发状态。
    /// </summary>
    public void ResetTrigger()
    {
        hasTriggered = false;
    }
}
