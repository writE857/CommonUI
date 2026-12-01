using System;
using System.Collections.Generic;
using Ade_Framework;

/// <summary>当前榜单的分页快照。请求令牌隔离切榜、重开和超时后的旧回调。</summary>
public sealed class RankPageState
{
    private readonly List<DouyinRankItem> items = new List<DouyinRankItem>();
    private int requestVersion;

    public string RankType { get; private set; } = "day";
    public bool IsLoading { get; private set; }
    public bool HasMore { get; private set; } = true;
    public int NextPage { get; private set; } = 1;
    public IReadOnlyList<DouyinRankItem> Items { get { return items; } }
    public DouyinRankItem SelfItem { get; private set; }
    public DouyinRankUser SelfUserInfo { get; private set; }
    public int SelfRank { get; private set; }
    public string Suffix { get; private set; } = string.Empty;

    public void Reset(string rankType)
    {
        Cancel();
        RankType = rankType == "week" ? "week" : "day";
        HasMore = true;
        NextPage = 1;
        items.Clear();
        SelfItem = null;
        SelfUserInfo = null;
        SelfRank = 0;
        Suffix = string.Empty;
    }

    public int BeginRequest()
    {
        if (IsLoading || !HasMore)
            return 0;
        IsLoading = true;
        return ++requestVersion;
    }

    public bool TryApply(int token, DouyinRankPage page)
    {
        if (!IsLoading || token != requestVersion || page == null
            || page.rankType != RankType || page.pageNum != NextPage)
            return false;

        IsLoading = false;
        Suffix = page.suffix ?? string.Empty;
        if (page.selfUserInfo != null)
            SelfUserInfo = page.selfUserInfo;
        if (page.selfItem != null)
            SelfItem = page.selfItem;
        if (page.selfRank > 0)
            SelfRank = page.selfRank;

        // 平台已排好顺序。按身份去重，避免翻页时榜单变动导致重复玩家。
        foreach (DouyinRankItem item in page.items)
        {
            if (item != null && !Contains(item))
                items.Add(item);
        }

        // 有资料但缺少 self_item 时，仅从实际返回的榜单条目找本人。
        if (SelfItem == null && SelfUserInfo != null)
        {
            foreach (DouyinRankItem item in items)
            {
                if (SameIdentity(item.openId, item.secUid, SelfUserInfo.openId, SelfUserInfo.secUid))
                {
                    SelfItem = item;
                    break;
                }
            }
        }
        if (SelfRank <= 0 && SelfItem != null && SelfItem.rank > 0)
            SelfRank = SelfItem.rank;

        int count = page.items.Count;
        int pageSize = Math.Max(1, page.pageSize);
        HasMore = count >= pageSize
            && (page.totalNum <= 0 || (long)page.pageNum * pageSize < page.totalNum);
        NextPage++;
        return true;
    }

    public bool TryFail(int token)
    {
        if (!IsLoading || token != requestVersion)
            return false;
        IsLoading = false;
        // 使超时之后才返回的成功回调失效；重试仍使用同一页码。
        requestVersion++;
        return true;
    }

    public void Cancel()
    {
        requestVersion++;
        IsLoading = false;
    }

    private bool Contains(DouyinRankItem candidate)
    {
        foreach (DouyinRankItem item in items)
        {
            if (SameIdentity(item.openId, item.secUid, candidate.openId, candidate.secUid))
                return true;
        }
        return false;
    }

    private static bool SameIdentity(string leftOpenId, string leftSecUid, string rightOpenId, string rightSecUid)
    {
        return (!string.IsNullOrEmpty(leftOpenId) && !string.IsNullOrEmpty(rightOpenId)
                && string.Equals(leftOpenId, rightOpenId, StringComparison.Ordinal))
            || (!string.IsNullOrEmpty(leftSecUid) && !string.IsNullOrEmpty(rightSecUid)
                && string.Equals(leftSecUid, rightSecUid, StringComparison.Ordinal));
    }
}
