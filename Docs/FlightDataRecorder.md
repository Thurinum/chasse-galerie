# Flight Data Recorder (FDR)

Full per-frame capture of the canoe, the player, both hands, both oars, the strings, the lift, the applied forces, and every selected interactable. It lives in its own assembly so it can be deleted without touching gameplay.

- Assembly: `Assets/ChasseGalerie/FlightDataRecorder/ChasseGalerie.FDR.asmdef`
- Scene object: `Flight Data Recorder` with `FlightDataRecorder` and `FlightDataReplay`
- Captures in the editor: `Logs/Captures/canoe_<timestamp>.csv`
- Captures in a player build: `Application.persistentDataPath/Logs/Captures/`, which is `Android/data/<package>/files/Logs/Captures/` on Quest

## Recording

Press Play. `FlightDataRecorder` starts automatically in the editor and writes one row per frame. In a player build it only records when `recordInPlayer` is enabled on the component; that keeps a shipping build from paying for CSV writes on the headset. Turn off `recordOnPlay` to disable recording entirely.

Each capture begins with metadata lines (`# capture`, `# scene`, `# unity`, `# path`) followed by the column header. Rows are buffered and flushed twice a second, and again on exit, so the per-frame cost stays low on standalone hardware.

Columns cover:

- Canoe world position, rotation, velocity, angular velocity, local angular velocity.
- Player, XR Origin and Camera Offset local positions.
- Headset tracked local position, fixed head position, world pose, and body drift offset.
- Per controller: active, local position, local rotation, velocity.
- Per oar: selected, hand position and velocity in boat space, forward/lateral hand speed, oar local pose.
- Applied thrust, steer torque, roll torque, left/right activity, brake force.
- Self-righting torque, local angular velocity, pitch angle and pitch target.
- Thumbstick pitch and roll input, raw left/right thumbstick axes.
- Per string: grabbed, pull, lift force.
- All currently selected interactables, plus whether the XR simulator is present.

## Replay

`FlightDataReplay` reproduces a capture without a headset:

1. Set `FlightDataReplay.capturePath` to the capture file (absolute, or relative to the project root).
2. Enable `replayOnPlay`.
3. Press Play.

It disables the tracked pose drivers, `FixedHeadPosition` and `StationaryControls`, then drives the head, both controllers, the oar/string selection states, and the lift input from the capture. Physics runs live, so you can pause and step frames in the editor while inspecting the recorded state in the CSV.

The capture itself is the authoritative record; the replay is for stepping through the same motions and inspecting the scene.

## Removal

Delete the `Flight Data Recorder` GameObject and the `Assets/ChasseGalerie/FlightDataRecorder` folder. Nothing in the gameplay assembly references it.

## Stationary controls

`FixedHeadPosition` sets the camera's local position every frame, and the camera's `TrackedPoseDriver` is set to rotation-only, so the headset's room position never moves the eye. The Player rig stays at its scene-authored position and rotation; `StationaryControls` only handles the B-button yaw recenter. The hand controllers are offset by the headset's physical offset relative to the fixed eye, including height, so they keep their physical relation to your eyes and the seat. `XROrigin.CameraYOffset` is zero so the fixed head alone owns the eye height.

Adjust eye height on the Main Camera's `FixedHeadPosition.Local Position`, not on the Camera Offset.
