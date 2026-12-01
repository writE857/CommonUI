using TMPro;
using UnityEngine;
using UnityEngine.UI;

// @trace UI-011, UI-012, UI-013
public sealed class GenericPageView : MonoBehaviour
{
    public TMP_Text title;
    public RectTransform content;
    public Button closeButton;
    public Image background;
}
