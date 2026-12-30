# Race Legends — Unity 6.3 / URP production foundation

**Target editor:** Unity `6000.3.31f1`  
**Render pipeline:** Universal Render Pipeline (URP)  
**Target hardware:** Meta Quest (Android / OpenXR)

This pack is tailored to URP and Quest constraints. It provides source textures, URP/Lit material generation, four lighting profiles, and reusable starter environment prefabs. The 12 supplied screenshots are included as original camera/layout references.

> Scope honesty: this is a production foundation, not a finished replacement environment. It does not contain finished high-poly buildings, complete road meshes, car models, skybox HDRIs, baked lightmaps, or 12 AI-redrawn exact camera-match screenshots. The original images are preserved unchanged because generated imagery cannot guarantee exact camera, geometry, obstacle or vehicle placement. Use them as the source of truth for scene matching.

## Install

1. Back up your Unity project and confirm URP is installed and active in **Project Settings → Graphics** and **Quality**.
2. Copy `Unity_Project/Assets/RaceLegends` into your project's `Assets` folder.
3. Let Unity import the textures and compile the editor script.
4. In Unity, run **Race Legends → URP 6.3 → Build Materials, Lighting & Starter Prefabs**.
5. Generated materials, lighting profiles and starter prefabs appear under `Assets/RaceLegends`.
6. Assign materials to your existing meshes. Do not replace road meshes, colliders, spline paths, checkpoints, trigger volumes, obstacle positions, camera rigs or gameplay scripts.

## Included material source maps

All maps are 512×512, tileable procedural starter textures. The builder configures Android texture compression to ASTC 6×6 and imports normal maps as normal maps.

### Real World

- `RL_Asphalt`: dark blue-grey road surface, moderate roughness.
- `RL_Gravel`: gravel shoulders and unsealed ground.
- `RL_Grass`: ground cover and distant terrain base.
- `RL_Rock`: rock faces and boulders.

### Sci-Fi World

- `RL_SciFiDeck`: metallic blue track deck with a restrained cyan/magenta emission grid.
- `RL_SciFiIsland`: dark blue floating-island rock material.
- Generated simple materials: cyan, magenta and white glow; lane paint; guardrail.

These procedural maps establish a consistent baseline. Replace or augment them with authored, higher-resolution texture sets where close-up detail requires it.

## Lighting profiles

Four `RaceLegendsLightingProfile` assets are generated:

| Profile | Character | Suggested use |
|---|---|---|
| `RL_Real_Day_GoldenHour` | warm sun, bright neutral ambient | Real daytime tracks |
| `RL_Real_Night` | cool moonlight, low ambient, subtle fog | Real night tracks |
| `RL_SciFi_Day` | cool daylight, blue ambient | Sci-Fi daytime tracks |
| `RL_SciFi_Night` | deep navy ambient, cool key light | Sci-Fi night tracks |

Select a profile asset and use its **Apply To Open Scene** context menu. This applies scene ambient, fog and the main directional light. It does not create a skybox, bake lighting, or add local streetlights. Create dedicated skyboxes and practical lights in the relevant scene.

## Starter prefabs

- `RL_Prop_Real_Pine_01`
- `RL_Prop_Real_RockCluster_01`
- `RL_Prop_SciFi_CyanPylon_01`
- `RL_Prop_SciFi_Crystal_01`
- `RL_Prop_SciFi_FloatingIsland_01`

These are simple reusable blockout/starter props, not final hero assets. Use LODs, instancing and authored meshes before populating large scenes.

## Original screenshot mapping

| Reference | Preserve | Visual upgrade direction |
|---|---|---|
| `level-01-real` | centered chase view, straight multi-lane road, car and distant pickup positions | alpine/snow roadside material quality, richer mountain silhouettes, realistic pines and soft golden/cool daylight |
| `level-01-sci-fi` | centered chase view, road bend, floating-island positions | premium blue-violet space atmosphere, luminous track edges, detailed floating platforms and controlled starfield |
| `level-02-real` | offset side camera, road placement and open terrain | layered rural terrain, improved vegetation and distant hills; retain broad negative space |
| `level-02-sci-fi` | centered chase view and straight elevated track | refined luminous deck, stronger platform scale, cyan edge lighting and distant structures |
| `level-03-real` | road direction, car and pickup positions | richer green landscape and road materials without moving gameplay objects |
| `level-03-sci-fi` | elevated road bend and floating structures | more convincing elevated structures, layered islands and consistent cyan/violet lighting |
| `level-03-tunnel-breaker` | overhead camera, road width, vehicle/obstacle positions | clean technical arena, improved rock/metal materials and legible hazard accents |
| `level-04-real` | offset camera, road/power-up placement | gravel shoulder, natural ground texture, vegetation and clear power-up visibility |
| `level-04-sci-fi` | ramp profile, centered chase view and platform edges | upgraded launch-ramp deck, emissive lane guides and large-scale floating scenery |
| `level-04-space-battle` | overhead space composition and vehicle positions | restrained deep-space backdrop, readable vehicle silhouettes and controlled particle density |
| `level-05-real` | centered chase camera and road curve | warm autumn palette, premium asphalt, gold foliage and distant terrain depth |
| `level-05-sci-fi` | split-track geometry and chase view | refined twin-track materials, illuminated seams and strong platform depth |

## Meta Quest / URP performance guidance

- Prefer **one main real-time directional light**. Bake static environment lighting when the scene and workflow allow; keep moving cars and gameplay objects on appropriate real-time lighting paths.
- Use GPU instancing for repeated vegetation, rocks, pylons and modular architecture.
- Add LOD Groups to trees, rocks and structures; use low-cost silhouettes/impostors for distant scenery.
- Avoid large numbers of real-time point/spot lights. Use emissive surfaces for distant sci-fi illumination and reserve local lights for nearby gameplay-critical objects.
- Keep transparent particles, volumetric effects, screen-space reflections and full-screen effects restrained; overdraw is particularly expensive in VR.
- Do not rely on desktop bloom to make emissive objects visible. Tune emissive values and exposure so the track remains readable on-device.
- Avoid motion blur, chromatic aberration, strong vignette and aggressive depth of field in VR.
- Use single-pass instanced/multiview XR rendering where supported by the project's XR configuration.
- Validate on the target Quest device. Test GPU/CPU frame time, thermal throttling, draw calls, memory and the intended refresh rate; don't assume editor performance represents headset performance.
- Keep road and gameplay materials opaque wherever possible. Use transparent shaders only when essential.

## Recommended scene workflow

1. Duplicate a level scene and preserve the original as a rollback point.
2. Apply the matching lighting profile.
3. Assign the new road/terrain materials to existing renderers only.
4. Add environment prefabs outside the driving corridor and outside critical sightlines.
5. Compare the scene to its original screenshot from the exact same camera transform and FOV.
6. Adjust only scenery/materials/lighting until the framing matches; never move gameplay geometry to imitate a generated concept image.
7. Profile on Quest, then reduce LOD distance, shadow distance, material complexity or prop density as required.

## Known limitations

The included Editor builder creates starter assets when run inside Unity. This chat environment cannot open your Unity project, inspect its existing scene hierarchy, verify its URP renderer settings, bake lightmaps, or test the result on a Quest headset. A true camera-matched 12-view replacement requires the actual Unity scenes/camera transforms or iterative screenshots from the project. This pack therefore supplies safe, editable foundations and a clear mapping, not an unverified claim of completed scene integration.
