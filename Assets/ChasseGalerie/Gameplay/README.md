# Gameplay

The Gameplay assembly (`ChasseGalerie.Gameplay`, namespace `ChasseGalerie.Gameplay`) owns the run itself: a countdown clock that walks the sky from a start hour to a deadline, a procedurally placed destination with a landing volume, canoe crash and game-over handling, seated player control and ejection, drunkenness, ambience, and the storm, time-of-day and candle feedback. A run ends in `Completed` when the canoe settles inside the destination `GoalVolume`; it ends in `Lost` when the deadline passes without arrival, or when the canoe crashes into terrain or an obstacle. The assembly references `ChasseGalerie.ProceduralTerrain`, `ChasseGalerie.Rendering`, `CanoeSystem`, Zenject, XR Interaction Toolkit, Input System, `ConfigRegistry` and `Meta.XR.Audio`.

## Contents

| Folder | Owns |
| --- | --- |
| `DI/` | `ConfigInstaller` (registry → Zenject bindings) and `GameplayInstaller` (scene components, audio services, control mode). |
| `GameLoop/` | `GameLoopService` state machine and clock, `GameLoopConfig`, `GoalVolume` landing trigger. |
| `Destination/` | `DestinationConfig`, `DestinationGoal` placement, `DestinationTrail` guidance, `DestinationVictory`, `GoalTree`. |
| `Player/` | `PlayerCharacter`, `PlayerConfig`, `StationaryControls`, `DesktopControls`, `PlayerEjection`, `FixedHeadPosition`, `SeatedXrSimulator`. |
| `Crash/` | `CanoeCrashSequence` game-over sequence plus the two collision detectors. |
| `Drunk/` | `AlcoholismComponent`, `AlcoholismFailsafeComponent`, `BeerBottle`. |
| `Audio/` | Ambisonic bed, location layers, room acoustics, paddle and drink one-shots, `AudioConfig`. |
| `Storm/` | `SkyStorm` and `StormConfig`. |
| `TimeOfDay/` | `TimeOfDayController` sky, sun, moon, stars, clouds, ambient and fog. |
| `Feedback/` | `ScreenFader`, `CandleBurn`. |
| `Flock/` | `FlyingObstacle`, `FlyingObstacleController` (new, in progress). |
| `Editor/` | `ChasseGalerie.Gameplay.Editor` assembly with `TimeOfDayControllerEditor`. |

`Audio` types sit in `ChasseGalerie.Gameplay.Audio`; `FlyingObstacle` sits in `ChasseGalerie.Gameplay.Flock`.

## Game loop

`GameLoopService` is a `MonoBehaviour` injecting `GameLoopConfig`. `GameLoopState` has four values: `Idle`, `Running`, `Lost`, `Completed`.

- `Start()` zeroes elapsed time and `Progress`, calls `timeOfDay.SetTimeOfDay(_config.StartHour)`, enters `Running` and raises `ClockUpdated(0f)`.
- `Update()` only runs while `Running`. If `crashSequence.IsActive` it switches to `Lost` and returns, so the clock freezes.
- Otherwise it adds `Time.deltaTime`, sets `Progress = Clamp01(elapsed / ClockDurationSeconds)`, calls `timeOfDay.SetTimeOfDay(Lerp(StartHour, DeadlineHour, Progress))`, raises `ClockUpdated(Progress)`, and at `Progress >= 1` calls `ResolveDeadline()`.
- `ResolveDeadline()` completes the run if the serialized `goalVolume.Reached` is true; otherwise it sets `Lost` and calls `crashSequence.Begin()`.
- `NotifyGoalReached()` moves `Running` to `Completed`; `GoalVolume.Settle()` and `DestinationVictory.FloatToSpace()` call it.
- `SeekToHour(float)` is subscribed to `TimeOfDayController.TimeSeeked`, so the editor preview slider converts an hour back into `Progress`/elapsed time and can still resolve the deadline.

The loop exposes no reset or restart method. `GameLoopConfig` holds `StartHour`, `DeadlineHour` (6), `ClockDurationSeconds` (180), all crash tuning (`CrashAcceleration`, `CrashTurnStrength`, `CrashLookAhead`, `CrashTimeoutSeconds`, landing restitution/friction/spin, `CrashSettleSeconds`, `CrashBlurSeconds`), `TeleportOffset`, fade timings and the candle minimums.

`GoalVolume` is `[DisallowMultipleComponent]` and builds its own trigger `CapsuleCollider` from `DestinationConfig.ArrivalRadius` / `ArrivalMaxHeight`. `Configure(Rigidbody, ProceduralTerrainWorld, DestinationConfig, GameLoopService)` caches `CanoeDriver`, `CanoeTerrainCollision` and `CanoeObstacleCollision` from the body. `FixedUpdate` runs a manual capsule containment test on the canoe position; on entry `BeginApproach()` disables the driver and both collision detectors and clears gravity/damping. `TickApproach()` slides the canoe horizontally toward a resting spot `max(10, TreeRadius + 6)` from the volume centre at 6 m/s, eases altitude toward `ground + LandingRestHeight` capped by `LandingDescentSpeed`, damps velocity and uprights rotation. At altitude ≤ 0.08 it calls `Settle()`, which sets `Reached`, notifies the loop and raises `Landed`.

`DestinationGoal` (`[Inject] DestinationConfig`, `[Inject] GameLoopService`) resolves the destination in `Start()`: the assigned `destinationCity` position, or a random point between `MinDistance` and `MaxDistance` from the canoe seeded by `world.seed ^ 0x5EED`, validated with `world.HasData` over up to 32 attempts. It then configures or creates the child `GoalVolume`, builds `GoalTree`, creates `DestinationTrail` and registers `world.AddPointExclusion(TreeClearRadius, OtherClearRadius)`. Its `Reached` event fires once from `OnLanded`, which also deactivates the trail.

`DestinationTrail` is a runtime `ParticleSystem` (max 512 motes) that lays `TrailMotes` particles along the line from 1.4 m above the canoe toward the goal, drifting by `TrailSpeed` with a sine flutter; it builds a synthetic radial mote texture and additive/URP unlit material, and clears itself when the goal is closer than 2 m.

`DestinationVictory` requires `DestinationGoal` and injects the config, `TimeOfDayController`, `GameLoopService` and `PlayerCharacter`. On `Reached` it runs `FloatToSpace()`: notify the loop, disable `CanoeDriver` and `PlayerEjection`, set `PlayerCharacter.MovementLocked` so the view stays controllable while the canoe inputs are dead, detach the player rig, start `SpaceEnvironment.Begin(VictoryFloatSeconds)` so the space sky fades in during the climb, ease the player straight up from its position to the `space` object's height, and rotate the clock toward `VictoryNightHour`.

`GoalTree.Build(parent, position, config, seed)` creates the "Christmas Tree" object with procedural cone, cylinder and sphere meshes: trunk, `TreeTiers` foliage cones, `BaubleCount` spheres from `BaubleColors`, `LightCount` bulbs with at most 8 point lights, and a star sphere plus star light. Materials and meshes are created at runtime and destroyed in `OnDestroy`.

## Player

`PlayerCharacter` injects `PlayerConfig` and exposes `Head` (first child `Camera`). `Recenter()` yaws the rig so the head's flat forward matches the parent's forward; it runs once in `LateUpdate` only when `AlignSpawnHeading` is enabled (off by default). `Look(yaw, pitch)` rotates the rig and clamps head pitch to `MaxLookPitch`. `ForceLookUp(degrees, duration)` locks the view and blends to a negative pitch; `ReleaseLook()` clears it.

`FixedHeadPosition` pins `transform.localPosition` every `LateUpdate`, so the eye stays at the seat instead of following room tracking; its `LocalPosition` property is read and restored by `PlayerEjection`. `SeatedXrSimulator` is editor-only and points `XRInteractionSimulator.targetedDeviceInput` at the left and right devices so simulator WASD moves the hands rather than the head.

`StationaryControls` (`[DefaultExecutionOrder(-100)]`) exits immediately when `PlayerConfig.UseDesktopControls` is true. Otherwise it reads `InputDevices` for head and hands, copies controller positions relative to the fixed head, writes `CanoeAttitude.PitchInput`/`RollInput` from the thumbsticks using `CanoeLiftConfig` deadzones, and recenters on the right controller's secondary button. While `PlayerCharacter.MovementLocked` is set it skips the thumbstick attitude and writes zeroed inputs, leaving head tracking intact.

`DesktopControls` only runs when `UseDesktopControls` is true: it locks the cursor, maps mouse delta to `PlayerCharacter.Look`, W/S to `CanoePropulsion.Paddle` scaled by `DesktopThrottle`, A/D to `CanoePropulsion.Steer` scaled by `DesktopTurn`, and the wheel to a persistent pitch trim or, with Shift, a roll impulse. When `PlayerCharacter.MovementLocked` is set it zeroes paddle, steer and attitude input and returns before the movement bindings, so the mouse still looks around.

Mode selection is shared: both scripts gate on `PlayerConfig.UseDesktopControls`, and `GameplayInstaller` binds `CanoeControlMode { UseOars = !UseDesktopControls }`, which `CanoeDriver` reads to take stroke and turn from `OarController` or from `CanoePropulsion`.

`PlayerEjection` handles death. `Eject(sourceVelocity)` detaches the rig, gives it inherited horizontal speed plus fixed up/side/forward speeds, adds a random tumble, then simulates gravity, ground contact through a `ProceduralTerrainWorld` sampler, camera clearance, and a timed death pose that uprights the body and calls `PlayerCharacter.ForceLookUp`. `HasLanded` reports contact; `Reboard()` restores parent, local pose, head height and releases the look lock.

## Crash

`CanoeCrashSequence` injects `GameLoopConfig`, `ScreenFader` and `AlcoholismComponent`, and finds its `Rigidbody`, `TerrainCollisionProbe`, `PlayerEjection`, renderers and lights in `Awake`.

- `IsActive` is true while `_diving`, `_running` or `_finished`.
- `Begin()` returns early if already active, disables `CanoeDriver` and starts the dive.
- While diving, `FixedUpdate` aims at the terrain height `CrashLookAhead` metres ahead, applies `CrashAcceleration` toward it and a turning torque scaled by `CrashTurnStrength`.
- `StartLanding()` triggers on the deepest contact or after `CrashTimeoutSeconds`: gravity is restored, `AlcoholismComponent.Drink(1f)` applies the death blur when `CrashBlurSeconds > 0`, the player is ejected with the body's velocity, and `ApplyImpactSpin()` adds impact torque with variance.
- Ground resolution samples the probe's local points against the terrain, pushes out penetration, applies restitution, ground friction and angular friction.
- `CrashRoutine()` waits `CrashSettleSeconds`, waits the blur time, fades out, teleports the body to `hell` plus `TeleportOffset`, hides canoe renderers/lights except the player's, reboards the player, sobers the player, holds black, then fades in and marks the sequence finished.

Two detectors call `Begin()`:

- `CanoeTerrainCollision` requires `TerrainCollisionProbe` and implements `ITerrainContactHandler`. It builds hull sample points from the hull renderer bounds (`hullLengthSamples` × `hullWidthSamples`, inset, lift), registers them on the probe, and fires after `armDelay` on any terrain contact.
- `CanoeObstacleCollision` implements `ITerrainPointHitHandler`. It ignores hits below `minImpactSpeed` (2 m/s) and before `armDelay`, spawns an impact burst (prefab or runtime particle burst) and then calls `Begin()`.

`GoalVolume.BeginApproach()` disables both detectors so the landing cannot be read as a crash.

## Drunk / alcoholism

`AlcoholismComponent` bridges the `Alcoholism` model (in `CanoeSystem`) to the view. It injects `Alcoholism`, `AlcoholismConfig` and `PlayerCharacter`, forwards `Drink(amount)` and `Sober()`, exposes `Level`, `Model`, `IsDrinking`, `MouthPosition` (head position plus `MouthOffset`) and raises `DrinkStarted` once per 0.25 s burst. In `Update` it ticks the model, sets the serialized vision `Volume.weight` to `Smoothed`, and writes the global shader floats `_DrunkenBlur`, `_DrunkenDiplopia`, `_DrunkenSwirl`, `_DrunkenWarp`; `OnDisable` zeroes all five.

The model itself supplies `StrokeMultiplier`, `SpeedLimitMultiplier`, `SteerAuthority` and `SteerWobble`, which `CanoeDriver` applies to stroke and turn each `FixedUpdate`. The crash sequence reuses the same path by drinking to full for the death blur and sobering afterwards.

`BeerBottle` requires `Rigidbody` and `XRGrabInteractable`. It keeps the body kinematic, allows only right-hand grabs through an `XRSelectFilterDelegate` (roots found under "Camera Offset" named "Right Controller" or "Right Hand"), snaps to the attach transform while held, and drinks when the bottle opening is within `SipDistance` of the mouth and tipped at least `SipTiltDegrees`, adding `DrinkRate * deltaTime`. Unheld bottles are simulated inside the canoe-local `ContainMin`/`ContainMax` box with `BottleDrag`, `BottleBounce` and `BottleUprightSpeed`.

`AlcoholismFailsafeComponent` keeps exactly one bottle available: it removes an unheld bottle that is `OverboardDrop` below the canoe or beyond `OverboardDistance` after `OverboardRemoveDelay`, and respawns it at `spawnPoint` once the canoe has been within `RespawnUprightAngle` of upright for `RespawnDelay`, instantiating through `DiContainer`. `Restart()` runs after scene load (`RuntimeInitializeOnLoadMethod`) to collapse duplicates.

## Audio

- `SoundAmbience` builds one looping `AudioSource` per stem (first-order ambisonic, 4 channels, warns otherwise), non-spatial with random start offsets, per-stem volume and drift. It follows the listener position with identity rotation so head tracking rotates the soundfield. Stems from `overlayFirstStem` onward form an overlay layer crossfaded against the base bed with equal-power `cos`/`sin` weights, driven by an `AmbienceVolume` or `SetOverlayTarget`. Its sources use priority 0 so the 32-real-voice budget never virtualizes the bed.
- `LocationAmbience` plays a single looping 2D clip scaled by `gain` × region weight (`AmbienceVolume`) with `fadeSeconds` and a slow drift, at priority 16.
- `AmbienceVolume` is the audio region primitive: a local box with `blendDistance` returning `EvaluateWeight` 0–1, plus a `Priority` value and gizmos.
- `RoomAcoustics` drives the single scene `MetaXRAudioRoomAcousticProperties` (listener-locked), switching between serialized `exterior` and `interior` presets (size, six material presets, clutter) when an `AmbienceVolume` weight crosses `switchThreshold`; `IsInterior` reports the state.
- `PaddleAudio` is an `IInitializable`/`IDisposable` service that creates two air and two accent 3D sources and plays them on `OarController.StrokeStarted(int side, float speed)`, positioned by `PaddleSideOffset`/`PaddleForwardOffset` with speed-mapped pitch and volume; the accent is skipped below `PaddleAccentThreshold`.
- `DrinkAudio` plays a 3D clip at `AlcoholismComponent.MouthPosition` on `DrinkStarted`, throttled by `DrinkCooldown` with `DrinkPitchJitter`.
- `ChurchBellToll` plays `AudioConfig.ChurchBellClip` once at the start of the run, when the clock strikes midnight; it holds for `ChurchBellHoldSeconds`, fades over `ChurchBellFadeOutSeconds`, and stops when the run ends.
- `ImpactAudio` also owns the flock audio: a small pooled set of crow and whoosh sources (`BirdVoices`), throttled globally by `BirdCrowCooldown` / `BirdWhooshCooldown` and played at priority 200. The flock no longer creates one source per bird, so bird count cannot exhaust the voice budget; when voices run out, birds are virtualized before ambience or impacts. `AudioConfig` holds the clips and tuning.

`PaddleAudio`, `DrinkAudio` and `ChurchBellToll` are bound with `BindInterfacesAndSelfTo(...).AsSingle().NonLazy()`; `SoundAmbience` is bound from the hierarchy.

## Storm, time of day, feedback

`SkyStorm` (`[DefaultExecutionOrder(300)]`, requires `WeatherVolume`) injects `StormConfig`, `CanoeDriver`, `CanoeCrashSequence` and `ProceduralTerrainWorld`. Each `FixedUpdate` it tracks a terrain-relative danger altitude (`TreeCanopyHeight + DangerMargin`) and safe altitude (`TreeCanopyHeight + ReleaseMargin`) and moves its `WeatherVolume` to match. When the canoe reaches the danger altitude and no crash is active, `Begin()` disables the driver and records the entry time. While active it applies wind gusts every `GustInterval` (`GustForce`) and `ApplyPitchGuidance` adds a `PitchDownAngle` nose-down bias to the player's own pitch target (the player keeps pitch control; with the default 30 degrees of max pitch, full stick back holds level flight) with `PitchGuidanceSpring` / `PitchGuidanceDamping` around the hull's right axis only, leaving roll and yaw untouched. After `PitchDownSeconds` it starts `ApplyDescent`: downward acceleration capped at `MaxDescentSpeed` plus horizontal drag. It releases at the safe altitude or after `TimeoutSeconds`, restoring the driver and clamping the descent speed to `ReleaseDescentSpeed`. It never calls the crash sequence itself; a storm descent can still end in a terrain crash.

`TimeOfDayController` is `[ExecuteAlways]` and serializes `timeOfDay` (0–24). `SetTimeOfDay` wraps the hour, moves the sun and moon, blends night/day/sunset sky colors, stars, cloud lighting and drift, ambient trilight, sun/moon light intensity and shadows, and updates `GradientFog`. In edit mode it previews at `previewHoursPerSecond`. `Hour` exposes the current value and `TimeSeeked` is raised by `SetPreviewTime`, which the custom inspector uses for runtime seeking.

`ScreenFader` builds a camera-parented quad with a runtime material and `FadeTo(alpha, duration)` using unscaled time with a generation guard; the crash sequence uses it for fade-out and fade-in. `CandleBurn` subscribes to `GameLoopService.ClockUpdated` and, as `Progress` rises, scales the candle toward `CandleMinScale` and dims its light toward `CandleMinLight` while keeping its base in place.

Interplay: in play mode the loop is the only clock writer through `SetTimeOfDay`; `CandleBurn` and the sky consume it, `DestinationVictory` briefly overrides it, and the storm is independent of time.

## Obstacles (Flock)

`FlyingObstacle` requires an `Animator`, plays the "Fly" state on enable, and injects `PlayerCharacter` (with a `FindFirstObjectByType` fallback). Birds are slow drifting obstacles, never interceptors: each one steers at `AdvanceSpeed` toward `head + lane * AdvanceAimKeep` with weak steering (`AdvanceSteering`, capped by `AdvanceMaxAcceleration`) and an explicit vertical pull of `AltitudeSpeed` toward the paddler's head. The canoe does nearly all of the closing, so the bird cannot follow a turn. It plays the 3D cue (`AudioConfig.CueClip`) once when it first comes within `CueDistance`, and removes itself once it is `DespawnBehindDistance` behind the canoe — a bird that gets passed can never catch up at canoe speed, so recycling it is what keeps the curtain ahead instead of forming an escort. Hits are tested in the player's frame (swept against the head's motion) so a fast canoe cannot tunnel past a slow bird, and only count inside the `AttackArcDegrees` front arc. The grab `Rigidbody`, `SphereCollider` and `XRGrabInteractable` are created lazily at `GrabSetupDistance`, so far birds carry no physics or interaction cost; grabbing destroys the bird with no VFX. A hit within `HitRadius` applies side roll/pitch, top pitch, linear and downward impulses to the player's parent `Rigidbody`, capped to `MaxImpactSpinDegrees` of total rotation from one hit, spawns a small black smoke pop (`BirdPopVfx`) and destroys that bird only. Renderers cast no shadows and the animator uses `CullCompletely` for the Quest 3S budget.

`FlyingObstacleController` is bound non-lazily by `GameplayInstaller` and ticks on a short random interval (`MinSpawnInterval`..`MaxSpawnInterval`) so it only refills birds that have been passed. Each tick spawns `MinFlockSize`..`MaxFlockSize` birds ahead of the canoe along its heading at `SpawnDistance` (0 falls back to the terrain `FogClipSphere`, which is the default so they emerge from the fog), with a random lane across `CurtainHalfWidth`, a `SpawnHeightSpread` altitude scatter and a `CurtainClearanceJitter` offset, clamped to `MinHeightAboveGround` so they do not start inside the terrain. The live count is capped by `MaxBirds`. `SpawnOnSphere(ClipSphere)` still spawns a single bird.

## Configuration & DI

`ConfigInstaller` reads a serialized `ConfigRegistry`, creates one `ConfigService` from `registry.Configs`, binds it as a single non-lazy instance, then binds every config by its concrete type (skipping nulls and `[RegisterConfig(EditorOnly = true)]`) with `IfNotBound()`.

`GameplayInstaller` binds `TimeOfDayController`, `ScreenFader`, `GameLoopService`, `CanoeCrashSequence`, `CandleBurn`, `GoalVolume`, `PlayerCharacter`, `AlcoholismComponent`, `CanoeDriver` and `SoundAmbience` from the hierarchy as singles, binds the `PaddleAudio`/`DrinkAudio` services non-lazily, and constructs `CanoeControlMode` from `PlayerConfig.UseDesktopControls`. Both installers sit on the `DI` GameObject in `Assets/_ChasseGalerie/Scenes/Canoe/Canoe.unity` and `MainScene.unity`.

Config assets live in `Assets/_ChasseGalerie/Settings/Configs/`, with `GameLoopConfig`, `DestinationConfig`, `PlayerConfig`, `StormConfig` and `AudioConfig` added by this assembly (`AlcoholismConfig` and the canoe configs come from `CanoeSystem`). The registry asset is `Assets/_ChasseGalerie/Settings/GameConfig.asset`.

Event flow:

- `GoalVolume.Landed` → `DestinationGoal.Reached` → `DestinationVictory.FloatToSpace` → `GameLoopService.NotifyGoalReached`.
- `GameLoopService.ClockUpdated` → `CandleBurn.Apply`.
- `TimeOfDayController.TimeSeeked` → `GameLoopService.SeekToHour`.
- `AlcoholismComponent.DrinkStarted` → `DrinkAudio`; `OarController.StrokeStarted` → `PaddleAudio`.
- `CanoeCrashSequence.Begin` from `GameLoopService.ResolveDeadline`, `CanoeTerrainCollision` or `CanoeObstacleCollision`; `GameLoopService.Update` then observes `IsActive` and enters `Lost`.

## Extension points

- New tuning: add a `ScriptableObject` with `[RegisterConfig("<Category>")]` under this folder; the asset is generated in `Settings/Configs/` and injected with `[Inject]`.
- New scene service: bind it in `GameplayInstaller` with `FromComponentInHierarchy()` or `FromInstance`, or add a new `MonoInstaller` next to the existing two.
- New win or lose rule: read `GameLoopService.Progress`, subscribe to `ClockUpdated`, call `NotifyGoalReached()`, or call `CanoeCrashSequence.Begin()`.
- New region behaviour: reuse `AmbienceVolume.EvaluateWeight` for audio layers, as `RoomAcoustics` and `LocationAmbience` do; `SkyStorm` uses a `WeatherVolume` from the Rendering assembly instead.
- New HUD or diegetic feedback: subscribe to `ClockUpdated`; follow `CandleBurn` for the pattern.
- New editor UI: add it to the `ChasseGalerie.Gameplay.Editor` assembly beside `TimeOfDayControllerEditor`.

## Key files

| File | Purpose |
| --- | --- |
| `ChasseGalerie.Gameplay.asmdef` | Runtime assembly definition and references. |
| `DI/ConfigInstaller.cs` | Registry → `ConfigService` → per-type bindings. |
| `DI/GameplayInstaller.cs` | Scene service bindings and `CanoeControlMode`. |
| `GameLoop/GameLoopService.cs` | State machine, clock, deadline resolution. |
| `GameLoop/GameLoopConfig.cs` | Clock, crash, landing, teleport, fade and candle tuning. |
| `GameLoop/GoalVolume.cs` | Arrival trigger and landing approach. |
| `Destination/DestinationConfig.cs` | Placement, arrival, tree, trail, landing, victory tuning. |
| `Destination/DestinationGoal.cs` | Destination placement, volume, tree and trail creation. |
| `Destination/DestinationTrail.cs` | Mote trail toward the goal. |
| `Destination/DestinationVictory.cs` | Float-to-space victory sequence. |
| `Destination/GoalTree.cs` | Procedural Christmas tree, baubles, lights, star. |
| `Player/PlayerCharacter.cs` | Head, recenter, look and look-up lock. |
| `Player/StationaryControls.cs` | Seated XR stick steering and controller positioning. |
| `Player/DesktopControls.cs` | Keyboard/mouse fallback. |
| `Player/PlayerEjection.cs` | Death ejection, tumble, ground settle, reboard. |
| `Player/PlayerConfig.cs` | Mode switch and look/desktop tuning. |
| `Player/FixedHeadPosition.cs` | Pins the eye to the seat. |
| `Player/SeatedXrSimulator.cs` | Editor simulator targeting. |
| `Crash/CanoeCrashSequence.cs` | Dive, impact, teleport and fade game-over. |
| `Crash/CanoeTerrainCollision.cs` | Hull-sample terrain contact detector. |
| `Crash/CanoeObstacleCollision.cs` | Obstacle hit detector and impact VFX. |
| `Drunk/AlcoholismComponent.cs` | Model bridge, vision volume and shader globals. |
| `Drunk/AlcoholismFailsafeComponent.cs` | Bottle removal and respawn. |
| `Drunk/BeerBottle.cs` | Grab, sip detection and in-canoe containment. |
| `Audio/SoundAmbience.cs` | Ambisonic bed and overlay crossfade. |
| `Audio/LocationAmbience.cs` | Region-driven looping layer. |
| `Audio/RoomAcoustics.cs` | Exterior/interior Meta XR room presets. |
| `Audio/AmbienceVolume.cs` | Box region weight for audio layers. |
| `Audio/PaddleAudio.cs` | Stroke-triggered one-shots. |
| `Audio/DrinkAudio.cs` | Gulp one-shot at the mouth. |
| `Audio/ChurchBellToll.cs` | Midnight church bell toll at the start of the run. |
| `Audio/AudioConfig.cs` | Clips and audio tuning. |
| `Storm/SkyStorm.cs` | Storm capture, gusts, pitch guidance, descent, release. |
| `Storm/StormConfig.cs` | Storm tuning. |
| `TimeOfDay/TimeOfDayController.cs` | Sky, sun, moon, stars, clouds, ambient, fog. |
| `Feedback/ScreenFader.cs` | Unscaled-time camera fade. |
| `Feedback/CandleBurn.cs` | Candle shrink and dim from clock progress. |
| `Flock/FlyingObstacle.cs` | Slow drifting flying obstacle, grab, smoke pop and player impulse. |
| `Flock/FlyingObstacleController.cs` | Spawns capped flocks on the horizon fog clip sphere. |
| `Flock/BirdFlock.cs` | Bird list used for boid separation and the live count. |
| `Flock/BirdPopVfx.cs` | Runtime black smoke pop. |
| `Editor/TimeOfDayControllerEditor.cs` | Time slider and presets. |

## Related docs

- [Config registry](../../../Docs/Config.md)
- [XR simulator controls](../../../Docs/XR-Simulator-Controls.md)
- [Flight data recorder](../../../Docs/FlightDataRecorder.md)
- [Procedural terrain](../ProceduralTerrain/README.md)
- [Terrain chunk format](../Terrain/Docs/ChunkFormat.md)
