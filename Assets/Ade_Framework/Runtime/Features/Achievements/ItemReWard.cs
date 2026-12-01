using Ade_Framework.Integration;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ItemReWard : MonoBehaviour
{
    public Image Image;
    public TMP_Text Num;
    public int RewardID { get; private set; }
    public int RewardCount { get; private set; }

    public void Init(int rewardId, int rewardCount)
    {
        RewardID = rewardId;
        RewardCount = rewardCount;

        if (Image == null)
        {
            Transform imageTransform = transform.Find("Image");
            if (imageTransform != null)
                Image = imageTransform.GetComponent<Image>();
        }

        if (Num == null)
        {
            Transform numTransform = transform.Find("Num");
            if (numTransform != null)
                Num = numTransform.GetComponent<TMP_Text>();
        }

        if (Num != null)
            Num.text = rewardCount.ToString();

        Sprite rewardSprite = AdeOperationsServices.Instance.GetRewardSprite(rewardId);
        if (Image != null)
            Image.sprite = rewardSprite;

        if (rewardSprite == null)
        {
            Debug.LogWarning(
                "[AchievementUIItemReWard] 找不到奖励图标，RewardID=" + rewardId,
                this);
        }
    }
}
