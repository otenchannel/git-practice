using UnityEngine;

// 画面の文字に使う日本語フォント。Assets/Resources/Fonts/ipag.ttf(IPAゴシック)があれば、それを使う。
// Questには、日本語の標準フォントが無い場合があるため、同梱を勧める(ライセンス文書も、同じフォルダに置く)。
public static class UiFont
{
    static Font cached;

    public static Font Get()
    {
        if (cached != null) return cached;
        cached = Resources.Load<Font>("Fonts/ipag");
        if (cached == null)
            cached = Font.CreateDynamicFontFromOSFont(new[] { "Yu Gothic UI", "Meiryo", "Noto Sans CJK JP", "Noto Sans JP", "Droid Sans Fallback", "Arial" }, 34);
        if (cached == null) cached = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        return cached;
    }
}
