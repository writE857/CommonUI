using System;
using System.Collections;
using System.Collections.Generic;
using Ade_Framework.Jczw;
using UnityEngine;

#if Ade_TT
using TTSDK;
using TTSDK.UNBridgeLib.LitJson;
#endif

namespace Ade_Framework
{
    [Serializable]
    public sealed class DouyinLeaderboardLocalConfig
    {
        public string rankType = "day";
        public int dataType = 1;
        public string relationType = "all";
        public string suffix = "单";
        public string zoneId = "default";
        public string rankTitle = "今日发货榜";
        [Tooltip("后端排行榜 board_code；对应榜单必须使用 DAY 周期和 Asia/Shanghai 时区。")]
        public string backendBoardCode = string.Empty;
    }

    /// <summary>
    /// 抖音自绘排行榜的一页数据。UI 不需要依赖 TTSDK 的原始类型。
    /// </summary>
    public sealed class DouyinRankPage
    {
        public readonly List<DouyinRankItem> items = new List<DouyinRankItem>();
        public DouyinRankItem selfItem;
        public int selfRank;
        public bool hasSelfRank;
        public int privateSetting;
        public int pageNum;
        public int pageSize;
        public int totalNum;
        public DouyinRankUser selfUserInfo;
        public string rankType;
        public string rankTitle;
        public string suffix;
    }

    public sealed class DouyinRankItem
    {
        public int dataType;
        public string value;
        public int priority;
        public string extra;
        public string openId;
        public string secUid;
        public string userImg;
        public string nickname;
        public long updateTime;
        public int rank;
    }

    public sealed class DouyinRankUser
    {
        public string openId;
        public string secUid;
        public string userImg;
        public string nickname;
    }

    public partial class AdeSDK
    {
        #region 排行榜

        [SerializeField]
        public DouyinLeaderboardLocalConfig DouyinLeaderboardConfig = new DouyinLeaderboardLocalConfig();

        private JczwLeaderboardConfigData[] cachedLeaderboardConfigs;
        private const string PendingLeaderboardReportsKeyPrefix = "JCZW_LEADERBOARD_PENDING_REPORTS";
        private const int MaxLeaderboardNetworkRetries = 3;
        private const float LeaderboardRetryDelaySeconds = 2f;
        private List<JczwLeaderboardPendingReport> pendingLeaderboardReports;
        private bool pendingLeaderboardReportsLoaded;
        private bool isFlushingLeaderboardReports;
        private int dailyOrderScoreRequestVersion;

        public IReadOnlyList<JczwLeaderboardConfigData> CachedLeaderboardConfigs
        {
            get { return cachedLeaderboardConfigs ?? new JczwLeaderboardConfigData[0]; }
        }

        /// <summary>
        /// 本次会话已取得的平台昵称，供 SDK 未解析出本人昵称时兜底，不触发额外授权。
        /// </summary>
        public string LeaderboardSelfNickname
        {
            get
            {
                return !string.IsNullOrEmpty(pendingJczwNickname)
                    ? pendingJczwNickname
                    : submittedJczwNickname ?? string.Empty;
            }
        }

        public event Action<DouyinRankPage> DouyinRankDataReceived;
        public event Action<string> DouyinRankDataFailed;
        public event Action<JczwLeaderboardConfigData[]> LeaderboardConfigsReceived;
        public event Action<JczwLeaderboardPreviousMeData> PreviousLeaderboardRankReceived;
        public event Action<JczwApiError> PreviousLeaderboardRankFailed;

#if Ade_TT
        /// <summary>
        /// 旧入口保留，后端 score 默认使用 level；业务可调用带 backendScore 的重载。
        /// </summary>
        public void SubmitScore(string score, int level)
        {
            SubmitLeaderboardScore(score, level, level, null);
        }

        /// <summary>
        /// 提交一笔双写成绩。boardCode 为空时使用唯一的已启用榜单。
        /// </summary>
        public void SubmitLeaderboardScore(string douyinValue, int douyinPriority, int backendScore, string boardCode)
        {
            SubmitLeaderboardScore(douyinValue, douyinPriority, backendScore, boardCode, null);
        }

        /// <summary>
        /// 提交今日完成订单数。重复同步同一期、同一分数时复用后端幂等编号。
        /// </summary>
        public void SubmitDailyOrderLeaderboardScore(int dailyOrderCount)
        {
            if (dailyOrderCount <= 0)
                return;

            int requestVersion = ++dailyOrderScoreRequestVersion;
            DouyinLeaderboardLocalConfig config = GetDouyinLeaderboardConfig();
            string value = dailyOrderCount.ToString(System.Globalization.CultureInfo.InvariantCulture);
            SubmitLeaderboardScore(value, dailyOrderCount, dailyOrderCount, config.backendBoardCode,
                board => CreateDailyOrderReportId(board, dailyOrderCount), requestVersion);
        }

        private void SubmitLeaderboardScore(
            string douyinValue,
            int douyinPriority,
            int backendScore,
            string boardCode,
            Func<JczwLeaderboardConfigData, string> reportIdFactory,
            int dailyOrderRequestVersion = 0)
        {
            DouyinLeaderboardLocalConfig douyin = GetDouyinLeaderboardConfig();
            var douyinParam = new JsonData
            {
                ["dataType"] = douyin.dataType,
                ["value"] = douyinValue ?? string.Empty,
                ["zoneId"] = douyin.zoneId,
                ["priority"] = douyinPriority,
                ["extra"] = ""
            };

            TT.SetImRankData(douyinParam, (ok, err) =>
            {
                Debug.Log(ok
                    ? "[Leaderboard][Douyin] score upload succeeded."
                    : "[Leaderboard][Douyin] score upload failed: " + err);
            });

            // 抖音参数来自本地数据类；后端配置仅用于 period_key/config_version。
            FetchLeaderboardConfigs(configs =>
            {
                if (dailyOrderRequestVersion != 0
                    && dailyOrderRequestVersion != dailyOrderScoreRequestVersion)
                    return;

                JczwLeaderboardConfigData board = FindLeaderboardConfig(configs, boardCode);
                if (board == null)
                {
                    Debug.LogWarning("[Leaderboard] 没有可用的后端榜单配置，跳过后端上报。");
                    return;
                }

                if (reportIdFactory != null
                    && !string.Equals(board.period_type, "DAY", StringComparison.OrdinalIgnoreCase))
                {
                    Debug.LogWarning("[Leaderboard] 今日订单榜需要配置 DAY 周期，跳过后端上报。");
                    return;
                }

                if (reportIdFactory != null
                    && !string.Equals(board.timezone, "Asia/Shanghai", StringComparison.Ordinal))
                {
                    Debug.LogWarning("[Leaderboard] 今日订单榜需要配置 Asia/Shanghai 时区，跳过后端上报。");
                    return;
                }

                string reportId = reportIdFactory == null
                    ? CreateLeaderboardReportId()
                    : reportIdFactory(board);
                var pending = new JczwLeaderboardPendingReport
                {
                    report_id = reportId,
                    board_code = board.board_code,
                    period_key = board.period_key,
                    config_version = board.config_version,
                    score = backendScore
                };
                SavePendingLeaderboardReport(pending);

                // 先入本地队列，再开始后端请求；两端不是分布式事务。
                RetryPendingLeaderboardReports();
            });
        }

        /// <summary>
        /// 查询抖音自绘榜数据。pageSize 必须小于 40。
        /// </summary>
        public void RefreshCustomLeaderboard(int pageNum = 1, int pageSize = 20, string boardCode = null)
        {
            // 打开自绘榜时同时查询上一期后端名次；data=null 是合法的无排名结果。
            RequestPreviousLeaderboardRank(boardCode);
            RequestCustomLeaderboard(
                GetDouyinLeaderboardConfig().rankType,
                pageNum,
                pageSize,
                page => DouyinRankDataReceived?.Invoke(page),
                error => DouyinRankDataFailed?.Invoke(error));
        }

        /// <summary>
        /// 按指定周期读取一页当前榜。回调仅属于本次请求，不广播全局事件或查询上一期。
        /// </summary>
        public void RequestCustomLeaderboard(
            string rankType,
            int pageNum,
            int pageSize,
            Action<DouyinRankPage> onSuccess,
            Action<string> onFailure = null)
        {
            pageNum = Mathf.Max(1, pageNum);
            pageSize = Mathf.Clamp(pageSize, 1, 39);

            DouyinLeaderboardLocalConfig source = GetDouyinLeaderboardConfig();
            // 每次请求保存配置快照，切换日/周榜或修改 Inspector 不会改变在途请求的结果。
            var douyin = new DouyinLeaderboardLocalConfig
            {
                rankType = string.IsNullOrEmpty(rankType) ? source.rankType : rankType,
                dataType = source.dataType,
                relationType = source.relationType,
                suffix = source.suffix,
                zoneId = source.zoneId,
                rankTitle = source.rankTitle
            };

            var param = new JsonData
            {
                ["rankType"] = douyin.rankType,
                ["dataType"] = douyin.dataType,
                ["relationType"] = douyin.relationType,
                ["suffix"] = douyin.suffix,
                ["rankTitle"] = douyin.rankTitle,
                ["pageNum"] = pageNum,
                ["pageSize"] = pageSize,
                ["zoneId"] = douyin.zoneId
            };

            TT.GetImRankData(
                param,
                (ref TTRank.RankData rankData) =>
                {
                    LogDouyinRankData(rankData, pageNum, pageSize);
                    if (rankData == null)
                    {
                        onFailure?.Invoke("排行榜返回数据为空");
                        return;
                    }
                    onSuccess?.Invoke(ConvertRankData(rankData, pageNum, pageSize, douyin));
                },
                error =>
                {
                    Debug.LogError("[Leaderboard][Douyin] 自绘榜读取失败：" + error);
                    onFailure?.Invoke(error);
                });
        }

        /// <summary>
        /// 兼容旧按钮入口：现在打开的是自绘榜数据接口。
        /// </summary>
        public void RefreshLeaderboard(string boardCode = null)
        {
            RefreshCustomLeaderboard(1, 20, boardCode);
        }

        private static DouyinRankPage ConvertRankData(
            TTRank.RankData source,
            int requestedPageNum,
            int requestedPageSize,
            DouyinLeaderboardLocalConfig config)
        {
            var page = new DouyinRankPage
            {
                pageNum = source != null && source.PageNum > 0 ? source.PageNum : requestedPageNum,
                pageSize = requestedPageSize,
                totalNum = source == null ? 0 : source.TotalNum,
                rankType = config == null ? string.Empty : config.rankType,
                rankTitle = config == null ? string.Empty : config.rankTitle,
                suffix = config == null ? string.Empty : config.suffix
            };
            if (source == null)
                return page;

            page.selfRank = source.SelfItem == null ? 0 : source.SelfItem.Rank;
            page.hasSelfRank = source.SelfItem != null && source.SelfItem.Rank > 0;
            page.privateSetting = source.SelfItem == null ? 0 : source.SelfItem.PrivateSetting;
            page.selfItem = source.SelfItem == null ? null : ConvertRankItem(source.SelfItem.Item, page.selfRank);
            page.selfUserInfo = ConvertUser(source.SelfUserInfo);
            if (source.Items != null)
            {
                int itemRankStart = Mathf.Max(0, page.pageNum - 1) * requestedPageSize + 1;
                for (int i = 0; i < source.Items.Count; i++)
                    page.items.Add(ConvertRankItem(source.Items[i], itemRankStart + i));
            }
            return page;
        }

        private static DouyinRankItem ConvertRankItem(TTRank.RankResItem source, int rank)
        {
            if (source == null)
                return null;
            return new DouyinRankItem
            {
                dataType = source.DataType,
                value = source.Value,
                priority = source.Priority,
                extra = source.Extra,
                openId = source.OpenId,
                secUid = source.SecUid,
                userImg = source.UserImg,
                nickname = source.Nickname,
                updateTime = source.UTime,
                rank = rank
            };
        }

        private static DouyinRankUser ConvertUser(TTRank.UserInfo source)
        {
            if (source == null)
                return null;
            return new DouyinRankUser
            {
                openId = source.OpenId,
                secUid = source.SecUid,
                userImg = source.UserImg,
                nickname = source.Nickname
            };
        }

        private static void LogDouyinRankData(TTRank.RankData data, int requestedPageNum, int requestedPageSize)
        {
            if (data == null)
            {
                Debug.Log("[Leaderboard][Douyin] RankData=null");
                return;
            }
            Debug.Log(string.Format(
                "[Leaderboard][Douyin] RankData pageNum={0}, totalNum={1}, itemCount={2}, selfRank={3}, privateSetting={4}",
                data.PageNum,
                data.TotalNum,
                data.Items == null ? 0 : data.Items.Count,
                data.SelfItem == null ? 0 : data.SelfItem.Rank,
                data.SelfItem == null ? 0 : data.SelfItem.PrivateSetting));
            LogDouyinUser("SelfUserInfo", data.SelfUserInfo);
            if (data.SelfItem != null)
                LogDouyinRankItem("SelfItem", data.SelfItem.Item, data.SelfItem.Rank);
            if (data.Items == null)
                return;
            int itemRankStart = Mathf.Max(0, requestedPageNum - 1) * requestedPageSize + 1;
            for (int i = 0; i < data.Items.Count; i++)
                LogDouyinRankItem("Items[" + i + "]", data.Items[i], itemRankStart + i);
        }

        private static void LogDouyinRankItem(string name, TTRank.RankResItem item, int rank)
        {
            if (item == null)
            {
                Debug.Log("[Leaderboard][Douyin] " + name + "=null");
                return;
            }
            Debug.Log(string.Format(
                "[Leaderboard][Douyin] {0}: rank={1}, dataType={2}, value={3}, priority={4}, extra={5}, openId={6}, secUid={7}, userImg={8}, nickname={9}, uTime={10}",
                name, rank, item.DataType, item.Value, item.Priority, item.Extra,
                MaskIdentifier(item.OpenId), MaskIdentifier(item.SecUid), item.UserImg, item.Nickname, item.UTime));
        }

        private static void LogDouyinUser(string name, TTRank.UserInfo user)
        {
            if (user == null)
            {
                Debug.Log("[Leaderboard][Douyin] " + name + "=null");
                return;
            }
            Debug.Log(string.Format(
                "[Leaderboard][Douyin] {0}: openId={1}, secUid={2}, userImg={3}, nickname={4}",
                name, MaskIdentifier(user.OpenId), MaskIdentifier(user.SecUid), user.UserImg, user.Nickname));
        }

        private static string MaskIdentifier(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length <= 6)
                return string.IsNullOrEmpty(value) ? "" : "***";
            return value.Substring(0, 3) + "***" + value.Substring(value.Length - 3, 3);
        }

        private DouyinLeaderboardLocalConfig GetDouyinLeaderboardConfig()
        {
            if (DouyinLeaderboardConfig == null)
                DouyinLeaderboardConfig = new DouyinLeaderboardLocalConfig();
            return DouyinLeaderboardConfig;
        }

        private void RequestPreviousLeaderboardRank(string boardCode)
        {
            if (string.IsNullOrEmpty(boardCode))
            {
                Debug.LogWarning("[Leaderboard][Backend] 未传入 boardCode，跳过上一期名次查询。");
                PreviousLeaderboardRankReceived?.Invoke(null);
                return;
            }

            GetPreviousLeaderboardRank(
                boardCode,
                previous =>
                {
                    Debug.Log(previous == null
                        ? "[Leaderboard][Backend] 上一期没有可用名次。"
                        : "[Leaderboard][Backend] 上一期名次=" + previous.rank);
                    PreviousLeaderboardRankReceived?.Invoke(previous);
                },
                error =>
                {
                    Debug.LogWarning("[Leaderboard][Backend] 上一期名次读取失败："
                        + (error == null ? "unknown" : error.ToString()));
                    PreviousLeaderboardRankFailed?.Invoke(error);
                });
        }
#endif

        public void FetchLeaderboardConfigs(Action<JczwLeaderboardConfigData[]> onSuccess, Action<JczwApiError> onFailure = null)
        {
            InitializeJczw();
            if (!IsJczwLoginReady)
            {
                OnLogin(success =>
                {
                    if (success)
                        FetchLeaderboardConfigs(onSuccess, onFailure);
                    else
                        onFailure?.Invoke(LastJczwLoginError ?? JczwApiError.FromClient("JCZW login failed."));
                });
                return;
            }

            StartCoroutine(JczwApiClient.Instance.GetLeaderboardConfigs(
                jczwClientConfig, jczwSession,
                configs =>
                {
                    cachedLeaderboardConfigs = configs ?? new JczwLeaderboardConfigData[0];
                    LeaderboardConfigsReceived?.Invoke(cachedLeaderboardConfigs);
                    RetryPendingLeaderboardReports();
                    onSuccess?.Invoke(cachedLeaderboardConfigs);
                },
                onFailure));
        }

        public void GetPreviousLeaderboardRank(string boardCode, Action<JczwLeaderboardPreviousMeData> onSuccess, Action<JczwApiError> onFailure = null)
        {
            InitializeJczw();
            if (!IsJczwLoginReady)
            {
                OnLogin(success =>
                {
                    if (success)
                        GetPreviousLeaderboardRank(boardCode, onSuccess, onFailure);
                    else
                        onFailure?.Invoke(LastJczwLoginError ?? JczwApiError.FromClient("JCZW login failed."));
                });
                return;
            }
            StartCoroutine(JczwApiClient.Instance.GetPreviousLeaderboardMe(
                jczwClientConfig, jczwSession, boardCode, onSuccess, onFailure));
        }

        public void ReportLeaderboardScore(JczwLeaderboardConfigData board, string reportId, int score, Action onSuccess, Action<JczwApiError> onFailure = null)
        {
            InitializeJczw();
            if (board == null || string.IsNullOrEmpty(board.board_code))
            {
                onFailure?.Invoke(JczwApiError.FromClient("Leaderboard configuration is empty."));
                return;
            }
            if (!IsJczwLoginReady)
            {
                OnLogin(success =>
                {
                    if (success)
                        ReportLeaderboardScore(board, reportId, score, onSuccess, onFailure);
                    else
                        onFailure?.Invoke(LastJczwLoginError ?? JczwApiError.FromClient("JCZW login failed."));
                });
                return;
            }
            var payload = new JczwLeaderboardReportRequest
            {
                report_id = reportId,
                period_key = board.period_key,
                config_version = board.config_version,
                score = score
            };
            StartCoroutine(JczwApiClient.Instance.ReportLeaderboardScore(
                jczwClientConfig, jczwSession, board.board_code, payload, onSuccess, onFailure));
        }

        /// <summary>
        /// 重试本地保存的排行榜成绩。成功响应（204）后才会从队列删除。
        /// </summary>
        public void RetryPendingLeaderboardReports()
        {
            InitializeJczw();
            if (isFlushingLeaderboardReports)
                return;
            if (!IsJczwLoginReady)
            {
                OnLogin(success =>
                {
                    if (success)
                        RetryPendingLeaderboardReports();
                });
                return;
            }

            EnsurePendingLeaderboardReportsLoaded();
            if (pendingLeaderboardReports.Count == 0)
                return;

            isFlushingLeaderboardReports = true;
            FlushNextPendingLeaderboardReport(0);
        }

        private void FlushNextPendingLeaderboardReport(int attempt)
        {
            if (!isFlushingLeaderboardReports)
                return;

            EnsurePendingLeaderboardReportsLoaded();
            JczwLeaderboardPendingReport pending = FindNextPendingLeaderboardReport();
            if (pending == null)
            {
                isFlushingLeaderboardReports = false;
                return;
            }

            JczwLeaderboardReportRequest payload = new JczwLeaderboardReportRequest
            {
                report_id = pending.report_id,
                period_key = pending.period_key,
                config_version = pending.config_version,
                score = pending.score
            };

            StartCoroutine(JczwApiClient.Instance.ReportLeaderboardScore(
                jczwClientConfig,
                jczwSession,
                pending.board_code,
                payload,
                () =>
                {
                    RemovePendingLeaderboardReport(pending.report_id);
                    FlushNextPendingLeaderboardReport(0);
                },
                error => HandlePendingLeaderboardReportFailure(pending, error, attempt)));
        }

        private void HandlePendingLeaderboardReportFailure(
            JczwLeaderboardPendingReport pending,
            JczwApiError error,
            int attempt)
        {
            if (IsRetryableLeaderboardError(error) && attempt < MaxLeaderboardNetworkRetries - 1)
            {
                float delay = LeaderboardRetryDelaySeconds * (attempt + 1);
                StartCoroutine(RetryPendingLeaderboardReportAfterDelay(pending.report_id, attempt + 1, delay));
                return;
            }

            if (IsClosedOrChangedLeaderboardError(error))
            {
                pending.blocked = true;
                pending.blocked_reason = error == null ? "PERIOD_CLOSED_OR_CONFIG_CHANGED" : error.businessStatus;
                SavePendingLeaderboardReports();
                Debug.LogWarning("[Leaderboard] 保留旧周期成绩但停止重试：" + pending.report_id + " status=" + pending.blocked_reason);
                // 刷新配置供下一笔成绩使用，但不改写这条旧周期请求。
                FetchLeaderboardConfigs(_ => { });
                FlushNextPendingLeaderboardReport(0);
                return;
            }

            isFlushingLeaderboardReports = false;
            Debug.LogWarning("[Leaderboard] 后端上报失败，成绩仍保留在本地队列："
                + (error == null ? "unknown" : error.ToString()));
        }

        private IEnumerator RetryPendingLeaderboardReportAfterDelay(string reportId, int attempt, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (!isFlushingLeaderboardReports || FindPendingLeaderboardReport(reportId) == null)
                yield break;
            FlushPendingLeaderboardReportById(reportId, attempt);
        }

        private void FlushPendingLeaderboardReportById(string reportId, int attempt)
        {
            JczwLeaderboardPendingReport pending = FindPendingLeaderboardReport(reportId);
            if (pending == null || pending.blocked)
            {
                FlushNextPendingLeaderboardReport(0);
                return;
            }

            JczwLeaderboardReportRequest payload = new JczwLeaderboardReportRequest
            {
                report_id = pending.report_id,
                period_key = pending.period_key,
                config_version = pending.config_version,
                score = pending.score
            };
            StartCoroutine(JczwApiClient.Instance.ReportLeaderboardScore(
                jczwClientConfig,
                jczwSession,
                pending.board_code,
                payload,
                () =>
                {
                    RemovePendingLeaderboardReport(pending.report_id);
                    FlushNextPendingLeaderboardReport(0);
                },
                error => HandlePendingLeaderboardReportFailure(pending, error, attempt)));
        }

        private void EnsurePendingLeaderboardReportsLoaded()
        {
            if (pendingLeaderboardReportsLoaded)
                return;

            pendingLeaderboardReportsLoaded = true;
            pendingLeaderboardReports = new List<JczwLeaderboardPendingReport>();
            string json = PlayerPrefsManager.GetString(BuildPendingLeaderboardReportsKey(), string.Empty);
            if (string.IsNullOrEmpty(json))
                return;

            try
            {
                JczwLeaderboardPendingReportQueue saved = JsonUtility.FromJson<JczwLeaderboardPendingReportQueue>(json);
                if (saved == null || saved.items == null)
                    return;
                for (int i = 0; i < saved.items.Length; i++)
                {
                    if (IsValidPendingLeaderboardReport(saved.items[i]))
                        pendingLeaderboardReports.Add(saved.items[i]);
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[Leaderboard] 本地成绩队列解析失败，忽略损坏数据：" + exception.Message);
                SavePendingLeaderboardReports();
            }
        }

        private void SavePendingLeaderboardReport(JczwLeaderboardPendingReport pending)
        {
            EnsurePendingLeaderboardReportsLoaded();
            if (!IsValidPendingLeaderboardReport(pending))
            {
                Debug.LogWarning("[Leaderboard] 成绩参数无效，未写入本地队列。");
                return;
            }
            RemovePendingLeaderboardReportInMemory(pending.report_id);
            pendingLeaderboardReports.Add(pending);
            SavePendingLeaderboardReports();
        }

        private void RemovePendingLeaderboardReport(string reportId)
        {
            EnsurePendingLeaderboardReportsLoaded();
            if (RemovePendingLeaderboardReportInMemory(reportId))
                SavePendingLeaderboardReports();
        }

        private bool RemovePendingLeaderboardReportInMemory(string reportId)
        {
            for (int i = pendingLeaderboardReports.Count - 1; i >= 0; i--)
            {
                if (pendingLeaderboardReports[i] != null
                    && string.Equals(pendingLeaderboardReports[i].report_id, reportId, StringComparison.Ordinal))
                {
                    pendingLeaderboardReports.RemoveAt(i);
                    return true;
                }
            }
            return false;
        }

        private void SavePendingLeaderboardReports()
        {
            EnsurePendingLeaderboardReportsLoaded();
            var queue = new JczwLeaderboardPendingReportQueue
            {
                items = pendingLeaderboardReports.ToArray()
            };
            PlayerPrefsManager.SetString(BuildPendingLeaderboardReportsKey(), JsonUtility.ToJson(queue));
        }

        private JczwLeaderboardPendingReport FindNextPendingLeaderboardReport()
        {
            for (int i = 0; i < pendingLeaderboardReports.Count; i++)
            {
                JczwLeaderboardPendingReport pending = pendingLeaderboardReports[i];
                if (IsValidPendingLeaderboardReport(pending) && !pending.blocked)
                    return pending;
            }
            return null;
        }

        private JczwLeaderboardPendingReport FindPendingLeaderboardReport(string reportId)
        {
            for (int i = 0; i < pendingLeaderboardReports.Count; i++)
            {
                if (pendingLeaderboardReports[i] != null
                    && string.Equals(pendingLeaderboardReports[i].report_id, reportId, StringComparison.Ordinal))
                    return pendingLeaderboardReports[i];
            }
            return null;
        }

        private string BuildPendingLeaderboardReportsKey()
        {
            if (jczwClientConfig == null || jczwSession == null)
                return PendingLeaderboardReportsKeyPrefix;
            return PendingLeaderboardReportsKeyPrefix
                + "_" + jczwClientConfig.PlatformCode
                + "_" + jczwSession.project_id
                + "_" + jczwSession.user_id;
        }

        private static bool IsValidPendingLeaderboardReport(JczwLeaderboardPendingReport pending)
        {
            return pending != null
                && !string.IsNullOrEmpty(pending.report_id)
                && !string.IsNullOrEmpty(pending.board_code)
                && !string.IsNullOrEmpty(pending.period_key)
                && pending.config_version >= 0
                && pending.score >= 0
                && pending.score <= 2147483646;
        }

        private static bool IsRetryableLeaderboardError(JczwApiError error)
        {
            if (error == null)
                return true;
            return error.isNetworkError
                || (error.httpStatusCode >= 500 && error.httpStatusCode <= 599);
        }

        private static bool IsClosedOrChangedLeaderboardError(JczwApiError error)
        {
            if (error == null)
                return false;
            return string.Equals(error.businessStatus, "PERIOD_CLOSED", StringComparison.OrdinalIgnoreCase)
                || string.Equals(error.businessStatus, "CONFIG_CHANGED", StringComparison.OrdinalIgnoreCase);
        }

        private static JczwLeaderboardConfigData FindLeaderboardConfig(JczwLeaderboardConfigData[] configs, string boardCode)
        {
            if (configs == null || configs.Length == 0)
                return null;
            if (!string.IsNullOrEmpty(boardCode))
            {
                for (int i = 0; i < configs.Length; i++)
                {
                    if (configs[i] != null && string.Equals(configs[i].board_code, boardCode, StringComparison.Ordinal))
                        return configs[i];
                }
                return null;
            }
            return configs.Length == 1 ? configs[0] : null;
        }

        private static string CreateLeaderboardReportId()
        {
            return "score-" + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff") + "-" + Guid.NewGuid().ToString("N");
        }

        private static string CreateDailyOrderReportId(JczwLeaderboardConfigData board, int score)
        {
            return "daily-orders-" + SanitizeReportIdPart(board.board_code, 40)
                + "-" + SanitizeReportIdPart(board.period_key, 40)
                + "-" + board.config_version.ToString(System.Globalization.CultureInfo.InvariantCulture)
                + "-" + score.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        private static string SanitizeReportIdPart(string value, int maxLength)
        {
            if (string.IsNullOrEmpty(value))
                return "unknown";

            var result = new System.Text.StringBuilder(Math.Min(value.Length, maxLength));
            for (int i = 0; i < value.Length && result.Length < maxLength; i++)
            {
                char character = value[i];
                bool allowed = (character >= 'a' && character <= 'z')
                    || (character >= 'A' && character <= 'Z')
                    || (character >= '0' && character <= '9')
                    || character == '.' || character == '_' || character == ':' || character == '-';
                result.Append(allowed ? character : '-');
            }
            return result.Length == 0 ? "unknown" : result.ToString();
        }

        #endregion
    }
}
