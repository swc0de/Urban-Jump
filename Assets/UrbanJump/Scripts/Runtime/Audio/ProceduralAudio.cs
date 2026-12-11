using UnityEngine;

namespace UrbanJump
{
    /// <summary>
    /// Every sound in the game, synthesised at startup from noise and sine waves (no audio files,
    /// same idea as the procedural textures). Loops are made seamless by cross-fading their tail
    /// into their head. Each clip is generated once and cached.
    /// </summary>
    public static class ProceduralAudio
    {
        public const int Rate = 44100;

        static AudioClip s_rain, s_wind, s_slide, s_thunder, s_fanHum, s_land, s_jump, s_grab, s_finish, s_finishPB, s_checkpoint;
        static AudioClip[] s_steps;

        public static AudioClip Rain => s_rain ??= MakeRain();
        public static AudioClip Wind => s_wind ??= MakeWind();
        public static AudioClip Slide => s_slide ??= MakeSlide();
        public static AudioClip Thunder => s_thunder ??= MakeThunder();
        public static AudioClip FanHum => s_fanHum ??= MakeFanHum();
        public static AudioClip Land => s_land ??= MakeLand();
        public static AudioClip Jump => s_jump ??= MakeJump();
        public static AudioClip Grab => s_grab ??= MakeGrab();
        public static AudioClip Finish => s_finish ??= MakeChime("Finish", 659.25f, 987.77f, 1.4f);
        public static AudioClip FinishPB => s_finishPB ??= MakeChime("FinishPB", 880f, 1318.5f, 1.8f);
        public static AudioClip Checkpoint => s_checkpoint ??= MakeBoop();

        public static AudioClip[] Steps
        {
            get
            {
                if (s_steps == null)
                {
                    s_steps = new AudioClip[6];
                    for (int i = 0; i < s_steps.Length; i++) s_steps[i] = MakeStep(i);
                }
                return s_steps;
            }
        }

        // ================================================================== Clips

        /// <summary>Steady hiss of rain plus a dense patter of individual drops hitting concrete.</summary>
        static AudioClip MakeRain()
        {
            var rng = new System.Random(11);
            int n = Rate * 4, fade = Rate / 2;
            var s = new float[n + fade];
            var lpHi = new OnePole(6500f); var lpLo = new OnePole(500f);
            var dropLp = new OnePole(4000f);
            float drop = 0f, dropDecay = Mathf.Exp(-1f / (0.0025f * Rate));
            for (int i = 0; i < s.Length; i++)
            {
                float w = White(rng);
                float hiss = lpHi.Run(w) - lpLo.Run(w);                     // band 500 Hz - 6.5 kHz
                if (rng.NextDouble() < 0.0045) drop += (float)(0.15 + 0.6 * rng.NextDouble());
                drop *= dropDecay;
                float patter = dropLp.Run(White(rng)) * drop;
                s[i] = hiss * 0.55f + patter * 0.9f;
            }
            return Loop("Rain", s, n, fade, 0.5f);
        }

        /// <summary>Low rushing air with slow gusts. Its volume and pitch follow the player's speed.</summary>
        static AudioClip MakeWind()
        {
            var rng = new System.Random(23);
            int n = Rate * 6, fade = Rate;
            var s = new float[n + fade];
            var a = new OnePole(380f); var b = new OnePole(380f); var hp = new OnePole(60f);
            float T = n / (float)Rate;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                float x = b.Run(a.Run(White(rng)));
                x -= hp.Run(x);
                // Gust envelope from frequencies that repeat exactly over the loop.
                float gust = 0.7f + 0.2f * Mathf.Sin(2f * Mathf.PI * t * 1f / T) + 0.1f * Mathf.Sin(2f * Mathf.PI * t * 3f / T + 1.3f);
                s[i] = x * gust;
            }
            return Loop("Wind", s, n, fade, 0.6f);
        }

        /// <summary>Gritty scrape of shoes and clothes over wet concrete.</summary>
        static AudioClip MakeSlide()
        {
            var rng = new System.Random(37);
            int n = Rate * 2, fade = Rate / 4;
            var s = new float[n + fade];
            var lp = new OnePole(2200f); var hp = new OnePole(250f); var gritLp = new OnePole(5000f);
            float grit = 0f, gritDecay = Mathf.Exp(-1f / (0.004f * Rate));
            for (int i = 0; i < s.Length; i++)
            {
                float x = lp.Run(White(rng));
                x -= hp.Run(x);
                if (rng.NextDouble() < 0.01) grit += (float)(0.3 * rng.NextDouble());
                grit *= gritDecay;
                s[i] = x + gritLp.Run(White(rng)) * grit;
            }
            return Loop("Slide", s, n, fade, 0.55f);
        }

        /// <summary>Thunder: an optional crack followed by a long rolling rumble.</summary>
        static AudioClip MakeThunder()
        {
            var rng = new System.Random(53);
            int n = Rate * 7;
            var s = new float[n];
            var crackLp = new OnePole(2500f);
            var r1 = new OnePole(160f); var r2 = new OnePole(120f);
            float brown = 0f;
            // A few rolling swells at random times.
            var swells = new (float t, float w, float a)[6];
            for (int k = 0; k < swells.Length; k++)
                swells[k] = (0.25f + (float)rng.NextDouble() * 4f, 0.25f + (float)rng.NextDouble() * 0.6f, 0.4f + (float)rng.NextDouble() * 0.6f);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float w = White(rng);
                brown = brown * 0.995f + w * 0.1f;
                float rumble = r2.Run(r1.Run(brown));
                float env = Mathf.Clamp01(t / 0.25f) * Mathf.Exp(-t / 2.6f);
                foreach (var sw in swells)
                {
                    float d = (t - sw.t) / sw.w;
                    env += sw.a * Mathf.Exp(-d * d) * Mathf.Exp(-t / 3.5f);
                }
                float crack = crackLp.Run(w) * Mathf.Exp(-t / 0.12f) * 0.6f;
                s[i] = rumble * env * 3f + crack;
            }
            FadeOut(s, Rate / 2);
            return Clip("Thunder", s, 0.95f);
        }

        /// <summary>Deep hum and blade thump of the giant fan (played as a 3D sound at the fan).</summary>
        static AudioClip MakeFanHum()
        {
            var rng = new System.Random(71);
            int n = Rate * 2, fade = Rate / 4;    // 2 s: 48/96/144 Hz and the 1 Hz thump all repeat exactly
            var noise = new float[n + fade];
            var lp = new OnePole(300f);
            for (int i = 0; i < noise.Length; i++) noise[i] = lp.Run(White(rng));
            var s = new float[n];
            for (int i = 0; i < n; i++)
            {
                float k = i < fade ? i / (float)fade : 1f;
                float nz = i < fade ? noise[i] * Mathf.Sin(k * Mathf.PI * 0.5f) + noise[n + i] * Mathf.Cos(k * Mathf.PI * 0.5f) : noise[i];
                float t = i / (float)Rate;
                float tone = Mathf.Sin(2f * Mathf.PI * 48f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 96f * t) + 0.25f * Mathf.Sin(2f * Mathf.PI * 144f * t);
                float thump = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 1f * t);
                s[i] = (tone * 0.4f + nz * 1.5f) * thump;
            }
            return Clip("FanHum", s, 0.7f, true);
        }

        /// <summary>A footstep on wet concrete: low thud, scuff and a little splash. Six variations.</summary>
        static AudioClip MakeStep(int variant)
        {
            var rng = new System.Random(100 + variant);
            int n = (int)(Rate * 0.16f);
            var s = new float[n];
            float f0 = 65f + variant * 6f;
            var scuffLp = new OnePole(1400f + variant * 150f);
            var splashLp = new OnePole(7000f); var splashHp = new OnePole(1800f);
            float splashAmt = 0.25f + 0.08f * (variant % 3);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float thud = Mathf.Sin(2f * Mathf.PI * f0 * t) * Mathf.Exp(-t / 0.022f);
                float w = White(rng);
                float scuff = scuffLp.Run(w) * Mathf.Exp(-t / 0.014f);
                float sp = splashLp.Run(w); sp -= splashHp.Run(sp);
                float splash = sp * Mathf.Exp(-Mathf.Max(0f, t - 0.008f) / 0.045f);
                s[i] = thud * 0.9f + scuff * 1.4f + splash * splashAmt * 2f;
            }
            return Clip("Step" + variant, s, 0.9f);
        }

        static AudioClip MakeLand()
        {
            var rng = new System.Random(201);
            int n = (int)(Rate * 0.45f);
            var s = new float[n];
            var lp = new OnePole(900f); var splashLp = new OnePole(6000f); var splashHp = new OnePole(1500f);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float thud = Mathf.Sin(2f * Mathf.PI * (52f - 12f * t) * t) * Mathf.Exp(-t / 0.07f);
                float w = White(rng);
                float body = lp.Run(w) * Mathf.Exp(-t / 0.045f);
                float sp = splashLp.Run(w); sp -= splashHp.Run(sp);
                float splash = sp * Mathf.Exp(-t / 0.09f);
                s[i] = thud * 1.2f + body * 1.6f + splash * 0.8f;
            }
            return Clip("Land", s, 0.95f);
        }

        /// <summary>Short breathy whoosh for take-off.</summary>
        static AudioClip MakeJump()
        {
            var rng = new System.Random(301);
            int n = (int)(Rate * 0.22f);
            var s = new float[n];
            var lp = new OnePole(2400f); var hp = new OnePole(350f);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float x = lp.Run(White(rng)); x -= hp.Run(x);
                float env = Mathf.Clamp01(t / 0.02f) * Mathf.Exp(-t / 0.07f);
                s[i] = x * env;
            }
            return Clip("Jump", s, 0.6f);
        }

        /// <summary>Hands slapping onto a concrete ledge.</summary>
        static AudioClip MakeGrab()
        {
            var rng = new System.Random(401);
            int n = (int)(Rate * 0.12f);
            var s = new float[n];
            var lp = new OnePole(3200f);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float w = lp.Run(White(rng));
                float slap = w * (Mathf.Exp(-t / 0.008f) + 0.6f * Mathf.Exp(-Mathf.Max(0f, t - 0.025f) / 0.01f) * (t > 0.025f ? 1f : 0f));
                float thud = Mathf.Sin(2f * Mathf.PI * 140f * t) * Mathf.Exp(-t / 0.02f);
                s[i] = slap * 1.5f + thud * 0.5f;
            }
            return Clip("Grab", s, 0.8f);
        }

        /// <summary>Two-note bell (finish, personal best, checkpoint).</summary>
        static AudioClip MakeChime(string name, float f1, float f2, float length)
        {
            int n = (int)(Rate * length);
            var s = new float[n];
            float decay = length * 0.3f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float a = Mathf.Sin(2f * Mathf.PI * f1 * t) + 0.3f * Mathf.Sin(2f * Mathf.PI * f1 * 2.01f * t);
                float t2 = Mathf.Max(0f, t - length * 0.12f);
                float b = t > length * 0.12f ? Mathf.Sin(2f * Mathf.PI * f2 * t2) + 0.25f * Mathf.Sin(2f * Mathf.PI * f2 * 2.01f * t2) : 0f;
                s[i] = a * Mathf.Exp(-t / decay) * Mathf.Clamp01(t / 0.003f) + b * Mathf.Exp(-t2 / decay) * Mathf.Clamp01(t2 / 0.003f);
            }
            return Clip(name, s, 0.5f);
        }

        /// <summary>
        /// Checkpoint: a soft, low "boop". A warm tone (fundamental plus a little 2nd and 3rd
        /// harmonic, so it carries on small speakers) that drops from 240 to 150 Hz in its first
        /// few tens of milliseconds, then dies away. Same as Audio/Checkpoint.ogg.
        /// </summary>
        static AudioClip MakeBoop()
        {
            int n = (int)(Rate * 0.45f);
            var s = new float[n];
            var lp = new OnePole(1800f);
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float f = 150f + 90f * Mathf.Exp(-t / 0.03f);
                phase += 2f * Mathf.PI * f / Rate;
                float tone = Mathf.Sin(phase) + 0.35f * Mathf.Sin(2f * phase) + 0.12f * Mathf.Sin(3f * phase);
                float env = Mathf.Clamp01(t / 0.006f) * Mathf.Exp(-t / 0.11f);
                s[i] = lp.Run(tone * env);
            }
            return Clip("Checkpoint", s, 0.8f);
        }

        // ================================================================== Helpers

        struct OnePole
        {
            readonly float _a;
            float _y;
            public OnePole(float cutoffHz) { _a = 1f - Mathf.Exp(-2f * Mathf.PI * cutoffHz / Rate); _y = 0f; }
            public float Run(float x) { _y += _a * (x - _y); return _y; }
        }

        static float White(System.Random rng) => (float)(rng.NextDouble() * 2.0 - 1.0);

        /// <summary>Cross-fades samples [n, n+fade) into [0, fade) so the first n samples loop seamlessly.</summary>
        static AudioClip Loop(string name, float[] s, int n, int fade, float peak)
        {
            var o = new float[n];
            System.Array.Copy(s, o, n);
            for (int i = 0; i < fade; i++)
            {
                float k = i / (float)fade;
                // Equal-power cross-fade (the two halves are uncorrelated noise).
                o[i] = s[i] * Mathf.Sin(k * Mathf.PI * 0.5f) + s[n + i] * Mathf.Cos(k * Mathf.PI * 0.5f);
            }
            return Clip(name, o, peak, true);
        }

        static void FadeOut(float[] s, int len)
        {
            for (int i = 0; i < len && i < s.Length; i++)
                s[s.Length - 1 - i] *= i / (float)len;
        }

        static AudioClip Clip(string name, float[] s, float peak, bool loop = false)
        {
            // Normalise to the requested peak.
            float max = 1e-6f;
            for (int i = 0; i < s.Length; i++) max = Mathf.Max(max, Mathf.Abs(s[i]));
            float g = peak / max;
            for (int i = 0; i < s.Length; i++) s[i] *= g;
            if (!loop) { int f = Mathf.Min(s.Length, Rate / 200); for (int i = 0; i < f; i++) s[s.Length - 1 - i] *= i / (float)f; }

            var clip = AudioClip.Create("UJ_" + name, s.Length, 1, Rate, false);
            clip.SetData(s, 0);
            return clip;
        }
    }
}
