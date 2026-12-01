using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>收购订单的图标、车辆和数量标签。</summary>
public sealed class OrderCardView : MonoBehaviour
{
    /// <summary>
    /// 订单徽章底色。全部订单位共用暖色标签牌，
    /// 不再按槽位分红 / 蓝 / 橙——否则同一张图会被染成三种颜色。
    /// </summary>
    public static readonly Color BadgeTint = new Color(1f, 0.84f, 0.50f, 1f);

    public Image avatar;
    public Image icon;
    public Image countBadge;
    /// <summary>卡片上的三轮车，五张静态图由 <see cref="OrderCartArt"/> 轮换。</summary>
    public Image tricycleImage;
    public TMP_Text needText;
    public TMP_Text progressText;
    public GameObject lockedMask;

    internal Button EnsureUnlockButton(UITheme theme, TMP_FontAsset font)
    {
        if (lockedMask != null && lockedMask.TryGetComponent(out Button existing))
            return existing;

        Image plate = lockedMask != null ? lockedMask.GetComponent<Image>() : null;
        if (plate == null)
            plate = UIWidgets.Image("Locked", transform, Color.white, null);
        lockedMask = plate.gameObject;
        plate.sprite = theme != null ? theme.popupRowSprite ?? theme.roundedSprite : null;
        plate.color = new Color(0.39f, 0.29f, 0.21f, 1f);
        plate.type = plate.sprite != null && plate.sprite.border.sqrMagnitude > 0f
            ? Image.Type.Sliced : Image.Type.Simple;
        plate.raycastTarget = true;
        RectTransform rect = plate.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(246f, 110f);
        rect.anchoredPosition = new Vector2(0f, 10f);

        TMP_Text label = UIWidgets.Text("Label", rect, "视频解锁", 36f,
            new Color(1f, 0.93f, 0.75f), TextAlignmentOptions.Center, font);
        label.fontStyle = FontStyles.Bold;
        label.raycastTarget = false;
        Button button = lockedMask.AddComponent<Button>();
        button.targetGraphic = plate;
        return button;
    }

    public static void EnsureFishIconBackground(RectTransform viewport)
    {
        Transform badge = viewport.parent;
        if (badge.Find("FishIconBackground") != null) return;

        Sprite sprite = PondPlayArt.OrderIconBackground;
        if (sprite == null) return;

        Image background = UIWidgets.Image("FishIconBackground", badge, Color.white, sprite);
        background.type = Image.Type.Simple;
        RectTransform rect = background.rectTransform;
        rect.anchorMin = rect.anchorMax = viewport.anchorMin;
        rect.pivot = viewport.pivot;
        rect.sizeDelta = viewport.sizeDelta + new Vector2(4f, 4f);
        rect.anchoredPosition = viewport.anchoredPosition;
        rect.SetSiblingIndex(viewport.GetSiblingIndex());
    }
}

/// <summary>
/// 订单卡三轮车美术：五张静态图，用洗牌袋轮换。
/// 每次取车从袋里摸一张，五辆都摸完之后才重新洗袋，
/// 所以订单卡同时刷新时不会连着出同一辆，也不会长期只出其中几辆。
/// </summary>
public static class OrderCartArt
{
    private const string ResourcePath = "PondPlay/tricycle_";
    public const int Count = 5;

    private static readonly Sprite[] Sprites = new Sprite[Count];
    private static readonly List<int> Bag = new List<int>(Count);
    private static bool _loaded;

    /// <summary>取下一辆车的图；素材缺失时返回 null，由调用方决定是否隐藏。</summary>
    public static Sprite Next()
    {
        EnsureLoaded();
        if (Bag.Count == 0) Refill();
        int last = Bag.Count - 1;
        int index = Bag[last];
        Bag.RemoveAt(last);
        return index >= 0 && index < Count ? Sprites[index] : null;
    }

    public static Sprite Get(int index)
    {
        EnsureLoaded();
        return index >= 0 && index < Count ? Sprites[index] : null;
    }

    private static void Refill()
    {
        for (int i = 0; i < Count; i++) Bag.Add(i);
        for (int i = Bag.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            int swap = Bag[i];
            Bag[i] = Bag[j];
            Bag[j] = swap;
        }
    }

    private static void EnsureLoaded()
    {
        if (_loaded) return;
        _loaded = true;
        for (int i = 0; i < Count; i++)
            Sprites[i] = Resources.Load<Sprite>(ResourcePath + i);
    }
}
