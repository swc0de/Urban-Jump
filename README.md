# Urban Jump

A first-person brutalist parkour speedrun with one level, made in **Unity 6 LTS + HDRP**.
Movement feel comes first and the look of the map second. Everything else serves those two.

The repo is **almost code only**. Every material, mesh, volume profile and scene is generated
by editor menu commands, so the whole look can be re-tuned in code. The only binary files are
CC0 sound recordings (`Assets/UrbanJump/Audio/`) and CC0 photo textures
(`Assets/UrbanJump/PhotoTextures/`), each with a `CREDITS.md`.

---

## 1. Opening the project

> **New to Unity?** Follow [BEGINNERS_SETUP.md](BEGINNERS_SETUP.md) instead. It walks through every
> click, from installing Unity to playing the level, in plain language.

1. Install **Unity 6000.0 LTS** (made against 6000.0.58f1; any 6000.0.x should work) with HDRP support.
2. Open the folder in Unity Hub. Unity resolves the packages in `Packages/manifest.json`
   (HDRP 17.0.x, Input System 1.14.x).
3. When Unity asks to **enable the new Input System backend and restart**, click **Yes**.
4. Open **Window > Rendering > HDRP Wizard** and click **Fix All**.
5. Run **Urban Jump > Build Everything**. It:
   - creates the `Wallrunnable` (9) and `Mantleable` (10) layers and sets the project to Linear colour space;
   - creates or patches the HDRP asset (volumetric fog, decals, motion vectors, SSAO);
   - generates the procedural textures, materials and volume profiles;
   - builds `Scenes/TestCourse.unity` and `Scenes/Level1.unity` and adds them to Build Settings.
6. Open `Assets/UrbanJump/Scenes/Level1.unity` (or `TestCourse.unity`) and press **Play**.

Every step is also available on its own under the **Urban Jump** menu. After editing
`LevelBuilder*.cs`, run **Urban Jump > Rebuild Level Geometry (open scene)** to regenerate the
geometry without touching your lights or settings.

> **Note:** I wrote and compile-checked the code against the Unity 6 reference assemblies, but I
> did not run it in the editor. The first time you open it, check the Console. HDRP calls that
> can change between versions go through reflection (`HdrpBridge`), so a renamed HDRP member logs
> one warning instead of breaking the build.

---

## 2. Controls

| Action | Keyboard / mouse | Gamepad |
|---|---|---|
| Move | WASD / arrows | Left stick |
| Look | Mouse (raw delta, no smoothing) | Right stick |
| Jump / wall-jump / wall-kick | Space | A / RB |
| Crouch / slide / landing roll | Left Ctrl or C | B / LB / R3 |
| Instant restart | R | View/Select |
| Debug overlay | F1 | |
| Quality toggle (volumetrics, AO, contact shadows) | F2 | |
| Test lighting: clear blue sky on/off (off by default; the choice is remembered) | F3 | |
| Toggle ghost | G | |
| Release / recapture the cursor | Esc / click | |

Movement in detail:

- **Sprint** has no button. Keep running and you ramp from 9 to 11 m/s over 1.5 s.
- **Slide**: press crouch while moving faster than 6 m/s. A tap is enough: a slide lasts at least
  0.6 s, and pressing crouch just before landing starts one on touchdown. Slopes speed you up. Jump out of a
  slide to keep its momentum (slide-jump).
- **Wall-run**: jump at a wall at a shallow angle (the wall at least 60° off your view) while
  holding forward. Jump to leave it. Chaining wall to wall works; the same wall can't be re-run
  for 0.7 s.
- **Wall-kick**: jump while facing a wall head-on in the air. It works once per airtime.
- **Mantle / vault**: run or jump into a ledge between 0.45 and 2.2 m high. Waist-high, thin
  obstacles taken at speed become a vault, which keeps more momentum.
- **Roll**: landing faster than 12 m/s vertically is a hard landing (dip, shake and a speed
  penalty) unless you hold crouch or press it within 0.25 s of touching down.

---

## 3. Project layout

```
Assets/UrbanJump/Scripts/
  Runtime/
    Player/   MovementSettings (ScriptableObject), PlayerInputHandler, PlayerMotor,
              SlideModule, WallRunModule, MantleModule
    Camera/   CameraFeel (FOV, roll, bob, dip, shake), FPArms (procedural arms + IK)
    Game/     SpeedrunTimer, CheckpointSystem, Checkpoint, ZoneBox, GhostReplay,
              DebugOverlay, GameBootstrap
    Level/    LevelBuilder (+ .TestCourse, .Level1, .City), ZoneBlender, RotatingFan
    Audio/    ProceduralAudio (synthesised clips), GameAudio
Assets/UrbanJump/Audio/   CC0 recordings (movement, ambience, thunder, fan) + checkpoint boop (CREDITS.md)
Assets/UrbanJump/PhotoTextures/   CC0 Poly Haven concrete + rust scans (CREDITS.md)
Assets/UrbanJump/Models/   CC BY models: three tower blocks (sliced into stackable pieces), utility poles,
                           paving slabs, concrete barriers, a dwellings terrace, a cracked-concrete scan (CREDITS.md)
    Util/     Spring, MeshBuilder, GameLayers, HdrpBridge
  Editor/     UrbanJumpSetup (menu), ProceduralTextures, PhotoTextures, MaterialFactory, VolumeProfileFactory,
              ImportedBuildings (stacks the model pieces into full-size buildings; loads the props)
```

- **Timing**: physics runs at a fixed 100 Hz (`GameBootstrap.physicsRate`). All movement runs
  in `FixedUpdate`. The camera reads an interpolated position in `LateUpdate`, so it stays smooth
  at any frame rate.
- **Physics layers**: `Wallrunnable` holds faces you can run on. `Mantleable` holds tops you can
  climb onto. `LevelBuilder` assigns them by surface type, so tagging stays consistent.
- **Module priority**: mantle, then wall-run / wall-kick, then slide, ground and air.

---

## 4. Tuning movement feel

All tuning lives in **`Assets/UrbanJump/Settings/MovementSettings.asset`**. Each field has a
tooltip, and you can edit it during Play mode. Changes made during Play persist because it's an
asset. Press F1 to watch speed, state and the speed graph while you tune.

### Ground

| Setting | Default | Why | Try |
|---|---|---|---|
| `runSpeed` | 9 | Fast enough to clear a 6 m gap from a standing run. | 8.5–10 |
| `sprintSpeed` / `sprintRampTime` | 11 / 1.5 s | Rewards keeping a line without a sprint key. | 10.5–12 / 1–2.5 |
| `accelerationTime` | 0.15 s | Snappy but not instant, so input still reads as a body. | 0.08 (twitchy) – 0.25 (heavy) |
| `decelerationTime` | 0.22 s | Slower than acceleration, so letting go doesn't kill your speed. | 0.18–0.4 |
| `overspeedDecay` | 5 m/s² | Speed above top speed (from slides, wall jumps or the fan) bleeds off slowly on the ground instead of snapping back. **This is the main momentum knob.** | 3 (very slippy) – 10 |

### Air and jump

| Setting | Default | Why | Try |
|---|---|---|---|
| `jumpHeight` / `timeToApex` | 1.4 m / 0.38 s | Gravity is derived from these (g = 2h/t² ≈ 19.4). That is double real gravity, which makes the jump feel snappy instead of floaty. | apex 0.33 (punchier) – 0.42 (floatier) |
| `fallGravityMultiplier` | 1.35 | Coming down faster than going up makes jumps feel deliberate. | 1.2–1.8 |
| `jumpCutGravityMultiplier` | 2.6 | Releasing jump early cuts the arc short (variable jump height). | 2–3.5 |
| `airControl` | 0.35 | Lets you correct a line without turning in mid-air. Uses Quake-style acceleration capped at your entry speed, so air strafing can't build speed. | 0.3–0.4 |
| `coyoteTime` / `jumpBufferTime` | 0.12 / 0.15 s | Both forgive late or early presses. Going above about 0.18 s starts to feel like the game jumping for you. | 0.08–0.18 |

### Slide

| Setting | Default | Try |
|---|---|---|
| `slideStartBoost` | 2 m/s on entry, rate-limited by `slideBoostCooldown` (0.9 s) so slide-hopping can't stack it | 1–3 |
| `slideFriction` | 4.5 m/s². A flat slide from 11 m/s lasts about 1.5 s | 3–6 |
| `slideSlopeAcceleration` | 1.1 × the slope's share of gravity. Downhill slides accelerate | 0.8–1.5 |
| `slideSteering` | 0.12. Slides steer, but barely | 0.05–0.25 |
| `slideMinDuration` | 0.6 s. Releasing crouch can't end a slide sooner, so taps work | 0.4–1.0 |

### Wall-run

| Setting | Default | Why / Try |
|---|---|---|
| `wallRunMinViewAngle` | 60° | The rule from the brief. Lower it (50°) to make wall-runs easier to start. |
| `wallRunMaxDuration` | 1.5 s | Together with the curve below this caps a wall-run at about 15 m. |
| `wallRunGravity` (curve) | ×1 → ×4 → ×16 over the run | A slow sag first, then a clear "time's up" droop. Flatten the end to make long walls easier. |
| `wallRunEntryVerticalSpeed` | -0.5 … 3 m/s | Clamps your vertical speed on entry, so jumping into a wall gives a small lift and falling into one doesn't stick you to it. |
| `wallJumpAwaySpeed` / `wallJumpUpSpeed` | 6.5 / 7 | Push away and pop up. Raise the away speed for wider chains. |
| `wallJumpViewInfluence` | 0.35 | How much your view steers the jump-off. |
| `sameWallCooldown` | 0.7 s | Stops infinite climbing on a single wall. |
| `wallRunReach` | 0.6 m | How far from the capsule a wall still counts. |
| `wallRunCameraRoll` / `wallRunRollEaseTime` | 12° / 0.2 s | The roll from the brief. 8–10° is gentler. |

### Mantle, vault, landing

| Setting | Default | Notes |
|---|---|---|
| `mantleDuration` | 0.34 s | Rises first, then moves forward. Below 0.28 s it starts to feel like a teleport. |
| `mantleSpeedKeep` / `mantleMinExitSpeed` | 0.55 / 3.5 | Speed you keep after a mantle, so a chain of mantles still flows. |
| `vaultMaxHeight` / `vaultDuration` | 1.15 m / 0.24 s | Vaults keep almost all your speed. |
| `ledgeAssistHeight` | 0.6 m | In the air, an edge this low above your feet is stepped onto with full speed instead of stopping you (it used to feel like an invisible wall). 0 turns it off. |
| `hardLandingSpeed` | 12 m/s | Roughly a fall from 3.7 m. Raise it to 14 to punish only big drops. |
| `hardLandingSpeedKeep` / `hardLandingPenaltyTime` | 0.55 / 0.35 s | The cost of skipping the roll. |

### Camera

| Setting | Default | Notes |
|---|---|---|
| `baseHorizontalFov` + `speedFovBonus` | 100° + 8° | Horizontal FOV, converted to vertical for the screen's aspect ratio. The bonus ramps in between 9 and 17 m/s (`speedFovRange`). |
| `mouseSensitivity` | 0.08 °/count | Raw input, with no acceleration or smoothing. |
| `bobAmplitude` / `sprintBobReduction` | 4.5 cm / 60% | Bob is driven by distance travelled, so it never drifts out of sync with your feet. |
| `strafeRoll` | 1.5° | |
| `landingDipPerSpeed` / `landingDipMax` | 0.012 / 0.35 m | Soft landings give a small sprung dip. Hard landings give a larger one plus shake. |

Everything on the camera is a critically damped spring (`Util/Spring.cs`). Set any response to
a higher value for a snappier camera, or a lower one for a softer one.

**Suggested order of experiments**

1. `timeToApex` and `fallGravityMultiplier`. These set the character's weight.
2. `overspeedDecay`. This decides how much skill carries over between moves.
3. `wallRunGravity` and `wallRunMaxDuration`. These decide how forgiving the level is.
4. `accelerationTime`. This one is purely a matter of taste.

---

## 5. Level

Level 1 runs along +Z towards the low sun and then into the night. A first run takes 60–90 s;
an optimised run is 30–40 s.

| # | Zone | Contents |
|---|---|---|
| 1 | Storm-lit rooftop plaza | Vault wall, slide beam (1.3 m clearance), gap to a step block |
| 2 | Ledge corridor | Narrow ledge along a 62 m wall with concrete "beaks" overhead. The ledge ends in a forced right-side wall-run toward the lit arched gate |
| 3 | Gateway courtyard | Balcony, then the sodium-lit arched grille gate, a drop, and three mantle tiers with window grids |
| 4 | Transition tunnel | A sloped middle section that rewards sliding. The storm volume and daylight blend into night; the rain stops inside and starts again at the exit (`ZoneBlender`) |
| 5 | Night void | Tilted pillars over a fog sea, a forced wall-run on the giant wall, and the rotating fan whose airflow lifts you |
| 6 | Finish | A monolith under a single cold floodlight |

**Shortcuts**

- **S1 – Courtyard chain**: from the balcony, wall-run the right fin, jump to the left fin and land on tier 3.
- **S2 – Tunnel slide-jump**: slide the whole slope, then slide-jump off the short exit balcony past the first pillars.
- **S3 – Fan launch**: from the pillar in front of the fan, ride the airflow up to the high slab and run it to the final jump.

The **test course** (`TestCourse.unity`) is the grey box for tuning movement:
- ledges from 0.5 to 2.6 m;
- vault walls;
- a long wall, a chain corridor, angled walls and a curved wall;
- slide ramps;
- drop towers of 3, 6 and 9 m (to test hard landings and rolls);
- gaps from 3 to 7 m;
- a kick wall and a fan.

Use the test course while tuning, before playing the level.

Expected jump distances on flat ground: about 6.4 m at 9 m/s and about 7.8 m at 11 m/s.
The gaps in the level are sized from these, so if you change `runSpeed` or the jump values,
re-check gap sizes in `LevelBuilder.Level1.cs`.

---

## 6. Look and atmosphere

- **Geometry**: modular blocks built by `MeshBuilder`. Concrete blocks are **not perfect boxes**
  (`LevelBuilder.irregularBlocks`): every face is subdivided and warped inward by up to 1.8 cm
  (`surfaceWarp`) like real cast concrete, the warp fading out at the edges so they stay
  straight, and the edge chamfer varies from 3 to 7 cm block to block. Walkable tops are kept
  nearly flat. Colliders are still exact boxes, so none of this changes how the course plays.
- **Architectural trim** (`architecturalTrim`, visual only): copings with a drip overhang on
  wall tops, a projecting cornice band just under roof edges, and dark sealed movement joints
  every 8–11 m on long faces. Beaks, window grids, drainpipes and a brutalist background city
  fill out the rest.
- **Street furniture**:
  - utility poles are creosoted timber on concrete footings, leaning very slightly, with a
    braced crossarm, three glazed pin insulators, a lower telecom bracket with thicker lines,
    step bolts, a pole-mounted transformer on some, a guy wire on the end pole, and lines that
    terminate on insulated anchors on the walls;
  - railings have bolted base plates, a round handrail and knee rail;
  - the rooftop plant is proper air-handling units: louvred galvanised cabinets on plinths,
    fan guards on top and refrigerant pipes into the roof.
- **Concrete**:
  - HDRP/Lit with **world-space triplanar** mapping, so nothing needs UVs and textures never
    stretch;
  - three wall variants (A/B/C), each in three shades with the stain layer shifted (nine
    materials), picked per block, so neighbouring blocks never read as one surface;
  - **grime streaks**, **damp bases**, **formwork patches/repairs** (lighter and darker) and
    **rust streaks** under railing posts, pipe brackets and cable anchors are HDRP decal
    projectors placed per face by `LevelBuilder.Weather()` and the street-furniture builders.
- **Textures**: the concrete and rust use **CC0 photo scans from Poly Haven**
  (`Assets/UrbanJump/PhotoTextures/`; sources and authors in `CREDITS.md` there). Each wall
  variant is a different scan, tiled at its real-world size (2–4 m). They were levelled to the
  same average brightness as the procedural textures, so the lighting balance is unchanged.

  **Urban Jump > Photo Textures (CC0)** (a tick shows when on) switches between them and the
  fully procedural textures in `Editor/ProceduralTextures.cs`.

  To hide the repeat, the scans had their large light/dark patches and bands flattened, and a
  large stain/wetness layer (`Macro_Wall` / `Macro_Floor`, an HDRP detail map) is laid over them
  at a much bigger, unrelated tiling (about 11 m on walls, 9 m on floors). Upward faces of wall
  blocks use the floor concrete, so walkable tops never show the wall's board-form planks.
- **Street-level city** (`LevelBuilder.City.cs`): the course stands on its own block in a grid
  of 14 m roads, with 20 more blocks around it out to about 200 m.
  - **Roads**: wet asphalt (aggregate, tar-sealed cracks, patches, mirror-smooth puddles) with
    dashed centre lines, double yellow lines, zebra crossings with stop lines, manholes and
    kerb drains.
  - **Sidewalks**: two rows of real 2 m paving slabs along every block edge (the road-side row
    carries the kerb), a few cracked or broken, each sitting a few mm off level. Open courtyards
    are paved with large concrete pads. Without the models, procedural 60 cm slabs behind a kerb.
  - **Utility poles**: a line of abandoned wooden poles down one sidewalk of every road, about
    every 30 m, leaning a degree or two, with up to four wires strung between neighbours. About
    one in five is a broken, unwired pole, which ends that run of wires.
  - **Roadworks**: about a third of the stretches between junctions have a lane fenced off with
    concrete barriers (jersey blocks, striped, red, fence or tarp panels) around a hole, and
    potholes of scanned cracked concrete are scattered through the lanes.
  - **Dwellings**: a terrace of low concrete dwellings fills the block behind the start and
    fronts the block opposite the course's first stretch.
  - **Parked cars**: ten car models parked nose to tail along one kerb of most roads, facing the
    way traffic drives on that side (UK, on the left). On that side the double yellow lines
    only run near the junctions. Busier near the course, sparser further out.
  - **Traffic lights**: one on the left of every approach to a junction, at the stop line,
    facing the traffic. One lens glows: green on one road, red on the crossing road (sometimes amber).
  - **Trees**: oaks along the sidewalks without utility poles (clear of lamps and walls) and in
    the courtyards, at most `maxTrees` (90). Each switches to a simpler version further away.
  - **Dumpsters** at the backs of sidewalks and in courtyards, against the walls.
  - **People**: standing still on the sidewalks, alone or in twos and threes, in the
    courtyards, and waiting at the zebra crossings. More near the course.
  - The trash-can model was left out: its licence (Sketchfab Standard) doesn't allow the model
    file to be shared in a public repository.
  - **Street lamps**: cast-iron posts with a shepherd's-crook arm holding one big exposed filament
    bulb, every 25 m on both sidewalks. The 36 nearest the course (`maxStreetLights`) cast real light.
  - **Buildings**: each block is lined along two sides with tower blocks built from three CC BY
    models (`Assets/UrbanJump/Models`, see its `CREDITS.md`). Each model is sliced on its facade
    repeat and stacked into nine variants from 11 to 27 storeys and up to 69 m long, so windows,
    doors and balconies stay their real size. Blocks level with the night section are capped at
    52 m. Buildings more than 110 m from the course cast no shadows.
  - If the models are missing, the blocks fall back to the procedural towers below, and the
    props are simply left out.
  - Small props are merged into one mesh per 120 m cell, so the thousands of slabs cost only a
    few draw calls. They use their own random stream (`LevelBuilder.Props.cs`), so the course and
    buildings keep their layout.
- **Course props**: concrete barriers stand along the start roof's back railing (solid), and
  walkable rooftops get patches of the cracked-concrete scan as decals (`crackedDensity`, about
  one per 90 m², up to five per roof).
- **Background city**: beyond the street grid, every tower uses a procedural brutalist facade (`City_Facade`: slab bands,
  paired pilasters, recessed windows with glass, rain stains under every sill) whose window grid
  matches the lit-window map. The geometry adds projecting floor slabs every 2 or 4 storeys,
  corner fins, setback crowns, roof slabs and rooftop plant. Grime, damp, detail normals,
  city windows and rain are always procedural. If a photo set is missing, its material falls
  back to the procedural one automatically.
- **Lighting**:
  - **Storm (day)**: an overcast grey gradient sky that supplies most of the light (soft, almost
    shadowless), HDRP volumetric clouds on the *Stormy* preset, a weak high key light with dimmed
    shadows (12 000 lux), rain haze in the fog, rain particles that follow the player, and lightning
    flashes every 7–18 s (`ZoneBlender`). Exposure is pinned at EV 10.9.
  - **Tunnel**: eight hanging lamps (warm to cold) and its own dark-adapted exposure (EV 3) that
    the camera adjusts to within about a second of entering. Under the low 4 m ceilings at the
    entrance and exit the lamps are downward spots (a point light there burns the ceiling white),
    the two nearest the exit are dimmer, and the tunnel has its own gentle bloom.
  - **Night**: the storm carries on: an overcast grey sky lit from below by the city, the
    storm's volumetric clouds, rain and lightning again after the tunnel, a 13-lux moon behind
    the player, exposure pinned at EV 0.5, a cold floodlight and a local fog sea.
  - **Lamps and city windows** use HDRP's emissive *exposure weight 0*, so they glow at the same
    on-screen brightness in every zone instead of vanishing by day or blowing out at night.
- **Post-processing** (`VolumeProfileFactory.cs`):
  - ACES tonemapping;
  - a very light teal/olive grade (lift/gamma) and -25 saturation (-35 at night);
  - bloom, vignette 0.38 (storm) / 0.36 (night), film grain and slight chromatic aberration;
  - motion blur, with camera-rotation clamping so fast flicks stay readable;
  - 0.12 barrel lens distortion;
  - depth of field off.

  The Storm, Tunnel and Night profiles are blended by camera position through the tunnel.

---

## 7. Audio

`GameAudio` (on the `Game` object) plays everything from game events. Nearly every sound is a
**real CC0 recording** (public domain, free to use and share) in `Assets/UrbanJump/Audio`;
sources and authors are listed in `Assets/UrbanJump/Audio/CREDITS.md`.

- **Footsteps**: 8 trainer-on-stone steps, timed to the bottom of the head-bob so sound and
  camera agree. No step plays twice in a row and each gets a slight random pitch.
- **Wall-run**: a patter loop that fades in while you run along a wall and speeds up with you.
- **Jumps**: a jacket whoosh (4 variants), plus a push-off footstep.
- **Landings**: both feet a few milliseconds apart plus a thud on concrete that gets louder and
  deeper the harder you land; a roll adds a skid.
- **Ledges**: hands planting on a concrete edge and the pull-up, a hard breath on climbs (not on
  vaults, at most once every 1.2 s: `breathCooldown`), and a footstep as you arrive on top.
- **Slide**: a shoe skid as it starts, then a scrape loop (built from slices of the same skid)
  whose volume and pitch follow the slide speed.
- **Wind**: a strong-wind loop that rises in volume and pitch with your speed: the main
  sense-of-speed cue.
- **Rain** while it rains (fades out in the tunnel), and one of 3 real **thunder** strikes
  0.3–3 s after each lightning flash.
- **Fan**: a large industrial ventilation fan, looped, as a 3D sound at the giant fan, pitched
  down (`fanPitch`, 0.85) to sound bigger.
- **Checkpoint**: a soft, low synthesised "boop" (`Audio/Checkpoint.ogg`). The finish and
  new-PB chimes are synthesised too (`Runtime/Audio/ProceduralAudio.cs`).

"Urban Jump > Build Everything" plugs the recordings into `GameAudio`. If any are missing it
warns in the Console and uses a synthesised version instead, so the game is never silent.

**To swap in your own sounds**: replace the `.ogg`/`.wav` files (keep the folder and file
names; any number of footsteps, breaths, jumps or thunder strikes works), then run Build
Everything again. Volumes are on the `GameAudio` component: master, footsteps, movement, wind,
rain, thunder, fan, breath and checkpoint.

## 8. Speedrun systems

- **Timer**: millisecond precision, top right. It starts on the **first gameplay input** and
  stops in the finish zone. Your **personal best** is saved in `PlayerPrefs`
  (`UrbanJump.PB.<level>`) and shown under the timer ("NEW PB" when you beat it).
- **Checkpoints**: falling into the fog or below the kill height respawns you at the last
  checkpoint with the timer still running. **R** restarts the whole run (teleport, timer
  reset and ghost restart) in a single frame.
- **Ghost**: your PB run is recorded at 30 Hz, saved to `persistentDataPath`, and played back
  as a translucent capsule synced to the timer. Toggle it with **G**.

---

## 9. Performance

- Target: 60+ fps at 1080p on a mid-range GPU.
- **F2** switches between High and Low quality:
  - Low adds a volume override that disables volumetric fog, volumetric clouds, SSAO and contact shadows.
  - It also turns off the local fog volumes.
  - The setting is saved.
- Other knobs:
  - the HDRP asset's decal draw distance and atlas size;
  - the volumetric fog quality and distance on the `Fog` override in the Storm and Night profiles;
  - shadow cascade distance on the sun.
  - the street-level city: `Max Street Lights` on the Level Builder, or untick `Build City`
    (both need a geometry rebuild).
- For nicer indirect light, bake **Adaptive Probe Volumes** (Window > Rendering > Lighting). The
  scene works without them.

---

## 10. Known unknowns (check these first)

Because this was written without running the editor, look at these first:

- **Exposure and light intensities** are physically based but untested. If the scene is too
  dark or too bright, adjust the `Exposure` override in the Storm and Night profiles, or the
  intensities in `ZoneBlender`.
- **Decal orientation**: if grime streaks run upward, enable `flipDecalV` on the
  `LevelBuilder` component and run **Rebuild Level Geometry**.
- **Lens distortion sign**: if the image pinches instead of bulging, flip the sign of the
  `LensDistortion` intensity in `VolumeProfileFactory.cs`.
- **HDRP reflection warnings** (`[HdrpBridge] ... not found`): an HDRP member was renamed in
  your version. Update the string in the call site that logs it.
- **Gap sizes**: the gaps were checked by calculation, not by play. If one is impossible or
  trivial, move it in `LevelBuilder.Level1.cs` and rebuild the geometry.

---

## 11. Build order followed

1. Grey-box test course and the movement controller (`PlayerMotor` and its modules, `CameraFeel`)
2. Procedural first-person arms (`FPArms`): run sway, wall plant, two-hand mantle plant, slide hand drag
3. Materials, lighting and volume profiles (editor factories)
4. The full Level 1 layout (`LevelBuilder.Level1.cs`)
5. Timer, checkpoints, ghost and debug overlay
6. This README
