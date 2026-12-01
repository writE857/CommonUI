using TMPro;
using UnityEngine;
using UnityEngine.UI;

// @trace UI-014, UI-015, UI-016
public sealed class ResultPageView : MonoBehaviour
{
    [Header("共用")]
    /// <summary>页面大标题：失败显示「游戏失败」，胜利显示「游戏胜利」。</summary>
    public TMP_Text title;

    [Header("失败面板（复活）")]
    /// <summary>失败面板整块（标题栏 + 倒计时 + 复活按钮 + 结算按钮）。</summary>
    public GameObject failPanel;
    public Button failCloseButton;
    public TMP_Text countdownText;
    public GameObject reviveGroup;
    public Button adReviveButton;
    public Button shareReviveButton;
    public Button settleButton;

    [Header("胜利面板（获得奖励）")]
    /// <summary>胜利面板整块（标题栏 + 奖励行 + 双倍领取 + 继续）。</summary>
    public GameObject winPanel;
    public Button winCloseButton;
    public TMP_Text winCoinText;
    public TMP_Text winTicketText;
    public Button doubleAdButton;
    public Button doubleShareButton;
    public Button continueButton;
}
