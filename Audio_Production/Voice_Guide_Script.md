# VANTAGE character voice (ElevenLabs)

Nine recordings by the user (2026-11-30), in `Assets/Audio/Voice/`, unedited. The game plays a part of a recording on the moment it is about, each part once per run (`VantageVoice.cs`, with the subtitles).

| File (your number) | Part (s) | Plays when |
|---|---|---|
| `VO_Guide_Start` (1) | all | The player takes control outside; the run and jump cards follow the words |
| `VO_Guide_Level2` (2) | 0–9.1 "the area is clear…" | Level 1 cleared |
| | 9.1–end "more soldiers…" | Arriving on level 2 |
| `VO_Guide_Rifle` (3) | 0–5.98 "a rifle…" | Rifle picked up |
| | 5.98–end "more soldiers and drones" | The second wave comes (right after, if the first wave is already dead) |
| `VO_Guide_Key` (4) | 0–5.25 "what a relief" | Level 2's enemies are dead |
| | 5.25–10.4 "a new room… this key" | Near the key with the floor clear, or on taking it |
| | 10.4–end "a coin!" | Taking a coin on level 2 |
| `VO_Guide_Level3` (5) | 0–3.53 "go upstairs" | The level 2 gate is open |
| | 3.53–end "more soldiers around" | Arriving on level 3 |
| `VO_Guide_Grenades` (6) | 0–4.2 "is that grenades?" | Seeing the bucket within 5 m |
| | 4.2–end "a robot?!" | Seeing the robot within 40 m |
| `VO_Guide_Helipad` (7) | 0–7.78 "everything cleared out" | Level 3 cleared |
| | 7.78–end "more soldiers… the helicopter" | Arriving on the helipad |
| `VO_Guide_Mech` (8) | all | The boss reveal starts; "Helicopter, please distract" comes as it ends |
| `VO_Guide_End` (9) | all | The extraction; the end screen waits for the last words |

**Level:** measured -18.2 to -26.7 LUFS. The game brings every line to `Voice Loudness` (-17 LUFS, soft-limited) and lowers music 9 dB, effects and ambience 7 dB under it: Sound Board > Tuning. Each line also has its own Volume in the Sound Board (*The character's voice*).

**Replacing a file:** same name (mp3 or wav), then Refresh Sound Bank. If the timing or loudness changes, update the parts and the loudness table in `VantageVoice.cs`.

The voices are AI-generated (ElevenLabs): declare it in the hand-in, and check the plan's commercial licence before a release.
