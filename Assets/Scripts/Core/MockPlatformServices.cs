using System;
using System.Collections;
using UnityEngine;

/// <summary>编辑器与真机联调用的模拟实现；AutoSucceed=false 可测失败分支。</summary>
// @trace UI-006, UI-007, UI-008, UI-009, PLAT-001
public sealed class MockPlatformServices : MonoBehaviour, IAdService, IShareService, IDouyinService
{
    [SerializeField] private bool autoSucceed = true;
    [Min(0f), SerializeField] private float mockDelaySeconds = 0.5f;

    public void Play(string placement, Action<bool> onCompleted)
    {
        Debug.Log($"[MockPlatform] ad placement={placement}, simulated={(autoSucceed ? "success" : "fail")}");
        Complete(onCompleted);
    }

    public void Open(string scene, Action<bool> onCompleted)
    {
        Debug.Log($"[MockPlatform] share scene={scene}");
        Complete(onCompleted);
    }

    public void ShareFriend(Action<bool> onCompleted)
    {
        Debug.Log("[MockPlatform] share to friend");
        Complete(onCompleted);
    }

    public void OpenShop()
    {
        Debug.Log("[MockPlatform] open points shop (placeholder)");
    }

    public void OpenSubscribe(Action<bool> onCompleted)
    {
        Debug.Log("[MockPlatform] open subscription dialog (placeholder)");
        Complete(onCompleted);
    }

    public void OpenEntryReward(Action<bool> onCompleted)
    {
        Debug.Log("[MockPlatform] open sidebar entry reward (placeholder)");
        Complete(onCompleted);
    }

    private void Complete(Action<bool> callback)
    {
        if (callback == null) return;
        StartCoroutine(CompleteRoutine(callback));
    }

    private IEnumerator CompleteRoutine(Action<bool> callback)
    {
        yield return new WaitForSecondsRealtime(mockDelaySeconds);
        callback(autoSucceed);
    }
}
