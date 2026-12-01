using UnityEngine;

namespace CommonUI
{
    /// <summary>窗口 / 抽屉 / 脉冲共用的缓动类型。枚举值会序列化进预制体，不要改已有项的顺序。</summary>
    public enum UIEase
    {
        Linear = 0,
        EaseOutCubic = 1,
        EaseOutQuart = 2,
        SmoothStep = 3,
        EaseOutBack = 4
    }

    public static class UIEaseUtility
    {
        /// <summary>把 0~1 的线性进度映射成缓动进度。</summary>
        public static float Evaluate(UIEase ease, float t)
        {
            t = Mathf.Clamp01(t);
            switch (ease)
            {
                case UIEase.EaseOutCubic:
                    return 1f - Mathf.Pow(1f - t, 3f);
                case UIEase.EaseOutQuart:
                    return 1f - Mathf.Pow(1f - t, 4f);
                case UIEase.SmoothStep:
                    return Mathf.SmoothStep(0f, 1f, t);
                case UIEase.EaseOutBack:
                    const float c1 = 1.70158f;
                    const float c3 = c1 + 1f;
                    float p = t - 1f;
                    return 1f + c3 * p * p * p + c1 * p * p;
                default:
                    return t;
            }
        }
    }
}
