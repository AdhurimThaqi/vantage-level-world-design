# VANTAGE: final presentation (HSLU template), what to say

19 slides, about 10 minutes (1052 words). The same text is in each slide's speaker notes.

**Slide 1** (about 20 s)
Hi, I'm Adhurim. This is VANTAGE, my project for Level and World Design. It's a third-person shooter level: you fight your way up a captured tower, floor by floor, and the only way out is a helicopter from the roof.

**Slide 2** (about 10 s)
I'll go through the level first, then how it guides the player, then the story and what testing changed, and at the end what I'd do next.

**Slide 3** (about 5 s)
So, the level.

**Slide 4** (about 30 s)
The valley and the military base are my own Blender scene, about a kilometre across. The tower is in the middle. It's dusk, the top floor is blown out, and you start outside with no weapon. The pistol is lying in front of the entrance, so the first thing you do is walk up to the tower.

**Slide 5** (about 40 s)
Before building anything I drew the spaces as a bubble diagram. Each bubble is a space, the size is how big it feels, and the colour is what happens there. The one rule I kept: every floor is a hub or a loop, with exactly one locked way up. That way the layout itself decides the order: first the trap, then the key, then the robot, then the boss. You can't skip a step, but it still doesn't feel like a corridor.

**Slide 6** (about 25 s)
So there are four spaces, and each one has its own lock. The ground floor locks you in. The armory wants the rifle and then a key. The destroyed floor gives you grenades and then a robot. And on the roof it's the boss, and then the helicopter out.

**Slide 7** (about 50 s)
Level one. The tower is quiet when you walk in. Just inside, a trigger drops the shutter in front of the stairs: siren, red light, and the soldiers wake up. There's also a security camera in Room A; if it sees you first, the alarm starts early. During the lockdown the left door stays locked, so the way on is through Room A, B and C, the West Wing and the turret hall. Two soldiers come looking for you, the others hold their posts, so the rooms ahead are still dangerous. When the last one and the turret are down, the alarm stops and the shutter rolls up, with a medkit behind it.

**Slide 8** (about 45 s)
Level two is the armory. Three soldiers in the hall, and scratch marks on the floor that lead into the Armory, where the rifle is. When you take it, the office door opens and the second wave comes in: three more soldiers, a turret and a drone. The key is on the office desk. The key slot is the only thing in the whole game you use with E, so it really stands out. The lamp turns from red to green, and once the floor is clear the stairwell gate rolls up.

**Slide 9** (about 50 s)
Level three is the destroyed floor. You come up and see daylight through the broken wall. After the barracks and the hall, the robot room opens, and there's a bucket of grenades there. Through the breach is the open area with the heavy robot and two patrols. The robot only takes rifle and grenade damage, so it checks what you picked up. Then you go up the outside stairs to the roof. Two soldiers, then the boss comes in with a short reveal. The helicopter flies in and keeps drawing its fire so you can flank it, but it never takes it below thirty percent. The last hits are yours.

**Slide 10** (about 30 s)
This is the curve I was designing for. Every level goes up and comes down again: the trap is a sudden spike, the armory is steady pressure that ends in relief, level three builds up dread, and the boss is the highest point. And after every cleared floor I leave a few seconds of silence; the music only comes back when you're on the stairs.

**Slide 11** (about 5 s)
Next: how the player knows where to go.

**Slide 12** (about 45 s)
I based this on Peter Field's talk about spatial communication: the space should explain itself before the HUD does. The first corridor points straight at the shutter, so when the trap closes it, you already know what it means. Red is always locked, green is open. One sound always plays from your next goal, like a radio next to the rifle or a phone ringing by the key. The floor marks and the goal arrow came later, from feedback.

**Slide 13** (about 5 s)
Then the story, and what testing changed.

**Slide 14** (about 35 s)
I didn't want long cutscenes. The intro is a forty-second flyover that's also the briefing. A soldier walks away from the tower and the sentry on the roof shoots him. That's the rule, without explaining it: stay close to the tower. Then the camera climbs up the outside and stops at each floor with what you have to do there.

**Slide 15** (about 55 s)
Most of the level changed because of feedback. One playtest had fifteen deaths, most of them right after a restart, so I halved the enemy fire and moved the restart points to the stairs below each floor. The intro came from the professor's suggestion to add a cutscene. The lecturer said the red door didn't tell you where to go from outside, so I added the goal arrow. The armory was split into two waves, and soldiers don't all push anymore; some guard their posts.

**Slide 16** (about 40 s)
For the procedural part: each level has more spawn markers than soldiers, and a seed picks which ones are used, so every run is a bit different. There's one rule to keep it fair: nobody spawns within fourteen metres of a restart point if they can see it. For performance, I work on a laptop with integrated graphics. Only the current level's enemies exist, occlusion culling is baked for the tower, and I cut the forest on the horizon from seventy thousand trees to about seventeen and a half thousand.

**Slide 17** (about 25 s)
So if I had to say it in one line: each floor teaches you one thing and locks one door. What I'd do next is add story props to the rooms, run a peer playtest on the final build, and make my own models for the robot and the boss; right now they're from the Asset Store.

**Slide 18** (about 10 s)
These are the sources I used. All screenshots and floor plans are my own, from Unity.

**Slide 19** (about 10 s)
The project is on GitHub, the link is here. Thanks for watching.
