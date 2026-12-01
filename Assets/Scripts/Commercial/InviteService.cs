using System;
using System.Text;
using UnityEngine;

/// <summary>
/// 邀请裂变：本地邀请码 + 归因记账 + 助力返券。
/// 分享拉起仍走现有 IShareService / IDouyinService，本类只负责码与账，预留后端归因接口。
/// </summary>
public sealed class InviteService
{
    /// <summary>后端归因接口。宿主可实现并用 SetAttribution 注入；默认只做本地记账。</summary>
    public interface IAttribution
    {
        void ReportBind(string inviteCode, string inviterCode);
        void ReportAssist(string inviteCode, string inviterCode, int tickets);
    }

    private const string CodeChars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private static IAttribution _attribution;

    private readonly PlayerState _state;
    private readonly IShareService _shares;

    public InviteService(PlayerState state, IShareService shares)
    {
        _state = state;
        _shares = shares;
    }

    public static void SetAttribution(IAttribution attribution)
    {
        _attribution = attribution;
    }

    /// <summary>本机邀请码：首次生成后持久化，跨会话稳定。</summary>
    public string MyCode
    {
        get
        {
            string code = PlayerPrefs.GetString(CommercialRules.InviteCodeKey, string.Empty);
            if (string.IsNullOrEmpty(code))
            {
                code = GenerateCode();
                PlayerPrefs.SetString(CommercialRules.InviteCodeKey, code);
                PlayerPrefs.Save();
                GameAnalytics.Track(GameAnalytics.Event.InviteCode, "code", code);
            }
            return code;
        }
    }

    /// <summary>本机是否被别人邀请过（记录邀请人的码）。</summary>
    public string BoundInviter => PlayerPrefs.GetString(CommercialRules.InviteBindKey, string.Empty);

    /// <summary>今天是否已经领过助力返券。</summary>
    public bool AssistedToday => PlayerPrefs.GetString(CommercialRules.InviteAssistDateKey, string.Empty)
                                 == CommercialRules.TodayKey;

    /// <summary>被邀请人填码绑定：只记第一次，防止反复改绑刷奖励。</summary>
    public bool Bind(string inputCode)
    {
        if (string.IsNullOrEmpty(inputCode)) return false;
        string code = inputCode.Trim().ToUpperInvariant();
        if (code == MyCode || code.Length != CommercialRules.InviteCodeLength) return false;
        if (!string.IsNullOrEmpty(BoundInviter)) return false;

        PlayerPrefs.SetString(CommercialRules.InviteBindKey, code);
        PlayerPrefs.Save();
        _attribution?.ReportBind(MyCode, code);
        GameAnalytics.Track(GameAnalytics.Event.InviteAssist, "action", "bind", "inviter", code);
        return true;
    }

    /// <summary>分享给好友：拉起分享，成功后每天返券一次。</summary>
    public void ShareToFriend()
    {
        string code = MyCode;
        GameAnalytics.Track(GameAnalytics.Event.ShareStart, "scene", "invite", "code", code);
        _shares.Open("invite_" + code, success =>
        {
            GameAnalytics.Track(GameAnalytics.Event.ShareComplete,
                "scene", "invite", "code", code, "success", success ? "1" : "0");
            if (!success) return;
            Assist(code, BoundInviter);
        });
    }

    /// <summary>助力返券：每天一次，发放走 PlayerState 钱包，不碰存档结构。</summary>
    private void Assist(string code, string inviter)
    {
        if (AssistedToday) return;
        PlayerPrefs.SetString(CommercialRules.InviteAssistDateKey, CommercialRules.TodayKey);
        PlayerPrefs.Save();

        _state.AddTickets(CommercialRules.InviteAssistTickets);
        _attribution?.ReportAssist(code, inviter, CommercialRules.InviteAssistTickets);
        GameAnalytics.Track(GameAnalytics.Event.InviteAssist,
            "action", "assist", "tickets", CommercialRules.InviteAssistTickets.ToString());
        Debug.Log($"[Invite] assist granted tickets={CommercialRules.InviteAssistTickets}");
    }

    private static string GenerateCode()
    {
        var sb = new StringBuilder(CommercialRules.InviteCodeLength);
        var rand = new System.Random(Guid.NewGuid().GetHashCode());
        for (int i = 0; i < CommercialRules.InviteCodeLength; i++)
            sb.Append(CodeChars[rand.Next(CodeChars.Length)]);
        return sb.ToString();
    }
}
