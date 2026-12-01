// Clean Install - procedural placeholder audio generator. Pure DSP in C#, BCL only, deterministic (fixed seeds).
// Run:      dotnet run AudioGen.cs            (any machine with the .NET 10 SDK)
//           generate.cmd                      (Windows; use this when Smart App Control blocks locally built .NET binaries)
// Options:  --verify  (only re-check the WAVs on disk)     --only <substring>     --out <dir>
// NOTE: deliberately written in the C# 5 subset so the in-box Windows compiler (PowerShell Add-Type) can run it too.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;

namespace AudioGen
{
    /// <summary>Stereo float buffer.</summary>
    public sealed class St
    {
        public float[] L, R;
        public St(int n) { L = new float[n]; R = new float[n]; }
        public int N { get { return L.Length; } }
    }

    /// <summary>Small deterministic xorshift RNG (identical output on every runtime).</summary>
    public sealed class Rng
    {
        ulong s;
        public Rng(ulong seed) { s = seed * 0x9E3779B97F4A7C15UL + 0x632BE59BD9B4E019UL; if (s == 0) s = 1; for (int i = 0; i < 12; i++) Next(); }
        public ulong Next() { s ^= s << 13; s ^= s >> 7; s ^= s << 17; return s; }
        public double U() { return (Next() >> 11) * (1.0 / 9007199254740992.0); }
        public double Bi() { return U() * 2 - 1; }
        public double R(double a, double b) { return a + (b - a) * U(); }
        public int I(int a, int b) { return a + (int)(U() * (b - a)); }
    }

    /// <summary>Zero-delay-feedback state variable filter (stable under cutoff modulation). Bp is unity-peak-gain.</summary>
    public sealed class Svf
    {
        double ic1, ic2, a1, a2, a3, k;
        public double Lp, Bp, Hp;
        public void Set(double fc, double q)
        {
            if (fc < 10) fc = 10; if (fc > 19000) fc = 19000;
            double g = Math.Tan(Math.PI * fc / G.SR); k = 1.0 / q;
            a1 = 1.0 / (1.0 + g * (g + k)); a2 = g * a1; a3 = g * a2;
        }
        public void Tick(double v0)
        {
            double v3 = v0 - ic2, v1 = a1 * ic1 + a2 * v3, v2 = ic2 + a2 * ic1 + a3 * v3;
            ic1 = 2 * v1 - ic1; ic2 = 2 * v2 - ic2;
            Lp = v2; Bp = v1 * k; Hp = v0 - k * v1 - v2;
        }
    }

    /// <summary>Freeverb-style stereo reverb: 8 damped combs + 4 allpasses per channel, RT60-controlled, level-normalised.</summary>
    public sealed class Verb
    {
        static readonly int[] CT = { 1116, 1188, 1277, 1356, 1422, 1491, 1557, 1617 }, AT = { 556, 441, 341, 225 };
        readonly float[][] cb = new float[16][], ab = new float[8][];
        readonly int[] ci = new int[16], ai = new int[8];
        readonly double[] cs = new double[16], cg = new double[16];
        readonly double damp, norm, inA; double inS;
        public Verb(double rt60, double damp, double size, double inCut)
        {
            this.damp = damp; double sum = 0;
            for (int c = 0; c < 2; c++)
            {
                for (int j = 0; j < 8; j++)
                {
                    int len = (int)((CT[j] + c * 23) * size); cb[c * 8 + j] = new float[len];
                    double g = Math.Pow(10, -3.0 * len / (G.SR * rt60)); cg[c * 8 + j] = g; if (c == 0) sum += 1 / (1 - g * g);
                }
                for (int j = 0; j < 4; j++) ab[c * 4 + j] = new float[(int)((AT[j] + c * 23) * size)];
            }
            norm = 1 / Math.Sqrt(sum); inA = 1 - Math.Exp(-G.TAU * inCut / G.SR);
        }
        /// <summary>Writes dry*x + wet*reverb(x) to (oL,oR) (may alias the inputs); pass null outputs to only advance the state (loop pre-roll).</summary>
        public void Run(float[] L, float[] R, float[] oL, float[] oR, double wet, double dry)
        {
            int n = L.Length; double d1 = 1 - damp;
            for (int i = 0; i < n; i++)
            {
                double xl = L[i], xr = R[i]; inS += inA * ((xl + xr) * 0.5 - inS); double inp = inS * norm, o0 = 0, o1 = 0;
                for (int k = 0; k < 16; k++)
                {
                    float[] b = cb[k]; int idx = ci[k]; double y = b[idx], st = y * d1 + cs[k] * damp; cs[k] = st; b[idx] = (float)(inp + st * cg[k]);
                    if (++idx >= b.Length) idx = 0; ci[k] = idx; if (k < 8) o0 += y; else o1 += y;
                }
                for (int k = 0; k < 8; k++)
                {
                    float[] b = ab[k]; int idx = ai[k]; double bo = b[idx];
                    if (k < 4) { double y = bo - o0; b[idx] = (float)(o0 + bo * 0.5); o0 = y; } else { double y = bo - o1; b[idx] = (float)(o1 + bo * 0.5); o1 = y; }
                    if (++idx >= b.Length) idx = 0; ai[k] = idx;
                }
                if (oL != null) { oL[i] = (float)(xl * dry + o0 * wet); oR[i] = (float)(xr * dry + o1 * wet); }
            }
        }
    }

    public static partial class G
    {
        public const int SR = 44100;
        public const double TAU = 6.283185307179586;

        // ---------- small helpers ----------
        public static int S(double sec) { return (int)Math.Round(sec * SR); }
        public static double Hz(double midi) { return 440.0 * Math.Pow(2, (midi - 69) / 12.0); }
        public static double Db(double d) { return Math.Pow(10, d / 20.0); }
        public static double ToDb(double a) { return a < 1e-10 ? -200 : 20 * Math.Log10(a); }
        public static double Clamp(double x, double a, double b) { return x < a ? a : x > b ? b : x; }
        public static double Cos01(double x) { return x <= 0 ? 0 : x >= 1 ? 1 : 0.5 - 0.5 * Math.Cos(Math.PI * x); }
        public static double Frac(double x) { return x - Math.Floor(x); }
        /// <summary>Quantise a frequency so it completes a whole number of cycles in a loop of T seconds.</summary>
        public static double Qz(double f, double T) { return Math.Round(f * T) / T; }
        static readonly int[] Semi = { 9, 11, 0, 2, 4, 5, 7 };
        /// <summary>Note name ("Eb4", "F#3") to MIDI number.</summary>
        public static int M(string n)
        {
            int s = Semi[n[0] - 'A'], i = 1;
            while (i < n.Length && (n[i] == '#' || n[i] == 'b')) { s += n[i] == '#' ? 1 : -1; i++; }
            return 12 * (int.Parse(n.Substring(i)) + 1) + s;
        }
        public static double F(string n) { return Hz(M(n)); }
        public static float[] B(double len) { return new float[S(len)]; }
        /// <summary>"beat dur note, beat dur note, ..." -> list of { beat, dur, midi }.</summary>
        public static List<double[]> Seq(string s)
        {
            var r = new List<double[]>();
            foreach (var item in s.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var p = item.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                r.Add(new[] { double.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture), double.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture), (double)M(p[2]) });
            }
            return r;
        }

        // ---------- oscillators / voices (all return a mono note buffer) ----------
        public static readonly double[] SINE = { 1, 1 };
        public static readonly double[] WARM = { 1, 1, 2, 0.28, 3, 0.09, 4, 0.03 };
        public static readonly double[] CHIME = { 1, 1, 2, 0.18, 3, 0.05 };
        public static readonly double[] GLASS = { 1, 1, 2.756, 0.32, 5.404, 0.11, 8.933, 0.035 };
        public static readonly double[] MARIMBA = { 1, 1, 4, 0.22, 9.2, 0.04 };
        public static readonly double[] HOLLOW = { 1, 1, 3, 0.25, 5, 0.08 };

        /// <summary>Additive tone with raised-cosine attack/release. parts = { ratio, amp, ... }. Length = dur + rel.</summary>
        public static float[] Add(double f, double dur, double atk, double rel, double[] parts, double ph0 = 0)
        {
            int n = S(dur + rel), nd = S(dur), na = Math.Max(1, S(atk)), nr = Math.Max(1, S(rel)); var o = new float[n];
            for (int p = 0; p + 1 < parts.Length; p += 2)
            {
                double fr = f * parts[p]; if (fr > 15000) continue;
                double w = TAU * fr / SR, cw = Math.Cos(w), sw = Math.Sin(w), ph = ph0 * (1 + p), c = Math.Cos(ph), s = Math.Sin(ph); float a = (float)parts[p + 1];
                for (int i = 0; i < n; i++) { o[i] += (float)s * a; double c1 = c * cw - s * sw; s = s * cw + c * sw; c = c1; }
            }
            for (int i = 0; i < n; i++)
            {
                if (i >= na && i < nd) continue;
                double e = i < na ? Cos01((double)i / na) : 1;
                if (i >= nd) e *= 1 - Cos01((double)(i - nd) / nr);
                o[i] *= (float)e;
            }
            return o;
        }

        /// <summary>Struck tone: exponentially decaying partials (upper partials die faster), soft attack. tau = decay constant of the fundamental.</summary>
        public static float[] Bell(double f, double tau, double[] parts, double atk = 0.003, double bright = 1)
        {
            int n = S(Math.Min(tau * 7, 14)); var o = new float[n];
            for (int p = 0; p + 1 < parts.Length; p += 2)
            {
                double fr = f * parts[p]; if (fr > 9000) continue;
                double a = parts[p + 1] * (p == 0 ? 1 : bright), tp = tau / (1 + 0.65 * p), w = TAU * fr / SR;
                double dec = Math.Exp(-1.0 / (tp * SR)), e = a, cw = Math.Cos(w), sw = Math.Sin(w), c = 1, s = 0;
                for (int i = 0; i < n; i++) { o[i] += (float)(s * e); e *= dec; double c1 = c * cw - s * sw; s = s * cw + c * sw; c = c1; }
            }
            int na = Math.Max(1, S(atk)), nf = Math.Max(1, n / 8);
            for (int i = 0; i < na && i < n; i++) o[i] *= (float)Cos01((double)i / na);
            for (int i = 0; i < nf; i++) o[n - 1 - i] *= (float)Cos01((double)i / nf);
            return o;
        }
        public static float[] Glass(double f, double tau, double bright = 1, double atk = 0.004) { return Bell(f, tau, GLASS, atk, bright); }

        /// <summary>Gentle 2-operator FM electric piano (1:1 ratio, decaying index) with a faint tine partial.</summary>
        public static float[] EPiano(double f, double dur, double vel = 1)
        {
            double rel = 0.14; int n = S(dur + rel), nd = S(dur), na = S(0.006), nr = S(rel); var o = new float[n];
            double tauA = 1.7 * Math.Pow(220.0 / f, 0.35), w = TAU * f / SR, ph = 0; bool tine = f * 9 < 6500;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SR, idx = vel * (1.5 * Math.Exp(-t / 0.20) + 0.30), y = Math.Sin(ph + idx * Math.Sin(ph));
                if (tine) y += 0.05 * vel * Math.Exp(-t / 0.045) * Math.Sin(ph * 9.0);
                double e = Math.Exp(-t / tauA) * (i < na ? Cos01((double)i / na) : 1);
                if (i >= nd) e *= 1 - Cos01((double)(i - nd) / nr);
                o[i] = (float)(y * e * vel); ph += w;
            }
            return o;
        }

        /// <summary>"Hummed" voice: triangle+sine with delayed slow vibrato, soft attack, low-passed.</summary>
        public static float[] Hum(double f, double dur, double vibHz = 5.0, double vibCents = 12, double lp = 1600)
        {
            double rel = 0.20; int n = S(dur + rel), nd = S(dur), na = S(0.08), nr = S(rel); var o = new float[n];
            double ph = 0, vd = Math.Pow(2, vibCents / 1200.0) - 1;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SR, vamt = Cos01((t - 0.25) / 0.5) * vd;
                ph += f * (1 + vamt * Math.Sin(TAU * vibHz * t)) / SR; ph -= Math.Floor(ph);
                double y = 0.65 * (4 * Math.Abs(ph - 0.5) - 1) + 0.35 * Math.Cos(TAU * ph);
                double e = i < na ? Cos01((double)i / na) : 1; if (i >= nd) e *= 1 - Cos01((double)(i - nd) / nr);
                o[i] = (float)(y * e);
            }
            return o.Lp(lp);
        }

        /// <summary>Sine thump with an exponential pitch drop f0 -> f1.</summary>
        public static float[] Kick(double f0, double f1, double tauP, double tauA, double len)
        {
            int n = S(len), na = S(0.003), nf = S(0.03); var o = new float[n]; double ph = 0;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SR; ph += (f1 + (f0 - f1) * Math.Exp(-t / tauP)) / SR;
                double e = Math.Exp(-t / tauA) * (i < na ? Cos01((double)i / na) : 1) * (i > n - nf ? Cos01((double)(n - 1 - i) / nf) : 1);
                o[i] = (float)(Math.Sin(TAU * ph) * e);
            }
            return o;
        }

        static double Blep(double t, double dt)
        {
            if (t < dt) { t /= dt; return t + t - t * t - 1; }
            if (t > 1 - dt) { t = (t - 1) / dt; return t * t + t + t + 1; }
            return 0;
        }
        /// <summary>One sample of a waveform at phase ph (0..1). shape: 0 sine, 1 triangle, 2 saw (polyBLEP), 3 square (polyBLEP).</summary>
        public static double Wave(int shape, double ph, double dt)
        {
            if (shape == 0) return Math.Sin(TAU * ph);
            if (shape == 1) return 4 * Math.Abs(Frac(ph + 0.75) - 0.5) - 1;
            if (shape == 2) return 2 * ph - 1 - Blep(ph, dt);
            double p2 = Frac(ph + 0.5);
            return (ph < 0.5 ? 1 : -1) + Blep(ph, dt) - Blep(p2, dt);
        }
        /// <summary>Oscillator gliding exponentially f0 -> f1 over len seconds (curve &lt; 1 = most of the glide happens early).</summary>
        public static float[] Osc(double len, double f0, double f1, int shape = 0, double curve = 1)
        {
            int n = S(len); var o = new float[n]; double ph = 0, ratio = f1 / f0;
            for (int i = 0; i < n; i++)
            {
                double dt = f0 * Math.Pow(ratio, Math.Pow((double)i / n, curve)) / SR;
                o[i] = (float)Wave(shape, ph, dt); ph += dt; ph -= Math.Floor(ph);
            }
            return o;
        }

        /// <summary>Noise at RMS 0.25. color: 0 white, 1 pink, 2 brown. loop = periodic (filter state pre-rolled).</summary>
        public static float[] Noise(double len, ulong seed, int color = 0, bool loop = false)
        {
            int n = S(len); var o = new float[n]; var r = new Rng(seed * 7919 + 13);
            for (int i = 0; i < n; i++) o[i] = (float)r.Bi();
            if (color != 0)
            {
                double b0 = 0, b1 = 0, b2 = 0;
                for (int p = loop ? 0 : 1; p < 2; p++)
                    for (int i = 0; i < n; i++)
                    {
                        double w = o[i], y;
                        if (color == 1) { b0 = 0.99765 * b0 + w * 0.0990460; b1 = 0.96300 * b1 + w * 0.2965164; b2 = 0.57000 * b2 + w * 1.0526913; y = b0 + b1 + b2 + w * 0.1848; }
                        else { b0 = 0.9965 * b0 + w * 0.05; y = b0; }
                        if (p == 1) o[i] = (float)y;
                    }
            }
            double sq = 0; for (int i = 0; i < n; i++) sq += (double)o[i] * o[i];
            float g = (float)(0.25 / Math.Sqrt(sq / n + 1e-20)); for (int i = 0; i < n; i++) o[i] *= g;
            return o;
        }
    }
}

namespace AudioGen
{
    public static partial class G
    {
        // ---------- mono buffer helpers (extension methods so recipes read as chains; all work in place) ----------
        public static float[] Gain(this float[] x, double g) { for (int i = 0; i < x.Length; i++) x[i] *= (float)g; return x; }
        public static double Peak(float[] x) { double p = 0; for (int i = 0; i < x.Length; i++) { double a = Math.Abs(x[i]); if (a > p) p = a; } return p; }
        public static float[] Nrm(this float[] x, double peak = 1) { double p = Peak(x); if (p > 1e-9) x.Gain(peak / p); return x; }
        /// <summary>Short attack ramp followed by an exponential decay (time constant tau).</summary>
        public static float[] Dec(this float[] x, double tau, double atk = 0.002)
        {
            int na = Math.Max(1, S(atk)); double d = Math.Exp(-1.0 / (tau * SR)), e = 1;
            for (int i = 0; i < x.Length; i++) { x[i] *= (float)(e * (i < na ? Cos01((double)i / na) : 1)); e *= d; }
            return x;
        }
        /// <summary>Raised-cosine fade in (atk seconds) and fade out (rel seconds).</summary>
        public static float[] Win(this float[] x, double atk, double rel)
        {
            int n = x.Length, na = Math.Max(1, S(atk)), nr = Math.Max(1, S(rel));
            for (int i = 0; i < na && i < n; i++) x[i] *= (float)Cos01((double)i / na);
            for (int i = 0; i < nr && i < n; i++) x[n - 1 - i] *= (float)Cos01((double)i / nr);
            return x;
        }
        /// <summary>Multiply by an arbitrary envelope e(t seconds).</summary>
        public static float[] Env(this float[] x, Func<double, double> e) { for (int i = 0; i < x.Length; i++) x[i] *= (float)e((double)i / SR); return x; }
        public static float[] Flip(this float[] x) { Array.Reverse(x); return x; }
        /// <summary>Mix src into dst at time t. src is treated as peak-normalised, so g is the layer's peak level.</summary>
        public static float[] At(this float[] d, float[] s, double t, double g)
        {
            double p = Peak(s); if (p < 1e-9) return d;
            float k = (float)(g / p); int st = S(t);
            for (int i = 0; i < s.Length; i++) { int j = st + i; if (j >= 0 && j < d.Length) d[j] += s[i] * k; }
            return d;
        }
        /// <summary>SVF filter. mode: 0 LP, 1 HP, 2 BP. Cutoff comes from fc(sampleIndex), refreshed every 16 samples.
        /// loop = run one discarded pre-roll pass first, so a periodic input gives an exactly periodic (seamless) output.</summary>
        public static float[] FiltF(this float[] x, int mode, Func<int, double> fc, double q = 0.7071, bool loop = false)
        {
            var f = new Svf();
            for (int p = loop ? 0 : 1; p < 2; p++)
                for (int i = 0; i < x.Length; i++)
                {
                    if ((i & 15) == 0) f.Set(fc(i), q);
                    f.Tick(x[i]);
                    if (p == 1) x[i] = (float)(mode == 0 ? f.Lp : mode == 1 ? f.Hp : f.Bp);
                }
            return x;
        }
        /// <summary>Filter with an exponential cutoff sweep f0 -> f1 across the buffer.</summary>
        public static float[] Filt(this float[] x, int mode, double f0, double f1, double q = 0.7071, bool loop = false)
        {
            int n = x.Length; double r = f1 / f0;
            return x.FiltF(mode, i => f0 * Math.Pow(r, (double)i / n), q, loop);
        }
        public static float[] Lp(this float[] x, double fc, double q = 0.7071, bool loop = false) { return x.FiltF(0, i => fc, q, loop); }
        public static float[] Hp(this float[] x, double fc, double q = 0.7071, bool loop = false) { return x.FiltF(1, i => fc, q, loop); }
        public static float[] Bp(this float[] x, double fc, double q = 1, bool loop = false) { return x.FiltF(2, i => fc, q, loop); }
        /// <summary>24 dB/oct Butterworth low-pass.</summary>
        public static float[] Lp4(this float[] x, double fc, bool loop = false) { return x.Lp(fc, 0.5412, loop).Lp(fc, 1.3066, loop); }
        /// <summary>Bitcrusher + sample-rate reducer (glitch sounds only).</summary>
        public static float[] Crush(this float[] x, double bits, int hold)
        {
            double q = Math.Pow(2, bits - 1); float h = 0;
            for (int i = 0; i < x.Length; i++) { if (i % hold == 0) h = (float)(Math.Round(x[i] * q) / q); x[i] = h; }
            return x;
        }
        /// <summary>Mono reverb for one-shots (returns a new buffer: dry + wet).</summary>
        public static float[] Reverb(this float[] x, double rt60, double wet, double damp = 0.4)
        {
            var v = new Verb(rt60, damp, 1.0, 7000); var o = new float[x.Length]; var o2 = new float[x.Length];
            v.Run(x, x, o, o2, wet, 1); return o;
        }
        public static double SoftLim(double x, double thr, double ceil)
        {
            double a = Math.Abs(x); if (a <= thr) return x;
            double y = thr + (ceil - thr) * Math.Tanh((a - thr) / (ceil - thr)); return x < 0 ? -y : y;
        }

        // ---------- stereo / loop helpers (everything here wraps around the loop point) ----------
        /// <summary>Add a mono note into a loop buffer at time t0 with equal-power pan (-1..1); the note wraps past the loop end.</summary>
        public static void Put(St d, float[] s, double t0, double gain = 1, double pan = 0)
        {
            int n = d.N, j = ((S(t0) % n) + n) % n; double a = (pan + 1) * Math.PI / 4;
            float gl = (float)(gain * Math.Cos(a)), gr = (float)(gain * Math.Sin(a)); float[] L = d.L, R = d.R;
            for (int i = 0; i < s.Length; i++) { L[j] += s[i] * gl; R[j] += s[i] * gr; if (++j >= n) j = 0; }
        }
        public static void Mix(St d, St s, double g) { for (int i = 0; i < d.N; i++) { d.L[i] += (float)(s.L[i] * g); d.R[i] += (float)(s.R[i] * g); } }
        public static void Each(St s, Func<float[], float[]> f) { f(s.L); f(s.R); }
        public static double Rms(St s) { double q = 0; for (int i = 0; i < s.N; i++) q += (double)s.L[i] * s.L[i] + (double)s.R[i] * s.R[i]; return Math.Sqrt(q / (2.0 * s.N)); }
        public static St SetRms(St s, double rms) { double g = rms / (Rms(s) + 1e-20); s.L.Gain(g); s.R.Gain(g); return s; }
        /// <summary>Periodic stereo noise bed (independent L/R) at RMS 0.25.</summary>
        public static St NoiseSt(double len, ulong seed, int color)
        {
            var s = new St(S(len)); s.L = Noise(len, seed, color, true); s.R = Noise(len, seed + 1000, color, true); return s;
        }
        /// <summary>Loop-safe stereo reverb: one discarded pre-roll pass, so the tail of the loop end is already ringing at the loop start.</summary>
        public static void StereoVerb(St x, double rt60, double wet, double dry = 1, double damp = 0.35, double size = 1, double inCut = 6000)
        {
            var v = new Verb(rt60, damp, size, inCut);
            v.Run(x.L, x.R, null, null, 0, 0); v.Run(x.L, x.R, x.L, x.R, wet, dry);
        }
        /// <summary>Loop-safe ping-pong feedback delay with a low-pass in the feedback path.</summary>
        public static void Echo(St x, double tL, double tR, double fb, double wet, double lpCut = 3000)
        {
            int nL = S(tL), nR = S(tR), il = 0, ir = 0; var bl = new float[nL]; var br = new float[nR];
            double sl = 0, sr = 0, a = 1 - Math.Exp(-TAU * lpCut / SR);
            for (int p = 0; p < 2; p++)
                for (int i = 0; i < x.N; i++)
                {
                    double dl = bl[il], dr = br[ir]; sl += a * (dl - sl); sr += a * (dr - sr);
                    bl[il] = (float)(x.L[i] + sr * fb); br[ir] = (float)(x.R[i] + sl * fb);
                    if (++il >= nL) il = 0; if (++ir >= nR) ir = 0;
                    if (p == 1) { x.L[i] += (float)(dl * wet); x.R[i] += (float)(dr * wet); }
                }
        }
        /// <summary>Detuned 3-voice stereo pad note (L / C / R). qT &gt; 0 quantises pitch to the loop length for endless notes.</summary>
        public static void Pad(St d, double t0, double f, double dur, double atk, double rel, double gain, double bright = 0.5, double det = 3, double width = 0.8, double qT = 0)
        {
            double[] parts = { 1, 1, 2, 0.22 * bright, 3, 0.10 * bright, 4, 0.04 * bright };
            for (int v = -1; v <= 1; v++)
            {
                double fv = f * Math.Pow(2, v * det / 1200.0); if (qT > 0) fv = Qz(fv, qT);
                Put(d, Add(fv, dur, atk, rel, parts, 0.9 + v * 1.1 + f * 0.01), t0, gain * (v == 0 ? 0.8 : 0.6), v * width);
            }
        }

        // ---------- manifest ----------
        const string MANIFEST =
            "mus_facility:48 mus_home:48 mus_shore:64 mus_shore_clear:64 mus_mirror:48 mus_release:40 mus_clean:40 mus_exit:64 mus_glitch:12 " +
            "amb_facility:20 amb_kitchen:24 amb_ocean:32 amb_wind:24 " +
            "ui_hover:0.04 ui_click:0.08 ui_back:0.10 ui_confirm:0.35 ui_deny:0.30 ui_open:0.25 ui_close:0.20 ui_toggle:0.07 ui_slider:0.03 " +
            "blip_clarity:0.05 blip_warm:0.06 blip_double:0.06 blip_system:0.03 " +
            "pickup:0.18 putdown:0.16 give:0.45 focus_in:0.5 focus_out:0.4 door_open:1.1 door_close:0.9 " +
            "step_hard_1:0.12 step_hard_2:0.12 step_hard_3:0.12 step_hard_4:0.12 step_wood_1:0.13 step_wood_2:0.13 step_wood_3:0.13 step_wood_4:0.13 " +
            "step_sand_1:0.20 step_sand_2:0.20 step_sand_3:0.20 step_sand_4:0.20 " +
            "tile_grab:0.08 tile_drop:0.10 tile_slide:0.12 link_mend:0.5 timer_tick:0.03 timer_warn:0.25 autofix_scan:1.6 fragment_delete:0.6 fragment_lock:0.4 " +
            "memory_kept:3.5 memory_lost:3.5 standing_down:0.9 correction:1.3 match_correct:0.7 reveal_warm:2.0 " +
            "wave_wash:4.5 word_place:0.12 word_remove:0.10 line_held:1.4 line_lost:1.2 " +
            "pad_step:0.5 pad_charge:1.0 buzz_incorrect:0.55 ding_correct:0.6 mirror_crack:0.7 mirror_shatter:2.4 double_fade:1.6 " +
            "boot_chime:2.8 wake_swell:3.5 transition_whoosh:1.6 gate_open:3.2 exit_reveal:3.0 " +
            "glitch_1:0.15 glitch_2:0.30 glitch_3:0.22 glitch_4:0.35 crash:2.8";
        public static readonly List<KeyValuePair<string, double>> Files = ParseManifest();
        static List<KeyValuePair<string, double>> ParseManifest()
        {
            var l = new List<KeyValuePair<string, double>>();
            foreach (var e in MANIFEST.Split(' ')) { var p = e.Split(':'); l.Add(new KeyValuePair<string, double>(p[0], double.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture))); }
            return l;
        }
        public static double Dur(string name) { foreach (var f in Files) if (f.Key == name) return f.Value; throw new Exception("not in manifest: " + name); }
        public static bool IsLoop(string n) { return n.StartsWith("mus_") || n.StartsWith("amb_"); }

        // ---------- output ----------
        public static string OutDir, TmpDir;
        static ulong Hash(string s) { ulong h = 14695981039346656037UL; foreach (char c in s) { h ^= c; h *= 1099511628211UL; } return h; }

        /// <summary>16-bit PCM WAV, built fully in memory, written to a temp file outside Assets/, then moved into place in one step.</summary>
        static void Save(string name, float[][] ch, bool dither)
        {
            int n = ch[0].Length, nc = ch.Length, dlen = n * nc * 2; var ms = new MemoryStream(44 + dlen); var w = new BinaryWriter(ms);
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + dlen); w.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16);
            w.Write((short)1); w.Write((short)nc); w.Write(SR); w.Write(SR * nc * 2); w.Write((short)(nc * 2)); w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data")); w.Write(dlen);
            var r = new Rng(Hash(name));
            for (int i = 0; i < n; i++)
                for (int c = 0; c < nc; c++)
                {
                    double v = ch[c][i] * 32767.0; if (dither) v += r.U() - r.U();      // TPDF, +-1 LSB
                    int s = (int)Math.Round(v); if (s > 32767) s = 32767; else if (s < -32768) s = -32768;
                    w.Write((short)s);
                }
            w.Flush();
            string tmp = Path.Combine(TmpDir, name + ".wav.tmp"), dst = Path.Combine(OutDir, name + ".wav");
            File.WriteAllBytes(tmp, ms.ToArray());
            if (File.Exists(dst)) File.Replace(tmp, dst, null); else File.Move(tmp, dst);
        }

        /// <summary>Master a loop: remove DC, static gain so peak &lt;= peakDb and RMS lands in [rmsLo, rmsHi] dBFS, memoryless soft limiter
        /// only if the RMS lift needs it (static + memoryless = stays periodic), TPDF dither. Returns the gain used.</summary>
        public static double Loop(string name, St b, double rmsLo = -20, double rmsHi = -17, double peakDb = -3, double gain = 0)
        {
            int n = S(Dur(name)); if (b.N != n) throw new Exception(name + ": wrong length " + b.N + " vs " + n);
            var chs = new[] { b.L, b.R }; double pk = 0, sq = 0;
            foreach (var ch in chs)
            {
                double m = 0; for (int i = 0; i < n; i++) m += ch[i]; m /= n;
                for (int i = 0; i < n; i++) { ch[i] -= (float)m; double a = Math.Abs(ch[i]); if (a > pk) pk = a; sq += (double)ch[i] * ch[i]; }
            }
            double rms = Math.Sqrt(sq / (2.0 * n)), ceil = Db(peakDb), g = ceil / pk, r = ToDb(rms * g);
            if (r > rmsHi) g *= Db(rmsHi - r); else if (r < rmsLo) g *= Db(rmsLo - r);
            if (gain > 0) g = gain;
            bool lim = pk * g > ceil; double thr = ceil * 0.55;
            foreach (var ch in chs) for (int i = 0; i < n; i++) ch[i] = (float)(lim ? SoftLim(ch[i] * g, thr, ceil) : ch[i] * g);
            Save(name, chs, true);
            Console.WriteLine("  wrote " + name + (lim ? "  (soft-limited)" : ""));
            return g;
        }

        /// <summary>Master a one-shot: exact manifest length, DC removed, 2 ms fade-in, fade-out to true zero, peak-normalised, no dither.</summary>
        public static void Sfx(string name, float[] x, double peakDb = -3)
        {
            int n = S(Dur(name)); var o = new float[n]; Array.Copy(x, o, Math.Min(n, x.Length));
            int fi = S(0.002), fo = (int)Clamp(n / 5, S(0.004), S(0.05)); var w = new double[n]; double sw = 0, sxw = 0, pk = 0;
            for (int i = 0; i < n; i++)
            {
                w[i] = (i < fi ? Cos01((double)i / fi) : 1) * (n - 1 - i < fo ? Cos01((double)(n - 1 - i) / fo) : 1);
                sw += w[i]; sxw += o[i] * w[i];
            }
            double m = sxw / sw;
            for (int i = 0; i < n; i++) { o[i] = (float)((o[i] - m) * w[i]); double a = Math.Abs(o[i]); if (a > pk) pk = a; }
            o.Gain(Db(peakDb) / (pk + 1e-20)); o[0] = 0; o[n - 1] = 0;
            Save(name, new[] { o }, false);
        }
    }
}

namespace AudioGen
{
    public static partial class G
    {
        // ---------- entry point ----------
        static string SrcPath([CallerFilePath] string p = "") { return p; }
        static string Fm(double v, string f) { return v.ToString(f, System.Globalization.CultureInfo.InvariantCulture); }

        public static int Main(string[] a)
        {
            try { return Run(a); }
            catch (Exception e) { Console.Error.WriteLine("ERROR: " + e); return 2; }
        }

        static int Run(string[] a)
        {
            string only = null, outArg = null; bool verifyOnly = false, analyze = false;
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] == "--verify") verifyOnly = true;
                else if (a[i] == "--analyze") analyze = true;
                else if (a[i] == "--only" && i + 1 < a.Length) only = a[++i];
                else if (a[i] == "--out" && i + 1 < a.Length) outArg = a[++i];
            }
            if (outArg != null)
            {
                OutDir = Path.GetFullPath(outArg);
                TmpDir = Path.Combine(Path.GetDirectoryName(OutDir.TrimEnd('\\', '/')), ".audiogen_tmp");
            }
            else
            {
                // Project root = two levels above this source file (Tools/AudioGen/AudioGen.cs); fall back to walking up from the current directory.
                string root = null, src = SrcPath();
                if (!string.IsNullOrEmpty(src) && File.Exists(src)) root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(src), "..", ".."));
                if (root == null || !Directory.Exists(Path.Combine(root, "Assets")))
                {
                    root = null;
                    for (var d = new DirectoryInfo(Directory.GetCurrentDirectory()); d != null; d = d.Parent)
                        if (Directory.Exists(Path.Combine(d.FullName, "Assets")) && Directory.Exists(Path.Combine(d.FullName, "ProjectSettings"))) { root = d.FullName; break; }
                }
                if (root == null) throw new Exception("Unity project root not found; pass --out <dir>.");
                OutDir = Path.Combine(root, "Assets", "Resources", "Audio");
                // Temp files never live under Assets/: system temp when it is on the same volume (so the final move is a rename), else next to this tool.
                string sysTmp = Path.Combine(Path.GetTempPath(), "CleanInstallAudioGen");
                TmpDir = string.Equals(Path.GetPathRoot(sysTmp), Path.GetPathRoot(OutDir), StringComparison.OrdinalIgnoreCase) ? sysTmp : Path.Combine(root, "Tools", "AudioGen", ".tmp");
            }
            Console.WriteLine("Output: " + OutDir);
            if (analyze) return Analyze(only);
            if (!verifyOnly)
            {
                Directory.CreateDirectory(OutDir); Directory.CreateDirectory(TmpDir);
                var jobs = new List<KeyValuePair<string, Action>>(LoopJobs());
                foreach (var kv in SfxJobs())
                {
                    string name = kv.Key; Func<float[]> fn = kv.Value;
                    jobs.Add(new KeyValuePair<string, Action>(name, () => Sfx(name, fn(), SfxPeak(name))));
                }
                var sel = jobs.Where(j => only == null || j.Key.Contains(only) || only.Contains(j.Key)).ToList();
                var sw = Stopwatch.StartNew();
                Parallel.ForEach(sel, new ParallelOptions { MaxDegreeOfParallelism = 4 }, j => j.Value());
                Console.WriteLine("Generated " + sel.Count + " job(s) in " + Fm(sw.ElapsedMilliseconds / 1000.0, "0.0") + " s");
                try { Directory.Delete(TmpDir, true); } catch (Exception) { }
            }
            return Verify(only);
        }

        /// <summary>Read a 16-bit PCM WAV written by Save(). Returns channels as doubles in -1..1.</summary>
        static double[][] ReadWav(string path, out int sr, out int bits, out bool sizeOk)
        {
            byte[] by = File.ReadAllBytes(path);
            int nc = BitConverter.ToInt16(by, 22), dlen = BitConverter.ToInt32(by, 40), n = dlen / (2 * nc);
            sr = BitConverter.ToInt32(by, 24); bits = BitConverter.ToInt16(by, 34); sizeOk = by.Length == 44 + dlen;
            var ch = new double[nc][];
            for (int c = 0; c < nc; c++) { ch[c] = new double[n]; for (int i = 0; i < n; i++) ch[c][i] = BitConverter.ToInt16(by, 44 + (i * nc + c) * 2) / 32768.0; }
            return ch;
        }

        // ---------- verification: read every WAV back from disk ----------
        static int Verify(string only)
        {
            int bad = 0, shown = 0; var counts = new Dictionary<string, int>();
            Console.WriteLine();
            Console.WriteLine("name                ch  dur(s)   peak    rms     dc       loops, per channel: step = |last-first| / largest step within 50 ms of the seam; kink = 2nd difference across the seam / largest nearby; rms of first/last 50 ms");
            foreach (var f in Files)
            {
                string name = f.Key; if (only != null && !(name.Contains(only) || only.Contains(name))) continue;
                string p = Path.Combine(OutDir, name + ".wav"); shown++;
                if (!File.Exists(p)) { Console.WriteLine(name.PadRight(20) + "MISSING"); bad++; continue; }
                int sr, bits; bool sizeOk; double[][] ch = ReadWav(p, out sr, out bits, out sizeOk);
                int nc = ch.Length, n = ch[0].Length; double pk = 0, sq = 0, dc = 0;
                for (int c = 0; c < nc; c++)
                {
                    double m = 0;
                    for (int i = 0; i < n; i++) { double v = ch[c][i]; m += v; sq += v * v; if (Math.Abs(v) > pk) pk = Math.Abs(v); }
                    m /= n; if (Math.Abs(m) > Math.Abs(dc)) dc = m;
                }
                double pkDb = ToDb(pk), rmsDb = ToDb(Math.Sqrt(sq / ((double)n * nc))); bool loop = IsLoop(name);
                var flags = new List<string>(); string extra = "";
                if (sr != SR || bits != 16 || !sizeOk) flags.Add("FORMAT");
                if (nc != (loop ? 2 : 1)) flags.Add("CHANNELS");
                if (pkDb > -0.5) flags.Add("CLIP");
                if (rmsDb < -60) flags.Add("SILENT");
                if (Math.Abs(dc) > 0.002) flags.Add("DC");
                counts[name] = n;
                if (loop)
                {
                    if (n != S(f.Value)) flags.Add("LENGTH");
                    int w = S(0.05); bool ok = true; var sb = new StringBuilder();
                    for (int c = 0; c < nc; c++)
                    {
                        double[] x = ch[c]; double loc = 0, loc2 = 0, ea = 0, eb = 0;
                        for (int i = 1; i < n; i++) { if (i >= w && i < n - w) continue; double d = Math.Abs(x[i] - x[i - 1]); if (d > loc) loc = d; }
                        for (int i = 2; i < n; i++) { if (i >= w && i < n - w) continue; double d = Math.Abs(x[i] - 2 * x[i - 1] + x[i - 2]); if (d > loc2) loc2 = d; }
                        double seam = Math.Abs(x[0] - x[n - 1]);
                        double s2 = Math.Max(Math.Abs(x[0] - 2 * x[n - 1] + x[n - 2]), Math.Abs(x[1] - 2 * x[0] + x[n - 1]));
                        for (int i = 0; i < w; i++) { ea += x[i] * x[i]; eb += x[n - 1 - i] * x[n - 1 - i]; }
                        // The wrap-around step and curvature must not exceed what already occurs in the 50 ms on either side of the seam.
                        if (seam > loc || s2 > loc2) ok = false;
                        sb.Append((c == 0 ? " L " : "  R ") + "step " + Fm(seam, "0.0000") + "/" + Fm(loc, "0.0000") + " kink " + Fm(s2, "0.0000") + "/" + Fm(loc2, "0.0000")
                            + " rms " + Fm(ToDb(Math.Sqrt(ea / w)), "0") + "/" + Fm(ToDb(Math.Sqrt(eb / w)), "0") + "dB");
                    }
                    extra = sb.ToString();
                    if (!ok) flags.Add("SEAM");
                }
                else
                {
                    if (Math.Abs(n - f.Value * SR) > 0.005 * SR) flags.Add("LENGTH");
                    if (ch[0][n - 1] != 0) flags.Add("END-NOT-ZERO");
                    int lead = 0; while (lead < n && ch[0][lead] == 0) lead++;
                    if (lead > S(0.003)) flags.Add("LEADING-SILENCE");
                }
                if (flags.Count > 0) bad++;
                Console.WriteLine(name.PadRight(20) + nc + "  " + Fm((double)n / SR, "0.0000").PadLeft(7) + "  " + Fm(pkDb, "0.0").PadLeft(5) + "  " + Fm(rmsDb, "0.0").PadLeft(5)
                    + "  " + Fm(dc, "0.00000").PadLeft(8) + " " + extra + (flags.Count > 0 ? "   <-- " + string.Join(",", flags) : ""));
            }
            var expected = new HashSet<string>(Files.Select(x => x.Key));
            var present = Directory.Exists(OutDir) ? Directory.GetFiles(OutDir, "*.wav").Select(x => Path.GetFileNameWithoutExtension(x)).ToList() : new List<string>();
            var unexpected = present.Where(x => !expected.Contains(x)).ToList(); var missing = expected.Where(x => !present.Contains(x)).ToList();
            Console.WriteLine();
            Console.WriteLine("WAV files on disk: " + present.Count + "   manifest: " + Files.Count + "   missing: " + missing.Count + "   unexpected: " + unexpected.Count
                + (missing.Count > 0 ? "   missing=" + string.Join(",", missing) : "") + (unexpected.Count > 0 ? "   unexpected=" + string.Join(",", unexpected) : ""));
            if (counts.ContainsKey("mus_shore") && counts.ContainsKey("mus_shore_clear"))
            {
                bool same = counts["mus_shore"] == counts["mus_shore_clear"]; if (!same) bad++;
                Console.WriteLine("mus_shore / mus_shore_clear sample counts: " + counts["mus_shore"] + " / " + counts["mus_shore_clear"] + (same ? "  (identical)" : "  <-- MISMATCH"));
            }
            if (only == null && (missing.Count > 0 || unexpected.Count > 0)) bad++;
            Console.WriteLine(bad == 0 ? "VERIFY OK (" + shown + " files checked)" : "VERIFY FAILED: " + bad + " problem(s)");
            return bad == 0 ? 0 : 1;
        }

        // ---------- optional: --analyze prints the spectral balance and level contour of each file (nobody can listen, so measure) ----------
        static void Fft(double[] re, double[] im)
        {
            int n = re.Length;
            for (int i = 1, j = 0; i < n; i++)
            {
                int bit = n >> 1; for (; (j & bit) != 0; bit >>= 1) j ^= bit; j ^= bit;
                if (i < j) { double t = re[i]; re[i] = re[j]; re[j] = t; t = im[i]; im[i] = im[j]; im[j] = t; }
            }
            for (int len = 2; len <= n; len <<= 1)
            {
                double ang = -TAU / len, wr = Math.Cos(ang), wi = Math.Sin(ang);
                for (int i = 0; i < n; i += len)
                {
                    double cr = 1, ci = 0;
                    for (int k = 0; k < len / 2; k++)
                    {
                        int a = i + k, b = a + len / 2; double xr = re[b] * cr - im[b] * ci, xi = re[b] * ci + im[b] * cr;
                        re[b] = re[a] - xr; im[b] = im[a] - xi; re[a] += xr; im[a] += xi;
                        double t = cr * wr - ci * wi; ci = cr * wi + ci * wr; cr = t;
                    }
                }
            }
        }

        static int Analyze(string only)
        {
            double[] edges = { 0, 60, 250, 1000, 4000, 8000, 22051 };
            Console.WriteLine("name                 crest | band energy dB re total: <60  60-250  250-1k  1k-4k  4k-8k  >8k | level contour (rms dB in 12 equal slices)");
            foreach (var f in Files)
            {
                string name = f.Key; if (only != null && !(name.Contains(only) || only.Contains(name))) continue;
                string p = Path.Combine(OutDir, name + ".wav"); if (!File.Exists(p)) continue;
                int sr, bits; bool sizeOk; double[][] ch = ReadWav(p, out sr, out bits, out sizeOk); int n = ch[0].Length, N = 4096;
                var x = new double[n]; double pk = 0, sq = 0;
                for (int i = 0; i < n; i++) { double v = 0; foreach (var c in ch) { v += c[i]; if (Math.Abs(c[i]) > pk) pk = Math.Abs(c[i]); sq += c[i] * c[i]; } x[i] = v / ch.Length; }
                var band = new double[6]; double tot = 1e-30;
                for (int st = 0; st == 0 || st + N <= n; st += N / 2)
                {
                    var re = new double[N]; var im = new double[N];
                    for (int i = 0; i < N && st + i < n; i++) re[i] = x[st + i] * (0.5 - 0.5 * Math.Cos(TAU * i / N));
                    Fft(re, im);
                    for (int k = 1; k < N / 2; k++) { double fr = (double)k * SR / N, e = re[k] * re[k] + im[k] * im[k]; tot += e; for (int b = 0; b < 6; b++) if (fr >= edges[b] && fr < edges[b + 1]) band[b] += e; }
                }
                var sb = new StringBuilder(name.PadRight(20) + Fm(ToDb(pk) - ToDb(Math.Sqrt(sq / ((double)n * ch.Length))), "0.0").PadLeft(6) + " |");
                for (int b = 0; b < 6; b++) sb.Append(Fm(10 * Math.Log10(band[b] / tot + 1e-12), "0").PadLeft(6));
                sb.Append(" |");
                for (int s = 0; s < 12; s++) { double e = 0; int a = (int)((long)n * s / 12), b2 = (int)((long)n * (s + 1) / 12); for (int i = a; i < b2; i++) e += x[i] * x[i]; sb.Append(Fm(ToDb(Math.Sqrt(e / Math.Max(1, b2 - a))), "0").PadLeft(5)); }
                Console.WriteLine(sb.ToString());
            }
            return 0;
        }
    }
}

namespace AudioGen
{
    // ===================== MUSIC LOOPS (1/2): facility, home, exit =====================
    // Seamless by construction: every event is an enveloped note added with wrap-around (Put), every endless oscillator / LFO
    // completes a whole number of cycles per loop, and every filter / delay / reverb is pre-rolled over one full period.
    public static partial class G
    {
        static List<KeyValuePair<string, Action>> LoopJobs()
        {
            var l = new List<KeyValuePair<string, Action>>();
            Action<string, Action> add = (n, f) => l.Add(new KeyValuePair<string, Action>(n, f));
            add("mus_facility", MusFacility); add("mus_home", MusHome); add("mus_shore", MusShore); add("mus_mirror", MusMirror);
            add("mus_release", MusRelease); add("mus_clean", MusClean); add("mus_exit", MusExit); add("mus_glitch", MusGlitch);
            add("amb_facility", AmbFacility); add("amb_kitchen", AmbKitchen); add("amb_ocean", AmbOcean); add("amb_wind", AmbWind);
            return l;
        }

        // 1. mus_facility - 48 s. Fmaj9 | Dm9 | Bbmaj9 | Csus2, 12 s each. Slow detuned pad, sparse glass bells, a breath of air. No drums.
        static void MusFacility()
        {
            double T = 48; int n = S(T); var pad = new St(n); var bell = new St(n);
            string[] chords = { "F3 A3 C4 E4 G4", "F3 A3 C4 E4", "F3 A3 C4 D4", "G3 C4 D4 G4" };
            string[] highs = { "C5 G5", "C5 E5", "D5 A5", "D5 G5" }, roots = { "F2", "D2", "Bb1", "C2" };
            for (int c = 0; c < 4; c++)
            {
                double t0 = c * 12;
                foreach (var nn in chords[c].Split(' ')) Pad(pad, t0 - 1.5, F(nn), 12, 4.5, 5.5, 0.15, 0.5, 3, 0.8);
                foreach (var nn in highs[c].Split(' ')) Pad(pad, t0 - 0.5, F(nn), 11, 5.0, 6.0, 0.035, 0.15, 4, 1.0);
                Put(pad, Add(F(roots[c]), 12, 3.5, 4.5, new double[] { 1, 1, 2, 0.30, 3, 0.08 }), t0 - 1.0, 0.30, 0);
            }
            // sparse F-major-pentatonic glass bells: "time decay note"
            var rng = new Rng(101); int k = 0;
            foreach (var b in Seq("1.5 1.7 C6, 4.0 1.6 A5, 7.5 1.8 G5, 9.25 1.5 D6, 13.5 1.7 A5, 16.0 1.9 F5, 19.5 1.6 C6, 21.25 1.5 D6, " +
                                  "25.5 1.6 D6, 28.0 1.7 C6, 31.0 1.8 A5, 33.5 1.4 F6, 37.5 1.8 G5, 40.0 1.6 D6, 43.0 1.7 C6, 45.5 1.4 G6"))
                Put(bell, Glass(Hz(b[2]), b[1], 0.7, 0.006), b[0], 0.11 * rng.R(0.8, 1.0), (k++ % 2 == 0 ? -1 : 1) * rng.R(0.2, 0.6));
            Echo(bell, 0.75, 1.0, 0.33, 0.35, 2500);
            StereoVerb(bell, 6.0, 0.9, 1, 0.30, 1.2);
            StereoVerb(pad, 4.0, 0.35, 1, 0.45, 1.1);
            var air = NoiseSt(T, 11, 1); Each(air, c => c.Hp(500, 0.7071, true).Lp(2600, 0.7071, true));
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SR;                                         // one slow "breath" per chord
                air.L[i] *= (float)(0.6 + 0.4 * Math.Sin(TAU * t / 12 - 1.2)); air.R[i] *= (float)(0.6 + 0.4 * Math.Sin(TAU * t / 12 - 2.0));
            }
            var mix = new St(n); Mix(mix, pad, 1); Mix(mix, bell, 1); Mix(mix, SetRms(air, 1), Rms(pad) * Db(-30));
            Loop("mus_facility", mix);
        }

        // Home / Exit share the progression Ebmaj7 | Cm7 | Abmaj7 | Bb9sus and the hummed Eb-major-pentatonic melody ("beat length note").
        static readonly string[] HOME_A = { "G3 Bb3 D4 F4", "G3 Bb3 C4 Eb4", "Ab3 C4 Eb4 G4", "Ab3 C4 Eb4 F4" };
        static readonly string[] HOME_B = { "Bb3 D4 Eb4 G4", "Bb3 C4 Eb4 G4", "G3 Bb3 C4 Eb4", "F3 Ab3 C4 Eb4" };
        static readonly string[] HOME_ROOTS = { "Eb2", "C2", "Ab1", "Bb1" };
        const string HOME_MEL =
            "1 2 G4, 3 1 Bb4, 4 3 C5, 8 1.5 Bb4, 9.5 1.5 G4, 12 3 F4, " +
            "17 1 G4, 18 1 Bb4, 19 1 C5, 20 2.5 Eb5, 22.5 1 C5, 24 3 Bb4, 28 1.5 G4, 29.5 2 F4, " +
            "32 2 Eb4, 34 1 F4, 35 4 G4, 40 2 C5, 42 1 Bb4, 43 1 G4, 44 3.5 Bb4, " +
            "49 1 Bb4, 50 1 C5, 51 1 Eb5, 52 2 C5, 54 1.5 Bb4, 56 2 G4, 58 1.5 Eb4, 60 1 Bb4, 61 1 G4, 62 1.5 F4";

        /// <summary>E-piano note as a slightly detuned left/right pair (slow chorus).</summary>
        static void Ep(St d, double t, double f, double dur, double vel, double gain)
        {
            Put(d, EPiano(f * 0.9990, dur, vel), t, gain, -0.35); Put(d, EPiano(f * 1.0010, dur, vel), t + 0.004, gain, 0.35);
        }
        static float[] BassNote(double f, double dur) { return Add(f, dur, 0.012, 0.09, new double[] { 1, 1, 2, 0.28, 3, 0.07 }); }
        static float[] Shaker(Rng r) { return Noise(0.09, (ulong)r.I(1, 100000)).Bp(r.R(4600, 5600), 1.3).Dec(0.02, 0.005).Nrm(1); }

        // 2. mus_home - 48 s = 16 bars at 80 BPM. "Sunday kitchen radio": FM e-piano, sine bass, hummed melody, swung shaker, warm hiss, 9 kHz band-limit.
        static void MusHome()
        {
            double T = 48, bt = 0.75, sw = 0.58; int n = S(T);
            var ep = new St(n); var bass = new St(n); var hum = new St(n); var shk = new St(n); var rng = new Rng(202);
            for (int bar = 0; bar < 16; bar++)
            {
                int c = bar % 4, pass = bar / 4; double t0 = bar * 4 * bt; bool last = bar == 15;
                string[] v = ((pass % 2 == 0) ? HOME_A : HOME_B)[c].Split(' ');
                for (int i = 0; i < v.Length; i++)                                 // comping: a slightly different pattern on each 4-bar pass
                {
                    double f = F(v[i]), hv = rng.R(0.85, 1.0), roll = pass == 2 ? i * 0.035 : i * 0.006;
                    Ep(ep, t0 + roll + rng.R(0, 0.006), f, 2.3 * bt, 0.8 * hv, 0.11);
                    if ((pass == 0 || pass == 3) && !last) Ep(ep, t0 + (2 + sw) * bt + roll, f, 1.2 * bt, 0.55 * hv, 0.08);
                    if (pass == 1) { Ep(ep, t0 + (1 + sw) * bt, f, 0.8 * bt, 0.5 * hv, 0.07); Ep(ep, t0 + 3 * bt, f, 0.9 * bt, 0.6 * hv, 0.08); }
                }
                if (pass == 2) Ep(ep, t0 + (2 + sw) * bt, F(v[v.Length - 1]), 1.2 * bt, 0.6, 0.10);
                if (last) for (int i = 0; i < 4; i++) Ep(ep, t0 + (2 + (i / 2) + (i % 2) * sw) * bt, F(v[i]), 0.9 * bt, 0.6 + 0.05 * i, 0.10);   // rising turnaround
                double fb = F(HOME_ROOTS[c]);
                Put(bass, BassNote(fb, 1.5 * bt), t0, 0.20, 0);
                Put(bass, BassNote(fb, 1.0 * bt), t0 + 2 * bt, 0.16, 0);
                if (c == 3 && pass % 2 == 1) Put(bass, BassNote(F("D2"), 0.38 * bt), t0 + (3 + sw) * bt, 0.15, 0);     // leading tone back to Eb
                for (int b = 0; b < 4; b++)                                        // swung shaker, off-beats a little stronger
                {
                    Put(shk, Shaker(rng), t0 + b * bt + rng.R(-0.004, 0.004), 0.55 * rng.R(0.8, 1.0), 0.25);
                    Put(shk, Shaker(rng), t0 + (b + sw) * bt + rng.R(-0.004, 0.004), rng.R(0.8, 1.0), 0.25);
                }
            }
            foreach (var m in Seq(HOME_MEL)) Put(hum, Hum(Hz(m[2]), m[1] * bt * 0.96), m[0] * bt, 0.20, -0.1);
            var mix = new St(n); Mix(mix, ep, 1); Mix(mix, bass, 1); Mix(mix, hum, 1); Mix(mix, shk, 0.022);
            StereoVerb(mix, 0.9, 0.22, 1, 0.5, 0.8);                               // small warm room
            var hiss = NoiseSt(T, 21, 1); Each(hiss, c => c.Lp(4500, 0.7071, true));
            Mix(mix, SetRms(hiss, 1), Rms(mix) * Db(-33));
            Each(mix, c => c.Lp4(9000, true).Hp(45, 0.7071, true));                // small-radio band-limit
            Loop("mus_home", mix);
        }

        // 8. mus_exit - 64 s = 16 bars at 60 BPM. The Home progression, slower and fuller: pad + e-piano + hummed melody doubled an octave up + soft low pulse.
        static void MusExit()
        {
            double T = 64, bt = 1.0; int n = S(T);
            var mix = new St(n); var bus = new St(n); var rng = new Rng(303);
            for (int bar = 0; bar < 16; bar++)
            {
                int c = bar % 4, pass = bar / 4; double t0 = bar * 4 * bt, fr = F(HOME_ROOTS[c]); string[] v = HOME_A[c].Split(' ');
                foreach (var nn in v) Pad(bus, t0 - 0.6, F(nn), 4 * bt, 1.4, 2.2, 0.055, 0.6, 4, 0.9);
                Pad(bus, t0 - 0.6, fr * 2, 4 * bt, 1.4, 2.2, 0.07, 0.4, 3, 0.5);
                if (pass >= 2) Pad(bus, t0 - 0.3, F(v[3]) * 2, 4 * bt, 2.0, 2.4, 0.02, 0.2, 5, 1.0);
                for (int i = 0; i < v.Length; i++) Ep(bus, t0 + i * 0.07, F(v[i]), 3.2 * bt, 0.75 * rng.R(0.88, 1.0), 0.10);      // rolled chord on beat 1
                if (pass >= 1) { Ep(bus, t0 + 2 * bt, F(v[2]), 1.5, 0.55, 0.09); Ep(bus, t0 + 3 * bt, F(v[3]), 1.5, 0.55, 0.09); }  // fills grow each pass
                if (pass >= 2) { Ep(bus, t0 + 1.5 * bt, F(v[1]), 1.2, 0.45, 0.08); Ep(bus, t0 + 2.5 * bt, F(v[1]) * 2, 1.2, 0.45, 0.07); Ep(bus, t0 + 3.5 * bt, F(v[2]), 1.0, 0.45, 0.08); }
                if (bar == 15) Ep(bus, t0 + 3.5 * bt, F("Bb4"), 0.8, 0.6, 0.09);                                                    // leads back to bar 1
                for (int b = 0; b < 4; b++) Put(mix, Add(fr, 0.22, 0.02, 0.45, new double[] { 1, 1, 2, 0.25 }), t0 + b * bt, b == 0 ? 0.20 : 0.13, 0);
            }
            foreach (var m in Seq(HOME_MEL))
            {
                double f = Hz(m[2]), d = m[1] * bt * 0.97;
                Put(bus, Hum(f, d, 4.8, 12, 1500), m[0] * bt, 0.17, -0.2);
                Put(bus, Hum(f * 2, d, 4.8, 9, 2600), m[0] * bt + 0.012, 0.075, 0.25);                                             // octave-up double
            }
            StereoVerb(bus, 2.8, 0.30, 1, 0.4, 1.1);
            Mix(mix, bus, 1); Each(mix, c => c.Lp4(11000, true));
            Loop("mus_exit", mix);
        }
    }
}

namespace AudioGen
{
    // ===================== MUSIC LOOPS (2/2): shore (x2), mirror, release, clean, glitch =====================
    public static partial class G
    {
        static float[] ArpNote(double f)
        {
            int n = S(0.22); var o = new float[n]; double ph = 0, ph2 = 0, dt = f / SR;
            for (int i = 0; i < n; i++) { o[i] = (float)(0.7 * Wave(2, ph, dt) + 0.35 * Wave(3, ph2, dt / 2)); ph = Frac(ph + dt); ph2 = Frac(ph2 + dt / 2); }
            return o.Filt(0, 3200, 500, 1.6).Dec(0.07, 0.003).Win(0.001, 0.03);
        }
        /// <summary>"Choir" swell: three detuned stacks of sine harmonics plus a soft octave below, slow attack and release.</summary>
        static void ChoirNote(St d, double t0, double f, double dur, double gain)
        {
            double[] parts = { 1, 1, 2, 0.45, 3, 0.20, 4, 0.10, 5, 0.04 };
            for (int v = -1; v <= 1; v++)
            {
                double fv = f * Math.Pow(2, v * 7 / 1200.0);
                Put(d, Add(fv, dur, 1.4, 2.6, parts, 0.5 + v), t0, gain, v * 0.6);
                Put(d, Add(fv / 2, dur, 1.6, 2.6, SINE, 1.1 + v), t0, gain * 0.5, -v * 0.4);
            }
        }

        // 3 + 4. mus_shore / mus_shore_clear - 64 s = 32 bars at 120 BPM. ONE arrangement, rendered twice from the same stems:
        // muffled (everything below ~850 Hz) and clear (opened to 6 kHz, a little more arpeggio, a soft hat tick). Sample-aligned.
        static void MusShore()
        {
            double T = 64, bt = 0.5, s16 = 0.125; int n = S(T);
            var drone = new St(n); var kick = new St(n); var knock = new St(n); var arp = new St(n); var choir = new St(n); var hat = new St(n); var rng = new Rng(404);
            // drone: D1 / D2 / D3 / A2, each as a pair a few 1/64-Hz steps apart -> slow beating that drifts across the stereo field
            double[] df = { 36.708, 73.416, 146.83, 110.0 }, da = { 0.12, 0.18, 0.05, 0.04 }; int[] beat = { 12, 20, 9, 8 };
            for (int k = 0; k < 4; k++)
            {
                double f1 = Qz(df[k], T), f2 = f1 + beat[k] / T;
                for (int i = 0; i < n; i++)
                {
                    double t = (double)i / SR; float a = (float)(da[k] * Math.Sin(TAU * f1 * t)), b = (float)(da[k] * Math.Sin(TAU * f2 * t + 1.0 + k));
                    drone.L[i] += a * 0.8f + b * 0.45f; drone.R[i] += a * 0.45f + b * 0.8f;
                }
            }
            // kick: four-on-the-floor sine thump (a heartbeat under water) + a soft pick-up before every 4th bar; "knock" layer only in the clear mix
            var kk = Kick(95, 42, 0.035, 0.16, 0.45); var kn = Kick(240, 70, 0.012, 0.03, 0.12);
            for (int b = 0; b < 128; b++)
            {
                Put(kick, kk, b * bt, 0.5, 0); Put(knock, kn, b * bt, 0.5, 0);
                if (b % 16 == 15) { Put(kick, kk, b * bt + 3 * s16, 0.26, 0); Put(knock, kn, b * bt + 3 * s16, 0.26, 0); }
            }
            // 16th-note D-minor-pentatonic arpeggio, swelling in and out over each 8-bar phrase
            int[] p1 = { 50, 57, 62, 57, 65, 62, 57, 62, 60, 57, 55, 57, 62, 57, 53, 57 };     // D3 A3 D4 A3 F4 D4 A3 D4 | C4 A3 G3 A3 D4 A3 F3 A3
            int[] p2 = { 50, 53, 57, 62, 65, 69, 67, 65, 62, 60, 57, 60, 62, 57, 55, 53 };     // D3 F3 A3 D4 F4 A4 G4 F4 | D4 C4 A3 C4 D4 A3 G3 F3
            double[] acc = { 1, .55, .7, .55, .9, .55, .75, .55, .9, .55, .7, .6, .85, .55, .7, .6 }, pg = { 0.7, 1.0, 0.85, 1.0 };
            var cache = new Dictionary<int, float[]>();
            for (int s = 0; s < 512; s++)
            {
                int ph = s / 128, m = (ph % 2 == 0 ? p1 : p2)[s % 16]; double e = Math.Pow(Math.Sin(Math.PI * (s % 128) / 128.0), 2) * pg[ph];
                if (e < 0.004) continue;
                if (!cache.ContainsKey(m)) cache[m] = ArpNote(Hz(m));
                Put(arp, cache[m], s * s16, 0.16 * e * acc[s % 16], s % 2 == 0 ? -0.3 : 0.3);
            }
            // choir: a slow 4-note call in the second half of every phrase (as the arpeggio recedes)
            string[] calls = { "A3 D4 F4 E4", "A3 D4 G4 F4", "D4 F4 A4 G4", "A3 D4 F4 D4" };
            for (int p = 0; p < 4; p++)
            {
                string[] c = calls[p].Split(' ');
                for (int k = 0; k < 4; k++) ChoirNote(choir, p * 16 + 6 + k * 2.5, F(c[k]), 2.3, 0.05);
            }
            // soft hat tick (clear mix only): off-beat 8ths plus a ghost 16th
            for (int s = 0; s < 512; s++)
            {
                double g = s % 4 == 2 ? 1.0 : (s % 8 == 7 ? 0.4 : 0); if (g == 0) continue;
                Put(hat, Noise(0.06, (ulong)(5000 + s)).Hp(3800).Dec(0.012, 0.002).Nrm(1), s * s16, g * rng.R(0.8, 1.0), 0.3);
            }
            double g0 = 0;
            for (int ver = 1; ver >= 0; ver--)        // clear first; its master gain is reused for the muffled mix so the shared low end stays level-matched
            {
                double br = ver, cut = ver == 1 ? 6000 : 850; var wet = new St(n); var mix = new St(n);
                Mix(wet, arp, 1.0 + 0.4 * br); Mix(wet, choir, 1); Mix(wet, hat, 0.035 * br);
                Echo(wet, 0.375, 0.5, 0.35, 0.3, 2200);
                StereoVerb(wet, 4.5, 0.45, 1, 0.3, 1.3);
                Mix(mix, wet, 1); Mix(mix, drone, 1); Mix(mix, kick, 1); Mix(mix, knock, 0.25 * br);
                Each(mix, z => z.Lp4(cut, true));
                g0 = Loop(ver == 1 ? "mus_shore_clear" : "mus_shore", mix, -20, -17.5, -3, g0);
            }
        }

        // 5. mus_mirror - 48 s. 8-note glass melody in A minor (3 s per note) on the left, its exact inversion around E4 on the right,
        // both starting together; second 24 s repeats with left/right swapped. A1 drone of two sines ~0.4 Hz apart, reverse swell every 12 s.
        static void MusMirror()
        {
            double T = 48; int n = S(T); var mel = new St(n); var mix = new St(n);
            int[] m = { 64, 69, 72, 71, 76, 74, 67, 65 };      // E4 A4 C5 B4 E5 D5 G4 F4 ; mirror voice = 128 - m
            for (int rep = 0; rep < 2; rep++)
                for (int k = 0; k < 8; k++)
                {
                    double t = rep * 24 + k * 3, pan = rep == 0 ? -0.85 : 0.85;
                    Put(mel, Glass(Hz(m[k]), 0.9, 0.8, 0.005), t, 0.20, pan);
                    Put(mel, Glass(Hz(128 - m[k]), 0.9, 0.8, 0.005), t, 0.20, -pan);
                }
            for (int k = 0; k < 4; k++)                           // reverse-envelope swell peaking on every 12 s boundary
            {
                var sw = B(5.1);
                sw.At(Noise(5.1, (ulong)(600 + k), 1).Filt(2, 350, 1500, 1.5), 0, 0.6).At(Add(220, 5.1, 0.1, 0, HOLLOW), 0, 0.5).At(Add(329.63, 5.1, 0.1, 0, HOLLOW), 0, 0.35);
                sw.Env(t => t < 5.0 ? Math.Pow(t / 5.0, 3) : 1 - Cos01((t - 5.0) / 0.1));
                Put(mel, sw, 12 * (k + 1) - 5.0, 0.10, k % 2 == 0 ? 0.4 : -0.4);
            }
            StereoVerb(mel, 6.0, 0.55, 1, 0.25, 1.3);
            // drone: 55 Hz and 55 + 19/48 Hz (0.396 Hz beat; 0.4 Hz exactly would not close the loop), plus a faint octave pair
            double fa = 55, fb = 55 + 19 / T, fc = 110, fd = 110 + 10 / T;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SR;
                float a = (float)(0.20 * Math.Sin(TAU * fa * t)), b = (float)(0.20 * Math.Sin(TAU * fb * t)), c = (float)(0.05 * Math.Sin(TAU * fc * t)), d = (float)(0.05 * Math.Sin(TAU * fd * t));
                mix.L[i] += a * 0.85f + b * 0.5f + c * 0.5f + d * 0.85f; mix.R[i] += a * 0.5f + b * 0.85f + c * 0.85f + d * 0.5f;
            }
            Mix(mix, mel, 1);
            Loop("mus_mirror", mix);
        }

        // 6. mus_release - 40 s. Thin high sus2/sus4 pad that never resolves, a sine "cursor" ping every 2.0 s, faint air.
        static void MusRelease()
        {
            double T = 40; int n = S(T); var pad = new St(n); var ping = new St(n); var mix = new St(n);
            string[] ch = { "E4 A4 B4 E5", "E4 B4 E5 A5", "E4 A4 D5 E5", "E4 A4 B4 E5" }, roots = { "A3", "E3", "D3", "E3" };   // Asus2, Esus4, Dsus2, Esus4
            for (int c = 0; c < 4; c++)
            {
                double t0 = c * 10;
                foreach (var nn in ch[c].Split(' ')) { Pad(pad, t0 - 1.2, F(nn), 10, 3.5, 4.5, 0.10, 0.3, 4, 0.9); Pad(pad, t0 - 0.8, F(nn) * 2, 10, 4.0, 5.0, 0.022, 0.1, 5, 1.0); }
                Put(pad, Add(F(roots[c]), 10, 3.0, 4.0, SINE), t0 - 1.0, 0.07, 0);
            }
            StereoVerb(pad, 4.5, 0.4, 1, 0.3, 1.2);
            for (int k = 0; k < 20; k++) Put(ping, Bell(F("E6"), 0.20, new double[] { 1, 1, 2, 0.06 }, 0.004), k * 2.0, k % 2 == 0 ? 0.13 : 0.09, k % 2 == 0 ? -0.2 : 0.2);
            StereoVerb(ping, 2.2, 0.5, 1, 0.3, 1.0);
            var air = NoiseSt(T, 31, 1); Each(air, z => z.Hp(1500, 0.7071, true).Lp(6000, 0.7071, true));
            for (int i = 0; i < n; i++) { double t = (double)i / SR; air.L[i] *= (float)(0.75 + 0.25 * Math.Sin(TAU * t / 10)); air.R[i] *= (float)(0.75 + 0.25 * Math.Sin(TAU * t / 10 + 1.5)); }
            Mix(mix, pad, 1); Mix(mix, ping, 1); Mix(mix, SetRms(air, 1), Rms(pad) * Db(-32));
            Loop("mus_release", mix);
        }

        // 7. mus_clean - 40 s. One sustained F(add9) pad, slow glass arpeggio, lots of air, no bass: resolved but hollow.
        static void MusClean()
        {
            double T = 40; int n = S(T); var pad = new St(n); var bell = new St(n); var mix = new St(n);
            string[] tones = { "F3", "C4", "F4", "G4", "A4", "C5" }; double[] lvl = { 0.05, 0.08, 0.08, 0.07, 0.08, 0.06 };
            for (int i = 0; i < tones.Length; i++)
            {
                double f = F(tones[i]);
                Pad(pad, 0, f, T, 4, 4, lvl[i] * 0.5, 0.35, 3, 0.8, T);                                        // endless base layer (pitch quantised to the loop)
                for (int j = 0; j < 4; j++) Pad(pad, i * 3.7 + j * 10, f, 5.0, 4.0, 5.0, lvl[i], 0.4, 4, 0.9);  // slow overlapping swells
            }
            Pad(pad, 0, F("F5"), T, 4, 4, 0.012, 0.1, 4, 1.0, T); Pad(pad, 0, F("C6"), T, 4, 4, 0.008, 0.05, 4, 1.0, T);
            StereoVerb(pad, 5.0, 0.4, 1, 0.3, 1.2);
            string[] arp = "F5 C6 A5 G5 C6 F6 A5 G5 F5 A5 C6 G6 F6 C6 G5 A5".Split(' ');
            for (int k = 0; k < 16; k++) Put(bell, Glass(F(arp[k]), 1.3, 0.6, 0.006), k * 2.5, 0.12, k % 2 == 0 ? -0.4 : 0.4);
            Echo(bell, 0.625, 0.9375, 0.3, 0.3, 2800);
            StereoVerb(bell, 5.5, 0.8, 1, 0.3, 1.2);
            var air = NoiseSt(T, 41, 1); Each(air, z => z.Hp(2500, 0.7071, true).Lp(7000, 0.7071, true));
            for (int i = 0; i < n; i++) { double t = (double)i / SR; air.L[i] *= (float)(0.7 + 0.3 * Math.Sin(TAU * t / 20)); air.R[i] *= (float)(0.7 + 0.3 * Math.Sin(TAU * t / 20 + 2.0)); }
            Mix(mix, pad, 1); Mix(mix, bell, 1); Mix(mix, SetRms(air, 1), Rms(pad) * Db(-25));
            Loop("mus_clean", mix);
        }

        // 9. mus_glitch - 12 s on a 96-step grid. Stuttered bit-crushed pad fragments, detuned saw buzzes, ring-mod chirps, dropouts. Rolled off at 7 kHz, peak -6 dBFS.
        static void MusGlitch()
        {
            double T = 12, st = 0.125; int n = S(T), sn = S(st), steps = 96; var rng = new Rng(909);
            var chord = new St(n); foreach (var nn in "F3 A3 C4 E4 G4".Split(' ')) Pad(chord, 0, F(nn), T, 1, 1, 0.2, 0.9, 5, 0.6, T);
            var src = new float[n]; for (int i = 0; i < n; i++) src[i] = chord.L[i] + chord.R[i];
            src.Nrm(1);
            var mix = new St(n); var drop = new bool[steps];
            for (int s = 1; s < steps; s++) if (!drop[s - 1] && rng.U() < 0.10) { drop[s] = true; if (rng.U() < 0.4 && s + 1 < steps) drop[s + 1] = true; }
            for (int s = 0; s < steps; s++)
            {
                if (drop[s]) continue; double t = s * st, r = rng.U();
                if (rng.U() < 0.62)                                   // gated, crushed fragment of the pad chord, sometimes stuttered 2x / 4x
                {
                    int reps = rng.U() < 0.35 ? (rng.U() < 0.5 ? 2 : 4) : 1, len = sn / reps, src0 = rng.U() < 0.25 ? rng.I(0, n - sn) : s * sn;
                    var slice = new float[len]; Array.Copy(src, src0, slice, 0, len);
                    slice.Crush(rng.R(3.5, 7), rng.I(3, 10)).Win(0.003, 0.004);
                    double pan = rng.R(-0.5, 0.5), g = rng.R(0.45, 0.8);
                    for (int k = 0; k < reps; k++) Put(mix, slice, t + k * (double)len / SR, g, pan);
                }
                if (r < 0.17)                                         // buzzing detuned saw cluster
                {
                    double f = new[] { 55.0, 61.74, 73.42, 82.41, 110.0 }[rng.I(0, 5)], len = st * rng.I(1, 4);
                    var bz = B(len); bz.At(Osc(len, f, f, 2), 0, 1).At(Osc(len, f * 1.059, f * 1.055, 2), 0, 0.8).At(Osc(len, f * 0.944, f * 0.948, 2), 0, 0.8);
                    Put(mix, bz.Lp(2400).Crush(6, 3).Win(0.005, 0.008).Nrm(1), t, 0.33, rng.R(-0.3, 0.3));
                }
                else if (r < 0.34)                                    // ring-mod chirp
                {
                    double len = rng.R(0.05, 0.11), f0 = rng.R(400, 2500), f1 = f0 * Math.Pow(2, rng.R(-1.6, 1.6)), rf = rng.R(30, 180);
                    Put(mix, Osc(len, f0, f1).Env(tt => Math.Sin(TAU * rf * tt)).Win(len * 0.3, len * 0.5).Nrm(1), t + rng.R(0, 0.06), 0.30, rng.R(-0.8, 0.8));
                }
            }
            StereoVerb(mix, 0.5, 0.15, 1, 0.5, 0.7);
            Each(mix, z => z.Lp4(7000, true));
            int ramp = S(0.004);                                      // dropouts: hard mutes with 4 ms ramps (memoryless, so still periodic)
            for (int i = 0; i < n; i++)
            {
                int s = Math.Min(steps - 1, i / sn), pos = i - s * sn; double cur = drop[s] ? 0 : 1, prev = drop[(s + steps - 1) % steps] ? 0 : 1;
                float g = (float)(pos < ramp ? prev + (cur - prev) * Cos01((double)pos / ramp) : cur);
                mix.L[i] *= g; mix.R[i] *= g;
            }
            Loop("mus_glitch", mix, -21, -17, -6);
        }
    }
}

namespace AudioGen
{
    // ===================== AMBIENCE LOOPS =====================
    // Noise beds are generated once per loop and every filter is pre-rolled (loop: true), so the beds are exactly periodic.
    public static partial class G
    {
        public static float[] Rn(this float[] x, double rms) { double q = 0; for (int i = 0; i < x.Length; i++) q += (double)x[i] * x[i]; return x.Gain(rms / (Math.Sqrt(q / x.Length) + 1e-20)); }
        /// <summary>Smooth asymmetric bump, 1 at u = 0: rises with time constant tr before 0, decays with td after.</summary>
        static double Bump(double u, double tr, double td) { return 2.0 / (Math.Exp(-u / tr) + Math.Exp(u / td)); }

        // 10. amb_facility - 20 s. Almost-silent ventilation: quiet 58 Hz hum + soft low-passed air with slow movement. RMS -32 dBFS.
        static void AmbFacility()
        {
            double T = 20; int n = S(T); var mix = new St(n);
            var air = NoiseSt(T, 51, 1); Each(air, z => z.Lp(650, 0.7071, true).Hp(90, 0.7071, true)); SetRms(air, 1);
            var hi = NoiseSt(T, 53, 1); Each(hi, z => z.Bp(1700, 0.8, true)); SetRms(hi, 1);
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SR;
                double ml = 1 + 0.22 * Math.Sin(TAU * 2 * t / T + 0.4) + 0.12 * Math.Sin(TAU * 3 * t / T + 2.1), mr = 1 + 0.22 * Math.Sin(TAU * 2 * t / T + 1.7) + 0.12 * Math.Sin(TAU * 3 * t / T + 0.3);
                double hum = (0.9 + 0.1 * Math.Sin(TAU * t / T)) * (Math.Sin(TAU * 58 * t) + 0.22 * Math.Sin(TAU * 116 * t + 0.7) + 0.07 * Math.Sin(TAU * 174 * t + 1.9));
                mix.L[i] = (float)(air.L[i] * ml + hi.L[i] * 0.12 * mr + hum * 0.55);
                mix.R[i] = (float)(air.R[i] * mr + hi.R[i] * 0.12 * ml + hum * 0.55);
            }
            Loop("amb_facility", mix, -32, -32, -3);
        }

        // 11. amb_kitchen - 24 s. A pot simmering: soft hiss bed + low boil + small random bubble blips (sine, quick downward glide, random pan). RMS -28 dBFS.
        static void AmbKitchen()
        {
            double T = 24; int n = S(T); var mix = new St(n); var bub = new St(n); var rng = new Rng(606);
            var bed = NoiseSt(T, 61, 1); Each(bed, z => z.Bp(2600, 0.7, true).Lp(6000, 0.7071, true)); SetRms(bed, 1);
            var low = NoiseSt(T, 63, 2); Each(low, z => z.Lp(220, 0.7071, true).Hp(40, 0.7071, true)); SetRms(low, 1);
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SR, m = 1 + 0.15 * Math.Sin(TAU * 3 * t / T + 1.0) + 0.10 * Math.Sin(TAU * 7 * t / T);
                mix.L[i] = (float)(bed.L[i] * m + low.L[i] * 0.5); mix.R[i] = (float)(bed.R[i] * m + low.R[i] * 0.5);
            }
            for (int k = 0; k < 170; k++)
            {
                double len = rng.R(0.03, 0.07), f0 = 300 * Math.Pow(1100.0 / 300, rng.U()), f1 = f0 * rng.R(0.55, 0.75);
                Put(bub, Osc(len, f0, f1, 0, 0.7).Dec(len / 4, 0.004).Win(0.001, len * 0.3), rng.R(0, T), rng.R(0.3, 1.0), rng.R(-0.8, 0.8));
            }
            Mix(mix, bub, 3.2);
            Loop("amb_kitchen", mix, -28, -28, -3);
        }

        // 12. amb_ocean - 32 s. Four waves (~8 s each, all a little different): pink noise through a moving low-pass that opens as the wave
        // breaks, a brighter hiss as it recedes, constant low rumble. Independent noise per channel + L/R break offsets = wide stereo.
        static void AmbOcean()
        {
            double T = 32; int n = S(T); var mix = new St(n);
            double[] start = { 0, 7.6, 16.2, 24.3 }, dur = { 7.6, 8.6, 8.1, 7.7 }, inten = { 1.0, 0.85, 0.95, 0.8 }, lead = { 0.25, -0.2, 0.15, -0.3 };
            var body = NoiseSt(T, 71, 1); var hiss = NoiseSt(T, 73, 0); var rum = NoiseSt(T, 75, 2);
            for (int c = 0; c < 2; c++)
            {
                var amp = new double[n]; var bri = new double[n]; var his = new double[n];
                for (int w = 0; w < 4; w++)
                {
                    double brk = start[w] + 0.32 * dur[w] + (c == 0 ? lead[w] : -lead[w]) * 0.5;      // break time; the L/R offset makes the wave travel across
                    for (int i = 0; i < n; i++)
                    {
                        double u = (double)i / SR - brk; u -= T * Math.Round(u / T);                 // wrapped time relative to the break
                        amp[i] += inten[w] * Bump(u, 1.0, 0.27 * dur[w]);
                        bri[i] += inten[w] * Bump(u, 0.55, 1.1);
                        his[i] += inten[w] * Bump(u - 0.9, 0.5, 0.26 * dur[w]);
                    }
                }
                float[] x = c == 0 ? body.L : body.R, h = c == 0 ? hiss.L : hiss.R, r = c == 0 ? rum.L : rum.R, o = c == 0 ? mix.L : mix.R;
                x.FiltF(0, i => 350 + 5200 * Math.Min(1.2, bri[i]), 0.8, true).Rn(1);
                h.Hp(2800, 0.7071, true).Lp(7500, 0.7071, true).Rn(1);
                r.Lp(110, 0.7071, true).Rn(1);
                for (int i = 0; i < n; i++) o[i] = (float)(x[i] * (0.06 + amp[i]) + h[i] * his[i] * 0.35 + r[i] * (0.5 + 0.3 * amp[i]) * 0.6);
            }
            Loop("amb_ocean", mix, -20.5, -19.5, -3);
        }

        // 13. amb_wind - 24 s. Soft open-air wind: two band-passed noise layers whose centre and level drift slowly, plus a low body layer.
        static void AmbWind()
        {
            double T = 24; int n = S(T); var mix = new St(n); var rng = new Rng(808);
            int[] cyc = { 1, 2, 3, 5, 8 }; double[] wt = { 0.45, 0.30, 0.25, 0.18, 0.10 };
            // slow pseudo-random movement = a few sines with whole numbers of cycles per loop and random phases (so it is periodic)
            Func<double, double[], double> mv = (tt, ph) => { double s = 0; for (int k = 0; k < 5; k++) s += wt[k] * Math.Sin(TAU * cyc[k] * tt / T + ph[k]); return s; };
            var gust = new double[5]; for (int k = 0; k < 5; k++) gust[k] = rng.R(0, TAU);          // gusts are shared by both channels
            for (int c = 0; c < 2; c++)
            {
                var p1 = new double[5]; var p2 = new double[5]; for (int k = 0; k < 5; k++) { p1[k] = rng.R(0, TAU); p2[k] = rng.R(0, TAU); }
                var a = Noise(T, (ulong)(81 + c), 1, true); var b = Noise(T, (ulong)(85 + c), 1, true); var lo = Noise(T, (ulong)(89 + c), 2, true);
                a.FiltF(2, i => 520 * Math.Pow(2, 0.8 * mv((double)i / SR, p1)), 1.1, true).Rn(1);
                b.FiltF(2, i => 1100 * Math.Pow(2, 0.6 * mv((double)i / SR, p2)), 0.9, true).Rn(1);
                lo.Lp(180, 0.7071, true).Rn(1);
                float[] o = c == 0 ? mix.L : mix.R;
                for (int i = 0; i < n; i++)
                {
                    double t = (double)i / SR, g1 = Clamp(0.55 + 0.5 * mv(t, gust), 0.12, 1.3), g2 = Clamp(0.5 + 0.5 * mv(t + 3.1, gust), 0.08, 1.2);
                    o[i] = (float)(a[i] * g1 + b[i] * 0.35 * g2 + lo[i] * 0.4 * (0.6 + 0.4 * g1));
                }
            }
            Loop("amb_wind", mix, -21.5, -20.5, -3);
        }
    }
}

namespace AudioGen
{
    // ===================== SFX (1/2): UI, text blips, interaction, footsteps, reorder puzzle =====================
    // Recipes are layer stacks: B(length).At(layer, startTime, peakLevel)... ; G.Sfx() then trims, fades, removes DC and normalises.
    public static partial class G
    {
        /// <summary>Target peak (dBFS) per one-shot: -3 by default, quieter for the tiny UI ticks / text blips / glitches.</summary>
        static double SfxPeak(string n)
        {
            if (n == "ui_hover" || n == "ui_slider" || n == "timer_tick" || n == "blip_system") return -9;
            if (n.StartsWith("blip_") || n.StartsWith("glitch_") || n == "ui_click" || n == "ui_back" || n == "ui_toggle") return -6;
            if (n.StartsWith("step_")) return -3 - new[] { 0.0, 1.0, 0.5, 1.5 }[n[n.Length - 1] - '1'];      // subtle level variation between footstep takes
            if (n == "ui_deny") return -8;
            if (n == "pad_charge") return -7;
            if (n == "buzz_incorrect" || n == "timer_warn") return -6;
            if (n == "autofix_scan") return -5;
            return -3;
        }

        static Dictionary<string, Func<float[]>> SfxJobs()
        {
            var d = new Dictionary<string, Func<float[]>>();
            // --- UI ---
            d["ui_hover"] = () => Osc(0.04, 2000, 1900).Dec(0.007, 0.0015);
            d["ui_click"] = () => B(0.08).At(Osc(0.08, 1100, 620, 0, 0.5).Dec(0.011, 0.0015), 0, 1).At(Noise(0.01, 3).Lp(3500).Dec(0.002, 0.0005), 0, 0.2);
            d["ui_back"] = () => B(0.10).At(Osc(0.10, 560, 300, 0, 0.5).Dec(0.018, 0.002), 0, 1).At(Noise(0.012, 4).Lp(1800).Dec(0.003, 0.0005), 0, 0.2);
            d["ui_confirm"] = () => B(0.35).At(Bell(880, 0.075, CHIME), 0, 0.8).At(Bell(1318.51, 0.085, CHIME), 0.10, 1);                       // A5 -> E6, a perfect fifth
            d["ui_deny"] = () => B(0.30).At(Osc(0.09, 150, 150, 3).Lp(650).Win(0.006, 0.015), 0, 1).At(Osc(0.11, 150, 150, 3).Lp(650).Win(0.006, 0.02), 0.14, 0.9);
            d["ui_open"] = () => B(0.25).At(Noise(0.25, 5).Filt(2, 500, 3200, 1.6).Win(0.08, 0.12), 0, 0.8).At(Osc(0.25, 420, 980).Win(0.08, 0.12), 0, 0.3);
            d["ui_close"] = () => B(0.20).At(Noise(0.20, 6).Filt(2, 3000, 480, 1.6).Win(0.03, 0.13), 0, 0.8).At(Osc(0.20, 900, 400).Win(0.03, 0.13), 0, 0.3);
            d["ui_toggle"] = () => B(0.07).At(Osc(0.03, 900, 900).Dec(0.006, 0.0015), 0, 0.75).At(Osc(0.038, 1350, 1350).Dec(0.007, 0.0015), 0.03, 1);
            d["ui_slider"] = () => Osc(0.03, 1500, 1400).Dec(0.004, 0.001);
            // --- text blips (played every few characters: short, gentle) ---
            d["blip_clarity"] = () => B(0.05).At(Osc(0.05, 1320, 1320).Dec(0.011, 0.0015), 0, 1).At(Osc(0.05, 2640, 2640).Dec(0.006, 0.0015), 0, 0.12);
            d["blip_warm"] = () => Osc(0.06, 330, 330, 1).Dec(0.013, 0.002).Lp(2400);
            d["blip_double"] = () => B(0.06).At(Osc(0.06, 440, 440).Dec(0.016, 0.002), 0, 0.6).At(Osc(0.06, 452, 452).Dec(0.016, 0.002), 0, 0.6);
            d["blip_system"] = () => Osc(0.03, 1000, 1000, 3).Dec(0.0045, 0.0005).Lp(5000);
            // --- interaction ---
            d["pickup"] = () => B(0.18).At(Osc(0.18, 300, 640, 0, 0.6).Dec(0.045, 0.004), 0, 1).At(Noise(0.03, 7).Bp(1800, 1).Dec(0.006, 0.001), 0, 0.12);
            d["putdown"] = () => B(0.16).At(Osc(0.16, 150, 68, 0, 0.5).Dec(0.035, 0.003), 0, 1).At(Noise(0.05, 8).Lp(500).Dec(0.012, 0.002), 0, 0.5);
            d["give"] = () => B(0.45).At(Noise(0.24, 9).Filt(2, 500, 2000, 1.3).Win(0.09, 0.14), 0, 0.6).At(Bell(659.26, 0.07, CHIME), 0.19, 0.8).At(Bell(987.77, 0.06, SINE), 0.19, 0.3);
            d["focus_in"] = () => B(0.5).At(Noise(0.5, 10).Filt(2, 300, 2600, 2.0).Win(0.3, 0.12), 0, 0.7).At(Osc(0.5, 220, 440).Win(0.3, 0.12), 0, 0.5);
            d["focus_out"] = () => B(0.4).At(Noise(0.4, 11).Filt(2, 2600, 300, 2.0).Win(0.05, 0.3), 0, 0.7).At(Osc(0.4, 440, 220).Win(0.05, 0.3), 0, 0.5);
            d["door_open"] = () => B(1.1).At(Noise(0.4, 12).Hp(1800).Lp(6500).Dec(0.11, 0.008), 0, 0.55).At(Noise(0.85, 13).Filt(2, 260, 620, 2.5).Win(0.12, 0.3), 0.08, 0.9)
                .At(Osc(0.85, 70, 105, 1).Lp(600).Win(0.15, 0.3), 0.08, 0.35).At(Osc(0.15, 110, 60, 0, 0.5).Dec(0.03, 0.003), 0.9, 0.5);
            d["door_close"] = () => B(0.9).At(Noise(0.62, 14).Filt(2, 620, 260, 2.5).Win(0.06, 0.12), 0, 0.9).At(Osc(0.62, 105, 70, 1).Lp(600).Win(0.06, 0.12), 0, 0.35)
                .At(Osc(0.2, 120, 55, 0, 0.5).Dec(0.04, 0.003), 0.57, 0.9).At(Noise(0.28, 15).Hp(2000).Lp(6000).Dec(0.06, 0.012), 0.62, 0.35);
            // --- footsteps (4 takes each) ---
            for (int v = 1; v <= 4; v++)
            {
                int vv = v;
                d["step_hard_" + v] = () => StepHard(vv); d["step_wood_" + v] = () => StepWood(vv); d["step_sand_" + v] = () => StepSand(vv);
            }
            // --- reorder puzzle ---
            d["tile_grab"] = () => B(0.08).At(Osc(0.08, 520, 780, 0, 0.6).Dec(0.013, 0.002), 0, 1).At(Noise(0.02, 21).Bp(2200, 1.5).Dec(0.003, 0.0008), 0, 0.2);
            d["tile_drop"] = () => B(0.10).At(Osc(0.10, 330, 170, 0, 0.5).Dec(0.02, 0.002), 0, 1).At(Noise(0.04, 22).Lp(900).Dec(0.008, 0.001), 0, 0.35);
            d["tile_slide"] = () => B(0.12).At(Noise(0.12, 23).Filt(2, 800, 1500, 1.4).Win(0.03, 0.06), 0, 1).At(Osc(0.12, 300, 380).Win(0.03, 0.06), 0, 0.15);
            d["link_mend"] = () => B(0.5).At(Bell(F("Eb5"), 0.11, WARM), 0, 0.9).At(Bell(F("G5"), 0.13, WARM), 0.09, 1);                         // major third: "two pieces fit"
            d["timer_tick"] = () => B(0.03).At(Osc(0.03, 1000, 960).Dec(0.004, 0.0008), 0, 1).At(Noise(0.004, 24).Lp(4000).Dec(0.001, 0.0003), 0, 0.2);
            d["timer_warn"] = () =>
            {
                var bp = B(0.085).At(Osc(0.085, 988, 988), 0, 1).At(Osc(0.085, 2964, 2964), 0, 0.10).Win(0.004, 0.02);
                return B(0.25).At(bp, 0, 1).At(bp, 0.125, 1);
            };
            d["autofix_scan"] = AutofixScan; d["fragment_delete"] = FragmentDelete;
            d["fragment_lock"] = () => B(0.4).At(Bell(196, 0.10, WARM, 0.004), 0, 1).At(Bell(98, 0.12, SINE, 0.004), 0, 0.6)
                .At(Noise(0.02, 33).Lp(1200).Dec(0.004, 0.0008), 0, 0.25).At(Osc(0.06, 300, 150, 0, 0.5).Dec(0.012, 0.001), 0, 0.35);
            SfxJobsB(d);
            return d;
        }

        static float[] StepHard(int v)      // soft heel on a smooth hard floor
        {
            var r = new Rng((ulong)(100 + v)); double p = r.R(0.92, 1.09);
            return B(0.12).At(Osc(0.12, 190 * p, 105 * p, 0, 0.5).Dec(0.011, 0.0015), 0, 1)
                .At(Noise(0.05, (ulong)(200 + v)).Bp(r.R(1700, 2600), 1.5).Dec(r.R(0.005, 0.008), 0.001), 0, r.R(0.35, 0.5))
                .At(Noise(0.10, (ulong)(300 + v)).Lp(700).Dec(0.02, 0.003), 0.004, 0.2);
        }
        static float[] StepWood(int v)      // lower, with a woody resonance
        {
            var r = new Rng((ulong)(400 + v)); double p = r.R(0.92, 1.09);
            return B(0.13).At(Osc(0.13, 120 * p, 72 * p, 0, 0.5).Dec(0.022, 0.002), 0, 1)
                .At(Noise(0.10, (ulong)(500 + v)).Bp(r.R(330, 480), 4).Dec(r.R(0.013, 0.019), 0.002), 0, r.R(0.6, 0.8))
                .At(Noise(0.03, (ulong)(600 + v)).Bp(1400, 1.5).Dec(0.004, 0.001), 0, 0.15);
        }
        static float[] StepSand(int v)      // soft granular crunch
        {
            var r = new Rng((ulong)(700 + v)); var o = B(0.20); int grains = r.I(9, 14);
            o.At(Noise(0.20, (ulong)(800 + v)).Bp(r.R(800, 1100), 0.8).Dec(r.R(0.04, 0.055), 0.006), 0, 0.6);
            for (int g = 0; g < grains; g++)
            {
                double t = Math.Pow(r.U(), 1.5) * 0.13, len = r.R(0.012, 0.03);
                o.At(Noise(len, (ulong)(900 + v * 20 + g)).Bp(r.R(1400, 3200), 1.2).Win(len * 0.3, len * 0.6), t, r.R(0.25, 0.8) * Math.Exp(-t / 0.07));
            }
            return o.Lp(5000);
        }

        static float[] AutofixScan()        // clinical rising sweep: stepped pitch, granular gate, faint noise texture
        {
            int n = S(1.6); var o = new float[n]; var nz = Noise(1.6, 31).Filt(2, 800, 5000, 3); double ph = 0, gp = 0;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SR, f = 320 * Math.Pow(8, Math.Floor(t * 28) / 28 / 1.6);        // sample-and-hold pitch, 320 -> 2560 Hz
                ph = Frac(ph + f / SR); gp = Frac(gp + (22 + 26 * t / 1.6) / SR);                         // grain rate 22 -> 48 Hz
                double gate = Cos01(gp / 0.15) * (1 - Cos01((gp - 0.55) / 0.15));
                o[i] = (float)((0.8 * Math.Sin(TAU * ph) + 0.2 * Wave(1, Frac(2 * ph), 0) + nz[i] * 1.2) * gate * (0.55 + 0.45 * t / 1.6));
            }
            return o.Lp(6000).Win(0.05, 0.12);
        }

        static float[] FragmentDelete()     // digital dissolve: falling pitch, growing sample-hold, grains thinning out
        {
            int n = S(0.6); var r = new Rng(32);
            var o = B(0.6).At(Osc(0.6, 700, 110, 3, 0.7), 0, 0.6).At(Osc(0.6, 1050, 160, 2, 0.7), 0, 0.35).At(Noise(0.6, 34).Filt(2, 1800, 500, 1.2), 0, 0.5);
            for (int i = 0; i < n; )
            {
                int hold = 2 + (int)(28 * Math.Pow((double)i / n, 1.5)); float h = (float)(Math.Round(o[i] * 12) / 12);
                for (int k = 0; k < hold && i < n; k++, i++) o[i] = h;
            }
            int slot = S(0.012), ramp = S(0.002); bool on = true, prev = true;
            for (int i = 0; i < n; i++)
            {
                if (i % slot == 0) { prev = on; on = r.U() > 0.85 * (double)i / n; }
                int pos = i % slot; double a = prev ? 1 : 0, b = on ? 1 : 0, g = pos < ramp ? a + (b - a) * Cos01((double)pos / ramp) : b;
                o[i] *= (float)(g * Math.Pow(1 - (double)i / n, 1.3));
            }
            return o.Lp(5000);
        }
    }
}

namespace AudioGen
{
    // ===================== SFX (2/2): outcomes, shore, mirror, facility / transitions, glitch =====================
    public static partial class G
    {
        static void SfxJobsB(Dictionary<string, Func<float[]>> d)
        {
            // --- outcomes ---
            d["memory_kept"] = MemoryKept; d["memory_lost"] = MemoryLost;
            d["standing_down"] = () => B(0.9).At(Bell(783.99, 0.14, CHIME), 0, 1).At(Bell(659.26, 0.20, CHIME), 0.26, 1)                        // G5 -> E5, minor third down
                .At(Bell(662.4, 0.20, SINE), 0.26, 0.35).At(Bell(164.81, 0.22, SINE, 0.02), 0.26, 0.22).Reverb(1.0, 0.18);                      // slow beat + low undertone: faintly ominous
            d["correction"] = () =>
            {
                var swipe = Noise(0.8, 41).Filt(2, 1400, 2600, 1.2).Env(t => Math.Pow(Math.Abs(Math.Sin(TAU * 2.5 * t)), 0.7)).Win(0.02, 0.2).Lp(5000);   // eraser strokes
                return B(1.3).At(Bell(F("E6"), 0.05, CHIME), 0, 0.8).At(Bell(F("C6"), 0.05, CHIME), 0.07, 0.8).At(Bell(F("A5"), 0.05, CHIME), 0.14, 0.8)
                    .At(Bell(F("E5"), 0.09, CHIME), 0.21, 0.9).At(swipe, 0.36, 0.6);
            };
            d["match_correct"] = () => B(0.7).At(Bell(F("Bb4"), 0.12, MARIMBA), 0, 0.9).At(Bell(F("Eb5"), 0.16, MARIMBA), 0.15, 1);
            d["reveal_warm"] = () =>
            {
                var o = B(2.0);
                foreach (var nn in "Eb3 Bb3 F4 G4 Bb4".Split(' ')) o.At(Add(F(nn), 0.9, 0.005, 1.1, WARM), 0, 0.2).At(Add(F(nn) * 1.003, 0.9, 0.005, 1.1, WARM, 1.3), 0, 0.2);
                return o.Env(t => Math.Sin(Math.PI / 2 * Math.Min(1, t / 0.9))).Lp(2200);
            };
            // --- shore ---
            d["wave_wash"] = WaveWash;
            d["word_place"] = () => B(0.12).At(Noise(0.08, 53).Lp(700).Dec(0.016, 0.003), 0, 1).At(Osc(0.12, 130, 75, 0, 0.5).Dec(0.022, 0.003), 0, 0.7)
                .At(Noise(0.05, 54).Bp(2400, 1.2).Dec(0.01, 0.004), 0.004, 0.18);
            d["word_remove"] = () => B(0.10).At(Noise(0.10, 55).Filt(2, 600, 1900, 1.5).Dec(0.022, 0.006), 0, 1).At(Osc(0.08, 90, 140).Dec(0.02, 0.004), 0, 0.4);
            d["line_held"] = () => B(1.4).At(Bell(73.42, 0.6, new double[] { 1, 0.9, 2, 1, 4, 0.30, 6, 0.12, 5.52, 0.06, 8, 0.04 }, 0.012), 0, 1).Reverb(1.2, 0.2);   // D2 + D3
            d["line_lost"] = () => B(1.2).At(Noise(0.95, 56, 1).Filt(0, 4000, 500, 0.8).Dec(0.3, 0.02), 0, 0.8).At(Bell(1760, 0.07, CHIME), 0.86, 0.5);
            // --- mirror ---
            d["pad_step"] = () => B(0.5).At(Glass(220, 0.14, 0.9, 0.004), 0, 1).At(Bell(110, 0.10, SINE), 0, 0.3);
            d["pad_charge"] = PadCharge;
            d["buzz_incorrect"] = () => B(0.55).At(Osc(0.20, 110, 110, 3).Lp(1300).Win(0.006, 0.02), 0, 1).At(Osc(0.24, 110, 110, 3).Lp(1300).Win(0.006, 0.03), 0.27, 1);
            d["ding_correct"] = () => B(0.6).At(Bell(F("C6"), 0.14, CHIME), 0, 1).At(Bell(F("E6"), 0.13, CHIME), 0, 0.6).At(Bell(F("G6"), 0.10, SINE), 0, 0.25);
            d["mirror_crack"] = MirrorCrack; d["mirror_shatter"] = MirrorShatter; d["double_fade"] = DoubleFade;
            // --- facility / transitions ---
            d["boot_chime"] = BootChime; d["wake_swell"] = WakeSwell; d["transition_whoosh"] = TransitionWhoosh; d["gate_open"] = GateOpen; d["exit_reveal"] = ExitReveal;
            // --- glitch (rolled off above ~7.5 kHz) ---
            d["glitch_1"] = () => Osc(0.15, 1900, 180, 2, 0.6).Dec(0.06, 0.001).Crush(4, 9).Lp4(7500);                                           // bitcrush zap
            d["glitch_2"] = () =>                                                                                                                 // stutter
            {
                var sl = B(0.03).At(Osc(0.03, 330, 330, 2), 0, 0.55).At(Osc(0.03, 415.3, 415.3, 3), 0, 0.45).Win(0.002, 0.004); var o = B(0.30);
                for (int k = 0; k < 8; k++) o.At(sl, k * 0.036, 1 - 0.09 * k);
                return o.Crush(6, 4).Lp4(7000);
            };
            d["glitch_3"] = () =>                                                                                                                 // data chirp
            {
                var r = new Rng(93); double[] fs = { 620, 880, 1240, 1760, 2480, 3520, 1480, 2960 }; var o = B(0.22);
                for (int k = 0; k < 13; k++) { double f = fs[r.I(0, 8)]; o.At(Osc(0.016, f, f, k % 3 == 0 ? 3 : 0).Win(0.0015, 0.003), k * 0.0165, r.R(0.6, 1.0)); }
                return o.Lp4(7500);
            };
            d["glitch_4"] = Glitch4; d["crash"] = Crash;
        }

        static float[] MemoryKept()         // warm rising Eb(add9) bloom with a little shimmer and a reverb tail
        {
            var o = B(3.5); string[] ns = "Eb3 Bb3 Eb4 G4 Bb4 F5 G5 Bb5".Split(' '), hi = "Eb6 G6 Bb6 F6 Eb7".Split(' ');
            for (int k = 0; k < ns.Length; k++)
            {
                double t = 0.11 * k, f = F(ns[k]);
                o.At(Add(f, 1.9 - t, 0.35, 1.3, WARM), t, 0.16 - 0.008 * k).At(EPiano(f, 1.5, 0.6), t, 0.10);
            }
            for (int k = 0; k < hi.Length; k++) o.At(Glass(F(hi[k]), 0.5, 0.5), 0.9 + 0.15 * k, 0.035);
            return o.Reverb(2.2, 0.35).Win(0.002, 0.6);
        }

        static float[] MemoryLost()         // cold hollow tone gliding down and dissolving into filtered noise
        {
            int n = S(3.5); var tone = new float[n]; double ph = 0;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SR, x = Math.Min(1, t / 2.4), f = 659.26 * Math.Pow(220 / 659.26, Math.Pow(x, 0.8)) * (1 + 0.004 * x * Math.Sin(TAU * 5.5 * t));
                ph += TAU * f / SR;
                tone[i] = (float)((Math.Sin(ph) + 0.22 * Math.Sin(3 * ph) + 0.07 * Math.Sin(5 * ph)) * Cos01(t / 0.08) * Math.Pow(1 - x, 1.2));
            }
            var nz = Noise(3.5, 45, 1).Filt(2, 1600, 350, 2.5).Env(tt => Cos01(tt / 1.5) * (1 - Cos01((tt - 1.6) / 1.5)));
            return B(3.5).At(tone, 0, 0.6).At(nz, 0, 0.45).Reverb(2.5, 0.4, 0.5).Win(0.002, 0.5);
        }

        static float[] WaveWash()           // one wave rushing up (filter opens), then a long receding hiss
        {
            var body = Noise(4.5, 51, 1).FiltF(0, i => { double t = (double)i / SR; return t < 1.1 ? 300 * Math.Pow(5200.0 / 300, Math.Pow(t / 1.1, 1.5)) : 900 + 4300 * Math.Exp(-(t - 1.1) / 0.8); }, 0.8)
                .Env(tt => tt < 1.1 ? Math.Pow(tt / 1.1, 2.2) : Math.Exp(-(tt - 1.1) / 1.0));
            var hiss = Noise(4.5, 52).Hp(2500).Lp(7000).Env(tt => tt < 1.0 ? 0.1 * Math.Pow(tt, 3)
                : (0.1 + 0.9 * (1 - Math.Exp(-(tt - 1.0) / 0.25))) * Math.Exp(-(tt - 1.0) / 1.3) * (1 + 0.25 * Math.Sin(TAU * 3.1 * tt) * Math.Sin(TAU * 0.7 * tt)));
            return B(4.5).At(body, 0, 1).At(hiss, 0, 0.4).Win(0.003, 0.8);
        }

        static float[] PadCharge()          // steadily rising tone for hold-to-confirm
        {
            int n = S(1.0); var o = new float[n]; double ph = 0;
            for (int i = 0; i < n; i++)
            {
                double x = (double)i / n; ph += TAU * 220 * Math.Pow(3, x) / SR;
                o[i] = (float)((Math.Sin(ph) + 0.25 * Math.Sin(2 * ph) + 0.08 * Math.Sin(3 * ph)) * (0.45 + 0.55 * x) * (1 + 0.10 * Math.Sin(TAU * (6 + 5 * x) * x)));
            }
            return o.Win(0.02, 0.03);
        }

        static float[] MirrorCrack()        // sharp crack + micro-cracks + brief resonant ring
        {
            var o = B(0.7); var r = new Rng(61);
            o.At(Noise(0.05, 62).Hp(1800).Lp(7500).Dec(0.004, 0.0005), 0, 1.0).At(Osc(0.08, 400, 180, 0, 0.5).Dec(0.012, 0.001), 0, 0.3);
            for (int k = 0; k < 4; k++) o.At(Noise(0.02, (ulong)(63 + k)).Hp(2500).Lp(7500).Dec(0.002, 0.0004), r.R(0.012, 0.11), r.R(0.2, 0.5));
            foreach (double f in new[] { 2093.0, 3150, 4410, 5320 }) o.At(Bell(f * r.R(0.97, 1.03), r.R(0.06, 0.13), SINE, 0.001), 0.002, r.R(0.12, 0.25));
            return o;
        }

        static float[] MirrorShatter()      // burst + ~90 tinkling shards thinning out over two seconds
        {
            var o = B(2.4); var r = new Rng(71);
            o.At(Noise(0.3, 72).Hp(1200).Lp(7500).Dec(0.05, 0.001), 0, 1.0).At(Noise(0.2, 73).Lp(600).Dec(0.04, 0.002), 0, 0.5);
            for (int k = 0; k < 90; k++)
            {
                double t = Math.Min(2.2, 0.02 - 0.55 * Math.Log(1 - r.U() * 0.97)), f = 1800 * Math.Pow(2, r.U() * 1.9);
                o.At(Bell(f, r.R(0.015, 0.07), new double[] { 1, 1, 2.76, 0.3 }, 0.0008), t, r.R(0.05, 0.22) * Math.Exp(-t / 1.2));
            }
            return o.Reverb(0.9, 0.15, 0.3).Lp(8000).Win(0.001, 0.4);
        }

        static float[] DoubleFade()         // a struck hollow chord + reverb, played backwards: swells, then cuts to silence
        {
            var x = B(1.52).At(Bell(220, 0.5, HOLLOW), 0, 1).At(Bell(329.63, 0.45, HOLLOW), 0, 0.7).At(Bell(659.26, 0.3, SINE), 0, 0.2).Reverb(1.6, 0.7, 0.3).Flip();
            return B(1.6).At(x.Env(t => Math.Pow(t / 1.52, 1.5)).Win(0.01, 0.012), 0, 1);
        }

        static float[] BootChime()          // soft glassy Fmaj9 bloom
        {
            var o = B(2.8); string[] ns = "F3 C4 A4 E5 G5 C6".Split(' ');
            for (int k = 0; k < ns.Length; k++)
            {
                double t = 0.055 * k, f = F(ns[k]);
                o.At(Glass(f, 0.75 - 0.05 * k, 0.6, 0.012), t, 0.5 - 0.04 * k).At(Add(f, 1.2, 0.25, 1.2, CHIME), t, 0.13);
            }
            return o.Reverb(2.4, 0.4).Win(0.002, 0.5);
        }

        static float[] WakeSwell()          // airy swell, filter opening 180 Hz -> 7 kHz
        {
            var nz = Noise(3.5, 81, 1).FiltF(0, i => 180 * Math.Pow(7000.0 / 180, Math.Pow(Math.Min(1, i / (3.0 * SR)), 1.3)), 0.9);
            var o = B(3.5).At(nz, 0, 0.8);
            foreach (var nn in "F3 C4 G4 A4".Split(' ')) o.At(Add(F(nn), 2.2, 2.2, 1.3, WARM), 0, 0.10);
            return o.Env(t => Math.Pow(Cos01(t / 2.9), 1.6) * (1 - Cos01((t - 2.9) / 0.6)));
        }

        static float[] TransitionWhoosh()   // rising band-passed noise into a soft sub drop
        {
            var nz = Noise(1.6, 82, 1).FiltF(2, i => 250 * Math.Pow(22, Math.Pow(Math.Min(1, i / (1.1 * SR)), 1.4)), 1.6)
                .Env(t => t < 1.1 ? Math.Pow(t / 1.1, 2) : Math.Exp(-(t - 1.1) / 0.12));
            return B(1.6).At(nz, 0, 1).At(Osc(0.5, 95, 38, 0, 0.6).Dec(0.16, 0.01), 1.05, 0.9).At(Noise(0.5, 86).Hp(3000).Lp(7000).Dec(0.12, 0.01), 1.1, 0.25);
        }

        static float[] GateOpen()           // massive door: rumble + clunk + pneumatic release + rising bright tone
        {
            var o = B(3.2);
            o.At(Noise(3.2, 83, 2).Lp(110).Win(0.5, 1.2), 0, 0.9).At(Noise(3.2, 87, 1).Lp(320).Win(0.5, 1.4), 0, 0.45).At(Osc(3.2, 38, 46).Win(0.4, 1.2), 0, 0.35).At(Osc(3.2, 57, 61).Win(0.6, 1.4), 0, 0.2);
            o.At(Osc(0.2, 120, 50, 0, 0.5).Dec(0.05, 0.003), 0.25, 0.8).At(Noise(0.9, 84).Hp(1500).Lp(6500).Dec(0.22, 0.015), 0.3, 0.45);
            var tone = B(2.0).At(Osc(2.0, 392, 587.33), 0, 1).At(Osc(2.0, 784, 1174.66), 0, 0.3).Win(0.9, 0.9);
            o.At(tone, 1.1, 0.3).At(Glass(F("D6"), 0.4, 0.5), 2.0, 0.08).At(Glass(F("A6"), 0.4, 0.5), 2.2, 0.06);
            return o.Reverb(1.8, 0.25).Win(0.003, 0.5);
        }

        static float[] ExitReveal()         // warm hopeful rising shimmer (Eb add9)
        {
            var o = B(3.0); string[] ns = "Eb4 G4 Bb4 F5 G5 Bb5 Eb6 F6 G6".Split(' ');
            for (int k = 0; k < ns.Length; k++) o.At(Glass(F(ns[k]), 0.6, 0.5, 0.006), 0.08 * k, 0.30 - 0.02 * k);
            foreach (var nn in "Eb3 Bb3 G4 F5".Split(' ')) o.At(Add(F(nn), 1.4, 1.0, 1.4, WARM), 0, 0.12);
            o.At(Add(F("Bb6"), 1.2, 0.8, 1.0, SINE).Env(t => 0.6 + 0.4 * Math.Sin(TAU * 7 * t)), 0.5, 0.03).At(Add(F("Eb7"), 1.2, 0.8, 1.0, SINE).Env(t => 0.6 + 0.4 * Math.Sin(TAU * 8.3 * t)), 0.7, 0.025);
            return o.Reverb(2.5, 0.4).Win(0.002, 0.6);
        }

        static float[] Glitch4()            // static tear: noise with a growing sample-hold and jagged level steps
        {
            int n = S(0.35); var r = new Rng(94); var o = Noise(0.35, 95).Filt(2, 6000, 800, 0.9); int slot = S(0.02); double lvl = 1;
            for (int i = 0; i < n; )
            {
                int hold = 1 + (int)(36 * Math.Pow((double)i / n, 1.3)); float h = o[i];
                for (int k = 0; k < hold && i < n; k++, i++) { if (i % slot == 0) lvl = r.R(0.2, 1.0) * (1 - 0.6 * i / (double)n); o[i] = (float)(h * lvl); }
            }
            return o.Lp4(7500).Win(0.001, 0.03);
        }

        static float[] Crash()              // stuttering buzz collapsing in pitch, power-down thump, short quiet tail
        {
            int n = S(1.75); var bz = new float[n]; double ph = 0, ph2 = 0, gp = 0, gs = 0;
            for (int i = 0; i < n; i++)
            {
                double x = (double)i / n, dt = 230 * Math.Pow(32.0 / 230, Math.Pow(x, 0.8)) / SR;
                ph = Frac(ph + dt); ph2 = Frac(ph2 + dt / 2); gp = Frac(gp + (26 - 20 * x) / SR);
                gs += 0.02 * ((gp < 0.6 ? 1 : 0) - gs);                                           // stutter gate (slowing down), smoothed ~1 ms
                bz[i] = (float)((0.6 * Wave(2, ph, dt) + 0.4 * Wave(3, ph2, dt / 2)) * gs * (1 - 0.3 * x));
            }
            for (int i = 0; i < n; )
            {
                int hold = 2 + (int)(14.0 * i / n); float h = (float)(Math.Round(bz[i] * 16) / 16);
                for (int k = 0; k < hold && i < n; k++, i++) bz[i] = h;
            }
            bz.Lp(6000).Win(0.002, 0.03);
            return B(2.8).At(bz, 0, 0.8).At(Osc(0.6, 85, 28, 0, 0.5).Dec(0.16, 0.004), 1.72, 1.0)
                .At(Noise(1.0, 96, 1).Lp(1500).Dec(0.3, 0.02), 1.78, 0.10).At(Osc(1.0, 50, 46).Dec(0.35, 0.03), 1.78, 0.08);
        }
    }
}
