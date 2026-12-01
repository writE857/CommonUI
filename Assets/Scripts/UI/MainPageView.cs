using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class MainPageView : MonoBehaviour
{
    public Button startButton;
    public TMP_Text startLabel;
    public Button dailyButton;
    /// <summary>每日挑战按钮上的主标题（今日已完成 / 每日挑战）。</summary>
    public TMP_Text dailyLabel;
    /// <summary>每日挑战按钮下方的小字（今日可挑战 / 明天再来）。</summary>
    public TMP_Text dailySub;
    public Button shareFriendButton;
    public Button shopButton;
    public Button subscribeButton;
    public Button entryRewardButton;
    // 参考图主页面右侧竖排入口：排行 / 任务 / 图鉴
    public Button rankButton;
    public Button taskButton;
    public Button galleryButton;
    public Button wheelButton;
    public HudView menuHud;
    public Image dailyArtwork;
}
