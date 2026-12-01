using UnityEngine;
/// <summary>
/// 独立 prefab 装配：CommonCanvas 不再内嵌整棵 UI，而是持有各页面/弹窗的 prefab 引用，
/// 运行时实例化到 partsRoot 并按组件类型自动发现、绑定。每个子 prefab 都可在编辑器里单独修改。
/// 已烘焙进场景的 UI 复用原实例，并补齐缺失的首页绑定。
/// </summary>
public sealed partial class CommonUIRoot
{
    private bool _assembled;

    private void EnsureAssembled(UITheme theme)
    {
        if (_assembled) return;
        _assembled = true;

        // 场景已烘焙时复用现有 UI。首页预制体重新导入后，单独补回可能丢失的引用。
        if (hud != null && pages != null && pages.Length > 0)
        {
            RestoreMainPageBinding();
            return;
        }

        UIAssembly asm = GetComponent<UIAssembly>();
        if (asm == null)
        {
            Debug.LogError("[CommonUIRoot] no UIAssembly and no serialized views; UI cannot be assembled");
            return;
        }

        Transform parent = asm.partsRoot != null ? asm.partsRoot : transform;

        HudView hudView = InstantiateView<HudView>(asm.hudPrefab, parent);

        // 页面必须放进「顶栏以下」的容器里：
        // prefab 里的页面是全屏拉伸（offset 0），直接挂在 partsRoot 会和顶栏同高，
        // 把返回键 / 设置 / 体力票金币整条盖住。这里补一个和 UILayoutFactory 一致的偏移容器。
        RectTransform pagesRoot = UIWidgets.Rect("Pages", parent, Vector2.zero, Vector2.one,
            Vector2.zero, new Vector2(0f, -UILayoutFactory.HudHeight));

        UIView[] pageViews = new UIView[7];
        MainPageView main = null;
        GameplayPageView gameplay = null;
        ResultPageView result = null;
        if (asm.pagePrefabs != null)
        {
            foreach (GameObject prefab in asm.pagePrefabs)
            {
                MainPageView mainPrefab = prefab != null ? prefab.GetComponent<MainPageView>() : null;
                UIView view = InstantiateView<UIView>(prefab, mainPrefab != null && mainPrefab.menuHud != null ? parent : pagesRoot);
                if (view == null) continue;
                int idx = (int)view.pageId;
                if (idx < 0 || idx >= pageViews.Length) continue;
                pageViews[idx] = view;
            }
        }
        main = FindView<MainPageView>(pageViews);
        gameplay = FindView<GameplayPageView>(pageViews);
        result = FindView<ResultPageView>(pageViews);

        ModalView[] modalViews = new ModalView[3];
        if (asm.modalPrefabs != null)
            for (int i = 0; i < modalViews.Length && i < asm.modalPrefabs.Length; i++)
                modalViews[i] = InstantiateView<ModalView>(asm.modalPrefabs[i], parent);

        ListModalView[] listModalViews = new ListModalView[3];
        if (asm.listModalPrefabs != null)
            for (int i = 0; i < listModalViews.Length && i < asm.listModalPrefabs.Length; i++)
                listModalViews[i] = InstantiateView<ListModalView>(asm.listModalPrefabs[i], parent);

        // 图鉴二级网格页：必须在列表弹窗之后实例化，否则层级会被一级目录列表压住。
        ModalView galleryGrid = InstantiateView<ModalView>(asm.galleryGridPrefab, parent);

        TaskFloatView taskFloatView = InstantiateView<TaskFloatView>(asm.taskFloatPrefab, parent);
        TicketDropView drop = InstantiateView<TicketDropView>(asm.ticketDropPrefab, parent);
        ToastView toastView = InstantiateView<ToastView>(asm.toastPrefab, parent);
        RewardFxView fx = InstantiateView<RewardFxView>(asm.rewardFxPrefab, parent);

        Bind(hudView, pageViews, modalViews, listModalViews, galleryGrid, main, gameplay, result, taskFloatView, drop, toastView, fx);
        Debug.Log("[CommonUIRoot] assembled UI from independent prefabs");
    }

    private void RestoreMainPageBinding()
    {
        UIView page = FindPage(PageId.Main);
        if (mainPage == null && page != null)
            mainPage = page.GetComponent<MainPageView>();

        if (mainPage == null)
            mainPage = GetComponentInChildren<MainPageView>(true);

        if (mainPage == null)
            mainPage = InstantiateMainPage();

        if (mainPage == null || !mainPage.TryGetComponent(out UIView recoveredPage)
            || recoveredPage.pageId != PageId.Main || page == recoveredPage)
            return;

        int index = page != null ? System.Array.IndexOf(pages, page) : (int)PageId.Main;
        if (page != null) page.gameObject.SetActive(false);
        pages[index] = recoveredPage;
    }

    private MainPageView InstantiateMainPage()
    {
        UIAssembly asm = GetComponent<UIAssembly>();
        int index = (int)PageId.Main;
        if (asm == null || asm.pagePrefabs == null || asm.pagePrefabs.Length <= index)
            return null;

        GameObject prefab = asm.pagePrefabs[index];
        if (prefab == null || !prefab.TryGetComponent<MainPageView>(out _)
            || !prefab.TryGetComponent(out UIView page) || page.pageId != PageId.Main)
            return null;

        Transform parent = asm.partsRoot != null ? asm.partsRoot : transform;
        MainPageView view = InstantiateView<MainPageView>(prefab, parent);
        if (hud.transform.parent == parent)
            view.transform.SetSiblingIndex(hud.transform.GetSiblingIndex() + 1);
        return view;
    }

    private static T InstantiateView<T>(GameObject prefab, Transform parent) where T : Component
    {
        if (prefab == null) return null;
        GameObject instance = Instantiate(prefab, parent);
        instance.name = prefab.name;
        T view = instance.GetComponent<T>();
        if (view == null)
            Debug.LogError($"[CommonUIRoot] prefab {prefab.name} missing {typeof(T).Name}");
        return view;
    }

    private static T FindView<T>(UIView[] pages) where T : Component
    {
        foreach (UIView page in pages)
            if (page != null)
            {
                T view = page.GetComponent<T>();
                if (view != null) return view;
            }
        return null;
    }
}
