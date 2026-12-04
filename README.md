# RainSystem-XinYu (`VRCRainSystem`)

**适配 VRChat PCVR 世界（Unity 2022.3 Built-in RP + VRChat Worlds SDK3 / UdonSharp）的写实实时降雨系统**  
*A photorealistic, Houdini-baked, multiplayer-synced PCVR rain weather system for VRChat Worlds.*

> 核心雨丝、水花、体积雨雾、屋檐水帘、斜坡 5 层光流流水、曲面疏水 PVC 透明雨伞及三帧机械收折形态均由 Houdini 22 离线烘焙与程序化生成；**100% 自包含（零外部依赖、不含冗余 Demo 场景）**，导入后直接通过内置控制面板即可接入任意 VRChat PCVR 世界。

---

## 实机预览 (Showcase)

| 暴雨全局与体积雾 | 多人同步可开合透明伞（开伞） | 真实机械收折（三帧 BlendShape） |
| :---: | :---: | :---: |
| ![Storm Overview](docs/images/hero_storm_overview.png) | ![Clear Umbrella Open](docs/images/hero_umbrella_open.png) | ![Clear Umbrella Folded](docs/images/hero_umbrella_folded.png) |

| 镜面干净积水与水花 | Unity 原生地形 5 层顺坡流水 | Poly Haven CC0 预设 & 雨打树叶 |
| :---: | :---: | :---: |
| ![Mirror Puddles](docs/images/hero_puddles_closeup.png) | ![Terrain Downhill Flow](docs/images/hero_terrain_flow.png) | ![Poly Haven & Foliage](docs/images/hero_polyhaven_foliage.png) |

---

## 核心特性 (Features)

- **全链路写实降雨层次**
  - 近景 3D 雨丝 + 晶钻雨滴 + 视差远景雨幕（仰望无黑洞、无针刺感，自然透出天空云层）+ Houdini 3D 噪声体积雨雾 + 雷暴多脉冲闪电。
  - 3 层锁步水洼涟漪 + 3D FLIP 溅水皇冠 + 玩家脚步踩水波纹（纯镜面干净积水，无塑料条纹）。
- **静态屋顶实时防漏雨**
  - 顶视正交深度图实时遮挡（4-Tap PCF 软边 + 垂直墙面法线偏移），室内地面、墙面、盆栽自动保持干爽，室外淋湿积水自然衔接。
- **地形 / 斜坡 / 墙面严格顺坡光流流水（无逆流、无拖影）**
  - 内置 5 层无缝 Houdini Flow `Texture2DArray` + 1K 光流运动矢量图（`T_VRCRain_SlopeMotionArray_1K.png`，复用采样器零额外 D3D11 槽位）+ 常量向量四向顺坡投影，覆盖 12°–90° 任意曲面山坡、屋顶与墙面，慢速流动同样丝滑无重影，原生支持 Unity 4 层 Splat `Terrain`。
- **多人同步可开合日系透明雨伞 (`VRCRain_ClearUmbrella`)**
  - Houdini 22 定制疏水 PVC 曲面雨珠与专属 1K 光流运动矢量图烘焙 + 自包含 `VRCRain/Props/ClearUmbrellaCanopy` 折射 Shader（支持 `_FLOW_OPTICALFLOW_ON` 光流插帧；若工程同装了 `RainWindow`，自动共享同一份 `_VRCRainWindowGrab` 抓屏零额外开销）。
  - 真实恒定弧长 4 连杆机械三帧 BlendShape（开伞 `1.16m` → 半收圆弧 → `5.8cm` 贴杆收拢，滑套同步下移）。
  - 内置 `VRC_Pickup`（Desktop / VR 竖直握持 `ExactGripPoint` + `Layer 13 Pickup` 零撞推触发器）+ `VRCObjectSync` + `VRCRainUmbrellaController`：举伞按 **VR 扳机 / 桌面左键** 全房间按需同步开合，只挡空中雨丝与溅水，不违和吹干地面水洼。
- **雨天植物 / 树叶 Shader (`VRCRain/Foliage/LitWetFoliage`)**
  - 双面镂空，支持暴风方向性摇摆、雨滴打叶高频微颤、淋湿变暗高光、背光透射，且受建筑屋顶遮挡（室内盆栽干爽静止）。
- **一站式原生风格编辑器工具链**
  - **统一三标签工作台** (`Tools -> VRCRain -> 控制面板`)：将「天气与画面」「屋檐拉线」「体检与导出」整合进单一可停靠面板，配合左下角可折叠 SceneView 快捷预览条（编辑态即实时预览雨滴与屋顶遮挡）。
  - **定制中文材质面板与组件 Inspector**：为 `LitWetSurface` / `LitWetTerrain` / `LitWetFoliage` / `ClearUmbrellaCanopy` 提供分组折叠、按需显隐的原生 `ShaderGUI`（含一键补全雨效贴图），并为 UdonSharp 主控、雨伞与开关台提供简洁中文 Inspector。
  - **世界体检与一键导出**：自动检查并一键修复 `DepthLight`、`Layer 1 / Layer 13` 分层、`VRCObjectSync`、主光绑定，并支持导出纯净 `.unitypackage`。
- **多人同步、三档本地性能分级 & 天空系统零代码联动**
  - `Manual` 按需 Udon 网络同步（平时零带宽），支持 `Ultra / Balanced / VR Lite` 单人本地实时切换画质。
  - 开箱支持 `CloudSky` / `CloudSkyLite` 零代码双向天气联动（退出 Play Mode 自动还原原材质不污染磁盘）。
- **5 套 Poly Haven CC0 湿润建筑材质开箱预设**
  - 柏油路、木栈道、红砖墙、欧式石板路、金属板开箱即用（详见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)）。

---

## 环境要求与范围边界

| 项目 | 支持情况 |
| :--- | :--- |
| Unity 版本 | `Unity 2022.3.22f1`（Built-in Render Pipeline） |
| VRChat SDK | `VRChat Worlds SDK 3.x`（已验证 `3.10.6`，含 UdonSharp） |
| 目标平台 | **PCVR / Desktop (D3D11 SM 3.5+)** |
| Quest / Android | 暂不支持（专注 PCVR 写实画质） |
| 音效 / 降雪 | 本仓库不包含雨雷声音效与降雪模块（可按需自行挂接 AudioSource） |

---

## 快速安装 (Quick Start)

### 方式 A：导入 Release `.unitypackage`（推荐）
1. 前往 [Releases 页面](https://github.com/chris0214/RainSystem-XinYu/releases) 下载 `VRCRainSystem-v1.3.4-PCVR-Core.unitypackage`（纯净核心包，**不含 Demo 场景**，完整保留所有核心预制体、材质预设与编辑器控制面板）。
2. 在你的 VRChat Unity 工程中双击导入（或菜单 `Assets -> Import Package -> Custom Package...`）。
3. 将 `Assets/VRCRainSystem/Prefabs/VRCRainWeatherRig.prefab` 拖入场景根节点。
4. 打开菜单 **`Tools -> VRCRain -> 控制面板`**（切到「体检与导出」标签页一键补齐深度图光源与分层检查，再切回「天气与画面」实时调参）。

### 方式 B：直接拷贝开源源码
将本仓库内的 `Assets/VRCRainSystem` 文件夹（连同 `.meta` 文件）复制到你的 Unity 工程 `Assets/` 目录下即可，**零外部脚本或资产依赖**。

---

## 目录结构

```text
Assets/VRCRainSystem/
├── Editor/                  # 控制面板、屋檐拉线工具、世界体检、ShaderGUI 与组件 Inspector
├── Materials/               # 降雨粒子、体积雾、水帘、地形与透明雨伞材质
├── Models/                  # Houdini 22 透明雨伞与示例植物模型
├── Prefabs/                 # VRCRainWeatherRig / VRCRain_ClearUmbrella / VRCRain_EaveDripStrip
├── Presets/PolyHavenCC0/    # 5 套开箱即用的 Poly Haven CC0 湿润建筑材质预设
├── Runtime/                 # UdonSharp 运行时脚本（天气主控、透明伞、开关台）
├── Shaders/                 # 10 个自包含 PCVR D3D11 Shader 及公共 Include
└── Textures/                # Houdini 22 烘焙序列帧、3D 噪声与 1K 光流运动矢量图
Tools/Houdini/               # Houdini 22 离线烘焙与程序化建模脚本
```

---

## 详细文档

- **[文字使用教程与排坑指南 (docs/TUTORIAL.md)](docs/TUTORIAL.md)**：3 分钟接入、材质/地形/树叶替换、斜屋檐水帘拉线、互动透明伞配置、Udon 公共 API、CloudSky 联动与常见问题。
- **[技术架构与二次开发参考 (docs/ARCHITECTURE.md)](docs/ARCHITECTURE.md)**：全局 Shader Uniform 协议、屋顶/雨伞遮挡分离机制、10 个 D3D11 Shader 说明与 Houdini 22 离线烘焙脚本索引。
- **[第三方 CC0 资产来源声明 (THIRD_PARTY_NOTICES.md)](THIRD_PARTY_NOTICES.md)**：Poly Haven 5 套建筑贴图的完整作者、链接与 CC0 1.0 协议清单。

---

## 开源协议 (License)

- 本项目全部原创代码（C# / UdonSharp / HLSL Shader / Houdini Python 烘焙脚本）、自研模型与烘焙贴图采用 **[MIT License](LICENSE)** 开源。
- `Assets/VRCRainSystem/Presets/PolyHavenCC0/Textures/` 内的 5 套建筑表面贴图来自 **[Poly Haven](https://polyhaven.com/)**，采用 **CC0 1.0 Universal (Public Domain)** 授权，来源清单见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) 与 [ATTRIBUTION_POLYHAVEN_CC0.md](Assets/VRCRainSystem/Presets/PolyHavenCC0/ATTRIBUTION_POLYHAVEN_CC0.md)。
