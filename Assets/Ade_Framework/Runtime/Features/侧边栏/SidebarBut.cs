#if Ade_Bilibili
using WeChatWASM;
#endif
using Ade_Framework;
using UnityEngine;
using UnityEngine.UI;

public class SidebarBut : MonoBehaviour
{
    private const int SidebarTaskId = 801001;

    public static SidebarBut Instance;

    private AdeDateConfig dateConfig;

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
#if Ade_TT || Ade_Debug
        gameObject.GetComponent<Button>().onClick.AddListener(HandleClick);

#if !Ade_Debug
        gameObject.SetActive(false);
        EnsureDateConfig();
        LogManager.Log($"侧边栏：{AdeSDK.Instance.isSidebar}");
        RefreshVisibility();
#endif
#else
        gameObject.SetActive(false);
#endif
    }

    /// <summary>
    /// 显示侧边栏按钮
    /// </summary>
    public void Show()
    {
#if Ade_Debug
        gameObject.SetActive(true);
#elif Ade_TT
        EnsureDateConfig();
        RefreshVisibility();
        RequestConfigIfNeeded();
#endif
    }

    /// <summary>
    /// 关闭侧边栏按钮
    /// </summary>
    public void Close() 
    {
        gameObject.SetActive(false);
    }

    private void RefreshVisibility()
    {
        TaskAchievementConfigData eventData;
        bool shouldShow = AdeSDK.Instance.isSidebar
            && dateConfig != null
            && dateConfig.IsLoaded
            && dateConfig.TryGet(SidebarTaskId, out eventData)
            && !eventData.IsReceived;

        gameObject.SetActive(shouldShow);
    }

    private void EnsureDateConfig()
    {
        if (dateConfig == null)
        {
            dateConfig = ConfigManager.Instance.GetConfig<AdeDateConfig>(
                nameof(AdeDateConfig));
            SubscribeToConfig();
        }
    }

    private void HandleClick()
    {
        SidebarPlane.Instance.Show();
    }

    private void SubscribeToConfig()
    {
        if (dateConfig == null)
            return;

        dateConfig.ItemsChanged -= HandleItemsChanged;
        dateConfig.ItemsChanged += HandleItemsChanged;
    }

    private void HandleItemsChanged()
    {
        RefreshVisibility();
    }

    private void RequestConfigIfNeeded()
    {
        if (dateConfig != null && !dateConfig.IsLoaded && !dateConfig.IsLoading)
            dateConfig.LoadConfig();
    }

    private void OnDestroy()
    {
        if (dateConfig != null)
            dateConfig.ItemsChanged -= HandleItemsChanged;

        Button button = GetComponent<Button>();
        if (button != null)
            button.onClick.RemoveListener(HandleClick);

        if (Instance == this)
            Instance = null;
    }
}
