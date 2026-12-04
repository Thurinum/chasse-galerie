# Config Registry

All gameplay tuning values live in one asset instead of on scene components.

- Registry asset: `Assets/_ChasseGalerie/Settings/GameConfig.asset`
- Config assets: `Assets/_ChasseGalerie/Settings/Configs/`
- Framework: `Assets/SolarHarmonyLib/ConfigRegistry` (copied from Shape the State)

## Editing

Select `GameConfig.asset` (or use the `? Config Editor` toolbar button) to see every config in one panel with search and category chips. Each config is also a normal ScriptableObject asset you can edit directly.

Category `Player`:

| Config | Controls |
| --- | --- |
| `PlayerConfig` | optional spawn heading alignment (off by default), desktop control scheme and its throttle / turn / wheel tuning |
| `PaddleMotionConfig` | desk vs realistic presets, stroke gain, minimum and full stroke speed, steering arm / tolerance / smoothing, force and brake caps, backstroke margin |

Category `Canoe`:

| Config | Controls |
| --- | --- |
| `OarConfig` | hand smoothing, return speeds, hand-distance safety limit, stroke smoothing |
| `CanoeAttitudeConfig` | hull inertia tensor, yaw / pitch / roll drag, max angular speed, restabilize delay, self-righting spring and damping |
| `CanoeFlightConfig` | forward / lateral / vertical drag, gravity |
| `CanoeLiftConfig` | thumbstick pitch / roll tuning, deadzones, tether pull range, lift force, input smoothing, return speed |

Both oars share `OarConfig` and `PaddleMotionConfig`, both strings share `CanoeLiftConfig`.

## Wiring

`ConfigInstaller` (MonoInstaller on the `DI` GameObject in `Canoe.unity`) reads the registry, creates a `ConfigService`, and binds every config by type. `Canoe`, `CanoeFlight`, `Oar`, `CanoeAttitude`, `CanoeControlService`, `OarControls`, `DesktopControls`, `CanoeTether`, and `StationaryControls` receive their config through `[Inject]`.

## Adding a config

1. Add a `ScriptableObject` subclass in `Assets/ChasseGalerie/CanoeSystem/Config/` (or under `Assets/ChasseGalerie/Gameplay/` for gameplay configs), one class per file named after the class.
2. Mark it `[RegisterConfig("Canoe")]` (the string is the category chip).
3. Compile. The asset is created in `Assets/_ChasseGalerie/Settings/Configs/` and added to the registry automatically. If it does not appear, run `Solar Harmony/Config Registry/Rebuild Config Assets`.
4. Inject it where needed with `[Inject]`.

Do not add entries to `GameConfig.asset` by hand and do not rename config asset files manually; the sync handles both.
