using System;

/// <summary>平台能力接口。真实抖音 SDK 通过实现这些接口注入；当前模板提供可运行的 Mock 实现。</summary>
// @trace UI-006, UI-007, UI-008, UI-009, PLAT-001
public interface IAdService
{
    void Play(string placement, Action<bool> onCompleted);
}

public interface IShareService
{
    void Open(string scene, Action<bool> onCompleted);
}

public interface IDouyinService
{
    void ShareFriend(Action<bool> onCompleted);
    void OpenShop();
    void OpenSubscribe(Action<bool> onCompleted);
    void OpenEntryReward(Action<bool> onCompleted);
}
