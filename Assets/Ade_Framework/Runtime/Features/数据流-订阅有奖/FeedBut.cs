using Ade_Framework.Integration;
using Ade_Framework;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class FeedBut : MonoBehaviour
{
    private const int FeedTaskId = 802001;

    public static FeedBut Instance;
    private AdeDateConfig dateConfig;

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
#if !Ade_TT
        Close();
#else
        Close();
        EnsureDateConfig();

        Button button = gameObject.GetComponent<Button>();
        if (button != null)
            button.onClick.AddListener(HandleClick);

        RefreshVisibility();
        RequestConfigIfNeeded();
        AdeSDK.Instance.CheckFeedSubscribeStatus((isSubscribed) =>
        {
            if (isSubscribed)
                AdeOperationsServices.Instance.NotifyExternalAchievementProgressChanged();
        });
#endif
    }

    public void Show()
    {
#if Ade_TT
        gameObject.SetActive(true);
#endif
    }

    public void Close()
    {
        gameObject.SetActive(false);
    }

#if Ade_TT
    private void HandleClick()
    {
        FeedPlane.Instance.Show();
    }

    private void EnsureDateConfig()
    {
        if (dateConfig != null)
            return;

        dateConfig = ConfigManager.Instance.GetConfig<AdeDateConfig>(nameof(AdeDateConfig));
        if (dateConfig != null)
        {
            dateConfig.ItemsChanged -= HandleItemsChanged;
            dateConfig.ItemsChanged += HandleItemsChanged;
        }
    }

    private void RefreshVisibility()
    {
        EnsureDateConfig();

        bool hasFeedContent = AdeSDK.Instance._AdeDataInfo != null
            && AdeSDK.Instance._AdeDataInfo.FeedContentIDs != null
            && AdeSDK.Instance._AdeDataInfo.FeedContentIDs.Count > 0;
        TaskAchievementConfigData eventData;
        bool shouldShow = hasFeedContent
            && dateConfig != null
            && dateConfig.IsLoaded
            && dateConfig.TryGet(FeedTaskId, out eventData)
            && eventData != null
            && !eventData.IsReceived;

        gameObject.SetActive(shouldShow);
    }

    private void HandleItemsChanged()
    {
        RefreshVisibility();
    }

    private void RequestConfigIfNeeded()
    {
        EnsureDateConfig();
        if (dateConfig != null && !dateConfig.IsLoaded && !dateConfig.IsLoading)
            dateConfig.LoadConfig();
    }
#endif

    private void OnDestroy()
    {
#if Ade_TT
        if (dateConfig != null)
            dateConfig.ItemsChanged -= HandleItemsChanged;

        Button button = gameObject.GetComponent<Button>();
        if (button != null)
            button.onClick.RemoveListener(HandleClick);
#endif

        if (Instance == this)
            Instance = null;
    }
}
