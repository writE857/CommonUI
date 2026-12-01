using Ade_Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Displays platform-confirmed coupons plus locally earned frontend coupons.
/// </summary>
public sealed class CreditsUnm : MonoBehaviour
{
    [SerializeField] private TMP_Text targetText;
    [SerializeField] private string format = "{0}";

    /// <summary>
    /// 点击币条（打开兑换票说明弹窗）
    /// </summary>
    [SerializeField] private Button unfoldBut;
    /// <summary>
    /// 旧气泡的“有消息提示”红点（气泡已废弃，运行时会被隐藏）
    /// </summary>
    [SerializeField] private Image newsImg;
    /// <summary>
    /// 旧的气泡内容（已废弃，运行时会被隐藏）
    /// </summary>
    [SerializeField] private GameObject contentImg;

    private AdeSDK sdk;

    private void Awake()
    {
        // 气泡形式已废弃：气泡常驻隐藏，点击币条改为打开说明弹窗。
        if (contentImg != null)
            contentImg.gameObject.SetActive(false);

        unfoldBut.onClick.AddListener(OpenTipWindow);
        CacheTarget();
    }

    /// <summary>打开兑换票弹窗（版式、文案都在 CouponTipUi 预制体里）。</summary>
    private void OpenTipWindow()
    {
        // 打开过一次就把“有消息”红点去掉，和以前点开气泡的效果一致。
        if (newsImg != null)
            newsImg.gameObject.SetActive(false);

        CouponTipUi.Show();
    }

    private void OnEnable()
    {
        CacheTarget();
        sdk = AdeSDK.Instance;
        sdk.JczwDisplayedCouponBalanceChanged += UpdateText;
        UpdateText(sdk.JczwDisplayedCouponBalance);
    }

    private void OnDisable()
    {
        if (sdk != null)
            sdk.JczwDisplayedCouponBalanceChanged -= UpdateText;

        sdk = null;
    }

    private void UpdateText(int value)
    {
        if (targetText == null)
            return;

        targetText.text = string.Format(format, Mathf.Max(0, value));
    }

    private void CacheTarget()
    {
        if (targetText == null)
            targetText = GetComponentInChildren<TMP_Text>(true);
    }
}
