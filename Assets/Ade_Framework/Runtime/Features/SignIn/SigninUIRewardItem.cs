using Ade_Framework.Integration;
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public enum SigninRewardItemState
{
    Locked = 0,
    Free = 1,
    Makeup = 2,
    Received = 3
}

public class SigninUIRewardItem : MonoBehaviour
{
    private const int CreditsRewardId = 999999;

    public Button MainBut;

    public Image ReImage;

    public TextMeshProUGUI ReText;

    public Image PatchImage;

    public Image NowImage;

    public TextMeshProUGUI DayText;

    public TextMeshProUGUI DescriptionText;

    public Animation Anim;

    public Sprite OffSprite;
    public Sprite OnSprite;

    public Image TypeImage;

    public Sprite MakeSprite;

    public TaskAchievementConfigData ItemData { get; private set; }
    public SigninRewardItemState State { get; private set; }

    private Action<SigninUIRewardItem> clickAction;

    public void Init(
        TaskAchievementConfigData data,
        SigninRewardItemState state,
        bool canInteract,
        Action<SigninUIRewardItem> onClick)
    {
        ItemData = data;
        State = state;
        clickAction = onClick;

        ResolveReferences();
        BindButton();
        Show();

        if (DayText != null)
            DayText.text = data == null ? string.Empty : data.Name ?? string.Empty;
        if (DescriptionText != null)
            DescriptionText.text = data == null ? string.Empty : data.Description ?? string.Empty;

        ApplyReward(data);
        ApplyState(state, canInteract);
    }

    public void Show()
    {
        gameObject.SetActive(true);
    }

    public void Hide()
    {
        StopAnimation();
        gameObject.SetActive(false);
    }

    private void ApplyReward(TaskAchievementConfigData data)
    {
        int rewardId = 0;
        int rewardCount = 0;
        if (data != null && data.RewardID != null && data.RewardID.Length > 0)
        {
            rewardId = data.RewardID[0];
            if (data.RewardCount != null && data.RewardCount.Length > 0)
                rewardCount = data.RewardCount[0];
        }
        else if (data != null && data.CreditsUnm > 0)
        {
            rewardId = CreditsRewardId;
            rewardCount = data.CreditsUnm;
        }

        if (ReImage != null)
        {
            ReImage.sprite = rewardId <= 0 ? null : AdeOperationsServices.Instance.GetRewardSprite(rewardId);
            if (ReImage.sprite != null)
                ReImage.SetNativeSize();
        }
        if (ReText != null)
            ReText.text = rewardCount.ToString();

        if (rewardId > 0 && ReImage != null && ReImage.sprite == null)
        {
            Debug.LogWarning(
                "[SigninUIRewardItem] Reward sprite is missing. RewardID=" + rewardId,
                this);
        }
    }

    private void ApplyState(SigninRewardItemState state, bool canInteract)
    {
        bool isFree = state == SigninRewardItemState.Free;
        bool isMakeup = state == SigninRewardItemState.Makeup;
        bool isReceived = state == SigninRewardItemState.Received;
        bool isAvailable = isFree || isMakeup;

        if (NowImage != null)
            NowImage.gameObject.SetActive(isFree);
        if (PatchImage != null)
            PatchImage.gameObject.SetActive(isMakeup);
        DayText.gameObject.SetActive(!isReceived);

        if (MainBut != null)
            MainBut.interactable = isAvailable && canInteract;

        if (TypeImage != null)
        {
            Sprite stateSprite = isAvailable ? OnSprite : isReceived? MakeSprite: OffSprite;
            if (stateSprite != null)
                TypeImage.sprite = stateSprite;
        }

        if (isAvailable && canInteract)
            PlayAnimation();
        else
            StopAnimation();
    }

    private void ResolveReferences()
    {
        if (MainBut == null)
            MainBut = GetComponent<Button>();
        if (ReImage == null)
            ReImage = FindComponent<Image>("ReImage");
        if (ReText == null)
            ReText = FindComponent<TextMeshProUGUI>("ReText");
        if (PatchImage == null)
            PatchImage = FindComponent<Image>("PatchImage");
        if (NowImage == null)
            NowImage = FindComponent<Image>("NowImage");
        if (DayText == null)
            DayText = FindComponent<TextMeshProUGUI>("DayText")
                ?? FindComponent<TextMeshProUGUI>("Day");
        if (DescriptionText == null)
            DescriptionText = FindComponent<TextMeshProUGUI>("DescriptionText")
                ?? FindComponent<TextMeshProUGUI>("Description");
        if (Anim == null)
            Anim = GetComponent<Animation>();
        if (TypeImage == null)
        {
            Transform typeTransform = transform.Find("Image");
            TypeImage = typeTransform == null
                ? GetComponent<Image>()
                : typeTransform.GetComponent<Image>();
        }
    }

    private void BindButton()
    {
        if (MainBut == null)
            return;

        MainBut.onClick.RemoveListener(OnButtonClicked);
        MainBut.onClick.AddListener(OnButtonClicked);
    }

    private void OnButtonClicked()
    {
        if (MainBut == null || !MainBut.interactable)
            return;

        clickAction?.Invoke(this);
    }

    private void PlayAnimation()
    {
        if (Anim != null && !Anim.isPlaying)
            Anim.Play();
    }

    private void StopAnimation()
    {
        if (Anim == null)
            return;

        Anim.Stop();
        Anim.Rewind();
        Anim.Sample();
    }

    private GameObject FindChild(string childName)
    {
        Transform[] children = GetComponentsInChildren<Transform>(true);
        for (int index = 0; index < children.Length; index++)
        {
            if (children[index].name == childName)
                return children[index].gameObject;
        }

        return null;
    }

    private T FindComponent<T>(string childName) where T : Component
    {
        GameObject child = FindChild(childName);
        return child == null ? null : child.GetComponent<T>();
    }

    private void OnDestroy()
    {
        if (MainBut != null)
            MainBut.onClick.RemoveListener(OnButtonClicked);
    }
}
