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
| Spell Creator | B + A, or with the wheel open: pointer in the centre, right trigger | Shift + Space, or with the wheel open: pointer in the centre, left click |
| Spell book page (wheel open) | X / Y | Q / E |
| Quick switch | X / Y = previous / next | Q / E, or keys 1–8 |
| Move / turn | left stick / right stick (30° snap) | WASD / mouse |
| Cast the element's movement | **right trigger** | left mouse button |
| Jump | A | Space |
| Take off (Air only) | A | Space |
| Steer while flying (constant forward glide where you look) | left stick left / right, turn your head | A / D or ← / →, mouse |
| Climb / sink while flying | hold A / hold B | hold Space / hold Left Ctrl or F |
| Super speed on / off (Air, 4× flight speed) | double-tap A | double-tap Space |
| River form on / off (Water) | click both thumbsticks | Tab (the wheel moves to Shift + Tab) |
| Make a lake (Water) | as a river: right trigger; riding a wave: click both thumbsticks | as a river: left mouse; riding a wave: Tab |
| Ride a river (Water) | touch it; left stick up / down = faster / slower; B = step off | touch it; ↑ or U / ↓ or D = faster / slower; Shift = step off |
| Advanced move of a single element or a two-element spell (Quest; in a spell, the ADVANCED element's move) | squeeze the **right grip**, then pull the **right trigger** (hold both for a hold move like the fire bomb or the prism dash); clicking both sticks works too. Light: on the ground it aims the prism dash, in the air (or inside a chrome circle) it is nuclear light. Nature: plants grow where you look (or where the stick points). Air: take off and climb. Earth: meteor dive (in the air). Darkness: at night hold to aim, let go of the trigger to teleport | Tab / Space 
| Spell Creator, ELEMENTS tab, without pointing | **X / Y** move the highlight round the element wheel (X clockwise, Y counter-clockwise, starting at Water; tilting the left stick toward an element works too), **left grip** puts it in the slot and moves on to the next one (1, 2, then on to 3 to 6: bind after two for a two-element spell, after four for a four-element one, or after six for a six-element one); flick the **right stick** left / right to change the slot. On this tab X / Y don't change the tab: point at the tabs to switch | mouse 
| Six-element spell (slots 5 and 6) | **right trigger**: 1st element's basic move; **left trigger** (hold): 2nd element's basic move; **right grip + right trigger**: 3rd element's advanced move; **right grip + left trigger**: 4th element's advanced move; **left stick click**: 5th and 6th elements' advanced moves at the same time; **hold the right stick**: ride the 3D shape with all six merged (without a shape it plays 5 into 6 in a row) | Click; Z (hold); X; C; G; V |

## The eight elements and how they move

Each element has two layers: a **stride** (thumbstick: its own speed, acceleration and weight) and a **cast**
(trigger: its signature movement spell). The values come from the slide idea of components of movement
(speed and steadiness). They live in `ElementDatabase` (`MagicElement.cs`), so a later composite spell can blend them.

| Element | Movement | Stride | Cast (right trigger) | Speed / Steadiness |
|---|---|---|---|---|
| ⚡ Electricity | **Lightning Blink** | quick, twitchy | hold: crackling bolt + target ring, release: instant teleport. **Thunderstorm and storm riding:** while Electricity is selected a storm rolls in over 3 s (`Storm`): the sky, light and fog turn dark grey, a deck of heavy clouds drifts above the mountain (base 125 m), rain pours and lightning strikes around you every 2.5–7 s, mostly into trees and water, lighting the land up, with thunder rumbling in the controllers later the further away it hit. Press Tab (both thumbsticks on Quest; Shift + Tab opens the wheel): you shoot up as a bolt into the clouds and travel among them (35 m/s, Shift / B for 3×), looking down at the land through the rain (the fog opens up while you are up there). A flickering bolt always shows where lightning would strike: the **nearest tree or water** to the point below you (within 400 m: trees, the river, the lake and any water you made), with a ring where you will land. Pull the trigger (left click) or press Tab again and you come down as lightning: the bolt hits the tree top or the water and you stand beside the trunk or on the bank. Tuning in `LightningBlink.Cloud.cs` (`CloudAltitude`, `CloudSpeed`, `StrikeSearch`) and `Storm.cs` | very fast / chaotic |
| 🔥 Fire | **Blaze Blast** | fast | hold to blast a wobbly fire stream from the staff and ride it where it points: speed 1.5× → 4.5×, flame length ×1.25 per second held. Leaves a trail of flames → glowing embers → ash on the ground that slowly heals back to meadow (~45 s, `BurnTrail`). **Fire bomb:** hold Tab (both thumbsticks clicked on Quest; in Fire the wheel opens with Shift + Tab) to charge a swelling ball of fire at the staff, release to set off a huge explosion: the longer the charge, the bigger the fireball (+0.6× per second, up to 5×, `BlazeDash.BombGrowthPerSecond` / `BombMaxScale`), while the blast always covers 50% of the meadow area and throws you 50 m into the air (`FireBomb`, `BlazeDash.BombLaunchHeight`, 4 s cooldown) | fast / unsteady |
| ✴ Light | **Radiant Beam** | normal | beam onto any surface, glide along the straight line at constant speed, no gravity. **Chrome meadow and prism dash:** while Light is selected every tree, bush, flower, grass clump and mushroom of the meadow turns to polished chrome (tinted with its own colour, `ChromeGarden`). Hold Space (A on Quest): a beam shoots from your head where you look and grows the longer you hold (120 m per second, up to 1.5 km); it reflects off up to 10 chrome plants and trees. Let go and you travel along it, bounce by bounce, at 200 km/h, or 10× that (2000 km/h) while the sun is up. The dash ends where the beam hits the ground or a rock, or in the air (you drop with a little momentum). Space does not jump in Light. Tuning in `RadiantBeam.Prism.cs` (`PrismSpeed`, `DaySpeedMultiplier`, `MaxBounces`, `BeamGrowth`). **Nuclear light:** in the air press Tab (both thumbsticks on Quest; in Light the wheel opens with Shift + Tab): a blinding flash turns a circle of the ground straight below you into pure mirror chrome, sweeping out from the centre with a shockwave ring. The circle's radius is 2× your height above the ground when you cast it (5–250 m), and every tree, plant and rock inside turns chrome too, even after you switch element. Standing inside a chrome circle, a pillar of light marks its edge where you point; press Tab and you are teleported there, in any direction. A circle lasts 3 minutes, then recedes; up to 4 at once (`RadiantBeam.Nuclear.cs`, `NuclearZone`) | fast / perfectly steady |
| ⛰ Earth | **Stone Leap** | slow, heavy (1.6× gravity), no drift, footsteps you feel. **Smashes whatever it bumps into** (not the floor, terrain or anything over 8 m) | hold to charge (rumble, a thump each second). 1 s = 1 pillar, 2 s = 3, 3 s = 5 … up to 30 s = 59. Hold an arrow key or Space (A on Quest) while charging to charge faster (`StoneLeap.BoostMultiplier`). Release: a pillar bursting up under your feet launches you onto a straight row of pillars in the direction you look, and you ride along their tops while each next pillar erupts just ahead of you. You ride at the charging speed (2 pillars per second, × the boost while a boost key is held) and drop off the far end. **The row climbs like a staircase:** every 5 pillars the pillars are 5 m taller (pillars 1–5 at the launch height, 6–10 +5 m, 11–15 +10 m … up to +55 m for a full 59-pillar charge, `StoneLeap.StepEvery` / `StepHeight`), so the longer you charge, the higher you climb; you hop up each step as you reach it. The pillars stand for 6 s. **Craters:** with Earth, **every fall** of 1.5 m or more (off a cliff or the mountain, off the end of the pillar row, a jump) digs a crater where you land, 5 % as deep as you fell (a 70 m fall digs 3.5 m, radius 4× the depth, at least 1 m, `MeteorCrater`, `StoneLeap.MinCraterFall`), and the plants, trees, bushes and rocks around it are torn apart and their pieces thrown outward (further for bigger falls). Landing on a pillar or a rock digs nothing, only the blast. **Meteor dive:** in the air hold Shift + Space (B + A on Quest) to plunge at 3× gravity. A meteor dive, or any fall of 6 m or more, also buries you in the crater floor for 0.2 s before you climb out (`StoneLeap.BurySeconds` / `BuryDepth` / `MinMeteorFall`). **The land repairs itself:** over 3 minutes each crater slowly fills back in and its rock turns back into meadow; in the last 40 s the scattered pieces shrink away and the torn-apart plants and trees grow back one by one (`CraterHealer.HealSeconds` / `RegrowSeconds`). The saved terrain is never changed | slow / rock steady |
| 🌿 Nature | **Verdant Vine** | normal | grow a vine to a plant or tree (**vines hook only to plants and trees**: the meadow's and your own, with about 1° of aim forgiveness so far trees can be hit; never to the ground, rocks or walls), swing like a pendulum (stick pumps), release to fling. **The hooked vine feeds the plants:** while hooked, every plant within 7 m of the anchor grows **4× bigger every second** and the number of plants there **multiplies by 4 every second** (new lush plants sprout among them), up to 16× size and 400 plants (`VerdantVine.Hook.cs`: `HookGrowthPerSecond`, `HookAreaRadius`, `MaxHookSize`, `MaxHookPlants`). What grew stays when you let go. **The vine is 10× faster** than before: it shoots out and hauls you in ten times as fast, up to 1500 m/s (`VerdantVine.VineSpeedMultiplier` / `MaxReelSpeed`). **Charged vine:** hold Space (A on Quest) and then pull the trigger (left click), while still holding or up to 1.5 s after letting go: the longer you held, the longer the vine reaches (28 m with no charge, about 100 m after 1 s, 500 m after 2.5 s, **2 km after 5 s**, `VerdantVine.VineChargeSeconds` / `MaxChargedRange`), and the stronger (up to 4× pumping and reeling, plus a long vine hauls you in fast) and lusher (up to 4× thicker, leaves bursting all along it) it is. Leaves gather at the staff and a buzz ticks each second while you charge. **Growing plants:** hold a direction (WASD / arrows, left stick on Quest) and press Space (A): plants sprout in that direction and spread on (1.5 m/s, up to 30 m away; they grow in slowly, `GrowingPlant.GrowRate` = 1.2, and get lusher at half the old pace, `VerdantVine.GrowthPace` = 0.5) while you hold, following the direction you hold (let go of the direction and the patch just thickens). The longer you hold, the bigger (up to 3.5×) and lusher they get: grass, daisies and chamomile, then zinnias, ageratum, marigolds and salvia, then cosmos and sunflowers, then bushes and trees (`GrownPlants`, `VerdantVine.Growth.cs`). You stand still while growing; Space with no direction still jumps. Grown trees can hold a vine. **Plant power:** the denser the plants around you (the meadow's and your own, within 6 m), the more control you have: up to 1.9× walking speed, 2.5× snappier turning, full steering in the air, 2.5× vine pumping, faster reeling and 1.6× vine range; green motes rise around you when it kicks in | medium / organic |
| 🌊 Water | **Tidal Glide** | momentum, low friction, sways with the current | hold to raise a curling, painted-water wave under you and ride it where you look (A / D slide sideways). While you ride it swells (taller and wider) and the ride surges more and more; bigger waves (height × width) are faster. Let go and you glide on along its path, further the bigger the wave was (12 m for the initial wave, up to 250 m, `GlideDistance`), while the wave rolls on by itself, still growing, until it reaches the edge of the world and sinks away. Shape it with Shift + arrows (B + right stick on Quest): Up taller, Down lower, Left / Right stretch that side. Let go of Shift and it slowly returns to its initial size (2.5 m tall, 8 m wide). Tuning in `TidalGlide`. **River form:** tap Tab (both thumbsticks clicked on Quest; in Water the wheel opens with Shift + Tab) to turn into a river: you flow along the ground where the staff points (desktop: where you look) at 14 m/s, stick forward / back faster / slower, A / D drift sideways, and lay a 3.2 m wide river behind you. Tap Tab again to take shape (switching element does it too). **The river stays**, and if you end within 5 m of where you started it closes into a loop. **Riding it, like a carousel:** whenever Water is selected, touch any of your rivers and you are locked onto it and carried along its middle (the way you were moving, or else the way you look) until you press Shift (B on Quest). A loop goes round and round; on an open river you turn round at each end and ride back. Up arrow or U (left stick up) speeds up, Down arrow or D (left stick down) slows down, from 1 to 45 m/s (starts at 8 m/s), and the speed stays where you leave it. After stepping off you glide on, and a river takes you again only once you have left it and touch it anew. Up to 16 rivers, then the oldest dries up. Tuning in `TidalGlide.River.cs` and `WaterRiver`. **Lake (wave + river together):** as a river pull the trigger, or while riding a wave tap Tab: the water pools into a swirling lake just ahead of you (radius 8 m for the initial wave, 5–40 m, bigger for a bigger wave; the river stays, the wave sinks into it). The lake stays. With Water selected, go into it (walking, gliding or on a wave) and you come out on the opposite shore, straight across through its middle, at the same speed. Up to 8 lakes. Tuning in `TidalGlide.Lake.cs` and `WaterLake` | medium / smooth |
| 🌙 Darkness | **Shadow Phase** | glide along the ground with normal gravity, **pass through walls** | **Shadow paths:** your own shadow lies on the ground (cast by the moving sun) and dark paths lead from it to the shadows of the 4 closest objects (trees, rocks, bushes ..., up to 30 m away). Point the staff (desktop: look) at one, it glows; pull the trigger to slip along it into that shadow at 12 m/s, through anything in the way. From there the paths lead on to the next 4 shadows (not back to the one you are in), so you move shadow to shadow, one at a time. The shadows, and the paths, move with the sun. **Headset on, your real shadow:** your shadow is drawn from your tracked head and controllers (head, shoulders, arms out to your real hands, the staff, torso and legs, projected along the sunlight), so it crouches, leans and waves with you, and the paths start at your shadow's head. Reach so that your shadow's hand or staff tip touches a pool and that path is chosen (pointing the staff works too). No shadow near: hold the trigger to rush. **Under the moon** (the whole night): paths reach 10× as far (300 m) and every shadow speed is 10× (`ShadowPhase.MoonBoost`), and you can **teleport wherever you point**: hold Shift (B on Quest) to aim, a turning ring of darkness marks the spot (up to 1.5 km), press Space (A) to be there. By day Shift + Space only buzzes. Drawback: you can only switch away in open space. Tuning in `ShadowPhase` and `ShadowCasters` | slow / steady |
| 🌀 Air | **Zephyr Flight** | low gravity (0.2×), drifts, feather fall. **Jump to fly** (the only element that can fly): constant forward glide where you look, left / right slides, hold jump to climb (you keep your height when you let go), hold descend to sink, touch the ground to land. **Double-tap jump for super speed** (4×, `ZephyrFlight.SuperSpeedMultiplier`); double-tap again or land to stop | hold to soar in 3D where the staff points | medium / airy |

## The Spell Creator (custom spells)

A full-view **control panel** (`SpellCreator`), laid out like a character creator in the game's own pastel style. On desktop it opens straight ahead of you (the view levels out) at whatever distance fits the whole panel in the window; world objects between you and the panel (a tree crown, a bush) are hidden while it is open. On the SHAPE tab a big shape zooms the stage out, so the camera never ends up inside it.
Open it anywhere: **Shift + Space** (B + A on Quest), or click the magic wheel's **centre**. You and the world behind
it stop while it is open; it does not open while your element cannot be stopped (e.g. inside a wall as a shadow).

- **Top bar:** tabs **ELEMENTS**, **PATH**, **LOOK**, **BLAST**, **STATS** (keys 1–5).
- **Left, the spell card:** the **BASIC** and **ADVANCED** element slots (click one to select it), below them
  **SPECIAL 1** and **SPECIAL 2** to merge a second combo (see Four-element spells), the spell's name
  (Fire + Water = Steam ...), recipe and moves. Below it the **spell book**: click a saved spell to load its
  elements and drawings.
- **Centre, the sketch stage.**
- **Right, the tab's tools:** the element wheel (ELEMENTS), the sketch tools (PATH, LOOK), or the six movement
  components and how to use the moves (STATS).
- **Bottom:** the controls, **Random**, **Close**, **BIND SPELL**.

### Sketching a spell (PATH and LOOK)

Drawing works like a 3D sketching app (`SpellSketch.cs`): you draw on a **plane facing you through the stage**
(its frame shows where it is); **turn the stage** and **move the plane nearer or farther** to draw in any direction.

- **PATH** shows a small you on a map grid that is **the whole 360 m map**, you in the middle. **It is drawn in 3D**: the brush moves on a level plane over the map, and the scroll wheel (right stick on Quest) raises or lowers it, also while you draw, so a stroke climbs and dives (a gold frame shows the height, a stalk drops from the brush to the map, and the label under the stage reads the flight height in metres). A **MAP SCALE** slider (with - / +) sets how much of the map the grid covers, from the whole map down to an 18 m patch (`SpellSketch.PathScale`, saved with the spell; log scale) (a square = 90 m, the gold arrow is where you face; `SpellSketch.PathWorldScale` = 300 m per unit across, `PathHeightScale` = 40 m per unit up). The line you draw is
  the path your **special move** flies you along: it always starts at you, and each new stroke continues from the
  end of the path. The flight follows the ground: each point's height is above the terrain under it (at least 1.5 m), and crossing the map's edge carries the path with you. The special flies it (at 12 m/s + 6 × its speed, faster on long paths so it takes 14 s at most) instead of the first element's advanced
  move, and the second element's advanced move finishes, as before. A wall or the ground in the way ends the flight.
- **LOOK** shows a big you on a podium. The lines you draw around it are the spell's look: at your size, they glow
  around you in the second element's colour **whenever you cast** and during the special (`SpellAura`).
- **Tools:** Draw, Erase (point at a line), Undo, Redo, Clear (this tab's lines), Reset view, **Mirror** (LOOK: each
  line is copied to the other side), and three stroke profiles: **Round**, **Flat**, **Ribbon** (tapered).
- Drawings are saved with the spell when you bind it (PlayerPrefs, one per spell, `SketchStore`).

### The BLAST shape (ride your own shape)

The **BLAST** tab (key 4) is a small 3D shape editor in the style of Gravity Sketch (`SpellCreator.Blast.cs`). It
shows you (1.8 m tall) on a 2 m grid with a gold arrow where you ride. **Once a spell has a blast shape, V (right thumbstick click)
rides it: Blast Ride** (`BlastRide`), with all the spell's elements merged; Click stays the basic move. It plays like Water's wave, with
your shape instead of water. Hold V and the shape rises under you and surges forward where you look (A / D
slide sideways); it slowly grows and surges while you ride; let go and you glide off while the shape rushes on and
shrinks away (`BlastShape`). You always stand **on top of the shape**: above the figure if the shape is under it, otherwise on top of its middle. A gold disc in the editor shows the spot.
Bigger shapes go faster, and the spell's speed adds to it. Without a blast shape nothing changes.

- **Primitives:** Sphere, Cube, Cylinder, Cone, Torus. Pick one and click in the stage to place it (1 m across) on
  the drawing plane.
- **Select:** click a piece to select it (it turns gold), drag to move it.
- **Tube:** draw a line; it becomes a solid tube. **Surface:** draw two lines; a sheet is stretched between them.
- **The selected piece:** Bigger / Smaller, Wider / Taller / Longer, Turn / Tilt / Roll (15°), Duplicate, Delete
  (or the Delete key). **Reverse** (or Shift on desktop) makes the stretch and turn buttons go the other way.
- **Mirror:** each new piece gets a copy on the other side of the middle. Undo / Redo / Clear / Reset view as in
  the other tabs; turn the stage and move the drawing plane the same way.
- The shape is saved with the spell's drawings; the spell book marks spells with one `#blast`.

### 3D shapes in the SHAPE tab (each one a way to travel)

The **SHAPE** tab (between LOOK and BLAST; key 4) has every 3D shape on a yellow card, with a list of each shape's ride under it (yours marked): **None**, **Sphere**, **Capsule**, **Tube**, **Disc** or
**Cube**. The shape appears around the figure as part of the spell's look, at its riding size, and **Smaller /
Bigger** makes it 0.5×–2.5× (bigger is faster). Each shape has its own way of moving you on **V** (right thumbstick click)
(`VehicleRide`), with **every element of the spell merged** into it (each movement stat taken from one element, see below, their colours mixed, a burst of each element as it starts; `ShapeRideSpecial`); it also takes over V from the blast wave ride. Click (the trigger) is always the first element's basic move. This works in two-element spells too. The spell book marks the
spell with `&sphere`, `&capsule`, `&tube`, `&disc` or `&cube`. The six buttons sit in two rows of three. Once the elements make a spell, a note points to the SHAPE tab. On Quest the **left grip** steps through the shapes on SHAPE, no pointing needed. In the game the shapes are glowing cages, so you can see them
from inside, and every shape you ride (these and the blast shape) is coloured with **all the spell's element colours** as a
gradient, first element to last: bottom to top on solid shapes, along the lines of the cages (a tube runs through the
colours from its mouth to its end).

| Shape | Move | How it moves you |
|---|---|---|
| Sphere | Rolling Orb | Hold V: roll inside a ball where you look (or where the stick points). It keeps its momentum, speeds up downhill and bounces off walls; Space / A hops. |
| Capsule | Sky Pod | Hold V: lift off and fly where you look. Stick forward / back = faster / hover, sideways = strafe, Space / Ctrl (A / B) = climb / sink. Let go and you drop out with your speed. |
| Tube | Tunnel Dash | Press V: a tube shoots out where you look (up to 60° up or down, stopping short of walls) and pulls you through it at speed. Keep holding to chain the next tube. |
| Disc | Hover Disc | Hold V: skim on a disc half a metre above the ground, drifting round corners as you look. Stick forward / back = boost / brake, Space / A hops. |
| Cube | Cube Launch | Hold V: a cube appears under your feet and launches you into the air, with a ring shockwave racing out along the ground below you in all the spell's element colours (0.85 opacity, fading as it spreads to 7 m). The slot stats shape the jump: speed = launch power, acceleration = how quickly the push builds (a sharp kick or a longer shove), gravity = your arc and hang time (the launch is evened out so the peak stays about 20-30 m), steadiness = sway in the air. Steer with the stick in the air; land still holding V and the next cube launches you again. Let go for the finisher. |

**How the elements share a shape ride (V).** Every element of the spell gets one job in the ride, by its slot
(`ShapeElements`, `ShapeRideSpecial`). The same element does the same thing in the same slot, whatever the shape:

| Slot | Job | When |
|---|---|---|
| 1st element | **Surface**: the shape's feel and its mark on the world | the whole ride |
| 2nd element | **Ability** on Z (left trigger) | mid-ride, 1 s cooldown |
| 3rd element (two-element spell: the 1st) | **Ability** on X (right grip) | mid-ride, 1 s cooldown |
| 4th element (two-element spell: the 2nd) | **Finisher** | when you let go of V |

| Element | Surface | Ability | Finisher |
|---|---|---|---|
| Fire | throws fire sparks | fire blast forward | explodes, launching you up |
| Water | slides, keeping its momentum | water surge, slipperier for a moment | becomes a wave: you glide on, falling slowly |
| Air | trails wind | updraft | flings you high, then you glide down |
| Earth | lands with a slam | ground slam in the air / stone hop on the ground | a stone pillar rises under you (6 s) |
| Light | sparkles with light | light dash | flash forward |
| Electricity | snaps up to speed | blink 7 m ahead | chain-zap to where you look (45 m) |
| Nature | climbs walls on vines | vine grapple where you look (30 m) | a giant lily pad under you (`LilyPad`: round, veined, red-orange upturned rim with a notch, sometimes a white lily; 6 s, at most 2 at once) |
| Darkness | trails wisps of shadow | shadow dodge 4 m to the side | shadow-jump 12 m forward |

**The ride's movement stats each come from one element**, not added up (`ShapeElements.SpeedFrom` ...,
`CustomSpell.ShapeInfo`), so the order you pick the elements in changes how the shape moves:

| Stat | Four elements | Two elements | What it does in the shapes |
|---|---|---|---|
| Speed | 1st | 1st | top speed of every shape (Earth 0.35 slowest ... Electricity 1.0 fastest) |
| Acceleration | 2nd | 1st | how fast the shape picks up speed and turns (ball, disc, pod, cube, blast); in the tube, how soon you reach full speed |
| Gravity | 3rd | 2nd | the ball's and disc's falls and hops, the flight after a tube or a finisher; a heavy pod sinks and a light one floats; the cube rises faster when light |
| Steadiness | 4th | 2nd | how much the ride sways from side to side (Earth / Light 1.0: none, Electricity 0.25: about ±2 m/s) |

The Spell Creator's how-to card lists which element gives each stat.

After the finisher you fly on (steering a little) until you land, then Click is your basic move again. The Spell
Creator's how-to card lists the four jobs for the spell you are making.

**One element leaves its mark on the world as you ride**: of the spell's elements, the highest in this order
(`ShapeElements.MarkOrder`): **Fire > Earth > Water > Nature > Electricity > Light > Air > Darkness**. So a spell
with Fire always burns; Darkness only marks the world when none of the others is in the spell.
Ground marks appear while the shape is within 3 m of the ground:

| Mark element | What it leaves behind you |
|---|---|
| Fire | a burning trail (flames, embers, ash that fades) |
| Earth | stone pillars that rise behind you and sink after 3 s |
| Water | a river (it stays, up to 16 rivers) |
| Nature | rose bushes lining your path, pink (and now and then cream-white) full blooms on dark green leaves; they stay (`RoseBush`, up to 60, the oldest wilts away) |
| Electricity | charred strike marks |
| Light | a chrome ribbon on the ground, 1.6 m wide, following the terrain; it narrows away after 20 s (`ChromeTrail`, up to 4 trails) |
| Air | a trail of small clouds behind you, on the ground or in the sky; they drift up and thin away after 7 s (`CloudPuff`, up to 70) |
| Darkness | clusters of jagged shadow spikes erupting behind you, standing 4 s then sinking (`ShadowSpike`, up to 90; you can't trip on them) |

Earth as the surface element also digs a small crater with its ground slam. The shapes' gradient shells use
`VehicleRide.ShellAlpha` (also in the Spell Creator preview); the tube's skin uses `VehicleRide.TubeAlpha` = 0.85.

| | Meta Quest Touch | Desktop |
|---|---|---|
| Point | right controller | mouse (free cursor while the panel is open) |
| Click a button, pick an element, draw | right trigger | left click (hold to draw) |
| Turn the stage | left stick | right-drag or arrow keys |
| Draw plane nearer / farther | right stick up / down | mouse wheel |
| Tabs | X / Y | Q / E or 1–5 |
| Undo / Redo / Mirror / Clear | the buttons | Z / Y / M / Delete |
| Bind | A | Space |
| Close (from any tab) | B | **X**, Esc, Backspace or Left Ctrl |

- **Bind:** the spell and its drawings go into your **spell book** (8 slots, kept between sessions; the oldest is
  dropped when full) and it is in use at once.
- **Two wheels, one wheel button:** the magic wheel has two pages, shown as tabs above it: **ELEMENTS** (the basic
  elements) and **SPELL BOOK** (your custom spells). With the wheel open, **X / Q** shows the elements and **Y / E**
  the spell book (Quest: or touch a tab with the staff tip). It opens on the spell book while a spell is in use, on
  the elements otherwise. With a spell whose advanced move uses Tab, the desktop wheel is **Shift + Tab**; the wrist
  HUD reminds you. Picking an element (wheel, 1–8, or Q / E with the wheel closed) ends the spell.
- **Shift + Space** stays its move where it already is one: Earth's meteor dive in the air, and Darkness' moon
  teleport at night (as the element, or as a spell's advanced move).

**The movement components** (`SpellCombos.cs`): light elements (Air, Fire, Light, Electricity) give the **power
half** (speed, acceleration, air control), heavy elements (Earth, Water, Nature, Darkness) give the **control half**
(steadiness, friction, gravity). Gravity is the two gravities multiplied (Air + Earth = 0.2 × 1.6 = 0.32). The twelve
light + light and heavy + heavy combos have hand-made stats, and Storm and Depression have overrides. The spell
reshapes the shared **stride** (walking speed, acceleration, stopping, air steering, a sway when it is unsteady) and
runs the core element's cast with the spell's gravity and steadiness; the cast itself keeps its own speeds.

### Basic + advanced movement

Every element has a **basic** movement (its trigger cast) and an **advanced** one (its special button). A spell
takes the basic movement of its **first** element and the advanced movement of its **second**:

| Element | Basic (trigger) | Advanced |
|---|---|---|
| Electricity | Lightning Blink | Storm Ride: Tab (both sticks) up into the clouds, again to strike down |
| Fire | Blaze Blast | Fire Bomb: hold Tab (both sticks), release |
| Light | Radiant Beam | Prism Dash: hold Space (A); Nuclear Light: Tab in the air |
| Earth | Stone Leap | Meteor Dive: Shift + Space (B + A) in the air |
| Nature | Verdant Vine | Plant Growth: direction + Space (stick + A) |
| Water | Tidal Glide | River Form: Tab (both sticks), trigger as a river makes a lake |
| Darkness | Shadow Paths | Moon Teleport: at night Shift (B) to aim, Space (A) to go |
| Air | Zephyr Soar | Flight: Space (A) to take off, double-tap for super speed |

How it works (`MagicLocomotion.UpdateSpellOwner`): the spell runs the first element's mode with its own advanced
moves switched off (`ElementLocomotion.AllowAdvanced`). When you press the second element's advanced button
(`AdvancedStart`), that element's mode takes over with the trigger off, until its move is done (`AdvancedBusy`),
then hands back. So Fire + Water is a fire-blast ride on the trigger and river form on Tab. Buttons the advanced
move uses belong to it: with Air, Light or Nature as the advanced element, Space starts that move instead of
jumping (Nature only with a direction held); with Darkness, Shift at night starts aiming.

### Special move: Shift + Tab + Space

Every combo also has its own **special** move: hold **Shift + Tab + Space** together (Quest: **B + A + click the
left thumbstick**). It owns the movement until it ends, then the spell's basic movement takes over again. A single
element has no special (a little fizzle). The chord wins over its parts: if Shift + Tab already opened the wheel,
the wheel closes again, and Shift + Space waits 0.15 s before opening the Spell Creator in case Tab joins in.

The special **merges the advanced moves of both elements**, one after the other:

1. The **first** element's advanced move, its shape, in the **second** element's colour.
2. As soon as that one is done, the **second** element's advanced move as the finisher.

E.g. Fire + Water (Steam): a blue fire bomb blasts you up, then you come down as a river. Water + Fire: a river
form in fire's colour, then a fire bomb. The special presses each move's buttons for you (the stick still
steers); Earth hops first if you are on the ground, since its meteor dive needs the air, and Darkness' moon
teleport works by day during a special.

Both parts run with **both elements' movement components added together** (`CustomSpell.SpecialStats`): speed,
acceleration, air control and friction are summed, steadiness tops out at 1, and gravity multiplies (two light
elements float). So a special is stronger than either element on its own.

A combo can still get a move of its own: subclass `ComboSpecial` and register it in `ComboSpecials`
(`Locomotion/ComboSpecial.cs`); it then replaces the merged move.

### Four-element spells (two combos merged)

Two combos can be **merged** into one four-element spell. In the Spell Creator's ELEMENTS tab, fill the two lower
slots on the spell card (**SPECIAL 1** and **SPECIAL 2**) with a second combo; all four elements must differ
(picking one that is already in a slot swaps them). **Unmerge** (under the element wheel) empties the lower slots
again, and **Random** gives four elements while merging. E.g. Steam (Water + Fire) + Super Jump (Earth + Air) =
**Primal Elements**.

**One fixed button per element**, the same in every four-element spell, whatever the elements are:

| Slot | Element | Desktop | Meta Quest Touch | Move |
|---|---|---|---|---|
| BASIC | 1st (first combo) | left click | right trigger | its basic move |
| ADVANCED | 2nd (first combo) | **Z** | left trigger | its advanced move |
| SPECIAL 1 | 3rd (merged combo) | **X** | right grip | its advanced move |
| SPECIAL 2 | 4th (merged combo) | **C** | left thumbstick click | its advanced move |
| | special | **V** (or Shift + Tab + Space) | right thumbstick click (or B + A + left stick click) | the 3rd element's advanced move, then the 4th's as the finisher. **With a 3D shape or a blast shape, V rides the shape with all four elements merged instead**, and the special is on Shift + Tab + Space only |

Each button plays that element's advanced move for you (it presses the move's own buttons, like the special does;
the stick still steers) and hands back to the basic move when it is done. The elements' own advanced buttons
(Tab, Space, Shift ...) are off in a four-element spell, so Space always jumps and Tab always opens the wheel.
Two-element spells keep their controls as before. In the Spell Creator, the merged slots show their buttons.

- **Stats:** all **four** elements' movement components **added together**: speed, acceleration, air control and
  friction summed, steadiness capped at 1, gravity multiplied (`SpellCombos.StatsOf(a, b, c, d)`). The spell and its
  special both use them, so four-element spells are much stronger; the stride multipliers still cap at 2.5× speed.
- **Names:** each of the 70 sets of four elements has its own name, whichever two combos made it
  (`SpellCombos.QuadNames`), from **Primal Elements** (Water, Earth, Fire, Air) to **Balance** (Light, Nature,
  Darkness, Electricity).
- A drawn **PATH** replaces the 3rd element's move and the 4th finishes; the **LOOK** glows in the 4th element's
  colour. The four-element spell keeps its own drawings, apart from either combo's.
- In the spell book and on the wheel its emblem shows the four elements in a square (first combo on top).

### Six-element spells

Fill slots 5 and 6 on the spell card after 3 and 4 (the third row; **Unmerge** steps back from six to four, then
to two). The spell takes the same 3D shapes (SHAPE tab) and drawn paths as a four-element one. In play:

| Element | What it does | Quest | Desktop |
|---|---|---|---|
| 1st | its basic move | right trigger | Click |
| 2nd | its basic move (it takes over while you hold the button, and hands back 0.6 s after you let go) | left trigger | Z |
| 3rd | its advanced move | right grip + right trigger | X |
| 4th | its advanced move | right grip + left trigger | C |
| 5th + 6th | both advanced moves **at the same time** (`TogetherSpecial`) | left stick click | G |
| all six | the **merged move**: ride the 3D shape (surface 1st, abilities 2nd / 3rd as usual, finisher 6th) | hold the right stick | V |

The right grip is the modifier, like the advanced move of single elements. Walking and the merged ride both use
the six-element rule in `SixElementStats.For` (`SpellCombos.cs`):

- **Light elements** form a priority queue, **Fire > Light > Electricity > Air**. Of those in the spell, the
  1st gives **acceleration**, the 2nd **speed**, the 3rd **air control** and the 4th **steadiness**.
- **Dark elements** give the control half: **gravity** is 50 / 50 **Water** and **Darkness**, **steadiness**
  50 / 50 **Earth** and **Nature**.
- Six of the eight elements always include at least two light and two dark ones, so some roles can be empty:
  with fewer than 3 light elements air control is their average; a 4th light element shares steadiness 50 / 50
  with the dark elements' steadiness; if Water or Darkness is missing, gravity comes from the one there is (both
  missing: Earth and Nature); if Earth or Nature is missing, steadiness comes from the one there is (both
  missing: Water and Darkness); friction (no rule yet) is the dark elements' average.

## The meadow world

`Magical Locomotion > Add Meadow To Open Scene` (`MeadowBuilder`) builds a 360 m world (3 × 3 tiles, walking off
an edge brings you in on the other side) on a real Unity Terrain:

- **A mountain** to the north-east (ahead and to the right from the spawn point): a 70 m main peak and a lower
  shoulder, with grey rock on its steep slopes, snow above about 56 m, and pines and boulders on its lower slopes.
- **A big river**, 9 m wide, that springs from the mountain's flank, runs past the meadow about 40 m ahead of the
  spawn point and winds south-west into a **lake**. The water flows (`WaterFlow`), always runs downhill (it cuts
  a little gorge where it crosses a hill) and is shallow enough to wade. **With Water selected, step into it and
  you ride it** like one of your own rivers (Up/U faster, Down/D slower, Shift / B off) (`MeadowRiver`).
- **A cottage flower garden** right in front of the spawn point: sunflowers and pink cosmos at the back, red and
  orange zinnias, marigolds and purple salvia in the middle, blue ageratum, white chamomile and daisies at the
  front, ornamental grass between them. **Drifts of wildflowers** all over the meadow (one kind per drift: also
  daisies, tulips and lupins) and grasses and flowers along the river banks (`PlantKit`).
- Trees, bushes, rocks, glowing mushrooms, butterflies and fireflies.

Plants are low-poly and shared between plants of the same kind, and each clump is hidden once it is tiny on screen,
to stay light on the Quest. Running the menu again rebuilds everything (the river course, mountain and lake are
constants at the top of `MeadowBuilder`).

## The sun (day and night)

Every world has a moving sun (`SunCycle`, switch it off with **Sun Cycle** on `MagicDemoBootstrap`). The game starts
at **sunrise**: the sun comes up in the east, low and orange, and the meadow starts with long shadows. It climbs
over the southern sky to midday (white light, short shadows) and sets in the west: **5 minutes of day**. Then the
**moon** rises in the east (a pale full moon with a halo), crosses the sky in pale blue light, casting moon shadows,
and sets: **5 minutes of night**. A whole day is 10 minutes. While the moon is up, Darkness is 10× stronger (see
the elements table). The sun's light casts soft shadows from trees, rocks and bushes; the
ambient light, fog and sky tint follow the time of day, and a glowing sun disc in the sky hides behind hills and
trees. On the `Sun Cycle` object (created when you press Play) you can set the day length (5 min), night
length (5 min), where the day starts, the midday height, the moon's height, the sunrise direction, a time speed-up and the shadow
darkness. Shadows reach 50 m from the camera (Shadow Distance in the URP assets).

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
- **Picture**: bloom only on real highlights (threshold 1.15, intensity 0.45) with a little extra contrast and saturation (`MagicDemoBootstrap.BuildVolume`), so the pastels don't wash out white. Nights are lit enough to see (moonlight 0.65, ambient 0.52 in `SunCycle`).
- **Element label** (`ElementHud`): on a light plate, wrapped to short lines, flat to the screen on desktop; a spell shows just its name, shape ride and first three buttons (the full how-to is on the Spell Creator card), so it reads on snow, at night and in a recording.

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
  Locomotion/Modes/TidalGlide.River.cs  Water's river form and riding rivers
  FX/MagicStaff.cs, FX/MagicFX.cs
  FX/WaterRiver.cs             the lasting rivers: ribbon mesh, painted water, current lookups
  Locomotion/Modes/TidalGlide.Lake.cs  Water's wave + river combo and crossing lakes
  FX/WaterLake.cs              the lasting lakes: swirling pool, opposite-shore teleport point
  World/SkyAndLight.cs         pastel sky, light, fog
  World/SunCycle.cs            the moving sun: sunrise to sunset, night, shadows, sun disc
  World/ShadowCasters.cs       objects that cast shadows and where their shadows lie (Darkness paths)
  World/MeadowBuilder.cs       the meadow: terrain, mountain, river and lake, garden, trees
  World/PlantKit.cs            low-poly flowers: sunflower, zinnia, ageratum, chamomile, cosmos ...
  World/MeadowRiver.cs, World/WaterFlow.cs  the big river: rideable with Water, flowing water
  World/MeteorCrater.cs        Earth's meteor dive: craters in the terrain, plants and trees torn apart
  World/CraterHealer.cs        the land repairs itself: craters fill in, plants grow back (3 min)
  World/ChromeGarden.cs        Light's chrome plants and the mirror bounces for the prism dash
  Locomotion/Modes/RadiantBeam.Prism.cs  Light's prism dash: beam from the head, bounces, 200 km/h travel
  Locomotion/Modes/RadiantBeam.Nuclear.cs, World/NuclearZone.cs  Light's nuclear light: chrome circles, teleport to the edge
  Locomotion/Modes/LightningBlink.Cloud.cs, World/Storm.cs  Electricity's thunderstorm, cloud travel, strike down into the nearest tree or water
  Locomotion/Modes/VerdantVine.Growth.cs, World/GrownPlants.cs  Nature's plant growing and plant power (density)
  FX/ShadowPathView.cs         your shadow, the shadow paths and pools drawn on the ground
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
