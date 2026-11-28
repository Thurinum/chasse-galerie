# Oar Telemetry

Temporary diagnostic for oar grabbing. It is self-contained and can be removed in one step once oar behavior is confirmed.

## What it writes

While in Play mode in the editor, it writes `Logs/OarTelemetry.csv` (project root). One row per oar per frame.

## Reading the `event` column

| Event | Meaning |
| --- | --- |
| `none` | Normal frame sample. |
| `SELECTED` / `DESELECTED` | The `XRGrabInteractable` changed selection state. |
| `GRABBED` / `RELEASED` | The `Oar` script accepted or dropped the hand lock. |
| `REPARENT` | The oar changed parent. It must stay under `Canoe`. |
| `SCALE` | The oar's lossy scale drifted more than 1% from its rest scale. |
| `JUMP` | The oar world position moved more than 0.35 m in one frame. |
| `MISMATCH` | The oar is grabbed but the handle is more than 5 cm from the hand. |
| `INVALID` | The oar position or scale became NaN or collapsed to zero. |

Key columns: `parent`, `lossyScale`, `handCanoe`, `handleCanoe`, `handHandleDistance`, `jump`.

A healthy grab has `parent=Canoe`, `lossyScale=(1,1,1)`, no `REPARENT`/`SCALE`/`JUMP`/`INVALID`, and `handHandleDistance` at or near zero.

## Removing it

1. Delete the `DEBUG_OarTelemetry` GameObject from `Assets/Scenes/Canoe.unity`.
2. Delete `Assets/ChasseGalerie/Scripts/Diagnostics/OarTelemetry.cs` (and its `.meta`).

Nothing else references it, so no other scene or script changes are needed.
