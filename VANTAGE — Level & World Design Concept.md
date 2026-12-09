# VANTAGE — Level & World Design Concept

Oct 4, 2026 · @Adhurim Thaqi

Module I.BA\_LWD · HS26 · solo project · Unity 6 (URP), third person · revised Oct 14, 2026 (current level: see *The current level*)

## Premise

VANTAGE is a single third-person level in which the player climbs an abandoned military watchtower from the ground floor to the roof.

The setting is the watchtower in the middle of a military training base in a forested valley, abandoned after the base was overrun. Its automated defence system is still running and treats anyone inside as a target. The story exists to justify the space and is told entirely through the environment — no cutscenes, no text logs, no dialogue.

The climb is the structure. The radio mast on the roof is visible from outside before the player enters, so the level needs no objective marker: wayfinding is solved by architecture.

Target play time is 10 to 15 minutes.

## Player and mechanics scope

Mechanics are deliberately minimal so that effort goes into spatial design rather than systems the module does not assess.

| System | Scope |
| --- | --- |
| Perspective | Third person, over the shoulder |
| Movement | The course template's cover-shooter character: run, crouch, take cover, vault, roll |
| Weapons | Two: a weak pistol, then a rifle found on level 3 (the player starts unarmed) |
| Enemies | One drone prefab with two behaviours (mobile drone, fixed turret), plus the template's soldiers |
| Health | The template's health and hit system, shared by player and enemies |
| Feedback | Muzzle flash, hit particle, ammo and health readout, a drone eye that glows before it fires |

The level was first built in first person, as planned. It is now third person only, using the character from the course's *Third Person Cover Shooter* template. The cover system is the reason: every space below the roof is designed around cover, and the template's character can actually use it (take cover, peek, vault), so the roof taking cover away is felt much more strongly. The template also comes with animations, so the animation cost that first person was meant to avoid no longer exists. The two problems third person brings are handled in the level: walls between the camera and the character fade out in tight interiors, and the corridor rooms are sized so the camera fits.

The two weapons are a pacing tool rather than a feature. The pistol is deliberately weak, so the corridor level is tense. Finding the rifle on level 3 is a power spike placed immediately before the hardest space — relief and then a test, back to back.

## Level structure

The tower is four levels climbed in one direction, and each differs in volume and engagement distance. That rule is what keeps a stacked tower from feeling like one room repeated.

| Level | Space | Engagement distance | Way up |
| --- | --- | --- | --- |
| 1 | Lobby — wide, double height | Long, open sightlines with cover | Open stairwell, visible from the door |
| 2 | Corridors — tight offices and hallways | Close, two to five metres | Exterior fire escape |
| 3 | Collapsed level — holes in floor and ceiling | Mixed, enemies above and below | Collapsed slab forming a ramp |
| Roof | Open deck, radio mast, parapet | Open, all directions | — |

Read down the engagement column: long, close, mixed, open. No two levels play the same way, and the rhythm follows from the structure rather than being added to it.

**The approach** starts the player unarmed in the overrun yard in front of the tower. A lit guard hut is the brightest thing in view, and the pistol lies on its desk. Two drones guard the tower door and only react when the player comes close: a short tutorial fight before the tower itself.

**Level 1** follows with one slow drone in a wide lobby — enough to teach what the enemy is and what cover does.

**Level 2** is where the weak pistol is felt. Three drones wait in the rooms furthest from the stairs, so the fights are close ambushes with nowhere to fall back to.

**Level 3** is the level that carries the design. It is the only space where the fight is genuinely volumetric, and it is where the player can look down through a hole and see the lobby they started in. The rifle sits in a lit alcove slightly off the critical path. Two soldiers and two drones hold the floor, one drone rising from the collapse shaft below.

**The roof** reverses what the level has taught. Every space below offered something to hide behind; the roof takes it away. A turret on the mast denies the centre while three waves of drones (two, three, then four) arrive over different edges, so the player must keep moving while staying out of its line. When it ends, they stand at the parapet and look straight down at where they began.

One exterior stretch is deliberate. Stepping out of a dark corridor onto an open fire escape, exposed, with the yard below, is a pacing beat between two interior spaces — and the only point in the climb where the player is outside.

## Spaces, events, emotions

This is the course's own three-layer framework, and the level is designed from it rather than annotated with it afterwards.

| Space | Event | Emotion |
| --- | --- | --- |
| Approach | Arrive unarmed, find the pistol in the guard hut, first kill | Curiosity, then competence |
| Lobby | One slow drone, learn what cover does | Confidence |
| Stairwell | Transition, first glimpse of the mast above | Anticipation |
| Corridors | Three close ambushes with a weak weapon | Tension |
| Fire escape | Exposed exterior climb, no cover, yard below | Vulnerability |
| Collapsed level | Rifle pickup, then a firefight in three dimensions | Relief, then pressure |
| Slab ramp | Final climb, light increasing | Anticipation |
| Roof | Turret denies the centre, three waves of drones | Exposure, then release |

The pacing curve that follows from this is calm, tense, hardest, release.

## Environmental storytelling

Five props carry the whole story, with no text anywhere in the level.

1. A sandbag position in the lobby facing inward — they were defending against something already inside.
2. A door on level 2 barricaded from the player's side — they were retreating upward too.
3. Bunks on level 2 with fewer beds than the gear present — more people than the place was built for.
4. A body on level 3, with the rifle beside it — someone got this far and no further, so the reward carries a cost.
5. A radio on the roof, still powered, transmitting to nobody.

The test is that a player should be able to reconstruct *they retreated upward, they did not make it, nobody answered* without reading a word.

## Procedural generation

Level 2's interior partition layout is generated from a seed between hand-placed entry and exit anchors.

A room-and-corridor algorithm subdivides a fixed footprint; walls, doorways and prop placement vary per seed. The entry point, the exit point and the enemy count stay authored.

The constraint is the point rather than the algorithm: the layout varies, the pacing does not. Treating generation as a design tool with authored boundaries is what makes it useful here rather than a novelty. The seed is logged with every playtest so results stay reproducible.

If time runs short this degrades to seeded cover and prop placement in the lobby, which still demonstrates the method.

## Guidance and wayfinding

The radio mast is the level's sight, seen four times across the climb: from outside on approach, through a corridor window on level 2, through a ceiling hole on level 3, and standing beside the player on the roof.

Three supporting cues:

- Every vertical connection is the brightest thing in its room, so light marks the way up.
- Drone hum and wind grow louder toward the next level, so sound pulls the player forward.
- Nothing is sealed behind the player. Going back is always possible; going up is simply more interesting.

That last point is a testable claim rather than an assumption. If playtests show nobody walks backwards, the guidance works, and that becomes a documented finding.

## Lighting and atmosphere

Brightness rises with height, so the lighting curve and the emotional curve move together.

| Space | Lighting | Intent |
| --- | --- | --- |
| Lobby | Warm low sun through broken glass, long shadows | Inviting, readable |
| Corridors | Emergency lighting only, hard shadows | Threat, disorientation |
| Fire escape | Open sky, full exposure | Vulnerability, and the first real view |
| Collapsed level | Shafts of daylight through holes in the structure | Dramatic, reveals the verticality |
| Roof | Full golden hour, wide sky | Release |

**Current (Nov 2): dusk.** The whole level now plays at dusk instead of golden hour: the sun sits just above the treeline, so it rakes the tower's sunlit side orange and throws long shadows, the shaded sides stay cool and readable, and the base's own lights come on: sodium lamps and floodlights near the tower, and (until Nov 9) red aircraft-warning lights blinking on the tower and the helipad; they were removed because they floated above the tower's top. The interiors keep their ceiling lights, so the inside of the tower now looks lit against the evening outside. The title screen is set in the same light, in front of the tower.

One Volume profile per space. Baked GI using Adaptive Probe Volumes. The roof is the vertical slice — the one space taken to full art and lighting quality, chosen because it has the best light and is the last thing seen in any demonstration.

## Performance optimization

A tower of separated levels is a natural case for occlusion culling, since only one level is ever visible from inside.

- Occlusion culling baked with each level as its own occlusion area
- LOD groups on the heaviest props
- Baked lighting plus light probes for dynamic objects
- Profiler capture before and after, with frame times compared and screenshots kept for the documentation

This is roughly half a day of work against a skill the module lists explicitly.

## Production scope and asset use

The project is solo, which the assessment criteria allow, and scoped so that a bad week costs polish rather than content.

|  | Scope |
| --- | --- |
| Length | 10 to 15 minutes |
| Spaces | 4 levels, 3 vertical connections |
| Enemies | 1 drone prefab with 2 behaviours, plus the template's soldiers |
| Weapons | 2 |
| Scripts | About 20 of my own (gameplay, generator, logging, editor tools that build the tower) |
| Blockout complete | Course week 5 |
| Full art and lighting pass | Roof only |

**What is bought in.** The character, the soldier AI, the cover system and the weapons come from the course template (*Third Person Cover Shooter*, with *Pistol Animset Pro* for animations). The world around the tower (the valley, forest, military base, props and the concrete textures) is my own Blender work, exported to Unity. The tower itself is not a kit: it is a ProBuilder blockout generated by my own editor tool, standing in for a final tower I am modelling in Blender. Every package used will be listed in the project documentation with publisher and purpose.

**What is my own work.** The level layout, the floor plan of every space, the vertical structure and its connections, encounter placement and spacing, the lighting design, the prop placement that carries the story, all gameplay scripts, and the procedural generator. The asset packs supply the bricks; the building is designed here.

**On the surrounding yard.** Only the approach in front of the tower is playable (the guard hut and the two door drones); the rest of the military compound around it is set dressing. The yard serves three purposes: it makes the tower read as the tall thing, it provides the view from the roof that pays off the climb, and it explains why a watchtower stands here.

## Module requirements coverage

| Requirement | How VANTAGE covers it |
| --- | --- |
| Prototyping, creating and testing levels | ProBuilder blockout, iterated across playtests |
| World design supporting gameplay | Each level teaches one spatial combat idea |
| World design supporting narrative | Five-prop environmental story, no text |
| Visual and structural influence | Lighting arc tied directly to the vertical structure |
| Concept and iterations | This document, plus documented revisions after playtests |
| Procedural methods | Seeded level 2 layout between authored anchors (current tower: seeded soldier placement from authored markers) |
| Performance optimization | Occlusion culling, LODs, profiler comparison |
| Layout (spatial) | Four levels, distinct volumes and engagement distances |
| Pacing (temporal) | Calm, tense, hardest, release (current tower: trap, regained control, pressure, set piece, boss, extraction; carried by the music layers and the mixer's explore / combat / cinematic states) |
| Guidance and spatial cues | Mast landmark, light, sound (current tower: the intro briefing, the HUD goal, the single [E] at the key slot, and one goal sound at a time on the player's floor) |
| Environmental storytelling | Five props, reconstructable without text |
| Testing and feedback loops | Peer playtests with logged findings and changes |
| Creating sights | The mast, and the view down from the roof |
| Critical path | Strictly upward, one direction, no branching |
| Vertical slice | Roof, full art and lighting pass |

One gap is worth naming. The module lists working together to create levels as a social skill, and this is a solo project. I intend to cover it by documenting peer playtesting properly — who tested, what they said, what changed as a result — which also serves the testing requirement.

## The current level: three floors and the helipad (from Oct 14, 2026)

The tower is now my second Blender tower (`Assets/VANTAGE_Tower`): three floors and a helipad on a broken balcony beside the top floor. Where the sections above describe earlier iterations (the watchtower climb, the six-storey command tower), this section is the current design.

| Level | Space | Engagement | What the level asks | Gate to the next |
| --- | --- | --- | --- | --- |
| 1 · Ground floor | Entrance, checkpoint, rooms A–C, guard hall, turret hallway, West Wing | Close and mid, around corners | Survive a lockdown: the alarm drops the shutter in front of the stairs and every enemy hunts you; the way round is A → B → C → West Wing → turret hallway | All enemies dead: shutter up, alarm off, stairs open |
| 2 · Armory | A long hall with barricades, the Armory, the Office | Mid range across the hall, a drone overhead in the second wave | Two waves: the Armory first (rifle), then the Office opens and its wave comes (key) | Key in the slot by the stairwell gate, and the floor clear |
| 3 · Destroyed floor | Barracks, comms, hall, a blown-out open area and a broken slab outside | Mixed: rooms, then exposed outside ground | Clear the rooms to open the robot room, go through it and the breach, break the patrol door (kill both outside patrols), destroy the heavy robot with the rifle (it fights in the open area, beside the patrols) | Everyone dead: exit to the outside stairs |
| Finale · Helipad | Outside stairs, platform, pad | Open, no walls | Clear the platform, then the boss | The boss dies: extraction |

**Space, event, emotion.**

| Space | Event | Emotion |
| --- | --- | --- |
| Approach | Pistol by the door, the tower quiet | Curiosity |
| Entrance | The shutter slams, siren, red light | Shock |
| Rooms A–C, hallway | Hunted round a loop, the left door locked, the hallway turret | Tension, then control |
| Hall (L2) | A fight across barricades, drones above | Pressure |
| Armory and Office | Rifle, key (it glows and floats on the desk) | Reward, purpose |
| Key slot | The key turns, the lamp goes green | Relief |
| Destroyed floor | Daylight through the breach, patrols outside, the robot behind a locked door | Awe, then dread |
| Helipad | Wind and open sky, the boss | Climax |
| Extraction | The helicopter comes in over the valley | Release |

**Pacing.** Trap (sudden high) → regained control → building pressure → a puzzle under fire → a set piece (the robot) → the climax (boss) → release (helicopter). The finale chose *boss, then helicopter* over the other two candidates: a floor that breaks away opens a new space with nothing after it, and a helicopter alone ends without a peak. The boss is the peak the curve has been building to; the helicopter is the release after it.

**Gating as level design.** Every gate is a different kind of lock, so every level teaches one new thing: a lockdown (kill everything), a key (find and bring), a cleared set of rooms that opens the robot room and a kill-door (two patrols outside), a weapon check (the robot ignores the pistol). The rules live in the Blender file as properties on the objects, so the layout and its rules are designed in one place.

**Optional paths.** Five coins sit off the critical path, one or two per level, each in a space the main route doesn't need: a dead end, the far end of an office, a corner of the hall, the patrolled broken slab, the far edge of the pad. They reward looking around, and the end credits count them with four other achievements (tower taken, no deaths, under 15 minutes, both sentries).

**Guidance.** A security camera sweeps Room A with a visible light cone: the player can shoot it before it sees them, a choice before the trap. The key glows; the key slot is the one place that shows "[E]", so the single interaction stands out; the HUD names the goal of the moment (find a weapon, clear the floor, reach the helipad, destroy the machine). Doors open for soldiers too, so enemies follow the player through the floor.

**A boundary with a reason.** The base around the tower is walkable, but the tower is the level. Instead of an invisible wall, two sentries patrol the outside of the top (the broken slab and the helipad platform) and watch the ground: near the tower the player is free, a warning band past 15 m brings a HUD warning and warning shots into the dirt, and past 35 m (or after 5 s in the band) they shoot to hit. Each shot is announced by a red glint, so the player can see where it comes from. The intro shows the rule in action before the player can test it (a deserter is warned, then shot), and the minimap draws the ring, so the rule is seen before it bites.

**The intro.** One flyover of about 40 seconds at the start of a run that doubles as the mission briefing: in over the base onto the tower ("VANTAGE"); a soldier walks away from the tower past the free zone ("A soldier tries to walk away"), the sentry on the slab fires a warning shot into the dirt in front of him and he runs; a cut over the sentry's shoulder, wide enough to show who is shooting, zooms in on him as the next shot kills him ("Anyone who leaves the tower gets shot"); a cut to his body with the tower behind it ("Rule: Stay close to the tower"); then the camera climbs around the outside of the tower and holds at each level with what the player has to do there ("An alarm locks you in. Kill every soldier to open the stairs", "Take the rifle and the key, then use the key slot (E)", "The robot is armoured: only the rifle hurts it" with the slab sentry in frame, and over the pad "Kill the boss. The helicopter is your way out"); it comes down to the pistol lying in front of the entrance ("Pick up the pistol in front of the entrance"), which the HUD repeats as a banner when control returns. The tower stays silent until the player goes in: soldiers who have not fought yet ignore a player outside, so the first shot of the game is the trap, not a surprise at the door. The rule is shown, not told, and every objective is named once before play. The deserter's body stays where it fell. Skippable; not repeated after a death.

**Sound.** Sound follows the same curve as the layout. Every space has its own ambience bed and reverb, and they crossfade as the player moves (outside at dusk, level 1, the Armory hall, the destroyed floor, the open helipad). The music is layered: a calm explore layer, a combat layer that fades in while anything is fighting the player, and stingers for the lockdown, a level clear and the extraction; the title screen, the intro, the boss fight and the ending have their own tracks. One diegetic goal sound at a time plays from the next goal on the player's floor (see the Nov 9 revision). A mixer groups everything into music, ambience, effects, voice and interface and switches between three states with the game: explore, combat (the ambience steps back) and cinematic (effects lower under the cutscenes). The sounds were picked, recorded or made as source takes (some with AI tools) and edited in REAPER for the SOUNDCREA module; eleven ambience and guide sounds were generated with Claude and the character's voice with ElevenLabs. All 67 events have files, each set to a loudness target.

**Procedural part.** Soldier positions are drawn per play from the level's authored markers with a seed, spread over rooms first; the counts, gates and pacing stay authored.

**Still to do in this tower.** Story props and per-space mood volumes, a final mix by ear, and a peer-playtest round. All sounds, models, menus and the ending are in.

## Revisions

| Date | Change | Why |
| --- | --- | --- |
| Oct 5, 2026 | First person → third person only. The first-person controller and the V key that switched views were removed. | The template's cover system is what makes the cover-based spaces and the cover-less roof work. |
| Oct 5, 2026 | The pistol moved from the lobby reception desk to a guard hut in the yard, with two drones at the tower door. | Gives a short outdoor tutorial fight before the tower and makes the first goal a light, not a marker. |
| Oct 5, 2026 | Soldiers from the template added on level 3 and the roof, next to the drones. | Soldiers take cover and flank, which drones cannot. Mixing them makes level 3 the hardest space as planned. |
| Oct 6, 2026 | Military compound (perimeter wall, checkpoint, tents, floodlights) built around the yard. | Explains why a watchtower stands here and gives the roof view something to look at. |
| Oct 6, 2026 | A 1 km landscape around the yard: forested hills and, to the north-west, the military training base the tower guarded. Placed by a tool that fits it around the yard and reshapes the terrain. | The yard used to end in empty sky. Now the roof looks out over the base, the landmark has a context, and the world reads as a real place. |
| Nov 30, 2026 | Tester feedback: the objective is always on screen in words, a how-to card teaches each control when it is needed (H shows all), markers lead to the medkit and the grenades, no arrow to the key while its door is locked; the character comments on what he sees (voice and subtitles). Rifle magazine 10 → 35. The gun answers every click (kept until it can fire) and works close to walls. | A tester did not know where the key and medkit were or how grenades work, and aimed shots sometimes did not fire. |
| Nov 30, 2026 | **Soldiers that fight, and the ending.** Soldiers start on guard and hold or hunt; they no longer search the covers or throw grenades. The boss is slightly stronger (1750 HP, 12 per hit, shorter pauses). The ending is film-style end credits over the landed helicopter: the run in numbers, five achievements with a rank, the credits; only the end music plays. | My own playtest: soldiers stood around or pointed at walls. Measured in an instrumented run: the template read its start state before the game set it, so every soldier began searching (62 % of the level 1 fight). The end screen was plain, the helicopter covered the music and the crosshair stayed on screen. |
| Nov 30, 2026 | No soldier starts in the maintenance room on level 1, and one caught by the shutter is put back on the floor. | My own playtest of the build: a soldier ran at me as the shutter closed and was shut in behind it; the shutter only opens once everyone is dead, so the level couldn't be finished. |
| Nov 30, 2026 | **Professor's playtest.** Level 2 laid out so the player secures the left side first, from crate to crate, then takes the rifle. Scratched marks in the floor lead along the way on every floor. One soldier per wave stays on guard and waits to be pushed (level 1 has a sixth). Doors are visible, swing open and are heard. Five more coins in quiet open spaces. The grenade bucket gives six and never runs out. | The professor tested the game: it works, with small changes: reward open spaces, guide in the world instead of on the HUD, not every enemy should push the player, doors were missing in play, going back for grenades. |
| Dec 9, 2026 | Sound: an echo on the alarm siren; the voice 2.5 dB lower; on level 3 the ambience starts only on the floor and the wind blasts in when the player steps into the open area (no longer a guide to the breach); the music returns on the second flight of stairs after a clear; softer swooshes; a short hit when a soldier goes down; a grenade explosion sound. 71 sound events. | My own sound test: the siren had no room, the wind came in on the stairs, the music came back at a random moment, kills felt small and grenades were silent. |
| Dec 7, 2026 | Sound: cutscene swooshes made in code for each cut and move, plus air that follows the camera's motion; a cinematic hit on the intro's cut to the body and the boss reveal's cut; the L3 robot powers up audibly when it first notices the player; the character's voice recorded again without background noise; after a cleared level the music stays away until the player walks to the stairs up, then the cleared stinger brings it back. | The professor's review: the swooshes were plain and the voice had background sound; the camera moves should be felt. |
| Dec 2, 2026 | Sound: 2.5 s of silence after each cleared level before the stinger; the siren settles under the fight; the character's voice cleaner and lower; swooshes move through the stereo field; menu music down, level music up. | The professor's sound review: the player needs a moment to breathe after a level and to focus during the lockdown, and the voice covered everything. |
| Dec 1, 2026 | Level 1: two soldiers answer the alarm, four hold their rooms. Unlocked doors vanish after swinging open. No coins outside the tower; two moved to the level 3 barracks and south-east room. | My playtest: most of the floor still came to me at the entrance, so there was nothing left to push into. |
| Dec 1, 2026 | Doorways on the way are free of leaves, only locked doors are there; small rubble on the destroyed floor no longer blocks; floor marks on level 2 only; a medkit at the end of each level as a reward instead of at its start, and hidden ones off the way; the grenade bucket stays for the rest of the run. | My own playtest of the build: every door being shut said nothing about where to go, the marks were meant for level 2's layout, and after a restart on the helipad there were no grenades to go back for. |
| Oct 7, 2026 | Fixes after the first playtest, found with an automated playtest bot that plays the level in batch mode:
- soldiers now carry and use their guns, and can shoot from outside the camera view
- smooth stair surfaces replace the tower's stair ramps, which caught the character and ran backwards on the fire escape
- the camera stays clear of walls instead of fading whole floors
- shadow bias and the sun angle are corrected (the flickering surfaces were shadow acne)
- the tower got static flags for culling and batching, and 14 unused scripts and three unused asset folders were removed | Playtest: walls see-through, stairs buggy, enemies not shooting back, flickering textures. Preparing the project for possible commercial use. |
| Oct 7, 2026 | The blockout tower is replaced by my own six-storey command tower (Blender). The climb is now four levels of rising difficulty (ground+1, 2+3, 4+5, roof): every enemy on a level must die before red shutters on the inner stairs and the fire escape open to the next. Enemy positions are drawn per play from 94 authored spawn points with a seed (replaces the procedural level 2 of the blockout). Soldiers tuned to hold and fight. | Playtest: soldiers ran away instead of fighting back. The bigger tower needs a clearer structure, and a kill-to-unlock rule makes each level a complete fight with rising stakes. Story props and per-space moods still have to be rebuilt in the new tower. |
| Oct 7, 2026 | The industrial yard (a bought asset pack) is gone. The level is now my own Blender military base, with the tower on a plot in its middle; the tower and compound props and textures come from the same set. A minimap shows the player's position, the tower and nearby enemies. | One coherent world made by me instead of a mix of packs. The base gives the climb a context (the watchtower over the base), and the minimap keeps orientation in the larger playground. |
| Oct 7, 2026 | The surrounding world is playable: a breach in the compound's north wall leads out, the terrain joins the yard without ledges, the base has cover and is in the NavMesh, and invisible walls mark the world's edge. | The new environment is meant to be the playground, not only a view. The breach also tells the story: this is where the position was overrun. |
| Oct 8, 2026 | The player is now my own character (an Avaturn avatar of myself) instead of the template cowboy, swapped by a tool that keeps the template's guns, holsters and hit boxes. The HUD text moved to TextMesh Pro. Two playtest-bot findings fixed: a knee-high rail still blocked the fire-escape entrance, and the last enemies of a level no longer leave it to chase a player who is elsewhere. | My own character makes the level mine; the rail broke the fire escape as an alternative route, and enemies leaving their level broke the kill-to-unlock rule. |
| Oct 14, 2026 | After my own playtest: during the lockdown the door on the left of the entrance corridor stays locked until the ground floor is clear, so Room A on the right is the only way on; doors on the route stand open, and locked doors simply open once their condition is met (the shutter and the stairwell gate still roll up). | The left door gave a second route that skipped the planned loop through rooms A–C. Doors sliding into the ceiling looked wrong, and swinging doors looked no better; open doorways read the route at a glance and leave the locked doors as the only doors that matter. |
| Oct 14, 2026 | A new tower of my own (Blender) replaces the six-storey command tower: three floors and a helipad finale instead of four storey pairs. Each level has its own kind of gate: a lockdown with an alarm trap on the ground floor (also set off by a security camera, which can be shot), a key and key slot on level 2, a terminal, a patrol kill-door and a rifle-only heavy robot on level 3, and a boss on the helipad followed by a helicopter extraction. Five coins reward exploring off the critical path, with an end screen and three achievements. Dying restarts the current level instead of the whole tower. | The lecturer's feedback asked for more focus on the level and world design (the details still have to be written down here). In the old tower the storey pairs played alike and "kill everything" was the only goal; the new tower gives every level a distinct space and a distinct task, and a pacing curve with a climax and a release. The checkpoint keeps the harder later levels fair. |
| Oct 15–16, 2026 | After my own playtest: the stairs are walkable from the floor (no lip at the foot, a side entry where a wall blocks the foot); the key slot on level 2 is the only "press E" in the game (the West Wing door stands open, the robot room opens once the rest of level 3 is dead); three fewer enemies (level 1: 5 soldiers and the turret; level 2: 5 soldiers, 2 turrets, 2 drones); soldiers no longer take cover and stay on their own floor; when only the last enemies are left, or the alarm is on, they really come for the player. | Playtest: a collision at the green stair gate, "E" prompts everywhere, the level 2 gate never opened because soldiers were stuck in walls or blinking between floors and could not be found, too many enemies. A level that cannot be finished is the worst pacing failure; hunting enemies keep the end of each level from turning into a search.
| Oct 16, 2026 | The robot room opens when the indoor soldiers (barracks, comms, hall) are dead, not the whole floor. It is the only way to the destroyed area (through the breach in its wall), so the order is: rooms, robot room, breach, patrols, SE room, exit. Top-down floor plans of every level are now rendered from the scene for the documentation and the presentation. | Found while drawing the level maps: the patrols could only be reached through the robot room, and since Oct 15 the robot room waited for the patrols too, so level 3 could not be finished. The maps showed the dependency at a glance; a new check in the playtest bot now walks the route. |
| Oct 21, 2026 | Two sentries patrol the outside of the top (the rim of the broken slab and of the helipad platform) and enforce a warning ring around the tower: free near it, warning shots past 15 m, hits past 35 m or after 5 s in the warning band. A skippable intro flyover at the start of a run shows the tower, the sentry on the slab and the helipad. Sentries hold no lock and stay dead once killed. | Feedback at the presentation: the professor suggested a cutscene; and nothing in the level stopped the player from walking off into the base instead of entering the tower. Sentries give the boundary a visible reason (diegetic, not an invisible wall), and the intro shows both the goal and the threat before play starts. |
| Oct 21, 2026 | The world around the tower is smaller: real trees, props and buildings only within 220 m of the tower; beyond, a third of the big trees as low-poly far conifers, and a quarter of the horizon forest. Lighter shadows and ambient occlusion. | The game did not run smoothly on a laptop GPU. The player never leaves the warning ring, so the far world only has to read as forest from the helipad, which it still does. |
| Oct 22, 2026 | Level 2 can no longer spawn a soldier in the stairwell behind the locked gate (spawn points reached only through a level's exit are never used). The soldiers wear a low-poly soldier model and the boss is a six-legged mech, both from the Asset Store. | A playtest got stuck on level 2: the floor never cleared because the last soldier stood behind the gate that only opens when the floor is clear. The new models make the enemies read as soldiers and a machine at a glance, instead of the template's soldiers and a box robot. |
| Oct 26, 2026 | After my own playtest: enemies deal about half the damage per second (less damage per hit, longer pauses between bursts, wider aim; drones and turrets slower). After a death the player restarts a little way down the stairs below the level (the floor above hides them, so they step up into the fight when ready) with the gun already drawn and 3 s of protection, and no soldier spawns in view of that spot. The stairs to level 3 got a landing and real side steps (its foot is against the Armory wall), and every flight has a handrail along its whole open side. The intro became a briefing: a deserter is shot by the slab sentry to show the warning ring, the captions name the objectives in order, and the HUD repeats the first one. | Playtest: 15 deaths in one run, 8 of them on level 3 within 1–6 s of the restart: two soldiers spawned 4–6 m from the top of the stairs with a clear view, and one soldier dealt about 76 damage a second at close range. A checkpoint that kills on arrival is no checkpoint. The level 3 stairs were entered sideways over bare steps, and the outside stairs had a rail only half way up the drop side. The player also did not know what to do at the start. |
| Nov 2, 2026 | The intro shows every level: after the deserter, the camera climbs around the outside of the tower with one stop and one task per level, then the helipad, then the pistol on the ground. Soldiers who have not fought yet stay quiet while the player is outside the tower or a cutscene plays. | My own playtest: the intro felt buggy and it was not clear what to do; the helipad shot was inside the tower and the camera flew through rooms. Worse, soldiers saw the player through the open entrance during the intro, walked out and fired the moment control came back (the playtest bot measured 15 hits in 8 s without the alarm). A briefing must end with a calm first step, and the trap should be the first threat. |
| Nov 2, 2026 | The level moves from golden hour to dusk (sun just above the treeline, the base's lamps and floodlights on, blinking red warning lights on the tower and the pad), and the game opens on a title screen set in the level itself: the camera drifts in front of the tower while the extraction helicopter circles, and Play flies straight into the intro. | The title screen I designed (and the sound concept) is an evening scene; dusk keeps the warm sky of the old lighting but gives each space more mood, makes the tower a landmark at a glance (its warning lights), and leaves enemies readable, which full night would not. A title screen in the real level, not a picture, promises exactly the game that follows. |
| Nov 2, 2026 | A sound system: every space has its own ambience bed and reverb (outside at dusk, L1, the Armory hall, the destroyed floor, the open helipad) that crossfade as the player moves; footsteps by surface; sounds for the trap (shutter slam, siren), the key and slot, the sentries (warning tick, distant crack), the robot (servos, pistol deflects), the helicopter and a soldier's bark when it spots the player; adaptive music (an explore drone, a combat percussion layer, stingers for the lockdown, a level clear and the extraction, silence after the boss). Master / Music / Effects volume in the settings. The sounds are made in REAPER for the SOUNDCREA module. | Sound carries the pacing curve the layout builds (calm approach, trap, hall, exposed top, silence) and guides the player: the tick teaches the warning ring, the bark says you've been seen, the percussion says a fight is still on. |
| Nov 5, 2026 | The turrets, drones and the extraction helicopter have real models instead of blocks: a twin-barrel sci-fi cannon whose barrels kick back on each shot, a sci-fi drone whose glowing panels are the eye that flares before it fires, and a woodland-camo attack helicopter. They keep the size and behaviour the fights were balanced for. | The machines are read from across a room: a gun head that turns and recoils, and a drone that lights up before it shoots, say "this is shooting at you, and now" better than boxes did. The helicopter is the reward at the end and the first thing on the title screen; a believable one sells the extraction. |
| Nov 9, 2026 | **Sound as a wayfinding layer**: one diegetic sound always plays from the player's next goal, only on that floor (L1 lockdown: a PA speaker at the end of the route; L2: a radio by the rifle, a ringing phone by the key, the key slot beeping; L3: wind through the breach in the robot room; finale: the helicopter's radio on the pad; after each clear: the stairwell up). None in fights. The title screen got its own music. The L3 heavy robot is now the Asset Store *Sci-Fi Warrior* (2.4 m, animated) instead of a block placeholder. The blinking aircraft-warning lights were removed. | Lecturer's feedback: each floor should feel (and sound) like where the player needs to go. One goal sound at a time keeps it readable; diegetic sources fit the world instead of an abstract beep. The warning lights floated above the tower's top. |
| Nov 12, 2026 | A **pause menu** (Esc or P): time and sound stop, the HUD hides, and it offers Resume, Restart from checkpoint, Settings, Controls, Main menu and Quit (the last two ask twice, the run is lost). The title screen got a Controls page, the end screen goes back to the title with Esc, paused time doesn't count on the run clock, and losing window focus in a build pauses. | A player could not stop, look up the keys or leave a run; the template's Esc even quit a built game outright. Needed for a complete, playable build. |
| Nov 12, 2026 | The intro's captions became **film subtitles inside the bottom letterbox bar** (a small amber location label over a white line, quick fades) instead of large amber text over the picture. The intro has its **own music track**, which takes over from the title music on Play and rings out into the level's ambience before the exploration music fades in. | The captions covered the shots they explain and were hard to read in their 2.6 s; the music jumped from the title theme to silence when the intro ended. |
| Nov 12, 2026 | The finale's boss gets a **reveal cutscene** in the intro's style: the camera goes low in front of the mech and pushes in, arcs around it as it roars, then hands back to the player, and a stinger starts the fight. The subtitles repeat the rule (only the rifle hurts it) and the goal (the helicopter is the way out). | The boss appeared without ceremony, so the climax of the pacing curve was flat. The reveal marks the last peak and restates the rule just before it matters. |
| Nov 16, 2026 | The **intro is slower and clearer** (23 s → about 40 s), after my own playtest: the deserter read as "a soldier walks off" because the sentry was a speck on the roof and he fell a second before the cut. The beat is now three shots (him walking and the warning shot; over the sentry's shoulder, zooming in as it fires; his body with the rule), each climb stop holds 2.4 s, and every caption says what to do ("An alarm locks you in. Kill every soldier to open the stairs", "Take the rifle and the key, then use the key slot (E)"). The title screen's texts were put on one left edge and its settings values in one column. | Readability of the rule and of each level's task; the player should know the plan before the first step. |
| Nov 16, 2026 | After my lecturer's feedback: a **goal arrow** on the HUD shows the next goal and its distance (the pistol, the tower entrance, then the same goal the guide sound plays from; none during the lockdown), and sits at the screen edge when the goal is behind the player. **Only two soldiers fire at once**; the others aim and reload until a turn comes free. **The helicopter arrives with the boss**: it sweeps the valley side of the pad, fires at the boss and draws its fire every few seconds, but can only wear it down to 30 %, and it is the same helicopter that lands for the extraction. | The lecturer was satisfied with the game and named three improvements. From outside, the red marker on the door didn't say whether to go there. All enemies firing at once made fights a wall of damage instead of a readable exchange. The helicopter only appeared at the end; bringing it in at the climax ties the ending to the fight, gives the player windows to move, and keeps the kill (the peak) with the player. |
| Nov 16, 2026 | **A sound pass.** The generated placeholder sounds are gone (wind, radio static, the guide's beep, the coin chime, the sentry's crack, the intro whoosh): a sound that is not recorded yet is silent, or borrows one of my recordings. The drones and turrets now make a sound when they fire, the drone hum and the footsteps are softer, and a mixer gives the game three sound states (explore, combat, cinematic) and makes the volume settings work. Flickering floors and slabs are fixed (the tower model had doubled faces; they are removed on import). | My own playtest: the generated wind sounded like a broken speaker and the guide beep like a heart monitor; drones and turrets fired silently, so the player could not hear where shots came from; the hum and the footsteps became tiring. Sound carries the pacing and the wayfinding, so it has to be right, not just present. The flicker made the floors hard to read. |
| Nov 23, 2026 | **Robot and mech health bars, the finale restart, the last sounds.** A health bar at the bottom of the HUD for the L3 heavy robot (once it fights, is hit or is close on the player's floor) and for the boss after its reveal, with "rifle only" and, on the boss, a tick at the 30 % the helicopter can't go below. The restart for the finale now puts the player on the landing outside the L3 exit, facing the stairs up (it was inside the wall next to the door). Every sound is now in the game: my renders cut to their scenes (stingers as short hits, the swooshes on every cutscene cut), and the last ambience beds and guide sounds made from my recordings. In the intro, the deserter's footsteps and fall are heard from the camera. | The two armoured fights had no feedback on progress: a player with the rifle could not tell whether the robot was close to dying, so the long fights read as unfair. The finale's restart point was broken. The intro is the first impression of the sound design, so its key sounds (steps, shots, the body) must reach the camera. |
| Nov 25, 2026 | **Playtest fixes.** Level 2 in **two waves**: the Armory and the west hall first (3 soldiers, no turret or drone at the stairs); with the rifle in hand and that wave dead, the Office door (shut until then) opens on the second wave (Office, east hall, one turret, one drone) and the key. The level 3 **heavy robot** fights in the destroyed open area next to the outside patrols, and the roof sentry holds fire until level 3 is cleared. A **health kit** at each level's entrance. The tower's **front doors** are real doors again. The camera no longer slips through walls and nothing turns see-through any more; after a death on level 2 the rifle has to be taken again; the red/green stair-gate panel is gone (the maintenance shutter already closes the stairs). Sound: the music under the ambience, the intro music gone 2 s after the hand-back, swooshes on the camera moves, the gates heard when they open. | Playtest: L2 was harder than L1, everything fought the player on the stairs (the professor suggested the rifle room first, then the key); the robot had no room and the player was shot in the back; the camera clipped into walls. |
| Nov 25, 2026 | **Grenades as level 3's new verb.** Grenades are no longer available from the start: a bucket of three waits in the robot room, the passage to the breach, and the patrols are dug in behind the rubble right beyond it, so the first use follows the pickup. A HUD line explains the throw until the first one; the HUD counts what is left. Grenades hurt the armoured robot and the boss too (60 % through the armour). | Grenades existed (template) but were never shown or needed. Each level now teaches one thing: the lockdown, the key and the rifle, grenades. |

## Open questions

- [ ] Is a single tower with four levels enough scope for the project mark, or is more horizontal space expected?
- [ ] How much asset-pack use is acceptable, and how should it be declared in the documentation?
- [ ] Does the procedural requirement need to affect playable layout, or is seeded prop and cover placement sufficient?
- [ ] Should the vertical slice be one space at full quality, or a thinner art pass across the whole level?
- [ ] For the solo social-skills requirement, is documented peer playtesting the expected substitute?
