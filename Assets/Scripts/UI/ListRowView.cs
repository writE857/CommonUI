using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 列表弹窗的一行。排行 / 任务 / 图鉴三种排版共用同一批节点，
/// 按 <see cref="ListRowStyle"/> 显隐并重排位置，避免为每个界面各写一套条目。
/// </summary>
public sealed class ListRowView : MonoBehaviour
{
    public GameObject rowBackground;
    public Image rowImage;
    public GameObject rankNode;
    public TMP_Text rankText;
    public GameObject iconNode;
    public Image icon;
    public GameObject bulletNode;
    public Image bullet;
    public TMP_Text title;
    public TMP_Text subtitle;
    public TMP_Text value;
    public GameObject rewardBoxNode;
    public Image rewardBox;
    public Image rewardGlyph;
    public TMP_Text reward;
    public TMP_Text rewardName;
    public GameObject progressNode;
    public Image progressTrack;
    public Image progressFill;
    public TMP_Text progressText;
    public Button action;
    public Image actionImage;
    public TMP_Text actionLabel;

    /// <summary>整行点击区（叠在行底板上），用于「点条目进入下一级」的一级目录。</summary>
    public Button rowButton;

    /// <summary>行尾的「&gt;」箭头，提示该行可以点开。</summary>
    public TMP_Text arrow;

    /// <summary>行底板默认色 / 任务卡片的底色（由主题写入）。</summary>
    public Color rowColor = new Color(0.88f, 0.88f, 0.88f, 1f);
    public Color taskCardColor = new Color(0.92f, 0.92f, 0.92f, 1f);

    /// <summary>操作按钮不可点时的底色（由主题写入）。</summary>
    public Color actionDisabledColor = new Color(0.78f, 0.78f, 0.78f, 1f);

    /// <summary>任务卡片行高（比排行 / 图鉴行更高，放得下奖励方块和胶囊按钮）。</summary>
    public float taskRowHeight = 184f;

    private RectTransform _rankRt;
    private RectTransform _iconRt;
    private RectTransform _bulletRt;
    private RectTransform _titleRt;
    private RectTransform _subtitleRt;
    private RectTransform _valueRt;
    private RectTransform _rewardBoxRt;
    private RectTransform _rewardNameRt;
    private RectTransform _progressRt;
    private RectTransform _progressTextRt;
    private RectTransform _actionRt;
    private RectTransform _arrowRt;
    private RectTransform _rootRt;
    private LayoutElement _layout;
    private ListRowStyle _style = ListRowStyle.Rank;

    private void Awake()
    {
        CacheRects();
    }

    private void CacheRects()
    {
        _rootRt = (RectTransform)transform;
        _layout = GetComponent<LayoutElement>();
        _rankRt = rankNode != null ? rankNode.GetComponent<RectTransform>() : null;
        _iconRt = iconNode != null ? iconNode.GetComponent<RectTransform>() : null;
        _bulletRt = bulletNode != null ? bulletNode.GetComponent<RectTransform>() : null;
        _titleRt = title != null ? title.rectTransform : null;
        _subtitleRt = subtitle != null ? subtitle.rectTransform : null;
        _valueRt = value != null ? value.rectTransform : null;
        _rewardBoxRt = rewardBoxNode != null ? rewardBoxNode.GetComponent<RectTransform>() : null;
        _rewardNameRt = rewardName != null ? rewardName.rectTransform : null;
        _progressRt = progressNode != null ? progressNode.GetComponent<RectTransform>() : null;
        _progressTextRt = progressText != null ? progressText.rectTransform : null;
        _actionRt = action != null ? action.GetComponent<RectTransform>() : null;
        _arrowRt = arrow != null ? arrow.rectTransform : null;
    }

    /// <summary>按风格重排节点并显隐不适用的部分。</summary>
    public void ApplyStyle(ListRowStyle style)
    {
        if (_titleRt == null) CacheRects();
        _style = style;

        switch (style)
        {
            case ListRowStyle.Rank:
                // 名次徽章 → 头像 → 昵称/副标题 → 右侧分数，一条横向信息流。
                Show(_rankRt, true);
                Show(_iconRt, true);
                Show(_bulletRt, false);
                Show(_rewardBoxRt, false);
                Show(_rewardNameRt, false);
                Show(_valueRt, true);
                Show(_progressRt, false);
                Show(_progressTextRt, false);
                Show(_actionRt, false);
                Show(_arrowRt, false);
                SetRowClickable(false);
                SetRowHeight(132f);

                PlaceFixed(_rankRt, new Vector2(0f, 0.5f), new Vector2(72f, 72f), new Vector2(48f, 0f));
                PlaceFixed(_iconRt, new Vector2(0f, 0.5f), new Vector2(104f, 104f), new Vector2(146f, 0f));
                Place(_titleRt, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(212f, -22f), new Vector2(-196f, 20f));
                Place(_subtitleRt, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(212f, -58f), new Vector2(-196f, -28f));
                PlaceFixed(_valueRt, new Vector2(1f, 0.5f), new Vector2(170f, 60f), new Vector2(-95f, 0f));
                break;

            case ListRowStyle.Task:
                // 参考图任务卡片：上行「· 任务名 （进度）」+ 右侧胶囊按钮；
                // 下一行左侧白色奖励方块（图标 + 右下角数量），右侧奖励名。
                Show(_rankRt, false);
                Show(_iconRt, false);
                Show(_bulletRt, true);
                Show(_rewardBoxRt, true);
                Show(_rewardNameRt, true);
                Show(_valueRt, false);
                Show(_progressRt, false);
                Show(_progressTextRt, true);
                Show(_actionRt, true);
                Show(_arrowRt, false);
                SetRowClickable(false);
                SetRowHeight(taskRowHeight);

                PlaceFixed(_bulletRt, new Vector2(0f, 1f), new Vector2(18f, 18f), new Vector2(34f, -32f));
                PlaceFixed(_titleRt, new Vector2(0f, 1f), new Vector2(280f, 44f), new Vector2(192f, -32f));
                PlaceFixed(_progressTextRt, new Vector2(0f, 1f), new Vector2(130f, 40f), new Vector2(400f, -32f));
                PlaceFixed(_rewardBoxRt, new Vector2(0f, 1f), new Vector2(100f, 100f), new Vector2(74f, -114f));
                PlaceFixed(_rewardNameRt, new Vector2(0f, 1f), new Vector2(280f, 40f), new Vector2(280f, -104f));
                PlaceFixed(_actionRt, new Vector2(1f, 0.5f), new Vector2(200f, 84f), new Vector2(-124f, 0f));
                break;

            case ListRowStyle.Gallery:
                // 收录数量与进度条并列，副标题单独占一行。
                Show(_rankRt, false);
                Show(_iconRt, true);
                Show(_bulletRt, false);
                Show(_rewardBoxRt, false);
                Show(_rewardNameRt, false);
                Show(_valueRt, false);
                Show(_progressRt, true);
                Show(_progressTextRt, true);
                Show(_actionRt, false);
                Show(_arrowRt, true);
                SetRowHeight(148f);

                PlaceFixed(_iconRt, new Vector2(0f, 0.5f), new Vector2(116f, 116f), new Vector2(76f, 0f));
                Place(_titleRt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(156f, -60f), new Vector2(-78f, -16f));
                Place(_subtitleRt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(156f, -95f), new Vector2(-78f, -59f));
                Place(_progressRt, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(156f, 28f), new Vector2(-162f, 44f));
                PlaceFixed(_progressTextRt, new Vector2(1f, 0f), new Vector2(68f, 34f), new Vector2(-118f, 36f));
                PlaceFixed(_arrowRt, new Vector2(1f, 0.5f), new Vector2(44f, 52f), new Vector2(-38f, 0f));

                if (title != null)
                {
                    title.alignment = TextAlignmentOptions.MidlineLeft;
                    title.fontStyle = FontStyles.Bold;
                    title.characterSpacing = 0f;
                    title.enableAutoSizing = true;
                    title.fontSizeMin = 26f;
                    title.fontSizeMax = 36f;
                }
                if (subtitle != null)
                {
                    subtitle.alignment = TextAlignmentOptions.MidlineLeft;
                    subtitle.enableWordWrapping = false;
                    subtitle.richText = true;
                    subtitle.enableAutoSizing = true;
                    subtitle.fontSizeMin = 18f;
                    subtitle.fontSizeMax = 24f;
                    CurrencyRichText.Bind(subtitle);
                }
                if (progressTrack != null) progressTrack.color = new Color32(217, 197, 159, 255);
                if (progressFill != null) progressFill.color = new Color32(92, 134, 95, 255);
                SetRowClickable(true);
                break;
        }

        // 名次徽章文字始终居中；数值与奖励靠右。
        if (rankText != null) rankText.alignment = TextAlignmentOptions.Center;
        if (value != null) value.alignment = TextAlignmentOptions.Right;
        if (reward != null) reward.alignment = TextAlignmentOptions.BottomRight;
        if (rewardName != null) rewardName.alignment = TextAlignmentOptions.MidlineLeft;
        if (progressText != null)
            progressText.alignment = style == ListRowStyle.Gallery ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft;
    }

    /// <summary>把一行数据填进节点；空字段自动隐藏对应节点。</summary>
    public void Bind(ListRowData data, Color accent, Color textPrimary, Color textSecondary)
    {
        if (title != null)
        {
            title.text = data.title ?? string.Empty;
            title.color = textPrimary;
        }
        if (subtitle != null)
        {
            subtitle.text = data.subtitle ?? string.Empty;
            subtitle.color = textSecondary;
            subtitle.gameObject.SetActive(_style != ListRowStyle.Task && !string.IsNullOrEmpty(data.subtitle));
        }

        // 任务卡片整体换一层更浅的底色，和白色面板拉开层次。
        if (rowImage != null) rowImage.color = _style == ListRowStyle.Task ? taskCardColor : rowColor;
        if (bulletNode != null) bulletNode.SetActive(_style == ListRowStyle.Task);
        if (bullet != null) bullet.color = accent;

        // 只有当前风格允许的槽位才允许按数据显隐，避免 Bind 覆盖 ApplyStyle 的排布结果。
        bool rankOn = _style == ListRowStyle.Rank && data.rank > 0;
        if (rankNode != null) rankNode.SetActive(rankOn);
        if (rankOn && rankText != null)
        {
            rankText.text = data.rank.ToString();
            rankText.color = accent;
        }

        if (iconNode != null) iconNode.SetActive(_style != ListRowStyle.Task && data.icon);
        if (icon != null && data.iconSprite != null)
        {
            icon.sprite = data.iconSprite;
            icon.type = Image.Type.Simple;
            icon.preserveAspect = true;
            if (_style == ListRowStyle.Gallery) icon.color = Color.white;
        }

        bool valueOn = _style == ListRowStyle.Rank && !string.IsNullOrEmpty(data.value);
        if (value != null)
        {
            value.gameObject.SetActive(valueOn);
            if (valueOn)
            {
                value.text = data.value;
                value.color = accent;
            }
        }

        bool rewardOn = _style == ListRowStyle.Task && !string.IsNullOrEmpty(data.reward);
        if (rewardBoxNode != null) rewardBoxNode.SetActive(rewardOn);
        if (rewardName != null)
        {
            bool nameOn = rewardOn && !string.IsNullOrEmpty(data.rewardName);
            rewardName.gameObject.SetActive(nameOn);
            if (nameOn)
            {
                rewardName.text = data.rewardName;
                rewardName.color = textSecondary;
            }
        }
        if (reward != null)
        {
            reward.gameObject.SetActive(rewardOn);
            if (rewardOn)
            {
                reward.text = data.reward;
                reward.color = textPrimary;
            }
        }

        // 图鉴显示进度条 + 进度文字；任务只显示进度文字；排行都不显示。
        bool progressBarOn = _style == ListRowStyle.Gallery && data.progress >= 0f;
        bool progressOn = (_style == ListRowStyle.Gallery || _style == ListRowStyle.Task) && data.progress >= 0f;
        if (progressNode != null) progressNode.SetActive(progressBarOn);
        if (progressText != null)
        {
            progressText.gameObject.SetActive(progressOn);
            if (progressOn)
            {
                progressText.text = data.progressText ?? string.Empty;
                progressText.color = _style == ListRowStyle.Gallery ? textPrimary : textSecondary;
            }
        }
        if (progressBarOn && progressFill != null) progressFill.fillAmount = Mathf.Clamp01(data.progress);

        bool actionOn = _style == ListRowStyle.Task && data.action;
        if (action != null)
        {
            action.gameObject.SetActive(actionOn);
            if (actionOn)
            {
                if (actionLabel != null) actionLabel.text = data.actionLabel ?? string.Empty;
                action.interactable = data.actionEnabled;
                if (actionImage != null)
                    actionImage.color = data.actionEnabled ? Color.white : actionDisabledColor;
            }
        }
    }

    /// <summary>行高：任务卡片比其余风格高，改 LayoutElement 才会让 VerticalLayoutGroup 跟着排。</summary>
    private void SetRowHeight(float height)
    {
        if (_rootRt == null) CacheRects();
        if (_layout != null)
        {
            _layout.preferredHeight = height;
            _layout.minHeight = height;
        }
        if (_rootRt != null) _rootRt.sizeDelta = new Vector2(_rootRt.sizeDelta.x, height);
    }

    private static void Place(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
    {
        if (rt == null) return;
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;
    }

    private static void PlaceFixed(RectTransform rt, Vector2 anchor, Vector2 size, Vector2 position)
    {
        if (rt == null) return;
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = position;
    }

    private static void Show(RectTransform rt, bool visible)
    {
        if (rt != null && rt.gameObject.activeSelf != visible) rt.gameObject.SetActive(visible);
    }

    /// <summary>整行是否可点：一级目录（点击进入图鉴详情）才启用。</summary>
    private void SetRowClickable(bool clickable)
    {
        if (rowButton == null) return;
        rowButton.interactable = clickable;
        if (rowButton.targetGraphic != null)
        {
            // 不可点时整行不接收射线，避免挡住行内其它控件。
            Image graphic = rowButton.targetGraphic as Image;
            if (graphic != null) graphic.raycastTarget = clickable;
        }
    }
}
