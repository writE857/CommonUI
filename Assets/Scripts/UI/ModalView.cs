using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>通用弹窗：三种按钮 + 可选设置开关组，所有弹窗复用同一结构。</summary>
public sealed class ModalView : MonoBehaviour
{
    public RectTransform card;
    public CanvasGroup group;
    public TMP_Text title;
    public TMP_Text message;
    public Button primary;
    public Button secondary;
    public Button close;
    public Button backdrop;
    public TMP_Text primaryLabel;
    public TMP_Text secondaryLabel;
    public GameObject toggleRoot;
    public Toggle musicToggle;
    public Toggle sfxToggle;
    public Toggle vibrationToggle;
    public UIPopAnim popAnim;

    [Header("通用弹窗内容")]
    public GameObject messageBackground;
    public Image resourceBalanceBackground;
    public TMP_Text resourceBalance;
    public TMP_Text resourceGiftProgress;
    public TMP_Text resourceStatus;
    public Image resourcePrimaryIcon;
    public Image resourceSecondaryIcon;
    public TMP_Text resourcePrimaryLabel;
    public TMP_Text resourceSecondaryLabel;

    private Vector2? originalPrimaryPosition;
    private Vector2 originalMessagePosition;
    private Vector2 originalMessageSizeDelta;
    private Color originalPrimaryLabelColor;
    private Color originalSecondaryLabelColor;

    public void ApplyPresentation(Color labelColor, bool centerPrimary = false, bool centerMessage = false,
        float? messageHeight = null)
    {
        RectTransform primaryRect = (RectTransform)primary.transform;
        if (!originalPrimaryPosition.HasValue)
        {
            originalPrimaryPosition = primaryRect.anchoredPosition;
            originalMessagePosition = message.rectTransform.anchoredPosition;
            originalMessageSizeDelta = message.rectTransform.sizeDelta;
            originalPrimaryLabelColor = primaryLabel.color;
            originalSecondaryLabelColor = secondaryLabel.color;
        }

        Vector2 position = originalPrimaryPosition.Value;
        if (centerPrimary) position.x = 0f;
        primaryRect.anchoredPosition = position;
        if (centerMessage) message.rectTransform.anchoredPosition = Vector2.zero;
        if (messageHeight.HasValue)
            message.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, messageHeight.Value);
        primaryLabel.color = labelColor;
        secondaryLabel.color = labelColor;
    }

    public void RestorePresentation()
    {
        if (!originalPrimaryPosition.HasValue) return;

        ((RectTransform)primary.transform).anchoredPosition = originalPrimaryPosition.Value;
        message.rectTransform.anchoredPosition = originalMessagePosition;
        message.rectTransform.sizeDelta = originalMessageSizeDelta;
        primaryLabel.color = originalPrimaryLabelColor;
        secondaryLabel.color = originalSecondaryLabelColor;
        originalPrimaryPosition = null;
    }
}
