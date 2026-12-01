using UnityEngine;

namespace CommonUI.Samples
{
    /// <summary>示例入口：场景里只挂这一个业务脚本，其余全部由预制体与窗口自包含。</summary>
    public sealed class DemoBootstrap : MonoBehaviour
    {
        [SerializeField] private UIWindowCatalog catalog;

        private void Awake()
        {
            UIManager.Instance.SetCatalog(catalog);
        }

        private void Start()
        {
            UIManager.Instance.Open("HudWindow");
            UIManager.Instance.Open("MainMenuWindow");
        }
    }
}
