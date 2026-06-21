using System.Text;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 启动时把 Canvas 下所有 UI 文字换成中文字体。
/// 同时支持 Legacy Text 和 TextMeshPro（按钮默认用 TMP）。
/// </summary>
[DefaultExecutionOrder(-300)]
public class UIFontInitializer : MonoBehaviour
{
    [Tooltip("勾选则优先从 Resources/Fonts/ 加载字体（适合真机）")]
    [SerializeField] private bool preferResourcesFont = true;

    private static TMP_FontAsset cachedTmpFont;

    private void Awake()
    {
        ApplyFonts();
    }

    private void Start()
    {
        // 再执行一次，确保其他脚本初始化后文字也正确显示。
        ApplyFonts();
    }

    /// <summary>
    /// 对当前节点下所有 Text / TextMeshProUGUI 应用中文字体。
    /// </summary>
    public void ApplyFonts()
    {
        Font legacyFont = preferResourcesFont
            ? ChineseFontProvider.GetResourcesFont()
            : ChineseFontProvider.GetBestFont();

        Text[] legacyTexts = GetComponentsInChildren<Text>(true);
        foreach (Text text in legacyTexts)
        {
            if (text == null)
                continue;

            text.font = legacyFont;
        }

        TextMeshProUGUI[] tmpTexts = GetComponentsInChildren<TextMeshProUGUI>(true);
        if (tmpTexts.Length == 0)
            return;

        string characterSet = BuildCharacterSet(tmpTexts);
        TMP_FontAsset tmpFont = GetOrCreateTmpFont(legacyFont, characterSet);

        foreach (TextMeshProUGUI tmpText in tmpTexts)
        {
            if (tmpText == null)
                continue;

            tmpText.font = tmpFont;
            tmpText.ForceMeshUpdate(true);
        }
    }

    /// <summary>
    /// 确保动态文案中的字符已写入 TMP 字体图集。
    /// </summary>
    public static void EnsureTmpCharacters(string text)
    {
        if (string.IsNullOrEmpty(text) || cachedTmpFont == null)
            return;

        cachedTmpFont.TryAddCharacters(text);
    }

    private static string BuildCharacterSet(TextMeshProUGUI[] tmpTexts)
    {
        StringBuilder builder = new StringBuilder(ChineseFontProvider.GameCharacterSet);

        foreach (TextMeshProUGUI tmpText in tmpTexts)
        {
            if (tmpText != null && !string.IsNullOrEmpty(tmpText.text))
                builder.Append(tmpText.text);
        }

        return builder.ToString();
    }

    private static TMP_FontAsset GetOrCreateTmpFont(Font sourceFont, string characterSet)
    {
        if (cachedTmpFont == null)
        {
            cachedTmpFont = TMP_FontAsset.CreateFontAsset(
                sourceFont,
                90,
                9,
                GlyphRenderMode.SDFAA,
                2048,
                2048,
                AtlasPopulationMode.Dynamic);
        }

        cachedTmpFont.TryAddCharacters(characterSet, out string missingCharacters);
        if (!string.IsNullOrEmpty(missingCharacters))
            Debug.LogWarning($"[UIFontInitializer] 未能写入 TMP 字体图集的字符：{missingCharacters}");

        return cachedTmpFont;
    }
}
