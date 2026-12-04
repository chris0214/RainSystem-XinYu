# VRCRainSystem Technical Architecture & Developer Reference

## 1. Global Shader Uniform Contract (`_UdonVRCRain_*`)

`VRCRainWeatherController` publishes weather, lighting, footstep, roof-depth, and umbrella state every frame (or via SceneView preview in Edit Mode) through a single shared global uniform contract consumed by all 12 shaders (and optionally `RainWindow`):

| Global Property | Type | Packing / Meaning |
| :--- | :---: | :--- |
| `_UdonVRCRain_Params` | `float4` | `x` = RainIntensity `[0..1]`, `y` = Wetness `[0..1]`, `z` = PuddleLevel `[0..1]`, `w` = ActiveFlag (`1.0` when driven by controller) |
| `_UdonVRCRain_Wind` | `float4` | `xyz` = WindVelocity (m/s), `w` = WindMagnitude |
| `_UdonVRCRain_SkyTint` | `float4` | `rgb` = Ambient Sky Tint, `a` = BacklightBoost |
| `_UdonVRCRain_QualityTier` | `float` | Local per-player quality tier (`0=Ultra`, `1=Balanced`, `2=VRLite`) |
| `_UdonVRCRain_Lightning` | `float4` | `xyz` = Sky Flash Direction, `w` = Instantaneous Multi-Stroke Flash Power (`< -0.5` enables deterministic Edit-Mode clock) |
| `_UdonVRCRain_LightningColor` | `float4` | `rgb` = Plasma Tint, `a` = RainDensityMultiplier (`0.2..4.0`) |
| `_UdonVRCRain_OccDepthTex` | `sampler2D` | 512×512 Orthographic Depth RenderTexture (`RT_VRCRain_HeightDepth`) |
| `_UdonVRCRain_OccOrigin` | `float4` | `xyz` = Overhead Camera World Position, `w` = `1.0 / (2 * orthoSize)` |
| `_UdonVRCRain_OccRange` | `float4` | `x` = Near, `y` = Far, `z` = Depth Bias, `w` = Edge Softness |
| `_UdonVRCRain_Umbrella0..3` | `float4` | Up to 4 active open umbrellas: `xyz` = `ShelterCenter` world pos, `w` = Shelter Radius (`0` when folded/inactive) |
| `_UdonVRCRain_Foot0..5` | `float4` | 6 concurrent avatar footstep puddle ripple rings: `xyz` = World Pos, `w` = Age in seconds (`< 0` inactive) |
| `_UdonVRCRain_ShowBlockersInEditor` | `float` | Editor-only (`Camera.onPreCull`): `1.0` solely in Edit-Mode SceneView when preview is toggled on; strictly `0.0` in GameView, Play Mode, Mirrors & VRChat |

---

## 2. Roof Occlusion vs. Umbrella Shelter Split

To stay physically plausible in VRChat:
- **Static Building Roofs & Unlimited No-Rain Air-Walls (`VRCRain_SampleBuildingRoofNormal` / `VRCRain_SampleBuildingRoofOnly`)**:
  - Samples `_UdonVRCRain_OccDepthTex` with 4-tap PCF soft edges and horizontal normal bias for vertical walls.
  - Combines seamlessly with arbitrary numbers of `VRCRain_NoRainZone` cubes/cylinders/custom meshes (`VRCRain/Utility/NoRainBlocker`): its `Queue = AlphaTest+49` (2499) + `ForceNoShadowCasting` + `LightMode = Always` depth-only pass writes into `RT_VRCRain_HeightDepth` ONLY when `unity_OrthoParams.w > 0.5 && abs(UNITY_MATRIX_V[2].y) > 0.998 && length(_WorldSpaceCameraPos - _UdonVRCRain_OccOrigin.xyz) <= 0.50`, guaranteeing unlimited count, arbitrary 3D shapes/rotations, 0 real light shadows, 0 `_CameraDepthTexture` pollution, and 0 pixels in Game/VRChat/Mirrors.
  - Drives **all surface wetness, puddles, slope/wall runoff, non-destructive wet overlays, and foliage soaking/wind sway** — indoor areas stay dry & still, while carrying an umbrella outdoors **never** blow-dries wet streets or erases puddles.
  - Also used by `VRCRain_UmbrellaRimDrip.shader` & `M_VRCRain_UmbrellaRimDrop.mat` so umbrella drips vanish indoors without self-clipping outdoors.
- **Dynamic Open Umbrellas (`VRCRain_SampleUmbrellaExposure`, combined in `VRCRain_SampleRoofExposure`)**:
  - Shields **in-air falling rain (`RainStreak`, `ParallaxRainShells`)**, **3D ground splashes (`GroundSplash`)**, and **active horizontal puddle raindrop impact ripples** directly beneath an open umbrella canopy (`dy ∈ [-0.10, 4.2]`, wind-shifted slightly downwind).
  - Automatically disabled (`w = 0`) when the umbrella is folded shut via `VRCRainUmbrellaController`.

---

## 3. Shader Suite (12 Self-Contained PCVR D3D11 Shaders)

| Shader Name | File | Purpose |
| :--- | :--- | :--- |
| `VRCRain/Atmosphere/VolumetricRainFog` | `VRCRain_VolumetricRainFog.shader` | Depth-aware 3D Houdini noise raymarched storm fog + Mie lightning scatter |
| `VRCRain/Atmosphere/ParallaxRainShells` | `VRCRain_ParallaxRainShells.shader` | Multi-shell distant rain cylinders + 2-layer airy zenith planes (no zenith hole) |
| `VRCRain/Particle/RainStreak` | `VRCRain_Streak.shader` | Garg & Nayar optical refraction near-field streaks, clusters & jewel drops |
| `VRCRain/Particle/GroundSplash` | `VRCRain_Splash.shader` | 3D FLIP crown splashes & beads lock-stepped to analytical Voronoi ripple grid |
| `VRCRain/Particle/RoofEaveDrip` | `VRCRain_RoofDrip.shader` | 6×6 Houdini loop eave water curtains with wind sway & GrabPass refraction |
| `VRCRain/Surface/LitWetSurface` | `VRCRain_WetSurface.shader` | Standard PBR wet surface: mirror puddles, 3-layer ripples, footstep wakes, 5-layer downhill Houdini Flow + 1K Optical Flow |
| `VRCRain/Overlay/WetRainOverlay` | `VRCRain_WetOverlay.shader` | Non-destructive single-pass Premultiplied-Alpha rain overlay (wet darkening, cubemap + 4-point-light specular, ripples, footsteps & 5-layer downhill wall streams) for `lilToon` / `lilPBR` / `Poiyomi` / custom shaders |
| `VRCRain/Utility/NoRainBlocker` | `VRCRain_NoRainBlocker.shader` | Unlimited-count indoor No-Rain air-wall writing exclusively into `OverheadOcclusionCamera` depth (`ForceNoShadowCasting`, invisible in Game/VRChat, translucent cyan wireframe in Edit-Mode SceneView) |
| `VRCRain/Terrain/LitWetTerrain` | `VRCRain_TerrainWetSurface.shader` | 4-splat Unity Terrain wetness + constant-vector 4-cardinal downhill flow + shared-sampler 1K Optical Flow (<= 16 D3D11 samplers) |
| `VRCRain/Foliage/LitWetFoliage` | `VRCRain_WetFoliage.shader` | Double-sided cutout wet foliage with storm wind sway, raindrop patter tremor & subsurface backlit glow |
| `VRCRain/Props/ClearUmbrellaCanopy` | `VRCRain_ClearUmbrellaCanopy.shader` | Self-contained hydrophobic PVC canopy refraction + 1K Optical Flow (`_FLOW_OPTICALFLOW_ON`) sharing `GrabPass { "_VRCRainWindowGrab" }` |
| `VRCRain/Props/UmbrellaRimCurtain` | `VRCRain_UmbrellaRimDrip.shader` | World-gravity 8-rib-tip hanging umbrella drips with tilt-weighted runoff |

---

## 4. Houdini 22 Procedural & Offline Baking Scripts (`Tools/Houdini/`)

All textures, 3D volume fog, flipbooks, and umbrella/shrub meshes can be regenerated cleanly from Houdini 22 (`hython <script.py>`). All paths resolve relative to the repository root:

| Script | Generated Outputs |
| :--- | :--- |
| `bake_vrc_rain_houdini.py` | 3D volume noise, bokeh/streak/puddle core textures |
| `bake_vrc_rain_v5_extras.py` | Micro wind normal & cluster extras |
| `bake_houdini_flip_v6.py` | 8×4 side & top-down 3D FLIP splash crown flipbooks |
| `bake_houdini_eave_v8.py` | 6×6 seamless eave curtain top & falling loop sheets |
| `bake_houdini_rain_v8.py` / `bake_houdini_v12_assets.py` | Multi-drop 4-way & rain cluster atlases |
| `build_clear_umbrella_v11.py` | Zero-twist Bishop-frame umbrella OBJs + 3-pose constant-arc-length kinematic morph binaries (Open / Mid / Folded) & 4-bar sliding runner |
| `bake_umbrella_rain_h22.py` | Curved-PVC hydrophobic 5-tier 2DArray (`T_VRCRain_UmbrellaFlowArray_2K.png`), 1K swept-capsule Optical Flow array (`T_VRCRain_UmbrellaMotionArray_1K.png`) & impact atlas (`T_VRCRain_UmbrellaImpact_2K.png`) |
| `build_demo_foliage_v13.py` | Sample botanical leaf Albedo/Normal maps & rooted courtyard shrub mesh |
