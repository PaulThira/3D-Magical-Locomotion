# Magical Locomotion: first demo

*"Moving around like a master sorcerer."* This is the first prototype of the slide-deck idea. You pick an element on the
**magic wheel**, and each element changes **how you move** through a track of floating islands.

## Run it

1. Open the project in Unity 6000.3. Unity installs the newly added `com.unity.xr.openxr` package. If it asks
   to enable the new Input System backends or to restart, say yes.
2. Menu **Magical Locomotion → Create Demo Scene (Playground)**. This writes the base materials and sky to
   `Assets/MagicalLocomotion/Resources`, creates `Assets/Scenes/MagicalLocomotionDemo.unity` and puts it first in the build list.
   **Create Island Track Scene** does the same for the floating-island track (`MagicalLocomotionTrack.unity`).
   You can also switch between them with the **Environment** field on the `MagicDemoBootstrap` component
   (Playground, Island Track, or None to use your own geometry).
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
| Open the magic wheel | **hold left grip** | **hold Tab** |
| Choose an element | tilt left stick toward a disc, **or touch a disc with the staff tip** | move the mouse toward a disc |
| Confirm | release grip | release Tab |
| Quick switch | X / Y = previous / next | Q / E, or keys 1–8 |
| Move / turn | left stick / right stick (30° snap) | WASD / mouse |
| Cast the element's movement | **right trigger** | left mouse button |
| Jump | A | Space |
| Up / down in shadow form | look up / down | R / F |

## The eight elements and how they move

Each element has two layers: a **stride** (thumbstick: its own speed, acceleration and weight) and a **cast**
(trigger: its signature movement spell). The values come from the slide idea of components of movement
(speed and steadiness). They live in `ElementDatabase` (`MagicElement.cs`), so a later composite spell can blend them.

| Element | Movement | Stride | Cast (right trigger) | Speed / Steadiness |
|---|---|---|---|---|
| ⚡ Electricity | **Lightning Blink** | quick, twitchy | hold: crackling bolt + target ring, release: instant teleport | very fast / chaotic |
| 🔥 Fire | **Blaze Dash** | fast | explosive dash where the staff points, 3 charges, can chain in mid-air, flickers | fast / unsteady |
| ✴ Light | **Radiant Beam** | normal | beam onto any surface, glide along the straight line at constant speed, no gravity | fast / perfectly steady |
| ⛰ Earth | **Stone Leap** | slow, heavy, no drift, footsteps you feel | hold to charge (rumble), release: a stone pillar erupts and launches you | slow / rock steady |
| 🌿 Nature | **Verdant Vine** | normal | grow a vine to a point, swing like a pendulum (stick pumps), release to fling | medium / organic |
| 🌊 Water | **Tidal Glide** | momentum, low friction, sways with the current | hold to ride a growing wave | medium / smooth |
| 🌙 Darkness | **Shadow Phase** | drift where you look, no gravity, **pass through walls** | hold to rush. Drawback: you can only switch away in open space | slow / steady |
| 🌀 Air | **Zephyr Flight** | floaty, drifts, feather fall | hold to fly in 3D where the staff points | medium / airy |

## The playground (default environment)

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
  World/PlaygroundBuilder.cs   the sandbox plateau (default)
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
