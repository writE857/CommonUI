using UnityEngine;

/// <summary>
/// 道具补充弹窗控制器：展示弹窗并在看完视频后补充道具次数。
/// </summary>
public sealed class ToolRewardController : UIWindowController
{
    public void OpenToolRewardModal(PondTool tool)
    {
        FishPondGame round = Root.GameplayPage != null ? Root.GameplayPage.Game : null;
        GameplayController gameplay = FindFirstObjectByType<GameplayController>(FindObjectsInactive.Include);
        if (gameplay == null || !gameplay.IsCurrentPondRound(round)) return;
        if (Root.PondRewardAdPending)
        {
            Root.ShowToast("正在等待视频结果");
            return;
        }

        if (Root.ToolRewardModal == null)
        {
            GameObject prefab = Resources.Load<GameObject>("ui/ToolRewardModal");
            if (prefab == null || !prefab.TryGetComponent(out ToolRewardModal modalPrefab))
            {
                Debug.LogError("[CommonUIRoot] ToolRewardModal prefab missing", this);
                Root.ShowToast("道具弹窗暂不可用");
                return;
            }
            Transform parent = GetComponent<UIAssembly>()?.partsRoot ?? (RectTransform)transform;
            Root.ToolRewardModal = Instantiate(modalPrefab, parent, false);
        }

        Root.ToolRewardModal.transform.SetAsLastSibling();
        Root.ToolRewardModal.Present(tool, () => RequestToolReward(round, tool), CloseToolRewardModal);
        Root.GameplayPage.SetToolRewardOpen(true);
    }

    public void CloseToolRewardModal()
    {
        if (Root.ToolRewardModal != null) Root.ToolRewardModal.gameObject.SetActive(false);
        if (Root.GameplayPage != null) Root.GameplayPage.SetToolRewardOpen(false);
    }

    public void RequestToolReward(FishPondGame round, PondTool tool)
    {
        GameplayController gameplay = FindFirstObjectByType<GameplayController>(FindObjectsInactive.Include);
        if (Root.PondRewardAdPending || Root.ToolRewardModal == null || !Root.ToolRewardModal.isActiveAndEnabled ||
            gameplay == null || !gameplay.IsCurrentPondRound(round)) return;
        Root.ToolRewardModal.SetStatus("视频播放中…", true);

        gameplay.PlayPondRewardAd("pond_tool_reward", success =>
        {
            if (gameplay == null || !gameplay.IsCurrentPondRound(round)) return;

            if (success && round.TryRestoreToolCharge(tool))
            {
                CloseToolRewardModal();
                Root.ShowToast("已获得 1 次道具使用机会");
            }
            else if (Root.ToolRewardModal != null && Root.ToolRewardModal.isActiveAndEnabled)
            {
                string status = success ? "当前无法补充该道具" : "视频未完成，请重试";
                Root.ToolRewardModal.SetStatus(status, false);
            }
        });
    }
}
