using System;
using UnityEngine;
using UnityEngine.UI;

namespace CommonUI
{
    /// <summary>
    /// 一级分类页签：一个页签一个节点，选中状态只改自己这身皮（底 + 文字）。
    ///
    /// 和 <see cref="UIListItem"/> 同一套路：按钮在预制体里绑 <see cref="Click"/>，
    /// 窗口订阅 <see cref="Clicked"/> 自己决定切哪个分类，不需要给每个页签写一个窗口方法。
    /// </summary>
    [RequireComponent(typeof(Button))]
    public sealed class UITabItem : MonoBehaviour
    {
        [Tooltip("页签序号，从 0 开始，和窗口里的分类数组一一对应")]
        [SerializeField] private int index;

        [SerializeField] private Text label;
        [SerializeField] private Image background;

        [Header("配色")]
        [SerializeField] private Color labelNormal = new Color(0.45f, 0.38f, 0.30f, 1f);
        [SerializeField] private Color labelSelected = Color.white;
        [SerializeField] private Color backgroundNormal = new Color(1f, 1f, 1f, 0f);
        [SerializeField] private Color backgroundSelected = new Color(0.82f, 0.48f, 0.20f, 1f);

        public int Index => index;

        /// <summary>被点击时触发（参数是自己），窗口在 OnInit 里订阅。</summary>
        public event Action<UITabItem> Clicked;

        /// <summary>预制体里的按钮绑这个方法。</summary>
        public void Click()
        {
            if (Clicked != null) Clicked(this);
        }

        public void SetSelected(bool selected)
        {
            if (background != null) background.color = selected ? backgroundSelected : backgroundNormal;
            if (label == null) return;
            label.color = selected ? labelSelected : labelNormal;
            label.fontStyle = selected ? FontStyle.Bold : FontStyle.Normal;
        }

        public void SetLabel(string text)
        {
            if (label != null) label.text = text;
        }
    }
}
