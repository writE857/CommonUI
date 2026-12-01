using TMPro;
using UnityEngine;

/// <summary>
/// 体力 / 兑换票 / 金币的统一富文本工具：用 TMP 图集里的 sprite 标签把图标嵌进文字里，
/// 这样数值和图标是一段文字，改文案不用动 Image 节点。
/// 图集资源放在 Assets/Resources/CurrencyIconsAtlas.asset（sprite 名：energy / ticket / coin）。
/// </summary>
public static class CurrencyRichText
{
    private const string AtlasPath = "CurrencyIconsAtlas";
    private static TMP_SpriteAsset _atlas;
    private static bool _lookedUp;

    public static TMP_SpriteAsset Atlas
    {
        get
        {
            if (!_lookedUp)
            {
                _lookedUp = true;
                _atlas = Resources.Load<TMP_SpriteAsset>(AtlasPath);
                if (_atlas == null) Debug.LogWarning("[CurrencyRichText] sprite atlas missing: " + AtlasPath);
            }
            return _atlas;
        }
    }

    /// <summary>给 TMP 组件绑定货币图集，使 &lt;sprite name=...&gt; 标签生效。</summary>
    public static void Bind(TMP_Text text)
    {
        if (text == null) return;
        TMP_SpriteAsset atlas = Atlas;
        if (atlas != null && text.spriteAsset != atlas) text.spriteAsset = atlas;
    }

    public static string Energy(string value) => Icon("energy", value);
    public static string Ticket(string value) => Icon("ticket", value);
    public static string Coin(string value) => Icon("coin", value);
    public static string Energy(int value) => Energy(value.ToString());
    public static string Ticket(int value) => Ticket(value.ToString());
    public static string Coin(int value) => Coin(value.ToString());

    public static string Icon(string name, string value)
    {
        return $"<sprite name={name}> {value}";
    }
}
