using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace CommonUI.Samples
{
    /// <summary>
    /// 主界面（Page 层）：标题 + 任务抽屉 + 左列社交入口 + 右列排行/任务/图鉴 + 底部开始游戏。
    /// 排版对齐 Rent_Pool 的 MainPage：左侧竖排社交入口，右侧竖排功能入口，右上角任务条。
    /// 所有按钮都是预制体 Inspector 里的持久绑定，这里只有 public 方法，没有集中式 Action 表。
    /// </summary>
    public sealed class MainMenuWindow : UIWindow
    {
        [SerializeField] private Text taskTitle;
        [SerializeField] private Text taskProgress;
        [SerializeField] private Text taskRewardCoin;
        [SerializeField] private Text taskRewardTicket;

        // ---------------------------------------------------------------- 任务抽屉
        // 对标 Rent_Pool 的 TaskFloatView：整条沿 X 轴滑动，收起后只留左边页签。

        /// <summary>会滑动的一整条（根节点自己）。</summary>
        [SerializeField] private RectTransform taskDrawer;

        /// <summary>换底图用：开=带 ▶ 的那张，关=带 ◀ 的那张。</summary>
        [SerializeField] private Image taskDrawerBackground;

        /// <summary>条身按钮：点一下等于「已完成就领取，没完成就打开任务面板」。</summary>
        [SerializeField] private Button taskBody;

        /// <summary>左侧箭头热区：箭头烘在底图里，这里只有点击区。</summary>
        [SerializeField] private Button taskDrawerToggle;

        /// <summary>可领取时的红点。</summary>
        [SerializeField] private GameObject taskDot;

        [SerializeField] private Sprite taskOpenSprite;
        [SerializeField] private Sprite taskClosedSprite;

        /// <summary>收起时整条往右挪多少 —— Rent_Pool 原值 219，正好露出左边 145px 页签。</summary>
        [SerializeField] private float taskCollapsedX = 219f;

        // ---------------------------------------------------------------- 任务奖励
        // 对标 Rent_Pool 的 SetTaskDetails(progress, coins, tickets)：奖励直接写在任务条上预览。

        [SerializeField] private int taskRewardCoins = 100;
        [SerializeField] private int taskRewardTickets = 5;

        private int _taskDone;
        private const int TaskGoal = 5;

        private bool _taskDrawerOpen = true;
        private Coroutine _drawerAnimation;

        private float DrawerTargetX => _taskDrawerOpen ? 0f : taskCollapsedX;

        protected override void OnInit()
        {
            RefreshTaskBar();
        }

        protected override void OnOpen(object payload)
        {
            RefreshTaskBar();
        }

        private void OnEnable()
        {
            RefreshDrawerBackground();
            SnapDrawer();
        }

        private void OnDisable()
        {
            if (_drawerAnimation != null)
            {
                StopCoroutine(_drawerAnimation);
                _drawerAnimation = null;
            }
            SnapDrawer();
        }

        private void RefreshTaskBar()
        {
            if (taskTitle != null) taskTitle.text = "完成 5 局摸鱼";

            // 下排左：进度。Rent_Pool 就是「3/5」这种分数写法。
            if (taskProgress != null) taskProgress.text = _taskDone + "/" + TaskGoal;

            // 下排右：奖励预览，和 Rent_Pool 一样常显（不是领完才显示）。
            if (taskRewardCoin != null) taskRewardCoin.text = "×" + taskRewardCoins;
            if (taskRewardTicket != null) taskRewardTicket.text = "×" + taskRewardTickets;

            if (taskDot != null) taskDot.SetActive(_taskDone >= TaskGoal);
        }

        // ------------------------------------------------------------ 抽屉

        /// <summary>左下角箭头：收起 / 展开整条任务条。</summary>
        public void ToggleTaskDrawer()
        {
            _taskDrawerOpen = !_taskDrawerOpen;
            RefreshDrawerBackground();

            if (_drawerAnimation != null) StopCoroutine(_drawerAnimation);

            // 滑动过程中不让点条身，避免连点导致目的地错乱（Rent_Pool 同做法）。
            if (taskBody != null) taskBody.interactable = false;
            if (taskDrawerToggle != null) taskDrawerToggle.interactable = false;

            if (taskDrawer == null || !isActiveAndEnabled)
            {
                SnapDrawer();
                return;
            }
            _drawerAnimation = StartCoroutine(AnimateDrawer());
        }

        private IEnumerator AnimateDrawer()
        {
            const float duration = 0.3f;
            float start = taskDrawer.anchoredPosition.x;
            float end = DrawerTargetX;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float progress = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                taskDrawer.anchoredPosition = new Vector2(
                    Mathf.Lerp(start, end, progress), taskDrawer.anchoredPosition.y);
                yield return null;
            }

            SnapDrawer();
        }

        private void SnapDrawer()
        {
            if (taskDrawer != null)
                taskDrawer.anchoredPosition = new Vector2(DrawerTargetX, taskDrawer.anchoredPosition.y);

            _drawerAnimation = null;
            if (taskBody != null) taskBody.interactable = true;
            if (taskDrawerToggle != null) taskDrawerToggle.interactable = true;
        }

        private void RefreshDrawerBackground()
        {
            if (taskDrawerBackground == null) return;
            Sprite sprite = _taskDrawerOpen ? taskOpenSprite : taskClosedSprite;
            if (sprite != null) taskDrawerBackground.sprite = sprite;
        }

        // ------------------------------------------------------------ 底部主按钮

        public void StartGame()
        {
            if (!DemoState.ConsumeStamina())
            {
                ShowToast("体力不足，先补充体力");
                UIManager.Instance.Open("ResourceDialogWindow", "stamina");
                return;
            }

            _taskDone = Mathf.Min(TaskGoal, _taskDone + 1);
            RefreshTaskBar();
            UIManager.Instance.Open("ResultWindow", "win");
        }

        public void OpenSettings()
        {
            UIManager.Instance.Open("SettingsWindow");
        }

        // ------------------------------------------------------------ 左侧运营入口
        // 分享 / 积分商城 / 订阅有奖 / 侧边栏 四个入口的点击由 Ade_Framework 的原版按钮脚本接管
        // （ShareBut / IntegralGuideBut / FeedBut / SidebarBut 直接挂在入口节点上，和 Rent_Pool 的 MainPage 一致），
        // 所以这里不再提供 OpenShare 之类的框架侧方法，也不绑 UIButtonBinding，避免一次点击触发两遍。

        /// <summary>转盘入口（水车）。</summary>
        public void OpenWheel()
        {
            UIManager.Instance.Open("LuckyWheelWindow");
        }

        // ------------------------------------------------------------ 右侧功能入口
        // 排行 / 任务 / 图鉴各自一个窗口一个预制体：排版、行脚本、数据源都独立，
        // 改其中一个不会牵动另外两个，也不需要它们在同一个弹窗里按 payload 分支。

        public void OpenRank()
        {
            UIManager.Instance.Open("RankWindow");
        }

        public void OpenTask()
        {
            UIManager.Instance.Open("TaskWindow");
        }

        public void OpenGallery()
        {
            UIManager.Instance.Open("GalleryWindow");
        }

        // ------------------------------------------------------------ 任务抽屉

        /// <summary>
        /// 点条身：已完成就直接领，没完成就打开任务面板 —— 与 Rent_Pool 的 bodyButton 行为一致。
        /// </summary>
        public void OnTaskClicked()
        {
            if (!_taskDrawerOpen)
            {
                ToggleTaskDrawer();
                return;
            }

            if (_taskDone >= TaskGoal)
            {
                ClaimTask();
                return;
            }

            UIManager.Instance.Open("TaskWindow");
        }

        public void CloseSelf()
        {
            UIManager.Instance.Close(Key);
        }

        /// <summary>领取任务奖励：按任务条上预览的金币 / 兑换票发放，然后重置进度。</summary>
        public void ClaimTask()
        {
            if (_taskDone < TaskGoal)
            {
                ShowToast("任务还没完成");
                return;
            }

            if (taskRewardCoins > 0) DemoState.AddCoins(taskRewardCoins, taskDrawer);
            if (taskRewardTickets > 0) DemoState.AddTickets(taskRewardTickets, taskDrawer);

            _taskDone = 0;
            RefreshTaskBar();
            ShowToast("任务奖励已领取：金币 +" + taskRewardCoins + "  兑换票 +" + taskRewardTickets);
        }
    }
}
