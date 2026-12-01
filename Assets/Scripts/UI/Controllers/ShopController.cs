using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 兑换商城窗口控制器：构建商品行、刷新余额与按钮状态，处理购买与「兑换票换金币」。
/// 按钮事件由预制体 Inspector 绑定到本类 public 方法，代码里不注册 UnityEvent。
/// </summary>
public sealed class ShopController : UIWindowController
{
    private ShopProduct FindCoinExchangeProduct()
    {
        foreach (ShopProduct product in ShopService.Products)
            if (product != null && product.costType == "ticket" && product.rewardType == "coin") return product;
        return null;
    }

    /// <summary>金币弹窗的「兑换」按钮是否可用（供资源弹窗控制器查询）。</summary>
    public bool CanExchangeCoinProduct()
    {
        if (Root.ShopService == null) Root.ShopService = GameContext.Shop ?? new ShopService(State);
        ShopProduct product = FindCoinExchangeProduct();
        return product != null && Root.ShopService.CanBuy(product);
    }

    public void BuildShopPage()
    {
        GenericPageView page = Root.FindPage(PageId.Shop)?.GetComponent<GenericPageView>();
        if (page == null || page.content == null) return;

        Root.ShopService = GameContext.Shop ?? new ShopService(State);
        if (page.title != null) page.title.text = "兑换商城";

        for (int i = page.content.childCount - 1; i >= 0; i--)
            Destroy(page.content.GetChild(i).gameObject);

        Root.ShopRows.Clear();
        Root.ShopBalanceLabel = UIWidgets.Text("CurrencyBalance", page.content,
            string.Empty, 30f, Theme.textPrimary, TextAlignmentOptions.Center, Theme.ResolvedFont);
        RectTransform balanceRect = Root.ShopBalanceLabel.rectTransform;
        balanceRect.anchorMin = new Vector2(0f, 1f);
        balanceRect.anchorMax = new Vector2(1f, 1f);
        balanceRect.pivot = new Vector2(0.5f, 1f);
        balanceRect.sizeDelta = new Vector2(0f, 58f);
        balanceRect.anchoredPosition = new Vector2(0f, -18f);

        for (int i = 0; i < ShopService.Products.Length; i++)
            BuildShopRow(page.content, ShopService.Products[i], i);

        RefreshShopPage();
    }

    public void BuildShopRow(RectTransform content, ShopProduct product, int index)
    {
        Image background = UIWidgets.Image("Shop_" + product.id, content,
            Theme.cardBackground, Theme.cardSprite ?? Theme.roundedSprite);
        RectTransform row = background.rectTransform;
        row.anchorMin = row.anchorMax = new Vector2(0.5f, 1f);
        row.pivot = new Vector2(0.5f, 1f);
        row.sizeDelta = new Vector2(900f, 138f);
        row.anchoredPosition = new Vector2(0f, -94f - index * 154f);

        Sprite currency = Root.ProjectIcon(product.costType == "ticket" ? "ticket" : "coin");
        Image icon = UIWidgets.Image("CostIcon", row, Color.white, currency);
        PlaceShopRect(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(68f, 68f), new Vector2(50f, 0f));

        TMP_Text title = UIWidgets.Text("ProductTitle", row, product.title, 30f,
            Theme.textPrimary, TextAlignmentOptions.MidlineLeft, Theme.ResolvedFont);
        PlaceShopRect(title.rectTransform, new Vector2(0f, 1f), new Vector2(510f, 44f), new Vector2(104f, -20f));

        TMP_Text subtitle = UIWidgets.Text("ProductDetail", row, product.subtitle, 24f,
            Theme.textSecondary, TextAlignmentOptions.MidlineLeft, Theme.ResolvedFont);
        PlaceShopRect(subtitle.rectTransform, new Vector2(0f, 1f), new Vector2(510f, 46f), new Vector2(104f, -66f));

        Button button = UIWidgets.Button("Exchange", row, "兑换", Theme.ResolvedFont,
            Theme.success, Color.white, 23f, Theme.greenButtonSprite ?? Theme.roundedSprite);
        PlaceShopRect(button.GetComponent<RectTransform>(), new Vector2(1f, 0.5f),
            new Vector2(174f, 76f), new Vector2(-106f, 0f));

        // 「兑换」按钮事件由预制体 Inspector 绑定到 BuyShopProduct，并传入商品序号。
        Root.ShopRows.Add(new CommonUIRoot.ShopProductRow
        {
            product = product,
            button = button,
            actionLabel = button.GetComponentInChildren<TMP_Text>(true)
        });
    }

    private static void PlaceShopRect(RectTransform rect, Vector2 anchor, Vector2 size, Vector2 position)
    {
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = anchor;
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
    }

    public void RefreshShopPage()
    {
        if (Root.ShopBalanceLabel == null || Root.ShopService == null) return;
        Root.ShopBalanceLabel.text = $"兑换票 {State.Tickets} 张     ·     金币 {State.Coins}";
        for (int i = 0; i < Root.ShopRows.Count; i++)
        {
            CommonUIRoot.ShopProductRow row = Root.ShopRows[i];
            row.actionLabel.text = Root.ShopService.ActionLabel(row.product);
            row.button.interactable = Root.ShopService.CanBuy(row.product);
        }
    }

    public void BuyShopProduct(int index)
    {
        if (Root.ShopService == null || index < 0 || index >= Root.ShopRows.Count) return;
        CommonUIRoot.ShopProductRow row = Root.ShopRows[index];
        ShopProduct product = row.product;
        if (!Root.ShopService.Buy(product))
        {
            Root.ShowToast(Root.ShopService.ActionLabel(product));
            RefreshShopPage();
            return;
        }

        RewardKind rewardKind = product.rewardType == "ticket" ? RewardKind.Ticket
            : product.rewardType == "coin" ? RewardKind.Coin : RewardKind.Stamina;
        Root.PlayRewardFx(rewardKind, product.amount, CoinFlyHelper.GetScreenPosition(row.button.transform));
        Root.ShowToast(Root.RewardToast(rewardKind, product.amount));
        RefreshShopPage();
    }

    /// <summary>金币弹窗的兑换：完整实现放在商城控制器，资源弹窗控制器直接调用本方法。</summary>
    public void ExchangeCoinProduct(Transform source)
    {
        if (Root.ShopService == null) Root.ShopService = GameContext.Shop ?? new ShopService(State);
        ShopProduct product = FindCoinExchangeProduct();
        if (product == null || !Root.ShopService.Buy(product))
        {
            Root.ShowToast(product == null ? "兑换暂不可用" : Root.ShopService.ActionLabel(product));
            Root.RefreshResourceModal();
            return;
        }

        Vector2 origin = CoinFlyHelper.GetScreenPosition(source);
        int amount = product.amount;
        if (Root.ResourceModal != null && Root.ResourceModal.gameObject.activeSelf
            && Root.ModalStack.Count > 0 && Root.ModalStack[Root.ModalStack.Count - 1] == Root.ResourceModal)
            Root.CloseTopModal();
        Root.ShowToast(Root.RewardToast(coins: amount));
        Root.PlayRewardFx(RewardKind.Coin, amount, origin);
        Root.Refresh();
    }
}
