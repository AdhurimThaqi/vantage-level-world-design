# VANTAGE

A third-person shooter level: get into a locked-down military tower, fight up through its three floors, and get out by helicopter from the helipad.

HSLU module I.BA_LWD (Level & World Design), HS26. Solo project by Adhurim Thaqi. Unity 6 (6000.0.58f2), URP.

## The idea

A military command tower stands in a training base in a forested valley. The base was overrun, the tower's top floor is half destroyed, and soldiers, drones, turrets and a heavy combat robot hold it.

You arrive in front of the main entrance with nothing. A pistol lies by the doors. The moment you step inside, **the alarm goes off**: the shutter in front of you slams down, the siren wails, red lights flash and the whole floor comes for you. From there you fight up through **three levels and a finale on the helipad**, each harder than the last. Every level asks something new: survive the lockdown, find the key, find a gun that can hurt the robot. At the top a final machine waits on the helipad, and when it falls the extraction helicopter comes in.

The full design rationale is in [`VANTAGE — Level & World Design Concept.md`](VANTAGE%20—%20Level%20&%20World%20Design%20Concept.md).

## How to play

Open `Vantage_First-Person` in Unity **6000.0.58f2**, open `Assets/Scenes/SampleScene` and press Play.

| Action | Key |
|---|---|
| Move / look | WASD / mouse |
| Run | Left Shift |
| Crouch | Left Ctrl (hold) |
| Use (the level 2 key slot) | E (the HUD shows "[E] …" when you can) |
| Take cover at a wall or object | Space (near it) |
| Climb / vault low obstacles | Space (facing it) |
| Roll | Double-tap a direction key |
| Aim | Right mouse (hold) |
| Shoot | Left mouse |
| Reload | R |
| Holster / pistol / rifle | 1 / 2 / 3 (once found) |
| Grenade | G takes one out, left mouse throws, right mouse puts it away (once you have grenades: a bucket of 6 waits in the level 3 robot room, and you can go back for more) |
| Melee | F |
| Pause menu (resume, restart from checkpoint, settings, controls, main menu, quit) | Esc or P |
| All controls in play | Hold H |
| Play again / back to the title (end credits) | Enter / Esc (hold Space: faster credits) |
| Skip the intro | Any key or mouse button |
| Title screen | Mouse, or W/S to choose, A/D to change a setting, Enter, Esc to go back |

Playtest hotkeys:
- **F1** shows the playtest overlay (seed, current space, hotkeys).
- **F8** marks a moment in the playtest log.
- **F9** records a 10-second performance capture.
- **F10** toggles occlusion culling, to compare captures with it on and off.

## The climb

The tower is my own Blender model (`Assets/VANTAGE_Tower`). Its rooms, doors, triggers, consoles and enemy markers all come from the Blender file, with their rules written as custom properties on the objects (which door a console unlocks, which enemies must die to open a door).

| Level | Spaces | Enemies | What it asks of you | How it opens |
|---|---|---|---|---|
| **1 · Ground floor** | entrance, checkpoint, rooms A–C, guard hall, turret hallway, security office, West Wing | 6 soldiers (pistols; two push, four hold their rooms), a sentry turret | Survive the **lockdown**: the alarm trigger just inside the doors (or the security camera in Room A, if it sees you) drops the maintenance shutter and sends the floor after you. The door on the left of the corridor stays locked during the lockdown, so the only way on is the door to Room A on the right: rooms A → B → C, through the West Wing, on into the turret hallway. | All of them dead: the shutter rolls up, the alarm stops, the red stair shutter opens |
| **2 · Armory** | hall with barricades, Armory, Office, stairwell | two waves: 3 soldiers (Armory, west hall), then 3 soldiers, a turret and a drone (Office, east hall) | First the Armory: take the **rifle** and clear the first wave; the **Office** door stays shut until then. It opens on the second wave and the **key** on the office desk (it floats and glows; it flies into your hands when you take it). Insert it in the slot by the stairwell gate with **E**: the key turns and the lamp goes green. | Key in **and** everyone dead: the stairwell gate rolls up |
| **3 · Destroyed floor** | barracks, comms room, hall, the blown-out open area and broken slab outside, SE room, robot room | 5 soldiers, 2 outside patrols, the **heavy robot** | Clearing the barracks, comms and hall opens the robot room, the way through to the destroyed area (a breach in its wall). Entering the destroyed area alerts the two patrols on the broken slab; killing both opens the SE room. The **heavy robot** waits in the destroyed area with them. **Only the rifle hurts the robot** ("You need a better gun"). | Everyone dead: the exit to the outside stairs unlocks |
| **Finale · Helipad** | outside stairs, platform, helipad | 2 soldiers, then the **boss** | Clear the platform, step onto the pad: the boss appears, a bigger red-eyed robot that also **charges** after a visible wind-up. | The boss dies: the helicopter lands, *THE TOWER IS SILENT* |

- **Title screen at dusk.** The game opens on its own title screen inside the level: the camera drifts in front of the tower at dusk, the extraction helicopter circling the base with a searchlight. Play game flies straight into the intro; Settings has master, music and effects volume, mouse sensitivity, graphics quality and fullscreen (kept between sessions); Controls lists every key; Credits lists who and what made the game. In play, **Esc pauses**: time and sound stop and the same settings and controls are there, plus Restart from checkpoint and Main menu. The whole level plays at dusk: a low warm sun, long shadows, the base's lamps and floodlights on.
- **Intro and briefing.** A new run opens with a flyover of about 40 seconds that is also the mission briefing: in over the base onto the tower; a soldier walks away from the tower, the sentry on the broken slab fires a warning shot in front of him and he runs; the camera cuts to over the sentry's shoulder and zooms in as it shoots him (*ANYONE WHO LEAVES THE TOWER GETS SHOT*), then holds on his body (*RULE: STAY CLOSE TO THE TOWER*); then the camera climbs around the outside of the tower and stops at each level with its task (*AN ALARM LOCKS YOU IN. KILL EVERY SOLDIER TO OPEN THE STAIRS*, *TAKE THE RIFLE AND THE KEY, THEN USE THE KEY SLOT (E)*, *THE ROBOT IS ARMOURED: ONLY THE RIFLE HURTS IT*, and over the helipad *KILL THE BOSS. THE HELICOPTER IS YOUR WAY OUT*); it ends on the pistol on the ground (*PICK UP THE PISTOL IN FRONT OF THE ENTRANCE*, repeated as a banner when you take over). Any key skips it; it doesn't play again after a death.
- **A quiet approach.** The tower is silent until you go in: soldiers that haven't fought yet don't notice you outside or during a cutscene. Entering the tower, the alarm, or shooting one of them wakes them.
- **Sentries and the warning ring.** Two sentries patrol the outside of the top: the rim of the broken slab and the rim of the helipad platform, stopping at each end to scan the ground. Near the tower you are free. Walk more than 15 m past the tower's plot and the HUD warns *SENTRIES ABOVE: GET BACK TO THE TOWER* while they fire warning shots into the dirt at your feet (a red glint gives each one away first); go past 35 m, or stay in the warning band for 5 s, and they shoot to hit until you are back. Up on their level they fight like any soldier. They hold no door shut, and a sentry you kill stays dead for the run. The minimap shows the ring.
- **Coins.** Ten gold coins lie off the main route. All are inside the tower or on it. Five reward quiet spaces (the stair and maintenance rooms, behind the stairs on level 2, the barracks and the south-east room on level 3); the others are hidden, one or two per level: a dead end on the ground floor, the far end of the office and a corner of the hall on level 2, the broken slab outside on level 3 (patrol ground), the far edge of the helipad. They are counted on the HUD and the end screen.
- **End credits.** After the boss the helicopter lands and everything but the end music fades. *THE TOWER IS SILENT*, the run counts up (time, deaths, coins), five achievements pop in (*Tower taken*, *Treasure hunter*: every coin, *Untouchable*: no deaths, *Lightning*: under 15 minutes, *Sentry hunter*: both sentries) with a rank from Recruit to Legend, then the credits roll. Hold Space to roll faster.
- **Dying** restarts the level you were on after three seconds (a checkpoint per level), a little way down the stairs below that level (the helipad's restart is outside the exit), with your best gun already drawn and 3 seconds of protection: the floor above hides you, and you step up into the room when you are ready. Soldiers are also never placed within 14 m of a restart point with a view of it, unless the level has no other spawn points left. Weapons and coins you found stay found; the level's enemies, doors and key are back where they started.
- **Enemy fire.** Soldiers fire in bursts with a pause between them and some aim error, so a soldier in the open takes a few seconds to bring you down, not one; damage rises from level 1 (6 per hit) to level 3 and the finale (8). **Only two soldiers shoot at you at once**: the others keep their guns on you and reload, waiting for their turn.
- **Marks in the floor.** Scratches with arrowheads, as if something heavy had been dragged, lead along the way on level 2: from cover to cover on the left to the rifle, then to the Office (`VantageFloorGuide`).
- **Goal arrow.** An arrow on the HUD shows where to go next, with the distance: the pistol, then the tower entrance, then the next goal on each floor (the stairs up, the rifle, the key, the key slot, the breach, the helipad). When the goal is behind you it waits at the edge of the screen, pointing the way. During the lockdown there is none: the soldiers are the goal.
- **The helicopter fights with you.** When the boss appears, the extraction helicopter comes in over the valley. Every few seconds it fires its cannon at the boss and draws its fire: that is your moment to move. It can wear the boss down, but the last hits are yours.
- **HUD.** Kept to what you act on:
  - Top centre: the level, its name, one marker per enemy (it dims when that enemy dies), the goal of the moment (*FIND A WEAPON*, *LOCKDOWN · CLEAR THE FLOOR*, *REACH THE HELIPAD*, *DESTROY THE MACHINE*) and the coins found.
  - Bottom left: health, with a tick where regeneration stops. Bottom right: weapon and ammo.
  - Bottom centre, in the two armoured fights: the heavy robot's or the boss's health, with "rifle only" and, on the boss, a tick at 30 % (the helicopter can't take it lower: the rest is yours).
  - Centre: the enemy you aim at, short messages, and "[E] …" when you stand at the key slot.
  - Top left: the minimap, with nearby enemies, the distance to the tower, the level you are on and the warning ring (its inner edge as a line, the warning band tinted red).

### Mood

The whole level plays at dusk: a low warm sun over the treeline, long shadows, the base's lamps and floodlights on. Inside, the alarm turns the ground floor red: flashing beacons, red lights and a siren until the floor is clear.

### Sound

The sound is my SOUNDCREA project, produced in REAPER (the guide is `Audio_Production/README.md`). Every space has its own ambience and reverb: the dusk exterior, the ground floor's ventilation, the Armory's big hall, the wind through the destroyed floor and the open helipad. Moving between them crossfades the ambience. Footsteps change with the surface (dirt, concrete, metal). The level's moments have their own sounds: the trap's shutter slam and siren, the key and its slot, the sentries' warning tick and distant crack, a soldier's "Contact!" when it spots you (one at a time), the robot's servos and the pistol rounds bouncing off it, the helicopter's rotor. The music is a low drone with a percussion layer that comes in while you fight and leaves a few seconds after, plus stingers for the lockdown, a cleared level and the extraction; after the boss the tower goes silent. The title screen has its own theme, which fades out when you press Play.

**Sound as wayfinding.** After my lecturer's feedback that each floor should *sound* like where you need to go, one sound in the world always plays from your next goal: during the lockdown a PA speaker crackles at the end of the route; on level 2 a field radio murmurs by the rifle, then the phone on the office desk rings where the key lies, then the key slot beeps by the stairwell gate; on level 3 the wind howls through the breach in the robot room; on the helipad the helicopter's radio calls from the pad; and whenever a floor is cleared, the stairwell up hums and draws you to it. Only one plays at a time and only on its own floor; in a fight there is none, the enemies lead you.  The HUD arrow points to the same goal.

**Voice.** The character comments on what he sees (nine recordings made with ElevenLabs, with subtitles): the start, each cleared floor, the rifle, the key, a coin, the grenades, the robot, the boss, the end. While he speaks, music and effects step back.

**Levels.** All 68 sound events have files, and each is set to a loudness target (`Audio_Production/Loudness_Targets.md`). Eleven ambience and guide sounds were generated with Claude, several sounds were cut and levelled with it, and some source sounds come from AI tools; all of this is declared in the sound documentation. Hits and reloads are the template's.

**Listen to it:** `PaperDocumentation-/Sound-design-desc/VANTAGE_Sound_Walk.html` is a page with the game's real sounds: every space with its room, the music layers, the guide sounds, the voice and the levels. The written part is `VANTAGE_Audio_Document.pdf` in the same folder.

### The world: the military base

The level is set in a 1 km valley I built in Blender: forested hills and a fenced military training base with headquarters, barracks, garages, vehicle pads, guard towers, roads and a shooting range further out. The valley is the backdrop: the sentries' warning ring keeps you near the tower, and from the helipad the base and the forest open up around you.

A **minimap** in the top-left corner shows where you are (north up, the arrow turns with you), the tower (pinned to the edge when it is out of view, so the goal is always on screen), nearby enemies as red dots, the distance to the tower and the space you're in.

It is built by **Vantage → World → Build Military World** (`VantageMilitaryBase`), not by hand:
- **The world.** The Blender export (`Assets/Blender_Asset/MilitaryEnvUnity`) is placed at its Blender coordinates, so anything modelled in place in Blender lines up in Unity.
- **The tower plot.** The plot is fitted to the tower wherever it stands: its footprint (helipad included) plus 8 m is levelled at the tower's ground floor, so the entrance is flush with the ground, and the base props inside it are cleared.
- **Walkable ground.** The template character cannot step up ledges, so around the plot the terrain is relaxed into smooth slopes (a Laplace membrane) out to the hills. Roads and pads are bent to follow it, and those lying flush on the terrain lose their collider, so kerbs can't block you.
- **Collision and limits.** Trees and rocks have colliders, and invisible walls stop you 25 m before the edge of the world.
- **Cover and AI.** The base's cover props get Cover Shooter covers turned with each prop, and the whole valley is in the enemies' NavMesh.
- **The way out.** The tool checks that paths lead from the player start into the base and the forest. If a fence piece blocks one, it is switched off as a breach.
- **The minimap image** is baked top-down by the tool (**Vantage → World → Rebake Minimap** after changing the layout).
- `VantageMilitaryBase.LedgeReportBatch` draws a ledge/slope map and a NavMesh connectivity map around the tower, as playtest evidence.

## How it works

### Enemies

- **Soldiers** use the template's cover-shooter AI, tuned to **stand and fight** (`VantageEnemyAggression`): they start on guard, use no cover, never retreat, and lock on and fire whenever they see you on their floor. The alarm, an alert trigger, a quiet spell, or losing sight of you for two seconds after a fight sends them after you; they never search covers and throw no grenades; some hold their place and wait for you to push (four of six on level 1, one in each later wave); the L3 outside patrols walk their Blender routes until then.
- **Drones and turrets** (`VantageDrone`) telegraph each shot: their eye **glows brighter just before they fire**. Accuracy drops with distance.
- **The heavy robot and the boss** (`VantageHeavyRobot`) are slow and armoured: pistol rounds bounce off, rifle rounds and grenades get through. They fire telegraphed three-shot bursts; the boss also charges after a one-second wind-up. The boss is the *ISO Mech* from the Asset Store, with its own idle, walk and death animations; the heavy robot on level 3 is the *Sci-Fi Warrior* from the Asset Store, 2.4 m tall, aiming its rifle as it walks, with its own death animation (Setup puts it in; its muzzle sits on the rifle's barrel).
- **Machine looks:** the turrets are the *Sci-fi turrets* twin cannon (its barrels kick back on every shot), the drones the *Sci-fi Drone* (its glowing panels are the eye that flares before a shot), the extraction helicopter the *MSH N2* in woodland camo. Setup puts them into our prefabs and keeps all their gameplay values.
- **Soldier look:** the soldiers wear the *Low Poly Soldiers* body from the Asset Store. Setup swaps it onto the template soldier the same way as the player's avatar, so they keep the template's animations, guns and hit boxes.
- **Doorways on the way are free** (no leaf); only doors that have to be shut are there, and they swing open with a sound when their condition is met, so a closed door means something. Locked doors stay shut until their console, terminal or kill condition opens them. The shutter and the stairwell gate roll up.

### Weapons and cover

You start with nothing (`VantageArsenal`). The **pistol** lies just outside the main entrance (so you are armed before the trap springs), the **rifle** is in the level 2 Armory. Walking into one equips it. About 80 props of the tower (crates, sandbags, barriers, desks, rubble) and the base's cover props have cover markers, so you can take cover at them (only where there is room in front). Soldiers don't use cover; they fight in the open and come for you. The camera pulls in front of anything solid, so it never looks through a wall (`VantageCameraFader`). The rifle holds 35 rounds. A **health kit** waits at the end of each level and a few are hidden off the way, and a bucket of **grenades** that never runs out waits on level 3; the HUD marks both when you need them (not the hidden kits).

### Procedural enemy placement

`VantageTowerLevels` places each level's soldiers from a **seed** every time you press Play. Each level has more authored spawn markers than soldiers (13 on the ground floor alone); the level draws its soldiers from them **spread over different rooms first**, so the fights are different every play while the counts, difficulty and pacing stay the same. Markers a door depends on (the L3 patrols) are always used, and markers that can only be reached through the level's exit (the L2 stairwell, behind the gate that opens when the floor is clear) are never used. The seed is written to the playtest log; `-vantageSeed N` on the command line replays a layout.

### Testing

Until 16 November an automated playtest bot played the real level after every change (the intro, the trap, enemy fire, every gate, the key, the robot, every stair flight, the finale, checkpoints, the warning ring, the sentries, the menus and the audio; the last run passed all 74 checks). With the game feature-complete it was removed, and the final touches are tested by hand. It is in the git history.

### Playtest logging

Each play session can be read back from the report the game writes to `Vantage_First-Person/Playtests/` (seed, time and deaths per level, kills, back-tracking, a position trail). The folder is created on play and not part of the repository; the findings of every session are in the GDD (*User Testing*) and `WORKLOG.md`.

**Help for the player** (after a tester's feedback): the objective in words top right, a card that teaches one control at a time, markers for the medkit and the grenades, and **H** for all controls.

### Performance

- **Rendering:** the game renders with the PC settings at full resolution (Forward+, 2 shadow cascades, low soft shadows, SSAO at half resolution). The two lowest quality levels use a lighter mobile setup.
- **The world:** the player never leaves the tower's warning ring, so real trees, props and buildings stand only within 220 m of the tower. Further out, low-poly far conifers and a thinned horizon forest take their place (about 6k trees instead of 26k, and a quarter of the horizon trees).
- **The tower:** walls, slabs and stairs are occluder and batching static; glass, props and signs only occludee; doors, consoles and the alarm beacons dynamic. Occlusion culling is baked. Marker meshes are switched off once in the editor.
- **Logic:** only the current level's enemies exist; doors on levels far from the player sleep; doors sense who is near a few times a second; kill-locked doors react to kills instead of polling; the HUD builds its texts only when a value changes. No script looks objects up by name or tag every frame.
- **Lights:** none of the added lights casts shadows (alarm, key, coins, camera cone).
- F9 writes frame time (average, 99th percentile, worst), batches, set-pass calls and triangles, plus a screenshot, to `Playtests/Performance/`. Capture once with F10 on and once off to show the difference.

## Project layout

```
Level_World_Design_/
├─ VANTAGE — Level & World Design Concept.md   design document
├─ README.md                                   this file
├─ CLAUDE.md                                   technical guide for development and AI agents
├─ WORKLOG.md                                  every change request and what was done
├─ docs/superpowers/                           design specs and build plans (the 3-level tower, the sound system)
├─ PaperDocumentation-/                        GDD, presentation, weekly tasks, the sound documentation
├─ Audio_Production/                           sources, renders, loudness targets and the audio guide (README.md)
├─ .claude/agents/                             project agents (e.g. vantage-watchdog, a QA and level-design reviewer)
└─ Vantage_First-Person/                       Unity project
   ├─ Assets/
   │  ├─ Scenes/SampleScene.unity              the level
   │  ├─ Audio/                                my rendered sounds, the sound bank (and the mixer)
   │  ├─ VANTAGE_Tower/                        my Blender tower: level and gameplay models, textures, import scripts
   │  ├─ Vantage/                              all project-specific work
   │  │  ├─ Scripts/                           gameplay (levels, alarm, camera, key, robot, coins, extraction, HUD, …)
   │  │  ├─ Editor/                            Vantage menu: tower setup, world builder, placeholders, sound board
   │  │  ├─ Prefabs/                           Soldier (generated), Drone, Turret, HeavyRobot, Boss, Helicopter, Third Person Rig
   │  │  ├─ World/                             generated: terrain data, stair surfaces, sky, glow materials, minimap
   │  │  ├─ Materials/                         gate, alarm, camera and key slot materials
   │  ├─ PolyKebap/Stylized Coin Pack/         the coins
   │  ├─ ThirdPersonCoverShooter/              character, AI, weapons (course template)
   │  ├─ PistolAnimsetPro/                     character animations
   │  ├─ Blender_Asset/MilitaryEnvUnity/       my Blender world: terrain, forest, the military base, props and textures
   │  └─ Blender_Asset/AdhurimCharacter/       my player character (Avaturn avatar, exported from Blender)
   └─ Documentation/                           maps and screenshots
```

### Setting up the tower

The tower models stay as exported from Blender; their import script (`VANTAGE_Tower/Scripts/Editor/VantageTowerPostprocessor.cs`) turns the Blender custom properties into doors, triggers, consoles and pickups. **Vantage → Tower → Set Up Tower** (`VantageTower`) adds everything the game needs around it, under *VANTAGE Tower Setup*, and is safe to run again:
- places the tower (where the old tower stood, entrance flush with the ground) and hides the marker meshes
- static flags, doors out of the NavMesh (locked ones block it with obstacles), the level rules of the stairwell gate and the helipad exit
- **smooth stair surfaces** over every flight, found from the real steps, as wide as the flight and flush with the floor at its foot (about 31°; where a wall blocks the foot, a landing over the lowest steps with real side steps up to it), handrails along every open side where the model's rail stops (posts, top and mid rail, the model's own rail material), with NavMesh blockers so enemies stay on their floor, and the red shutter on the ground-floor stairs
- cover on the props, the pistol and the rifle, the key and key slot, the alarm (beacons, lights, siren), the security camera, the extraction
- **our soldier prefab** (with the Low Poly Soldiers body), the Sci-Fi Warrior on the level 3 robot, the ISO Mech on the boss, and the Asset Store models on the drones, turrets and helicopter
- the level manager with the four levels, their restart points and difficulty
- a NavMesh bake, then the five coins on walkable floor
- the guide sound's goal points (one per step, from the Blender names)

**Vantage → World → Build Military World** also runs it after fitting the world around the tower. (The tower package's own *VANTAGE ▸ Add Tower To Open Scene* is not needed here.)

## For developers

- **Work log:** [`WORKLOG.md`](WORKLOG.md) lists every change request and what was done, verified and left open, newest first.
- **Technical guide:** [`CLAUDE.md`](CLAUDE.md) explains how everything fits together: the code map, every menu tool and batch command, the change workflow, and the rules that break silently. Read it before changing anything; AI agents in `.claude/agents/` read it first too.
- **Everything generated comes from tools, not hand edits.** Change the tool code and re-run:
  - **Vantage → Tower → Set Up Tower**: stairs, gates, doors, soldiers, levels, pickups, coins, NavMesh.
  - **Vantage → World → Build Military World**: the world, then the tower setup.
  - **Vantage → Enemies → Use Asset Store Model(s)**: the robot, boss, drone, turret and helicopter looks (Setup runs them too).
- **After every gameplay change**, play it: the automated playtest bot was retired on 16 November once the game was feature-complete (it is in the git history; its last run passed all 74 checks).
- **Package edits:** the template edits listed in `CLAUDE.md`, and the runtime scripts of `Assets/VANTAGE_Tower` (doors, triggers, consoles, pickups, level-manager bridge), are marked "VANTAGE change". Re-apply them if either package is ever re-imported.

## Assets used

Bought-in and provided assets build the bricks. The level layout, floor plans, encounter placement, gating, lighting design, gameplay scripts and the procedural enemy placement are my own work.

| Asset | Publisher | Used for |
|---|---|---|
| *Third Person Cover Shooter* 1.6 (course template, provided by the lecturer) | Eduardas Funka (Unity Asset Store) | Player character, enemy soldier AI, cover system, weapons, hit effects |
| *Pistol Animset Pro* | Kubold ([kubold.com](https://www.kubold.com)) | Character animations (required by the template) |
| *VANTAGE Tower* (`Assets/VANTAGE_Tower`) | My own work, built in Blender | The main building: three floors and the helipad, doors, signs, gameplay markers and rules |
| Tower textures (in `VANTAGE_Tower/Models/*.fbm`) | [Poly Haven](https://polyhaven.com), CC0 | Concrete, metal and asphalt surfaces of the tower |
| *Stylized Coin Pack* (`Assets/PolyKebap`) | PolyKebap | The collectible coins (check the pack's licence before a commercial release) |
| *Military Training Environment* (`Assets/Blender_Asset/MilitaryEnvUnity`) | My own work, built in Blender | The whole world: terrain, forest, the military base, props |
| *Player character* (`Assets/Blender_Asset/AdhurimCharacter`) | My own avatar, made with Avaturn and exported from Blender | The player's body, animated by the template through Unity's humanoid retargeting (Vantage → Player → Use Character Model). Check Avaturn's terms before a commercial release. |
| *Low Poly Soldiers* (demo) (`Assets/LowPolySoldiers_demo`) | Unity Asset Store | The enemy soldiers' body (check the licence before a commercial release) |
| *ISO Mech* (`Assets/RSG_UnderWater_Pack`) | Unity Asset Store | The final boss, with its animations (check the licence before a commercial release) |
| *Sci-fi turrets* (`Assets/Sci-fi turrets`) | Unity Asset Store | The turrets (check the licence before a commercial release) |
| *Sci-fi Drone* by VoodooPlay (`Assets/VoodooPlay`) | Unity Asset Store (free) | The drones (check the licence before a commercial release) |
| *RTS: Helicopter Low Poly* (MSH N2) by Raptor3D (`Assets/Raptor3D`) | Unity Asset Store | The extraction and title-screen helicopter (check the licence before a commercial release) |
| *Robot Hero: PBR HP Polyart* (Sci-Fi Warrior, `Assets/SciFiWarriorPBRHPPolyart`) | Unity Asset Store | The level 3 heavy robot, with its animations (check the licence before a commercial release) |
| *TextMesh Pro* (Unity, Essential Resources) | Unity Technologies | Text rendering for the HUD and minimap |

<!-- TODO before hand-in: check the publisher names against the Asset Store pages and add the store links. -->

Unused files (including the earlier six-storey command tower and the never-used helicopter flight controller) were removed from the project before hand-in; they are in the git history.

## Requirements and notes

- **Unity 6000.0.58f2** with URP. Active input handling is set to *Both*, because the template uses the old Input Manager.
- **Git LFS** is required: run `git lfs install` before cloning. Textures, models, audio and terrain data are stored in LFS.
- If the game might be sold later: check that the licences of the course template (*Third Person Cover Shooter*), *Pistol Animset Pro*, the *Stylized Coin Pack* and Avaturn cover commercial use.
- The new tower has not had a peer-playtest round yet. Enemy counts and damage per level are the first things to tune (Inspector: *VANTAGE Tower Setup → Tower Levels*: per level *Soldier Damage*; for all soldiers *Soldier Burst Wait*, *Soldier Aim Error*, *Safe Arrival Radius*, *Respawn Protection*).
