using Ade_Framework;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 货币说明弹窗基类（金币 / 兑换票各一个独立预制体）。
/// <para>
/// 版式和多有文案都写在预制体里：脚本<b>不设置任何文字</b>，
/// 要改标题、说明、按钮文字，直接选中对应的 TMP 组件在 Inspector 里改就行。
/// </para>
/// <para>
/// 脚本只负责：关闭按钮 / 点遮罩关闭 / 打开时放大 / 关闭时缩小。
/// </para>
/// </summary>
public abstract class CurrencyTipPopup : UIBase
{
    // 本类已有自己的缩放动效（只缩放卡片、不缩放遮罩），关闭基类统一动效避免叠播
    protected override bool UsePopupAnimation { get { return false; } }

    [Header("交互")]
    [Tooltip("右上角关闭按钮。")]
    [SerializeField] protected Button closeBut;
    [Tooltip("点击黑色遮罩关闭。")]
    [SerializeField] protected Button maskBut;

    [Header("弹出 / 收起缩放动效（只缩放卡片，不缩放黑色遮罩）")]
    [Tooltip("要缩放的卡片节点。")]
    [SerializeField] protected RectTransform panelRoot;
    [Tooltip("起始缩放，越小弹得越明显。")]
    [SerializeField] protected float openScaleFrom = 0.6f;
    [Tooltip("放大到原始大小所需时间（秒）。")]
    [SerializeField] protected float openScaleDuration = 0.32f;
    [Tooltip("回弹强度，越大末尾冲过头越明显。")]
    [SerializeField] protected float openScaleBounce = 3.2f;
    [Tooltip("关闭时缩小到的比例。")]
    [SerializeField] protected float closeScaleTo = 0.75f;
    [Tooltip("关闭缩小时间（秒）。")]
    [SerializeField] protected float closeScaleDuration = 0.14f;

    private bool isClosing;

    public override void Init()
    {
        base.Init();
        if (closeBut != null) AddClickEvent(closeBut, Close);
        if (maskBut != null) AddClickEvent(maskBut, Close);
    }

    public override void Open()
    {
        Open(null);
    }

    public override void Open(object[] data1)
    {
        // 上一次关闭的缩小动画可能还没播完，直接取消，避免关到一半又被拉回来
        isClosing = false;
        gameObject.SetActive(true);
        base.Open();
        PlayOpenScale();
    }

    /// <summary>关闭：卡片先缩小，再整体隐藏。</summary>
    public override void Close()
    {
        if (isClosing)
            return;
        isClosing = true;

        // 缩小期间不要让玩家再点到按钮
        if (canvasGroup != null)
            canvasGroup.blocksRaycasts = false;

        if (panelRoot != null && closeScaleDuration > 0.001f)
            UIPanelPopAnim.Shrink(panelRoot, FitScale(closeScaleTo, 0.75f), closeScaleDuration, HideSelf);
        else
            HideSelf();
    }

    private void HideSelf()
    {
        isClosing = false;
        base.Close();
        gameObject.SetActive(false);
    }

    /// <summary>打开动效：卡片从 openScaleFrom 弹到 1，末尾回弹。</summary>
    private void PlayOpenScale()
    {
        if (panelRoot == null)
            return;

        UIPanelPopAnim.Pop(panelRoot,
            FitScale(openScaleFrom, 0.6f),
            openScaleDuration > 0.01f ? openScaleDuration : 0.32f,
            openScaleBounce > 0.1f ? openScaleBounce : 3.2f);
    }

    private static float FitScale(float value, float fallback)
    {
        return (value > 0.01f && value < 1f) ? value : fallback;
    }

    /// <summary>
    /// 按名字找到弹窗并打开。
    /// 这里走 FindUI + Open，和 GlobalCanvas.OpenUI 的区别是不触发插屏广告
    /// （OpenUI 每次都会 ShowInterstitiaAd，点个币条弹广告体验太差）。
    /// </summary>
    protected static T ShowPopup<T>(string uiName) where T : CurrencyTipPopup
    {
        if (GlobalCanvas.Instance == null)
            return null;

        T ui = GlobalCanvas.Instance.FindUI<T>(uiName);
        if (ui == null)
            return null;

        ui.Open();
        return ui;
    }
}
