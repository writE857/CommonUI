using UnityEngine;
using UnityEngine.UI;

namespace CommonUI.Samples
{
    public sealed class ConfirmDialogWindow : UIWindow
    {
        [SerializeField] private Text messageText;

        protected override void OnOpen(object payload)
        {
            if (messageText != null) messageText.text = payload as string ?? "确认操作？";
        }

        public void Confirm()
        {
            UIManager.Instance.Close(Key);
            ShowToast("已确认");
        }

        public void Cancel()
        {
            UIManager.Instance.Close(Key);
        }
    }
}
