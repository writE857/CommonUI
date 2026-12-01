using UnityEngine;
using UnityEngine.UI;

namespace CommonUI.Samples
{
    /// <summary>
    /// 任务行里的一格奖励：上面图标、下面数量。
    /// 行预制体里静态摆 4 个，按数据个数开关，换奖励样式只改这一个格子节点。
    /// </summary>
    public sealed class TaskRewardSlot : MonoBehaviour
    {
        [SerializeField] private Image icon;
        [SerializeField] private Text amount;

        public void Bind(Sprite sprite, int value)
        {
            gameObject.SetActive(true);
            if (icon != null && sprite != null) icon.sprite = sprite;
            if (amount != null) amount.text = Format(value);
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

        /// <summary>大数字缩写：12000 → 1.2万，和参考排版里那种「90600」并存。</summary>
        private static string Format(int value)
        {
            if (value >= 100000) return (value / 10000f).ToString("0.#") + "万";
            return value.ToString();
        }
    }
}
