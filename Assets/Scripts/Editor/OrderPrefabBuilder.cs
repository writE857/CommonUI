using System;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>把玩法页的订单卡拆成可单独调位置的嵌套预制体。</summary>
public static class OrderPrefabBuilder
{
    private const string GameplayPagePath = "Assets/Prefabs/UI/Parts/GameplayPage.prefab";
    private const string OrderFolder = "Assets/Prefabs/UI/Parts/Orders";
    private const string OrderPrefix = OrderFolder + "/Order_";
    private const string ThemePath = "Assets/Settings/UI/UITheme.asset";

    [MenuItem("Tools/Common UI Template/Rebuild Order Prefabs")]
    public static void RebuildMenu() => Rebuild();

    [MenuItem("Tools/Common UI Template/Rebuild Order 0 Prefab")]
    public static void RebuildOrderZeroMenu() => RebuildOrderZero();

    public static void RebuildOrderZero()
    {
        EnsureFolder(OrderFolder);
        UITheme theme = AssetDatabase.LoadAssetAtPath<UITheme>(ThemePath);
        TMP_FontAsset font = theme != null ? theme.ResolvedFont : TMP_Settings.defaultFontAsset;
        UpdateOrderPrefab(OrderPrefix + "0.prefab", theme, font, 0);
        RepairGameplayPageOrderReferences();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[OrderPrefabBuilder] rebuilt Order_0 prefab");
    }

    public static void Rebuild()
    {
        GameObject page = PrefabUtility.LoadPrefabContents(GameplayPagePath);
        if (page == null) throw new InvalidOperationException("GameplayPage.prefab missing");

        try
        {
            EnsureFolder(OrderFolder);
            GameplayPageView view = page.GetComponent<GameplayPageView>();
            if (view == null)
                throw new InvalidOperationException("GameplayPage.prefab has no GameplayPageView");
            UITheme theme = AssetDatabase.LoadAssetAtPath<UITheme>(ThemePath);
            TMP_FontAsset font = theme != null ? theme.ResolvedFont : TMP_Settings.defaultFontAsset;
            bool pageChanged = RepairOrderCardReferences(page, view);

            for (int i = 0; i < FishPondGame.OrderSlots; i++)
            {
                OrderCardView card = view.orderCards[i];
                if (card == null) continue;
                string path = OrderPrefix + i + ".prefab";
                GameObject orderPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (orderPrefab != null)
                {
                    UpdateOrderPrefab(path, theme, font, i);
                    UnityEngine.Object source = PrefabUtility.GetCorrespondingObjectFromSource(card.gameObject);
                    if (source != null && AssetDatabase.GetAssetPath(source) == path) continue;

                    RectTransform previous = (RectTransform)card.transform;
                    GameObject replacement = (GameObject)PrefabUtility.InstantiatePrefab(orderPrefab, previous.parent);
                    RectTransform replacementRect = (RectTransform)replacement.transform;
                    replacementRect.SetSiblingIndex(previous.GetSiblingIndex());
                    replacementRect.anchorMin = previous.anchorMin;
                    replacementRect.anchorMax = previous.anchorMax;
                    replacementRect.pivot = previous.pivot;
                    replacementRect.sizeDelta = previous.sizeDelta;
                    replacementRect.anchoredPosition3D = previous.anchoredPosition3D;
                    replacementRect.localRotation = previous.localRotation;
                    replacementRect.localScale = previous.localScale;
                    replacement.SetActive(card.gameObject.activeSelf);
                    view.orderCards[i] = replacement.GetComponent<OrderCardView>();
                    UnityEngine.Object.DestroyImmediate(card.gameObject);
                    pageChanged = true;
                    continue;
                }

                EnsureOrderVisuals(card, theme, font);
                EnsureTricycle(card, i);
                PrefabUtility.SaveAsPrefabAssetAndConnect(card.gameObject, path,
                    InteractionMode.AutomatedAction);
                pageChanged = true;
            }

            if (pageChanged)
            {
                EditorUtility.SetDirty(page);
                PrefabUtility.SaveAsPrefabAsset(page, GameplayPagePath);
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[OrderPrefabBuilder] rebuilt editable order prefabs");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(page);
        }
    }

    private static void UpdateOrderPrefab(string path, UITheme theme, TMP_FontAsset font, int slot)
    {
        GameObject contents = PrefabUtility.LoadPrefabContents(path);
        try
        {
            OrderCardView card = contents.GetComponent<OrderCardView>();
            if (card == null) throw new InvalidOperationException(path + " has no OrderCardView");
            EnsureOrderVisuals(card, theme, font);
            EnsureTricycle(card, slot);
            EditorUtility.SetDirty(contents);
            PrefabUtility.SaveAsPrefabAsset(contents, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    /// <summary>订单徽章底牌：优先用新的暖色标签牌，缺图时退回旧的那张。</summary>
    private static Sprite OrderBadgeSprite =>
        PondPlayArt.OrderBadge != null ? PondPlayArt.OrderBadge : PondPlayArt.OrderCountBadge;

    private static void EnsureOrderVisuals(OrderCardView card, UITheme theme, TMP_FontAsset font)
    {
        RectTransform root = card.transform as RectTransform;
        if (root == null) throw new InvalidOperationException(card.name + " has no RectTransform");
        if (card.avatar != null) card.avatar.gameObject.SetActive(false);
        if (card.progressText != null) card.progressText.gameObject.SetActive(false);

        bool createdCountBadge = card.countBadge == null;
        if (createdCountBadge)
        {
            card.countBadge = UIWidgets.Image("CountBadge", root, OrderCardView.BadgeTint, OrderBadgeSprite);
        }

        RectTransform badge = card.countBadge.rectTransform;
        if (badge.parent != root) badge.SetParent(root, true);
        if (createdCountBadge)
        {
            badge.anchorMin = badge.anchorMax = new Vector2(0.5f, 0.5f);
            badge.pivot = new Vector2(0.5f, 0.5f);
            badge.sizeDelta = new Vector2(135f, 135f);
            badge.localScale = new Vector3(0.98f, 0.98f, 1f);
            badge.anchoredPosition = new Vector2(47f, 70f);
        }
        badge.SetAsLastSibling();
        card.countBadge.sprite = OrderBadgeSprite;
        card.countBadge.type = Image.Type.Simple;
        card.countBadge.preserveAspect = false;
        card.countBadge.color = OrderCardView.BadgeTint;
        card.countBadge.raycastTarget = false;

        RectTransform viewport = badge.Find("FishViewport") as RectTransform;
        if (viewport == null)
            viewport = UIWidgets.Fixed("FishViewport", badge, new Vector2(0.5f, 0.5f),
                new Vector2(108f, 70f), new Vector2(0f, 20f));
        viewport.anchorMin = viewport.anchorMax = new Vector2(0.5f, 0.5f);
        viewport.pivot = new Vector2(0.5f, 0.5f);
        viewport.sizeDelta = new Vector2(108f, 70f);
        viewport.anchoredPosition = new Vector2(0f, 20f);
        OrderCardView.EnsureFishIconBackground(viewport);
        RectMask2D mask = viewport.GetComponent<RectMask2D>();
        if (mask == null) mask = viewport.gameObject.AddComponent<RectMask2D>();
        mask.softness = new Vector2Int(8, 8);

        if (card.icon == null)
            card.icon = UIWidgets.Image("Icon", viewport, Color.white, null);
        RectTransform icon = card.icon.rectTransform;
        icon.SetParent(viewport, false);
        icon.anchorMin = icon.anchorMax = new Vector2(0.5f, 0.5f);
        icon.pivot = new Vector2(0.5f, 0.5f);
        icon.sizeDelta = new Vector2(126f, 86f);
        icon.anchoredPosition = Vector2.zero;
        card.icon.preserveAspect = true;
        card.icon.raycastTarget = false;

        if (card.needText == null)
        {
            card.needText = UIWidgets.Text("Need", badge, "0/3", 30f,
                theme != null ? theme.textPrimary : Color.black, TextAlignmentOptions.Center, font);
        }
        RectTransform need = card.needText.rectTransform;
        need.SetParent(badge, false);
        need.anchorMin = need.anchorMax = new Vector2(0.5f, 0.5f);
        need.pivot = new Vector2(0.5f, 0.5f);
        need.sizeDelta = new Vector2(124f, 34f);
        need.anchoredPosition = new Vector2(0f, -27f);
        card.needText.fontSize = 30f;
        card.needText.fontSizeMin = 24f;
        card.needText.fontSizeMax = 30f;
        card.needText.fontStyle = FontStyles.Bold;
        card.needText.raycastTarget = false;
        if (theme != null) card.needText.color = theme.textPrimary;
        if (font != null) card.needText.font = font;
        card.needText.gameObject.SetActive(true);
        card.countBadge.gameObject.SetActive(card.lockedMask == null || !card.lockedMask.activeSelf);

        EditorUtility.SetDirty(card);
    }

    private static void EnsureTricycle(OrderCardView card, int slot)
    {
        const float cardWidth = 184.8f;
        const float cardHeight = 163.8f;

        Transform existing = card.transform.Find("Tricycle");
        Image image = card.tricycleImage;

        if (image == null && existing != null)
        {
            // 旧节点是 SkeletonGraphic：清掉 Runtime 子渲染器与骨骼组件，原地换成 Image，
            // 这样卡片原来的层级和位置都不用动。
            for (int i = existing.childCount - 1; i >= 0; i--)
                UnityEngine.Object.DestroyImmediate(existing.GetChild(i).gameObject);
            Component legacy = existing.GetComponent("SkeletonGraphic") as Component;
            if (legacy != null) UnityEngine.Object.DestroyImmediate(legacy);
            Component legacyAnimation = existing.GetComponent("SkeletonAnimation") as Component;
            if (legacyAnimation != null) UnityEngine.Object.DestroyImmediate(legacyAnimation);
            image = existing.gameObject.GetComponent<Image>();
            if (image == null) image = existing.gameObject.AddComponent<Image>();
        }

        if (image == null)
        {
            GameObject go = new GameObject("Tricycle", typeof(RectTransform), typeof(CanvasRenderer));
            go.transform.SetParent(card.transform, false);
            image = go.AddComponent<Image>();
        }
        else if (image.transform.parent != card.transform)
        {
            image.transform.SetParent(card.transform, false);
        }

        image.name = "Tricycle";
        image.transform.localPosition = new Vector3(0f, -17f, 0f);
        image.transform.localRotation = Quaternion.identity;
        image.transform.localScale = Vector3.one;
        RectTransform rect = image.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(cardWidth, cardHeight);
        image.preserveAspect = true;
        image.raycastTarget = false;
        image.sprite = OrderCartArt.Get(slot % OrderCartArt.Count);
        image.gameObject.SetActive(card.lockedMask == null || !card.lockedMask.activeSelf);
        card.tricycleImage = image;
        EditorUtility.SetDirty(card);
        EditorUtility.SetDirty(image);
    }

    private static void RepairGameplayPageOrderReferences()
    {
        GameObject page = PrefabUtility.LoadPrefabContents(GameplayPagePath);
        if (page == null) return;

        try
        {
            GameplayPageView view = page.GetComponent<GameplayPageView>();
            if (RepairOrderCardReferences(page, view))
                PrefabUtility.SaveAsPrefabAsset(page, GameplayPagePath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(page);
        }
    }

    private static bool RepairOrderCardReferences(GameObject page, GameplayPageView view)
    {
        if (page == null || view == null) return false;

        const int orderCount = FishPondGame.OrderSlots;
        bool changed = false;
        if (view.orderCards == null || view.orderCards.Length != orderCount)
        {
            OrderCardView[] resized = new OrderCardView[orderCount];
            if (view.orderCards != null)
                Array.Copy(view.orderCards, resized, Mathf.Min(view.orderCards.Length, orderCount));
            view.orderCards = resized;
            changed = true;
        }

        OrderCardView[] cards = page.GetComponentsInChildren<OrderCardView>(true);
        for (int slot = 0; slot < orderCount; slot++)
        {
            if (view.orderCards[slot] != null) continue;

            string expectedName = "Order_" + slot;
            for (int i = 0; i < cards.Length; i++)
            {
                if (cards[i].name != expectedName) continue;
                view.orderCards[slot] = cards[i];
                changed = true;
                break;
            }
        }

        if (changed) EditorUtility.SetDirty(view);
        return changed;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int slash = path.LastIndexOf('/');
        string parent = slash > 0 ? path.Substring(0, slash) : "Assets";
        string name = path.Substring(slash + 1);
        if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, name);
    }
}
