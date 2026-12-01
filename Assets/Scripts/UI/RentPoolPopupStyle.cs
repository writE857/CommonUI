using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>为生成的弹窗按钮应用通用关闭图标。</summary>
public static class RentPoolPopupStyle
{
    public static void StyleClose(Button button, UITheme theme)
    {
        if (button == null) return;
        Image image = button.targetGraphic as Image;
        if (image != null)
        {
            Sprite closeSprite = theme.popupCloseSprite != null ? theme.popupCloseSprite : theme.iconClose;
            if (closeSprite != null)
            {
                image.sprite = closeSprite;
                image.color = Color.white;
                image.type = Image.Type.Simple;
                image.preserveAspect = true;
                TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
                if (label != null) label.gameObject.SetActive(false);
            }
            else
            {
                image.color = theme.buttonBackground;
                TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
                if (label != null)
                {
                    label.gameObject.SetActive(true);
                    label.fontSize = 26f;
                    label.color = theme.textPrimary;
                    label.alignment = TextAlignmentOptions.Center;
                    label.text = "×";
                }
            }
        }
    }
}
