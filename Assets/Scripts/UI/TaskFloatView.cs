using TMPro;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 主界面 / 玩法页右上角的「任务条」，把原来的任务入口按钮和任务浮窗合并成一条：
/// 左边是任务按钮（点开任务面板），右边是当前任务信息（点一下：已完成=直接领取，未完成=打开面板）。
/// 整条结构静态烘焙在 prefab 里，运行时只改文字和红点，不生成任何节点。
/// </summary>
public sealed class TaskFloatView : MonoBehaviour
{
    public RectTransform root;
    public Image background;

    /// <summary>左侧「任务」按钮：点开任务面板弹窗。</summary>
    public Button openButton;

    /// <summary>右侧任务信息区：整条底板，点击时按完成状态决定「领取」还是「打开面板」。</summary>
    public Button bodyButton;

    public Button drawerToggle;
    public Sprite drawerOpenBackground;
    public Sprite drawerClosedBackground;
    [SerializeField] private float collapsedX = 219f;

    /// <summary>任务名（标题只显示任务名）。</summary>
    public TMP_Text title;

    /// <summary>标题下方的任务进度。</summary>
    public TMP_Text progressText;
    public TMP_Text rewardText;

    public Image taskIcon;

    /// <summary>可领取时的红点。</summary>
    public GameObject dot;

    public bool drawerOpen = true;

    private Coroutine _drawerAnimation;

    private float DrawerTargetX => drawerOpen ? 0f : collapsedX;

    private void OnEnable() => RefreshDrawerBackground();

    public void SetTaskDetails(string progress, int coins, int tickets)
    {
        if (progressText != null) progressText.text = progress;
        if (rewardText == null) return;

        string coinReward = coins > 0 ? CurrencyRichText.Coin($"×{coins}") : string.Empty;
        string ticketReward = tickets > 0 ? CurrencyRichText.Ticket($"×{tickets}") : string.Empty;
        rewardText.text = coins > 0 && tickets > 0 ? $"{coinReward}\n{ticketReward}" : coinReward + ticketReward;
    }

    public void ToggleDrawer()
    {
        drawerOpen = !drawerOpen;
        RefreshDrawerBackground();
        if (_drawerAnimation != null) StopCoroutine(_drawerAnimation);

        if (bodyButton != null) bodyButton.interactable = false;
        _drawerAnimation = StartCoroutine(AnimateDrawer());
    }

    private IEnumerator AnimateDrawer()
    {
        const float duration = 0.3f;
        float start = root.anchoredPosition.x;
        float end = DrawerTargetX;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            root.anchoredPosition = new Vector2(Mathf.Lerp(start, end, progress), root.anchoredPosition.y);
            yield return null;
        }

        root.anchoredPosition = new Vector2(end, root.anchoredPosition.y);
        FinishDrawerAnimation();
    }

    private void OnDisable()
    {
        if (_drawerAnimation != null) StopCoroutine(_drawerAnimation);
        _drawerAnimation = null;
        if (root != null)
            root.anchoredPosition = new Vector2(DrawerTargetX, root.anchoredPosition.y);
        FinishDrawerAnimation();
    }

    private void RefreshDrawerBackground()
    {
        Sprite sprite = drawerOpen ? drawerOpenBackground : drawerClosedBackground;
        if (background != null && sprite != null) background.sprite = sprite;
    }

    private void FinishDrawerAnimation()
    {
        _drawerAnimation = null;
        if (bodyButton != null) bodyButton.interactable = drawerOpen;
        if (drawerToggle != null) drawerToggle.interactable = true;
    }
}
