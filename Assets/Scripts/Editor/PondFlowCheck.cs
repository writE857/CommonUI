using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 玩法页接线自检：按真实装配流程（CommonCanvas → Initialize → ShowPage(Gameplay)）启动，
/// 验证「进玩法页就开局」、摸鱼结束能自动切到结算页、胜利面板金额来自 GameConfig。
/// 批处理：-executeMethod PondFlowCheck.Run
/// </summary>
public static class PondFlowCheck
{
    private const string CanvasPrefab = "Assets/Prefabs/UI/CommonCanvas.prefab";
    private const string ThemePath = "Assets/Settings/UI/UITheme.asset";
    private const string ConfigPath = "Assets/Settings/UI/GameConfig.asset";
    private const string TaskPath = "Assets/Settings/UI/TaskConfig.asset";

    public static void Run()
    {
        GameObject canvasGo = null;
        GameObject platformGo = null;
        GameObject cameraGo = null;
        RenderTexture viewport = null;
        try
        {
            UITheme theme = AssetDatabase.LoadAssetAtPath<UITheme>(ThemePath);
            GameConfig config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);
            TaskConfig tasks = AssetDatabase.LoadAssetAtPath<TaskConfig>(TaskPath);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CanvasPrefab);
            Require(theme != null && config != null && tasks != null && prefab != null, "assets missing");

            canvasGo = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            CommonUIRoot root = canvasGo.GetComponent<CommonUIRoot>();
            Require(root != null, "CommonUIRoot missing");

            cameraGo = new GameObject("Pond Viewport Check", typeof(Camera));
            cameraGo.tag = "MainCamera";
            Camera camera = cameraGo.GetComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = config.referenceResolution.y / (2f * UILayoutFactory.SpritePixelsPerUnit);
            camera.transform.position = new Vector3(0f, 0f, -10f);
            viewport = new RenderTexture(1080, 1920, 24);
            camera.targetTexture = viewport;
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1f;
            Canvas.ForceUpdateCanvases();

            platformGo = new GameObject("Platform");
            MockPlatformServices platform = platformGo.AddComponent<MockPlatformServices>();

            GameContext.Ensure(config, tasks);
            var state = GameContext.State;
            var taskSystem = GameContext.Tasks;
            var session = new GameSession(config, state, taskSystem);
            root.Initialize(config, theme, state, taskSystem, session, platform, platform, platform, PageId.Gameplay);

            GameplayPageView view = canvasGo.GetComponentInChildren<GameplayPageView>(true);
            Require(view != null, "GameplayPageView missing");
            Require(root.CurrentPage == PageId.Gameplay, "boot page should be Gameplay, got " + root.CurrentPage);
            Require(view.Game != null && view.Running, "pond should auto-start when Gameplay page shows");
            Require(view.Game.Fish.Count == FishPondGame.PondFishCount, "fish should be laid out");

            // 物件层：每条鱼必须有 Collider2D + PondFishButton，否则点鱼完全没反应（uGUI Button 已移除）。
            PondSpriteLayer layer = UnityEngine.Object.FindObjectOfType<PondSpriteLayer>();
            Require(layer != null, "PondSpriteLayer missing");
            Require(layer.FishCount == FishPondGame.VisibleFishPoolSize, "sprite pool capacity mismatch");
            // 编辑器批处理读取的是桌面 Game 窗口尺寸。测试以相机目标纹理的竖屏尺寸为准。
            canvas.worldCamera = camera;
            canvasGo.GetComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            canvas.scaleFactor = 1f;
            Canvas.ForceUpdateCanvases();
            layer.Layout();

            // 物件层必须和 uGUI 的鱼塘矩形严丝合缝。
            // 这条挡的是「Sprite 层自己按 1080×1920 算世界坐标，换机型整层放大下沉」那类回归。
            RectTransform pondRt = view.pondRect;
            Require(pondRt != null && layer.PondRenderer != null, "pond anchor / renderer missing");
            Vector3 pondCenter = pondRt.TransformPoint(pondRt.rect.center);
            Require((layer.PondRenderer.bounds.center - pondCenter).magnitude < 1.5f,
                "pond sprite off anchor: " + layer.PondRenderer.bounds.center + " vs " + pondCenter);
            Vector3 pondScale = pondRt.lossyScale;
            var expectSize = new Vector2(pondRt.rect.width * pondScale.x, pondRt.rect.height * pondScale.y);
            Require(Mathf.Abs(layer.PondRenderer.bounds.size.x - expectSize.x) < 2f
                    && Mathf.Abs(layer.PondRenderer.bounds.size.y - expectSize.y) < 2f,
                "pond sprite size " + layer.PondRenderer.bounds.size + " != anchor " + expectSize);

            VerifyPondMotion(view, layer);

            // 顶栏必须露出来：页面挂在「顶栏以下」的 Pages 容器里，而非铺满整屏盖住体力条。
            RectTransform pageRt = (RectTransform)view.transform;
            Require(pageRt.parent != null && pageRt.parent.name == "Pages", "pages should live under a Pages container");
            Require(Mathf.Approximately(((RectTransform)pageRt.parent).offsetMax.y, -UILayoutFactory.HudHeight),
                "Pages container should be offset by HUD height");
            HudView hud = canvasGo.GetComponentInChildren<HudView>(true);
            Require(hud != null && hud.backButton.gameObject.activeSelf, "back button should show on gameplay");
            Require(hud != null && hud.settingsButton.gameObject.activeSelf, "settings should show on gameplay");
            Require(((RectTransform)hud.settingsButton.transform).anchorMin.x > 0.5f,
                "settings should move to the right edge on gameplay");

            // 只捞订单不要的鱼 → 鱼篓爆仓 → 应自动切到失败结算页（10 秒复活窗口）。
            view.DebugFillBasket(FishPondGame.MaxCapacity);
            Require(view.Game.Lost, "basket should be full");
            Require(root.CurrentPage == PageId.Result, "lose should route to Result page, got " + root.CurrentPage);

            ResultPageView result = canvasGo.GetComponentInChildren<ResultPageView>(true);
            Require(result != null && result.failPanel != null && result.failPanel.activeSelf, "fail panel should be visible");

            // 胜利面板金额来自 GameConfig（默认 100 金币 / 1 兑换票）。
            session.SimulateWin();
            Require(root.CurrentPage == PageId.Result, "win should stay on Result page");
            Require(result.winPanel.activeSelf, "win panel should be visible");
            Require(result.winCoinText.text == CurrencyRichText.Coin("×" + config.winCoinReward),
                "win coin text mismatch: " + result.winCoinText.text);

            // 每日挑战：鱼篓少一格、同一天固定鱼群、通关奖励走 daily* 数值。
            GameContext.Mode = GameMode.Daily;
            view.BeginRound();
            Require(view.Daily, "view should switch to daily mode");
            Require(view.Game.Capacity == config.dailyBasketCapacity,
                "daily capacity mismatch: " + view.Game.Capacity);
            Require(view.levelText.text == $"第{view.Game.Level}关",
                "level intro text mismatch: " + view.levelText.text);
            Require(session.IsDaily, "session should follow daily mode");
            Require(session.WinCoinAmount(false) == config.dailyCoinReward, "daily coin reward mismatch");
            Require(session.WinTicketAmount == config.dailyTicketReward, "daily ticket reward mismatch");
            int dailyCoins = session.WinCoinAmount(false);
            GameContext.Mode = GameMode.Classic;

            Debug.Log($"[PondFlowCheck] ok: boot=Gameplay, fish={view.Game.Fish.Count}, " +
                      $"lose->Result, winReward={result.winCoinText.text}, stamina={state.Stamina}, " +
                      $"dailyCapacity={view.Game.Capacity}, dailyCoins={dailyCoins}");
            EditorApplication.Exit(0);
        }
        catch (Exception e)
        {
            Debug.LogError("[PondFlowCheck] failed: " + e);
            EditorApplication.Exit(1);
        }
        finally
        {
            if (canvasGo != null) UnityEngine.Object.DestroyImmediate(canvasGo);
            if (platformGo != null) UnityEngine.Object.DestroyImmediate(platformGo);
            if (cameraGo != null) UnityEngine.Object.DestroyImmediate(cameraGo);
            if (viewport != null) UnityEngine.Object.DestroyImmediate(viewport);
        }
    }

    private static void VerifyPondMotion(GameplayPageView view, PondSpriteLayer layer)
    {
        FishPondGame game = view.Game;
        var fishState = game.Fish.Select(fish => (fish.id, fish.kind, fish.active)).ToArray();
        var orderState = game.Orders.Select(order => (order.kind, order.need, order.filled, order.locked)).ToArray();
        int[] basket = game.Basket.ToArray();
        int[] charges = game.ToolCharges.ToArray();
        var roundState = (game.Caught, game.Capacity, game.CompletedOrders, game.Won, game.Lost, game.SurfacedFishId);
        var fish = new Transform[layer.FishCount];
        var colliders = new Collider2D[layer.FishCount];

        Physics2D.SyncTransforms();
        for (int id = 0; id < fish.Length; id++)
        {
            fish[id] = layer.FishTransform(id);
            int logicalId = layer.VisibleFishIdAt(id);
            Require(logicalId >= 0 && fish[id] != null && fish[id].gameObject.activeInHierarchy,
                $"pooled fish {id} is missing or hidden");
            colliders[id] = fish[id].GetComponent<Collider2D>();
            PondFishButton button = fish[id].GetComponent<PondFishButton>();
            Require(colliders[id] != null && colliders[id].OverlapPoint(fish[id].position) &&
                    button != null && button.Index == logicalId,
                $"pooled fish {id} needs its own collider and correct logical fish id");
        }

        Bounds pondBounds = layer.PondRenderer.bounds;
        float motionThreshold = pondBounds.size.x * 0.002f;
        float positionTolerance = pondBounds.size.x * 0.0005f;
        Vector2[] startingPositions = FishPositions(fish);
        Require(view.ShakePond(Vector2.right), "a running pond should accept a shake");
        AdvancePond(layer, fish, pondBounds, 8);

        Vector2[] movingPositions = FishPositions(fish);
        Require(CountMoved(startingPositions, movingPositions, motionThreshold) >= 2, "shake did not move multiple fish");
        Physics2D.SyncTransforms();
        for (int id = 0; id < fish.Length; id++)
        {
            Collider2D[] hits = Physics2D.OverlapPointAll(movingPositions[id]);
            Require(hits.Contains(colliders[id]), $"fish {id} collider did not follow its movement");
        }

        Require(view.ShakePond(Vector2.up), "pond should accept a second shake while fish are moving");
        AdvancePond(layer, fish, pondBounds, 6);
        Require(view.ShakePond(new Vector2(-1f, -1f).normalized), "pond should accept a diagonal shake");
        for (int i = 0; i < 28; i++)
        {
            Vector2 direction = new Vector2(Mathf.Cos(i * 2.4f), Mathf.Sin(i * 2.4f));
            Require(view.ShakePond(direction), "pond did not accept a repeated shake");
            AdvancePond(layer, fish, pondBounds, 7);
        }
        AdvancePond(layer, fish, pondBounds, 180);

        Vector2[] settledPositions = FishPositions(fish);
        Require(CountMoved(startingPositions, settledPositions, motionThreshold) >= 2,
            "fish reverted to their original slots after shaking");
        AdvancePond(layer, fish, pondBounds, 15);
        Require(CountMoved(settledPositions, FishPositions(fish), positionTolerance) == 0, "fish did not settle after three seconds");
        Require(Vector2.Distance(pondBounds.center, layer.PondRenderer.bounds.center) <= positionTolerance,
            "the pond background moved with the fish");
        Require(fishState.SequenceEqual(game.Fish.Select(entry => (entry.id, entry.kind, entry.active))) &&
                orderState.SequenceEqual(game.Orders.Select(order => (order.kind, order.need, order.filled, order.locked))) &&
                basket.SequenceEqual(game.Basket) && charges.SequenceEqual(game.ToolCharges) &&
                roundState == (game.Caught, game.Capacity, game.CompletedOrders, game.Won, game.Lost, game.SurfacedFishId),
            "shaking changed fish, orders, basket, tool charges or round state");

        VerifyOverlapHit(fish, pondBounds);

        int caughtSlot = fish.Length / 2;
        int caughtId = layer.VisibleFishIdAt(caughtSlot);
        Require(game.Catch(caughtId), "could not catch an active fish after shaking");
        AdvancePond(layer, fish, pondBounds, 180);
        Require(!game.FindFish(caughtId).active && game.ActiveFish == FishPondGame.PondFishCount - 1 &&
                layer.VisibleFishIdAt(caughtSlot) != caughtId,
            "the caught fish was not removed and its pooled renderer was not recycled");
        bool poolSlotMoved = false;
        for (int slot = 0; slot < fish.Length; slot++)
            if (fish[slot].gameObject.activeInHierarchy &&
                Vector2.Distance(fish[slot].position, settledPositions[slot]) > motionThreshold)
            {
                poolSlotMoved = true;
                break;
            }
        Require(poolSlotMoved, "other fish did not move to close the gap after a catch");

        Require(view.ShakePond(Vector2.left), "pond stopped accepting shakes after a catch");
        AdvancePond(layer, fish, pondBounds, 6);
        view.BeginRound();
        Require(view.Game.Caught == 0 && view.Game.ActiveFish == FishPondGame.PondFishCount,
            "new round did not restore the full pond");
        Vector2[] nextRoundPositions = FishPositions(fish);
        AdvancePond(layer, fish, pondBounds, 15);
        Require(CountMoved(nextRoundPositions, FishPositions(fish), positionTolerance) == 0,
            "motion from a previous round continued into a new round");

        view.toolButtons[(int)PondTool.Quake].onClick.Invoke();
        AdvancePond(layer, fish, pondBounds, 8);
        int surfaced = view.Game.SurfacedFishId;
        int surfacedSlot = -1;
        for (int i = 0; i < fish.Length; i++)
            if (layer.VisibleFishIdAt(i) == surfaced) surfacedSlot = i;
        Require(surfaced >= 0 && surfacedSlot >= 0 && view.Game.ToolCharges[(int)PondTool.Quake] == 0 &&
                fish[surfacedSlot].GetComponent<SpriteRenderer>().sortingOrder ==
                    fish.Max(entry => entry.GetComponent<SpriteRenderer>().sortingOrder) &&
                CountMoved(nextRoundPositions, FishPositions(fish), motionThreshold) >= 2,
            "the quake button needs to surface its target and start the same motion");
        Debug.Log("[PondFlowCheck] shake moved and resettled fish, preserved gameplay state and kept the top fish clickable");
    }

    private static Vector2[] FishPositions(Transform[] fish) => fish.Select(entry => (Vector2)entry.position).ToArray();

    private static int CountMoved(Vector2[] before, Vector2[] after, float tolerance)
    {
        int moved = 0;
        for (int i = 0; i < before.Length; i++)
            if (Vector2.Distance(before[i], after[i]) > tolerance) moved++;
        return moved;
    }

    private static void AdvancePond(PondSpriteLayer layer, Transform[] fish, Bounds pondBounds, int steps)
    {
        float margin = pondBounds.size.x * 0.006f;
        for (int step = 0; step < steps; step++)
        {
            layer.AdvanceMotion(1f / 60f);
            foreach (Transform entry in fish)
            {
                if (!entry.gameObject.activeInHierarchy) continue;
                Bounds sprite = entry.GetComponent<SpriteRenderer>().bounds;
                if (sprite.min.x < pondBounds.min.x - margin || sprite.max.x > pondBounds.max.x + margin ||
                    sprite.min.y < pondBounds.min.y - margin || sprite.max.y > pondBounds.max.y + margin)
                    throw new InvalidOperationException($"{entry.name} left the pond at motion step {step + 1}: fish={sprite}, pond={pondBounds}");
            }
        }
    }

    private static void VerifyOverlapHit(Transform[] fish, Bounds pondBounds)
    {
        SpriteRenderer[] ranked = fish.Select(entry => entry.GetComponent<SpriteRenderer>())
            .OrderByDescending(renderer => renderer.sortingOrder).ToArray();
        Transform top = ranked[0].transform;
        Transform behind = ranked[1].transform;
        Vector3 topPosition = top.position;
        Vector3 behindPosition = behind.position;
        var cameraObject = new GameObject("Pond Overlap Check", typeof(Camera), typeof(Physics2DRaycaster));
        try
        {
            Camera camera = cameraObject.GetComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = Mathf.Max(pondBounds.extents.y, 0.1f);
            camera.transform.position = new Vector3(pondBounds.center.x, pondBounds.center.y, topPosition.z - 10f);
            // Deliberately give the lower-ranked fish the smaller ray distance.
            top.position = new Vector3(pondBounds.center.x, pondBounds.center.y, topPosition.z);
            behind.position = top.position - Vector3.forward * 0.01f;
            Physics2D.SyncTransforms();

            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null) eventSystem = cameraObject.AddComponent<EventSystem>();
            Physics2DRaycaster raycaster = cameraObject.GetComponent<Physics2DRaycaster>();
            var pointer = new PointerEventData(eventSystem) { position = camera.WorldToScreenPoint(top.position) };
            var hits = new List<RaycastResult>();
            // 批处理的编辑模式不会为物理射线组件注册运行时 OnEnable。
            typeof(BaseRaycaster).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(raycaster, null);
            eventSystem.RaycastAll(pointer, hits);
            RaycastResult[] pondHits = hits.Where(hit => hit.module == raycaster && hit.gameObject.GetComponent<PondFishButton>() != null)
                .ToArray();
            Require(pondHits.Any(hit => hit.gameObject == behind.gameObject) && pondHits[0].gameObject == top.gameObject,
                "an overlap click did not select the highest-ranked fish: " +
                string.Join(", ", pondHits.Select(hit => hit.gameObject.name)));
        }
        finally
        {
            top.position = topPosition;
            behind.position = behindPosition;
            Physics2D.SyncTransforms();
            typeof(BaseRaycaster).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(cameraObject.GetComponent<Physics2DRaycaster>(), null);
            UnityEngine.Object.DestroyImmediate(cameraObject);
        }
    }

    private static void Require(bool condition, string what)
    {
        if (!condition) throw new InvalidOperationException("check failed: " + what);
    }
}
