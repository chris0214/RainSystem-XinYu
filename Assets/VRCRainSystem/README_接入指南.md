# VRCRainSystem v1.5.2 — VRChat PCVR 世界快速接入指南

**[v1.5.2 · 降雨跟随实时天空](https://github.com/chris0214/RainSystem-XinYu/releases/tag/v1.5.2)**

在心雨控制器中将 `CloudSky Sync Mode` 设为 `2`，将 `Linked Sky Material` 留空，即可跟随场景当前的 CloudSky 或 CloudSkyLite 天空。

雨量、风和雨雾颜色随天空变化。批量调整湿润材质时会跳过两套天空、雨窗和水面。

由龙娘ChatGPT6.3Astra 协助DEBUG~爱你喵


一套面向 **Unity 2022.3 Built-in RP + VRChat Worlds SDK3（UdonSharp，PCVR D3D11）** 的 100% 自包含写实降雨系统（零外部依赖）。核心雨滴、水花、体积雨雾、屋檐水帘、斜坡 5 层光流流水与可开合日系透明雨伞均由 Houdini 22 离线烘焙与程序化生成。

---

## 一、3 分钟拖入任意 VRChat 世界

1. **拖入主控预制体**：将 `Assets/VRCRainSystem/Prefabs/VRCRainWeatherRig.prefab` 拖入场景根节点，在 `VRCRainWeatherController` 中把场景主方向光拖入 `主方向光`。
2. **一键世界体检（强烈推荐）**：打开 **`Tools -> VRCRain -> 世界体检与导出`**（或在 `VRCRain` 控制面板切到「体检与导出」标签页），一键补齐 VRChat 深度图光源 `DepthLight` 并检查分层（透明水帘/雨窗/雨水叠加层放 `Layer 1`，透明伞放 `Layer 13 Pickup`）。
3. **室内防雨区（防雨空气墙 + 透明玻璃屋顶一键封顶）**：
   - 普通实心屋顶会自动被顶视深度相机遮挡防漏雨；
   - **透明玻璃屋顶 / 天窗 / 单面弧顶**：透明材质（`Queue ≥ 3000` / `ZWrite Off`）不会写入深度图导致雨水穿透；打开控制面板「**快速接入**」或「**体检与导出**」会自动识别场景中未封顶的透明玻璃屋顶，点 **「一键封顶」**（或选中屋顶网格点「贴合选中屋顶网格防漏」/ Hierarchy 右键 `VRCRain -> 透明屋顶防漏雨封顶`）即可生成 1:1 同形隐形防漏层（`Layer 0`、`Cull Off`、零阴影完全透光、游戏内 100% 隐形）；
   - 开放挑檐或斜风飘雨区也可通过「添加方形防雨空气墙 / 圆柱防雨区」（或拖入 `Prefabs/VRCRain_NoRainZone.prefab`）任意数量补位，无碰撞体、不投射日光阴影。
4. **一键给选中材质 / 选中物体添加湿润效果（零门槛）**：
   - **直接点材质球（推荐新手）**：在 Project 窗口选中任意 `.mat` 材质球或文件夹，**右键 → `VRCRain -> 一键添加湿润效果`**（或在 Inspector 材质球右上角 `⋮` 菜单点击 `VRCRain: 一键添加湿润效果`，或打开控制面板「**快速接入**」页直接拖入材质），自动切换 Shader、保留原贴图/法线/UV 与色彩、并补全 4 张雨效贴图（支持「通用地面/墙面」「仅墙面/立柱」「植物/树叶」三档，嵌入模型的只读材质会自动克隆并替换当前场景引用）；若原材质是 `lilToon` / `Poiyomi` 等卡通 Shader，也可一键「**为使用此材质的场景物体叠加雨水层（保留原 Shader）**」。
   - **选中场景物体（双模式）**：打开 **`Tools -> VRCRain -> 快速接入与防雨区`**，选中地面、墙面或整栋建筑：
     - **叠加雨水层（保留原 Shader）**：专为 `lilToon` / `lilPBR` / `Poiyomi` / 自定义 Shader 设计，在物体下生成共享网格的透明叠加层（`VRCRain/Overlay/WetRainOverlay`，`Layer 1`），不改动原材质，支持潮湿压暗、环境反射、涟漪与 5 层墙面流水，随时可一键移除；
     - **转为湿润 PBR（替换 Shader）**：适合 `Standard` / 普通 PBR 材质，自动克隆并迁移原贴图与参数至 `VRCRain/Surface/LitWetSurface`，补齐 4 张雨效贴图且零额外 DrawCall。
5. **其他模块（预设 / 地形 / 树叶 / 屋檐 / 透明伞）**：
   - **开箱预设**：`Presets/PolyHavenCC0/` 内含 5 套 CC0 湿润建筑材质预设，拖上即用。
   - **DX12 & 抓屏水体/光探针热修复（v1.5.1）**：编辑态防漏雨相机改用专用纯深度替换 Shader（`Hidden/VRCRain/OccDepthOnly`），彻底绕开场景内 `Steamwater` / `Mochie` / `lilToon` 等第三方 `GrabPass` 抓屏材质，根治 `RenderTexture.Create failed` 刷屏与 Unity `<DX12>` 下触发显卡移除闪退；默认排除 `Layer 4 (Water)` 并在体检面板新增「抓屏水体 / DX12 防护」一键隔离；同步补齐 `LIGHTPROBE_SH` 宏与体积雾空间光场隔离，彻底消除 Bakery 多彩光探针世界中的全屏青/紫/蓝闪烁。
   - **电影级氛围与 VRC Light Volumes 自动兼容（v1.5.0）**：体积雨雾升级为「0~1.9m 贴地砸雨细雾（连续写实湿地面水汽底罩 + 顺风拉伸平滑 3D FBM 阵雨薄雾带，自动贴合地形坡度、室外自动开启防漏入室内）+ 高空远景雾」双层结构，支持实时 Point/Spot 灯光解析体积光晕；零依赖自动兼容开源 **VRC Light Volumes (VRCLV)** 3D 烘焙体素光场（未安装时自动回退 Unity Light Probes），暗处雨丝自动退隐、遇灯背光通透发亮；地面水花收细为真实雨滴比例并大幅拓宽 3 层加密网格覆盖。打开控制面板第一屏「基础天气与风场」即可直接调节**降雨总密度、远景雨幕密度/透明、地面贴地水雾与地面水花密度**，且全面板采用「软滑条 + 右侧数字框自由手填极值」设计（拖动保证常规合理区间，手填数字可直达极端风格化参数）。
   - **多人角色头肩 + 双手与屋檐雨帘 / 雨水实时交互（v1.5.0）**：默认自动开启，零额外碰撞开销实时追踪本地玩家头肩与双手、附近最多 5 名其他玩家头肩（24m 内）以及最多 4 把已撑开透明伞。伸手探进屋檐水帘或走入雨帘时，水流会自动绕开手掌与头肩向两侧分流、上方接触处激起细微溅水高光、下方雨水与落点水花顺畅截断；同时自然遮挡空中落雨，且绝不违和吹干脚下湿地面。在控制面板「屋檐与伞沿水帘」区可调互动半径/分流强度，也支持编辑态一键绑定测试角色骨骼实时预览。
   - **Unity 原生 Terrain（保留已刷图层）**：在控制面板「**快速接入**」页直接点 **「一键开启地形湿润」**（或 Hierarchy 右键地形 → `VRCRain -> 一键开启地形湿润 (保留已刷贴图)`，或在 Terrain 组件右上角 `⋮` 菜单点击，也可手动把地形 `Material` 设为 `Materials/M_VRCRain_WetTerrain.mat`），**原有 Terrain Layers 笔刷贴图 100% 保留，后续仍可继续刷地表贴图**。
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
