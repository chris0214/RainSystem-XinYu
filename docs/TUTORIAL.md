# VRCRainSystem 使用教程与世界接入指南 (v1.5.0)

本教程带你从零开始，在 5 分钟内把 `VRCRainSystem` 完整接入到任意 **VRChat PCVR 世界（Unity 2022.3 Built-in RP + VRChat Worlds SDK3 + UdonSharp）** 中，并涵盖防雨空气墙、一键给任意 Shader（`lilToon`/`lilPBR`/自定义等）加雨水、材质、地形、树叶、屋檐水帘、互动透明伞、天空联动与常见排坑。

---

## 目录
1. [环境准备与导入](#1-环境准备与导入)
2. [3 分钟快速跑通全局降雨](#2-3-分钟快速跑通全局降雨)
3. [用「世界一键体检」避开 90% 的上线坑](#3-用世界一键体检避开-90-的上线坑)
4. [给地面、斜坡、墙面与建筑加上湿润与积水](#4-给地面斜坡墙面与建筑加上湿润与积水)
5. [给 Unity 原生 Terrain 地形加上湿润与顺坡流水](#5-给-unity-原生-terrain-地形加上湿润与顺坡流水)
6. [给树木、花草与灌木加上雨打摇摆效果](#6-给树木花草与灌木加上雨打摇摆效果)
7. [一键拉线生成屋檐水帘（支持平檐与斜屋檐）](#7-一键拉线生成屋檐水帘支持平檐与斜屋檐)
8. [放置多人同步可开合透明雨伞](#8-放置多人同步可开合透明雨伞)
9. [在编辑态直接调参（总控面板与视口实时预览）](#9-在编辑态直接调参总控面板与视口实时预览)
10. [与 CloudSky / CloudSkyLite / RainWindow 零代码联动](#10-与-cloudsky--cloudskylite--rainwindow-零代码联动)
11. [做房间天气切换按钮（UdonSharp 公共接口）](#11-做房间天气切换按钮udonsharp-公共接口)
12. [画质性能三档分级建议](#12-画质性能三档分级建议)
13. [常见问题与排坑 FAQ](#13-常见问题与排坑-faq)

---

## 1. 环境准备与导入

- **Unity**：`2022.3.22f1`（Built-in Render Pipeline）
- **VRChat Creator Companion (VCC)**：已安装 `VRChat SDK - Worlds 3.x`（内置 UdonSharp）
- **导入方式**：
  - **Release 包（推荐）**：双击 `VRCRainSystem-v1.5.0-PCVR-Core.unitypackage` 全选导入；
  - **源码仓库**：将仓库中的 `Assets/VRCRainSystem`（连同 `.meta`）复制到工程 `Assets/` 目录。
- **自动贴图配置**：`VRCRainUmbrellaTexturePostprocessor.cs` 会在导入时自动把 5 层 Flow 2DArray（`T_VRCRain_SlopeFlowArray_2K.png`、`T_VRCRain_UmbrellaFlowArray_2K.png`）、1K 光流运动矢量 2DArray（`T_VRCRain_SlopeMotionArray_1K.png`、`T_VRCRain_UmbrellaMotionArray_1K.png`）与法线贴图配置成正确格式，无需手工改 Import Settings。

---

## 2. 3 分钟快速跑通全局降雨

1. 打开你的世界场景。
2. 将 `Assets/VRCRainSystem/Prefabs/VRCRainWeatherRig.prefab` 拖入场景根节点（坐标归零 `(0, 0, 0)` 即可）。
3. 选中 `VRCRainWeatherRig`，在 Inspector 的 **`VRCRainWeatherController`** 中检查：
   - **`Directional Sky Light`**：把你场景里的主方向光（太阳/月光）拖进来，这样雷暴闪电时会同步柔和照亮场景。
   - **`Target Rain Intensity`**：`0` = 晴朗，`0.35` = 细雨，`0.78` = 大雨，`1.0` = 暴雨。
   - **`Use Overhead Occlusion`**：保持勾选（启用屋顶实时防漏雨深度图）。
   - **`Sync Weather Over Network`**：保持勾选（开启多人按需网络同步）。
4. 切到 Scene 视图，左下角会出现可折叠的 **`VRCRain` 快捷条**：点一下「暴」和「雨滴」，不用进 Play Mode 就能立刻看到全局下雨、视差雨幕、体积雨雾和屋顶遮挡效果；也可以随时点「VRCRain ▾」折叠或从控制面板隐藏。

> **提示**：如果你希望直接用系统自带的阴雨天空盒，可以把 `Assets/VRCRainSystem/Materials/M_VRCRain_OvercastSkybox.mat` 拖到 `Window -> Rendering -> Lighting -> Environment -> Skybox Material`。如果世界已经有自己的天空盒或 `CloudSky`，直接保留原有天空盒即可。

---

## 3. 用「世界一键体检」避开 90% 的上线坑

打开菜单栏：
**`Tools -> VRCRain -> 世界体检与导出`**（或在控制面板切到「体检与导出」标签页）

工具会自动扫描当前场景的 5 项关键配置，发现问题直接点按钮一键修复：
1. **全局雨天主控检查**：缺失时可一键拖入 `VRCRainWeatherRig.prefab`。
2. **VRChat `_CameraDepthTexture` 深度图光源检查**：
   - 在 VRChat Built-in 管线下，如果场景**没有任何开启实时阴影的方向光**，相机不会生成深度图，体积雨雾与软边雨幕会变异常。
   - 若你的世界全靠烘焙光、不想开太阳阴影，点击「**一键创建极低开销 VRChat DepthLight**」，会自动创建一个 `Intensity = 0.001`、仅激活深度图的超轻量方向光。
3. **透明水帘 / 雨窗 / 透明伞分层保护检查**：
   - 屋檐水帘与雨天玻璃应放在 **`Layer 1 (TransparentFX)`**；
   - 互动透明伞应放在 **`Layer 13 (Pickup)`**；
   - 这样顶视防漏雨深度相机不会扫到透明物体造成误遮挡，透明伞也绝对不会与玩家碰撞体互相推挤。
4. **透明雨伞多人同步与 4 把遮蔽槽位上限检查**：自动检测是否漏挂 `VRCObjectSync` 或注册超过 4 把。
5. **天空系统与主光闪电联动检查**：自动识别 `CloudSky` / `CloudSkyLite` 并可一键绑定主方向光（同时自动写回 Udon 代理）。
6. **透明玻璃屋顶防漏检查**：自动扫描场景中未封顶的水平/斜向透明玻璃屋顶（因透明材质 `Queue ≥ 3000 / ZWrite Off` 不写入顶视深度图会导致室内漏雨），提供一键 1:1 贴合网格封顶修复（零阴影、完全透光、游戏内 100% 隐形）。

---

## 4. 给地面、斜坡、墙面与建筑加上湿润与积水

### 方式一（最简单，推荐新手）：一键给选中的材质添加湿润效果
不用手动切 Shader、也不用自己找 4 张雨效贴图，以下 3 种方式任选一种，点一下就能变湿：
- **Project 窗口右键材质（支持多选材质或直接选整个文件夹）**：右键 → **`VRCRain`** →
  - **`一键添加湿润效果 (原地升级)`**：保留原贴图、颜色、UV 缩放、法线、金属度与光滑度，自动切为 `VRCRain/Surface/LitWetSurface` 并填齐 4 张雨效贴图（支持 `Ctrl+Z` 撤回；模型内嵌/只读材质会自动克隆为独立材质并替换当前场景引用）；
  - **`克隆为湿润材质 (保护原材质并替换当前场景)`**：不改原 `.mat`，自动在 `Materials/Converted/` 克隆一份湿润材质并把当前场景中用到它的物体立刻切换过去；
  - **`为场景中使用此材质的物体叠加雨水层 (保留原 Shader)`**：适合 `lilToon` / `lilPBR` / `Poiyomi` 等材质，自动找出场景里所有用到它的物体叠加透明雨水层；
  - **`转为湿润树叶 (LitWetFoliage)`** / **`补全缺失的雨效贴图`**。
- **Inspector 材质球右上角 `⋮` 菜单**：任意物体检视面板展开材质球，右键材质标题栏 → **`VRCRain: 一键添加湿润效果 (LitWetSurface)`**。
- **控制面板「快速接入」页顶部**：选中 `.mat` / 文件夹或直接把材质球拖进槽位，可选「通用地面/墙面」「仅墙面/立柱（无积水）」「植物/树叶」三档，一键应用。

### 方式二：按场景物体批量一键添加雨水（双模式）
打开 **`Tools -> VRCRain -> 快速接入与防雨区`**（或控制面板的 **`快速接入`** 标签页），在场景中选中地面、墙面或整栋建筑（支持勾选「包含选中物体的子物体」），提供两种模式：
1. **叠加雨水层（保留原 Shader，适合 `lilToon` / `lilPBR` / `Poiyomi` / 自定义 Shader）**：
   - 在物体下自动生成共享网格的透明叠加层子物体（`VRCRain/Overlay/WetRainOverlay`，自动置于 `Layer 1` 且关闭阴影投射），**完全不改动原材质与原 Shader**；
   - 支持多孔潮湿压暗、环境反射、方向光与 4 盏实时点光源高光、积水涟漪、踩水波纹以及 5 层 Houdini 墙面/斜坡动态流水；晴天时自动隐形；
   - 随时可点「**移除雨水叠加层**」或 `Ctrl+Z` 无损撤回；如需为某面墙单独调水流密度，点「**复制独立材质**」即可生成互不干扰的新叠加材质。
   - 也可以在 Hierarchy 中直接右键选中物体 → **`VRCRain -> 一键叠加雨水层 (保留原 Shader)`**。
2. **转为湿润 PBR（替换 Shader，适合 `Standard` / 普通 PBR 材质）**：
   - 自动克隆新材质（默认保护原材质不被覆盖），把原有的基础贴图、颜色、UV 缩放偏移、法线、金属度与光滑度迁移至 `VRCRain/Surface/LitWetSurface`，并自动填好 4 张公共雨效贴图，零额外 DrawCall。

### 方式三：直接使用 5 套 Poly Haven CC0 湿润预设（开箱即用）
在 `Assets/VRCRainSystem/Presets/PolyHavenCC0/` 内已内置 5 套调校好的 PBR 湿润建筑材质，直接拖到场景地面、广场、道路或外墙上即可：
- `M_VRCRain_Preset_WetAsphalt.mat` — 湿润柏油马路
- `M_VRCRain_Preset_WetWoodDeck.mat` — 湿润户外木栈道
- `M_VRCRain_Preset_WetRedBrick.mat` — 湿润红砖外墙
- `M_VRCRain_Preset_WetCobblestone.mat` — 湿润欧式石板路
- `M_VRCRain_Preset_WetMetalPlate.mat` — 湿润拉丝金属板

### 方式四：手动把建筑材质切为 `VRCRain/Surface/LitWetSurface`
1. 选中你原有的材质，将 Shader 切换为 **`VRCRain/Surface/LitWetSurface`**。
2. 保留你原来的 `_MainTex`（反照率）和 `_BumpMap`（法线）贴图。
3. 在材质面板右上角直接点击「**补全雨效贴图**」（或从 `Assets/VRCRainSystem/Textures/` 手动拖入 4 张公共雨效贴图）：
   - **`Puddle Mask`** → `T_VRCRain_PuddleMask.png`
   - **`Houdini 5-Layer Flow Texture2DArray`** → `T_VRCRain_SlopeFlowArray_2K.png`
   - **`Houdini 5-Layer Optical Flow Motion Array (1K)`** → `T_VRCRain_SlopeMotionArray_1K.png`（可选，填入后斜坡/墙面开启光流无重影丝滑插帧；留空会自动安全回退）
   - **`Puddle Wind Normal`** → `T_VRCRain_PuddleWind_N.png`（默认强度为 0，保持镜面干净水洼）
4. **效果说明**：
   - **水平地面**：自动形成镜面级湿润变暗、积水洼、3 层雨滴涟漪以及玩家走过时的脚步踩水波纹。
   - **12°–90° 任意曲面斜坡、屋顶与墙面**：自动启用内置 5 层 Houdini 顺坡流水，数学保证严格向下流淌（绝不逆流），可在材质面板或总控面板细调「水流密度 / 流态偏移 / 纵向拉伸 / 水痕压暗 / 水痕光滑度」。
   - **室内防淋**：保持勾选 **`Use Roof Occlusion`**，有屋顶或防雨空气墙遮挡的室内地板和内墙自动保持干爽。
   - **移动物体（如移动平台、车辆、可开关天窗）**：勾选 **`Moving Object Mode (_UseLocalUV)`**，水洼与流水会跟随物体自身坐标移动而不打滑。

### 室内防雨区：透明玻璃屋顶一键封顶 + 不限数量「防雨空气墙」
现有系统已自动用顶视深度相机扫描场景里所有实心屋顶防漏雨；但如果你的地图里有**透明玻璃屋顶/采光天窗（透明材质 `Queue ≥ 3000 / ZWrite Off` 默认不写入深度图）、单面镂空弧顶、或斜风飘雨的室内房间**，有两种零门槛方式一键解决：
1. **透明玻璃屋顶 / 单面弧顶一键 1:1 贴合封顶（推荐，无需手动拉方块）**：
   - 打开控制面板「**快速接入**」或「**体检与导出**」，会自动检测场景里未封顶的透明玻璃屋顶，点 **「一键封顶」** 即可；
   - 也可在场景选中任意曲面玻璃顶、天窗或单面天花板，点「**贴合选中屋顶网格防漏**」（或 Hierarchy 右键 → **`VRCRain -> 透明屋顶防漏雨封顶 (贴合原网格)`**），系统会自动生成与原屋顶 1:1 完全同形的隐形防漏子网格（`Layer 0`、`Cull Off`），完全保留玻璃透光与零日光阴影，彻底阻断室内漏雨。
2. **方形 / 圆柱防雨空气墙（不限数量）**：
   - 打开 **`Tools -> VRCRain -> 快速接入与防雨区`**（或在 Hierarchy 右键 → **`VRCRain -> 防雨空气墙 (No-Rain Box)` / `圆柱防雨区`**），也可直接拖入 `Prefabs/VRCRain_NoRainZone.prefab`。
   - 先选中房间再点按钮会自动按包围盒包裹生成，支持任意数量、任意缩放旋转。
3. **特性**：
   - **无数量上限**：10 个、100 个甚至更复杂的建筑群都能同时生效，零额外 Shader 循环；
   - **编辑态可视、游戏内完全隐形**：仅在 Unity Edit-Mode Scene 视图中显示淡青色线框（可在控制面板顶部「空气墙」按钮一键开关），进入 Play Mode / VRChat / 镜子后 100% 隐形；
   - **零副作用**：无碰撞体、不投射任何日光/灯光阴影、不参与烘焙光照、不污染 `_CameraDepthTexture`，也不需要任何自定义运行时脚本（100% VRChat SDK 安全）。

---

## 5. 给 Unity 原生 Terrain 地形加上湿润与顺坡流水

Unity 地形刷的是贴图层（`Terrain Layers`），**不需要**去刷材质球——只需给整个地形设置统一材质模板，你原本刷好的草地、石子、泥土等贴图会 **100% 自动保留**：
- **一键开启（推荐）**：选中场景中的 `Terrain`（或直接打开控制面板「**快速接入**」页，检测到默认地形会自动出现地形卡片），点击 **「一键开启地形湿润」** 即可；也可以右键 Hierarchy 里的地形 → **`VRCRain -> 一键开启地形湿润 (保留已刷贴图)`**，或在 Inspector 的 Terrain 组件右上角 `⋮` 菜单直接点击。
- **手动方式**：选中 `Terrain` → 第 5 个齿轮图标 `Terrain Settings` → `Basic Terrain` → 把 `Assets/VRCRainSystem/Materials/M_VRCRain_WetTerrain.mat` 拖入 **`Material`** 槽。
- 你的 Terrain 原有 4 层 `TerrainLayer` 贴图与法线会自动生效，同时获得：
   - 平缓区域自动积水与镜面反光；
   - 任意曲率山坡自动启用 5 层 Houdini 顺坡水流（山脊无接缝、绝不逆流）；
   - 自动响应屋顶建筑防漏雨遮挡。

---

## 6. 给树木、花草与灌木加上雨打摇摆效果

1. 选中你的树叶/草丛材质，将 Shader 切换为 **`VRCRain/Foliage/LitWetFoliage`**（也可以直接参考示例材质 `Assets/VRCRainSystem/Materials/M_VRCRain_DemoWetFoliage.mat`）。
2. 常用调参：
   - **`_Cutoff`**：透明镂空阈值（一般 `0.35 ~ 0.50`）。
   - **`_WindSwayStrength` / `_WindFlutterFreq`**：暴风方向性枝叶摇摆幅度与频率。
   - **`_RainPatterStrength` / `_RainPatterFreq`**：高雨量时雨滴敲打叶片产生的高频微颤幅度。
   - **`_WetDarkening` / `_WetSmoothness`**：淋湿后的深绿压暗与镜面湿亮反光。
   - **`_TranslucencyStrength`**：柔和背光透射与闪电微闪。
   - **`_UseRoofOcclusion`**：保持勾选——**室外植物淋湿摇摆，搬进屋里的盆栽自动干爽静止**。
3. **顶点色提示**：如果你的植物模型本身在顶点色 `R` 通道刷了树枝摆动权重（根部 0、叶尖 1），Shader 会自动优先读取；没刷顶点色也会按局部高度自动平滑过渡，根部不会飘移。

---

## 7. 一键拉线生成屋檐水帘（支持直线、中式飞檐弧线、圆形/八角亭）

你可以直接拖入标准预制体 `Assets/VRCRainSystem/Prefabs/VRCRain_EaveDripStrip.prefab`，或者用内置可视化拉线工具精准贴合任意平檐、斜檐与带弧度的中式古建屋檐：

1. 打开菜单 **`Tools -> VRCRain -> 屋檐拉线工具`**（或在控制面板切到「屋檐拉线」标签页）。
2. 选择屋檐形状模式：
   - **两点弧线 (`A → B`)**：点选「**在场景中点选 A → B**」依次点出屋檐两端；对于**中式飞檐翘角**，把「**竖向拱度 (m)**」往负值拖（中间下垂、两端翘起）或直接拖动 Scene 视口里的**绿色中点球形手柄 M**，即可贴合任意三维飞檐与圆弧；「**水平弧度 (m)**」用于向外拱出或向内凹进。
   - **多点曲线 (`Spline`)**：点选「**在场景中连续点选屋檐**」，沿屋檐边缘依次左键布点（右键或 `Esc` 结束）。开启「**平滑曲线**」适配 S 形/圆形屋檐，关闭适配**八角亭/方亭**折角；勾选「**闭合环形**」可一键围出整圈凉亭水帘。
3. 勾选「**自动测高**」与「**逐段贴合起伏地面**」，水帘底边会自动贴合下方斜坡、台阶或高低地面；若朝向反了勾选「**翻转朝向**」。
4. 点击「**生成屋檐水帘**」：自动生成沿曲线弯曲的 6×6 Houdini 连续水帘、沿地面弧线分布的 3D 溅水与弹跳水珠、以及沿曲线檐口发射的下落水滴粒子，并自动放进 `Layer 1 (TransparentFX)`。
5. **角色头肩 + 双手 + 雨伞实时互动（默认开启）**：玩家伸手接屋檐水帘或走入水帘下时，水流会自动贴合手掌、头肩或撑开的雨伞弧面微微向两侧分流，顶部接触处激起一层细微的撞击水花高光，被挡住的下段水帘与正下方地面溅水自然截断；空中落雨同样避开角色身体下方（但不会违和吹干已经湿润的地面）。支持本地玩家双手 + 附近最多 6 名玩家（含本地）自动追踪，零 GC、全自动无需额外配置。

---

## 8. 放置多人同步可开合透明雨伞

1. 将 `Assets/VRCRainSystem/Prefabs/VRCRain_ClearUmbrella.prefab` 拖入场景合适位置（最多支持 4 把同时激活伞下防淋罩）。
2. **绑定双向引用（只需 2 步）**：
   - 选中 `VRCRainWeatherRig` → `VRCRainWeatherController` → 把伞子物体 **`ShelterCenter`** 拖入 **`Umbrella Canopies`** 数组；
   - 选中透明伞根节点 → `VRCRainUmbrellaController` → 把场景里的 `VRCRainWeatherRig` 拖入 **`Weather Controller`**（用于按实时雨量自动控制伞骨尖端滴水频率，晴天自动停滴）。
3. **玩家交互体验**：
   - 靠近即可抓取（已配好 Desktop / VR 通用竖直握持点 `ExactGripPoint` 与 `Layer 13 Pickup` 零撞推触发器，低头看地面绝不会推人滑走）；
   - 举伞时按 **VR 扳机 / 桌面左键** 即可全房间按需同步**开伞 / 收伞**（三帧 Houdini 机械 BlendShape，滑套随伞骨真实下移，收伞自动关闭滴水与防淋罩）；
   - 开伞时只会挡住**落下的空中雨丝、3D 溅水与伞正下方的新落雨滴涟漪**，脚下原本淋湿的地面与水洼保持自然湿润不违和。

---

## 9. 在编辑态直接调参（总控面板与视口实时预览）

打开 **`Tools -> VRCRain -> 控制面板`**：
- 顶部紧凑的「天气预设」「本地画质」「视口预览」条在编辑态和 Play Mode 均可即时生效；
- 5 组按需折叠的参数区覆盖基础天气（第一屏即内置「降雨总密度」「远景雨幕密度/透明」「地面贴地水雾」「地面水花密度」速调条）、天空联动与闪电、体积雾与雨滴光学（含「贴地砸雨雾」「贴地雾高度/起距/亮度/噪波尺度/形态对比」「路灯光晕」「局部光染色」「暗部雨丝克制」）、屋檐与伞沿水帘（含「角色互动」开关、身体/手掌半径、分流强度、接触水花高光，以及编辑态一键「绑定选中角色骨骼」实时预览按钮）、地面与墙面流水（含「水花密度」「硬地面水花」「水花尺寸」「水花透明」「水花滞留」），**所有密度/尺度/强度/风速滑条均采用「软滑条 + 右侧自由输入极值」**：拖动滑条保持合理安全区间，点右侧数字框可直接手填超出滑条上限的极端数值（淡金色提示、不会弹回）；所有专业说明均收进悬停 Tooltip；
- **零依赖自动兼容 VRC Light Volumes (VRCLV)**：若你的世界安装了开源 `VRC Light Volumes`，雨雾、雨幕、雨丝与水花会自动采样 3D 烘焙体素光场与 VRCLV 点/聚/面光，让贩卖机、霓虹灯箱、路灯与暗巷阴影自然染出电影级局部冷暖氛围；未安装时自动使用 Unity Light Probes 与实时点/聚光灯解析体积光晕。
- 修改完点击底部右下角「**保存材质修改**」即可落盘。

---

## 10. 与 CloudSky / CloudSkyLite / RainWindow 零代码联动

### 联动 `CloudSky` 或 `CloudSkyLite`
无需复制任何天空脚本代码，只需在 `VRCRainWeatherController`（或总控面板）里设置 **`CloudSky Sync Mode`**：
- **`0 - Standalone`**：完全由雨天系统独立控制。
- **`1 - Rain Drives Sky`**：由雨天系统反向驱动 `CloudSky` / `CloudSkyLite` 的降水、云量、风速和 3D 闪电（在 Unity 编辑器退出 Play Mode 时会自动恢复原 `.mat` 数值，不污染 Git 状态）。
- **`2 - Follow Sky Weather`**：自动读取 `CloudSky` 的 4 幕天气循环或 `CloudSkyLite` 的实时云量与风速，实现“云聚下雨、云散停雨”。

### 配合 `RainWindow` 玻璃雨水系统
- 如果你的世界同时使用了 `RainWindow` 玻璃材质，只需把玻璃材质上的 `_LinkVRCRainWeather` 保持开启，即可自动同步 `_UdonVRCRain_*` 全局雨量、风向、雷电与屋顶遮挡。
- 本系统的透明伞材质 `VRCRain/Props/ClearUmbrellaCanopy` 与 `RainWindow` 共享同一个 `GrabPass { "_VRCRainWindowGrab" }`，同屏出现时只抓屏一次，零额外 GrabPass 性能开销。

---

## 11. 做房间天气切换按钮（UdonSharp 公共接口）

你可以直接把 `Assets/VRCRainSystem/Runtime/VRCRainPresetPedestal.cs` 挂到任意按钮物体上（设置 `actionMode = 0..5`），或者在自己的 UdonSharp UI 脚本中调用 `SendCustomEvent` / 直接调用公共方法：

| 脚本 | 公共方法 | 作用 | 是否多人同步 |
| :--- | :--- | :--- | :---: |
| `VRCRainWeatherController` | `ApplyPresetClear()` | 切换「晴朗晒干」 | ✅ 全房间同步 |
| `VRCRainWeatherController` | `ApplyPresetLightRain()` | 切换「绵绵细雨」 | ✅ 全房间同步 |
| `VRCRainWeatherController` | `ApplyPresetHeavyRain()` | 切换「大雨倾盆」 | ✅ 全房间同步 |
| `VRCRainWeatherController` | `ApplyPresetStorm()` | 切换「狂风暴雨」 | ✅ 全房间同步 |
| `VRCRainWeatherController` | `TriggerLightningNow()` | 立刻触发一次多脉冲雷暴闪电 | ✅ 全房间同步 |
| `VRCRainWeatherController` | `SetWeatherState(rain, wind, tint, backlight)` | 自定义天气状态 | ✅ 全房间同步 |
| `VRCRainWeatherController` | `ToggleRoofOcclusion()` | 开关屋顶实时防漏雨遮挡 | 本地 |
| `VRCRainWeatherController` | `ToggleAvatarInteraction()` / `SetAvatarInteractionEnabled(bool)` | 开关角色头肩与双手对雨帘/雨水的实时交互 | 本地 |
| `VRCRainWeatherController` | `CycleQualityTier()` / `SetQualityTier(0\|1\|2)` | 切换本地画质档位 (`0=Ultra, 1=Balanced, 2=VR Lite`) | 本地 |
| `VRCRainWeatherController` | `SpawnFootstepRipple(Vector3 worldPos)` | 在指定世界坐标生成一个踩水波纹 | 本地 |
| `VRCRainUmbrellaController` | `ToggleUmbrella()` / `OpenUmbrella()` / `CloseUmbrella()` | 一键开伞 / 收伞 | ✅ 全房间同步 |

---

## 12. 画质性能三档分级建议

画质档位**仅在本地玩家生效**（高配玩家开 Ultra，VR 轻负载玩家开 Balanced / VR Lite，互不干扰）：
- **`0 - Ultra (极致画质)`**：3 层锁步涟漪与水花、18 步 3D 体积雨雾、透明折射全开、100% 粒子密度。
- **`1 - Balanced (均衡流畅，推荐默认 PCVR)`**：10 步体积雨雾、跳过次级水花 GrabPass 与第 3 层高频微涟漪、粒子 56%。
- **`2 - VR Lite (VR 省电)`**：关闭体积雾 Raymarch、保留单层涟漪与轻量化视差雨幕、粒子 28%。

---

## 13. 常见问题与排坑 FAQ

1. **进 VRChat 后体积雨雾或远景雨幕异常/不显示？**
   - 99% 是因为场景里没有任何开启实时阴影的方向光，导致 `_CameraDepthTexture` 未激活。打开「世界一键体检」点一下「一键创建极低开销 VRChat DepthLight」即可解决。
2. **室内地板还是湿的，或者屋檐下面被透明物体误遮挡？**
   - 玻璃屋顶、单面镂空棚顶或飘雨房间：打开控制面板「**快速接入**」标签页直接点击「**添加方形防雨空气墙** / **添加圆柱防雨区**」（或拖入 `Prefabs/VRCRain_NoRainZone.prefab`），按房间范围缩放摆放即可，不限数量；
   - 确认普通实心屋顶网格已开启 `MeshRenderer` 且在 `Default` / `Environment` 层（不要把屋顶放在 `Layer 1` 或 `Layer 13`）；
   - 确认 `VRCRainWeatherRig` 下 `OverheadOcclusionCamera` 覆盖范围（默认随玩家周围 ±22m / 直径 44m 跟随移动，支持多层高大建筑）；
   - 确认透明玻璃、屋檐水帘与雨水叠加层都在 **`Layer 1 (TransparentFX)`**，透明伞在 **`Layer 13 (Pickup)`**。
3. **透明伞拿在手里想微调倾斜角度（例如轻轻搭在肩上）？**
   - 展开 `VRCRain_ClearUmbrella` 预制体下的 **`ExactGripPoint`**，微调它的局部 X/Z 旋转几度即可（默认 `(0, 90, -90)` 为严格笔直竖立、J 弯柄朝后）。
4. **为什么地面积水里没有看到明显的环境倒影？**
   - 请确保你的场景里至少有一个 `Reflection Probe`（建议开启 `Box Projection`）并已烘焙，地面水洼会直接采样反射探针呈现真实倒影。
5. **导入后贴图看起来像一整张网格而不是动画雨滴？**
   - 确认 `T_VRCRain_SlopeFlowArray_2K.png` 与 `T_VRCRain_UmbrellaFlowArray_2K.png` 的 Texture Shape 为 `2D Array`（`Columns = 1, Rows = 5`, `sRGB = Off`）。正常导入时 `VRCRainUmbrellaTexturePostprocessor.cs` 会自动设置；若手动改坏过，右键该贴图点 `Reimport` 即可恢复。
