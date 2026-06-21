using UnityEngine;

/// <summary>
/// 提供支持中文的字体。
/// Unity 默认 Legacy / LiberationSans TMP 字体不含中文字形，会显示为方块 □。
/// </summary>
public static class ChineseFontProvider
{
    private static Font cachedFont;

    private const string ResourcesFontPath = "Fonts/NotoSansSC-Regular";

    /// <summary>优先使用的系统中文字体名称</summary>
    private static readonly string[] FontCandidates =
    {
        "Microsoft YaHei",
        "SimHei",
        "PingFang SC",
        "Noto Sans CJK SC",
        "Source Han Sans SC",
        "Arial Unicode MS"
    };

    /// <summary>
    /// 游戏中所有可能出现的中文字符（按钮、提示、关卡文案）。
    /// </summary>
    public const string GameCharacterSet =
        "AR重力迷宫开始游戏重试下一关再玩一次关卡通关恭喜全部" +
        "请将摄像头对准打印的识别图目标丢失重新成功自动生成手持" +
        "手持托盘倾斜不是手机对准识别成功后" +
        "0123456789 /()x！，。【】";

    /// <summary>
    /// 优先使用项目内嵌字体，其次系统字体。
    /// </summary>
    public static Font GetBestFont()
    {
        if (cachedFont != null)
            return cachedFont;

        Font resourceFont = Resources.Load<Font>(ResourcesFontPath);
        if (resourceFont != null)
        {
            cachedFont = resourceFont;
            Debug.Log($"[ChineseFontProvider] 使用内嵌字体：{cachedFont.name}");
            return cachedFont;
        }

        return GetChineseFont();
    }

    /// <summary>
    /// 获取可用于显示中文的系统 Font。
    /// </summary>
    public static Font GetChineseFont()
    {
        if (cachedFont != null)
            return cachedFont;

        cachedFont = Font.CreateDynamicFontFromOSFont(FontCandidates, 32);
        if (cachedFont != null)
        {
            Debug.Log($"[ChineseFontProvider] 使用系统中文字体：{cachedFont.name}");
            return cachedFont;
        }

        Debug.LogWarning("[ChineseFontProvider] 未找到中文字体，请确认 Assets/Resources/Fonts/NotoSansSC-Regular.ttf 存在。");
        cachedFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        return cachedFont;
    }

    /// <summary>
    /// 从 Resources 加载项目内嵌字体（真机打包推荐）。
    /// </summary>
    public static Font GetResourcesFont()
    {
        Font resourceFont = Resources.Load<Font>(ResourcesFontPath);
        return resourceFont != null ? resourceFont : GetChineseFont();
    }
}
