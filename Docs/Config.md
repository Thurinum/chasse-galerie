# Config Registry

All gameplay tuning values live in one asset instead of on scene components.

- Registry asset: `Assets/ChasseGalerie/Settings/GameConfig.asset`
- Config assets: `Assets/ChasseGalerie/Settings/Configs/`
- Framework: `Assets/SolarHarmonyLib/ConfigRegistry` (copied from Shape the State)

## Editing

Select `GameConfig.asset` (or use the `? Config Editor` toolbar button) to see every config in one panel with search and category chips. Each config is also a normal ScriptableObject asset you can edit directly.

Category `Canoe` currently contains:

| Config | Controls |
| --- | --- |
| `OarConfig` | hand smoothing, return speeds, hand-distance safety limit, blade drag / force |
| `CanoeConfig` | hull inertia tensor |
| `CanoeFlightConfig` | cruise speed, thrust / brake, air drag, yaw / pitch / roll resistance, banking, climb pitch |
| `CanoeTetherConfig` | string pull range, lift force, input smoothing, return speed |

Both oars share `OarConfig`, both strings share `CanoeTetherConfig`.

## Wiring

`ConfigInstaller` (MonoInstaller on the `DI` GameObject in `Canoe.unity`) reads the registry, creates a `ConfigService`, and binds every config by type. `Canoe`, `CanoeFlight`, `Oar`, and `CanoeTether` receive their config through `[Inject]`.

## Adding a config

1. Add a `ScriptableObject` subclass in `Assets/ChasseGalerie/Scripts/Config/`, one class per file named after the class.
2. Mark it `[RegisterConfig("Canoe")]` (the string is the category chip).
3. Compile. The asset is created in `Assets/ChasseGalerie/Settings/Configs/` and added to the registry automatically. If it does not appear, run `Solar Harmony/Config Registry/Rebuild Config Assets`.
4. Inject it where needed with `[Inject]`.

Do not add entries to `GameConfig.asset` by hand and do not rename config asset files manually; the sync handles both.
