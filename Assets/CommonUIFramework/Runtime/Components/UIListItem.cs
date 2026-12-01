using UnityEngine;

namespace CommonUI
{
    /// <summary>
    /// 列表行的基类。行内按钮在预制体里绑定到本组件的 RaiseClick()，
    /// 由 UIListView 分发给窗口，窗口不需要为每个索引写一份按钮接线代码。
    /// </summary>
    public abstract class UIListItem : MonoBehaviour
    {
        [SerializeField] private UIListView owner;
        public int Index { get; private set; }
        public object Data { get; private set; }

        public void SetOwner(UIListView list)
        {
            owner = list;
        }

        public void Bind(object data, int index)
        {
            Data = data;
            Index = index;
            OnBind(data, index);
        }

        protected abstract void OnBind(object data, int index);

        public void RaiseClick()
        {
            if (owner != null) owner.NotifyItemClicked(this);
        }
    }
}
