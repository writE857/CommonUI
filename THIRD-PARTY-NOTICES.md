# 第三方组件声明

本仓库同时包含自研框架代码和若干第三方组件。**下面列出的第三方组件不适用本仓库的授权，
各自遵循其原始许可证 / 商业协议**，本仓库不对它们做任何再授权。

仓库里**没有** LICENSE 文件，意味着自研部分默认保留所有权利（All rights reserved）。
如需授权请联系仓库所有者（[@writE857](https://github.com/writE857)）。

---

## 1. 自研部分

| 范围 | 说明 |
| --- | --- |
| `Assets/CommonUIFramework/` | 通用 UI 框架（UIWindow / UIManager / 绑定组件 / 编辑器生成器 / 示例窗口），本仓库的主角 |
| `Assets/Scripts/UI/Controllers/` | 按窗口拆分的 UI 控制器（18 个） |
| `DESIGN.md` / `README.md` | 设计与使用文档 |

---

## 2. 第三方组件

### 2.1 Ade 运营 SDK（剪彩中网）

- 路径：`Assets/Ade/`、`Assets/Ade_Framework/`
- 用途：小游戏运营能力（任务、签到、积分兑换、分享、侧边栏、排行榜、订阅有奖、客服、广告聚合等）与 Jczw 后端对接。
- 授权：商业授权组件，**不是开源的**。仓库里的副本仅用于本工程的构建与演示。
  其他人需要在自己的项目里使用请向版权方获取授权，不要直接从本仓库复制。
- 配置里的 `appId` / `apiBaseUrl` 指向仓库所有者自己的产品，请勿复用。

### 2.2 抖音小游戏 SDK（ByteGame / StarSDK）

- 路径：`Assets/Plugins/ByteGame/`
- 版权：ByteDance。按字节跳动官方提供的小游戏开发者许可使用。
- 说明：本项目的主要目标平台就是抖音小游戏，因此保留了 SDK 的完整运行时。

### 2.3 TextMesh Pro

- 路径：`Assets/TextMesh Pro/`
- 版权：Unity Technologies，随 Unity 编辑器以 Unity Companion License 分发。

### 2.4 Unity URP / 引擎资源

- 路径：`Assets/Settings/` 及 `Packages/manifest.json` 中声明的包
- 版权：Unity Technologies。包本身由 Unity Package Manager 拉取，仓库只保留配置文件。

### 2.5 GUI Pro - CasualGame（Layer Lab）

- 路径：`Assets/Layer Lab/`（**已从仓库排除**，见 `.gitignore`）
- 授权：Unity Asset Store 商业资源，Asset Store EULA 禁止在公开仓库中再分发，
  且本工程对它的引用数为 0，因此不入库。需要美术源文件请自行从 Asset Store 导入。

### 2.6 字体

- 路径：`Assets/Fonts/`
- `FZZZHONGJW.TTF` 等为第三方商用字体，**用于对外发布前请确认已获得对应授权**。
  公开仓库中保留该文件仅为本工程可编译运行，不代表授权转让。

---

## 3. 美术资源

`Assets/Art/` 下的 UI 图集来自上述商业资源与项目自有素材的整理，随本工程演示用途提供。
如需在其他项目中使用，请自行确认来源与授权。
