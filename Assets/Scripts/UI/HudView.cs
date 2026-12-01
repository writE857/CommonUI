using TMPro;
using UnityEngine;
using UnityEngine.UI;

// @trace UI-001, UI-002, UI-003, UI-004, UI-010
public sealed class HudView : MonoBehaviour
{
    public TMP_Text staminaText;
    public TMP_Text staminaRecoveryText;
    public Image staminaRecoveryOverlay;
    public TMP_Text ticketText;
    public TMP_Text coinText;
    public Button staminaBox;
    public Button ticketBox;
    public Button coinBox;
    public Button settingsButton;
    public Button backButton;
    public RectTransform staminaAnchor;
    public RectTransform ticketAnchor;
    public RectTransform coinAnchor;

    /// <summary>玩法页的顶栏底色（奶油）；主界面隐藏，让位给美术背景。</summary>
    public Image backdrop;

    /// <summary>
    /// 设置齿轮贴左还是贴右：主界面贴左（和参考图一致），玩法页贴右，
    /// 左边那格让给「退出」箭头，两个按钮就不会叠在一起。
    /// </summary>
    public void SetSettingsOnRight(bool right)
    {
        if (settingsButton == null) return;
        RectTransform rt = settingsButton.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(right ? 1f : 0f, 0.5f);
        rt.anchoredPosition = new Vector2(right ? -70f : 70f, 0f);
    }
}
