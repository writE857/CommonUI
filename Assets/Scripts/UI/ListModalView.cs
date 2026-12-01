using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 列表型弹窗：半透明遮罩 + 居中面板 + 标题 + 右上关闭 + 可滚动列表 + 空态提示。
/// 面板尺寸在运行时按画布宽度钳制，窄视口下不会被切掉关闭按钮。
/// </summary>
public sealed class ListModalView : MonoBehaviour
{
    [Header("面板")]
    public RectTransform card;
    public CanvasGroup group;
    public TMP_Text title;
    public Button close;
    public Button backdrop;
    public UIPopAnim popAnim;

    [Header("列表")]
    public ScrollRect scroll;
    public RectTransform viewport;
    public RectTransform content;
    public ListRowView rowTemplate;

    [Header("空态")]
    public GameObject emptyNode;
    public TMP_Text emptyLabel;

    [Header("样式")]
    public ListRowStyle style = ListRowStyle.Rank;
    public Color accent = new Color(0.07f, 0.07f, 0.07f, 1f);
    public Color textPrimary = new Color(0.07f, 0.07f, 0.07f, 1f);
    public Color textSecondary = new Color(0.42f, 0.42f, 0.42f, 1f);

    /// <summary>
    /// 条目点击回调，参数是行序号。只有整行可点的风格（一级目录）才会触发。
    /// 图鉴一级目录用它打开二级网格页；排行榜 / 任务不设，保持 null。
    /// </summary>
    public System.Action<int> onRowClicked;

    /// <summary>行内操作按钮（任务「领取」）的点击回调，提供行序号和按钮。</summary>
    public System.Action<int, Transform> onActionClicked;

    private readonly List<ListRowView> _rows = new List<ListRowView>();

    private void OnEnable()
    {
        ApplyResponsive();
    }

    /// <summary>按运行时画布尺寸钳制面板，保证标题、关闭按钮始终在屏内。</summary>
    public void ApplyResponsive()
    {
        if (card == null) return;
        RectTransform parent = card.parent as RectTransform;
        if (parent == null) return;

        Vector2 size = card.sizeDelta;
        float maxWidth = parent.rect.width * 0.92f;
        float maxHeight = parent.rect.height * 0.88f;
        if (maxWidth > 0f && size.x > maxWidth) size.x = maxWidth;
        if (maxHeight > 0f && size.y > maxHeight) size.y = maxHeight;
        card.sizeDelta = size;
    }

    /// <summary>用一组数据重建列表；行对象复用，避免每次打开都分配。</summary>
    public void SetRows(IList<ListRowData> rows)
    {
        ClearRows();

        int count = rows != null ? rows.Count : 0;
        for (int i = 0; i < count; i++)
        {
            if (rowTemplate == null) break;
            ListRowView row = Instantiate(rowTemplate, content);
            row.gameObject.name = "Row_" + i;
            row.gameObject.SetActive(true);
            row.ApplyStyle(style);
            row.Bind(rows[i], accent, textPrimary, textSecondary);
            row.transform.SetSiblingIndex(i);
            // 整行点击：只有接了回调的行样式（一级目录）才启用。
            if (row.rowButton != null)
            {
                row.rowButton.onClick.RemoveAllListeners();
                if (onRowClicked != null)
                {
                    int index = i;
                    row.rowButton.onClick.AddListener(() => onRowClicked(index));
                }
            }
            // 行内操作按钮（任务领取）。
            if (row.action != null)
            {
                row.action.onClick.RemoveAllListeners();
                if (onActionClicked != null)
                {
                    int index = i;
                    row.action.onClick.AddListener(() => onActionClicked(index, row.action.transform));
                }
            }
            _rows.Add(row);
        }

        if (emptyNode != null) emptyNode.SetActive(count == 0);
        if (emptyLabel != null && count == 0 && string.IsNullOrEmpty(emptyLabel.text))
            emptyLabel.text = "暂无内容";

        if (scroll != null)
        {
            scroll.verticalNormalizedPosition = 1f;
            scroll.horizontalNormalizedPosition = 1f;
        }
    }

    internal void RefreshRows(IList<ListRowData> rows)
    {
        if (rows.Count != _rows.Count)
        {
            SetRows(rows);
            return;
        }

        for (int i = 0; i < _rows.Count; i++)
            _rows[i].Bind(rows[i], accent, textPrimary, textSecondary);
    }

    private void ClearRows()
    {
        for (int i = 0; i < _rows.Count; i++)
            if (_rows[i] != null) Destroy(_rows[i].gameObject);
        _rows.Clear();
    }
}
