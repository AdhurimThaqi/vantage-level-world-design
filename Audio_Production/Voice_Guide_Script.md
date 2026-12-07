# VANTAGE character voice (ElevenLabs)

Nine recordings by the user (2026-11-30, made again clean on 2026-12-07: the first ones had background noise), in `Assets/Audio/Voice/`, unedited. Cut points from a word-timed transcription of the new files. The game plays a part of a recording on the moment it is about, each part once per run (`VantageVoice.cs`, with the subtitles).

| File (your number) | Part (s) | Plays when |
|---|---|---|
| `VO_Guide_Start` (1) | all | The player takes control outside; the run and jump cards follow the words |
| `VO_Guide_Level2` (2) | 0–8.3 "the area is clear…" | Level 1 cleared |
| | 8.3–end "more soldiers…" | Arriving on level 2 |
| `VO_Guide_Rifle` (3) | 0–5.28 "a rifle…" | Rifle picked up |
| | 5.28–end "more soldiers and drones" | The second wave comes (right after, if the first wave is already dead) |
| `VO_Guide_Key` (4) | 0–3.85 "what a relief" | Level 2's enemies are dead |
| | 3.85–8.5 "a new room… this key" | Near the key with the floor clear, or on taking it |
| | 8.5–end "a coin!" | Taking a coin on level 2 |
| `VO_Guide_Level3` (5) | 0–3.15 "go upstairs" | The level 2 gate is open |
| | 3.15–end "more soldiers around" | Arriving on level 3 |
| `VO_Guide_Grenades` (6) | 0–4.02 "is that grenades?" | Seeing the bucket within 5 m |
| | 4.02–end "a robot?!" | Seeing the robot within 40 m |
| `VO_Guide_Helipad` (7) | 0–8.09 "everything cleared out" | Level 3 cleared |
| | 8.09–end "more soldiers… the helicopter" | Arriving on the helipad |
| `VO_Guide_Mech` (8) | all | The boss reveal starts; "Helicopter, please distract" comes as it ends |
| `VO_Guide_End` (9) | all | The extraction; the end screen waits for the last words |

**Level:** measured -16.8 to -21.7 LUFS (new files). The game brings every line to `Voice Loudness` (-21 LUFS since 2 Dec, the professor: the voice was over everything), raised at most to 1 dB under the file's own peak (the soft limiter before bent the words), and lowers music 6 dB, effects 4 dB and ambience 5 dB under it: Sound Board > Tuning. Each line also has its own Volume in the Sound Board (*The character's voice*).

**Replacing a file:** same name (mp3 or wav), then Refresh Sound Bank. If the timing or loudness changes, update the parts and the loudness table in `VantageVoice.cs`.

The voices are AI-generated (ElevenLabs): declare it in the hand-in, and check the plan's commercial licence before a release.
