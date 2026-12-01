# JCZW Unity 后端代码整理与接入说明

本文是当前 Unity 客户端 JCZW 后端链路的索引。业务代码只调用 `AdeSDK.Instance`，不要直接调用 `JczwApiClient`、平台 SDK 或拼接 JCZW URL。

## 1. 正式代码分层

| 层级 | 文件 | 职责 |
| --- | --- | --- |
| 业务门面 | `Assets/Ade_Framework/Runtime/SDK/AdeSDK.cs` | 初始化、登录、余额、云存档、成就任务和抖音绑定码的唯一业务入口 |
| 配置与平台 | `JczwClientConfig.cs`、`JczwPlatformSdkBridge.cs` | API 地址、项目 ID、平台枚举、抖音/微信一次性登录 code |
| HTTP 传输 | `JczwApiClient.cs` | UnityWebRequest、GET/POST/PUT、请求头、超时、HTTP/API 错误和 DTO 解析 |
| 登录会话 | `JczwAuthManager.cs`、`JczwSessionStore.cs`、`JczwModels.cs` | 平台登录换 JCZW 会话、`user/me`、券余额、会话缓存和 401 重新登录 |
| 成就契约 | `JczwGameEventContracts.cs` | 当前成就事件 DTO、领取状态、错误分类和 Pending 接口；文件名是历史命名 |
| 成就执行 | `JczwGameEventRewardManager.cs`、`JczwGameEventStore.cs`、`JczwDirectGameEventReporter.cs` | 任务领取、`client_event_id` 幂等、Pending 持久化、重试和余额结果；文件名是历史命名 |
| 礼品券领取 | `JczwClaimManager.cs`、`JczwDouyinClaimPanel.cs` | 抖音绑定码生成、校验、展示和复制 |
| 微信领取 | `JczwWechatClaimPanel.cs`、`JczwWechatMiniProgramBridge.cs` | 跳转目标微信小程序领取礼品券 |
| 支撑组件 | `JczwLog.cs`、`JczwPlatformClipboard.cs`、`JczwClaimUiAssets.cs`、`JczwBootstrap.cs` | 安全日志、剪贴板、UI 资源和可选场景初始化 |

`JczwBootstrap` 是独立项目可用的初始化组件；当前项目主流程由 `AdeSDK.Init` 调用 `InitializeJczw`，场景不需要挂载 `JczwBootstrap`。

## 2. 业务功能与调用方法

| 功能 | 调用方法或属性 | 说明 |
| --- | --- | --- |
| 初始化 | `AdeSDK.Instance.Init(Action)` | 启动平台 SDK、JCZW 登录和券余额校验 |
| 手动登录/重试 | `AdeSDK.Instance.OnLogin(Action<bool>)` | 成功回调表示 `IsJczwLoginReady` 可用 |
| 登录状态 | `IsJczwLoginReady`、`IsJczwLoginInProgress`、`CurrentJczwLoginState` | 用于控制登录、任务和领取按钮 |
| 登录事件 | `JczwLoginSucceeded`、`JczwLoginFailed`、`JczwLoginStateChanged` | UI 或业务订阅，不记录 token/code |
| 当前用户 | `JczwUserId`、`user_id` | 当前 JCZW 内部用户 ID，未登录时为 0/空 |
| 查询券余额 | `JczwCouponBalance`、`coupon_balance` | 平台确认的余额；需要主动校验时调用 `RefreshJczwCouponBalance` |
| 扣券并继续游戏事件 | `ConsumeJczwCoupon(eventKey, onConsumed, onFailure)` | 固定消耗一张平台券；仅成功回调中启动事件，失败保留编号供同一入口重试 |
| 扣券请求状态 | `IsJczwCouponConsumptionInProgress` | 请求及自动重试期间禁止重复点击 |
| 前端加兑换票 | `AddFrontendCoupons(amount, rewardId)` | 本地立即增加并保存；`rewardId` 可选，用于同一奖励去重。当前不做后端上报 |
| 兑换票栏余额 | `JczwDisplayedCouponBalance` | 平台确认余额加前端本地票，变化事件为 `JczwDisplayedCouponBalanceChanged` |
| 刷新券余额 | `RefreshJczwCouponBalance(Action<int>, Action<JczwApiError>)` | 对应 `GET /api/coupons/balance` |
| 获取玩家云存档 | `GetJczwUserData(Action<JczwUserDataSnapshot>, Action<JczwApiError>)` | 对应 `GET /api/game/user-data`；`data_json` 为完整 JSON 对象文本 |
| 生成云存档请求 ID | `CreateJczwUserDataRequestId()` | 每次逻辑保存生成一次；网络重试必须复用 |
| 完整保存玩家云存档 | `SaveJczwUserData(string baseRevision, int schemaVersion, string requestId, string dataJson, Action<JczwUserDataSaveResult>, Action<JczwApiError>)` | 对应 `PUT /api/game/user-data`；不是局部更新 |
| 获取可领取任务 | `GetJczwAvailableAchievementTasks(Action<JczwAvailableAchievementData>, Action<JczwApiError>)` | 对应 `GET /api/game/events/available` |
| 上报并领取任务 | `ClaimJczwAchievementTask(int taskId, Action<JczwAchievementClaimResult>, Action<JczwAchievementClaimError>)` | 对应 `POST /api/game/events` |
| 领取状态 | `IsJczwAchievementClaiming`、`CurrentJczwAchievementClaimState`、`JczwAchievementClaimStateChanged` | 防止重复点击并更新 UI |
| 恢复待重试任务 | `TryGetPendingJczwAchievementTask(out int taskId)` | 只用于网络中断/超时后的恢复 |
| 放弃待重试任务 | `DiscardPendingJczwAchievementTask()` | 仅在确认不再重试时调用 |
| 清理登录缓存 | `ClearJczwLoginData()` | 清理当前平台会话，下次业务调用会重新登录 |
| 抖音生成绑定码 | `CreateJczwDouyinBindCode(Action<JczwDouyinBindCodeData>, Action<JczwApiError>)` | 对应 `POST /api/game/douyin/bind-code`；仅 `Ade_TT` |

## 3. 成就任务标准流程

```csharp
using Ade_Framework;
using Ade_Framework.Jczw;

public void RefreshTasks()
{
    AdeSDK.Instance.GetJczwAvailableAchievementTasks(
        data => RenderTasks(data.events),
        error => ShowError(error == null ? "获取任务失败" : error.message));
}

public void ClaimTask(int taskId)
{
    AdeSDK sdk = AdeSDK.Instance;
    if (sdk.IsJczwAchievementClaiming)
    {
        return;
    }

    sdk.ClaimJczwAchievementTask(
        taskId,
        result =>
        {
            // 只使用成功响应里的奖励配置发放游戏内奖励。
            GrantGameRewards(result.Event.RewardID, result.Event.RewardCount);
            ShowCouponBalance(sdk.JczwCouponBalance);
            RefreshTasks();
        },
        error =>
        {
            if (error != null && error.state == JczwAchievementClaimState.TaskUnavailable)
            {
                RefreshTasks();
                return;
            }

            ShowError(error == null ? "领取失败" : error.message);
        });
}
```

`GetJczwAvailableAchievementTasks` 返回的 `events` 已经是当前周期可领取的任务。前端根据 `TargetValue` 和自己的游戏状态判断是否完成；成就模块不会主动读取云存档。成功领取后，后端发放 `CreditsUnm` 礼品券，`result.Event.RewardID/RewardCount` 由游戏自行发放其他奖励。

领取同一个 `TaskID` 时 SDK 会持久化并复用同一个 `client_event_id`。网络错误、超时或 5xx 进入 `RetryableError` 并保留 Pending；401 会重新平台登录后自动重试一次；`TASK_NOT_AVAILABLE`、`TASK_NOT_FOUND` 进入 `TaskUnavailable`，应刷新任务清单；幂等冲突或契约错误进入 `BlockingError`，需要排查配置或调用方。

### 3.1 扣券启动游戏事件

在实际游戏事件按钮上调用以下流程。`eventKey` 使用稳定的业务入口标识；若同一个入口对应不同关卡或不同对象，应把关卡或对象 ID 包含在标识中（最多 128 字符）。网络失败后再次点击同一入口会恢复原请求；成功后再次点击则生成全新的 `client_event_id`。

```csharp
public void OnCouponEventClicked()
{
    AdeSDK sdk = AdeSDK.Instance;
    if (sdk.IsJczwCouponConsumptionInProgress)
        return;

    sdk.ConsumeJczwCoupon(
        "your-game-event", // 替换为实际入口和对象的稳定标识。
        result =>
        {
            // 此时才启动小游戏事件；幂等回放也会到达这里。
            StartGameEvent();
        },
        error =>
        {
            bool insufficient = error != null && error.httpStatusCode == 409
                && error.businessStatus == "INSUFFICIENT_COUPON_BALANCE";
            GameManager.Instance.SetHint(insufficient
                ? "兑换票不足"
                : "扣券未完成，请稍后重试");
        });
}
```

SDK 使用当前登录会话的 `project_id/platform/user_id` 和 Bearer token，请求体仅包含这三个身份字段及 `client_event_id`，不传 `amount`。只有 HTTP 200、`code=0`、`data.status=CONSUMED` 且余额有效才调用 `onConsumed`。成功使用 `coupon_balance_current`，409 余额不足使用 `coupon_balance` 更新并保存平台余额，自动通知现有券栏。

扣券前按项目、平台、账号及 `eventKey` 将事件编号保存到本地；网络、超时和 5xx 会间隔 1 秒、2 秒自动重试，仍失败时保留编号供下次点击或重启后重试。401 强制重新登录一次并复用原编号；登录为不同账号时停止该请求，原账号的待重试记录保留。不要在失败回调中启动游戏事件或本地再减一次余额。

平台确认余额由本接口更新；现有本地奖励券仍单独存放，券栏沿用“平台确认余额 + 本地奖励券”的显示规则。消耗平台券以服务端余额为准，不用显示总额预判能否扣券。

## 4. 玩家云存档标准流程

云存档按当前 Bearer Token 中的项目、平台和用户隔离。业务不传 `project_id/platform/user_id`，只处理完整游戏数据和版本号：

```csharp
using System;
using Ade_Framework;
using Ade_Framework.Jczw;
using UnityEngine;

[Serializable]
public sealed class GameSaveData
{
    public int coins;
    public int unlockedLevel;
}

public void LoadCloudSave()
{
    AdeSDK.Instance.GetJczwUserData(
        snapshot =>
        {
            if (!snapshot.exists)
            {
                InitializeNewSave("0");
                return;
            }

            GameSaveData save = JsonUtility.FromJson<GameSaveData>(snapshot.data_json);
            ApplySave(save, snapshot.revision);
        },
        error => ShowError(error == null ? "获取云存档失败" : error.message));
}

public void SaveCloudData(GameSaveData save, string currentRevision)
{
    string requestId = AdeSDK.Instance.CreateJczwUserDataRequestId();
    string dataJson = JsonUtility.ToJson(save);

    AdeSDK.Instance.SaveJczwUserData(
        currentRevision,
        1,
        requestId,
        dataJson,
        result => StoreRevision(result.revision),
        error => HandleCloudSaveError(error));
}
```

首次保存使用 `baseRevision="0"`。之后必须使用最近一次 GET 或 PUT 成功返回的 `revision`。发生断网、超时或 502 且结果未知时，重试必须复用同一个 `requestId`、`baseRevision`、`schemaVersion` 和 `dataJson`；409 `USER_DATA_REVISION_CONFLICT` 时重新 GET，不能直接用 `error.currentRevision` 强行覆盖。`dataJson` 必须是 JSON 对象，规范化后最大 1 MiB。

## 5. 后端接口映射

| 接口 | SDK 内部实现 | 客户端用途 |
| --- | --- | --- |
| `POST /api/auth/platform-login` | `JczwAuthManager` + `JczwApiClient.PlatformLogin` | 用抖音/微信一次性 code 换 JCZW 会话 |
| `GET /api/user/me` | `JczwAuthManager` + `JczwApiClient.GetUserMe` | 校验当前会话和用户 |
| `GET /api/coupons/balance` | `JczwAuthManager` + `JczwApiClient.GetCouponBalance` | 读取礼品券余额 |
| `GET /api/game/user-data` | `AdeSDK.GetJczwUserData` | 获取当前玩家完整云存档及 revision |
| `GET /api/game/lottery/config` | `AdeSDK.GetJczwLotteryConfig` | 读取当前项目的抽奖配置，保留十进制概率和表格顺序；见 [抽奖配置接入](抽奖配置接入.md) |
| `PUT /api/game/user-data` | `AdeSDK.SaveJczwUserData` | 使用 base_revision 完整替换玩家云存档 |
| `GET /api/game/events/available` | `AdeSDK.GetJczwAvailableAchievementTasks` | 获取当前可领取成就任务 |
| `POST /api/game/events` | `AdeSDK.ClaimJczwAchievementTask` | 上报任务完成并领取 |
| `POST /api/game/douyin/bind-code` | `AdeSDK.CreateJczwDouyinBindCode` | 生成抖音兑换绑定码 |
| `GET /api/health` | `JczwApiClient.HealthCheck` | 仅用于后端健康检查，不作为业务领取入口 |

## 6. 项目配置在哪里填写

### 6.1 API 地址、项目 ID、超时

打开 **`Ade_Tools → 新游戏配置`**，填写当前游戏配置 SO 的 `backend.apiBaseUrl`、`backend.projectId`、`backend.requestTimeoutSeconds`。
版本号读取当前平台关联的 `AdeDataInfo.ClientVersionCode`；分享、订阅、推荐流和广告参数也通过该平台配置关联的 SO 管理。

固定加载入口是 `Assets/Ade_Framework/Resources/ScriptableObject/AdeGameConfigSettings.asset`，其 `activeGame` 指向当前游戏 / 环境配置。
`JczwClientConfig.CreateForCurrentBuild()` 与 `AdeSDK.InitializeJczw()` 统一读取 `AdeGameConfigManager`，不再通过修改代码常量切换新游戏。
配置切换后重新进入 Play 或重新打包；接口协议路径仍在 `JczwApiConstants` 中维护。

前端、平台后台、后端的完整责任表见 [新游戏配置指南](../新游戏配置指南.md)。

### 6.2 抖音/微信平台

平台由编译宏决定，不能在运行时随意切换：

| 平台 | 宏 | 后端值 |
| --- | --- | --- |
| 抖音小游戏 | `Ade_TT` | `DOUYIN` |
| 微信小游戏 | `Ade_WX` | `WECHAT` |

推荐在 Unity 菜单 `Ade_Tools/Ade 控制台` 或 `Ade_Tools/宏 编辑器` 中选择平台预设。对应编辑器代码位于 `Assets/Ade_Framework/Editor/AdeConsoleWindow.cs` 和 `DefineSymbolEditor.cs`。`Ade_TT` 与 `Ade_WX` 不能同时启用；正式构建不要启用 `Ade_Debug`，否则不会调用真实平台登录。

`Assets/Editor/StarkBuilderSetting.asset` 是构建输出、AppID 和 WebGL 参数配置，不是 JCZW API 地址或项目 ID 的主配置文件。

### 6.3 可选的场景配置

`JczwBootstrap.cs` 仅用于不经过 `AdeSDK` 的独立初始化场景，也读取同一个游戏配置 SO，不再维护一套场景参数。当前项目标准入口是 `AdeSDK.Instance.Init`，不要同时挂载两种入口。

## 7. 日志与安全

`JczwLog` 日志可以按 `[JCZW]` 过滤，记录平台、接口路径、HTTP/API 状态和不敏感的状态；不会输出一次性登录 code、Bearer token、完整响应或绑定码。需要关闭时设置 `JczwLog.Enabled = false`。

客户端不提交奖励数量、完成进度、任务类型或时间戳。`RewardID`、`RewardCount` 必须以成功响应为准，游戏发放非券奖励时应使用 `client_event_id` 做本地幂等。

云存档可以保存由游戏客户端负责的进度、游戏币、签到和装备等项目数据，但不能保存礼品券余额、兑换订单、库存或其他服务端权威数据。日志不得输出完整 `data_json`。

## 8. 已删除的测试代码

- 删除 `JczwAchievementTaskTestDisplay.cs` 及其 `.meta`，包括“刷新任务”和“模拟完成第一个任务”测试 UI。
- 删除 `JczwGameEventTestButton.cs` 及其 `.meta`，该文件原为旧游戏事件联调按钮。
- 删除 `JczwUserDataTestPanel.cs` 及其 `.meta`，不再自动创建“上传 +1”和“拉取”云存档测试 UI。
- 清理 `SampleScene.unity` 中对应的测试按钮、文本、Canvas 和脚本挂载。
- `EditorMockPlatformSdkBridge` 保留为 Unity Editor 的平台适配器，不会进入正式构建，也不是运行时测试 UI。

## 9. 抖音好友邀请与普通分享共用 UI（已实现）

### 9.1 分享及奖励流程

现有按钮继续调用 `AdeSDK.Instance.OnShare()`，无需传入邀请参数。打开 `ShareUI` 时预取邀请 token 和统计；点击分享优先使用 60 秒内的内存缓存，否则最多等待 3 秒获取参数。成功时把后端的 `query` 原样传给 `TT.ShareAppMessage`。接口失败、等待超时或 `revoked=true` 时继续普通分享，并显示邀请暂不可用或已关闭的提示。超时后的接口响应只更新缓存，不会再次弹出分享。

平台成功回调只调用一次 `GameManager.RecordShareSuccess()`；取消、失败、120 秒内没有确认结果、重复或迟到的旧回调均不会额外累计。邀请人数只来自 `GET /api/invite/stats`，分享成功不能直接增加人数。

| 任务 ID | 任务类型 | 进度来源 |
| --- | --- | --- |
| `805001～805003` | 沿用服务端配置的周期 | 对应周期内平台确认成功的普通分享次数 |
| `807001～807003` | `achievement`，永久成就 | 服务端成功邀请人数；当前目标分别为 1、2、3 人 |

`TaskType` 表示领取周期，不新增 `Invite` 或 `DouyinInvite` 类型。共用领取按钮优先显示可领取的档位，同为可领取时优先普通分享；没有可领取档位时显示下一个未领取目标。普通分享和邀请奖励分别点击领取，均使用已有成就上报、服务端奖励响应及本地 `client_event_id` 幂等发奖链路。

所有通过 `ClaimJczwAchievementTask` 发起的 `807001～807003` 领取，都会重新读取服务端任务目标及邀请统计，再决定是否上报，不能靠旧 UI 数值直接发奖。

### 9.2 被邀请人登录

`InitBack()` 在配置加载可能触发登录之前读取 `TT.GetLaunchOptionsSync().Query`。热启动使用本次 `OnShow` 回调中的 `query`；当前 TT SDK 的回调类型为 `Dictionary<string, object>`，兼容嵌套字典及 SDK `JsonData` 对象。

捕获 `invite_token` 后通过新平台 code 调用 `/api/auth/platform-login`，即使已有缓存登录也要执行。登录过程中才收到邀请参数时，在结束登录前补做一次带参数登录。登录或后续用户/余额校验失败时保留原邀请，重试使用新 code；成功后清理待提交参数。一轮重试保留首个邀请来源，不被后来的分享替换。

`JczwInviteStatus` 暴露后端的 `BOUND`、`ALREADY_BOUND`、`HAS_CLOUD_SAVE`、`INVALID_TOKEN` 等结果。是否可绑定由服务端根据玩法云存档判断，不使用 `is_new_user` 判断。客户端不提交邀请人 ID，不解析、不记录、不持久化邀请 token。

### 9.3 UI 调整位置

主文件为 `分享/ShareUI.cs`、`分享/ShareRewardRules.cs`；分享和邀请 SDK 实现在 `Ads/AdeSDK_Share.cs`、`Ads/AdeSDK_Invite.cs`。

现有预制体可继续使用 `GoBut`、`LingQuBut`、`TitleText`、`ValueText` 和奖励容器 `G`。新增的 `InviteCountText` 为可选 `TMP_Text`：不绑定时把成功邀请人数追加到 `ValueText`；需要独立显示时，在预制体添加文本并绑定该字段即可。普通任务及邀请成就列表也读取同一份服务端统计。

| SDK 接口或状态 | 用途 |
| --- | --- |
| `GetJczwInviteToken(success, failure)` | 获取可分享的邀请参数；并发调用共用请求 |
| `GetJczwInviteStats(success, failure)` | 刷新人数；成功回调为 `int` |
| `HasJczwInviteStats` / `LastJczwInviteStatsError` | 区分真实 0 人、未加载、查询失败 |
| `JczwSuccessfulInviteCount` / `JczwInviteStatsChanged` | 展示进度、订阅刷新 |
| `RevokeJczwInviteToken(success, failure)` | 玩家主动关闭邀请；当前共用窗口不展示撤销按钮 |

登录成功、打开分享或成就窗口、回到前台及分享成功后刷新人数。邀请接口遇到 401 最多重新登录并重试一次；切换账号后丢弃旧账号缓存及迟到响应。撤销操作会立即使旧缓存失效，进行中的旧请求不能恢复已撤销的分享参数。

### 9.4 邀请元数据与云存档并发

客户端仍只上传玩法字段，服务端负责保留邀请元数据。`GameDateConfig` 保存最近成功读写的玩法指纹；遇到 `USER_DATA_REVISION_CONFLICT` 时持有保存锁并 GET 最新快照，仅在玩法和 schema 均未变化时用新 revision 自动重试一次，期间的本地修改继续排队。

比较只忽略文档定义的顶层邀请字段；未知字段、嵌套玩法字段仍参与比较。远端玩法有变化、基线不可验证或再次冲突时，设置 `HasCloudSaveConflict=true` 并暂停云写入，本地存档继续保存。明确重新加载云档后才恢复；加载遵循现有“云端覆盖本地”规则，不能自动无条件覆盖另一台设备的玩法进度。网络错误导致结果未知时，下一次保存先复用原 `request_id`、`base_revision` 和完整请求数据重试。

### 9.5 验证与真机联调

在项目根目录运行：

```powershell
dotnet run --project tests/InviteRegression/InviteRegression.csproj
powershell -ExecutionPolicy Bypass -File tests/InviteRegression/VerifyBuild.ps1 -Mode Editor
powershell -ExecutionPolicy Bypass -File tests/InviteRegression/VerifyBuild.ps1 -Mode Douyin
```

回归程序链接生产分享、邀请和云存档源文件，使用可控时钟及 HTTP/平台替身验证边界行为，不调用线上接口、不发放真实奖励。编译脚本只在临时目录生成附加构建配置，覆盖 Unity 显式源文件清单，抖音检查移除 `UNITY_EDITOR*`、`Ade_Debug`，不会修改正式项目宏。

2026-09-14 已通过编辑器及抖音正式 C# 分支编译、自动回归。当前工作区缺少 `Assets/WX-WASM-SDK-V2`，微信完整构建尚未验证；自动回归已覆盖非邀请模式下的普通分享任务选择。

发布前仍需抖音真机双账号验证：A 分享后普通次数只加 1；无玩法云档的 B 从分享冷启动及热启动均能归因；A 返回窗口后人数更新并分别领取奖励。补测 B 登录断网重试、重复进入、已有云档、自己邀请自己、无效 token，以及测试账号撤销后普通分享继续可用。真机平台回调、真实登录及线上奖励账务不由上述替身测试替代。

## 10. 抖音昵称上传与后台排查

所有启动来源都从 `InitBack()` 调用 `StartJczwStartupLogin()`，先捕获可选邀请参数，再获取昵称并登录，之后才加载业务配置。普通启动不需要 `invite_token`；即使会话已经就绪，也不能跳过本次运行首次昵称获取。

首次昵称上传链路为直接调用 `TT.Authorize("scope.userInfo", ...)` → 授权成功后 `TT.GetUserInfo` 读取 `nickName` → 清洗昵称 → `/api/auth/platform-login` 的 `nickname` 字段。已授权用户由平台直接返回成功，不会重复弹窗。服务端 `PlatformLoginService` 将非空昵称保存到 `douyin_user.nickname`，后台用户表和云存档用户列表读取该字段；平台登录 code 本身不携带可供该后端直接读取的昵称。

2026-09-14 修复：带 `invite_token` 时曾直接进入新 code 登录，跳过昵称读取。现在只有调用方已提供授权昵称时才跳过读取；邀请来源也会先读取昵称（最多等待 3 秒），再同时提交 `nickname` 与 `invite_token`。昵称读取超时不阻塞登录，迟到的非空昵称通过新的平台 code 补同步。

开发者工具实测发现 `getSetting` 成功返回 `authSetting: {}` 时，当前 SDK 的 `TT.GetUserInfoAuth` 会报告 `invalid json`，原流程因此用空昵称继续缓存登录，根本没有执行主动授权。已移除首次申请前的这一检查；首次启动直接调用 `TT.Authorize`，不会再被该解析问题挡住。同次运行后续刷新才检查已授权状态，拒绝后不反复申请。

主动授权无需额外绑定 UI 按钮。同次运行最多主动申请一次，重复启动回调或并发登录共用进行中的读取/授权。用户拒绝、平台接口失败，或者处于 `UNITY_EDITOR` / `Ade_Debug` 时使用空昵称继续登录。若授权弹窗超过 3 秒未完成，后端登录先继续；用户随后同意时补一次带昵称的新 code 登录，不丢失邀请参数。平台是否展示弹窗以 SDK 的实际授权状态和运行环境为准，开发者工具及真机均需验收。

开发者工具可按以下不含昵称明文的日志排查：

| 日志 | 含义 |
| --- | --- |
| `STARTUP_NICKNAME_BEGIN` | 已进入所有启动来源共用的昵称获取入口 |
| `NICKNAME_AUTHORIZED ... value=False` | 本次运行后续刷新时仍未授权，不再次自动申请 |
| `NICKNAME_AUTH_REQUEST ... scope=scope.userInfo` | 已调用平台主动授权接口 |
| `NICKNAME_AUTH_GRANTED` | 授权成功，接下来读取昵称 |
| `NICKNAME_AUTH_REQUEST_FAIL` / `NICKNAME_AUTH_REQUEST_EXCEPTION` | 拒绝或平台调用失败，空昵称继续登录 |
| `NICKNAME_AUTH_REQUEST_SKIPPED ... reason=ALREADY_REQUESTED` | 本次运行已经申请过，避免重试反复弹窗 |
| `NICKNAME_READ_FAIL` / `NICKNAME_AUTH_CHECK_FAIL` | 平台读取或检查授权失败 |
| `NICKNAME_RESULT ... present=True length=N` | SDK 成功取得非空昵称 |
| `NICKNAME_READY ... present=True length=N` | 昵称已进入登录流程 |
| `LOGIN_PAYLOAD ... nicknamePresent=True nicknameLength=N invitePresent=...` | 实际准备发送的登录请求包含昵称 |
| `NICKNAME_LOOKUP_TIMEOUT` / `NICKNAME_LATE_CALLBACK` | 读取超过等待时间，检查后续是否补发登录 |

如果 `nicknamePresent=True` 且登录接口成功，继续用响应 `user_id` 核对后台抖音用户记录、请求 API 地址及部署版本；空昵称请求不会擦除服务端已有昵称。若没有这些新日志，先从 Unity 重新构建到开发者工具使用的目录，单独点击开发者工具“编译”不会更新 Unity C# 代码。

登录回归：`dotnet run --project tests/LoginRegression/LoginRegression.csproj`。该程序直接链接 `AdeSDK_Jczw`、`AdeSDK_Invite` 和抖音昵称读取器，模拟授权结果、延迟、缓存及认证回调；已覆盖无邀请参数的普通启动、`invalid json` 检查失败不会挡住首次申请、已就绪会话仍获取昵称、重复启动合并、主动授权成功/拒绝/迟到、平台异常、冷/热启动带昵称、缓存会话带邀请、超时补同步、失败重试和日志不泄露昵称等 17 项场景。平台真实授权弹窗、HTTP 传输和线上数据库仍需联调确认。
