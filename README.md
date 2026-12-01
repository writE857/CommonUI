# CommonUI · Unity 通用 UI 框架

面向**抖音小游戏**落地的 Unity UGUI 框架：**一个窗口 = 一个预制体 = 一个控制器**，
按钮事件全部在预制体 Inspector 里持久绑定，没有集中式 `UI.Action` 注册表，也没有运行时拼 UI。

配套工程里同时保留了一套「严格复刻」的完整小游戏 UI（主菜单 / 玩法 / 结算 / 排行 / 任务 / 图鉴 / 商城）
和 Ade 运营 SDK 的接入示例，可以直接跑起来当模板改。

- 引擎：**Unity 2022.3.62f2**
- 管线：URP
- 目标平台：抖音小游戏（WebGL）、微信小游戏
- 文档：[`DESIGN.md`](DESIGN.md)（设计与约定，改排版前先看这个）

---

## 快速开始

```bash
git clone https://github.com/writE857/CommonUI.git
```

1. Unity Hub 用 **2022.3.62f2** 打开，等首次导入结束。
2. 打开场景 `Assets/CommonUIFramework/Samples/Scenes/FrameworkDemo.unity`，直接 Play。
3. 菜单 `Tools/Common UI/Rebuild Framework Assets` 可以一键重建全部示例窗口预制体与场景。

> 首次打开如果提示缺少 `GUI Pro - CasualGame`（Layer Lab），忽略即可 —— 那是 Asset Store
> 商业资源，本工程对它的引用数为 0，已从仓库排除（见 `.gitignore` 与 [`THIRD-PARTY-NOTICES.md`](THIRD-PARTY-NOTICES.md)）。

---

## 目录结构

```
Assets/
├── CommonUIFramework/          通用框架层（本仓库的主角）
│   ├── Runtime/
│   │   ├── Core/               UIWindow / UIManager / UIWindowCatalog / UILayer / UIEase
│   │   ├── Components/         UIButtonBinding / UIToggleBinding / UISafeArea /
│   │   │                       UIListView / UIListItem / UIPunchScale /
│   │   │                       UISpriteAnimation / MiniGameNavBarGuide /
│   │   │                       MiniGameDebugOverlay（运行时遮挡区叠加层）/ UIRewardFly
│   │   ├── Resources/          UIWindowCatalog.asset（运行时 Resources.Load 得到）
│   │   └── Samples/            Scripts（示例窗口控制器）/ Prefabs（一窗一预制体）/ Scenes
│   └── Editor/                 UIFrameworkBuilder（一键重建）/ UIFrameworkValidator（离线自检）
├── Scripts/UI/Controllers/     严格复刻层的 18 个窗口控制器
├── Prefabs/UI/                 严格复刻层的窗口预制体（Parts 下为各窗口部件）
├── Art/ Fonts/ Audio/          美术、字体、音频
├── Ade/ Ade_Framework/         Ade 运营 SDK（第三方，见声明）
└── Plugins/ByteGame/           抖音小游戏 SDK（第三方）
```

---

## 框架层核心约定

### 1. 一个窗口一个预制体

预制体根节点固定挂 `Canvas`（Overlay + overrideSorting）、`CanvasScaler`（1080×1920，宽度匹配）、
`GraphicRaycaster`、`CanvasGroup` 和对应的 `UIWindow` 子类。

根节点下固定两层：`SafeArea`（`UISafeArea` 贴合安全区）→ `Panel`（窗口内容，**动画只缩放这一层**）。

### 2. 按钮在 Inspector 里绑

```csharp
// 框架不写 onClick.AddListener 注册业务
public sealed class SettingsWindow : UIWindow
{
    public void SetMusic(bool on) { ... }   // 拖到 UIButtonBinding / UIToggleBinding 上即可
}
```

改完只需要在预制体上点一下，不用回来改代码，也不会出现「代码里找不到这个按钮在哪绑的」。

### 3. 场景即事实来源

`FrameworkDemo` 场景里只有 3 个根节点：`Main Camera` / `SceneUI` / `EventSystem`。
没有 `UIManager`、没有启动脚本、没有任何管理器物体：

- 场景里勾着 active 的窗口就是开机显示，取消勾选就是开机默认关闭 —— 直接改场景，所见即所得。
- `UIManager` 由 `[RuntimeInitializeOnLoadMethod]` 自动补一个并接管烘焙好的窗口；
  按需弹出的窗口走 `UIWindowCatalog`（放在 `Resources/` 下，`Resources.Load` 直接拿到）。

### 4. 动画参数在预制体上

`UIWindow` 暴露 `openDuration / closeDuration / openFromScale / closeToScale /
openFromAlpha / ease` 六个字段，每个窗口单独调，不用改代码。缓动曲线见 `UIEase.cs`。

**资源获取动画是自动的**，业务方只管加数值：

```csharp
DemoState.AddCoins(50, sourceRect);   // 第二个参数是「从哪飞出来」，可省略
```

顶栏 `HudWindow` 收到 `DemoState.Gained` 后自己完成三件事：

1. 图标从来源节点爆开，沿贝塞尔飞进对应格子（`UIRewardFly`，独立 25000 排序 Canvas）
2. 落点格子鼓一下（`UIPunchScale.Punch`）
3. 数字从旧值滚到新值（EaseOutCubic，0.35s，`rollDuration` 可调）

体力满了加不上去时不会播动画（`Gained` 只在**实际增量 > 0** 时触发），扣资源也不会播。

### 5. 抖音小游戏适配

| 能力 | 组件 | 说明 |
| --- | --- | --- |
| 安全区 | `UISafeArea` | 向宿主问真实安全区；额外提供 `editorTopReserve`，让**编辑器里看到的排版等于真机排版** |
| 遮挡区调试窗口 | `Tools/Common UI/小游戏遮挡区预览` | 按当前 Game 视图比例画出状态栏 / 胶囊按钮 / 底部手势条，可跟 Game 视图并排停靠；**不往场景里塞物体** |
| 运行时遮挡区叠加层 | `MiniGameDebugOverlay` | Play / 真机上的半透明色块，`sortingOrder` 32000 盖在最上层，不吃点击；**F1 或三指同点**开关，开发者默认开 |
| 场景内辅助线（可选） | `MiniGameNavBarGuide` | 需要贴着屏幕编辑时，从调试窗口一键放进/移除当前场景，`[ExecuteAlways]`，Play 时自动隐藏 |

胶囊按钮（`tt.getMenuButtonBoundingClientRect`）盖在 Canvas 之上、且**不在** `Screen.safeArea` 里，
所以顶栏需要单独让位：胶囊底边 = `139 + 92 = 231` 设计像素，`HudWindow` 的 `editorTopReserve` 就填这个值。

---

## 示例窗口

| 预制体 | 内容 |
| --- | --- |
| `HudWindow` | 顶栏：设置齿轮 + 体力 / 兑换票 / 金币三个资源格子 |
| `MainMenuWindow` | 主界面：标题 + 右上**任务抽屉**（可滑动收起）+ 左列运营入口 + 右列排行/任务/图鉴 + 底部开始 |
| `LuckyWheelWindow` | 幸运转盘：8 扇区权重、每天 5 次免费 + 3 次金币转、4 圈缓出减速、文字反向保持正立 |
| `ResourceDialogWindow` | 体力补充 / 兑换票 / 获取金币三种形态共用一个预制体 |
| `SettingsWindow` / `ConfirmDialogWindow` / `ListDialogWindow` / `ResultWindow` / `ToastWindow` | 设置、确认、列表、结算、Toast |

左列四个运营入口挂的是 Ade 原版脚本（`ShareBut` / `IntegralGuideBut` / `FeedBut` / `SidebarBut`），
**不再叠框架侧的持久绑定**，否则一次点击会触发两遍。

---

## 编辑器菜单

| 菜单 | 作用 |
| --- | --- |
| `Tools/Common UI/小游戏遮挡区预览` | 抖音状态栏 / 胶囊 / 手势条的遮挡区调试窗口，可停靠在 Game 视图旁边 |
| `Tools/Common UI/Rebuild Framework Assets` | 重建通用框架层的全部示例窗口、窗口清单与 `FrameworkDemo.unity` |
| `Tools/Common UI/Validate Framework Assets` | 离线校验预制体引用完整性（缺脚本 / 缺图 / 悬空引用） |
| `Tools/Common UI/Bind RentPool Window Controllers` | 把严格复刻层预制体的按钮/开关重新绑到窗口控制器（幂等） |

> `Rebuild Framework Assets` 会给预制体重新分配内部 fileID。同一结构下 fileID 是确定性的，
> 所以重复执行不会打断场景里的 PrefabInstance override。

---

## 授权

本仓库**没有** LICENSE 文件，自研部分默认保留所有权利（All rights reserved）。

工程内含多个第三方组件（Ade 运营 SDK、抖音小游戏 SDK、TextMesh Pro 等），
**不适用本仓库的授权、各自遵循原许可证**，详见 [`THIRD-PARTY-NOTICES.md`](THIRD-PARTY-NOTICES.md)。
