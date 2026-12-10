# Canoe System

The canoe is a single dynamic `Rigidbody` driven by two hand-held oars in VR or by keyboard and mouse on desktop. Oar hand motion becomes forward thrust, braking and steering; thumbsticks or the mouse wheel set pitch and roll targets. The drive model is deliberately low-drag so speed stacks across strokes, extra idle drag gradually brings the canoe to rest once the oars stop, the oars are kinematic levers rather than simulated bodies, and an optional drunkenness model scales stroke strength, speed cap, steering authority and wobble.

## Contents

- Assembly: `CanoeSystem` (`Assets/ChasseGalerie/CanoeSystem/CanoeSystem.asmdef`), root namespace `ChasseGalerie`. References `Zenject`, `Unity.XR.Interaction.Toolkit`, `ConfigRegistry`.
- `Canoe/` — `CanoeDriver`, `CanoeControlMode`, `CanoePropulsion`, `CanoeFlight`, `CanoeAttitude`, `Alcoholism`, plus `CanoeFlightConfig`, `CanoeLiftConfig`, `CanoeAttitudeConfig`.
- `Oar/` — `Oar` (one MonoBehaviour per oar), `OarController` (stroke aggregation), `OarConfig`.
- `Config/` — `PaddleMotionConfig`, `AlcoholismConfig`.
- `CanoeInstaller.cs` — Zenject `MonoInstaller` that registers the simulation singletons.
- Runtime vs config: `CanoeDriver` and `Oar` are the only MonoBehaviours here; the rest are plain classes bound as singletons that read `ScriptableObject` configs injected from the config registry. Scene wiring lives in `Assets/_ChasseGalerie/Scenes/Canoe/Canoe.unity` and `MainScene.unity`: the canoe root carries the `Rigidbody` and `CanoeDriver`, two `Oar` objects are its children, and a `DI` object carries `CanoeInstaller`, `ConfigInstaller` and `GameplayInstaller`.

## Data flow

XR input: `Oar` gets selection events from its `XRGrabInteractable` and measures hand motion in `Oar.Sample(dt)`. `OarController.Tick(leftOar, rightOar, dt)` turns that into `Paddle`, `LeftEffort` and `RightEffort`. Attitude input comes from `StationaryControls`, which reads the thumbsticks straight from `InputDevices` and writes `CanoeAttitude.PitchInput` / `RollInput`.

Desktop input: `DesktopControls` writes `CanoePropulsion.Paddle` and `CanoePropulsion.Steer` and also drives `CanoeAttitude.PitchInput` / `RollInput`. `GameplayInstaller` sets `CanoeControlMode.UseOars = !PlayerConfig.UseDesktopControls`, so `CanoeDriver` picks the oar path in XR and the direct propulsion path on desktop.

```
Oar.Sample ──► OarController.Tick ──► Paddle, LeftEffort, RightEffort
CanoePropulsion.Paddle/Steer (desktop only)
CanoeAttitude.PitchInput/RollInput (StationaryControls or DesktopControls)
                          │
                          ▼
              CanoeDriver.FixedUpdate
                ├─ Alcoholism multipliers
                ├─ CanoeAttitude.Tick   (pitch spring, roll rate, self-righting, angular drag)
                ├─ CanoeFlight.Tick     (drag, constant gravity)
                └─ CanoePropulsion.Tick (idle drag, thrust or brake, steering torque)
                          ▼
                    canoe Rigidbody
```

`CanoeDriver.FixedUpdate` order is fixed: `_oars.Tick`, stroke/turn selection, alcohol scaling, then `_attitude.Tick(body, dt)`, `_flight.Tick(body, dt)`, `_propulsion.Tick(body, paddle, turn, dt)`. `Alcoholism.Tick` is not called here; `AlcoholismComponent.Update` advances it, and `CanoeDriver` only reads the multiplier properties.

## Flight model

Forward thrust (`CanoePropulsion.Tick`): when `paddle > 0` and forward speed is below `MaxForwardSpeed * SpeedLimitScale`, force is applied along `transform.forward`. `StrokeForce` uses `speed = paddle * FullStrokeSpeed * StrokeGain` and `force = BladeGrip * speed + BladeDrag * speed²`, capped at `MaxBladeForce`. `BladeGrip` and `BladeDrag` come from the `PaddleMotionPreset` on `PaddleMotionConfig` (Desk or Realistic).

Idle coast (`CanoePropulsion.ApplyIdleDrag`): while `paddle` stays within ±0.01 the canoe builds an idle timer. Once `IdleDragDelay` seconds pass without a stroke, an extra linear drag on the local forward and lateral axes ramps in over `IdleDragRamp` and reaches `IdleDrag` (1/s) at full strength, applied with `ForceMode.Acceleration`; vertical motion is left to `CanoeFlight` drag. Any stroke resets the timer immediately, so stroke recovery and momentum stacking between paddles are unaffected, and the canoe glides to a stop instead of drifting forever.

Brake and reverse: when `paddle < 0` and forward speed is above `-MaxReverseSpeed * SpeedLimitScale`, force is applied along `-transform.forward` with `BrakeGrip` and `MaxBrakeForce`.

Steering (`CanoePropulsion.SteerFromOars`): returns 0 when both oars are effectively equal (the weaker at least `TurnTolerance` of the stronger) and when neither oar is working. Otherwise `net = StrokeForce(left) - StrokeForce(right)`; magnitudes below `MinSteerForce` are ignored, and the rest is scaled by `SteerArm`, clamped to `MaxSteerTorque`, multiplied by `OarSteerAuthority` and normalized back to -1..1. `CanoePropulsion.Tick` smooths the value into `_steerTorque` with a `SteerSmoothing` time constant and applies `AddTorque(Vector3.up * _steerTorque)` — world up, so heading is not auto-corrected and an inverted boat still steers the same way. Desktop uses the `Steer` property on the same torque path.

Pitch (`CanoeAttitude.Tick`): pitch input is smoothed with `InputSmoothing`, `TargetPitch = input * MaxPitch` (degrees converted to radians), and torque is `(PitchAngle - TargetPitch) * PitchSpring - localAngular.x * PitchDamping`, where `PitchAngle = asin(transform.forward.y)`. The nose therefore springs back to level when the stick is released.

Roll: input above `RollDeadzone` drives a target roll rate `-rollInput * MaxRollRate` and torque `(targetRate - localAngular.z) * RollResponse` about the boat's forward axis; the method returns immediately, so no self-righting runs while rolling. After `RestabilizeDelay` seconds without roll input, a spring/damper pair (`LevelSpring`, `LevelDamping`) rotates the boat back to world up about `cross(up, worldUp)`; when the boat is inverted that axis degenerates and the forward axis is used instead.

Momentum (`CanoeFlight.Tick`): quadratic drag along forward, lateral and vertical local axes plus a small linear forward term, all applied with `ForceMode.Acceleration`, then a constant downward `Gravity` acceleration. `CanoeDriver.Start` sets `useGravity = false`, `linearDamping = 0`, `angularDamping = 0`, `inertiaTensor` from `CanoeAttitudeConfig.InertiaTensor` (rotation identity) and `maxAngularVelocity` from `CanoeAttitudeConfig.MaxAngularSpeed`. Low forward drag is the reason a couple of strokes carry the canoe a long way.

Control tables are in `Docs/XR-Simulator-Controls.md`; this section only covers the model.

## Oars

Grab and release: `Oar.Awake` makes its `Rigidbody` kinematic, disables interpolation and reconfigures the `XRGrabInteractable` so XRI does not move it (`trackPosition`, `trackRotation`, `trackScale` false, `addDefaultGrabTransformers` false, no unparent on grab, parent retained). `IsSelected` proxies `grip.isSelected`. `Oar.LateUpdate` places the visual: while a target exists it snaps to it, otherwise it moves toward the cached rest position and rotation at `ReturnPositionSpeed` (m/s) and `ReturnRotationSpeed` (deg/s). Releasing with a second interactor still selecting keeps the grab.

Oarlock constraint: `Oar.UpdateTarget` computes `desiredDirection = handLocal - oarlockLocal` in canoe space, builds a rotation that aligns the rest shaft direction with that direction, and sets position to `handLocal - rotation * handleLocal`. The handle sits at the controller while the shaft line pivots through the fixed oarlock. Handle and pivot offsets plus the rest transform are cached in `Awake`. If the hand is non-finite or farther than `MaxHandDistance` from the canoe origin, the target is dropped and the oar returns to rest.

Stroke detection: `Oar.Sample(dt)` differentiates the hand position in canoe space and smooths it with `BladeVelocitySmoothing`, exposing `ForwardSpeed = dot(velocity, canoe.forward)` and `LateralSpeed = dot(velocity, canoe.right)`. `StrokeReady` gates force until `GrabSettleTime` has passed since the grab, which filters grab jitter.

Aggregation (`OarController.Tick`): each oar contributes forward effort only if `StrokeReady` and `ForwardSpeed >= MinStrokeSpeed`; `Paddle` is `(leftForward + rightForward) / FullStrokeSpeed`, clamped to -1..1, so two hands add up and clamp. A backstroke requires both oars moving backward and both hands pulled at least `BackstrokeMargin` behind the neutral Z that was latched when the hand slowed after the grab; the result is `-(leftBack + rightBack) / FullStrokeSpeed`. `SteerEffort` uses the full planar hand speed (`sqrt(forward² + lateral²)`), so a sideways sweep also counts as effort. `StrokeStarted` fires once per side when a stroke begins and is consumed by `PaddleAudio`.

Both oars: `CanoeDriver.Awake` collects `GetComponentsInChildren<Oar>(true)` and sorts by `localPosition.x`, so index 0 is the left oar. If either oar is missing, `OarController.Tick` zeroes `Paddle`, `LeftEffort` and `RightEffort` and returns.

## Alcoholism

`Alcoholism` holds a level in 0..1 (`Drink` clamps, `Tick` decays it at `SoberRate`), a smoothed copy, and two Perlin-based noise channels. Control effects, consumed by `CanoeDriver`:

- `StrokeMultiplier` = `(1 + smoothed * PaddleBoost) * (1 + strokeNoise)`, applied only to positive stroke; braking is not boosted.
- `SpeedLimitMultiplier` = `1 + smoothed * SpeedLimitBoost`, assigned to `CanoePropulsion.SpeedLimitScale`, so it raises both the forward and reverse caps.
- `SteerAuthority` = `1 - smoothed * SteerAuthorityLoss` multiplies the turn input.
- `SteerWobble` returns the Perlin-based wobble (noise times `SteerWobble` times the smoothed level); `CanoeDriver` adds it to the turn after the `SteerAuthority` scaling, scales it by `min(1, |stroke| * 2)` and clamps the sum to -1..1.

Vision outputs (`Blur`, `Diplopia`, `Swirl`, `Warp`) are written by `AlcoholismComponent` as the `_Drunken*` shader globals plus a `Volume` weight; those live in the Gameplay assembly, not here.

Drinking: `BeerBottle` adds a right-hand select filter when it can resolve right-hand roots, then adds `DrinkRate * Time.deltaTime` while the bottle is held, its opening is within `SipDistance` of the mouth point and it is tipped at least `SipTiltDegrees` from upright. Failsafes in `AlcoholismFailsafeComponent`: an unheld bottle is simulated inside the canoe-local `ContainMin`..`ContainMax` box, is treated as overboard past `OverboardDistance` or `OverboardDrop`, is removed after `OverboardRemoveDelay`, and respawns at `spawnPoint` only after the canoe stays within `RespawnUprightAngle` for `RespawnDelay`; play mode entry resets tracked bottles. `CanoeCrashSequence` calls `Drink(1f)` at landing when `CrashBlurSeconds > 0` and `Drink(-Level)` after the reset teleport.

Configuration: `AlcoholismConfig` (registry category `Player`, `Assets/_ChasseGalerie/Settings/Configs/AlcoholismConfig.asset`).

## Configuration

| Config | Asset | Controls |
| --- | --- | --- |
| `PaddleMotionConfig` | `PaddleMotionConfig.asset` | Desk/Realistic preset, `StrokeGain`, `MinStrokeSpeed`, `FullStrokeSpeed`, `SteerArm`, `TurnTolerance`, `MinSteerForce`, `SteerSmoothing`, `MaxBladeForce`, `MaxForwardSpeed`, `MaxSteerTorque`, `OarSteerAuthority`, backstroke margin, brake grip and cap, reverse cap, idle coast drag/delay/ramp, per-preset blade grip/drag |
| `OarConfig` | `OarConfig.asset` | hand smoothing, released-oar return position/rotation speed, `MaxHandDistance`, `GrabSettleTime`, hand velocity smoothing |
| `CanoeFlightConfig` | `CanoeFlightConfig.asset` | forward quadratic and linear drag, lateral drag, vertical drag, constant gravity |
| `CanoeAttitudeConfig` | `CanoeAttitudeConfig.asset` | inertia tensor, yaw/pitch/roll drag, max angular speed, restabilize delay, level spring and damping |
| `CanoeLiftConfig` | `CanoeLiftConfig.asset` | max pitch, pitch spring/damping, max roll rate, roll response, pitch and roll deadzones, input smoothing |
| `AlcoholismConfig` | `AlcoholismConfig.asset` | drink/sober rates, smoothing, sip gating, bottle containment and failsafe distances, paddle/speed/steer modifiers, wobble, vision amounts |
| `PlayerConfig` | `PlayerConfig.asset` | `UseDesktopControls` (selects oar vs desktop path), desktop throttle/turn/wheel/mouse tuning, spawn heading alignment |

All assets live in `Assets/_ChasseGalerie/Settings/Configs/` and are listed by `Assets/_ChasseGalerie/Settings/GameConfig.asset`.

Supply chain: `ConfigInstaller` (on the `DI` object) builds a `ConfigService` from the `ConfigRegistry` asset and binds every config instance by its concrete type, skipping `[RegisterConfig(EditorOnly = true)]` entries, so `[Inject] private OarConfig _config` resolves without scene references. `CanoeInstaller.InstallBindings` binds `CanoePropulsion`, `CanoeAttitude`, `CanoeFlight`, `OarController` and `Alcoholism` with `AsSingle`; `CanoeControlMode` (built from `PlayerConfig`), `CanoeDriver` and `AlcoholismComponent` are bound by `GameplayInstaller` instead.

## Tuning & extension points

- Acceleration and turn feel: `PaddleMotionConfig` — `StrokeGain` and the preset grip/drag set force per hand speed, `MaxBladeForce` and `MaxForwardSpeed` cap it, `SteerArm`, `MaxSteerTorque`, `OarSteerAuthority`, `TurnTolerance` and `SteerSmoothing` shape turning. `DesktopThrottle` and `DesktopTurn` scale the keyboard path.
- Momentum and sink: `CanoeFlightConfig.ForwardDrag` and `ForwardLinearDrag` shape the glide while paddling; `PaddleMotionConfig.IdleDrag`, `IdleDragDelay` and `IdleDragRamp` control how quickly the canoe comes to rest once the oars go quiet (higher `IdleDrag` or shorter delay/ramp stops sooner); `Gravity` is the only downward acceleration since rigidbody gravity is off.
- Stability: `CanoeAttitudeConfig` inertia and drags, `RestabilizeDelay`, `LevelSpring`/`LevelDamping`; `CanoeLiftConfig` pitch authority, spring and roll rate.
- Oar feel: `OarConfig.HandSmoothing` (tracking tightness), `BladeVelocitySmoothing` (stroke smoothness), `GrabSettleTime` (grab-jitter window), `MaxHandDistance` (reach safety).
- New tuning values: add a `ScriptableObject` in `Canoe/` or `Config/` with `[RegisterConfig("Canoe")]`, compile, and inject it; the asset is created and synced into the registry automatically. See `Docs/Config.md`.
- New input source: write `CanoeAttitude.PitchInput` / `RollInput` and either drive `CanoePropulsion.Paddle` / `Steer` with `UseOars = false`, or provide `Oar` instances for the oar path. Respect the tick order in `CanoeDriver.FixedUpdate`, because attitude and flight run before propulsion each fixed step.

## Gotchas

- The XR Interaction Simulator is disabled by default so Play mode uses a connected headset; enable it on `Assets/XRI/Settings/Resources/XRDeviceSimulatorSettings.asset` before testing without hardware (`Docs/XR-Simulator-Controls.md`). When a simulator is present, `SeatedXrSimulator` on the `DI` object sets it to target both controllers at start.
- In the simulator, grabbing needs the `Trigger` quick action; if it does not grab, cycle to `Grip` with the backquote key.
- Equal oar effort produces no turn: `SteerFromOars` returns 0 when the weaker oar is at least `TurnTolerance` (0.4) of the stronger, and a backstroke on only one oar does not brake because `OarController` requires both.
- `CanoeControlMode.UseOars` is true in XR, so `CanoePropulsion.Paddle` and `Steer` are ignored there. The oar stroke is passed directly into `CanoePropulsion.Tick` and is never written back to the `Paddle` property.
- `CanoeDriver` calls `GetComponent<Rigidbody>()` without `[RequireComponent]`, and `Start` overwrites gravity, damping, inertia tensor and max angular velocity, so another system cannot rely on rigidbody gravity on the canoe.
- `Oar.Update` returns early while `grip`, `handle`, `pivot`, `oarlock` or `bladeTip` is unassigned, so the oar stops following the hand; `Oar.Sample` still measures hand speed, so stroke force can be produced without visible oar motion.
- `MaxHandDistance` is measured from the canoe origin in canoe space, not from the handle, so it is a reach limit for the whole cockpit.
- `Alcoholism.Tick` only runs from `AlcoholismComponent.Update`; without that component the level never decays and the control multipliers never change.
- Steering torque uses world up and yaw is not corrected by `CanoeAttitude`, so turning is only from oar asymmetry or the desktop steer input.
- The hull has no physics collider. Terrain contact goes through `TerrainCollisionProbe` and `CanoeTerrainCollision` (Gameplay assembly), which starts `CanoeCrashSequence`.

## Key files

| File | Purpose |
| --- | --- |
| `Assets/ChasseGalerie/CanoeSystem/CanoeSystem.asmdef` | Assembly definition and references |
| `Assets/ChasseGalerie/CanoeSystem/CanoeInstaller.cs` | Binds the five simulation services |
| `Assets/ChasseGalerie/CanoeSystem/Canoe/CanoeDriver.cs` | Per-fixed-step orchestrator; owns the canoe `Rigidbody` setup |
| `Assets/ChasseGalerie/CanoeSystem/Canoe/CanoeControlMode.cs` | `UseOars` switch between oar and desktop input |
| `Assets/ChasseGalerie/CanoeSystem/Canoe/CanoePropulsion.cs` | Thrust, brake, steering torque |
| `Assets/ChasseGalerie/CanoeSystem/Canoe/CanoeFlight.cs` | Body drag and constant gravity |
| `Assets/ChasseGalerie/CanoeSystem/Canoe/CanoeAttitude.cs` | Pitch spring, roll rate, self-righting, angular drag |
| `Assets/ChasseGalerie/CanoeSystem/Canoe/Alcoholism.cs` | Drunkenness level and control/vision multipliers |
| `Assets/ChasseGalerie/CanoeSystem/Canoe/CanoeFlightConfig.cs` | Drag and gravity tuning |
| `Assets/ChasseGalerie/CanoeSystem/Canoe/CanoeLiftConfig.cs` | Pitch/roll input tuning and deadzones |
| `Assets/ChasseGalerie/CanoeSystem/Canoe/CanoeAttitudeConfig.cs` | Inertia, drags, leveling |
| `Assets/ChasseGalerie/CanoeSystem/Oar/Oar.cs` | Grab handling, hand tracking, oarlock constraint, hand sampling |
| `Assets/ChasseGalerie/CanoeSystem/Oar/OarController.cs` | Stroke aggregation, backstroke gating, steering effort |
| `Assets/ChasseGalerie/CanoeSystem/Oar/OarConfig.cs` | Oar tracking and return tuning |
| `Assets/ChasseGalerie/CanoeSystem/Config/PaddleMotionConfig.cs` | Stroke force, speed caps, steering and brake tuning |
| `Assets/ChasseGalerie/CanoeSystem/Config/AlcoholismConfig.cs` | Drunkenness, bottle and vision tuning |
| `Assets/ChasseGalerie/Gameplay/Player/StationaryControls.cs` | XR thumbstick input and recenter |
| `Assets/ChasseGalerie/Gameplay/Player/DesktopControls.cs` | Keyboard/mouse input for the desktop path |
| `Assets/ChasseGalerie/Gameplay/DI/ConfigInstaller.cs` | Binds every registered config by type |
| `Assets/ChasseGalerie/Gameplay/DI/GameplayInstaller.cs` | `CanoeControlMode`, `CanoeDriver`, `AlcoholismComponent` bindings |

## Related docs

- `Docs/XR-Simulator-Controls.md` — flight controls, simulator procedure, desktop scheme.
- `Docs/Config.md` — config registry workflow and category listing.
- `Assets/ChasseGalerie/ProceduralTerrain/README.md` — terrain the canoe is checked against.
- `Assets/ChasseGalerie/Terrain/Docs/ChunkFormat.md` — terrain chunk data behind the collision probe.
- `Docs/FlightDataRecorder.md` — per-frame capture of the canoe, hands, oars and applied forces.
