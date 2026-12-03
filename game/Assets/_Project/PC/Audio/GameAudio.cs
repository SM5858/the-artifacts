using System;
using System.Collections.Generic;
using UnityEngine;

namespace TheArtifacts.PC
{
    /// <summary>
    /// The game's sound effects [DECIDED 2026-11-28 by the student]: blades striking, a woman's battle cry for Lunge and
    /// Ultimate Slash, footsteps, the wind of an evade, a structure crumbling, a bag opened for the equipment page, and the
    /// clink of putting an artifact on. A clip is a bought library's when it is in the project, else a chosen recording,
    /// else synthesised here when first played. No background music.
    /// </summary>
    public static class GameAudio
    {
        public enum Sound { Clang, Swish, Cry, Step, StepStone, Whoosh, Crumble, Bag, Equip, Victory, UltimateCry, Hurt, Lightning, Fire, GuardianSkill, Roar,
            SkillBeast, SkillUndead, SkillConstruct, SkillElemental, SkillMetal, SkillMage, SkillEarth }

        /// <summary>
        /// Sounds the student chose from downloaded libraries [DECIDED 2026-11-28 by the student], trimmed into
        /// <c>Art/Resources/Audio</c>: footsteps cut from a running recording, a sword cut for the blade hit, a fanfare for
        /// a win. The rest are synthesised below. Sources and licences: docs/audio-credits.md.
        /// </summary>
        static readonly Dictionary<Sound, string[]> Recorded = new Dictionary<Sound, string[]>
        {
            [Sound.Step] = new[] { "Audio/step_0", "Audio/step_1", "Audio/step_2", "Audio/step_3" },
            [Sound.StepStone] = new[] { "Audio/step_0", "Audio/step_1", "Audio/step_2", "Audio/step_3" },
            [Sound.Clang] = new[] { "Audio/sword_hit" },
            [Sound.Victory] = new[] { "Audio/victory" },
            [Sound.UltimateCry] = new[] { "Audio/ultimate_cry" },
            [Sound.Hurt] = new[] { "Audio/hurt" },
            [Sound.Lightning] = new[] { "Audio/lightning" },
            [Sound.Fire] = new[] { "Audio/fire" },
            [Sound.GuardianSkill] = new[] { "Audio/guardian_skill" },
            // Beast Form (the Lion's Pelt). No recording yet: until Art/Resources/Audio/roar.wav exists, Roar() below is used.
            [Sound.Roar] = new[] { "Audio/roar" },
            // A Guardian's skill landing, one sound to each theme (creature type or nature). No recordings yet: the
            // synthesised ones below are used until Art/Resources/Audio/skill_<theme>.wav exists.
            [Sound.SkillBeast] = new[] { "Audio/skill_beast" },
            [Sound.SkillUndead] = new[] { "Audio/skill_undead" },
            [Sound.SkillConstruct] = new[] { "Audio/skill_construct" },
            [Sound.SkillElemental] = new[] { "Audio/skill_elemental" },
            [Sound.SkillMetal] = new[] { "Audio/skill_metal" },
            [Sound.SkillMage] = new[] { "Audio/skill_mage" },
            [Sound.SkillEarth] = new[] { "Audio/skill_earth" },
        };

        const int Rate = 44100;
        static readonly Dictionary<(Sound, int), AudioClip> Clips = new Dictionary<(Sound, int), AudioClip>();
        static readonly List<AudioSource> Sources = new List<AudioSource>();
        static readonly Dictionary<Sound, float> LastPlayed = new Dictionary<Sound, float>();
        static int _next;
        /// <summary>Variations made of each sound, so repeats do not sound mechanical.</summary>
        const int Variants = 3;

        public static float Volume = 0.8f;

        public static void Play(Sound sound, float volume = 1f, float minGap = 0.03f)
        {
            try
            {
                if (LastPlayed.TryGetValue(sound, out var last) && Time.unscaledTime - last < minGap) return;
                LastPlayed[sound] = Time.unscaledTime;
                var bought = Bought(sound);
                var recorded = Recorded.TryGetValue(sound, out var paths) ? paths : null;
                var variant = UnityEngine.Random.Range(0, bought.Length > 0 ? bought.Length : recorded?.Length ?? Variants);
                AudioClip clip;
                if (bought.Length > 0) clip = bought[variant];
                else if (!Clips.TryGetValue((sound, variant), out clip) || clip == null)
                {
                    // A recorded clip when it is there; otherwise the synthesised one.
                    clip = recorded != null ? Resources.Load<AudioClip>(recorded[variant]) : null;
                    if (clip == null) clip = Make(sound, variant % Variants);
                    Clips[(sound, variant)] = clip;
                }
                var source = Source();
                source.pitch = 1f + UnityEngine.Random.Range(-0.04f, 0.04f);
                source.PlayOneShot(clip, volume * Volume);
            }
            catch (Exception e) { Debug.LogException(e); }  // sound must never stop the game
        }

        /// <summary>
        /// Sounds from a bought library [DECIDED 2026-12-03 by the student: the RPG &amp; Fantasy Sounds Bundle's are
        /// better than ours], kept out of git: every clip in a Resources folder <c>AudioPack/&lt;sound's name&gt;</c>
        /// (Assets/ThirdParty/NaPH Sounds) is a variation of that sound, and is used before the recordings above and
        /// the synthesised ones. Where the folder is missing or empty, those are used as before.
        /// </summary>
        static readonly Dictionary<Sound, AudioClip[]> Pack = new Dictionary<Sound, AudioClip[]>();

        static AudioClip[] Bought(Sound sound)
        {
            if (!Pack.TryGetValue(sound, out var clips) || (clips.Length > 0 && clips[0] == null))
                Pack[sound] = clips = Resources.LoadAll<AudioClip>("AudioPack/" + sound);
            return clips;
        }

        static AudioSource Source()
        {
            Sources.RemoveAll(s => s == null);
            if (Sources.Count < 8)
            {
                var go = new GameObject("Game Audio");
                UnityEngine.Object.DontDestroyOnLoad(go);
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0f;
                Sources.Add(s);
                if (UnityEngine.Object.FindFirstObjectByType<AudioListener>() == null) go.AddComponent<AudioListener>();
                return s;
            }
            return Sources[_next++ % Sources.Count];
        }

        static AudioClip Make(Sound sound, int variant)
        {
            var rng = new System.Random(1000 + (int)sound * 10 + variant);
            float[] data = sound switch
            {
                Sound.Clang => Clang(rng),
                Sound.Swish => Swish(rng),
                Sound.Cry => Cry(rng, variant),
                Sound.Step => Step(rng, 380f),
                Sound.StepStone => Step(rng, 900f),
                Sound.Whoosh => Whoosh(rng),
                Sound.Crumble => Crumble(rng),
                Sound.Bag => Bag(rng),
                Sound.Equip => Equip(rng),
                Sound.Roar => Roar(rng),
                Sound.SkillBeast => SkillBeast(rng),
                Sound.SkillUndead => SkillUndead(rng),
                Sound.SkillConstruct => SkillConstruct(rng),
                Sound.SkillElemental => SkillElemental(rng),
                Sound.SkillMetal => SkillMetal(rng),
                Sound.SkillMage => SkillMage(rng),
                Sound.SkillEarth => SkillEarth(rng),
                _ => new float[1],
            };
            Normalize(data, sound == Sound.Step || sound == Sound.StepStone ? 0.5f : 0.9f);
            var clip = AudioClip.Create($"{sound} {variant}", data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // ---------------- Synthesis ----------------

        static float[] Buffer(float seconds) => new float[Mathf.CeilToInt(seconds * Rate)];
        static float Noise(System.Random r) => (float)(r.NextDouble() * 2.0 - 1.0);

        static void Normalize(float[] d, float peak)
        {
            var max = 1e-6f;
            foreach (var v in d) max = Mathf.Max(max, Mathf.Abs(v));
            for (var i = 0; i < d.Length; i++) d[i] *= peak / max;
            // A few milliseconds' fade at the end, so nothing clicks.
            var fade = Mathf.Min(d.Length, Rate / 200);
            for (var i = 0; i < fade; i++) d[d.Length - 1 - i] *= i / (float)fade;
        }

        /// <summary>
        /// A big cat's roar, about 1.6 s: a rough, low voice (a pulse train near 95 Hz that sags to 60 Hz, its pitch
        /// shaking from pulse to pulse) and breath, both shaped by three wide throat resonances that open and close
        /// again, with the slow flutter of a growl, swelling fast and dying away.
        /// </summary>
        static float[] Roar(System.Random r)
        {
            var d = Buffer(1.6f);
            var formants = new[] { (new BandPass { Q = 3f }, 330f, 1f), (new BandPass { Q = 3.5f }, 780f, 0.7f), (new BandPass { Q = 4f }, 1500f, 0.3f) };
            var breath = new BandPass { Q = 1.2f };
            float phase = 0f, jitter = 0f, flutterPhase = 0f;
            for (var i = 0; i < d.Length; i++)
            {
                var t = i / (float)Rate;
                var u = t / 1.6f;
                // Swells in 0.12 s, holds, then falls away over the last second.
                var envelope = Mathf.Min(1f, t / 0.12f) * Mathf.Pow(1f - Mathf.Clamp01((u - 0.3f) / 0.7f), 1.6f);
                var open = Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.6f));  // the mouth opening and closing
                var pitch = Mathf.Lerp(95f, 60f, u) * (1f + 0.08f * jitter);
                phase += pitch / Rate;
                if (phase >= 1f)
                {
                    phase -= 1f;
                    jitter = Noise(r);  // each pulse a little early or late: the roughness of the voice
                }
                // A sharp pulse each cycle (rich in overtones), plus breath.
                var voice = Mathf.Pow(1f - phase, 6f) * 2f - 0.28f;
                var source = voice + 0.35f * breath.Next(Noise(r), 900f);
                var sample = 0f;
                foreach (var (filter, freq, gain) in formants)
                    sample += gain * filter.Next(source, freq * (0.8f + 0.45f * open));
                flutterPhase += 24f / Rate;
                var flutter = 1f - 0.35f * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * flutterPhase));
                // Soft clipping thickens it.
                d[i] = (float)Math.Tanh(2.2f * sample * envelope * flutter);
            }
            return d;
        }

        /// <summary>A state-variable band-pass, retuned every sample.</summary>
        sealed class BandPass
        {
            float _low, _band;
            public float Q = 2f;
            public float Next(float x, float freq)
            {
                var f = 2f * Mathf.Sin(Mathf.PI * Mathf.Min(freq, Rate / 6f) / Rate);
                _low += f * _band;
                var high = x - _low - _band / Q;
                _band += f * high;
                return _band;
            }
        }

        sealed class LowPass
        {
            float _y;
            public float Next(float x, float freq)
            {
                var a = 1f - Mathf.Exp(-2f * Mathf.PI * freq / Rate);
                _y += a * (x - _y);
                return _y;
            }
        }

        /// <summary>
        /// A blade striking: a bright tick, a high steel ring that lingers (partials from about 2.6 kHz, slow to fade,
        /// unlike a thin can's dull, quick knock), and the edge scraping off.
        /// </summary>
        static float[] Clang(System.Random r)
        {
            var d = Buffer(0.9f);
            var f0 = 2500f + (float)r.NextDouble() * 400f;
            var partials = new[] { (1f, 1f, 4.5f), (1.47f, 0.7f, 5.5f), (2.09f, 0.5f, 7f), (2.71f, 0.35f, 9f), (3.62f, 0.2f, 12f) };
            var tick = new BandPass { Q = 0.7f };
            var scrape = new BandPass { Q = 4f };
            for (var i = 0; i < d.Length; i++)
            {
                var t = i / (float)Rate;
                var ring = 0f;
                foreach (var (ratio, amp, decay) in partials)
                {
                    // Two close strings of each partial beat slightly: the shimmer of steel.
                    var f = f0 * ratio;
                    ring += amp * Mathf.Exp(-decay * t) * (Mathf.Sin(2f * Mathf.PI * f * t) + 0.6f * Mathf.Sin(2f * Mathf.PI * f * 1.003f * t + 1f));
                }
                ring *= Mathf.Min(1f, t * 3000f) * 0.55f;
                var hit = tick.Next(Noise(r), 7000f) * Mathf.Exp(-t * 300f) * 1.1f;
                var edge = scrape.Next(Noise(r), Mathf.Lerp(7500f, 3500f, Mathf.Clamp01(t / 0.14f))) * Mathf.Exp(-t * 22f) * (t < 0.16f ? 1f : 0f) * 0.9f;
                d[i] = ring + hit + edge;
            }
            return d;
        }

        /// <summary>A blade cutting the air.</summary>
        static float[] Swish(System.Random r)
        {
            var d = Buffer(0.22f);
            var bp = new BandPass { Q = 3f };
            for (var i = 0; i < d.Length; i++)
            {
                var u = i / (float)d.Length;
                d[i] = bp.Next(Noise(r), Mathf.Lerp(900f, 3800f, u)) * Mathf.Pow(Mathf.Sin(Mathf.PI * u), 2f);
            }
            return d;
        }

        /// <summary>
        /// A woman's effort grunt, "Hup!" / "Ugh!": a catch of breath, a short, tight /ʌ/, and the lips snapping shut
        /// (the formants fall and the voice stops dead).
        /// </summary>
        static float[] Cry(System.Random r, int variant)
        {
            var d = Buffer(0.2f);
            var formants = new[] { (new BandPass { Q = 5f }, 700f, 1f), (new BandPass { Q = 8f }, 1350f, 0.5f), (new BandPass { Q = 10f }, 2800f, 0.25f) };
            var pitch = 400f + variant * 25f;
            var phase = 0f;
            const float close = 0.13f;  // the lips shut here
            for (var i = 0; i < d.Length; i++)
            {
                var t = i / (float)Rate;
                var f = pitch * (1.1f - 0.15f * Mathf.Clamp01(t / close));
                phase += f / Rate;
                phase -= Mathf.Floor(phase);
                // A pressed voice: a sharper pulse than a sung vowel.
                var glottal = Mathf.Pow(phase, 4f) - 0.2f;
                var voiced = Mathf.Clamp01((t - 0.02f) / 0.008f) * (t < close ? 1f : Mathf.Exp(-(t - close) * 160f));
                var catchOfBreath = t < 0.025f ? Mathf.Clamp01(t / 0.006f) * 0.6f : 0f;
                var src = glottal * voiced * 2.6f + Noise(r) * (catchOfBreath + voiced * 0.06f);
                // Closing lips drag every formant down toward a hum.
                var shut = Mathf.Clamp01((t - (close - 0.05f)) / 0.05f);
                var v = 0f;
                foreach (var (bp, freq, amp) in formants)
                    v += amp * bp.Next(src, Mathf.Lerp(freq, 260f + freq * 0.15f, shut) * (1f + variant * 0.02f));
                d[i] = v;
            }
            return d;
        }

        /// <summary>A footfall: a dull thump and a little scuff; <paramref name="brightness"/> lifts it from earth to paving.</summary>
        static float[] Step(System.Random r, float brightness)
        {
            var d = Buffer(0.14f);
            var lp = new LowPass();
            var scuff = new BandPass { Q = 1.2f };
            var f = 70f + (float)r.NextDouble() * 25f;
            for (var i = 0; i < d.Length; i++)
            {
                var t = i / (float)Rate;
                var thump = Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-t * 45f);
                var grit = lp.Next(Noise(r), brightness) * Mathf.Exp(-t * 35f) * 2.5f;
                var heel = scuff.Next(Noise(r), brightness * 3f) * Mathf.Exp(-Mathf.Max(0f, t - 0.025f) * 60f) * (t > 0.025f ? 0.5f : 0f);
                d[i] = thump + grit + heel;
            }
            return d;
        }

        /// <summary>The wind of an evade: a rushing swell of air, rising then falling.</summary>
        static float[] Whoosh(System.Random r)
        {
            var d = Buffer(0.45f);
            var a = new BandPass { Q = 1.5f };
            var b = new BandPass { Q = 4f };
            for (var i = 0; i < d.Length; i++)
            {
                var u = i / (float)d.Length;
                var env = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.7f)), 2f);
                var centre = 250f + 800f * Mathf.Sin(Mathf.PI * u);
                var n = Noise(r);
                d[i] = (a.Next(n, centre) + 0.35f * b.Next(n, centre * 1.6f)) * env;
            }
            return d;
        }

        // ---------------- A Guardian's skill landing, by theme ----------------

        /// <summary>Beast: claws tearing through the air (a harsh sweep of noise falling in pitch) over a low snarl.</summary>
        static float[] SkillBeast(System.Random r)
        {
            var d = Buffer(0.55f);
            var tear = new BandPass { Q = 2.5f };
            var throat = new BandPass { Q = 3f };
            var phase = 0f;
            for (var i = 0; i < d.Length; i++)
            {
                var t = i / (float)Rate;
                var rip = tear.Next(Noise(r), 3200f * Mathf.Exp(-t * 5f) + 500f) * Mathf.Exp(-t * 9f) * Mathf.Min(1f, t * 200f);
                phase += (110f - 60f * t) / Rate;
                var pulse = Mathf.Pow(1f - phase % 1f, 4f) * 2f - 0.4f;
                var snarl = throat.Next(pulse + 0.3f * Noise(r), 420f) * Mathf.Exp(-t * 5f) * (0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * 28f * t));
                d[i] = rip * 2.2f + snarl * 0.9f;
            }
            return d;
        }

        /// <summary>Undead: a hollow, breathy wail that sags, and dry bones knocking.</summary>
        static float[] SkillUndead(System.Random r)
        {
            var d = Buffer(0.9f);
            var breath = new BandPass { Q = 6f };
            var p1 = 0f; var p2 = 0f;
            for (var i = 0; i < d.Length; i++)
            {
                var t = i / (float)Rate;
                var u = i / (float)d.Length;
                var env = Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.5f)) * Mathf.Exp(-t * 1.5f);
                var f = (340f - 120f * u) * (1f + 0.02f * Mathf.Sin(2f * Mathf.PI * 6f * t));
                p1 += f / Rate; p2 += f * 1.498f / Rate;
                var voice = Mathf.Sin(2f * Mathf.PI * p1) + 0.5f * Mathf.Sin(2f * Mathf.PI * p2);
                d[i] = (voice * 0.5f + breath.Next(Noise(r), f * 2f) * 1.6f) * env;
            }
            for (var k = 0; k < 6; k++)
            {
                var start = (int)((0.02f + 0.3f * (float)r.NextDouble()) * Rate);
                var bone = new BandPass { Q = 9f };
                var freq = 900f + 1400f * (float)r.NextDouble();
                for (var i = 0; i < Rate / 25 && start + i < d.Length; i++)
                    d[start + i] += bone.Next(i < 40 ? Noise(r) : 0f, freq) * 2.5f * Mathf.Exp(-i / (float)Rate * 90f);
            }
            return d;
        }

        /// <summary>Construct: a great weight of stone coming down (a deep thud and its dull boom), grit skittering after.</summary>
        static float[] SkillConstruct(System.Random r)
        {
            var d = Buffer(0.8f);
            var boom = new LowPass(); var boom2 = new LowPass();
            var grit = new BandPass { Q = 1.2f };
            for (var i = 0; i < d.Length; i++)
            {
                var t = i / (float)Rate;
                var thud = Mathf.Sin(2f * Mathf.PI * (70f - 35f * Mathf.Min(1f, t * 4f)) * t) * Mathf.Exp(-t * 7f) * 1.5f;
                var body = boom2.Next(boom.Next(Noise(r), 300f), 300f) * 6f * Mathf.Exp(-t * 6f);
                var dust = grit.Next(Noise(r), 2500f) * 0.25f * Mathf.Exp(-t * 4f) * Mathf.Min(1f, t * 20f);
                d[i] = thud + body + dust;
            }
            return d;
        }

        /// <summary>Elemental: raw power let go: a bright crack, then a glassy shimmer of high partials dying away.</summary>
        static float[] SkillElemental(System.Random r)
        {
            var d = Buffer(0.7f);
            var crack = new BandPass { Q = 1.5f };
            var partials = new[] { 1760f, 2637f, 3520f, 4699f, 5274f };
            var offsets = new float[partials.Length];
            for (var k = 0; k < offsets.Length; k++) offsets[k] = (float)r.NextDouble() * 6.28f;
            for (var i = 0; i < d.Length; i++)
            {
                var t = i / (float)Rate;
                var snap = crack.Next(Noise(r), 5000f) * Mathf.Exp(-t * 30f) * 2.5f;
                var shimmer = 0f;
                for (var k = 0; k < partials.Length; k++)
                    shimmer += Mathf.Sin(2f * Mathf.PI * partials[k] * (1f + 0.004f * Mathf.Sin(2f * Mathf.PI * (5f + k) * t)) * t + offsets[k])
                               * Mathf.Exp(-t * (4f + 1.5f * k)) / (k + 1f);
                var hum = Mathf.Sin(2f * Mathf.PI * 220f * t) * Mathf.Exp(-t * 8f) * 0.5f;
                d[i] = snap + shimmer * 0.7f + hum;
            }
            return d;
        }

        /// <summary>Metal: a hammer on an anvil: a hard knock and a ring of partials that do not agree, slow to fade.</summary>
        static float[] SkillMetal(System.Random r)
        {
            var d = Buffer(1.0f);
            var knock = new BandPass { Q = 2f };
            var partials = new[] { 523f, 1318f, 2145f, 3170f, 4410f };
            var detune = 1f + 0.03f * ((float)r.NextDouble() - 0.5f);
            for (var i = 0; i < d.Length; i++)
            {
                var t = i / (float)Rate;
                var hit = knock.Next(Noise(r), 1800f) * Mathf.Exp(-t * 45f) * 3f + Mathf.Sin(2f * Mathf.PI * 90f * t) * Mathf.Exp(-t * 25f);
                var ring = 0f;
                for (var k = 0; k < partials.Length; k++)
                    ring += Mathf.Sin(2f * Mathf.PI * partials[k] * detune * t) * Mathf.Exp(-t * (3.5f + 1.2f * k)) / (1f + 0.5f * k);
                d[i] = hit + ring * 0.6f;
            }
            return d;
        }

        /// <summary>Mage: a spell let go: a tone that swells and climbs with a quick tremor, and a small bell where it lands.</summary>
        static float[] SkillMage(System.Random r)
        {
            var d = Buffer(0.8f);
            var air = new BandPass { Q = 5f };
            var phase = 0f;
            var bellAt = 0.28f;
            for (var i = 0; i < d.Length; i++)
            {
                var t = i / (float)Rate;
                var rise = Mathf.Clamp01(t / bellAt);
                var f = 180f + 620f * rise * rise;
                phase += f / Rate;
                var swell = (Mathf.Sin(2f * Mathf.PI * phase) + 0.4f * Mathf.Sin(4f * Mathf.PI * phase))
                            * rise * (t < bellAt ? 1f : Mathf.Exp(-(t - bellAt) * 14f)) * (0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 22f * t));
                var hiss = air.Next(Noise(r), f * 3f) * rise * Mathf.Exp(-Mathf.Max(0f, t - bellAt) * 10f);
                var b = t - bellAt;
                var bell = b < 0f ? 0f : (Mathf.Sin(2f * Mathf.PI * 1245f * b) + 0.5f * Mathf.Sin(2f * Mathf.PI * 1865f * b) + 0.3f * Mathf.Sin(2f * Mathf.PI * 2794f * b)) * Mathf.Exp(-b * 7f);
                d[i] = swell * 0.6f + hiss * 0.8f + bell * 0.6f;
            }
            return d;
        }

        /// <summary>Earth: the ground breaking: a sharp crack, a long low rumble under it, stones settling.</summary>
        static float[] SkillEarth(System.Random r)
        {
            var d = Buffer(1.1f);
            var crack = new BandPass { Q = 1.2f };
            var low = new LowPass(); var low2 = new LowPass();
            for (var i = 0; i < d.Length; i++)
            {
                var t = i / (float)Rate;
                var snap = crack.Next(Noise(r), 1400f) * Mathf.Exp(-t * 28f) * 3f;
                var rumble = low2.Next(low.Next(Noise(r), 140f), 140f) * 14f * Mathf.Exp(-t * 3f) * (0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * 13f * t));
                var sub = Mathf.Sin(2f * Mathf.PI * 42f * t) * Mathf.Exp(-t * 4f);
                d[i] = snap + rumble + sub;
            }
            for (var k = 0; k < 14; k++)
            {
                var at = 0.1f + 0.7f * Mathf.Pow((float)r.NextDouble(), 1.5f);
                var start = (int)(at * Rate);
                var stone = new BandPass { Q = 5f };
                var freq = 400f + 1500f * (float)r.NextDouble();
                var amp = 0.5f * Mathf.Exp(-at * 2f);
                for (var i = 0; i < Rate / 20 && start + i < d.Length; i++)
                    d[start + i] += amp * stone.Next(Noise(r), freq) * 3f * Mathf.Exp(-i / (float)Rate * 70f);
            }
            return d;
        }

        /// <summary>Stone giving way: a heavy thud, a rumble, and rubble clattering down, thinning out.</summary>
        static float[] Crumble(System.Random r)
        {
            var d = Buffer(1.8f);
            var rumble = new LowPass();
            var rumble2 = new LowPass();
            for (var i = 0; i < d.Length; i++)
            {
                var t = i / (float)Rate;
                var thud = Mathf.Sin(2f * Mathf.PI * (55f - 15f * t) * t) * Mathf.Exp(-t * 6f) * 1.2f;
                var rum = rumble2.Next(rumble.Next(Noise(r), 220f), 220f) * 9f * Mathf.Exp(-t * 1.6f) * Mathf.Min(1f, t * 40f);
                d[i] = thud + rum;
            }
            // Rubble: short knocks of stone, many at first, then fewer.
            for (var k = 0; k < 70; k++)
            {
                var at = Mathf.Pow((float)r.NextDouble(), 1.8f) * 1.5f;
                var start = (int)(at * Rate);
                var bp = new BandPass { Q = 5f };
                var freq = 500f + (float)r.NextDouble() * 2500f;
                var amp = (0.25f + 0.5f * (float)r.NextDouble()) * Mathf.Exp(-at * 1.2f);
                var len = (int)(0.05f * Rate);
                for (var i = 0; i < len && start + i < d.Length; i++)
                    d[start + i] += amp * bp.Next(Noise(r), freq) * Mathf.Exp(-i / (float)Rate * 70f) * 3f;
            }
            return d;
        }

        /// <summary>A bag opened: a zip pulled, then the canvas rustling open.</summary>
        static float[] Bag(System.Random r)
        {
            var d = Buffer(0.75f);
            // Zip: teeth clicking past, faster as the pull speeds up.
            var t0 = 0.02f;
            var teeth = 0;
            while (t0 < 0.34f)
            {
                var start = (int)(t0 * Rate);
                var bp = new BandPass { Q = 3f };
                for (var i = 0; i < 260 && start + i < d.Length; i++)
                    d[start + i] += 0.6f * bp.Next(Noise(r), 3200f + 600f * (teeth & 1)) * Mathf.Exp(-i / 60f);
                t0 += Mathf.Lerp(0.018f, 0.007f, t0 / 0.34f);
                teeth++;
            }
            // Rustle: crinkled noise in uneven bursts.
            var rustle = new BandPass { Q = 0.9f };
            var gate = 0f;
            for (var i = (int)(0.3f * Rate); i < d.Length; i++)
            {
                var t = i / (float)Rate;
                if (r.NextDouble() < 0.002) gate = 0.4f + (float)r.NextDouble() * 0.6f;
                gate *= 0.9993f;
                d[i] += rustle.Next(Noise(r), 2500f) * gate * Mathf.Clamp01((0.75f - t) / 0.2f) * 0.8f;
            }
            return d;
        }

        /// <summary>An artifact put on: a buckle's clink and the soft knock of it settling.</summary>
        static float[] Equip(System.Random r)
        {
            var d = Buffer(0.5f);
            foreach (var (at, f0, amp) in new[] { (0f, 2400f, 0.6f), (0.075f, 3100f, 0.45f) })
            {
                var start = (int)(at * Rate);
                for (var i = 0; start + i < d.Length; i++)
                {
                    var t = i / (float)Rate;
                    d[start + i] += amp * Mathf.Exp(-t * 28f) * (Mathf.Sin(2f * Mathf.PI * f0 * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * f0 * 2.7f * t));
                }
            }
            var lp = new LowPass();
            for (var i = 0; i < d.Length; i++)
            {
                var t = i / (float)Rate;
                d[i] += (Mathf.Sin(2f * Mathf.PI * 110f * t) * 0.5f + lp.Next(Noise(r), 600f) * 2f) * Mathf.Exp(-t * 30f) * Mathf.Min(1f, t * 400f);
            }
            return d;
        }
    }
}
