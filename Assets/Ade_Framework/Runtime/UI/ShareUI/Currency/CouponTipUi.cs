using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 「兑换票」说明弹窗。
/// <para>纯展示，文案（标题 / 来源说明 / 用途说明 / 按钮文字）全部写在预制体里。</para>
/// </summary>
public sealed class CouponTipUi : CurrencyTipPopup
{
    [Header("交互")]
    [Tooltip("底部「知道了」按钮，点一下关掉弹窗。")]
    [SerializeField] private Button confirmBut;

    /// <summary>打开「兑换票」弹窗。</summary>
    public static void Show()
    {
        ShowPopup<CouponTipUi>(nameof(CouponTipUi));
    }

    public override void Init()
    {
        base.Init();
        if (confirmBut != null)
            AddClickEvent(confirmBut, Close);
    }
}
