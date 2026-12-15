# RainSystem-XinYu (`VRCRainSystem`)

**[v1.5.2 · 降雨跟随实时天空](https://github.com/chris0214/RainSystem-XinYu/releases/tag/v1.5.2)**

在心雨控制器中将 `CloudSky Sync Mode` 设为 `2`，将 `Linked Sky Material` 留空，即可跟随场景当前的 CloudSky 或 CloudSkyLite 天空。

雨量、风和雨雾颜色随天空变化。批量调整湿润材质时会跳过两套天空、雨窗和水面。

由龙娘ChatGPT6.3Astra 协助DEBUG~爱你喵


**适配 VRChat PCVR 世界（Unity 2022.3 Built-in RP + VRChat Worlds SDK3 / UdonSharp）的写实实时降雨系统**  
*A photorealistic, Houdini-baked, multiplayer-synced PCVR rain weather system for VRChat Worlds.*

> 核心雨丝、水花、体积雨雾、屋檐水帘、斜坡 5 层光流流水、曲面疏水 PVC 透明雨伞及三帧机械收折形态均由 Houdini 22 离线烘焙与程序化生成；**
---



## 快速安装 (Quick Start)

### 方式 A：导入 Release `.unitypackage`（推荐）
1. 前往 [Releases 页面](https://github.com/chris0214/RainSystem-XinYu/releases) 下载 `VRCRainSystem-v1.5.2-PCVR-Core.unitypackage`（纯净核心包，**不含 Demo 场景**，完整保留所有核心预制体、材质预设与编辑器控制面板）。
2. 在你的 VRChat Unity 工程中双击导入（或菜单 `Assets -> Import Package -> Custom Package...`）。
3. 将 `Assets/VRCRainSystem/Prefabs/VRCRainWeatherRig.prefab` 拖入场景根节点。
4. 打开菜单 **`Tools -> VRCRain -> 控制面板`**（在「快速接入」或 Project 右键材质可**一键给选中材质/地形添加湿润效果**、一键为 `lilToon` / `lilPBR` / 自定义 Shader 物体叠加雨水层、并放置不限数量的室内防雨空气墙与玻璃顶封顶；在「天气与画面」默认开启多人角色头肩与双手对屋檐水帘/雨水的实时交互；在「体检与导出」一键补齐深度图光源与分层检查）。

##
---

## 开源协议 (License)

- 本项目全部原创代码（C# / UdonSharp / HLSL Shader / Houdini Python 烘焙脚本）、自研模型与烘焙贴图采用 **[MIT License](LICENSE)** 开源。
- `Assets/VRCRainSystem/Presets/PolyHavenCC0/Textures/` 内的 5 套建筑表面贴图来自 **[Poly Haven](https://polyhaven.com/)**，采用 **CC0 1.0 Universal (Public Domain)** 授权，来源清单见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) 与 [ATTRIBUTION_POLYHAVEN_CC0.md](Assets/VRCRainSystem/Presets/PolyHavenCC0/ATTRIBUTION_POLYHAVEN_CC0.md)。
