using Ade_Framework;

/// <summary>
/// 兑换商城（积分商城）弹窗的统一入口。
/// 主界面按钮点击和「从局内返回主界面」自动弹出都走这里，
/// 平台判断、登录状态与服务端开关只维护一份，避免两处判定漂移。
/// </summary>
public static class IntegralGuideEntry
{
    /// <summary>当前是否满足展示兑换商城入口的条件；非 Ade 平台恒为否。</summary>
    public static bool CanOpen()
    {
#if Ade_TT || Ade_WX
        return AdeSDK.TryGetInstance(out AdeSDK sdk)
            && sdk.IsJczwLoginReady
            && sdk.JczwSession != null
            && sdk.JczwSession.ShouldShowMiniProgramButton;
#else
        return false;
#endif
    }

    /// <summary>满足条件时打开兑换商城弹窗；返回是否成功打开。</summary>
    public static bool TryShow()
    {
        if (!CanOpen())
            return false;

        IntegralGuidePlane.Instance.Show();
        return true;
    }
}
