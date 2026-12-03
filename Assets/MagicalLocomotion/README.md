# Magical Locomotion: first demo

*"Moving around like a master sorcerer."* This is the first prototype of the slide-deck idea. You pick an element on the
**magic wheel**, and each element changes **how you move** through a track of floating islands.

## Run it

1. Open the project in Unity 6000.3. Unity installs the newly added `com.unity.xr.openxr` package. If it asks
   to enable the new Input System backends or to restart, say yes.
2. Menu **Magical Locomotion → Create Fantasy Glade Scene (editable)**. This builds the Elemental Glade
   in the editor and saves it as `Assets/Scenes/MagicalFantasyGlade.unity`, first in the build list. It is a
   normal scene: you can see it in the Scene view and move, delete or add objects. The generated meshes and
   materials are stored in `Assets/MagicalLocomotion/Generated/FantasyGlade`. Running the menu again rebuilds
   the scene from scratch and overwrites your edits.

   Other menu items: **Create Playground Scene** and **Create Island Track Scene**. Their worlds are generated
   when you press Play. You can also pick the world with the **Environment** field on the `MagicDemoBootstrap`
   component (Fantasy Glade, Playground, Island Track, or None to use your own geometry).
3. Press **Play**. With no headset you get the desktop fallback (see controls below).

You can also put the `MagicDemoBootstrap` component on any empty GameObject. Everything (sky, track, rig, staff,
wheel, FX) is built from code, so there are no prefabs to wire up.

### Meta Quest build (one-time setup)

1. *File → Build Profiles*: switch to **Android** (Meta Quest).
2. *Project Settings → XR Plug-in Management → Android tab*: tick **OpenXR**.
   Under **OpenXR**: add the interaction profile **Oculus Touch Controller Profile** (and/or *Meta Quest Touch Plus*),
   and enable the **Meta Quest Support** feature. Do the same on the Windows tab if you use Quest Link.
3. *Player → Other Settings*: Minimum API level 32 or higher, Scripting Backend **IL2CPP**, Target Architectures **ARM64**.
4. *Graphics / Quality*: use the `Mobile_RPAsset` for Android.
5. Build And Run with the headset connected.

With Quest Link you can press Play in the editor with the headset on. The rig detects XR automatically.

## Controls

| | Meta Quest Touch | Desktop |
|---|---|---|
| Open the magic wheel | **hold left grip**, or **tap** it to keep the wheel open | **hold Tab**, or **tap** it to keep the wheel open |
| Choose an element | tilt left stick toward a disc, **or touch a disc with the staff tip** | move the mouse toward a disc |
| Confirm | release grip (or press it again after a tap) | release Tab (or press it again after a tap) |
| Quick switch | X / Y = previous / next | Q / E, or keys 1–8 |
| Move / turn | left stick / right stick (30° snap) | WASD / mouse |
| Cast the element's movement | **right trigger** | left mouse button |
| Jump | A | Space |
| Take off (Air only) | A | Space |
| Steer while flying (constant forward glide where you look) | left stick left / right, turn your head | A / D or ← / →, mouse |
| Climb / sink while flying | hold A / hold B | hold Space / hold Left Ctrl or F |
| Super speed on / off (Air, 4× flight speed) | double-tap A | double-tap Space |

## The eight elements and how they move

Each element has two layers: a **stride** (thumbstick: its own speed, acceleration and weight) and a **cast**
(trigger: its signature movement spell). The values come from the slide idea of components of movement
(speed and steadiness). They live in `ElementDatabase` (`MagicElement.cs`), so a later composite spell can blend them.

| Element | Movement | Stride | Cast (right trigger) | Speed / Steadiness |
|---|---|---|---|---|
| ⚡ Electricity | **Lightning Blink** | quick, twitchy | hold: crackling bolt + target ring, release: instant teleport | very fast / chaotic |
| 🔥 Fire | **Blaze Blast** | fast | hold to blast a wobbly fire stream from the staff and ride it where it points: speed 1.5× → 4.5×, flame length ×1.25 per second held. Leaves a trail of flames → glowing embers → ash on the ground that slowly heals back to meadow (~45 s, `BurnTrail`). **Fire bomb:** hold Tab (both thumbsticks clicked on Quest; in Fire the wheel opens with Shift + Tab) to charge a swelling ball of fire at the staff, release to set off a huge explosion: the longer the charge, the bigger the fireball (+0.6× per second, up to 5×, `BlazeDash.BombGrowthPerSecond` / `BombMaxScale`), while the blast always covers 50% of the meadow area and throws you 50 m into the air (`FireBomb`, `BlazeDash.BombLaunchHeight`, 4 s cooldown) | fast / unsteady |
| ✴ Light | **Radiant Beam** | normal | beam onto any surface, glide along the straight line at constant speed, no gravity | fast / perfectly steady |
| ⛰ Earth | **Stone Leap** | slow, heavy (1.6× gravity), no drift, footsteps you feel. **Smashes whatever it bumps into** (not the floor, terrain or anything over 8 m) | hold to charge (rumble, a thump each second). 1 s = 1 pillar, 2 s = 3, 3 s = 5 … up to 30 s = 59. Hold an arrow key or Space (A on Quest) while charging to charge faster (`StoneLeap.BoostMultiplier`). Release: a pillar bursting up under your feet launches you onto a straight row of pillars in the direction you look, and you ride along their tops while each next pillar erupts just ahead of you. You ride at the charging speed (2 pillars per second, × the boost while a boost key is held) and drop off the far end. The pillars stand for 6 s | slow / rock steady |
| 🌿 Nature | **Verdant Vine** | normal | grow a vine to a point, swing like a pendulum (stick pumps), release to fling | medium / organic |
| 🌊 Water | **Tidal Glide** | momentum, low friction, sways with the current | hold to raise a curling, painted-water wave under you and ride it where you look (A / D slide sideways). While you ride it swells (taller and wider) and the ride surges more and more; bigger waves (height × width) are faster. Let go and you glide on along its path, further the bigger the wave was (12 m for the initial wave, up to 250 m, `GlideDistance`), while the wave rolls on by itself, still growing, until it reaches the edge of the world and sinks away. Shape it with Shift + arrows (B + right stick on Quest): Up taller, Down lower, Left / Right stretch that side. Let go of Shift and it slowly returns to its initial size (2.5 m tall, 8 m wide). Tuning in `TidalGlide` | medium / smooth |
| 🌙 Darkness | **Shadow Phase** | glide along the ground with normal gravity, **pass through walls** | hold to rush. Drawback: you can only switch away in open space | slow / steady |
| 🌀 Air | **Zephyr Flight** | low gravity (0.2×), drifts, feather fall. **Jump to fly** (the only element that can fly): constant forward glide where you look, left / right slides, hold jump to climb (you keep your height when you let go), hold descend to sink, touch the ground to land. **Double-tap jump for super speed** (4×, `ZephyrFlight.SuperSpeedMultiplier`); double-tap again or land to stop | hold to soar in 3D where the staff points | medium / airy |

## The Elemental Glade (default environment)

A floating island in the pastel sky, with two moons painted into the sky. You start in the magic circle under
the **Heart of Magic**, a spinning crystal with eight element orbs circling it. Stone paths lead out to
**eight shrines**, laid out in the same clockwise order as the wheel. Each emblem in the circle points to its shrine.

| Shrine | Direction | What's there |
|---|---|---|
| Electricity | N | glowing storm spires under a dark cloud that throws lightning at them |
| Fire | NE | a mound of rock with a lava top, embers and four burning braziers |
| Light | E | a white stone henge around a floating sun orb, with a beam of light into the sky |
| Earth | SE | a natural rock arch, floating boulders and amber crystals |
| Nature | S | a giant pastel tree with hanging vines, glowing mushrooms and falling petals |
| Water | SW | a pond with lily pads, fed by a waterfall from a floating rock |
| Darkness | W | a purple crystal grove and a crescent-moon arch in drifting fog |
| Air | NW | floating stepping stones inside spinning wind spirals |

Around them are pastel trees, glowing mushrooms, flowers, ruined columns, floating lanterns and fireflies. A rope
bridge leads to the **Portal Isle** (Sanctum of All Magic Forces). More islands float in the sky: one with a
waterfall, one with crystals and one with a blossom tree. You can reach them with magic.

## The playground

A 120 × 120 m floating plateau with a 2 m grid floor (so you can feel speed and distance), a low border wall,
pastel trees, and one test area per kind of movement. Each area has a signpost facing the spawn circle.

| Area | Where | What's there | Good for |
|---|---|---|---|
| Magic circle | centre (spawn) | the eight element emblems, controls sign | trying the wheel |
| Runway | north | 45 m straight lane, markers every 10 m, two hoops | Water, Fire, Air |
| Steps & Pillars | east | 12 stairs to a 3 m ledge, a ramp, pillars from 1 m to 6 m | walking, jumping, Earth |
| Gaps | south-east | 2.5 m high platforms with 3, 5, 7 and 9 m gaps, a vine pod above each gap | Fire, Electricity, Nature |
| Shadow Garden | west | three walls and a sealed vault with a crystal inside | Darkness |
| Spire | north-west | 15 m tower, 12 floating steps spiralling up, vine pods and hoops | Air, Light, Nature, Earth |

## The island track

The Sanctuary (spawn) has a magic circle with the eight element emblems. From there:
**1 The Gap** → **2 The Ledge** (raised) → **3 The Spire** (tall tower, green anchor pods for vines and beams) →
**4 The Shadow Wall** (go through it as Darkness or over it) → **5 The Stream** (long winding ribbon, made for Water) →
**Sanctum of All Magic Forces** (goal portal). If you fall into the clouds you respawn at the last safe ground.

## Look and feel

- **Wheel**: the painted wheel from the sketchbook. Eight coloured discs with their hand-drawn glyphs (waves, framed arch,
  eight-pointed star, flame, bolt, spiral, crescent and moon, sprout) sit on a silver ring with beige dashes. Spokes run to a
  Vitruvian figure in the centre, which takes on the colour of the element you hover. The active element has a rotating gold marker.
- **Staff**: from the character sketches. A crescent moon cradles an orb that glows, lights and sparkles in the element's colour.
- **World**: the pastel gradient of the slide deck (sky blue, butter, peach, pink, lavender) as the sky, with floating islands, a cloud sea and drifting motes.
- Every element has its own particles (embers rise, droplets fall, leaves drift, shadow smoke) and haptics.

## Code map

```
Scripts/
  MagicDemoBootstrap.cs        builds everything
  Core/MagicElement.cs         elements, colours, stats (speed, steadiness, weight)
  Core/MagicInput.cs           Quest Touch + keyboard/mouse → intents, haptics
  Core/PlayerRig.cs            OpenXR rig (TrackedPoseDriver), desktop fallback, CharacterController
  Core/MagicMaterials.cs       URP materials (Resources-backed for builds)
  Wheel/MagicWheel.cs          the magic wheel + selection
  Wheel/ElementGlyphs.cs       the element symbols as strokes
  Wheel/ElementEmblem.cs       painted disc used by wheel, HUD and world
  Locomotion/MagicLocomotion.cs  active element, shared velocity, helpers
  Locomotion/Modes/*.cs        one class per element
  FX/MagicStaff.cs, FX/MagicFX.cs
  World/SkyAndLight.cs         pastel sky, light, fog
  World/WorldKit.cs            shared pieces: islands, crystals, pods, hoops, trees, signs
  World/FantasyGladeBuilder.cs the Elemental Glade (default)
  World/FantasyProps.cs        particle emitters, spinners, orbiters, lightning, light pulses
  World/PlaygroundBuilder.cs   the sandbox plateau
  World/TrackBuilder.cs        the floating-island track
  UI/ElementHud.cs             wrist charm with the active element
Editor/MagicalLocomotionSetup.cs   menu: create scene + material assets
```

## Next steps (from the slides)

- Composite spells (1, 2, 4, 6 or 8 elements): blend the `ElementInfo` stats and chain modes. More elements means
  more power and more glitchiness, fewer elements means stable and predictable.
- Drawing a shape or writing a word with the controller to pick the element composition.
- Drawing the spell's blast and merging it with the movement.
- Comfort options (vignette while moving fast, smooth turn).
