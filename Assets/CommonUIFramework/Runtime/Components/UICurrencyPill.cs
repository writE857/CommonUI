using UnityEngine;
using UnityEngine.UI;

namespace CommonUI
{
    /// <summary>
    /// 顶栏资源格子（体力 / 兑换票 / 金币）：图标 + 数字 + 加号。
    /// **一个格子一个预制体**，三个格子各自独立调（位置、图标、字号、配色、点开哪个弹窗都只改自己那份预制体）。
    ///
    /// 窗口只调用 <see cref="SetText"/> / <see cref="Punch"/>；
    /// 「点格子打开哪个弹窗」由预制体上的 <c>dialogKey / dialogPayload</c> 决定，
    /// 按钮也在自己的预制体里绑到 <see cref="OpenDialog"/>，窗口不需要知道这件事。
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class UICurrencyPill : MonoBehaviour
    {
        [SerializeField] private Image icon;
        [SerializeField] private Text valueText;
        [SerializeField] private UIPunchScale punch;

        [Header("点击行为（dialogKey 留空 = 不可点）")]
        [SerializeField] private string dialogKey = "ResourceDialogWindow";
        [SerializeField] private string dialogPayload = "stamina";

        public RectTransform Rect => transform as RectTransform;
        public Image Icon => icon;

        public string DialogPayload
        {
            get { return dialogPayload; }
        }

        public void SetText(string text)
        {
            if (valueText != null) valueText.text = text;
        }

        public void SetText(int value)
        {
            SetText(value.ToString());
        }

        /// <summary>落点时鼓一下。脉冲参数在预制体的 UIPunchScale 上调，这里不兜底创建。</summary>
        public void Punch()
        {
            if (punch == null) punch = GetComponent<UIPunchScale>();
            if (punch != null) punch.Punch();
        }

        /// <summary>预制体里的按钮绑这个方法。</summary>
        public void OpenDialog()
        {
            if (string.IsNullOrEmpty(dialogKey)) return;
            UIManager.Instance.Open(dialogKey, string.IsNullOrEmpty(dialogPayload) ? null : dialogPayload);
        }
    }
}
