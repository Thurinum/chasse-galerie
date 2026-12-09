# Chasse Galerie

A VR canoe-flying game inspired by the French-Canadian legend of *La Chasse-Galerie*. Paddle a flying canoe down the Gatineau valley toward Lavaltrie, follow the guiding trail and land at the Christmas tree before the clock reaches dawn. Crashing or running out of time plays the crash sequence and resets the canoe to the scene's `hell` spawn point.

Built with Unity 6000.3.26f1, URP 17.3, OpenXR and the XR Interaction Toolkit, with a keyboard/mouse desktop fallback.

## Getting started

1. Install Unity **6000.3.26f1** and open this folder as a project.
2. Open `Assets/_ChasseGalerie/Scenes/MainScene.unity`.
3. Choose an input mode:
   - **VR**: connect a headset and let OpenXR start. The XR simulator is disabled by default.
   - **Simulator**: enable `Automatically Instantiate Simulator Prefab` on `Assets/XRI/Settings/Resources/XRDeviceSimulatorSettings.asset`.
   - **Desktop**: enable `UseDesktopControls` on `Assets/_ChasseGalerie/Settings/Configs/PlayerConfig.asset`.
4. Press Play.

Desktop controls are summarized below; the full VR, simulator, oar and flight instructions are in `Docs/XR-Simulator-Controls.md`.

| Input | Action |
| --- | --- |
| Mouse | Look around |
| `W` / `S` | Paddle forward / back |
| `A` / `D` | Turn left / right |
| Mouse wheel | Pitch up / down |
| `Shift` + mouse wheel | Roll |
| `Escape` | Release the cursor |

## Scenes

| Scene | Purpose |
| --- | --- |
| `Assets/_ChasseGalerie/Scenes/MainScene.unity` | Main game map, terrain, destination and survival loop |
| `Assets/_ChasseGalerie/Scenes/Canoe.unity` | Canoe/oar test scene used while tuning the vehicle |

## Project layout

| Path | Contents |
| --- | --- |
| `Assets/ChasseGalerie/CanoeSystem` | Canoe vehicle, oars, propulsion, flight, attitude, alcoholism, canoe configs |
| `Assets/ChasseGalerie/Gameplay` | Game loop, destination, crash, player, audio, storm, time of day, feedback, obstacles |
| `Assets/ChasseGalerie/Terrain` | Baked height/water pack format, reader/writer, map baker |
| `Assets/ChasseGalerie/ProceduralTerrain` | Streaming tessellated terrain, point scatter, villages, authored locations |
| `Assets/ChasseGalerie/Rendering` | Weather, fog, clouds, precipitation, material validation |
| `Assets/ChasseGalerie/FlightDataRecorder` | Flight telemetry capture and replay |
| `Assets/_ChasseGalerie` | Scenes, art, materials, prefabs, textures, audio, settings |
| `Assets/SolarHarmonyLib/ConfigRegistry` | ScriptableObject config registry and DI wiring |
| `Docs` | Cross-system documentation |
| `Tools/WaterBake` | Offline water data bake tool |

## Systems and docs

| System | Documentation |
| --- | --- |
| Canoe, oars, flight model, alcoholism | [CanoeSystem/README.md](Assets/ChasseGalerie/CanoeSystem/README.md) |
| Game loop, destination, crash, audio, player | [Gameplay/README.md](Assets/ChasseGalerie/Gameplay/README.md) |
| Terrain height/water pack | [Terrain/README.md](Assets/ChasseGalerie/Terrain/README.md) |
| Procedural terrain, villages, points | [ProceduralTerrain/README.md](Assets/ChasseGalerie/ProceduralTerrain/README.md) |
| Authored locations and roads | [AuthoredLocations.md](Assets/ChasseGalerie/ProceduralTerrain/Docs/AuthoredLocations.md) |
| Chunk binary format | [ChunkFormat.md](Assets/ChasseGalerie/Terrain/Docs/ChunkFormat.md) |
| Weather, fog, clouds, rain | [Rendering/README.md](Assets/ChasseGalerie/Rendering/README.md) |
| Config registry | [Docs/Config.md](Docs/Config.md) |
| XR simulator and controls | [Docs/XR-Simulator-Controls.md](Docs/XR-Simulator-Controls.md) |
| Flight recording and replay | [Docs/FlightDataRecorder.md](Docs/FlightDataRecorder.md) |
| Water bake tool | [Tools/WaterBake/README.md](Tools/WaterBake/README.md) |

## Configuration

Gameplay tuning lives in ScriptableObject assets, not on scene components:

- Registry: `Assets/_ChasseGalerie/Settings/GameConfig.asset`
- Configs: `Assets/_ChasseGalerie/Settings/Configs/`
- Vision profile: `Assets/_ChasseGalerie/Settings/DrunkVisionProfile.asset`

`ConfigInstaller` creates a `ConfigService` and injects configs into systems through Zenject `[Inject]`. See `Docs/Config.md` for the full workflow.

## Architecture notes

- Code is split into one assembly per system under `Assets/ChasseGalerie` (CanoeSystem, Gameplay, Terrain, ProceduralTerrain, Rendering, FlightDataRecorder), with namespaces that follow the type's system or folder.
- Authored content, settings and scenes live under `Assets/_ChasseGalerie`.
- The terrain is a baked height/water pack sampled by a streaming, GPU-tessellated world. Points (trees, rocks, buildings, props) are deterministic; procedural villages and authored locations share the same instanced point renderer and per-pixel road painting.
- Documentation for each system lives next to its code. Cross-system docs live in `Docs`.

## Repository

- Remote: https://github.com/Thurinum/Chasse-Galerie
- Current branch: `v0.2`

## Attribution

Third-party asset credits are in `ATTRIB.md`; package and license notices are in `THIRD-PARTY-NOTICES.txt`.
