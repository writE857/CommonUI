using Ade_Framework;
using TMPro;
using UnityEngine;

/// <summary>
/// 兑换商城弹窗底部「距目标物品还差 N 张票」提示。
/// 文案直接写在 prefab 的文本里（数字写个示例值，比如 150），脚本只负责把数字换掉；
/// 票数够了以后切到另一个节点显示「已可兑换」。改措辞不用改代码。
/// </summary>
[DisallowMultipleComponent]
public class IntegralGuideRemainTip : MonoBehaviour
{
    private const string FallbackTemplate = "还差 {0} 张票";
    private const string FallbackReachedText = "已可兑换啦";

    [Tooltip("「还差 N 张票」这条提示；文本里写一个示例数字即可，运行时会替换掉第一段数字；留空自动取本节点上的 TextMeshProUGUI")]
    [SerializeField] private TextMeshProUGUI label;

    [Tooltip("票数够了以后显示的另一个文本节点；留空则退回用 reachedText 替换文字")]
    [SerializeField] private TextMeshProUGUI reachedLabel;

    [Tooltip("兑换目标物品需要多少张兑换票")]
    [SerializeField, Min(0)] private int targetCost = 150;

    [Tooltip("没有配置 reachedLabel 时，票数够了所显示的文案")]
    [SerializeField] private string reachedText = "精美礼品已可兑换啦";

    [Tooltip("勾选：按游戏内票数（平台余额 + 本地新得票）计算，与票券栏显示一致")]
    [SerializeField] private bool useDisplayedBalance = true;

    private AdeSDK sdk;
    private string template;
    private bool subscribed;

    private void Awake()
    {
        if (label == null)
            label = GetComponent<TextMeshProUGUI>();

        // 模板只读一次：之后 text 会被本脚本改写，反复从 text 里取会把数字也吃进模板。
        if (label != null && !string.IsNullOrEmpty(label.text))
            template = label.text;
    }

    private void OnEnable()
    {
        Subscribe();
        Refresh();
    }

    private void OnDisable()
    {
        Unsubscribe();
    }

    private void OnDestroy()
    {
        Unsubscribe();
    }

    private void Update()
    {
        // 弹窗打开早于 SDK 实例化时补订阅，否则票数变化后再也不会刷新。
        if (subscribed)
            return;

        Subscribe();
        if (subscribed)
            Refresh();
    }

    private void Subscribe()
    {
        if (subscribed || !AdeSDK.TryGetInstance(out AdeSDK instance))
            return;

        sdk = instance;
        sdk.JczwCouponBalanceChanged += HandleBalanceChanged;
        sdk.JczwDisplayedCouponBalanceChanged += HandleBalanceChanged;
        subscribed = true;
    }

    private void Unsubscribe()
    {
        if (!subscribed)
            return;

        if (sdk != null)
        {
            sdk.JczwCouponBalanceChanged -= HandleBalanceChanged;
            sdk.JczwDisplayedCouponBalanceChanged -= HandleBalanceChanged;
        }

        subscribed = false;
    }

    private void HandleBalanceChanged(int balance)
    {
        Refresh();
    }

    /// <summary>按当前票数重算提示文字。</summary>
    public void Refresh()
    {
        int balance = sdk == null
            ? 0
            : (useDisplayedBalance ? sdk.JczwDisplayedCouponBalance : sdk.JczwCouponBalance);
        int remain = Mathf.Max(0, targetCost - balance);

        if (remain > 0)
        {
            if (label != null)
            {
                label.text = BuildRemainText(remain);
                // 只关渲染，不关整个节点：脚本就挂在同一个节点上，关掉节点就再也刷不回来了。
                label.enabled = true;
            }

            SetActive(reachedLabel, false);
            return;
        }

        if (reachedLabel != null)
        {
            SetActive(reachedLabel, true);
            if (label != null)
                label.enabled = false;
        }
        else if (label != null)
        {
            label.text = string.IsNullOrEmpty(reachedText) ? FallbackReachedText : reachedText;
            label.enabled = true;
        }
    }

    private string BuildRemainText(int remain)
    {
        string format = string.IsNullOrEmpty(template) ? FallbackTemplate : template;

        // 兼容两种写法：
        // 1) {0} 占位 —— 早期写法；
        // 2) 文案里直接写一个示例数字（如「还差 150 张票」），替换掉第一段数字。
        //    这样预制体画布上看到的是正常句子，不会有 {0} 这种占位符。
        if (format.Contains("{0}"))
            return string.Format(format, remain);

        return TryReplaceNumber(format, remain, out string replaced)
            ? replaced
            : format + remain;
    }

    /// <summary>
    /// 把第一段「不在富文本标签内」的数字换成指定值。
    /// 跳过 &lt;...&gt; 内部是为了不误伤 &lt;color=#E4503C&gt; 这类颜色值里的数字。
    /// </summary>
    private static bool TryReplaceNumber(string source, int value, out string result)
    {
        result = null;

        int i = 0;
        while (i < source.Length)
        {
            if (source[i] == '<')
            {
                int close = source.IndexOf('>', i);
                if (close < 0)
                    break;

                i = close + 1;
                continue;
            }

            if (char.IsDigit(source[i]))
            {
                int start = i;
                while (i < source.Length && char.IsDigit(source[i]))
                    i++;

                result = source.Substring(0, start) + value + source.Substring(i);
                return true;
            }

            i++;
        }

        return false;
    }

    private static void SetActive(Component target, bool active)
    {
        if (target != null && target.gameObject.activeSelf != active)
            target.gameObject.SetActive(active);
    }
}
