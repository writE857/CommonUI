using Ade_Framework.Integration;
using Ade_Framework;
using UnityEngine;
using UnityEngine.UI;

/// <summary>挂在 Button 上即可打开支持消息推送的抖音客服平台，不依赖所属界面的初始化。</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Button))]
public class CustomerServiceBut : MonoBehaviour
{
    private Button button;
    private float nextClickTime;

    private void Awake()
    {
        button = GetComponent<Button>();
#if Ade_TT || UNITY_EDITOR || Ade_Debug
        button.onClick.AddListener(HandleClick);
#else
        gameObject.SetActive(false);
#endif
    }

    private void HandleClick()
    {
        if (Time.unscaledTime < nextClickTime)
            return;

        nextClickTime = Time.unscaledTime + 1f;
        AdeSDK.Instance.OpenCustomerService(HandleResult);
    }

    private void HandleResult(bool success, string message)
    {
        if (this != null && !success && !string.IsNullOrEmpty(message))
            AdeOperationsServices.Instance.SetHint(message);
    }

    private void OnDestroy()
    {
        if (button != null)
            button.onClick.RemoveListener(HandleClick);
    }
}
