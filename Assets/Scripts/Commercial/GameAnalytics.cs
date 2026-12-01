using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

/// <summary>
/// 统一埋点层：把散落在关卡、广告、分享、兑换、邀请各处的事件收到一个入口。
/// 纯 C# 类，本地累计 + 预留上报接口；业务调用不依赖任何 SDK，也不改变返回值。
/// </summary>
public sealed class GameAnalytics
{
    /// <summary>事件名常量，沿用 Ade_Framework 顶层命名（level_start / ad_* 等），便于将来对接后端。</summary>
    public static class Event
    {
        public const string Launch = "game_launch";
        public const string LevelStart = "level_start";
        public const string LevelSuccess = "level_success";
        public const string LevelFail = "level_fail";
        public const string LevelSettle = "level_settle";
        public const string AdPlay = "ad_play";
        public const string AdComplete = "ad_complete";
        public const string ShareStart = "share_start";
        public const string ShareComplete = "share_complete";
        public const string TicketDrop = "ticket_drop";
        public const string ShopOpen = "shop_open";
        public const string ShopBuy = "shop_buy";
        public const string InviteCode = "invite_code";
        public const string InviteAssist = "invite_assist";
        public const string OfflineOpen = "offline_open";
        public const string OfflineClaim = "offline_claim";
    }

    /// <summary>上报出口。默认只写本地；宿主可注入实现对接后端（AdeSDK.OnReportEvent）。</summary>
    public interface IEventSink
    {
        void Send(string eventName, Dictionary<string, string> parameters);
    }

    private const string CountPrefix = "comm_analytics_";
    /// <summary>未上报队列上限：没有后端 sink 时防止长会话无限堆积。</summary>
    private const int MaxQueueSize = 200;
    private static readonly List<QueuedEvent> _queue = new List<QueuedEvent>();
    private static IEventSink _sink;

    public static int PendingCount => _queue.Count;

    private sealed class QueuedEvent
    {
        public string name;
        public Dictionary<string, string> parameters;
    }

    public static void SetSink(IEventSink sink)
    {
        _sink = sink;
        Flush();
    }

    /// <summary>记一次事件。parameters 为 k,v 交替的可变参数，奇数长度会被忽略最后一项。</summary>
    public static void Track(string eventName, params string[] parameters)
    {
        if (string.IsNullOrEmpty(eventName)) return;

        var dict = new Dictionary<string, string>();
        for (int i = 0; i + 1 < parameters.Length; i += 2)
            dict[parameters[i]] = parameters[i + 1] ?? string.Empty;

        dict["ts"] = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);

        try
        {
            PlayerPrefs.SetInt(CountPrefix + eventName, PlayerPrefs.GetInt(CountPrefix + eventName, 0) + 1);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Analytics] local count failed: " + e.Message);
        }

        if (_queue.Count >= MaxQueueSize) _queue.RemoveAt(0);
        _queue.Add(new QueuedEvent { name = eventName, parameters = dict });
        Flush();
        Debug.Log("[Analytics] " + Format(eventName, dict));
    }

    public static int GetCount(string eventName)
    {
        return PlayerPrefs.GetInt(CountPrefix + eventName, 0);
    }

    /// <summary>把队列交给 sink 并清空；没有 sink 时保留队列，等宿主注入后再补报。</summary>
    public static void Flush()
    {
        if (_sink == null || _queue.Count == 0) return;
        var snapshot = new List<QueuedEvent>(_queue);
        _queue.Clear();
        foreach (QueuedEvent e in snapshot)
        {
            try { _sink.Send(e.name, e.parameters); }
            catch (Exception ex) { Debug.LogWarning("[Analytics] sink failed: " + ex.Message); }
        }
    }

    private static string Format(string name, Dictionary<string, string> dict)
    {
        var sb = new StringBuilder(name);
        foreach (KeyValuePair<string, string> kv in dict)
        {
            if (kv.Key == "ts") continue;
            sb.Append(' ').Append(kv.Key).Append('=').Append(kv.Value);
        }
        return sb.ToString();
    }
}
