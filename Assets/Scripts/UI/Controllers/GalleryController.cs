using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 图鉴窗口控制器：一级目录列表 + 二级网格页，含显隐、领取与一键领取。
/// 按钮由预制体 Inspector 绑定，代码里不注册 UnityEvent。
/// </summary>
public sealed class GalleryController : UIWindowController
{
    /// <summary>图鉴一级目录：10 个生物分类，副标题给出该类说明，左侧用该类代表素材，右侧显示已收录 / 总数。</summary>
    private List<ListRowData> BuildGalleryRows()
    {
        Sprite[] sprites = Theme != null ? Theme.galleryFishSprites : null;
        var rows = new List<ListRowData>(GalleryCatalog.CategoryCount);
        for (int i = 0; i < GalleryCatalog.CategoryCount; i++)
        {
            int count = GalleryCatalog.CountOf(i);
            int[] members = GalleryCatalog.CategorySpecies[i];
            int collected = 0;
            int pending = 0;
            int iconIndex = members[0];
            foreach (int index in members)
            {
                if (State.IsGalleryDiscovered(index))
                {
                    if (collected == 0) iconIndex = index;
                    collected++;
                }
                if (State.CanClaimGalleryReward(index)) pending++;
            }
            Sprite iconSprite = sprites != null && iconIndex < sprites.Length ? sprites[iconIndex] : null;
            rows.Add(new ListRowData
            {
                title = GalleryCatalog.CategoryNames[i],
                subtitle = pending > 0
                    ? $"可领 {CurrencyRichText.Coin(pending * GalleryCatalog.CoinReward)}"
                    : GalleryCatalog.CategoryNotes[i],
                progress = count > 0 ? collected / (float)count : 0f,
                progressText = collected + "/" + count,
                icon = true,
                iconSprite = iconSprite
            });
        }
        return rows;
    }

    public void OpenGalleryModal()
    {
        ListModalView modal = Root.FindListModal(CommonUIRoot.ListModalIndex.Gallery);
        if (modal == null) return;
        modal.onRowClicked = category => OpenGalleryGrid(category);
        modal.onActionClicked = null;
        Root.OpenListModal(modal, "图鉴", BuildGalleryRows());
    }

    /// <summary>打开图鉴二级网格页（静态 prefab，格子烘焙在 YAML 里，按分类筛选显隐）。</summary>
    public void OpenGalleryGrid(int category)
    {
        ModalView modal = Root.GalleryGridModal;
        if (modal == null || State == null || category < 0 || category >= GalleryCatalog.CategoryCount) return;

        Root.GalleryCategory = category;
        modal.gameObject.SetActive(true);
        if (modal.group != null) { modal.group.alpha = 1f; modal.group.blocksRaycasts = true; }
        if (modal.title != null) modal.title.text = GalleryCatalog.CategoryNames[category];
        if (modal.message != null) modal.message.gameObject.SetActive(true);
        if (modal.toggleRoot != null) modal.toggleRoot.SetActive(false);

        if (Root.GalleryCells == null)
        {
            Root.GalleryCells = modal.GetComponentsInChildren<GalleryCellView>(true);
            // 每个格子的「领取」按钮由预制体 Inspector 绑定 ClaimGalleryCell，并传入对应 GalleryCellView。
        }
        RefreshGalleryGrid();

        ScrollRect scroll = modal.GetComponentInChildren<ScrollRect>();
        if (scroll != null)
        {
            Canvas.ForceUpdateCanvases();
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 1f;
        }

        // 二级页复用通用弹窗结构：按钮本身在 GalleryGridModal.prefab 里绑到 ModalController 的四个入口，
        // 这里只把「这一次」要执行的动作注进去。
        // X / 遮罩：整个图鉴关掉，回到主页面。
        // 「< 返回图鉴列表」：只退回一级目录。
        // 「一键领取」：批量领取可领取的格子。
        ModalController controller = modal.GetComponent<ModalController>();
        if (controller != null)
            controller.SetActions(CloseGalleryGrid, ClaimAllGallery, CloseGalleryAll, CloseGalleryAll);

        // 二级页是整页覆盖：先把一级目录收起来，避免两层面板的标题、按钮互相透出。
        SetGalleryListActive(false);

        if (modal.popAnim != null && Config != null)
            modal.popAnim.PlayPop(Config.popFrom, Config.popDuration, Config.popBounce);
    }

    public void RefreshGalleryGrid()
    {
        if (Root.GalleryCells == null || Root.GalleryCategory < 0 || !Root.GalleryGridModal.gameObject.activeSelf) return;
        int discoveredCount = 0;
        int canClaimCount = 0;
        foreach (GalleryCellView cell in Root.GalleryCells)
        {
            bool visible = cell.category == Root.GalleryCategory;
            if (cell.cell != null) cell.cell.SetActive(visible);
            if (!visible) continue;
            int index = cell.atlasIndex;
            bool discovered = State.IsGalleryDiscovered(index);
            bool canClaim = State.CanClaimGalleryReward(index);
            cell.ShowProgress(discovered, State.IsGalleryClaimed(index), canClaim);
            if (discovered) discoveredCount++;
            if (canClaim) canClaimCount++;
        }

        ModalView modal = Root.GalleryGridModal;
        if (modal.message != null)
        {
            int total = GalleryCatalog.CountOf(Root.GalleryCategory);
            modal.message.text = discoveredCount == 0 ? $"已收录 0/{total} · 捞到即可收录" : $"已收录 {discoveredCount}/{total}";
        }
        if (modal.secondary != null) modal.secondary.interactable = canClaimCount > 0;
        if (modal.secondaryLabel != null)
            modal.secondaryLabel.text = canClaimCount > 0 ? $"一键领取（{canClaimCount}）" : "一键领取";
    }

    /// <summary>关闭图鉴二级网格页，回到一级目录列表。</summary>
    public void CloseGalleryGrid()
    {
        ModalView modal = Root.GalleryGridModal;
        if (modal == null) return;
        if (modal.popAnim != null && Config != null)
            modal.popAnim.PlayShrink(0.78f, 0.12f, () =>
            {
                modal.gameObject.SetActive(false);
                Root.GalleryCategory = -1;
                SetGalleryListActive(true);
            });
        else
        {
            modal.gameObject.SetActive(false);
            Root.GalleryCategory = -1;
            SetGalleryListActive(true);
        }
    }

    /// <summary>关掉整个图鉴（两级），回到主页面。</summary>
    public void CloseGalleryAll()
    {
        ModalView modal = Root.GalleryGridModal;
        if (modal == null) return;

        void Hide()
        {
            modal.gameObject.SetActive(false);
            Root.GalleryCategory = -1;
            ListModalView list = Root.FindListModal(CommonUIRoot.ListModalIndex.Gallery);
            if (list == null) return;
            Root.ListModalStack.Remove(list);
            list.gameObject.SetActive(false);
        }

        if (modal.popAnim != null && Config != null)
            modal.popAnim.PlayShrink(0.78f, 0.12f, Hide);
        else
            Hide();
    }

    /// <summary>显示 / 隐藏图鉴一级目录列表。</summary>
    public void SetGalleryListActive(bool active)
    {
        ListModalView list = Root.FindListModal(CommonUIRoot.ListModalIndex.Gallery);
        if (list == null) return;
        list.gameObject.SetActive(active);
        if (active) list.RefreshRows(BuildGalleryRows());
    }

    public void ClaimGalleryCell(GalleryCellView cell)
    {
        if (cell.category != Root.GalleryCategory || !Root.GalleryGridModal.gameObject.activeSelf) return;
        ShowGalleryReward(State.ClaimGalleryReward(cell.atlasIndex), cell.claim.transform);
    }

    public void ClaimAllGallery()
    {
        if (Root.GalleryCategory < 0 || !Root.GalleryGridModal.gameObject.activeSelf) return;
        int amount = State.ClaimGalleryRewards(GalleryCatalog.CategorySpecies[Root.GalleryCategory]);
        ShowGalleryReward(amount, Root.GalleryGridModal.secondary.transform);
    }

    public void ShowGalleryReward(int amount, Transform from)
    {
        if (amount <= 0) return;
        Root.PlayRewardFx(RewardKind.Coin, amount, CoinFlyHelper.GetScreenPosition(from));
        Root.ShowToast(Root.RewardToast(coins: amount));
    }
}
