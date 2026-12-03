# CommonUI Framework — 设计规格

## 1. 目标与来源

本框架从 `D:/UGit/Rent_Pool` 的现有 UI 体系抽取重写，目标是把「框架」与「游戏业务」彻底分开。

> 严格复刻说明：本工程已整套拷入 Rent_Pool 的 `Assets`（含 `Ade_Framework`、原版 UI 预制体与全部脚本），`Demo.unity` 与原项目 `MainMenu.unity` 完全一致。下表描述的是 `Assets/CommonUIFramework/` 下的**通用框架层**，用于新增窗口；严格复刻场景仍由原项目脚本驱动，以保证功能与排版完全一致。

| 现有项目的问题 | 本框架的对应做法 |
| --- | --- |
| `CommonUIRoot.Actions.cs` 单文件 1700+ 行集中注册所有按钮 | 每个窗口子类自带公开方法，按钮事件在预制体 Inspector 里序列化绑定 |
| Ade 侧 `GlobalCanvas.FindUI<T>(string)` 用字符串 + `Resources.Load` 反射查找 | `UIWindowCatalog` 清单（ScriptableObject）可视化维护 key → prefab |
| `UIBase` 与 `CommonUIRoot` 两套生命周期并存 | 统一 `UIWindow` 生命周期：`Prepare → OnOpen → OnRefresh → OnClose` |
| 页面/弹窗层级靠 `SetAsLastSibling` 和运行时补容器 | 每个窗口自带 Canvas，按 `UILayer` 设 sortingOrder，父子层级固定 |
| 列表、Toast、弹窗结构各自手写 | `UIListView`（数据驱动行）+ `ToastWindow` + 统一弹窗预制体结构 |
| 排版大量在 `UILayoutFactory` 运行时拼装 | 排版全部写进预制体；编辑器脚本按 1080×1920 基准生成，改版只改预制体 |

## 2. 目录结构

```
D:/UGit/CommonUIFramework/
├── Assets/CommonUIFramework/
│   ├── Runtime/
│   │   ├── Core/          UIWindow / UIManager / UIWindowCatalog / UILayer / UIEase
│   │   ├── Components/    UIButtonBinding / UIToggleBinding / UISafeArea / UIListView / UIListItem
│   │   │                  UIPunchScale / UISpriteAnimation / MiniGameNavBarGuide（抖音导航栏辅助线）
│   │   ├── Resources/     UIWindowCatalog.asset（运行时 Resources.Load 得到）
│   │   └── Samples/       Scripts（各窗口控制器）/ Prefabs（一窗一预制体）/ Scenes
│   └── Editor/            UIFrameworkBuilder（一键重建全部预制体/场景）
├── ProjectSettings/ProjectVersion.txt   (2022.3.62f2)
└── Packages/manifest.json
```

## 3. 核心约定

### 3.1 一个窗口 = 一个预制体 = 一个 `UIWindow` 子类

- 预制体根节点挂：`Canvas`（Overlay，overrideSorting）、`CanvasScaler`（1080×1920，宽度匹配）、`GraphicRaycaster`、`CanvasGroup`、`UIWindow` 子类。
- 根节点下固定两层：`SafeArea`（`UISafeArea` 贴合安全区）→ `Panel`（窗口内容，动画只缩放这一层）。
- 弹窗类窗口在 `SafeArea` 下额外放一个全屏 `Backdrop`（按钮）→ 绑定到窗口的关闭方法。
- 每个窗口在 `UIWindowCatalog` 里有唯一 key；建议 key 与类名一致。

### 3.2 事件绑定（不使用 UI.Action）

- 按钮：预制体上的 `UIButtonBinding.Click`（UnityEvent）添加持久监听，目标为本窗口的 `public void` 方法。
- 开关：`UIToggleBinding.ValueChanged`（UnityEvent<bool>）绑定到 `public void Xxx(bool)`。
- 列表行：`UIListItem.RaiseClick()` 由行预制体的按钮绑定，`UIListView.ItemClicked` 由所属窗口在自身脚本里订阅。
- 列表布局：`UIListView` 一个组件两种模式 —— `columns = 1` 竖排（行横向撑满 content），`columns > 1` 网格
  （格子宽度取 `itemWidth`，整体在 content 里居中）。任务 / 排行用竖排，图鉴用 4 列网格，同一套组件。
- 行内按钮的着色一律改 `Button.colors`（ColorBlock），不要直接改 `Image.color`：底图颜色会被 Selectable 的状态刷新覆盖，
  而 CanvasRenderer 的色调是**乘**在 `Graphic.color` 上的，两者混用会得到比预期深一档的颜色。
- 点击音：订阅静态事件 `UIButtonBinding.Clicked`，框架不依赖任何具体音频管理器。

### 3.3 生命周期

| 方法 | 调用时机 | 用途 |
| --- | --- | --- |
| `OnInit()` | 实例化后一次 | 订阅事件、准备静态数据 |
| `OnOpen(object payload)` | 每次打开 | 用 payload 填充界面 |
| `OnRefresh()` | `Refresh()` | 数据变化后重绘 |
| `OnClose()` | 关闭前 | 取消协程/事件 |

`UIManager.Open(key, payload)` / `Close(key)` / `Back()` / `CloseAll()` 是唯一入口。`Page` 层可设 `exclusive`，打开时自动关掉同层其它页面；`Dialog` / `System` 层进入弹窗栈，支持返回键关闭。

### 3.4 场景即事实来源（场景里只有 UI）

示例场景 `FrameworkDemo.unity` 的根节点只有三个：`Main Camera` / `SceneUI` / `EventSystem`。没有任何启动脚本、管理器或桥接对象。

- `SceneUI` 下烘焙了 `HudWindow` 与 `MainMenuWindow` 的预制体实例。**场景里勾着 active 的窗口就是开机显示**，取消勾选就是开机默认关闭 —— 直接改场景即可，所见即所得。
- `UIManager` 不摆在场景里：`[RuntimeInitializeOnLoadMethod(AfterSceneLoad)]` 进场景后自己补一个并接管烘焙窗口；若你手动摆了一个，它会复用而不是多建。
- `UIWindowCatalog.asset` 放在 `Assets/CommonUIFramework/Resources/` 下，`UIManager` 自己 `Resources.Load` 到，按需弹出的窗口（设置 / 资源 / 确认 / 列表 / 结算 / Toast）由它实例化。
- 两个生命周期入口：`Prepare()` 给运行时实例化用（一律先隐藏）；`AdoptFromScene()` 给场景烘焙实例用（按 active 决定开关，不做淡入）。
- 与 Ade 的接线走 `DemoIntegralLauncher`（静态类 + `RuntimeInitializeOnLoadMethod`），也不占场景节点；Ade 的 `ResourcesManager.Init()` 延迟到第一次真的开面板时才调用。

`SceneUI` 节点下烘焙了 HUD 与主菜单实例，打开场景即可见。

### 3.5 与 Ade 的接线（运营入口）

主界面左列四个运营入口**不绑 `UIButtonBinding`**，而是直接挂 `Ade_Framework/Runtime/Features` 里的原版按钮脚本，和 `Rent_Pool` 的 `MainPage` 一一对应：

| 节点 | Ade 脚本 | 点击效果 |
| --- | --- | --- |
| `EntryShare` | `ShareBut` | `GlobalCanvas.OpenUI(ShareUI)` |
| `EntryShop` | `IntegralGuideBut` | `IntegralGuidePlane.Instance.Show()`（积分商城） |
| `EntrySubscribe` | `FeedBut` | `FeedPlane`（订阅有奖） |
| `EntryReward` | `SidebarBut` | `SidebarPlane`（侧边栏奖励） |

- 这些脚本自己在 `Start` 里 `onClick.AddListener`，所以框架侧**不能再绑持久监听**，否则一次点击触发两遍。`UIFrameworkBuilder.MountAdeEntry` 负责挂载。
- Ade 的 UI 面板 prefab 各自带独立根 Canvas（`sortingOrder` 9999），`GlobalCanvas` 不再建容器节点，所以不会被 CommonUI 的 `Page(10) / Hud(15)` 盖住；`IntegralGuideUI` 自己在代码里设 `overrideSorting + 10000`。
- `AdeSampleBootstrap`（示例侧静态钩子，`RuntimeInitializeOnLoadMethod(BeforeSceneLoad)`）负责调一次 `AdeSDK.Instance.Init(...)`，把 `ResourcesManager / ConfigManager / GlobalCanvas` 这些单例拉起来 —— 正式项目里这一步由 `GameBootstrap` 做，接入时删掉这个类即可（已初始化时它会自动跳过）。
- 注意：`ProjectSettings` 里 `Ade_TT` 只在 **WebGL** 平台定义。编辑器（Standalone）下 `FeedBut` 和 `SidebarBut` 会把自己 `SetActive(false)`，也就是「订阅有奖」「入口有奖」两个入口在 Play 模式下不显示 —— 这和 `Rent_Pool` 在编辑器里的表现一致，不是 bug；要看它们得切 WebGL 平台或加 `Ade_Debug` 宏。

## 4. 排版规范（最高优先级）

- 设计分辨率 **1080 × 1920**，`CanvasScaler` 宽度匹配（`matchWidthOrHeight = 0`），与 Rent_Pool 现有项目一致。
- 所有位置/尺寸以参考像素写死在预制体里，禁止运行时用代码拼 UI。
- 顶部 HUD 高度 **150**（与 `UILayoutFactory.HudHeight` 对齐）。
- **顶栏必须让开抖音胶囊按钮**：胶囊底边 = `capsuleTopOffset 139 + capsuleSize.y 92 = 231` 设计像素。`HudWindow` 的 `UISafeArea.editorTopReserve` 填 **231** —— 编辑器 / 桌面没有宿主安全区信息时按这个值让位，小游戏宿主下胶囊底边已经折算进宿主安全区，会自动跳过，不会重复让位。改了胶囊尺寸记得同步这个值（`UIFrameworkBuilder.NavCapsuleBottom` 与 `MiniGameNavBarGuide` 的默认值必须一致）。
  - 想跟真机一致（顶栏就在屏幕最上面、胶囊压住右侧一小块）就把 `editorTopReserve` 改成 `0`。改哪个值不用手改 YAML：菜单 `Tools/Common UI/小游戏遮挡区预览` 里两个按钮直接写回预制体。
- **遮挡区是调试窗口，不是场景物体**：菜单 `Tools/Common UI/小游戏遮挡区预览`（可跟 Game 视图并排停靠）按当前 Game 视图宽高比画出状态栏 / 胶囊 / 手势条，横向 1 单位 = 1 设计像素，窗口里看到的相对位置就是真机上的相对位置。
  - `FrameworkDemo.unity` 里**不再烘焙** `MiniGameNavBarGuide`；需要整条辅助线贴在屏幕上编辑时，点窗口里的「在当前场景放一条辅助线 / 移除」即可，用完删掉，场景保持干净。
- **运行时也要能看**：`MiniGameDebugOverlay` 在进场景后自建一个 `sortingOrder = 32000` 的全屏 Canvas，把状态栏 / 胶囊 / 手势条 / 安全区边框当半透明色块盖在游戏画面上（全部 `raycastTarget = false`，不吃点击）。
  - 编辑器与 `DEVELOPMENT_BUILD` 默认显示，正式包默认关闭；键盘 `F1` 或触屏**三指同点**切换。
  - 真机上胶囊位置取 `tt.getMenuButtonBoundingClientRect()` 的**真实值**（jslib `CommonUI_GetMenuButtonRect`），拿不到才退回 `MiniGameNavBarGuide` 的设计像素默认值 —— 所以真机看到的红块就是胶囊真正压住的地方。
  - 设计像素默认值只在 `MiniGameNavBarGuide` 里定义一处（`DefaultStatusBarHeight` / `DefaultCapsuleSize` / `DefaultCapsuleBottom` 等），运行时叠加层、编辑器窗口、预制体组件都从这里取，不会出现三份数字对不上。
- **列表窗统一骨架**（任务 / 排行 / 图鉴）：板 `900×1240`，橙色标题条，**760 版心**滚动区，底部一行（按钮或常驻信息）。
  - 滚动区固定三件套：`Viewport`（带 `Mask`）+ `Content`（顶部横向拉伸）+ 板上的 `ScrollRect`（Clamped，灵敏度 30）。
  - 任务：进度行 `y = -188`、进度条 `-220`、滚动区 `760×852 @ y = -44`、行高 `200` / 间距 `12`、底部按钮 `y = -530`。
    视口底边 `-470`、底部按钮顶边 `-478`，留 8px 间隙；4 行任务 `4×200 + 3×12 = 836` 一屏放得下，第 4 行不会被「一键领取」压住。
    任务卡内部：上排「描述 +（进度/目标）」`y = -16`，下排 4 个奖励格 `96×96`、间距 `12`、从左边 `30` 起、`y = -70`，
    右侧「前往 / 领取」`160×88` 垂直居中、距右 `28`。按钮色随状态走：未完成=绿「前往」，可领=橙「领取」，已领=灰。
  - 排行：提示行 `-196`、滚动区 `760×740 @ y = -40`、行高 `118` / 间距 `10`、分隔线 `-418`、「我的排名」条 `760×140 @ y = -494`。
  - 图鉴：**一级分类页签** 5 个 `140×76`、间距 `10`、`y = -200`；进度行 `-280`、进度条 `-314`、滚动区 `760×760 @ y = -100`；
    格 `172×210`、间距 `14`、**4 列**（4×172 + 3×14 = 730，在 760 版心内居中）。
  - 所有行 / 格子底色统一用 `Popups/popup_row.png`（808×164，Sliced，border 32/24）。它是米黄描金边的底，
    状态色一律走「色调相乘」：默认纯白、可领取压暖 `(1, .94, .78)`、未解锁压灰 `(.70, .69, .67)`。
- 常用尺寸：主菜单按钮 540×112；普通弹窗 820～920 宽；列表行 118～200 高、行距 10～12；Toast 760×130、距底 300。
- 顶栏三个资源格子是**三份独立预制体**（`CurrencyStamina` / `CurrencyTicket` / `CurrencyCoin`），
  在 `HudWindow` 里是嵌套预制体实例，只覆盖 `anchoredPosition`；尺寸 / 字号 / 图标 / 点击行为都留在各自预制体里，
  所以「体力显示 30/60 要小一号字」这种差异直接改 `CurrencyStamina` 就行。
- 锚点规则：顶栏用上拉伸，底部提示用下中锚点，弹窗内容用中心锚点，列表行用顶部横向拉伸。
- **任务条是抽屉**（对标 `Rent_Pool` 的 `TaskFloat`）：根 364×176、锚点/轴心 `(1,1)`、`anchoredPosition (0,-192)`、收起 `collapsedX = 219`。`task_banner.png` / `task_banner_expanded.png` 都是 364×176 且**没有九宫格切边**，必须按原生尺寸 1:1 摆，不能拉伸。箭头烘在底图里（开=▶，关=◀），`DrawerToggle` 只放透明热区。
- 抽屉右区两行：上排 `TaskTitle`（任务名），下排左 `TaskProgress`（`0/5` 进度）+ 下排右 `TaskRewards`（120×64，金币 / 兑换票各一行「图标 + 数量」，位置沿用 Rent_Pool 的 `-70,-29.5`）。Rent_Pool 用 TMP 的行内 sprite，框架层是 legacy `Text`，所以拆成 Image + Text，效果一致。
- 圆角面板使用 `Generated/rounded_panel.png`（Sliced，border 18），描边 `Outline` 2px。
- 配色：面板 `#F9ECD6`，主按钮 `#D87030`，次按钮 `#56945C`，主文字 `#38261A`，遮罩黑 58%。

改排版的标准动作：双击预制体 → 改 RectTransform / 文本 / 颜色 → 保存。不需要改任何代码，也不需要重新生成。只有「新增窗口类型」时才改 `UIFrameworkBuilder.cs` 并重新执行菜单。

## 5. 扩展步骤

1. 写 `MyWindow : UIWindow`，放 `Runtime/Samples/Scripts`（或你自己的业务目录）。
2. 在 `UIFrameworkBuilder.cs` 里加一个 `BuildMyWindow` 方法，用现成 helper 摆出节点、绑定按钮，加入 `Specs` 和 `switch`。
3. 菜单 `Tools/Common UI/Rebuild Framework Assets` 重建预制体与清单。
4. 业务代码里 `UIManager.Instance.Open("MyWindow", payload)`。

若不需要重新生成预制体，也可以直接复制一个已有预制体，替换根节点的窗口脚本并在 `UIWindowCatalog` 里加一条记录。

## 6. 严格复刻模式的架构（Rent_Pool 那套）

原项目是「一个上帝类 + 集中式 SetButton 注册」。本工程保持预制体与排版不动，只把代码结构换掉：

```
CommonUIRoot（partial，4 个文件）
├── CommonUIRoot.cs                 页面切换 / 弹窗栈 / 状态刷新（原逻辑）
├── CommonUIRoot.Shared.cs          共享字段与工具方法（SetupModal 等）
├── CommonUIRoot.ControllerBridge.cs 控制器可访问根状态的白名单
└── CommonUIRoot.Controllers.cs      生命周期事件转发给控制器（无业务）

Assets/Scripts/UI/Controllers/       18 个窗口控制器（见 README 表格）
Assets/Prefabs/UI/Parts/*.prefab     按钮 onClick 持久绑定到控制器方法
```

约定：

- **按钮事件一律在预制体 Inspector 里**（`UIButtonBinding.Click` 持久监听），代码里不写 `onClick.AddListener` 注册业务。
  例外只有两处，且都是数据/层级问题而非业务注册：
  - 列表行按钮（`ListModalView.SetRows` 里按行序号绑定）——行是运行时按数据生成的。
  - 图鉴格子（`GalleryCellView.Awake` 自己接管 `claim`）——格子在预制体里静态烘焙，数量随图鉴物种走。
- **共享弹窗**（Modal0/1/2、GalleryGridModal）的按钮固定绑到 `ModalController.OnPrimaryClicked / OnSecondaryClicked / OnCloseClicked / OnBackdropClicked`，
  动作由打开它的窗口通过 `SetupModal(..., primaryAction, secondaryAction)` 或 `ModalController.SetActions(...)` 注入。
- **关栈**由根负责：`OpenModal` / `OpenListModal` 发现预制体上有 `ModalController` / `ListModalController` 就不再代码补监听，
  避免同一次点击被处理两遍（持久监听 `RemoveAllListeners` 清不掉）。
- 改完控制器方法签名后，跑一次 `Tools/Common UI/Bind RentPool Window Controllers` 重新绑定（幂等）。

## 7. 验证方式

- 编译：Unity 2022.3.62f2 打开工程，Console 无编译错误。
- 通用框架层：菜单 `Tools/Common UI/Validate Framework Assets`，期望输出 `PASSED: N windows, scene OK`（N 为 `UIWindowCatalog` 里的窗口数，当前 10）；打开 `FrameworkDemo.unity` 点 Play，
  主菜单 5 个按钮分别打开设置、排行榜、确认框、结算页与 Toast，Escape 关闭最上层弹窗。
- 严格复刻层：打开 `Demo.unity` 点 Play。顶栏设置/体力/兑换票/金币、主界面开始按钮、右侧排行/任务/图鉴、任务浮条抽屉、
  弹窗主次按钮与三个开关、结算页复活/双倍、图鉴格子领取——全部应有反应。
- 绑定自检：预制体持久监听共 64 条（55 按钮 + 9 开关），全部能解析到控制器方法。

## 8. 资源获取动画

数值变化和动画是分开的两层，业务代码只碰第一层：

```
业务：DemoState.AddCoins(50, source)      ← 只管加数值 + 传来源节点（可空）
  ↓  实际增量 > 0 时触发 DemoState.Gained(kind, delta, source)
顶栏：HudWindow.HandleGained
  ├─ UIRewardFly.Play(icon, source, pill, count, onArrive)   爆开 + 贝塞尔飞行
  └─ onArrive → UIPunchScale.Punch()                          格子鼓一下
DemoState.Changed → HudWindow.RefreshValues(true)             数字滚动到新值
```

约定：

- **只有真正的增加才播**：体力满了 `AddStamina` 不会产生增量，`Gained` 不触发；`SpendCoins` / `AddTickets(-1)` 这类扣减也不触发。
- 飞行张数按增量取 `Clamp(delta, 2, 12)` —— +1 张兑换票飞一张太单薄，+50 金币也不会糊满屏。
- `UIRewardFly` 自建 `sortingOrder = 25000` 的全屏 Canvas：压在 Dialog(20) / Toast(30) / Ade 面板之上，所以在弹窗里领奖也能看见图标飞出去；低于遮挡区叠加层(32000)。
- 图标对象池复用，播完不销毁；所有飞行图标 `raycastTarget = false`。
- 来源节点传 `null` 就从屏幕中心飞；换新资源类型只需在 `ResourceKind` 里加一项，并在 `HudWindow.PillOf / IconOf` 补一行。
