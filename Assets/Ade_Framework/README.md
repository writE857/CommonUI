# Ade_Framework 运营模板

本框架从《让我晃晃》提取，面向后续 Unity 项目复用。当前仓库统一维护框架源码、资源、示例和导出工具，自有内容集中在 `Assets/Ade_Framework`。

## 目录约定

以下路径均相对于 `Assets/Ade_Framework`：

| 目录 | 内容 |
| --- | --- |
| `Runtime` | 核心、SDK、后端接口、运营功能、公共 UI、数据和游戏接入服务 |
| `Editor` | 控制台、配置工具、资源扫描器、代码生成器、示例生成器和导出器 |
| `Resources` | 按原相对路径动态加载的预制体与固定配置入口 |
| `Config` | 每个游戏 / 环境的配置实例，新建配置默认保存在此 |
| `Art` | 图片、字体、动画及 `Recovered` 恢复素材 |
| `Plugins` | 自有 WebGL 插件和 LitJson |
| `Samples` | 示例场景、`Scripts` 和示例 `Resources`；`Legacy` 旧场景不参与构建或导出 |
| `Documentation` | 新游戏配置指南、Jczw 协议与 `Dependencies/manifest.fragment.json` |

ByteGame SDK、TextMesh Pro、WebGLTemplates 和 `Assets/Editor/StarkBuilderSetting.asset` 保留原安装路径；微信 SDK 按平台约定另行安装。`Packages`、`ProjectSettings` 和导出目录 `Exports` 位于 Unity 工程根目录。

## 导入与启动

1. 使用 Unity 2022.3.62f3。先通过 Package Manager 安装 TextMeshPro 3.0.7、Unity UI 1.0.0、Post Processing 3.5.4，再导入 `Ade_Framework.unitypackage`。
2. 打开 `Assets/Ade_Framework/Samples/AdeFrameworkSample.unity`，进入 Play 模式查看运营入口。示例启动 `AdeSDK`，场景直接带有可编辑的 UGUI 测试菜单 `Assets/Ade_Framework/Samples/Resources/AdeFrameworkSampleUI.prefab`，使用 1080×1920 CanvasScaler、安全区、滚动和直接引用的 `simhei` 中文字体；不包含本游戏的棋盘、订单或教程。
3. 无平台宏时用于本地界面预览，不提供真实登录或奖励。抖音使用 `Ade_TT`，包内带当前项目的 ByteGame SDK；微信使用 `Ade_WX`，须先安装匹配的微信小游戏 SDK。其他平台分支仅保留原代码，需自行安装对应 SDK。
4. 新项目使用 **`Ade_Tools → 新游戏配置`** 创建并启用空白游戏配置，填写后端地址、项目 ID 和各平台参数。抖音使用 `TTDataInfo` / `TTAdsData`，新建文件名为 `TT_{stem}_Content` / `TT_{stem}_Ads`；微信继续使用独立的 `AdeDataInfo` / `AdsData`。`TT` 表示抖音专用配置，继承共用基类；`Ade` 保留作者及共用框架命名。固定加载入口为 `Resources/ScriptableObject/AdeGameConfigSettings.asset`；抖音 AppID 可从该工具同步到 SDK 构建设置，微信需在对应 SDK 中设置。现有迁移配置保留原项目参数，新游戏应创建自己的配置。

打开功能面板后，测试菜单自动收起，仅保留底部“展开测试菜单”；原功能栏默认隐藏，可点击“显示原运营入口”查看。空场景挂载 `AdeFrameworkSampleBootstrap` 也会从 Resources 自动实例化此预制体。菜单 **`Ade_Tools/框架维护/重建UGUI测试界面`** 可重建默认预制体和示例场景；重建会覆盖默认预制体的编辑，请先另存自定义版本。

Demo 提供刷新服务端票数、读取当前票数、按 TaskID 领取已完成任务奖励，以及读取当前账号云文档的按钮。任务领取前检查最新任务配置和完成进度；签到与排行奖励使用专用面板。云文档以只读分页方式显示版本、更新时间和 JSON 正文，尚无存档时明确提示。后端操作需要真实平台登录。

“获取抽奖配置”每次读取当前 Token 所属项目的配置，分页显示项目、条数、概率合计及每条奖励；未上传时提示暂未配置。框架入口为 `AdeSDK.Instance.GetJczwLotteryConfig(onSuccess, onFailure)`，自动沿用平台登录，401 时重新登录并重试一次。返回的 `JczwLotteryConfigData` / `JczwLotteryConfigItem` 保留后端字段大小写、条目顺序、奖励数组及 `CreditsUnm` 拼写，概率为 `decimal`，不要求合计等于 1。错误中的 `businessStatus` 对应服务端 `error_code`。详见 [抽奖配置接入](Documentation/Jczw/抽奖配置接入.md)。

**`Ade_Tools/Ade 控制台`** 也可选择当前游戏、创建空白配置，编辑公共后端、所选 TT/WX 的 AppID / 小程序及 TT 排行榜，检查配置、同步 TT AppID、补齐缺失 SO。顶部“编辑配置平台”（跟随已应用宏 / TT / WX）只切换编辑对象；发布平台仍需在下方宏面板应用。版本、分享、订阅、推荐流及广告修改后点击“应用参数”，公共后端和游戏配置字段直接保存。窄窗口单列，宽窗口双列。

前端、平台后台、后端需要准备的信息与接入顺序见 [新游戏配置指南](Documentation/新游戏配置指南.md)。Package Manager 依赖见 [依赖声明](Documentation/Dependencies/manifest.fragment.json)。使用 **`Ade_Tools → 框架维护 → 导出框架包`**，默认导出到工程根目录的 `Exports/Ade_Framework.unitypackage`。

## 包含的模块

| 模块 | 代码/资源位置 |
|---|---|
| 分享、邀请 | `Ade_Framework/Runtime/Features/分享`、`AdeSDK_Share`、`AdeSDK_Invite`、`ShareUI` |
| 普通订阅、推荐流订阅有奖 | `Ade_Framework/Runtime/Features/订阅`、`Ade_Framework/Runtime/Features/数据流-订阅有奖`、`FeedUI` |
| 侧边栏、添加桌面、客服 | 对应的 `Ade_Framework/Runtime/Features` 子目录及 SDK 分支 |
| 积分兑换、绑定、兑换商城 | `Ade_Framework/Runtime/Features/积分兑换`、`IntegralGuideEntry`、`IntegralGuideRemainTip`、`IntegralGuideUI`；包括余额、绑定、链接获取/复制及小程序跳转 |
| 排行榜与榜单奖励 | `Ade_Framework/Runtime/Features/排行榜`、`AdeSDK_Leaderboard` |
| 固定任务/成就模板 | `Ade_Framework/Runtime/Features/Tasks`、当前 `AchievementUI` 预制体，保留 8 开头运营任务 |
| 抽奖配置读取 | `AdeSDK_Lottery`、`JczwApiClient_Lottery`、`JczwLotteryConfig`；仅获取配置 |
| 七日签到模板 | `Ade_Framework/Runtime/Features/SignIn`，保留 7 开头任务、免费领取与广告补签 |
| 公共能力 | 资源、配置、计时、对象池、UI、广告、音频管理、JCZW 登录/任务/领券接口 |
| 钱包与奖励动画 | `FrontendCouponWallet`、`CreditsUnm`、`CoinFlyEffect` 等原有资源 |

固定任务的 8／9／7 指 **TaskID 的十进制首位**。具体目标、文案、奖励与领取状态继续读取后端，包内不放一份新的奖励表。9 类沿用当前 `900001–900999 + Daily` 的排行榜奖励规则。

## 新项目需要接入的代码

统一入口位于 `Ade_Framework/Runtime/Integration`：

- `AdeOperationsServices`：接入提示、游戏内奖励、奖励图标、进度和榜单分数；登记 `CoinTarget`／`TicketTarget`，作为原奖励动画落点。
- `AdeOperationsState`：保存分享计数和签到日期，按北京日期与周一分周。新项目可接入自己的存档；不携带旧游戏完整存档。
- `AdeFrameworkSampleBootstrap`：位于 `Samples/Scripts` 的最小启动与运营入口示例，正式项目可用自己的启动流程替代。

后端积分/兑换券由原 SDK 按响应更新。金币、道具等游戏内奖励必须由新项目实现幂等发放；请按服务的回调契约处理，不要再次本地增加后端已记账的积分。未接入本地奖励处理时，服务保留待处理结果并反馈失败，不能把“领取成功”当作已完成本地发奖。

```csharp
var services = Ade_Framework.Integration.AdeOperationsServices.Instance;
services.Initialize();
services.HintHandler = message => ShowYourHint(message);
services.RewardSpriteProvider = rewardId => FindYourRewardIcon(rewardId);
// 返回 -1 表示使用模板内置运营进度，避免覆盖分享、邀请、绑定等默认逻辑。
services.AchievementProgressProvider = taskId => -1;
services.LeaderboardScoreProvider = () => ReadYourSavedScore();
services.LocalRewardHandler = grant => ApplyAndSaveOnce(
    grant.EventId, grant.RewardIds, grant.RewardCounts);
services.CoinTarget = yourCoinTarget;
services.TicketTarget = yourTicketTarget;
services.RetryPendingRewards();
```

上面的项目函数是需要你实现的接入位置。`ApplyAndSaveOnce` 必须把全部本地奖励与 EventId 去重记录放在同一持久化事务中；成功才返回 true。可通过 `ConfigureRewardStorage(IAdeOperationRewardStore)` 和 `AdeOperationsState.ConfigureStorage(IAdeOperationsStateStore)` 接入自己的存档。

## 资源保留与排除

公共画布、运营面板预制体、广告配置、音频配置、钱包本体与奖励动画本体保持原文件内容、GUID 和序列化参数。只在调用边界移除当前游戏依赖。因源项目已有少数缺失素材，导出副本会从仓库历史恢复对应原 GUID 素材，避免修改预制体来消除缺失。

所有音频文件（含 BGM）均不导出，音频管理代码和 AudioData 仍在。原配置中的 AudioClip 可显示 Missing，换上新项目素材即可。

`Resources/SidebarRebuilt/侧边栏入口.prefab` 基础资源在源项目中已有一个丢失的旧字体。当前使用的 `SidebarUI.prefab` 对该字段覆盖为有效中文字体，已单独验证；基础资源按原文件保留，直接单独使用它时需要自行指定字体。

免广告券 NoAdTicket 三个脚本及激励广告短路分支已从导出副本删除；服务器兑换券和本地兑换票钱包保留。旧 StoreUI／Commodity／StoreConfirmPurchase、旧奖杯墙、当前游戏玩法和玩家数据不在导出范围内。

资源路径表和生成常量保留原配置，可能含未导出游戏/音频的旧名称。只调用本包实际带入的资源；新项目增加内容后可按原框架工具重新维护路径表。

## 验证边界

外部交付目录的 `reports` 保存实际编译、预制体、GUID、哈希与包内容检查结果。界面检查不代表抖音/微信真机、真实广告、后端绑定和领奖已经通过线上验收。新项目完成账号和平台参数配置后，仍需针对自身环境验证这些流程。
