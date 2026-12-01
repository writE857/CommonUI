using UnityEngine;
using UnityEngine.UI;

namespace CommonUI.Samples
{
    public sealed class SettingsWindow : UIWindow
    {
        [SerializeField] private Text statusText;

        private bool _music = true;
        private bool _sfx = true;

        protected override void OnOpen(object payload)
        {
            RefreshStatus();
        }

        public void SetMusic(bool value)
        {
            _music = value;
            RefreshStatus();
        }

        public void SetSfx(bool value)
        {
            _sfx = value;
            RefreshStatus();
        }

        public void CloseSelf()
        {
            UIManager.Instance.Close(Key);
        }

        private void RefreshStatus()
        {
            if (statusText == null) return;
            statusText.text = "音乐 " + (_music ? "开" : "关") + "     音效 " + (_sfx ? "开" : "关");
        }
    }
}
