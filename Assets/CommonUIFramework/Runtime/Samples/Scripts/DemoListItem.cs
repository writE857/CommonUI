using UnityEngine;
using UnityEngine.UI;

namespace CommonUI.Samples
{
    public sealed class DemoListItem : UIListItem
    {
        [SerializeField] private Text label;
        [SerializeField] private Image background;

        protected override void OnBind(object data, int index)
        {
            if (label != null) label.text = data == null ? string.Empty : data.ToString();
            if (background != null) background.color = index % 2 == 0
                ? new Color(0.96f, 0.89f, 0.77f, 1f)
                : new Color(0.92f, 0.82f, 0.68f, 1f);
        }
    }
}
