using UnityEngine;

/// <summary>
/// 全局常量定义，方便统一修改迷宫尺寸、物理参数等。
/// </summary>
public static class GameConstants
{
    /// <summary>小球标签，用于出口检测</summary>
    public const string BallTag = "Ball";

    /// <summary>各关卡迷宫尺寸（必须为奇数）</summary>
    public static readonly int[] LevelSizes = { 5, 7, 9, 11, 13 };

    /// <summary>每个格子在世界空间中的边长（米）</summary>
    public const float CellSize = 0.15f;

    /// <summary>墙体高度（米）</summary>
    public const float WallHeight = 0.08f;

    /// <summary>四周边墙厚度（米）</summary>
    public const float PerimeterWallThickness = 0.02f;

    /// <summary>顶部透明盖板厚度（米）</summary>
    public const float CeilingThickness = 0.012f;

    /// <summary>地面厚度（米）</summary>
    public const float GroundThickness = 0.02f;

    /// <summary>小球半径（米）</summary>
    public const float BallRadius = 0.035f;

    /// <summary>
    /// 重力强度倍率。
    /// 小球受力 = 真实重力在迷宫平面上的投影 × 此倍率。
    /// </summary>
    public const float GravityMultiplier = 1.2f;

    /// <summary>小球在迷宫平面上的最大滚动速度（米/秒）</summary>
    public const float MaxBallSpeed = 2.5f;

    /// <summary>迷宫生成失败时的最大重试次数</summary>
    public const int MaxMazeGenerationAttempts = 20;
}
