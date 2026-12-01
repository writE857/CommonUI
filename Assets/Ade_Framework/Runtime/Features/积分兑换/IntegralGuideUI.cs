using System;
using UnityEngine;
using Ade_Framework;
using Ade_Framework.Jczw;
using TMPro;
using UnityEngine.UI;

public class IntegralGuideUI : MonoBehaviour
{
    private const int BindingTaskId = 804001;

    public TextMeshProUGUI IntegralUnmText;
    public TextMeshProUGUI BindingCodeText;
    public TextMeshProUGUI Reward;
    public Button click_copy;
    public Button CloseBut;
    public Button GoBut;
    public GameObject Alreadylinked;

    [Tooltip("未绑定时显示的「绑定成功可领取」那一行；已绑定时自动隐藏")]
    public GameObject BoundReward;

    private AdeSDK sdk;
    private AdeDateConfig dateConfig;
    private bool isInitialized;
    private bool isRequestInProgress;
    private bool requestAfterCurrentCompletes;
    private int viewVersion;
    private JczwDouyinBindCodeData activeBindCodeData;
    private SessionIdentity activeSession;
    private bool hasActiveSession;
    private string copyStatus;
    private int boundState = -1;

    // Copy values instead of retaining a mutable session object. A response or
    // clipboard callback from a previous login must not update the current view.
    private struct SessionIdentity
    {
        private readonly string token;
        private readonly long userId;
        private readonly long projectId;
        private readonly string platform;

        public SessionIdentity(JczwSession session)
        {
            token = session.token;
            userId = session.user_id;
            projectId = session.project_id;
            platform = session.platform;
        }

        public bool Matches(AdeSDK currentSdk)
        {
            JczwSession current = currentSdk == null ? null : currentSdk.JczwSession;
            return currentSdk != null && currentSdk.IsJczwLoginReady && current != null
                && current.user_id == userId && current.project_id == projectId
                && string.Equals(current.token, token, StringComparison.Ordinal)
                && string.Equals(current.platform, platform, StringComparison.Ordinal);
        }
    }

    public void Init()
    {
        if (isInitialized)
        {
            return;
        }

        isInitialized = true;
        sdk = AdeSDK.Instance;
#if Ade_TT
        sdk.DouyinApplicationResumed += HandleDouyinApplicationResumed;
#endif
        if (click_copy != null)
        {
            click_copy.onClick.RemoveListener(CopyJumpLink);
            click_copy.onClick.AddListener(CopyJumpLink);
        }

        if (CloseBut != null)
        {
            CloseBut.onClick.RemoveListener(Close);
            CloseBut.onClick.AddListener(Close);
        }

        if (GoBut != null)
        {
#if Ade_TT
            GoBut.gameObject.SetActive(false);
#else
            GoBut.onClick.RemoveListener(ExitGame);
            GoBut.onClick.AddListener(ExitGame);
#endif
        }

        RefreshBoundState();

        SetIntegralText(sdk.JczwCouponBalance);
        RefreshReward();
        ClearLink(string.Empty);
        gameObject.SetActive(false);
    }

    public void Show()
    {
        if (!isInitialized)
        {
            Init();
        }

        if (gameObject.activeSelf)
        {
            return;
        }

        transform.localScale = Vector3.one;
        RefreshBoundState();
        gameObject.SetActive(true);
        PlayShowAnim();
        RefreshReward();
        if (dateConfig != null && !dateConfig.IsLoaded && !dateConfig.IsLoading)
        {
            dateConfig.LoadConfig();
        }

        RefreshLink();
    }

    /// <summary>
    /// 已绑定（union_bind_status == 1）时展示「已完成绑定」面板，并收起「绑定成功可领取」那一行；
    /// 未绑定时反过来。绑定状态可能晚于弹窗打开才同步，所以每帧只比较状态位。
    /// </summary>
    private void RefreshBoundState()
    {
        bool bound = sdk != null && sdk.IsJczwLoginReady && sdk.JczwUnionBindStatus == 1;
        int state = bound ? 1 : 0;
        if (state == boundState)
        {
            return;
        }

        boundState = state;

        if (Alreadylinked != null)
        {
            Alreadylinked.SetActive(bound);
        }

        if (BoundReward != null)
        {
            BoundReward.SetActive(!bound);
        }
    }

    private void RefreshReward()
    {
        if (Reward == null)
        {
            return;
        }

        if (dateConfig == null)
        {
            dateConfig = ConfigManager.Instance.GetConfig<AdeDateConfig>(nameof(AdeDateConfig));
            if (dateConfig != null)
            {
                dateConfig.ItemsChanged += RefreshReward;
            }
        }

        TaskAchievementConfigData data;
        Reward.text = dateConfig != null && dateConfig.IsLoaded
            && dateConfig.TryGet(BindingTaskId, out data)
                ? "X" + Mathf.Max(0, data.CreditsUnm).ToString()
                : string.Empty;
    }

    private void RefreshLink()
    {
        // A refresh invalidates callbacks from both an earlier opening and an
        // earlier link in the same visible popup, including clipboard callbacks.
        viewVersion++;
        SetIntegralText(sdk.JczwCouponBalance);
        ClearLink("正在获取跳转链接，请稍候…");

#if Ade_TT
        if (isRequestInProgress)
        {
            // Closing or returning from the background does not cancel HTTP.
            // Discard the previous result, then issue one request for this view.
            requestAfterCurrentCompletes = true;
            return;
        }

        BeginLinkRequest(viewVersion);
#else
        ClearLink(string.Empty);
#endif
    }

    public void Close()
    {
        HideWithAnim();
    }

#if Ade_TT
    private void HandleDouyinApplicationResumed()
    {
        if (isInitialized && gameObject.activeInHierarchy)
        {
            RefreshLink();
        }
    }
#endif

    private void OnDestroy()
    {
        if (dateConfig != null)
        {
            dateConfig.ItemsChanged -= RefreshReward;
        }

#if Ade_TT
        if (sdk != null)
        {
            sdk.DouyinApplicationResumed -= HandleDouyinApplicationResumed;
        }
#endif
    }

    private void OnDisable()
    {
        viewVersion++;
        requestAfterCurrentCompletes = false;
        ClearLink(string.Empty);
    }

    private void BeginLinkRequest(int requestedView)
    {
        isRequestInProgress = true;
        if (sdk.IsJczwLoginReady)
        {
            RequestBindingLink(requestedView);
            return;
        }

        sdk.OnLogin(success =>
        {
            if (this == null)
            {
                return;
            }

            if (!IsCurrentView(requestedView))
            {
                CompleteLinkRequest();
                return;
            }

            if (!success || !sdk.IsJczwLoginReady)
            {
                ClearLink("登录失败，请关闭后重试");
                CompleteLinkRequest();
                return;
            }

            RequestBindingLink(requestedView);
        });
    }

    private void RequestBindingLink(int requestedView)
    {
        SessionIdentity requestedSession = new SessionIdentity(sdk.JczwSession);
        activeSession = requestedSession;
        hasActiveSession = true;
        sdk.CreateJczwDouyinBindCode(
            data =>
            {
                if (this == null)
                {
                    return;
                }

                if (IsCurrentView(requestedView))
                {
                    if (!requestedSession.Matches(sdk))
                    {
                        ClearLink("登录状态已变化，请关闭后重试");
                    }
                    else if (data == null || !data.IsUrlLinkUsable(DateTimeOffset.UtcNow))
                    {
                        ClearLink("跳转链接暂不可用，请关闭后重试");
                    }
                    else
                    {
                        activeBindCodeData = data;
                        activeSession = requestedSession;
                        hasActiveSession = true;
                        SetIntegralText(sdk.JczwCouponBalance);
                        RefreshJumpLinkDisplay();
                        SetCopyButtonInteractable(true);
                    }
                }

                CompleteLinkRequest();
            },
            _ =>
            {
                if (this == null)
                {
                    return;
                }

                if (IsCurrentView(requestedView))
                {
                    ClearLink(requestedSession.Matches(sdk)
                        ? "跳转链接获取失败，请关闭后重试"
                        : "登录状态已变化，请关闭后重试");
                }

                CompleteLinkRequest();
            });
    }

    private void CompleteLinkRequest()
    {
        isRequestInProgress = false;
        if (!requestAfterCurrentCompletes || !gameObject.activeInHierarchy)
        {
            return;
        }

        requestAfterCurrentCompletes = false;
        BeginLinkRequest(viewVersion);
    }

    private bool IsCurrentView(int requestedView)
    {
        return isInitialized && gameObject.activeInHierarchy && requestedView == viewVersion;
    }

    private void Update()
    {
        RefreshBoundState();

        if (hasActiveSession && !activeSession.Matches(sdk))
        {
            viewVersion++;
            ClearLink("登录状态已变化，请关闭后重试");
            return;
        }

        if (activeBindCodeData == null)
        {
            return;
        }

        if (!activeBindCodeData.IsUrlLinkUsable(DateTimeOffset.UtcNow))
        {
            ClearLink("跳转链接已过期，请关闭后重新获取");
        }
    }

    private void CopyJumpLink()
    {
        if (!hasActiveSession || !activeSession.Matches(sdk))
        {
            ClearLink("登录状态已变化，请关闭后重试");
            return;
        }

        if (activeBindCodeData == null
            || !activeBindCodeData.IsUrlLinkUsable(DateTimeOffset.UtcNow))
        {
            ClearLink("跳转链接已过期，请关闭后重新获取");
            return;
        }

        int copiedView = viewVersion;
        SessionIdentity copiedSession = activeSession;
        // Copy the complete backend URL without display-only status messages.
        JczwPlatformClipboard.CopyText(
            activeBindCodeData.url_link,
            () => SetCopyStatus(copiedView, copiedSession, "链接已复制，请前往抖音打开"),
            _ => SetCopyStatus(copiedView, copiedSession, "复制失败，请重试"));
    }

    private void SetCopyStatus(int copiedView, SessionIdentity copiedSession, string message)
    {
        if (this == null || !IsCurrentView(copiedView) || !copiedSession.Matches(sdk)
            || activeBindCodeData == null)
        {
            return;
        }

        if (!activeBindCodeData.IsUrlLinkUsable(DateTimeOffset.UtcNow))
        {
            ClearLink("跳转链接已过期，请关闭后重新获取");
            return;
        }

        copyStatus = message;
        RefreshJumpLinkDisplay();
    }

    private void RefreshJumpLinkDisplay()
    {
        string message = activeBindCodeData.url_link;
        if (!string.IsNullOrWhiteSpace(copyStatus))
        {
            message += "\n<size=55%>" + copyStatus + "</size>";
        }

        SetJumpLinkText(message);
    }

    private void ClearLink(string message)
    {
        activeBindCodeData = null;
        hasActiveSession = false;
        activeSession = default(SessionIdentity);
        copyStatus = string.Empty;
        SetJumpLinkText(message);
        SetCopyButtonInteractable(false);
    }

    private void ExitGame()
    {
        Application.Quit();
    }

    private void SetIntegralText(int balance)
    {
        if (IntegralUnmText != null)
        {
            IntegralUnmText.text = string.Format("X{0}", balance);
        }
    }

    private void SetJumpLinkText(string message)
    {
        if (BindingCodeText != null)
        {
            BindingCodeText.text = message ?? string.Empty;
        }
    }

    private void SetCopyButtonInteractable(bool interactable)
    {
        if (click_copy != null)
        {
            click_copy.interactable = interactable;
        }
    }


        /// <summary>弹窗收起动画，播完再隐藏节点。</summary>
    private void HideWithAnim()
    {
        RectTransform rt = transform as RectTransform;
        if (rt != null && gameObject.activeInHierarchy)
            UIPanelPopAnim.Shrink(rt, 0.86f, 0.12f, () => gameObject.SetActive(false));
        else
            gameObject.SetActive(false);
    }

    /// <summary>弹窗弹出动画。</summary>
    private void PlayShowAnim()
    {
        RectTransform rt = transform as RectTransform;
        if (rt != null && gameObject.activeInHierarchy)
            UIPanelPopAnim.Pop(rt, 0.82f, 0.22f, 2.4f);
    }

}
