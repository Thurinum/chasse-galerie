# Motion Telemetry

Full per-frame capture of the canoe, the player, both hands, both oars, the strings, the lift, the applied forces, and every selected interactable. It lives in its own assembly so it can be deleted without touching gameplay.

- Assembly: `Assets/ChasseGalerie/Telemetry/ChasseGalerie.Telemetry.asmdef`
- Scene object: `Telemetry` with `CaptureRecorder` and `CaptureReplay`
- Captures: `Logs/Captures/canoe_<timestamp>.csv`

## Recording

Press Play. `CaptureRecorder` starts automatically and writes one row per frame. It stops when Play stops. Each capture begins with metadata lines (`# capture`, `# scene`, `# unity`, `# path`) followed by the column header.

Columns cover:

- Canoe world position, rotation, velocity, angular velocity, local angular velocity.
- Player, XR Origin and Camera Offset local positions.
- Headset tracked local position, fixed head position, world pose, and body drift offset.
- Per controller: active, local position, local rotation, velocity.
- Per oar: selected, hand position and velocity in boat space, forward/lateral hand speed, oar local pose.
- Applied thrust, steer torque, roll torque, left/right activity.
- Self-righting torque and local angular velocity.
- Thumbstick lift input, applied lift force, raw left/right thumbstick.
- Per string: grabbed, pull, lift force.
- All currently selected interactables, plus whether the XR simulator is present.

## Replay

`CaptureReplay` reproduces a capture without a headset:

1. Set `CaptureReplay.capturePath` to the capture file (absolute, or relative to the project root).
2. Enable `replayOnPlay`.
3. Press Play.

It disables the tracked pose drivers, `FixedHeadPosition` and `StationaryControls`, then drives the head, both controllers, the oar/string selection states, and the lift input from the capture. Physics runs live, so you can pause and step frames in the editor while inspecting the recorded state in the CSV.

The capture itself is the authoritative record; the replay is for stepping through the same motions and inspecting the scene.

## Removal

Delete the `Telemetry` GameObject and the `Assets/ChasseGalerie/Telemetry` folder. Nothing in the gameplay assembly references it.

## Stationary controls

`FixedHeadPosition` pins the head at a fixed boat-local position. `StationaryControls` subtracts the headset's body drift from both controller positions, so walking or leaning in the room no longer moves the virtual hands. Hand gestures relative to your body still move the controllers. `XROrigin.CameraYOffset` is zero so the fixed head alone owns the eye height.

Adjust eye height on the Main Camera's `FixedHeadPosition.Local Position`, not on the Camera Offset.
