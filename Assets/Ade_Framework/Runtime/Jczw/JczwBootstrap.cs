using UnityEngine;
using Ade_Framework.Configuration;

namespace Ade_Framework.Jczw
{
    /// <summary>
    /// 在场景中配置并初始化 JCZW 双平台客户端。
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-1000)]
    public sealed class JczwBootstrap : MonoBehaviour
    {
        /// <summary>
        /// 运行时创建的客户端配置。
        /// </summary>
        private JczwClientConfig clientConfig;

        /// <summary>
        /// 是否已经完成初始化。
        /// </summary>
        private bool isInitialized;

        /// <summary>
        /// 获取运行时客户端配置。
        /// </summary>
        public JczwClientConfig ClientConfig
        {
            get { return clientConfig; }
        }

        /// <summary>
        /// 获取是否已经完成初始化。
        /// </summary>
        public bool IsInitialized
        {
            get { return isInitialized; }
        }

        /// <summary>
        /// 在场景加载时按当前构建宏初始化 JCZW 客户端。
        /// </summary>
        private void Awake()
        {
            Initialize();
        }

        /// <summary>
        /// 创建当前平台配置并初始化登录、网络和领取协调器。
        /// </summary>
        public void Initialize()
        {
            if (isInitialized)
            {
                return;
            }

            clientConfig = JczwClientConfig.CreateForCurrentBuild();

            JczwApiClient apiClient = JczwApiClient.Instance;
            apiClient.RequestTimeoutSeconds = AdeGameConfigManager.RequestTimeoutSeconds;

            JczwAuthManager.Instance.Configure(
                clientConfig,
                JczwPlatformSdkBridgeFactory.CreateForCurrentBuild(),
                apiClient,
                new PlayerPrefsJczwSessionStore());

            JczwClaimManager.Instance.Configure(
                clientConfig,
                apiClient);

            isInitialized = true;
        }
    }
}
