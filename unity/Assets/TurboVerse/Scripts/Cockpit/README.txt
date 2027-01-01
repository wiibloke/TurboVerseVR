# Race Legends Cockpit Starter Pack

This is a **procedural Unity starter asset**, not a finished artist-authored vehicle model.
It creates a cockpit hierarchy in the scene using generated meshes and Unity primitives,
so you can immediately inspect, position and iterate on it in Unity.

## Contents
- `RaceLegendsCockpitBuilder.cs` — creates dashboard, steering wheel, windscreen pillars,
  bonnet edge, instrument housing and accent pieces.
- `RaceLegendsCockpitTelemetry.cs` — steering-wheel animation and a simple adapter for
  existing speed/gear/RPM/boost values.
- `COPILOT_PROMPT.txt` — instructions to integrate it safely into your existing project.

## Install
1. Unzip the pack.
2. Copy both `.cs` files into `Assets/RaceLegends/Cockpit/Scripts/`.
3. Wait for Unity to compile.
4. Select the vehicle root GameObject (not the XR camera).
5. Add `RaceLegendsCockpitBuilder`.
6. Use the component's context menu > **Build Race Legends Cockpit**.
7. Adjust `cockpitOffset`, dashboard height, wheel position and pillar dimensions in Inspector.
8. Enter Play Mode and test in headset.

## Important orientation assumptions
- Vehicle local forward = `+Z`.
- Vehicle local up = `+Y`.
- The cockpit is parented to the vehicle root.
- The script does not move, parent, or modify the XR camera.
If your vehicle uses a different orientation, ask Copilot to adapt the generated local-space
coordinates to the vehicle's actual forward/up axes before building.

## Connect existing vehicle values
The builder adds `RaceLegendsCockpitTelemetry` automatically. In your existing vehicle
controller, call `SetTelemetry(...)` using your already-calculated values:

`cockpitTelemetry.SetTelemetry(speedMph, gear, rpm01, boost01, steeringInput);`

Do not add another speed calculation or replace your vehicle's physics. The adapter's
speed value is in MPH. Convert only if your existing game uses another unit. The generated
TextMesh readouts are automatically assigned to the adapter by the builder.

## Limitations / next art pass
The geometry is deliberately a lightweight blockout/starter, not a final sculpted cockpit.
Use it to establish scale, visibility and working attachment points. For a production finish,
replace the dashboard and pillar blockout pieces with authored bevelled meshes, use proper
PBR textures, and replace TextMesh readouts with your existing TMP/UI system if desired.
