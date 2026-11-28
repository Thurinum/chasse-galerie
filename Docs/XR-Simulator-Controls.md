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

Grabbing is near-only; far casting is disabled for the seated controls. Put the controller at the oar handle before pressing the trigger.

1. Press `Tab` until the left or right controller is selected.
2. Move it to an oar `Grip` with `WASD` and `Q/E`.
3. Make sure the quick action is `Trigger` (cycle with `` ` ``).
4. Press `Space` once to toggle the trigger on and grab the oar.
5. Swing the controller around the oarlock with `WASD` while the trigger is toggled on. The oar is a jointed Rigidbody anchored at the oarlock; pushing straight out from the pivot does little, while moving in an arc swings the oar.
6. Press `Space` again to release the trigger. The oar stays grabbed until the trigger is released.

The canoe stays still at start. The first paddle stroke engages the automatic forward flight. Pull the left oar back to turn left; pull the right oar back to turn right.

If `Trigger` does not grab, cycle to `Grip` with `` ` `` and try again.

## Strings

Move the selected controller to a string `Grip` at the side of the canoe, press `Space` to toggle the trigger on, then move the controller down to climb or up to descend. Press `Space` again to release.

## Oar pivot

Each oar has an oar-side `Pivot` child on the shaft and a boat-side `Oarlock_L` / `Oarlock_R` point under the canoe. Move `Pivot` along the oar shaft to control where the oar attaches. The joint pulls the oar so its `Pivot` meets the fixed oarlock in Play mode.

The oars are detached from the hull transform at runtime so PhysX does not double-transform them; the ConfigurableJoint keeps them anchored to the canoe.

The oar is a physical lever with only light angular damping, not water resistance. Its blade applies air drag to the canoe; the oar itself is not dragged through water. The hull has no physics collider, and the oar grab colliders explicitly ignore the other oar and the string grips so grab volumes cannot cause collision-driven spins.
