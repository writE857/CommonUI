using TMPro;
using UnityEngine;

namespace Ade_Framework.Jczw
{
    /// <summary>
    /// 抖音领取界面运行时使用的美术资源集合。
    /// </summary>
    /// <remarks>
    /// 资源实例位于 <c>Resources/JCZW/JczwClaimUiAssets</c>，后续替换字体或券图标时只需修改该资源。
    /// </remarks>
    [CreateAssetMenu(fileName = "JczwClaimUiAssets", menuName = "Ade Framework/JCZW/Claim UI Assets")]
    public sealed class JczwClaimUiAssets : ScriptableObject
    {
        /// <summary>
        /// Resources 下的资源加载路径，不包含扩展名。
        /// </summary>
        private const string ResourcePath = "JCZW/JczwClaimUiAssets";

        /// <summary>
        /// 支持中文显示的 TextMeshPro 字体资源。
        /// </summary>
        [SerializeField]
        private TMP_FontAsset fontAsset;

        /// <summary>
        /// 兑换券入口和票券主体使用的图标。
        /// </summary>
        [SerializeField]
        private Sprite couponIcon;

        /// <summary>
        /// 获取领取界面使用的 TextMeshPro 字体。
        /// </summary>
        public TMP_FontAsset FontAsset
        {
            get { return fontAsset; }
        }

        /// <summary>
        /// 获取领取界面使用的兑换券图标。
        /// </summary>
        public Sprite CouponIcon
        {
            get { return couponIcon; }
        }

        /// <summary>
        /// 从 Resources 加载领取界面资源集合。
        /// </summary>
        /// <returns>加载成功时返回资源集合；资源缺失时返回 <see langword="null"/>。</returns>
        public static JczwClaimUiAssets Load()
        {
            return Resources.Load<JczwClaimUiAssets>(ResourcePath);
        }
    }
}
