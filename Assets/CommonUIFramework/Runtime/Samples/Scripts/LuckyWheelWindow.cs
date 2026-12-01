using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace CommonUI.Samples
{
    public enum WheelPrizeType
    {
        Ticket = 0,
        Stamina = 1,
        Coin = 2
    }

    /// <summary>一个扇区的奖项。权重越大越容易抽到。</summary>
    [System.Serializable]
    public struct WheelPrize
    {
        public WheelPrizeType type;
        public int amount;
        public float weight;

        public string Name
        {
            get
            {
                switch (type)
                {
                    case WheelPrizeType.Ticket: return "兑换票";
                    case WheelPrizeType.Stamina: return "体力";
                    default: return "金币";
                }
            }
        }
    }

    /// <summary>
    /// 幸运转盘（对标 Rent_Pool 的 LuckyWheelPanel）：8 个扇区、按权重抽奖、4 圈缓出旋转。
    /// 前几次用金币抽，之后改成看视频免费抽，每天有总次数上限。
    /// 扇区文字与盘面一起转，但文字自身反向旋转保持正立。
    /// </summary>
    public sealed class LuckyWheelWindow : UIWindow
    {
        private const int SectorCount = 8;
        private const float SectorAngle = 360f / SectorCount;

        [Header("盘面")]
        [SerializeField] private RectTransform disc;
        [SerializeField] private Text[] amounts = new Text[SectorCount];

        [Header("文案")]
        [SerializeField] private Text caption;
        [SerializeField] private Text status;
        [SerializeField] private Text spinLabel;

        [Header("按钮")]
        [SerializeField] private Button spinButton;
        [SerializeField] private Button closeButton;

        [Header("规则")]
        [SerializeField, Min(1f)] private float spinSeconds = 3.4f;
        [SerializeField, Min(1f)] private float turns = 4f;
        [SerializeField] private UIEase spinEase = UIEase.EaseOutQuart;

        /// <summary>默认奖池，和 Rent_Pool 一致。</summary>
        private static readonly WheelPrize[] DefaultPrizes =
        {
            new WheelPrize { type = WheelPrizeType.Ticket, amount = 200, weight = 1f },
            new WheelPrize { type = WheelPrizeType.Ticket, amount = 50, weight = 5f },
            new WheelPrize { type = WheelPrizeType.Ticket, amount = 10, weight = 10f },
            new WheelPrize { type = WheelPrizeType.Ticket, amount = 5, weight = 34f },
            new WheelPrize { type = WheelPrizeType.Stamina, amount = 5, weight = 20f },
            new WheelPrize { type = WheelPrizeType.Stamina, amount = 10, weight = 15f },
            new WheelPrize { type = WheelPrizeType.Stamina, amount = 15, weight = 10f },
            new WheelPrize { type = WheelPrizeType.Stamina, amount = 100, weight = 5f }
        };

        private float _angle;
        private bool _spinning;
        private Coroutine _routine;

        protected override void OnInit()
        {
            RefreshLabels();
        }

        protected override void OnOpen(object payload)
        {
            _spinning = false;
            if (status != null) status.text = string.Empty;
            RefreshLabels();
            RefreshState();
        }

        // ------------------------------------------------------------ 抽奖

        public void Spin()
        {
            if (_spinning) return;
            if (DemoState.WheelSpinsLeft <= 0)
            {
                SetStatus("今日次数已用完");
                return;
            }

            if (DemoState.WheelCoinSpinsLeft > 0)
            {
                if (!DemoState.SpendCoins(DemoState.WheelCoinCost))
                {
                    SetStatus("金币不足，还差 " + (DemoState.WheelCoinCost - DemoState.Coins));
                    return;
                }
                BeginSpin();
                return;
            }

            // 金币次数用完后改成看视频免费抽 —— 编辑器里会直接模拟成功。
            SetStatus("播放视频中…");
            RewardCenter.Request(RewardChannel.RewardedVideo, success =>
            {
                if (this == null || !isActiveAndEnabled) return;
                if (!success)
                {
                    SetStatus("视频未完成，本次未抽奖");
                    return;
                }
                BeginSpin();
            }, "wheel_spin");
        }

        private void BeginSpin()
        {
            int index = SelectIndex(Random.value);
            _spinning = true;
            DemoState.ConsumeWheelSpin();
            SetStatus(string.Empty);
            RefreshState();
            if (_routine != null) StopCoroutine(_routine);
            _routine = StartCoroutine(AnimateSpin(index));
        }

        private IEnumerator AnimateSpin(int index)
        {
            float start = _angle;
            float landing = index * SectorAngle;
            float travel = turns * 360f + Mathf.Repeat(start - landing, 360f);

            for (float elapsed = 0f; elapsed < spinSeconds; elapsed += Time.unscaledDeltaTime)
            {
                float progress = Mathf.Clamp01(elapsed / spinSeconds);
                float k = UIEaseUtility.Evaluate(spinEase, progress);
                SetAngle(start - travel * k);
                yield return null;
            }

            SetAngle(landing);
            _routine = null;
            _spinning = false;

            WheelPrize prize = DefaultPrizes[index];
            Grant(prize);
            RefreshState();
        }

        private void SetAngle(float value)
        {
            _angle = Mathf.Repeat(value, 360f);
            if (disc != null) disc.localRotation = Quaternion.Euler(0f, 0f, _angle);

            // 文字跟着扇区转，但自身反向旋转保持正立。
            Quaternion upright = Quaternion.Euler(0f, 0f, -_angle);
            if (amounts == null) return;
            for (int i = 0; i < amounts.Length; i++)
            {
                if (amounts[i] == null) continue;
                Transform label = amounts[i].transform.parent;
                if (label != null && label != disc) label.localRotation = upright;
            }
        }

        private void Grant(WheelPrize prize)
        {
            switch (prize.type)
            {
                case WheelPrizeType.Ticket:
                    DemoState.AddTickets(prize.amount, disc);
                    break;
                case WheelPrizeType.Stamina:
                    DemoState.AddStamina(prize.amount, disc);
                    break;
                default:
                    DemoState.AddCoins(prize.amount, disc);
                    break;
            }

            string message = "获得 " + prize.Name + " ×" + prize.amount;
            SetStatus(message);
            RewardCenter.Toast(message);
        }

        /// <summary>按权重挑一个扇区。</summary>
        private static int SelectIndex(float sample)
        {
            float total = 0f;
            for (int i = 0; i < DefaultPrizes.Length; i++) total += DefaultPrizes[i].weight;

            float remaining = Mathf.Clamp01(sample) * total;
            int last = 0;
            for (int i = 0; i < DefaultPrizes.Length; i++)
            {
                if (DefaultPrizes[i].weight <= 0f) continue;
                last = i;
                if (remaining < DefaultPrizes[i].weight) return i;
                remaining -= DefaultPrizes[i].weight;
            }
            return last;
        }

        // ------------------------------------------------------------ 显示

        private void RefreshLabels()
        {
            if (amounts == null) return;
            for (int i = 0; i < amounts.Length && i < DefaultPrizes.Length; i++)
            {
                if (amounts[i] == null) continue;
                amounts[i].text = DefaultPrizes[i].amount.ToString();
            }
        }

        private void RefreshState()
        {
            bool full = DemoState.WheelSpinsLeft <= 0;
            bool coin = DemoState.WheelCoinSpinsLeft > 0;

            if (caption != null)
            {
                caption.text = full
                    ? "今日 " + DemoState.WheelSpinsToday + "/" + DemoState.WheelDailyLimit
                    : (coin
                        ? "每次消耗 " + DemoState.WheelCoinCost + " 金币   ·   今日 " + DemoState.WheelSpinsToday + "/" + DemoState.WheelDailyLimit
                        : "看视频免费抽   ·   今日 " + DemoState.WheelSpinsToday + "/" + DemoState.WheelDailyLimit);
            }

            if (spinLabel != null)
                spinLabel.text = _spinning ? "转动中…" : full ? "今日次数已用完" : coin ? "金币抽奖" : "看视频抽奖";

            if (spinButton != null) spinButton.interactable = !_spinning && !full;
        }

        private void SetStatus(string message)
        {
            if (status != null) status.text = message;
        }

        // ------------------------------------------------------------ 按钮

        public void CloseSelf()
        {
            if (_spinning) return;
            UIManager.Instance.Close(Key);
        }

        private void OnDisable()
        {
            if (_routine == null) return;
            StopCoroutine(_routine);
            _routine = null;
            _spinning = false;
        }
    }
}
