# Rendering

Weather, fog, clouds and precipitation layer built on URP 17.3 (Unity 6000.3.26f1). The assembly owns a small set of runtime components plus one static shader-global layer: weather volumes feed fog and precipitation, a time-of-day controller feeds sky and cloud state, and custom shaders include shared HLSL to consume the globals. The weather components do not use URP `Volume` overrides; the drunken-vision effect (also under `Resources/`) is the one part driven by a `Volume` profile and renderer features.

## Contents

- `Runtime/` — assembly `ChasseGalerie.Rendering` (`rootNamespace` `ChasseGalerie.Rendering`, no assembly references, `autoReferenced` on). Contains `WeatherSystem`, `WeatherVolume`, `WeatherNightSource`, `GradientFog`, `GradientFogSettings`, `CloudSystem`, `CloudLayer`, `CloudShadows`, `CloudState`, `PrecipitationRenderer`, `PrecipitationMeshBuilder`, `PrecipitationState`, `FogVolumeAnimator`, `SpaceEnvironment`.
- `Editor/` — assembly `ChasseGalerie.Rendering.Editor` (editor-only, references `ChasseGalerie.Rendering` and both Artifice Toolkit assemblies). Contains `ChasseGalerieLitShaderGUI`, `ChasseGalerieMaterialMigration` (plus the `ChasseGalerieMaterialPolicy` postprocessor) and `ChasseGalerieMaterialValidatorModule`.
- `Assets/_ChasseGalerie/Rendering/Resources/` — `GradientFog.hlsl`, `CloudShadows.hlsl`, `CloudPlane.shader` + `CloudPlane.mat`, `WeatherPrecipitation.shader`, `ChasseGalerieLit.shader`.
- `Resources/` — `DrunkenVision.shader` + `M_DrunkenVision.mat`, a full-screen blit effect driven by the `FullScreenPassRendererFeature` entries inside `Standalone Preset.asset` and `Android Preset.asset`. It sits outside both asmdefs and is not referenced by any code in this assembly.

Consumers: `ChasseGalerie.Gameplay` and `ChasseGalerie.ProceduralTerrain` reference the runtime assembly. The dependency direction is one-way; nothing here references them.

## Weather system

`WeatherSystem` is a `[DefaultExecutionOrder(200)]` `MonoBehaviour` with `[DisallowMultipleComponent]`.

- Volumes register themselves in `WeatherVolume.OnEnable` / `OnDisable` into a static list. In play mode the first registration lazily creates a `[Weather System]` GameObject (with `DontDestroyOnLoad`) if no system exists, so neither shipped scene contains the component.
- A duplicate system destroys its own GameObject in `Awake`. Statics are cleared on `SubsystemRegistration` so domain reloads and play-mode entry start clean.
- `LateUpdate` resolves a camera (`Camera.main`, else the first active camera), then scores every active volume with `EvaluateWeight(cameraPosition)`: box distance using the volume's local scale `size`, clamped by `blendDistance`. Weight is `0` outside the box and reaches `1` once the camera is inside by `blendDistance`. The volume with the highest `priority` wins; ties go to the larger weight.
- `WeatherNightSource` implements `IWeatherNightSource` and claims the single static `WeatherSystem.NightSource` slot in `OnEnable`; the last enabled source wins. Without a source, night factor is derived from `RenderSettings.sun` (or the brightest directional light) elevation: `1 - SmoothStep(0,1,InverseLerp(-0.08,0.25,-forward.y))`. The sun is re-searched at most every 2 seconds.
- Fog: non-exclusive volumes with `overrideFog` are blended as a weight-normalised average of colour, density and haze, so overlapping volumes do not stack density. If the dominant volume has `exclusiveFog`, only that volume contributes, and only while it is the dominant one. The result is smoothed with `1 - exp(-responseSharpness * deltaTime)` before being pushed through `GradientFog.SetWeather`.
- Precipitation: only the dominant volume contributes, via `WeatherVolume.BuildState(weight, particleCapacity)`. The target state is `PrecipitationState.Lerp`-ed with the same smoothing factor.
- Clouds are not touched here. `CloudState` is written only by `TimeOfDayController`.

`WeatherVolume` also exposes `SetFogColors` / `SetFogDensity`, which `FogVolumeAnimator` uses.

## Fog

`GradientFog` is a static class that owns global shader state (no Volume framework involvement).

- Globals: `_GradientFogSunColor`, `_GradientFogOppositeColor`, `_GradientFogWeatherColor`, `_GradientFogWeatherZenithColor`, `_GradientFogWeatherGroundColor`, `_GradientFogWeatherAbsolute`, `_GradientFogSunAzimuth`, `_GradientFogSunDirection`, `_GradientFogScatterTint`, `_GradientFogScatterStrength`, `_GradientFogScatterPower`, `_GradientFogDensity`, `_GradientFogWeatherDensity`, `_GradientFogHeightFalloff`, `_GradientFogBaseHeight`, `_GradientFogWeatherWeight`, `_GradientFogDistanceStart`, `_GradientFogDistanceEnd`, `_GradientFogZenithColor`, `_GradientFogGradientPower`, `_GradientSkyAmbientIntensity`, `_GradientGroundBounceColor`, `_GradientGroundBounceStrength`. A static constructor installs defaults before any scene loads.
- Writers: `TimeOfDayController` calls `SetSky`, `SetSkyGradient`, `SetSkyAmbient`, `SetGroundBounce`; `GradientFogSettings` calls `SetFog`; `WeatherSystem` calls `SetWeather` (and `ClearWeather` on destroy); `ProceduralTerrainWorld` calls `SetDistance`.
- `GradientFogSettings` is `[ExecuteAlways]` and applies on `OnEnable` and `OnValidate`, so height-fog density, base height, falloff and the fake-scatter lobe can be tuned in the editor without entering play mode. Colours are converted to linear when the project uses linear colour space.
- `WeatherSystem` composes the weather tint: with `absoluteFog` the volume colour is used directly; otherwise it is multiplied by the average of `GradientFog.SkyColor` and `SkyOppositeColor`, so fog matches the sky backdrop. Zenith is `0.75x` of the tint in absolute mode and the ground tint falls back to the same tint unless the volume supplies `fogGroundColor` (used for the hell-orange ground in `MainScene`).
- Distance fog: `SetDistance(start, end)` feeds `_GradientFogDistanceStart/End`. `GradientFog.hlsl` exposes `GradientDistanceFade`, which returns `0` while `end <= 0` and ramps `start..end` to full opacity otherwise. `ApplyGradientFogDistance` applies height fog and then this wall, blending to the same weather colour.
- `ProceduralTerrainWorld` (`driveHorizonFog`, `fogStartRatio`, `fogEndRatio`) drives `SetDistance` from `ringRadius * tileSize`, and the same computed end distance is returned by `PointRenderDistance`, so the fog wall and streamed point coverage move together. `FogClipRadius` and `FogClipSphere` expose that distance and a viewer-centred sphere for spawners and culling. Teardown resets to `SetDistance(0, 0)`.
- `FogVolumeAnimator` requires a `WeatherVolume`, caches its density in `Awake`, and in `Update` Perlin-drives an ember-to-blood colour sweep, a flame-to-flame-tip ground colour and a `densityVariation` pulse through `SetFogColors` / `SetFogDensity`.

## Clouds

`CloudSystem` is `[ExecuteAlways]` and authors layered cloud planes, not a volumetric system.

- Serialized `LayerSettings[] layers` (default `Clouds Low` at 1200 m, `Clouds High` at 1800 m) with name, height, scale, opacity, drift scale, thickness, depth, softness, fade near/far and horizon fade. `EnsureLayers` creates one child GameObject per entry with `MeshFilter`, `MeshRenderer` and `CloudLayer`, sharing one material.
- Material: `cloudMaterial`, else `Resources/CloudPlane.mat`, else a runtime material from `Shader.Find("ChasseGalerie/CloudPlane")` (with `_CloudNoise` copied from `RenderSettings.skybox` if present). The shared material is never per-layer duplicated; `CloudLayer.Tick` writes `MaterialPropertyBlock` values each frame.
- `CloudLayer` keeps a generated quad whose vertices span +/-20000 units (`BuildPlane`) at `height`, centred on the camera's XZ, and scales it with altitude (`max(20000, altitudeGap * 14) / 20000`). Its vertex shader forces `positionCS.z = w * UNITY_RAW_FAR_CLIP_VALUE`, so the plane always renders at the far plane; the pass is `Transparent`, `ZWrite Off`, `Cull Off`.
- `CloudLayer` reads `CloudState` (`LitColor`, `ShadowColor`, `Coverage`, `Density`, `Opacity`, `LightDirection`, `Drift`, `SecondaryDrift`, `RotationDegrees`) and converts drift/rotation into the `_CloudDrift` / `_CloudRotation` vectors. `CloudState` has private setters and one writer, `TimeOfDayController`.
- `CloudSystem` ticks children from `Update` in play mode and from `EditorApplication.update` in edit mode (using `timeSinceStartup` deltas), so cloud drift is visible in the scene view.
- `CloudShadows` publishes a low-frequency shadow mask derived from the lowest `CloudLayer` (`LayerHeight`): noise texture, scale, drift, rotation, plus `CloudState.Coverage`, `Density`, `Opacity * layer opacity` and the `shadowStrength` field. `castShadows = false`, a null layer or zero strength calls `Disable`. Consumers sample `CloudShadowAttenuation(positionWS)` from `CloudShadows.hlsl`.
- Renderers are configured with shadow casting off, receive-shadows off, and light/reflection probes off.

## Space

`SpaceEnvironment` (`Runtime/SpaceEnvironment.cs`) is a `MonoBehaviour` placed on the `Space` object in `MainScene` and shipped disabled. `DestinationVictory` calls `Begin(VictoryFloatSeconds)` when the win climb starts.

- It writes four `StylizedSky` properties on `RenderSettings.skybox` every `LateUpdate` while enabled: `_StarDensity`, `_AtmosphereColor`, `_AtmosphereIntensity` and `_AtmosphereSharpness`.
- Stars blend in over the duration passed to `Begin` (or `fadeSeconds` when the component is simply enabled), so they light up during the climb instead of popping once space is reached.
- `_StarDensity` (0..1) lowers the star smoothstep cutoff in the shader, so more cells of the same star field pass the test and become visible without reshuffling the stars already on screen.
- The atmospheric limb is altitude-gated: it stays at zero up to the highest `CloudLayer.LayerHeight` found at enable time, then ramps to full over `atmosphereRiseHeight` metres above it, so it never shows while the player is below the clouds.
- `_AtmosphereIntensity` / `_AtmosphereSharpness` draw a thin blue line at the horizon with a soft halo, the stylized stand-in for a planetary atmosphere seen from orbit. It picks up `0.6..1` of the current sun elevation, so it dims slightly at night.
- `OnDisable` restores `_StarDensity` and `_AtmosphereIntensity` to 0, so disabling the component returns the sky to its normal look.

## Precipitation

- `PrecipitationMeshBuilder.Build(particleCapacity)` builds one mesh with `particleCapacity` 10-sided fans (11 vertices each), deterministic from `System.Random(9176)`. UV0 holds the per-particle seed, UV1 holds size/speed/phase meta. Index format switches to `UInt32` above 65535 vertices.
- `PrecipitationRenderer` is internal, constructed by `WeatherSystem.Awake` with `particleCapacity` (default 8192, serialized on `WeatherSystem`). It loads `Resources/WeatherPrecipitation`, creates a `DontDestroyOnLoad` `[Weather Precipitation]` object holding the mesh, and keeps the `MeshRenderer` disabled until the state has density and radius.
- No GPU instancing: one combined mesh is drawn with a single `MeshRenderer`, and all motion is computed per vertex in `WeatherPrecipitation.shader`. Particles wrap inside a box of `2 * viewDistance` x `viewDistance` x `2 * viewDistance` centred on the anchor; `_Time.y` drives fall and wind, sine/cosine terms add turbulence, and `step(seed.w, density)` drops particles to hit a target count.
- Camera-follow: the root object is moved to the camera position every frame while `_WeatherAnchor` is set to the same position, so the box travels with the viewer. Radius is clamped in screen space (`MaxPixelRadius = 10`), faded near the camera (`NearFade = 0.35`) and at the box edge (20% of the smallest box dimension).
- Rain and snow share the shader; `WeatherKind` only selects parameters: rain uses 5200 particles at radius `0.012`, fall speed `11`, turbulence `0.06`, stretch `rainStretch`, view distance 16 and a cooler colour; snow uses 6000 at `0.04`, speed `1.4`, turbulence `0.45`, stretch `1`, view distance 14. `WeatherVolume.BuildState` multiplies density by the volume weight and stretch by `rainStretch` only for rain.
- `PrecipitationState.Lerp` interpolates every field, including colours and wind, so weather transitions ease instead of snapping.
- The fragment shader lerps `_WeatherColor` to `_WeatherNightColor` by `_WeatherNightFactor`, lights the drop with `SampleSH` plus the main light, and applies URP fog via `ComputeFogFactor` / `MixFogColor`.

## Materials and shader GUI

- `ChasseGalerieLit.shader` (`ChasseGalerie/Lit`) is the project's opaque lit shader; its `CustomEditor` points at `ChasseGalerie.Rendering.Editor.ChasseGalerieLitShaderGUI`. The GUI draws the default inspector, then for each selected material calls `ChasseGalerieMaterialMigration.SyncKeywords` and shows a help box when `_NormalMapToggle` is on without a `_BumpMap`.
- `ChasseGalerieMaterialMigration` converts URP `Lit`, `Simple Lit` and the three `Autodesk Interactive` shaders to `ChasseGalerie/Lit` by copying base map/tiling, colour, metallic, smoothness/glossiness, alpha clip, cull, normal map and emission, then resetting keywords and setting the render queue to `AlphaTest` when clipping. Transparent materials (surface type or transparent keywords) are skipped with a warning.
- Enforced roots are `Assets/_ChasseGalerie` and `Assets/AssetStore`; `Assets/Samples`, `Assets/VRTemplateAssets`, `Assets/TextMesh Pro`, `Packages` and `Library` are ignored.
- `ChasseGalerieMaterialPolicy` is an `AssetPostprocessor`: on import of a `.mat` under an enforced root it syncs keywords or converts, unless the `ChasseGalerie.Materials.AutoConvert` EditorPref is off (default on) or the change came from a domain reload.
- Menu items under `Chasse Galerie/Materials/`: convert selection, convert all game and Asset Store materials, sanitise normal-map keywords across all materials, and toggle auto-convert.
- `ChasseGalerieMaterialValidatorModule` is an Artifice validator module (`OnFullScanOnly = true`) that scans renderers in the open scene plus every enforced `.mat` asset. Banned shaders become warnings with a one-click fix when the material is a persistent, non-transparent asset, and errors when it is embedded, transparent or not a `.mat` asset at all. Enabled-but-missing normal maps get a warning with a `SyncKeywords` fix.

## Configuration

All components are added from `Add Component > Chasse Galerie/Rendering/...`; none are URP Volume overrides.

- `Weather System`: `particleCapacity` (8192) and `responseSharpness` (5). Optionally place one to control execution; otherwise it is created at runtime.
- `Weather Volume`: `kind` (Snow/Rain), `priority`, `size`, `blendDistance`. Precipitation fields `particleCount`, `particleRadius`, colour/night colour, `fallSpeed`, `wind`, `turbulence`, `rainStretch`, `viewDistance`. Fog fields `overrideFog`, `fogColor`, `fogNightColor`, `fogGroundColor`, `fogDensity` (extinction per metre added to the base), `fogHaze`, `exclusiveFog`, `absoluteFogColor`. Changing `kind` in the inspector applies the kind preset and overwrites the precipitation values.
- `Weather Night Source`: a single `nightFactor` slider, overrideable from code.
- `Gradient Fog Settings`: `density`, `baseHeight`, `heightFalloff`, `scatterStrength`, `scatterPower`, `scatterTint`.
- `Cloud System`: `cloudMaterial`, `castShadows`, `shadowStrength`, and the `layers` array (the array only builds children when the object has none).
- `Fog Volume Animator`: ember/blood/flame/flame-tip colours, `cycleSeconds`, `flameSeconds`, `densityVariation`; requires a `WeatherVolume`.
- Shipped setup: `MainScene.unity` has a `Cloud System`, a `Gradient Fog Settings` with density 0 (weather supplies all density), and three volumes — `Weather` (global snow, no fog override), `Sky Storm` (large rain volume, priority 10, full haze) and `Hell Weather` (30 m exclusive fog volume, priority 100, animated by `Fog Volume Animator`). `Canoe.unity` has a `Cloud System`, a `Gradient Fog Settings` with density 0.003, and one global snow volume.

To author a zone: place a `Weather Volume`, size the box around the area, raise `priority` above ambient volumes, pick Snow or Rain, and enable `overrideFog` only if the zone should change fog. Use `exclusiveFog` for a fully self-contained look and `absoluteFogColor` only with it.

## Gotchas

- Everything assumes URP: custom passes declare `"RenderPipeline" = "UniversalPipeline"` and include URP shader libraries. URP fog is left off in both shipped scenes (`RenderSettings.fog: 0`), so atmospheric fog only appears in shaders that include `GradientFog.hlsl`.
- `GradientFog.hlsl` calls `GetCameraPositionWS()`, so include it after `Core.hlsl`. `CloudShadows.hlsl` samples `_CloudShadowNoise` as a global texture, so something must call `CloudShadows.Publish` each frame; otherwise `_CloudShadowEnabled` stays 0 and the attenuation is a no-op.
- Fog and weather are global mutable shader state. Any system that writes the same properties competes; `WeatherSystem.OnDestroy` is what resets weather density/weight to zero.
- Only the dominant volume drives precipitation. Overlapping non-exclusive fog volumes are averaged, so adding a second volume does not thicken fog.
- `absoluteFogColor` is ignored unless the volume also has `exclusiveFog` and is dominant; `fogGroundColor` is only consumed on the exclusive path.
- Weather fog and precipitation are play-mode only (`WeatherSystem` has no `[ExecuteAlways]`); base fog from `GradientFogSettings` applies in the editor and cloud drift animates there, and both write the same globals as play mode.
- `WeatherVolume.OnValidate` overwrites precipitation tuning whenever `kind` changes, so set the kind before tuning.
- `ProceduralTerrainWorld.driveHorizonFog` couples fog distance to streamed point generation: raising `fogEndRatio` makes the fog wall, point render distance and culling radius all larger, costing memory and draw work.
- `CloudSystem` only builds layers when it has no children; deleting children regenerates them from the array, and a null `cloudMaterial` falls back to `Resources/CloudPlane`.
- Editor-only code (auto-convert, validator, shader GUI) never ships in builds; stale keywords on materials created outside the editor postprocessor path must be fixed with the sanitise menu item.
- Precipitation requires `Resources/WeatherPrecipitation`; if it is missing, the renderer logs an error once and stays disabled.
- With no active camera, `WeatherSystem` returns early: fog stops updating and precipitation freezes at its last state.

## Key files

| File | Purpose |
| --- | --- |
| `Runtime/WeatherSystem.cs` | Volume registry, dominant selection, fog/precipitation state, camera and night resolution |
| `Runtime/WeatherVolume.cs` | Box zone, weights, kind presets, per-volume weather values, precipitation state builder |
| `Runtime/WeatherNightSource.cs` | Overrides the night factor used by fog colours and precipitation tinting |
| `Runtime/GradientFog.cs` | Static fog/sky/scatter shader globals and distance-fog setters |
| `Runtime/GradientFogSettings.cs` | `[ExecuteAlways]` authoring of base fog and scatter |
| `Runtime/FogVolumeAnimator.cs` | Perlin colour and density animation for a `WeatherVolume` (used by the exclusive fog volume) |
| `Runtime/CloudSystem.cs` | Cloud layer setup, ticking, shadow publishing |
| `Runtime/CloudLayer.cs` | Plane mesh, camera follow, material property block, `CloudState` binding |
| `Runtime/CloudShadows.cs` | Global cloud shadow mask |
| `Runtime/CloudState.cs` | Static cloud appearance/drift state written by time of day |
| `Runtime/SpaceEnvironment.cs` | Space-only sky overrides: extra stars and an atmospheric limb glow |
| `Runtime/PrecipitationRenderer.cs` | Owns the precipitation mesh, material and renderer; writes shader globals |
| `Runtime/PrecipitationMeshBuilder.cs` | Deterministic fan mesh with seed and meta UV channels |
| `Runtime/PrecipitationState.cs` | Precipitation parameter struct and interpolation |
| `Assets/_ChasseGalerie/Rendering/Resources/GradientFog.hlsl` | Sky/fog/scatter/ambient functions and distance fade |
| `Assets/_ChasseGalerie/Rendering/Resources/CloudShadows.hlsl` | `CloudShadowAttenuation` |
| `Assets/_ChasseGalerie/Rendering/Resources/CloudPlane.shader` | Far-plane layered cloud pass |
| `Assets/_ChasseGalerie/Rendering/Resources/WeatherPrecipitation.shader` | Vertex-animated precipitation billboards |
| `Assets/_ChasseGalerie/Rendering/Resources/ChasseGalerieLit.shader` | Project opaque lit shader, includes fog and cloud shadows |
| `Editor/ChasseGalerieLitShaderGUI.cs` | Custom inspector for `ChasseGalerie/Lit` |
| `Editor/ChasseGalerieMaterialMigration.cs` | Shader conversion, keyword sync, import postprocessor, menu items |
| `Editor/ChasseGalerieMaterialValidatorModule.cs` | Artifice validator module for material policy |

## Related docs

- [Procedural Terrain](../ProceduralTerrain/README.md) — terrain rendering, streaming and point LODs, including the far-distance silhouettes that end at the fog wall.
- [Chunk Format](../Terrain/Docs/ChunkFormat.md) — binary terrain chunk layout for the meshes drawn by the terrain shaders that use these includes.
- [Config Registry](../../../Docs/Config.md) — gameplay config framework; rendering values are serialized on the components above, not registered there.
