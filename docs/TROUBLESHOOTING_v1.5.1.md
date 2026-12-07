# VRCRainSystem v1.5.1 问题排查与修复说明（DX12 闪退 / 抓屏报错 / 光探针闪烁）

本文档记录 `v1.5.0` 在真实 VRChat 世界工程中暴露的两个典型问题、复现机理，以及 `v1.5.1` 的根治修复与旧场景升级检查步骤。

---

## 一、问题总览

| 问题现象 | 典型触发环境 | 真实根因 | v1.5.1 修复方式 |
| --- | --- | --- | --- |
| 控制台连续刷 `RenderTexture.Create failed: colorFormat & depthStencilFormat cannot both be none.`，点击「一键开启地形湿润」等按钮后 Unity 直接闪退 | Unity 2022.3 使用 **`-force-d3d12`（DX12）** 启动，且场景中存在位于 `Default (Layer 0)` 或 `Water (Layer 4)` 的第三方 **`GrabPass`（抓屏）水体 / 折射玻璃材质** | 顶视防漏雨相机 `OverheadOcclusionCamera` 渲染目标是纯深度 `RenderTexture`（`colorFormat = None`），扫到带 `GrabPass` 的物体时 Unity 尝试创建“无颜色无深度”的临时抓屏 RT；DX11 下会刷红字，**DX12 下会直接破坏 Command List（`80070057`）触发显卡设备移除（`0x887A0001`）崩溃** | 1. 编辑态改用专用纯深度替换 Shader `Hidden/VRCRain/OccDepthOnly` 彻底跳过所有 `Transparent` / `GrabPass`；<br>2. 默认及运行态排除 `Layer 4 (Water)`；<br>3. 体检面板新增「抓屏水体 / DX12 防护」一键隔离 |
| 导入 `v1.5.0` 后，即便镜头静止，画面雾色也会在深蓝 / 青绿 / 紫红之间高频单帧跳闪（`v1.4.x` 正常） | 使用 Bakery 等烘焙了多彩室内光探针（Light Probes）的世界（尤其是 DX12 后端，且未安装 VRC Light Volumes） | `v1.5.0` 在体积雾、雨丝、水花、视差雨幕中读取了 `unity_SHAr/g/b`，但未声明 `#pragma multi_compile _ LIGHTPROBE_SH`，且开启了 `240m` 巨型 `VolumetricRainFogVolume` 的 `LightProbeUsage`，导致窜读其他渲染物体残留的 `UnityPerDraw` SH 光探针数据 | 1. 雨丝/水花/视差雨幕补齐 `LIGHTPROBE_SH` 变体与安全守卫；<br>2. `VolumetricRainFogVolume` 恢复 `LightProbeUsage = Off`，改为仅在检测到真实 `VRC Light Volumes` 3D 体素场时做逐点染色；<br>3. 编辑态无 VRCLV 时自动挂接 `1×1×1` 黑色 3D 占位贴图 |

---

## 二、问题一深度解析：`<DX12>` 闪退与 `RenderTexture.Create failed`

### 1. 典型日志与报错特征
在开启 `-force-d3d12` 的 Unity 2022.3 编辑器日志中会出现如下连续序列：

```text
RenderTexture.Create failed: colorFormat & depthStencilFormat cannot both be none.
  at VRCRainSceneViewPreview:RefreshPreviewIfAvailable ()
...
d3d12: failed to Close a command list (80070057).
d3d12: swapchain present failed (887a0005).
Device removed reason (887a0001).
Crash!!! (GfxDeviceD3D12Base::DrawBuffersCommon)
```

### 2. 为什么容易误以为是「一键开启地形湿润」导致崩溃？
- 经本机 `-force-d3d12` 隔离二分实测，`VRCRain/Terrain/LitWetTerrain` 地形湿润 Shader 本身在 DX12 下可以正常编译和渲染，并不会崩溃。
- 真正诱发崩溃的原因是：场景里的水体或折射玻璃含有 `GrabPass`，`VRCRainSceneViewPreview` 每次刷新顶视纯深度图时都会让 `OverheadOcclusionCamera` 撞到 `GrabPass`，持续触发 `RenderTexture.Create failed` 并损坏 DX12 命令队列；当用户点击「一键开启地形湿润」时，工具末尾调用了 `VRCRainSceneViewPreview.ForceRefreshNow()` 立即重渲了一次深度相机，从而立刻触发显卡设备移除（`0x887A0001`）闪退。

### 3. v1.5.1 彻底修复方案
1. **编辑态纯深度替换渲染（零 `GrabPass` 执行）**：
   - 新增 `Assets/VRCRainSystem/Shaders/VRCRain_OccDepthOnly.shader`（`Hidden/VRCRain/OccDepthOnly`），仅对 `Opaque`、`TransparentCutout`、`TreeOpaque`、`TreeTransparentCutout`（含 `NoRainBlocker` 防雨空气墙）写入深度（`ColorMask 0`、`ZWrite On`、零混合、零抓屏）。
   - `VRCRainSceneViewPreview` 捕获深度图时改用 `pCam.RenderWithShader(occDepthOnlyShader, "RenderType")`。即便第三方水体/玻璃把 `GrabPass` 放在 `Layer 0` 甚至误标了 `RenderType = Opaque`，替换渲染也会彻底跳过 `GrabPass`，同时让编辑态预览速度明显提升。
2. **全链路排除 `Layer 4 (Water)`**：
   - 水体平面本来就不应遮挡雨水落到水面。`VRCRainWeatherRig.prefab`、`VRCRainQuickSetupTool` 一键修复、`VRCRainSceneViewPreview` 编辑态及 `VRCRainWeatherController` 运行态现已统一默认排除 `Layer 4 (Water)` 与 `Layer 1 (TransparentFX)`。
3. **体检面板新增「抓屏水体 / DX12 防护」检查与一键隔离**：
   - `Tools -> VRCRain -> 控制面板 -> 体检与导出` 会自动扫描处于防漏雨相机可见层内的第三方 `GrabPass` 材质物体，提供 **「一键隔离」** 按钮（自动排除 `Water` 层并将冲突水体/玻璃移至 `Water (4)` 或 `TransparentFX (1)`，支持 `Ctrl+Z` 撤回），同时保障 Play Mode 与 VRChat 运行态安全。

---

## 三、问题二深度解析：`v1.5.0` 体积雾青/紫/蓝全屏闪烁

### 1. 现象与根因
- 在使用 Bakery 等工具烘焙了多彩房间光探针的世界里，导入 `v1.5.0` 后，即便镜头静止不动，画面雾色也会每帧随机在深蓝与室内探针色（青绿/紫红）之间硬切，且贴地处变色幅度约为高空处 2 倍。
- 根因有两点：
  1. **缺少 `LIGHTPROBE_SH` 变体声明与守卫**：`VRCRain_Common.cginc` 的 `VRCRain_SampleLocalSceneRadiance` 直接读取 `unity_SHAr.w / unity_SHAg.w / unity_SHAb.w`，但 `VolumetricRainFog`、`ParallaxRainShells`、`Streak`、`Splash` 四个 `ForwardBase` Pass 均未声明 `#pragma multi_compile _ LIGHTPROBE_SH`。在 Unity Built-in 管线（尤其是 DX12）下，未声明该宏时引擎不保证为当前物体刷新 `UnityPerDraw` 光探针缓冲，导致 Shader 随机窜读上一个渲染物体残留的 SH 数据。
  2. **240m 巨型体积雾盒不应使用单点 Light Probe**：`VolumetricRainFogVolume` 覆盖范围达 `240 × 140 × 240m`，即便正常读取其中心点光探针，也会把单个彩色房间的光探针色涂满整片 240m 室外天空；同时未安装 `VRC Light Volumes` 时，全局 `Texture3D _UdonLightVolume` 未绑定默认 3D 纹理在 DX12 下也存在描述符维度隐患。

### 2. v1.5.1 彻底修复方案
1. **为局部雨丝 / 水花 / 视差雨幕补全 `LIGHTPROBE_SH` 守卫**：
   - 在 `VRCRain_Streak`、`VRCRain_Splash`、`VRCRain_ParallaxRainShells` 中加入 `#pragma multi_compile _ LIGHTPROBE_SH`。
   - 在 `VRCRain_Common.cginc` 新增 `VRCRain_SafeUnityProbeOrAmbient()`，严格用 `#if defined(LIGHTPROBE_SH)` 守卫 `unity_SH*` 读取，未命中时回退稳定的 `UNITY_LIGHTMODEL_AMBIENT.rgb`。
2. **体积雨雾改用纯空间 VRCLV 局部染色**：
   - 将 `VolumetricRainFogVolume` 的 `LightProbeUsage` 恢复为 `Off`。
   - 新增 `VRCRain_SampleSpatialVolumeRadianceOnly(sp)`：仅当 `_UdonLightVolumeEnabled > 0.5`（真实安装并启用了 `VRC Light Volumes` 3D 体素场）时执行逐点局部染色；未安装 VRCLV 时返回 `(0, 0, 0)`，由 `_FogColor` / `_HorizonScatterColor` + 实时点/聚光灯解析体积光晕稳定主导，彻底杜绝全屏跳色。
3. **DX12 `Texture3D` 安全占位**：
   - 编辑态检测到未启用 VRCLV 且 `_UdonLightVolume` 为空时，自动绑定一张 `1×1×1` 黑色 3D 临时纹理（绝不覆盖真实 VRCLV 贴图）。

---

## 四、旧场景升级检查清单（从 v1.4.x / v1.5.0 升级到 v1.5.1）

1. 导入 `VRCRainSystem-v1.5.1-PCVR-Core.unitypackage` 覆盖更新。
2. 打开 **`Tools -> VRCRain -> 控制面板 -> 体检与导出`**，点击 **「重新扫描」**：
   - 若第 7 项 **「抓屏水体 / DX12 防护」** 提示有冲突物体或旧版相机未排除 `Water` 层，点右侧 **「一键隔离」**。
3. 若场景使用的是旧版实例化的 `VRCRainWeatherRig`（未重新拖入新版预制体），建议检查其子节点 `GroundSplashAnchor/VolumetricRainFogVolume` 的 `MeshRenderer -> Light Probes` 已设为 **`Off`**。
4. **关于 DX12 编辑器提示**：`v1.5.1` 已在 Unity 2022.3.22f1 `-force-d3d11` 与 `-force-d3d12` 双后端全量验证通过；但 VRChat PCVR 实机客户端运行在 **Direct3D 11**，若工程内其他第三方插件在 DX12 编辑器下不稳定，建议在 Unity Hub 启动参数中去掉 `-force-d3d12`。

---

## 五、v1.5.1 自动化回归验收摘要

- **双图形后端全量构建**：Unity `2022.3.22f1` `-force-d3d11` 与 `-force-d3d12` 均 `ExitCode = 0`。
- **Shader & Udon 校验**：`13 / 13` 份 Shader（含新增 `Hidden/VRCRain/OccDepthOnly`）零报错、零警告；UdonSharp 全部脚本零报错编译通过。
- **DX12 Layer-0 抓屏压力测试**：在 `OverheadOcclusionCamera` 正下方 `Layer 0` 放置 `GrabPass` 材质方块并通过 `Hidden/VRCRain/OccDepthOnly` 渲染，DX11 与 DX12 下均 `0` 条 `RenderTexture.Create failed`、`0` 次设备移除崩溃，16 张全量验证实拍（含空气墙、透明玻璃顶封顶与 Unity 地形湿润）全部正常出图。
- **说明**：以上为 Unity 编辑器批处理双后端自动化回归结果，建议在含第三方水体与 Bakery 光探针的真实 VRChat 工程及 VRChat 实机客户端中完成最终实景验收。
