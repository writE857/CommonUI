using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Ade_Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>首页省榜按榜单条目中的省份归组，每个鱼塘显示一个省。</summary>
[DisallowMultipleComponent]
public sealed class ProvincePondBoard : MonoBehaviour
{
    private static readonly string[] PreviewProvinces = { "广东", "山东", "四川", "浙江", "江苏" };
    private static readonly HashSet<string> Provinces = new HashSet<string>
    {
        "北京", "天津", "河北", "山西", "内蒙古", "辽宁", "吉林", "黑龙江", "上海", "江苏", "浙江",
        "安徽", "福建", "江西", "山东", "河南", "湖北", "湖南", "广东", "广西", "海南", "重庆",
        "四川", "贵州", "云南", "西藏", "陕西", "甘肃", "青海", "宁夏", "新疆", "香港", "澳门", "台湾"
    };
    internal const int GroupCount = 5;
    private const int NamesPerPond = 3;
    private const int PageSize = 30;
    private const int MaxPages = 3;
    private const float RequestTimeout = 10f;

    [Serializable]
    private sealed class ProvinceMetadata
    {
        public int v;
        public string source;
        public string province;
    }

    private sealed class Standing
    {
        public string Province;
        public long Score;
        public readonly List<string> Names = new List<string>(NamesPerPond);
    }

    private struct PondLabels
    {
        public TMP_Text Heading;
        public TMP_Text Caption;
        public TMP_Text Names;
    }

    private readonly PondLabels[] ponds = new PondLabels[GroupCount];
    private bool hasPondLabels;
    private Coroutine load;

    internal static string PreviewProvince(int index) => PreviewProvinces[index];

    private void Awake()
    {
        ScrollRect scroll = transform.Find("Pond")?.GetComponent<ScrollRect>();
        if (scroll == null || scroll.content == null) return;
        for (int i = 0; i < ponds.Length; i++)
        {
            Transform panel = scroll.content.Find($"PondGroup/Group_{i + 1}/ProvinceRank");
            if (panel == null) continue;

            if (!CommonUIRoot.ShowHomeOperations)
            {
                panel.gameObject.SetActive(false);
                continue;
            }

            TMP_Text heading = panel.Find("Heading")?.GetComponent<TMP_Text>();
            TMP_Text caption = panel.Find("Caption")?.GetComponent<TMP_Text>();
            TMP_Text names = panel.Find("Names")?.GetComponent<TMP_Text>();
            if (heading == null || caption == null || names == null) continue;

            names.richText = false;
            names.parseCtrlCharacters = false;
            ponds[i] = new PondLabels { Heading = heading, Caption = caption, Names = names };
            hasPondLabels = true;
        }
    }

    private void OnEnable()
    {
        if (!hasPondLabels) return;
#if Ade_TT && !UNITY_EDITOR
        Display(Array.Empty<Standing>(), "正在加载省榜…");
        load = StartCoroutine(LoadRank());
#else
        Display(Array.Empty<Standing>(), "暂无上榜玩家");
#endif
    }

    private void OnDisable()
    {
        if (load != null) StopCoroutine(load);
        load = null;
    }

#if Ade_TT && !UNITY_EDITOR
    private IEnumerator LoadRank()
    {
        AdeSDK sdk = null;
        float deadline = Time.realtimeSinceStartup + RequestTimeout;
        while (Time.realtimeSinceStartup < deadline
            && (!AdeSDK.TryGetInstance(out sdk) || !sdk.IsPlatformSdkInitialized))
            yield return null;

        var rank = new RankPageState();
        rank.Reset("day");
        bool failed = sdk == null || !sdk.IsPlatformSdkInitialized;
        for (int i = 0; !failed && i < MaxPages && rank.HasMore; i++)
        {
            int token = rank.BeginRequest();
            try
            {
                sdk.RequestCustomLeaderboard(rank.RankType, rank.NextPage, PageSize,
                    page =>
                    {
                        if (!rank.TryApply(token, page) && rank.TryFail(token)) failed = true;
                    },
                    _ => { if (rank.TryFail(token)) failed = true; });
            }
            catch (Exception)
            {
                failed = rank.TryFail(token);
            }

            deadline = Time.realtimeSinceStartup + RequestTimeout;
            while (rank.IsLoading && Time.realtimeSinceStartup < deadline) yield return null;
            if (rank.IsLoading) failed = rank.TryFail(token);
        }

        Standing[] standings = BuildStandings(rank.Items);
        Display(standings, failed && standings.Length == 0 ? "省榜加载失败" : "暂无上榜玩家");
        load = null;
    }
#endif

    private static Standing[] BuildStandings(IReadOnlyList<DouyinRankItem> players)
    {
        var standings = new Dictionary<string, Standing>(StringComparer.Ordinal);
        foreach (DouyinRankItem player in players)
        {
            if (player == null || !TryReadProvince(player.extra, out string province)) continue;
            if (!standings.TryGetValue(province, out Standing standing))
            {
                standing = new Standing { Province = province };
                standings.Add(province, standing);
            }

            standing.Score += Math.Max(0, player.priority);
            if (standing.Names.Count < NamesPerPond)
                standing.Names.Add(RankNicknameFormatter.Format(player.nickname, _ => true));
        }

        return standings.Values.OrderByDescending(standing => standing.Score)
            .ThenBy(standing => standing.Province, StringComparer.Ordinal).Take(GroupCount).ToArray();
    }

    private static bool TryReadProvince(string extra, out string province)
    {
        province = string.Empty;
        if (string.IsNullOrWhiteSpace(extra) || extra.Length > 512) return false;
        try
        {
            ProvinceMetadata metadata = JsonUtility.FromJson<ProvinceMetadata>(extra);
            if (metadata == null || metadata.v != 1 || metadata.source != "ip" || string.IsNullOrWhiteSpace(metadata.province))
                return false;

            province = metadata.province.Trim().Replace("特别行政区", "").Replace("自治区", "")
                .Replace("维吾尔", "").Replace("壮族", "").Replace("回族", "").Replace("省", "").Replace("市", "").Trim();
            if (province == "内蒙") province = "内蒙古";
            return Provinces.Contains(province);
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private void Display(Standing[] standings, string emptyMessage)
    {
        int fallbackIndex = 0;
        var shown = new HashSet<string>(standings.Select(standing => standing.Province), StringComparer.Ordinal);
        for (int i = 0; i < ponds.Length; i++)
        {
            PondLabels labels = ponds[i];
            if (labels.Heading == null || labels.Caption == null || labels.Names == null) continue;

            bool ranked = i < standings.Length;
            string province;
            if (ranked) province = standings[i].Province;
            else
            {
                do { province = PreviewProvince(fallbackIndex++); }
                while (shown.Contains(province));
            }

            labels.Heading.text = ranked ? $"第 {i + 1} 名 · {province}" : province;
            labels.Caption.text = ranked
                ? "省榜积分 " + standings[i].Score.ToString(CultureInfo.InvariantCulture)
                : "省榜";
            labels.Names.text = ranked ? string.Join("\n", standings[i].Names) : emptyMessage;
        }
    }
}
