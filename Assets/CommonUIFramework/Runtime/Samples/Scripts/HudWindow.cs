using UnityEngine;
using UnityEngine.UI;

namespace CommonUI.Samples
{
    /// <summary>
    /// 顶栏窗口（Scene 层，常驻）：左边设置齿轮，右边体力 / 兑换票 / 金币三个资源格子。
    /// 每个格子都是「图标 + 数字 + 加号」，点格子或加号都打开对应的资源弹窗。
    /// 排版对齐 Rent_Pool 的 HudBar，按钮全部在预制体 Inspector 里绑定。
    /// </summary>
    public sealed class HudWindow : UIWindow
    {
        [SerializeField] private Text staminaLabel;
        [SerializeField] private Text ticketLabel;
        [SerializeField] private Text coinLabel;

        private void OnEnable()
        {
            DemoState.Changed += RefreshValues;
            RefreshValues();
        }

        private void OnDisable()
        {
            DemoState.Changed -= RefreshValues;
        }

        protected override void OnOpen(object payload)
        {
            RefreshValues();
        }

        private void RefreshValues()
        {
            if (staminaLabel != null) staminaLabel.text = DemoState.Stamina + "/" + DemoState.MaxStamina;
            if (ticketLabel != null) ticketLabel.text = DemoState.Tickets.ToString();
            if (coinLabel != null) coinLabel.text = DemoState.Coins.ToString();
        }

        // 以下 public 方法即预制体里按钮的绑定目标。
        public void OpenSettings()
        {
            UIManager.Instance.Open("SettingsWindow");
        }

        public void OpenStamina()
        {
            UIManager.Instance.Open("ResourceDialogWindow", "stamina");
        }

        public void OpenTicket()
        {
            UIManager.Instance.Open("ResourceDialogWindow", "ticket");
        }

        public void OpenCoin()
        {
            UIManager.Instance.Open("ResourceDialogWindow", "coin");
        }
    }
}
