# VRCRainSystem v1.4.0 — VRChat PCVR 世界快速接入指南

一套面向 **Unity 2022.3 Built-in RP + VRChat Worlds SDK3（UdonSharp，PCVR D3D11）** 的 100% 自包含写实降雨系统（零外部依赖）。核心雨滴、水花、体积雨雾、屋檐水帘、斜坡 5 层光流流水与可开合日系透明雨伞均由 Houdini 22 离线烘焙与程序化生成。

---

## 一、3 分钟拖入任意 VRChat 世界

1. **拖入主控预制体**：将 `Assets/VRCRainSystem/Prefabs/VRCRainWeatherRig.prefab` 拖入场景根节点，在 `VRCRainWeatherController` 中把场景主方向光拖入 `主方向光`。
2. **一键世界体检（强烈推荐）**：打开 **`Tools -> VRCRain -> 世界体检与导出`**（或在 `VRCRain` 控制面板切到「体检与导出」标签页），一键补齐 VRChat 深度图光源 `DepthLight` 并检查分层（透明水帘/雨窗/雨水叠加层放 `Layer 1`，透明伞放 `Layer 13 Pickup`）。
3. **室内防雨区（防雨空气墙，不限数量）**：
   - 普通实心屋顶会自动被顶视深度相机遮挡防漏雨；若遇到玻璃采光顶、单面镂空顶或容易飘雨的室内房间，打开控制面板「**快速接入**」标签页（或 Hierarchy 右键 `VRCRain -> 防雨空气墙` / 拖入 `Prefabs/VRCRain_NoRainZone.prefab`），支持方形、圆柱或任意自定义 Mesh（赋予 `M_VRCRain_NoRainBlocker`）；
   - **不限数量**、可任意缩放旋转、无碰撞体、不投射日光阴影；仅在 Unity 编辑态 Scene 视图显示淡青色线框，进入 Play Mode / VRChat 后 100% 隐形。
4. **一键给任意物体添加雨水（双模式）**：
   - 打开 **`Tools -> VRCRain -> 快速接入与防雨区`**，选中地面、墙面或整栋建筑：
   - **叠加雨水层（保留原 Shader）**：专为 `lilToon` / `lilPBR` / `Poiyomi` / 自定义 Shader 设计，在物体下生成共享网格的透明叠加层（`VRCRain/Overlay/WetRainOverlay`，`Layer 1`），不改动原材质，支持潮湿压暗、环境反射、涟漪与 5 层墙面流水，随时可一键移除；
   - **转为湿润 PBR（替换 Shader）**：适合 `Standard` / 普通 PBR 材质，自动克隆并迁移原贴图与参数至 `VRCRain/Surface/LitWetSurface`，补齐 4 张雨效贴图且零额外 DrawCall。
5. **其他模块（预设 / 地形 / 树叶 / 屋檐 / 透明伞）**：
   - **开箱预设**：`Presets/PolyHavenCC0/` 内含 5 套 CC0 湿润建筑材质预设，拖上即用。
   - **Unity 原生 Terrain**：把地形材质设为 `Materials/M_VRCRain_WetTerrain.mat`（`VRCRain/Terrain/LitWetTerrain`）。
   - **树叶 / 灌木**：材质切为 **`VRCRain/Foliage/LitWetFoliage`**（示例：`Materials/M_VRCRain_DemoWetFoliage.mat`），支持暴风摇摆、雨滴打叶微颤与屋顶干湿遮挡。
   - **屋檐水帘**：拖入 `Prefabs/VRCRain_EaveDripStrip.prefab`，或打开 **`Tools -> VRCRain -> 屋檐拉线工具`**，支持直线/斜屋檐、**中式飞檐翘角（两点弧线 + 竖向拱度/水平弧度）**以及**圆形/八角亭多点曲线与闭合环形**一键生成。
   - **多人同步可开合透明伞**：拖入 `Prefabs/VRCRain_ClearUmbrella.prefab`（已配好 `VRC_Pickup` 竖直 `ExactGripPoint` + `Layer 13 Pickup` 防撞触发器 + `VRCObjectSync` + Houdini 三帧真实机械 BlendShape），将 `ShelterCenter` 拖入控制器的 `Umbrella Canopies`（最多 4 把），并把控制器拖入伞的 `weatherController`。举伞按 VR 扳机 / 桌面左键即可全房间同步开合（只挡空中雨丝与溅水，不会违和吹干地面水洼）。

---

## 二、与 `CloudSky` / `CloudSkyLite` / `RainWindow` 零代码联动

- **`CloudSky` / `CloudSkyLite`**：在控制器或总控面板切换 `CloudSky Sync Mode`（`0=独立运行`、`1=雨天驱动天空`、`2=跟随天空天气`），编辑器退出 Play Mode 自动恢复原材质数值。
- **`RainWindow`**：若同工程安装了独立雨窗系统，开启玻璃上的 `_LinkVRCRainWeather` 即可自动同步天气，且与透明伞共享同一份 `_VRCRainWindowGrab` 抓屏（零额外开销）。

---

## 三、开源许可与第三方素材声明

- 原创代码、Shader、Udon 脚本与 Houdini 烘焙资产采用 **MIT License**。
- `Presets/PolyHavenCC0/Textures/` 内 5 套建筑表面基础贴图来自 **Poly Haven (CC0 1.0 Universal)**，原作者与官方链接详见同目录 `ATTRIBUTION_POLYHAVEN_CC0.md`。
- 本版本专注 **PCVR D3D11**（不含 Quest 降级）；暂未内置雨雷声音效与降雪模块。
