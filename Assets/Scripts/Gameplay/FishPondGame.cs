using System;
using System.Collections.Generic;

/// <summary>鱼塘道具，顺序与工具栏按钮一致。</summary>
public enum PondTool
{
    Remove = 0,   // 移除：清空鱼篓
    Basket = 1,   // 鱼篓：鱼篓容量 +1（上限 8）
    Shuffle = 2,  // 打乱：重排池里现存鱼的种类
    Quake = 3     // 地震：把订单需要的鱼顶到最上层
}

public enum PondTransferKind
{
    PondToOrder,
    PondToBasket,
    BasketToOrder,
    ReplaceOrder
}

/// <summary>一步鱼或订单的界面变化，按玩法实际处理顺序记录。</summary>
public readonly struct PondTransfer
{
    public readonly PondTransferKind type;
    public readonly int kind;
    public readonly int sourceIndex;
    public readonly int targetIndex;
    public readonly int filled;
    public readonly int need;

    public PondTransfer(PondTransferKind type, int kind, int sourceIndex, int targetIndex, int filled = 0, int need = 0)
    {
        this.type = type;
        this.kind = kind;
        this.sourceIndex = sourceIndex;
        this.targetIndex = targetIndex;
        this.filled = filled;
        this.need = need;
    }
}

/// <summary>一条待完成的收购订单。</summary>
public sealed class PondOrder
{
    public int kind = -1;
    public int need;
    public int filled;
    public bool locked;

    public bool Active => !locked && kind >= 0;
    public bool Done => Active && filled >= need;
}

/// <summary>池塘里的一条鱼。</summary>
public sealed class PondFish
{
    public int id;
    public int kind;
    public bool active = true;
}

/// <summary>
/// 「这塘我包了」核心摸鱼玩法：池塘里叠着一群鱼，点一条捞进鱼篓；
/// 鱼篓里的鱼优先满足收购订单，装不下（超过容量）就翻塘。
/// 订单需要的鱼没了会自动结单并补新订单；订单全部结完（或池塘摸空）即过关。
/// 逻辑与网页版同构：接鱼 → 结单 → 补单 → 判胜负。
/// </summary>
public sealed class FishPondGame
{
    /// <summary>
    /// 每局出现的鱼种数量。开局由 <see cref="Start"/> 传入本局素材池的大小（海产 21 / 淡水 19），
    /// 池子里每种鱼都会出场，不再固定只抽 8 种。
    /// </summary>
    public int KindCount { get; private set; } = 8;

    /// <summary>鱼篓最大容量。</summary>
    public const int MaxCapacity = 8;

    /// <summary>同时渲染和模拟的鱼对象数量，其余逻辑鱼暂存在池中。</summary>
    public const int VisibleFishPoolSize = 36;

    /// <summary>订单槽位。前两个槽位开局启用，后两个可在局内单独解锁。</summary>
    public const int OrderSlots = 4;
    public const int InitialOrderSlots = 2;

    /// <summary>一张订单最多收的鱼数。</summary>
    public const int MaxOrderFish = 3;

    /// <summary>
    /// 池塘鱼总数。120 条按本局鱼种数均分：8 种时每种 15 条，
    /// 海产 21 种时每种 5~6 条，淡水 19 种时每种 6~7 条。
    /// </summary>
    public const int PondFishCount = 120;

    /// <summary>
    /// 每个鱼种开几张订单。总需求要贴着 PondFishCount 走，否则「做完所有订单」和「捞空池子」
    /// 这两条通关线会脱节：海产 21 种 × 2 张 × 最多 3 条 = 126，正好盖住 120 条池鱼；
    /// 淡水 19 种 × 2 张 = 114 条。以前固定 8 种时是 5 张。
    /// </summary>
    public const int OrdersPerKind = 2;

    /// <summary>本局订单总数 = 鱼种数 × 每种订单数。</summary>
    public int OrderTotal => KindCount * OrdersPerKind;

    public int Level { get; private set; } = 4;
    public int TotalOrders { get; private set; }
    public int CompletedOrders { get; private set; }
    public int Capacity { get; private set; } = 5;
    public int Caught { get; private set; }
    public bool Won { get; private set; }
    public bool Lost { get; private set; }
    public int SurfacedFishId { get; private set; } = -1;

    public readonly List<PondFish> Fish = new List<PondFish>(PondFishCount);
    public readonly PondOrder[] Orders = new PondOrder[OrderSlots];
    public readonly List<int> Basket = new List<int>(MaxCapacity);
    public readonly int[] ToolCharges = { 1, 1, 1, 1 };

    private readonly Queue<int> _orderQueue = new Queue<int>();

    /// <summary>任意状态变化后触发，界面据此重绘。</summary>
    public event Action Changed;

    public FishPondGame(int seed) { }

    public int RemainingOrders => Math.Max(0, TotalOrders - CompletedOrders);
    public int ActiveFish => Fish.FindAll(f => f.active).Count;
    public int BasketCapacityLeft => Math.Max(0, Capacity - Basket.Count);

    /// <summary>开一局：铺鱼、发初始订单、准备后续订单队列。</summary>
    /// <param name="level">关卡（1~9），决定鱼种数量。</param>
    /// <param name="capacity">鱼篓初始容量：经典 5 格，每日挑战 4 格。</param>
    /// <param name="kindCount">本局鱼种数，传本场景素材池的大小（海产 21 / 淡水 19）。</param>
    public void Start(int level, int capacity = 5, int kindCount = 8)
    {
        Level = MathfClamp(level, 1, 9);
        KindCount = MathfClamp(kindCount, 1, 40);
        TotalOrders = OrderTotal;
        CompletedOrders = 0;
        Caught = 0;
        Capacity = MathfClamp(capacity, 1, MaxCapacity);
        Won = false;
        Lost = false;
        SurfacedFishId = -1;
        for (int i = 0; i < ToolCharges.Length; i++) ToolCharges[i] = 1;

        Fish.Clear();
        Basket.Clear();
        _orderQueue.Clear();

        int kinds = KindCount;
        for (int id = 0; id < PondFishCount; id++)
        {
            int kind = id % kinds;
            Fish.Add(new PondFish { id = id, kind = kind });
        }

        for (int i = 0; i < TotalOrders; i++) _orderQueue.Enqueue(i % kinds);

        for (int i = 0; i < OrderSlots; i++)
            Orders[i] = i < InitialOrderSlots ? NewOrder(PopQueue()) : new PondOrder { locked = true };

        Changed?.Invoke();
    }

    /// <summary>该槽位仍锁定，且本局还有未分配的订单时可解锁。</summary>
    public bool CanUnlockOrderSlot(int slot)
    {
        return !Won && !Lost && slot >= 0 && slot < Orders.Length &&
            _orderQueue.Count > 0 && Orders[slot]?.locked == true;
    }

    /// <summary>解锁一个槽位、发放订单，并交付鱼篓中符合订单的鱼。</summary>
    public bool UnlockOrderSlot(int slot, List<PondTransfer> transfers = null)
    {
        if (!CanUnlockOrderSlot(slot)) return false;

        DealOrder(slot, transfers);
        Settle(transfers);
        Evaluate();
        Changed?.Invoke();
        return true;
    }

    /// <summary>捞第 id 条鱼。返回 false 表示这条鱼已经被捞走。</summary>
    public bool Catch(int id) => Catch(id, null);

    /// <summary>捞鱼，并将本次移动和补单按发生顺序追加到列表。</summary>
    public bool Catch(int id, List<PondTransfer> transfers)
    {
        if (Won || Lost) return false;
        PondFish fish = Fish.Find(f => f.id == id);
        if (fish == null || !fish.active) return false;

        fish.active = false;
        Caught++;
        SurfacedFishId = -1;

        // 有订单要就直接进订单，否则压进鱼篓。
        int slot = Array.FindIndex(Orders, o => o.Active && o.kind == fish.kind && o.filled < o.need);
        if (slot >= 0)
        {
            PondOrder order = Orders[slot];
            order.filled++;
            transfers?.Add(new PondTransfer(PondTransferKind.PondToOrder, fish.kind, id, slot, order.filled, order.need));
        }
        else
        {
            transfers?.Add(new PondTransfer(PondTransferKind.PondToBasket, fish.kind, id, Basket.Count));
            Basket.Add(fish.kind);
        }

        Settle(transfers);
        Evaluate();
        Changed?.Invoke();
        return true;
    }

    internal bool TryRestoreToolCharge(PondTool tool)
    {
        int index = (int)tool;
        if (Won || Lost || index < 0 || index >= ToolCharges.Length || ToolCharges[index] > 0) return false;
        if (tool == PondTool.Basket && Capacity >= MaxCapacity) return false;

        ToolCharges[index] = 1;
        Changed?.Invoke();
        return true;
    }

    /// <summary>使用道具；没有次数或条件不满足时返回 false。</summary>
    public bool UseTool(PondTool tool) => UseTool(tool, null);

    /// <summary>使用道具，并将随后发生的交付和补单追加到列表。</summary>
    public bool UseTool(PondTool tool, List<PondTransfer> transfers)
    {
        if (Won || Lost) return false;
        int index = (int)tool;
        if (index < 0 || index >= ToolCharges.Length || ToolCharges[index] <= 0) return false;

        switch (tool)
        {
            case PondTool.Remove:
                if (Basket.Count == 0) return false;
                Basket.Clear();
                break;
            case PondTool.Basket:
                if (Capacity >= MaxCapacity) return false;
                Capacity++;
                break;
            case PondTool.Shuffle:
            {
                List<PondFish> alive = Fish.FindAll(f => f.active);
                if (alive.Count < 2) return false;
                List<int> kinds = alive.ConvertAll(f => f.kind);
                kinds.Add(kinds[0]);
                kinds.RemoveAt(0);
                for (int i = 0; i < alive.Count; i++) alive[i].kind = kinds[i];
                break;
            }
            case PondTool.Quake:
            {
                PondFish target = FindOrderFish();
                if (target == null) return false;
                SurfacedFishId = target.id;
                // 顶到绘制顺序最后 = 压在其它鱼上面，玩家更容易点到。
                Fish.Remove(target);
                Fish.Add(target);
                break;
            }
        }

        ToolCharges[index]--;
        Settle(transfers);
        Evaluate();
        Changed?.Invoke();
        return true;
    }

    /// <summary>失败复活：清空鱼篓继续摸，容量不变。</summary>
    public void Revive()
    {
        if (!Lost) return;
        Lost = false;
        Basket.Clear();
        Changed?.Invoke();
    }

    public PondFish FindFish(int id) => Fish.Find(f => f.id == id);

    /// <summary>当前订单还缺、且池里还活着的鱼（地震道具的目标）。</summary>
    public PondFish FindOrderFish()
    {
        for (int i = 0; i < Orders.Length; i++)
        {
            PondOrder order = Orders[i];
            if (!order.Active || order.filled >= order.need) continue;
            PondFish match = Fish.Find(f => f.active && f.kind == order.kind);
            if (match != null) return match;
        }
        return null;
    }

    private PondOrder NewOrder(int kind)
    {
        if (kind < 0) return new PondOrder();
        int count = 0;
        for (int i = 0; i < Fish.Count; i++)
            if (Fish[i].active && Fish[i].kind == kind) count++;
        for (int i = 0; i < Basket.Count; i++)
            if (Basket[i] == kind) count++;
        return new PondOrder { kind = kind, need = Math.Min(MaxOrderFish, Math.Max(1, count)), filled = 0 };
    }

    private int PopQueue() => _orderQueue.Count > 0 ? _orderQueue.Dequeue() : -1;

    private void DealOrder(int slot, List<PondTransfer> transfers)
    {
        PondOrder order = NewOrder(PopQueue());
        Orders[slot] = order;
        transfers?.Add(new PondTransfer(PondTransferKind.ReplaceOrder, order.kind, -1, slot, order.filled, order.need));
    }

    /// <summary>
    /// 结单：鱼篓里的鱼按订单顺序交付；订单需要的鱼在池里和篓里都没有了，
    /// 即使没装满也算结单（避免死单），然后从队列补一张新订单。
    /// </summary>
    private void Settle(List<PondTransfer> transfers)
    {
        bool repeat = true;
        while (repeat)
        {
            repeat = false;
            for (int i = 0; i < Orders.Length; i++)
            {
                PondOrder order = Orders[i];
                if (!order.Active) continue;

                while (order.filled < order.need)
                {
                    int at = Basket.IndexOf(order.kind);
                    if (at < 0) break;
                    Basket.RemoveAt(at);
                    order.filled++;
                    transfers?.Add(new PondTransfer(PondTransferKind.BasketToOrder, order.kind, at, i, order.filled, order.need));
                    repeat = true;
                }

                bool available = Basket.Contains(order.kind) || Fish.Exists(f => f.active && f.kind == order.kind);
                if (order.filled >= order.need || !available)
                {
                    CompletedOrders++;
                    DealOrder(i, transfers);
                    repeat = true;
                }
            }
        }
    }

    private void Evaluate()
    {
        if (CompletedOrders >= TotalOrders || (ActiveFish == 0 && Basket.Count == 0))
        {
            Won = true;
            Lost = false;
            return;
        }
        if (Basket.Count >= Capacity) Lost = true;
    }

    private static int MathfClamp(int value, int min, int max) => value < min ? min : value > max ? max : value;
}
