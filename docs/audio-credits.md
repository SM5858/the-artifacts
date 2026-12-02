# Audio credits

Sounds the student chose [DECIDED 2026-11-28], trimmed for the game into `game/Assets/_Project/Art/Resources/Audio/` (mono, 44.1 kHz WAV). The source files were downloaded by the student; the uploader names are from their file names, which match Pixabay's download naming. **Licence to confirm by the student:** Pixabay Content License (free use in games, no attribution required) if they came from Pixabay.

| In the game | Source file | Uploader | What was done |
|---|---|---|---|
| `step_0` to `step_3`: footsteps, fight and campus | `running-sounds-6003.mp3` | freesound_community | Four single footfalls cut from the 36 s running recording, 0.2 s each, levelled |
| `sword_hit`: a blade hitting the Guardian | `fantasy-game-sword-cut-sound-effect-339824.mp3` | cyberwave-orchestra | First 0.65 s from its onset, faded out |
| `victory`: winning a fight | `success-videogame-sfx-423626.mp3` | mrstokes302 | Leading silence trimmed, faded out |
| `ultimate_cry`: Ultimate Slash | `foley-girl-karate-80271.mp3` | freesound_community | From its onset to 1.75 s, faded out |
| `hurt`: the player struck by the Guardian | `no-and-grunts-82716.mp3` | freesound_community | Only its last grunt (from about 2.0 s), faded out |
| `lightning`: Lightning Bolt | `single-lightning-bolt_3-641251.mp3` | hiqeui | The first strike and 1.6 s of its rumble, faded out |
| `fire`: Fire Bolt | `fire-sound-effects-224089.mp3` | alice_soundz | The first of its two bursts, 2.3 s, faded out |
| `guardian_skill`: a Guardian skill landing | `combat-impact-352458.mp3` | universfield | The first 0.55 s |

Every other sound (swish, battle grunt, evade wind, crumbling, bag, buckle, and the roar of Beast Form) is synthesised in code: `game/Assets/_Project/PC/Audio/GameAudio.cs`.

A Guardian's skill landing has one sound per theme (beast, undead, construct, elemental, metal, mage, earth), also synthesised; they are stand-ins too: a recording saved as `game/Assets/_Project/Art/Resources/Audio/skill_<theme>.wav` replaces each with no code change (add its row to the table above). An artifact's skill without a theme keeps the recorded impact (`guardian_skill`).

The roar is a stand-in: a recording saved as `game/Assets/_Project/Art/Resources/Audio/roar.wav` replaces it with no code change (add its row to the table above).
