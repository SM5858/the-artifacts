"""Copies chosen sounds of the unpacked RPG & Fantasy Sounds Bundle into a project, one folder to each of the game's
sounds: each is cut to start at its first sound, cut to a longest length with a fade, and set to the same peak level.
usage: install_sounds.py <unpacked dir> <dest dir (…/Resources/AudioPack)>"""
import os, sys, wave, array, shutil
src, dest = sys.argv[1:3]
# The game's sound -> (longest seconds, peak, the pack's files)
PICK = {
 "Clang": (1.0, 0.9, ["Sword Hit 1-1", "Sword Hit 1-3", "Sword Hit 1-4"]),
 "Swish": (0.7, 0.8, ["Whoosh Metal 3-1", "Whoosh Metal 4-3", "Whoosh Metal 4-4", "Whoosh Metal 4-7"]),
 "Cry": (0.6, 0.9, ["Female - Effort 2-01", "Female - Effort 2-02", "Female - Effort 2-03", "Female - Effort 2-13", "Female - Effort 2-17"]),
 "UltimateCry": (1.3, 0.9, ["Female - Angry 01", "Female - Angry 02", "Female - Angry 07"]),
 "Hurt": (1.0, 0.9, ["Female - Grunt 03", "Female - Grunt 06", "Female - Grunt 14", "Female - Grunt 40"]),
 "Step": (0.5, 0.5, ["Grass Run Surface 1-%d" % i for i in range(1, 11)]),
 "StepStone": (0.5, 0.5, ["Dirt Run Surface 1-%d" % i for i in range(1, 11)]),
 "Whoosh": (0.8, 0.9, ["Whoosh 1-1", "Whoosh 1-2", "Whoosh 2-1", "Whoosh 9-2"]),
 "Crumble": (2.6, 0.9, ["Rock Large Debris 1-1", "Rock Large Debris 1-6", "Rock Large Debris 2-1"]),
 "Bag": (1.2, 0.8, ["Armor Foley 1-1", "Armor Foley 1-4"]),
 "Equip": (1.2, 0.8, ["Armor UI 2-1", "Armor UI 2-2", "Armor UI 2-5"]),
 "Lightning": (2.2, 0.9, ["Lightning Spell 3-1", "Lightning Spell 5-1", "Lightning Spell 6-1"]),
 "Fire": (2.2, 0.9, ["Fire Spell 1-2", "Fire Spell 3-3", "Fire Spell 6-1"]),
 "Roar": (3.2, 0.9, ["Creature 5 - Long 1-3", "Creature 5 - Long 1-5", "Creature 5 - Long 2-5"]),
 "SkillBeast": (1.6, 0.9, ["Creature 5 - Short 1-1", "Creature 5 - Short 1-6", "Creature 5 - Short 2-3"]),
 "SkillUndead": (2.2, 0.9, ["Shadow Spell 2", "Shadow Spell 6-2", "Shadow Spell 8-1"]),
 "SkillConstruct": (1.4, 0.9, ["Rock Impact 01", "Rock Impact 04", "Rock Impact 09", "Rock Impact 10"]),
 "SkillElemental": (2.0, 0.9, ["Arcane Spell 1-3", "Arcane Spell 2-1", "Arcane Spell 3-1"]),
 "SkillMetal": (1.1, 0.9, ["Metal Weapon Clash 1-1", "Metal Weapon Clash 1-4", "Metal Weapon Clash 1-6", "Metal Weapon Clash 2-4"]),
 "SkillMage": (1.4, 0.9, ["Arcane Spell 4-3", "Arcane Spell 6-3", "Arcane Spell 7-2"]),
 "SkillEarth": (2.0, 0.9, ["Rock Move 2-2", "Rock Move 2-6", "Rock Impact 23", "Rock Impact 26"]),
 "GuardianSkill": (1.4, 0.9, ["Special Hit 1-1", "Special Hit 2-1", "Special Hit 4-2"]),
}
index = {}
for guid in os.listdir(src):
    pn = os.path.join(src, guid, "pathname"); a = os.path.join(src, guid, "asset")
    if os.path.isfile(pn) and os.path.isfile(a) and not os.path.islink(a):
        name = open(pn).read().split("\n")[0].strip().split("/")[-1]
        if name.endswith(".wav"): index[name[:-4]] = a
if os.path.isdir(dest): shutil.rmtree(dest)
count = 0
for sound, (longest, level, names) in PICK.items():
    os.makedirs(os.path.join(dest, sound))
    for k, name in enumerate(names):
        if name not in index: print("missing:", name); continue
        w = wave.open(index[name], "rb"); n = w.getnframes(); ch = w.getnchannels(); sw = w.getsampwidth(); fr = w.getframerate()
        raw = w.readframes(n)
        if sw == 2: d = list(array.array("h", raw)); full = 32768.0
        elif sw == 3: d = [int.from_bytes(raw[i:i+3], "little", signed=True) for i in range(0, len(raw), 3)]; full = 8388608.0
        else: print("skipped (sample width %d):" % sw, name); continue
        frames = [d[i:i+ch] for i in range(0, len(d) - ch + 1, ch)]
        peak = max(max(abs(x) for x in f) for f in frames) or 1
        first = next(i for i, f in enumerate(frames) if max(abs(x) for x in f) > peak * 0.03)
        frames = frames[max(0, first - int(0.005 * fr)):][:int(longest * fr)]
        fade = min(len(frames), int(0.15 * fr)) if len(frames) >= int(longest * fr) else min(len(frames), int(0.01 * fr))
        gain = level * 32767.0 / peak
        out = array.array("h")
        for i, f in enumerate(frames):
            g = gain * min(1.0, (len(frames) - 1 - i) / max(1, fade))
            for x in f: out.append(max(-32767, min(32767, int(x * g))))
        o = wave.open(os.path.join(dest, sound, "%s_%d.wav" % (sound, k)), "wb")
        o.setnchannels(ch); o.setsampwidth(2); o.setframerate(fr); o.writeframes(out.tobytes()); o.close()
        count += 1
print(count, "sounds")
