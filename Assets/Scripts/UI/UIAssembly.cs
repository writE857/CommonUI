using UnityEngine;

/// <summary>
/// 挂载在 CommonCanvas 上的装配清单：持有各独立 UI 预制体的引用。
/// 每个页面 / 弹窗都是独立 prefab，可在编辑器里双击单独修改；
/// 运行时由 CommonUIRoot 依据本清单实例化并自动发现组件完成绑定。
/// </summary>
public sealed class UIAssembly : MonoBehaviour
{
    [Header("顶栏")]
    public GameObject hudPrefab;

    [Header("页面（按 PageId 顺序：Main/Gameplay/Result/Rank/Task/Gallery/Shop）")]
    public GameObject[] pagePrefabs;

    [Header("弹窗（3 个，复用同一套 ModalView 结构）")]
    public GameObject[] modalPrefabs;

    [Header("列表弹窗（排行榜 / 任务 / 图鉴，顺序固定）")]
    public GameObject[] listModalPrefabs;

    [Header("图鉴二级网格页（一级目录点进去的网格）")]
    public GameObject galleryGridPrefab;

    [Header("浮层")]
    public GameObject taskFloatPrefab;
    public GameObject toastPrefab;
    public GameObject ticketDropPrefab;
    public GameObject rewardFxPrefab;

    [Header("装配容器（运行时把各 prefab 实例化到其下）")]
    public RectTransform partsRoot;
}
