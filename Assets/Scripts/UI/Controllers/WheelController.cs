using UnityEngine;

/// <summary>
/// 转盘窗口控制器：打开幸运转盘并把奖励特效回调转给 Root 的共享实现。
/// </summary>
public sealed class WheelController : UIWindowController
{
    public void OpenWheel()
    {
        if (Root.WheelPanel == null)
        {
            LuckyWheelPanel prefab = Resources.Load<LuckyWheelPanel>("ui/LuckyWheelPanel");
            if (prefab == null)
            {
                Root.ShowToast("转盘资源缺失");
                return;
            }
            Transform parent = GetComponent<UIAssembly>()?.partsRoot ?? (RectTransform)transform;
            Root.WheelPanel = Instantiate(prefab, parent, false);
            Root.WheelPanel.gameObject.SetActive(false);
            Root.WheelPanel.Configure(State, Root.Ads, OnWheelReward);
        }
        Root.WheelPanel.Open();
    }

    public void OnWheelReward(WheelPrizeKind kind, int amount, Vector2 from)
    {
        RewardKind reward = kind == WheelPrizeKind.Tickets ? RewardKind.Ticket
            : kind == WheelPrizeKind.Stamina ? RewardKind.Stamina : RewardKind.Coin;
        Root.PlayRewardFx(reward, amount, from);
    }
}
