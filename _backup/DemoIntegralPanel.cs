using System;

namespace CommonUI.Samples
{
    /// <summary>
    /// 「积分商城」的宿主钩子。框架本身不应该知道什么叫积分商店，
    /// 由宿主项目决定点开哪个面板；没挂宿主时窗口自己退化成一条提示。
    /// 示例工程里由 DemoIntegralLauncher 静态挂钩把它接到 Ade 的 IntegralGuideUI，不占场景节点。
    /// </summary>
    public static class DemoIntegralPanel
    {
        /// <summary>宿主注册的打开动作。</summary>
        public static Action Open;

        public static bool Available
        {
            get { return Open != null; }
        }

        public static void Request()
        {
            if (Open != null) Open();
        }
    }
}
