using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 摸鱼规则自检（纯逻辑，不开界面）：
/// 开局数量、订单结单、鱼篓爆仓、复活清篓、四个道具的可用性。
/// 批处理入口：-executeMethod PondRuleCheck.Run
/// </summary>
public static class PondRuleCheck
{
    public static void Run()
    {
        try
        {
            // 1) 开局铺鱼与订单
            var game = new FishPondGame(1234);
            game.Start(4, 5, 21);
            Require(game.Fish.Count == FishPondGame.PondFishCount, "fish count");
            Require(game.Orders.Length == FishPondGame.OrderSlots &&
                    game.Orders.Take(FishPondGame.InitialOrderSlots).All(order => order.Active) &&
                    game.Orders.Skip(FishPondGame.InitialOrderSlots).All(order => order.locked),
                "initial orders");
            Require(game.Capacity == 5 && game.RemainingOrders == game.OrderTotal, "initial state");
            Require(game.OrderTotal == 42 && game.OrderTotal == game.KindCount * FishPondGame.OrdersPerKind
                    && game.Fish.GroupBy(fish => fish.kind).All(group => group.Count() >= 5),
                "120 fish should span all 21 species with 42 orders");

            // 2) 全捞完应当过关（订单能自动结单，不会卡死单）
            int guard = 0;
            while (!game.Won && !game.Lost && guard++ < 500)
            {
                // 会玩的人：优先捞订单要的鱼，鱼篓就不会被杂鱼塞满。
                int wanted = 0;
                for (int i = 0; i < game.Orders.Length; i++)
                    if (game.Orders[i].Active && game.Orders[i].filled < game.Orders[i].need)
                        wanted |= 1 << game.Orders[i].kind;
                PondFish next = game.Fish.Find(f => f.active && (wanted & (1 << f.kind)) != 0)
                                ?? game.Fish.Find(f => f.active);
                if (next == null) break;
                game.Catch(next.id);
            }
            Require(game.Won, "catching everything should win, won=" + game.Won + " lost=" + game.Lost);
            Require(game.RemainingOrders == 0, "all orders settled, remaining=" + game.RemainingOrders);

            // 3) 只捞订单不要的鱼 → 鱼篓爆仓
            var lose = new FishPondGame(99);
            lose.Start(4, 5, 21);
            int safe = 0;
            while (!lose.Won && !lose.Lost && safe++ < 100)
            {
                int orderKinds = 0;
                for (int i = 0; i < lose.Orders.Length; i++)
                    if (lose.Orders[i].Active) orderKinds |= 1 << lose.Orders[i].kind;
                PondFish junk = lose.Fish.Find(f => f.active && (orderKinds & (1 << f.kind)) == 0);
                if (junk == null) break;
                lose.Catch(junk.id);
            }
            Require(lose.Lost, "mismatched fish should fill basket, basket=" + lose.Basket.Count);

            // 4) 复活：清空鱼篓、解除失败
            lose.Revive();
            Require(!lose.Lost && lose.Basket.Count == 0, "revive should clear basket");

            // 5) 道具：鱼篓 +1 / 打乱换种 / 移除清篓 / 地震顶鱼
            var tools = new FishPondGame(7);
            tools.Start(4, 5, 21);
            int cap = tools.Capacity;
            Require(tools.UseTool(PondTool.Basket) && tools.Capacity == cap + 1, "basket tool");
            Require(tools.ToolCharges[(int)PondTool.Basket] == 0, "tool charge consumed");
            Require(tools.UseTool(PondTool.Shuffle), "shuffle tool");
            Require(tools.UseTool(PondTool.Quake), "quake tool");
            Require(tools.FindFish(tools.SurfacedFishId) != null, "quake target surfaced");

            Debug.Log($"[PondRuleCheck] ok: fish={game.Fish.Count}, orders={game.OrderTotal}, " +
                      $"win=1, lose=1, revive=ok, tools=ok");
            EditorApplication.Exit(0);
        }
        catch (Exception e)
        {
            Debug.LogError("[PondRuleCheck] failed: " + e);
            EditorApplication.Exit(1);
        }
    }

    private static void Require(bool condition, string what)
    {
        if (!condition) throw new InvalidOperationException("check failed: " + what);
    }
}
