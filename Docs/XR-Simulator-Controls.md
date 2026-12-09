# XR Simulator Testing

The XR Interaction Simulator is disabled by default so Play mode can use a connected headset. To test without a headset, select `Assets/XRI/Settings/Resources/XRDeviceSimulatorSettings.asset` and enable **Automatically Instantiate Simulator Prefab**, then open `Assets/_ChasseGalerie/Scenes/Canoe.unity` and press Play.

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

## Flight controls

- **Forward:** push both handles toward the bow. Only forward hand motion adds thrust, so the return stroke does not cancel the push. Thrust is the sum of the two hands, capped low enough that strokes build speed instead of snapping it.
- **Turn:** move one oar only, either forward or in a sideways sweep. Steering uses the hand speed in the boat plane, so a sweep turns as well as a forward push. If both oars are working (the weaker at least 40% of the stronger), steering is ignored so normal paddling never turns you.
- **Brake / reverse:** pull both handles back past the point where you grabbed them. Small stroke recoveries stay above that line and do not brake.
- **Pitch:** either thumbstick's Y axis sets a target pitch of up to 30 degrees, and the nose springs back to level when you release it. Forward strokes follow the pitched and rolled boat direction, so pitch up to climb.
- **Roll:** either thumbstick's X axis sets a roll rate. Hold it long enough and the canoe rolls upside down. After 1 s without roll input the canoe rights itself to Y up. Yaw is not auto-corrected, so your heading is kept.
- **Lift:** the string tethers still work as a direct lift.

The canoe keeps its momentum while you paddle. Forward drag is low, so speed stacks across strokes and carries you a long way; a couple of gentle paddles do not bleed off. Once you stop stroking, idle drag ramps in after a short grace period and the canoe glides to a stop over a few seconds, so the backstroke brake is still the quick way to shed speed before obstacles.

The player rig stays at the seat position and rotation configured in the scene, then moves with the canoe. The camera's position tracking is disabled, so the eye stays at `FixedHeadPosition.Local Position` instead of following the room; only its rotation tracks the headset. The hand controllers are shifted by the headset's physical offset relative to that fixed eye — including height — so they keep their physical relation to your eyes. **Press B on the right controller to recenter**: the direction you are currently facing becomes the canoe's forward, and the Player position does not move. `PlayerConfig.AlignSpawnHeading` is off by default; enabling it performs one automatic yaw recenter when play starts.

If `Trigger` does not grab, cycle to `Grip` with `` ` `` and try again.

## Desktop controls

Set `PlayerConfig.UseDesktopControls` on `Assets/_ChasseGalerie/Settings/Configs/PlayerConfig.asset` to fly without a headset. `StationaryControls` stops driving attitude, `CanoeControlMode.UseOars` becomes false in `GameplayInstaller`, and `DesktopControls` drives `CanoePropulsion` and `CanoeAttitude` directly.

| Input | Action |
| --- | --- |
| `Mouse` | Look around (pitch clamped, cursor locked) |
| `W` / `S` | Paddle forward / back |
| `A` / `D` | Turn left / right |
| Mouse wheel | Pitch up / down (sets a persistent pitch target) |
| `Shift` + mouse wheel | Roll |
| `Escape` | Release the cursor (click the Game view to lock it again) |

`PlayerConfig.DesktopThrottle`, `DesktopTurn`, `WheelPitchStep`, `WheelRollStep`, `MouseSensitivity` and `MaxLookPitch` tune the scheme.

## Strings

Move the selected controller to a string `Grip` at the side of the canoe, press `Space` to toggle the trigger on, then move the controller down to climb or up to descend. Press `Space` again to release.

## Oar pivot

Each oar has an oar-side `Pivot` child on the shaft and a boat-side `Oarlock_L` / `Oarlock_R` point under the canoe. The oar grip locks to the hand, and the shaft line passes through the fixed oarlock, sliding along the oar as the hand moves.

The oar is a kinematic hand-driven lever, not a dynamic body. The stroke force comes from how fast your hand moves forward, not from the blade's drag; there is no water resistance on the oar. The hull has no physics collider, and the oar grab colliders are kinematic, so they do not cause collision-driven spins.

## Tuning

Every tuning value (oar, canoe inertia, flight, attitude, lift, strings) is in `Assets/_ChasseGalerie/Settings/GameConfig.asset`. See `Docs/Config.md`.
