# TurboVerse VR — native Unity rebuild

The active project is this nested `TurboVerseVR/TurboVerseVR` folder. The outer
web project and legacy `unity/` folder are not runtime dependencies. The
requirements and visual reference are in `../RebuildRequirements/`.

## Run and validate

Use Unity 6000.3.31f1 (URP 17.3.0, OpenXR 1.19.1, Meta OpenXR 2.7.1).
Set `UNITY_EDITOR` to the editor executable, then run from this folder:

```sh
export UNITY_EDITOR="/path/to/Unity"
"$UNITY_EDITOR" -batchmode -nographics -projectPath "$PWD" \
  -runTests -testPlatform EditMode -testResults "$PWD/Builds/editmode-results.xml" \
  -logFile "$PWD/Builds/editmode.log"
"$UNITY_EDITOR" -batchmode -quit -projectPath "$PWD" \
  -executeMethod TurboVerse.Editor.TurboVersePlatformSetup.BuildAndroid \
  -logFile "$PWD/Builds/android.log"
```

`TURBOVERSE_BUILD_OUTPUT` can override the APK output path. Android targets
ARM64, IL2CPP, Vulkan only, API 29 minimum / 34 target and
`com.wiibloke.turboversevr`. For a macOS standalone build use
`-executeMethod TurboVerse.Editor.TurboVersePlatformSetup.BuildDesktop`.
For a new Quest install use `adb install -r Builds/TurboVerseVR.apk`. For an
in-place update use `adb install -r` with the APK signed by the same identity
as the installed app. Launch with
`adb shell am start -n com.wiibloke.turboversevr/com.unity3d.player.UnityPlayerGameActivity`;
collect logs with `adb logcat -s Unity`.

## Controls

Enter selects, arrows navigate/steer, Up accelerates, Down brakes, Space fires,
C changes camera, Escape pauses/returns, P previews a selected level, and
Tab enables session-only All Levels in Editor. B is Editor-only world debug.
Default Quest controls use left stick/trigger to steer/accelerate and right
trigger to brake; A/X selects/fires, Y (left controller) or gamepad X changes
camera, and the menu button (gamepad Start) pauses. During a race B (H on a
keyboard) hides or shows the race HUD and the choice is remembered; in menus
and on the pause screen B still goes back. Left-handed settings
swap the steering and gas controller.
Quest 3 is the optimization target; Quest 2 is an explicit fallback and
Ultra is not enabled for Quest 2/3S/unknown devices. Refresh requests are
reported separately from actual display capability; no physical device results
are implied by Editor tests.

## Home, course selection and options

The supplied logo is centered over the road; the checkered RACE flag opens
the 20-course selector instead of launching a race. Settings and Leaderboard
are at the upper corners. The selector shows all 20 illustrated course maps
with terrain and weather in an eight-column grid. Select any card to open the
large course map with its route, splits, surface changes and special events.
PLAY starts an unlocked course; PREVIEW takes a no-progress demo drive even
on a locked course. BACK TO LEVELS (or B/Escape) returns to the selected card;
HOME returns to the main menu. Press **A + B together** on the right Quest
controller or on a gamepad to unlock PLAY for all courses for the current
session. This works from the home screen, selector and course map without
changing saved campaign progress. Tab in the Editor remains a debug toggle.

The home menu now also includes **Daily Challenge** and **Endless** launch
buttons. Daily runs use a deterministic UTC-date seed and rotating level.
Endless chains seeded runs with increasing minimum level pressure and keeps its
leaderboard separate from campaign and daily scores.

Options are focused on controls and quality: controller hand, steering assist,
camera mode, quality, comfort vignette, controller vibration, speed units (MPH
or KPH, saved), recenter, reset settings, volumes and **Combat**. Acceleration
assist is removed and remains off for existing saves. Combat is on by default;
off gives pure racing and dodging,
with no firing, enemy fire, burning traffic or fire pickups. Space Battle and
the other bonus games are unchanged. **Medium** uses the Quest 2
fallback and requests 72 Hz; **High** uses Quest 3 APIs and requests 90 Hz;
**Ultra** is Quest 3-only and requests 120 Hz. The current display response
is reported separately from the request. The selected quality is saved.
Classic Arcade uses a flat orthographic 2D projection; Immersive VR uses
perspective. Both modes retain all five race cameras, cycled with Y. Classic
defaults to top-down (chase on Medium); Immersive defaults to the overhead
view. The comfort vignette darkens the outer edge at speed, under turbo and
during bonus entry; it applies only in Immersive VR. Controller vibration
gives a light pulse on firing, scales impact strength with damage, and builds
during the transition into a mini-game; it stays off during mini-game play.
Reset settings keeps campaign progress and leaderboard scores.
On Quest, startup and **Recenter View** align your current horizontal gaze
with the course ahead. Menus stay aligned to the course when you look around.

Race HUD now shows drift charge/boost tiers and ghost deltas. Sustained road
drift builds a three-tier meter; releasing into a straight line triggers a
tiered boost burst with haptic tier pulses. Seeded runs record a personal-best
ghost per level+seed, render it as a translucent car, and show live +/- delta.
The result panel also reports rival pace win/loss time delta.

The supplied 29-second intro is separate from race music and effects. It
plays on home, does not loop, and resets when returning home or starting a
race/demo. Defaults are 45% intro, 45% race music and 70% effects. A demo
starts after 30 seconds on home without activity; menus suppress it. Idle
demos choose a different course and camera, and PREVIEW shows the chosen
course in the top-down camera (or close-behind on Medium). A visible
`DEMO • PRESS ANY KEY / TAP TO EXIT` hint stays on-screen. Demos never
unlock courses and restore the previous camera when exiting.
Entering a bonus lane crossfades from the race track into its own looping
music: `Shoot em up` for Space Battle, `Puzzle` for Island Maze and `Funnel`
for Tunnel Breaker. The race track resumes from its previous position when
the player returns to the road. Mini-game music uses the race music volume.

To render the native home, level grid, course preview and options screens,
run `-executeMethod TurboVerse.Editor.TurboVerseCapture.CaptureMenus` with
graphics enabled. The PNGs are saved under `Builds/Menus`.

## End-of-level results

The result dock keeps the course visible and shows `LEVEL COMPLETE`, the
six-digit level score and total, and an animated time bonus/penalty panel.
The target is 6:00 on the circuits (3:00 on the drag strips); each rounded second faster/slower is worth 10 points.

Courses can be stretched per level with `TrackSchedule.Stretch(level)`: the layout, hills, junctions, obstacles, pickups, bonus zones, timer and finish line all scale with it, and roadside scenery repeats along the extra road. All twenty circuits are 2× long (5.85 km), so climbs are about half as steep and bends twice as wide; the drag strips are not stretched. Bonus lanes are built after the stretch so their entry and return points match the stretched splits.
The final score is available immediately even while the countdown runs.
Levels 1–19 include NEXT LEVEL, HOME and a clickable next-course preview.
Level 20 shows `CAMPAIGN COMPLETE` and RESTART CAMPAIGN instead. Game Over
shows RETRY LEVEL and HOME without a bonus panel. Retry keeps banked score
and levels played; continuing carries damage, speed, shield and fire state.
HOME starts a fresh run.

Completion plays an ascending jingle and confetti; final completion adds
staggered fireworks. Medium suppresses celebration particles. The local
TOP 10 prompt appears immediately after qualifying Game Over, or after 4.5
seconds at final completion; it can also be opened from the trophy. Only
explicit consent saves initials, score, level reached, levels played and
date/time to `turboverse-leaderboard.json` in the game's persistent data
folder on this headset. No browser cookies or network are used; the
previous native preference data is read if no game file exists.
`-executeMethod TurboVerse.Editor.TurboVerseCapture.CaptureResults`
writes native completion, countdown, penalty, target, final, Game Over and
leaderboard screenshots to `Builds/Results`.

## Premium race presentation (all 20 levels)

Select **Race** on any level. With either camera mode selected on the
home screen, Y/left controller, gamepad X or C (desktop) cycles from farthest
to closest: overhead, chase, close, in-car, then front, and wraps back to
overhead. The front camera sits 1.5 m above the road just ahead of the nose.
The view changes without an on-screen camera name; a saved camera stays
selected until changed. In the headset the overhead view tilts so the car sits
near the middle of a level gaze. Exterior cameras allow for the headset's own
height, so they keep the same framing for every player.
Exterior views use a smoked-glass HUD: a ribbon with LEVEL, score and TIME above
the road (to the left in the overhead view), DAMAGE and FIRE in the left
cluster, and speed, gear and BOOST in the right cluster. In the headset the
clusters turn towards the driver. Hiding the HUD leaves the in-car dashboard lit.
`-executeMethod TurboVerse.Editor.TurboVerseCapture.CaptureCameras` renders every
camera to `Builds/Cameras`.
The cockpit is a sealed cabin attached to the vehicle, not the XR camera, so
no road shows below the windscreen and window line. It is authored around the
driver's eye: the headset's resting position is read when the in-car view is
selected, a race starts or the view is recentred, and the cabin is fitted to
it. The tracked camera is never moved, and leaning or looking around leaves the
cabin still. It takes the seat's heading rather than the body's cosmetic slip.
The existing readouts move onto the dashboard screens in this view (speed, gear,
RPM as gear progress and boost in the middle, damage left, fire right) and
return to the HUD in exterior views. REAL WORLD uses graphite, silver and
yellow; SCI-FI recolours the same geometry with brighter cyan. The cabin and
wheel share one material and two draw calls, with occlusion and strip-light
spill baked into vertex colours. Regenerate it from this folder with
`blender -b --factory-startup --python-exit-code 1 --python Tools/Blender/turboverse_cockpit.py`,
which fails if the road could be seen through the cabin.
`-executeMethod TurboVerse.Editor.TurboVerseCapture.CaptureCockpit` renders the
cabin from several head positions to `Builds/Cockpit`.
In VR the menus are centred at eye level and
fill the view. The race HUD stays fixed to the course rather than following head movement, with dark neon-edged panels spread to the outer edges and the lower readouts below the car. The comfort vignette is head-locked and darkens only the edges.
Both drag races use a clear blue airfield sky and a large sun. Hangars have
pitched roofs, ribbed walls, segmented doors and signs; parked aircraft have
shaped fuselages, swept wings, engines, cockpit glazing and landing gear.
The VR menus share a fixed, centred view slightly farther away from the headset;
they do not follow head movement. The settings Back button is centred below the
options and is also reachable with up/down navigation.
Steering assist defaults to Off. Low, Medium and High reduce corner drift by
up to 5%, 10% and 20%, but never steer the car away from a rail. Curves,
including split approaches, still require player correction. Ultra on Quest 3 increases scenery
density, weather particles, surface detail, anisotropy, shadow range and
resolution, and uses 4× MSAA with a 1.15 render scale. Course selection
prebuilds the maze and warms shader variants before racing; a level-loading
progress bar shows scenery preparation, shader compilation and completion.
Overhead banners have rounded geometry and rims.
Later courses can finish away from their start. Mountain and alpine courses
include steep switchback climbs and descents. Terrain, roadside scenery and
tunnels follow the road's elevation. The car pitches with the grade, and road
shots follow it vertically without turning with the road. Uphill grades drain
turbo faster; flat and downhill sections keep its normal duration. Crash rails
follow the road edge and grade. Hitting a rail bounces and slows the car and
adds damage. Weather particles stop inside road and bonus tunnels and resume outside.
The HUD is shown only in the main game: it hides during bonus entry, play and
return transitions, including the mini-game instructions and notifications. The
pause menu remains available.
Road jumps and their warnings have been removed. Pickups stay on the road and
turbo builds smoothly instead of producing a sudden lurch.
`-executeMethod TurboVerse.Editor.TurboVerseCapture.CaptureHeadset` renders a
simulated Quest eye to `Builds/Headset`, including `level-01-chase.png`.
`-executeMethod TurboVerse.Editor.TurboVerseCapture.CaptureHud` writes chase,
cockpit, NEON, KPH and settings views to `Builds/Hud`. At the first NEON gantry,
move to the far left under the downward chevrons to take the orbital route.
Staying in the centre takes the main route. The course and its world selection
rules have not changed. Level 1 has no split roads or mini-game triggers.
When a junction offers a world change, the destination is previewed beyond the
gantry in cool, translucent mist. Taking the indicated lane clears the mist as
you pass beneath the sign; a cyan arch sweeps out and recedes behind the car.
The same treatment is used for TERRA to NEON and NEON to TERRA.

To update the existing sideload installation, authorize USB debugging and run
`../scripts/deploy-quest.sh` after the Android build. It signs the APK with the
installed app's identity, updates it in place and launches it. `-executeMethod TurboVerse.Editor.TurboVerseCapture.CaptureOpenRoad`
with graphics enabled writes both camera views for each world, signs, a bend,
a close-up and a Level 2 control to `Builds/OpenRoad`. The comparison views
force the world at the same station; they are not headset captures.

### TurboVerse GT (all road and mini-game cars)

The player and rival cars on all 20 levels are the Blender-modelled TurboVerse GT.
To regenerate it (tested with Blender 5.3), run this from this folder:

```bash
blender -b --factory-startup --python Tools/Blender/turboverse_gt.py -- \
  --fbx Assets/RaceLegends/Resources/Cars/RL_TurboverseGT.fbx --preview Builds/CarPreview
```

`RLCarImport` merges each mesh into one submesh and keeps the material zones
in vertex alpha for `RL_Car.shader`. `CarHandling` is presentation only and
does not change `RaceSimulation`. It points the car along its direction of
travel, rolls and pitches the body on planted, spinning, steering wheels,
keeps the contact shadow on the road and trails the camera. In NEON, the
hover pods bank with the body. `-executeMethod TurboVerse.Editor.TurboVerseCapture.CaptureGT`
with graphics enabled writes chase, steer, orbit, top, parked, NEON and
rival views to `Builds/GT`. `-executeMethod TurboVerse.Editor.TurboVerseCapture.CaptureGate`
writes approach, under-gantry and after-crossing views for both world changes to `Builds/Gates`.

## Road and weapons

Hold A or X (Space on desktop) to fire every 0.2 seconds. Release the button
used to select Race before firing. Cyan hexagons mark upgrades, not coins:
lightning advances one gear, a bullet fan or dropped ammunition increases
firepower (x2, x4, x8), a shield grants five seconds of immunity, and the
spanner repairs up to 30 damage. There is one spanner per level up to level
12 and two from level 13. A normal TURBO pickup boosts to x16 for
three seconds without replacing the underlying gear. Red-ringed mines are
hazards; shoot them or steer clear.

Enemy fire now uses 3D world-space projectiles instead of camera-facing icon
cards: bullets are compact tracers, missiles visibly turn and bank with a
limited seek rate, and landmines drop, bounce once, then settle flush to the
road while blinking. All three follow road bends/hills/splits and keep their
existing damage values.

### Damage

Enemy fire does 4, 8 or 16 damage (bullet, missile, mine), traffic contact
2-20, a barrier 16, roadside objects 24-36 and drag traffic 24. A hit costs
gears according to half its damage. Damage carries into the next level, and
Retry starts with none. It takes a cumulative toll, shown by smoke and flames
from the bonnet; steering centres as quickly as before and never pulls.

| Damage | Top speed | Steering response | Visual |
| --- | --- | --- | --- |
| 25% or more | 92% | 80% | Light smoke |
| 50% or more | 84% | 65% | Thick smoke |
| 75% or more | 75% | 50% | Black smoke and flames |

Winning any bonus mini-game repairs 50 damage.

Handling is grounded: bends push the car toward the outside edge in proportion
to bend angle and speed (stronger on later levels and loose surfaces, 20%
lighter in NEON, reduced by steering assist up to 20% on High). Steering is
calmer at speed, and overdriving a corner scrubs up to 25% of speed. Gears
build speed smoothly, reaching top speed in about ten seconds; braking for
hairpins is optional but holds a tighter line. Releasing steering after
correcting a corner settles residual drift on the following straight; leaving
a corner uncorrected can still carry the car into the outside rail.

Courses are built from circular arcs. No corner exceeds 90 degrees: levels
1-4 cap bends at 55 degrees and levels 5-10 at 75 degrees. From level 11,
only the two or three sharpest corners on each lap reach 90 degrees. Corner
radius tightens from 230 m on the early levels to 65 m on level 20, so long
courses include long sweeping curves. Separate sections of road always stay
at least 150 m apart, so roadside scenery never lands on another part of
the track.

Gravel and snow patches reduce steering grip and add drift; snow can cause
a 1.1-second spin. Sandstorm cyclones are visible ahead and can spin the car
once per hazard; demos steer away. The orange B markers on the outer lanes
at 840 and 1900 award 150 points once each. The race HUD keeps up to five
icon-only notifications stacked on the left, including a deduplicated
current hazard warning.
Pause provides clickable Resume, Exit to Home and, in mini-games, Exit Mini.
`-executeMethod TurboVerse.Editor.TurboVerseCapture.CaptureGaps` renders
the B bonus, cyclone, pause and expanded controls screens to `Builds/Gaps`.

### Traffic and rivals

Ordinary cars and weavers are passed as you drive; on later levels they are
faster and change lanes more often. Attacking rivals match your speed, line up,
signal, then commit:

| Rival | From level | Signal | Attack |
| --- | --- | --- | --- |
| Weaver | 1 | None | Swings from side to side |
| Blocker | 3 | Amber lights on the side it will move to | Cuts into your lane and slows |
| Tailgater | 4 | Flashing amber, **CAR BEHIND • CHANGE LANE** | Sits on your bumper, then lunges |
| Brake-checker | 5 | Red brake lights | Brakes hard directly ahead |
| Rammer | 7 | Amber lights, coming up beside you | Swipes across into you |
| Pincer | 9 | Both cars signal, **PINCER • GO WIDE** | A pair closes in from both sides ahead |

Each signal lasts about a second on early levels, falling to 0.6 on level 20, with a
tone, a light controller tap and a HUD warning. Steer away, brake or accelerate
to escape. You can shoot a rival ahead or beside you while it lines up or
signals; from level 5, shots no longer stop it once it has committed, and the
exhaust flame never burns an attacker. A tailgater holds its fire. Only one
attack happens at a time, and none start at forks, near bonus lanes, in hard
corners, on narrow road or straight after a hit.
Traffic comes in waves, each just after a shield pickup, with quieter road between.

All the settings are in `TrafficTuning` in `TrackSchedule.cs`, by level; the
behaviour is in `RaceSimulation`. The same seed and driving always give the same traffic.

### Optional bonus lanes

Steer into the signed outer lane **before the fork**. Staying in the centre
or on the other side keeps you racing on the main road. Floor markings show
your speed from the mouth of the single lane. You keep your approach speed
and can steer, accelerate and brake until the cyan pad. At the pad the game
takes over, accelerates and centres the car for hyperspeed or hyperspace.

Tunnel Breaker runs on levels 2, 6, 10, 14 and 18, Island Maze on 3, 7, 11, 15
and 19 and Space Battle on 4, 8, 12, 16 and 20, so no level has two mini-games.
`TrackSchedule.ExitSide` alternates the exit left and right in bonus-level
order across all three mini-games.

| Bonus | Left exit | Right exit | Route |
| --- | --- | --- | --- |
| Tunnel Breaker | 2, 10, 18 | 6, 14 | Underground TERRA fork, flat 90-degree turn, then the open hyperspeed tunnel |
| Island Maze | 7, 15 | 3, 11, 19 | Same hyperspeed entry, then the top-down island maze |
| Space Battle | 4, 12, 20 | 8, 16 | NEON slip road, accelerating run-in and progressive climb to a 70% grade (about 35 degrees), then hyperspace |

The video also shows overhead TERRA/NEON gantries, SPLIT AHEAD and JUMP
AHEAD/HOLD GAS boards, roadside SLOW signs, red traffic signals and hay bales.
Roadside impacts deal 24 (hay), 36 (signal) and 32 (sign) damage; shields
prevent damage but not the physical slowdown. The finish gantry and tiled
line are visible near the end of each race.
The reference captures `level-01-junction.png`, `level-01-obstacle.png`,
`level-01-slow.png` and `level-01-finish.png` show these additions.
`level-01-corner.png` shows player and rival yaw while steering; all road
vehicles follow their local course heading, with separate steering response.

## Visual comparison captures

`-executeMethod TurboVerse.Editor.TurboVerseEntryConcept.Capture` uses the
live simulation, road, camera and HUD. With graphics enabled it writes
30 fps sequences for levels 3 and 4, sampled views for the other bonus
levels (cockpit on 15 and 16) and a main-road bypass view per fork to
`Builds/EntryGameplay`.

`-executeMethod TurboVerse.Editor.TurboVerseCapture.CapturePremium` writes both
worlds for all 20 levels to `Builds/Premium`. `-executeMethod TurboVerse.Editor.TurboVerseCapture.Capture` (batchmode with
graphics, i.e. without `-nographics`) writes PNGs of level 1, Tunnel Breaker,
the Space launch/battle and the level 5 NEON world to `Builds/Captures` for
comparison with `../RebuildRequirements/Media`. Run it twice after editing
runtime scripts: the first batchmode run can use the previously compiled
assembly. Compare `level-01-approach.png` and `level-01-pass.png` for road
motion, `level-01-cars.png` for vehicle detail, `level-05-fire.png` for a
four-shot volley and `level-05-split.png` for the neon fork. The close-up
and volley use staged gameplay states, not headset recordings.

## Game features

Tunnel Breaker and Space Battle began as C# ports of the original `breaker.ts`
and `space.ts`, using the original overhead cameras on desktop (XR moves only
the rig). Their harder levels are tuned so that a player can still clear every
car or enemy: Tunnel Breaker narrows a wave only where the paddle could not get
from one car to the next, and in Space Battle the late waves stop speeding up,
their dives are slower and raiders from behind pass beside the ship. EditMode
tests play both games with the player's speed and a 0.1 second reaction delay. The leaderboard is a local top 10 (3 initials, score, level, date)
stored in the game's persistent JSON file only after explicit consent;
revoking consent deletes it. Settings cover controller hand, acceleration and
steering assists, music/effects volume and the persisted Quest 3 / Quest 2
headset profile.

### Island Maze (levels 3, 7, 11, 15, 19)

The maze is a top-down island, tilted slightly and zoomed out further to show
more of the road, with a smaller player car. Hold accelerate to drive at x4
and steer left or right before each fork to pick a road; braking while accelerating
slows to x2, and releasing the throttle coasts to a stop. The car no longer
drives itself. Any road that does not lead to
the flag ends the bonus: wrong turns either hook round the coast road back to
START or hit a dead-end barrier. Five distinct wall hits also end the bonus;
holding against a wall does not repeatedly count as a hit.
Boost pads (x8 for 2.2 s) sit on some correct roads. The time
limit is the correct route at x4 plus a small
margin. Reaching the checkered FINISH scores 10000 + 100 per whole second
left and repairs 50 damage. Each return adds two junctions, tightens the clock and adds dead ends.
Tunnel Breaker (levels 2, 6, ...) also gets harder on each return.
`-executeMethod TurboVerse.Editor.TurboVerseCapture.CaptureMaze` writes desktop
and simulated headset maze views for levels 3 and 19 to `Builds/Maze`.

### Concrete tunnels

The road tunnel at each fork and the Tunnel Breaker bore use cast concrete
(`TunnelKit`): a procedural formwork texture with pour joints, tie holes and
water staining, a dark plinth, vertical walls and an elliptical arched vault.
Pairs of jet fans hang under the crown and spin while you drive. The desktop
Tunnel Breaker camera looks straight down, so it shows only the walls; the
headset also shows the vault and fans. `-executeMethod
TurboVerse.Editor.TurboVerseCapture.CaptureTunnel` writes the approach, bore,
branch and Tunnel Breaker views (desktop and headset) to `Builds/Tunnel`.

## Assets and remaining device gate

Music and icons are copied from the sibling `turboverselite/Music` and
`turboverselite/icons`; the three supplied mini-game MP3s are stored in
`Assets/Resources/Music`. No runtime network or paid asset is required. Do not
claim a Quest 3-exclusive API without current vendor documentation. The
included Meta OpenXR 2.7.1 API reports refresh requests as asynchronous;
the diagnostics show the requested and last reported rates separately.

Physical Quest 3 validation is still required: 120/90/72 refresh and frame
pacing, both eye views, controller disconnection/reconnection, haptics, and
comfort in all mini-game phases. No connected headset was available to this
implementation; do not report these checks as passed.
