using UnityEngine;
using UnityEngine.UI;

namespace CommonUI.Samples
{
    public sealed class ResultWindow : UIWindow
    {
        [SerializeField] private Text titleText;
        [SerializeField] private Text rewardText;
        [SerializeField] private GameObject winPanel;
        [SerializeField] private GameObject failPanel;

        protected override void OnOpen(object payload)
        {
            bool win = !(payload is string text) || text != "fail";
            if (titleText != null) titleText.text = win ? "挑战成功" : "挑战失败";
            if (rewardText != null) rewardText.text = win ? "金币 +100    兑换票 +1" : "观看视频可复活一次";
            if (winPanel != null) winPanel.SetActive(win);
            if (failPanel != null) failPanel.SetActive(!win);
        }

        public void CloseSelf()
        {
            UIManager.Instance.Close(Key);
        }

        public void Claim()
        {
            ShowToast("奖励已领取");
            CloseSelf();
        }

        public void Revive()
        {
            ShowToast("复活成功");
            CloseSelf();
        }

        public void BackToMenu()
        {
            CloseSelf();
            UIManager.Instance.Get<MainMenuWindow>()?.Refresh();
        }
    }
}
