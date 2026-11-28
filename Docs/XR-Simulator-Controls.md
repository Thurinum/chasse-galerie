# XR Simulator Testing

The XR Interaction Simulator is disabled by default so Play mode can use a connected headset. To test without a headset, select `Assets/XRI/Settings/Resources/XRDeviceSimulatorSettings.asset` and enable **Automatically Instantiate Simulator Prefab**, then open `Assets/Scenes/Canoe.unity` and press Play.

## Simulator controls

| Input | Action |
| --- | --- |
| `Tab` | Cycle the simulated device |
| `[` / `]` | Manipulate the left / right controller |
| `H` | Manipulate the headset |
| `WASD` | Translate the selected device |
| `Q` / `E` | Move the selected device down / up |
| Arrow keys | Rotate the selected device |
| Right mouse + mouse | Toggle mouse rotation and rotate |
| `Backquote` (`` ` ``) | Cycle the controller quick action |
| `Space` | Toggle the current quick action on / off |
| `R` | Reset the selected device |
| `Y` | Open the input selection menu |
| `X` | Open the action menu |

The current device, quick action, and bindings are shown in the simulator overlay.

The simulator starts with the controllers targeted, so `WASD` moves the controllers, not the seated player. If you press `H` to reposition the simulated headset, use the arrow keys to look around; `WASD` will translate the headset in that mode.

## Grabbing and paddling

Grabbing works near and at range. Put the controller at the oar handle before pressing the trigger; a far grab pulls the handle to the controller.

1. Press `Tab` until the left or right controller is selected.
2. Move it to an oar `Grip` with `WASD` and `Q/E`.
3. Make sure the quick action is `Trigger` (cycle with `` ` ``).
4. Press `Space` once to toggle the trigger on and grab the oar.
5. Swing the controller around the oarlock with `WASD` while the trigger is toggled on. The oar grip is locked to the controller; the shaft slides through the fixed oarlock.
6. Press `Space` again to release the trigger. The oar stays grabbed until the trigger is released.

The canoe stays still at start. Push both handles toward the bow together to go straight; pushing one handle turns the canoe (left handle forward turns left, right handle forward turns right). Pulling a handle back is the recovery stroke and produces no thrust. Thrust is applied at the hull and steering at the blade, so synchronized two-oar strokes track straight.

If `Trigger` does not grab, cycle to `Grip` with `` ` `` and try again.

## Strings

Move the selected controller to a string `Grip` at the side of the canoe, press `Space` to toggle the trigger on, then move the controller down to climb or up to descend. Press `Space` again to release.

## Oar pivot

Each oar has an oar-side `Pivot` child on the shaft and a boat-side `Oarlock_L` / `Oarlock_R` point under the canoe. The oar grip locks to the hand, and the shaft line passes through the fixed oarlock, sliding along the oar as the hand moves.

The oar is a kinematic hand-driven lever, not a dynamic body. Its blade applies air drag to the canoe; there is no water resistance on the oar. The hull has no physics collider, and the oar grab colliders are kinematic, so they do not cause collision-driven spins.

## Tuning

Every tuning value (oar, canoe inertia, flight, strings) is in `Assets/_ChasseGalerie/Settings/GameConfig.asset`. See `Docs/Config.md`.
