$csharpCode = @'
using System;
using System.IO;
using System.Text;

public static class TinkerSfxGenerator
{
    private const int SR = 44100;
    private static readonly Random Rng = new Random(3301);

    public static void GenerateAll(string outDir)
    {
        Directory.CreateDirectory(outDir);
        Console.WriteLine("Generating 11 clean PCM16 WAV files into: " + outDir);

        Save(outDir, "WandCast_Arcane",      SfxWandCastArcane());
        Save(outDir, "WandCast_Heavy",       SfxWandCastHeavy());
        Save(outDir, "Blink_Nolla",          SfxBlinkNolla());
        Save(outDir, "CircleOfVigour_Chime", SfxCircleOfVigourChime());
        Save(outDir, "OmegaSaw_Spin",        SfxOmegaSawSpin());
        Save(outDir, "OmegaSaw_Return",      SfxOmegaSawReturn());
        Save(outDir, "BlackHole_Launch",     SfxBlackHoleLaunch());
        Save(outDir, "BlackHole_Implode",    SfxBlackHoleImplode());
        Save(outDir, "LuminousDrill_Beam",   SfxLuminousDrillBeam());
        Save(outDir, "Trigger_Detonate",     SfxTriggerDetonate());
        Save(outDir, "Wand_Explosion",       SfxWandExplosion());

        Console.WriteLine("Done! Rebuild helluvia01 in tModLoader.");
    }

    private static double Clamp(double v, double lo, double hi)
    {
        if (v < lo) return lo;
        if (v > hi) return hi;
        return v;
    }

    private static double[] WhiteNoise(int n)
    {
        double[] buf = new double[n];
        for (int i = 0; i < n; i++)
            buf[i] = Rng.NextDouble() * 2.0 - 1.0;
        return buf;
    }

    private static double EnvAD(double t, double dur, double attack, double decayPow)
    {
        double a = Clamp(t / Math.Max(attack, 1e-5), 0.0, 1.0);
        double d = Math.Pow(Clamp(1.0 - Math.Max(t - attack, 0.0) / Math.Max(dur - attack, 1e-5), 0.0, 1.0), decayPow);
        return a * d;
    }

    private static double SawWave(double phase)
    {
        double s = 0.0;
        for (int k = 1; k <= 6; k++)
            s += Math.Sin(k * phase) / k;
        return s * 0.65;
    }

    private static double Sat(double x, double drive)
    {
        return Math.Tanh(x * drive) / Math.Tanh(drive);
    }

    private static double[] Biquad(double[] input, double cutoffHz, bool highPass, double q)
    {
        double w0 = 2.0 * Math.PI * Clamp(cutoffHz, 20.0, SR * 0.45) / SR;
        double cosW0 = Math.Cos(w0);
        double sinW0 = Math.Sin(w0);
        double alpha = sinW0 / (2.0 * q);

        double b0, b1, b2;
        if (highPass)
        {
            b0 = (1.0 + cosW0) * 0.5;
            b1 = -(1.0 + cosW0);
            b2 = (1.0 + cosW0) * 0.5;
        }
        else
        {
            b0 = (1.0 - cosW0) * 0.5;
            b1 = 1.0 - cosW0;
            b2 = (1.0 - cosW0) * 0.5;
        }

        double a0 = 1.0 + alpha;
        double a1 = -2.0 * cosW0;
        double a2 = 1.0 - alpha;

        b0 /= a0; b1 /= a0; b2 /= a0;
        a1 /= a0; a2 /= a0;

        int n = input.Length;
        double[] output = new double[n];
        double x1 = 0.0, x2 = 0.0, y1 = 0.0, y2 = 0.0;

        for (int i = 0; i < n; i++)
        {
            double x0 = input[i];
            double y0 = b0 * x0 + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
            output[i] = y0;
            x2 = x1; x1 = x0;
            y2 = y1; y1 = y0;
        }
        return output;
    }

    private static double[] BandPass(double[] input, double lowHz, double highHz)
    {
        double[] s = input;
        if (lowHz > 0.0)
        {
            s = Biquad(s, lowHz, true, 0.7071);
            s = Biquad(s, lowHz, true, 0.7071);
        }
        if (highHz > 0.0)
        {
            s = Biquad(s, highHz, false, 0.7071);
            s = Biquad(s, highHz, false, 0.7071);
        }
        return s;
    }

    private static double[][] StereoReverb(double[] mono, double wet, double darkHz)
    {
        int n = mono.Length;
        double[] tailL = new double[n];
        double[] tailR = new double[n];

        double[] dL = { 0.013, 0.029, 0.053, 0.089, 0.141, 0.211 };
        double[] dR = { 0.017, 0.037, 0.067, 0.107, 0.163, 0.239 };
        double[] amps = { 0.32, 0.24, 0.18, 0.13, 0.09, 0.06 };

        for (int k = 0; k < amps.Length; k++)
        {
            int shL = (int)(dL[k] * SR);
            int shR = (int)(dR[k] * SR);
            double a = amps[k];

            for (int i = shL; i < n; i++)
                tailL[i] += mono[i - shL] * a;
            for (int i = shR; i < n; i++)
                tailR[i] += mono[i - shR] * a;
        }

        tailL = BandPass(tailL, 90.0, darkHz);
        tailR = BandPass(tailR, 90.0, darkHz);

        double[] left = new double[n];
        double[] right = new double[n];
        for (int i = 0; i < n; i++)
        {
            left[i] = mono[i] + tailL[i] * wet;
            right[i] = mono[i] + tailR[i] * wet;
        }
        return new double[][] { left, right };
    }

    private static double[][] FinalizeStereo(double[][] st, double drive, double targetPeak)
    {
        double[] left = Biquad(st[0], 24.0, true, 0.7071);
        double[] right = Biquad(st[1], 24.0, true, 0.7071);
        int n = left.Length;

        int fadeIn = Math.Min((int)(0.0025 * SR), n / 10);
        int fadeOut = Math.Min((int)(0.025 * SR), n / 4);
        double peak = 1e-6;

        for (int i = 0; i < n; i++)
        {
            double l = Sat(left[i], drive);
            double r = Sat(right[i], drive);

            if (i < fadeIn && fadeIn > 1)
            {
                double f = i / (double)(fadeIn - 1);
                l *= f; r *= f;
            }
            if (i >= n - fadeOut && fadeOut > 1)
            {
                double f = (n - 1 - i) / (double)(fadeOut - 1);
                l *= f; r *= f;
            }

            left[i] = l;
            right[i] = r;
            double al = Math.Abs(l);
            double ar = Math.Abs(r);
            if (al > peak) peak = al;
            if (ar > peak) peak = ar;
        }

        double gain = targetPeak / peak;
        for (int i = 0; i < n; i++)
        {
            left[i] = Clamp(left[i] * gain, -1.0, 1.0);
            right[i] = Clamp(right[i] * gain, -1.0, 1.0);
        }
        return new double[][] { left, right };
    }

    private static void Save(string outDir, string name, double[][] st)
    {
        string path = Path.Combine(outDir, name + ".wav");
        double[] left = st[0];
        double[] right = st[1];
        int n = left.Length;
        int dataBytes = n * 4;

        using (FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write))
        using (BinaryWriter bw = new BinaryWriter(fs))
        {
            bw.Write(Encoding.ASCII.GetBytes("RIFF"));
            bw.Write((uint)(36 + dataBytes));
            bw.Write(Encoding.ASCII.GetBytes("WAVE"));

            bw.Write(Encoding.ASCII.GetBytes("fmt "));
            bw.Write((uint)16);
            bw.Write((ushort)1);
            bw.Write((ushort)2);
            bw.Write((uint)SR);
            bw.Write((uint)(SR * 4));
            bw.Write((ushort)4);
            bw.Write((ushort)16);

            bw.Write(Encoding.ASCII.GetBytes("data"));
            bw.Write((uint)dataBytes);

            for (int i = 0; i < n; i++)
            {
                bw.Write((short)Math.Round(left[i] * 32767.0));
                bw.Write((short)Math.Round(right[i] * 32767.0));
            }
        }

        Console.WriteLine(string.Format("  [OK] {0}.wav ({1:0.00}s)", name, n / (double)SR));
    }

    // =========================================================================
    // 11 ЗВУКОВ TINKER WANDS
    // =========================================================================

    private static double[][] SfxWandCastArcane()
    {
        double dur = 0.36;
        int n = (int)(SR * dur);
        double[] air = BandPass(WhiteNoise(n), 1400.0, 7200.0);
        double[] mono = new double[n];
        double phSub = 0.0, phSnap = 0.0;

        for (int i = 0; i < n; i++)
        {
            double t = i / (double)SR;
            double fSub = Math.Max(44.0, 190.0 * Math.Pow(46.0 / 190.0, t / 0.16));
            phSub += 2.0 * Math.PI * fSub / SR;
            double sub = Math.Sin(phSub) * EnvAD(t, dur, 0.004, 3.8) * 0.95;

            double fSnap = 520.0 * Math.Exp(-t * 6.0) + 140.0;
            phSnap += 2.0 * Math.PI * fSnap / SR;
            double fm = Math.Sin(2.0 * Math.PI * 340.0 * t) * 2.4 * Math.Exp(-t * 24.0);
            double snap = Math.Sin(phSnap + fm) * EnvAD(t, dur, 0.002, 5.5) * 0.45;

            mono[i] = sub + snap + air[i] * EnvAD(t, dur, 0.003, 4.5) * 0.65;
        }
        return FinalizeStereo(StereoReverb(mono, 0.28, 3200.0), 1.9, 0.94);
    }

    private static double[][] SfxWandCastHeavy()
    {
        double dur = 0.68;
        int n = (int)(SR * dur);
        double[] crunch = BandPass(WhiteNoise(n), 180.0, 2400.0);
        double[] crack = BandPass(WhiteNoise(n), 2500.0, 9000.0);
        double[] mono = new double[n];
        double phSub = 0.0, phMet = 0.0;

        for (int i = 0; i < n; i++)
        {
            double t = i / (double)SR;
            double fSub = 165.0 * Math.Pow(30.0 / 165.0, Clamp(t / 0.38, 0.0, 1.0));
            phSub += 2.0 * Math.PI * fSub / SR;
            double sub = Sat(Math.Sin(phSub) * 1.3, 2.6) * EnvAD(t, dur, 0.005, 2.2) * 1.15;

            phMet += 2.0 * Math.PI * 210.0 / SR;
            double fm = Math.Sin(2.0 * Math.PI * 573.0 * t) * 3.2 * Math.Exp(-t * 14.0);
            double met = Math.Sin(phMet + fm) * EnvAD(t, dur, 0.002, 4.0) * 0.55;

            mono[i] = sub + met + crunch[i] * EnvAD(t, dur, 0.004, 3.2) * 0.85 + crack[i] * EnvAD(t, dur, 0.001, 10.0) * 0.70;
        }
        return FinalizeStereo(StereoReverb(mono, 0.40, 1900.0), 2.4, 0.94);
    }

    private static double[][] SfxBlinkNolla()
    {
        double dur = 0.48;
        int n = (int)(SR * dur);
        int splitSuck = (int)(0.11 * SR);
        int gapEnd = (int)(0.128 * SR);
        double[] mono = new double[n];

        double[] suckAir = BandPass(WhiteNoise(splitSuck), 450.0, 4200.0);
        double phSuck = 0.0;
        for (int i = 0; i < splitSuck; i++)
        {
            double u = i / (double)(splitSuck - 1);
            double env = Math.Pow(u, 2.4);
            phSuck += 2.0 * Math.PI * (38.0 + 95.0 * u * u) / SR;
            mono[i] = suckAir[i] * env * 0.75 + Math.Sin(phSuck) * env * 0.65;
        }

        int n2 = n - gapEnd;
        double dur2 = n2 / (double)SR;
        double[] spark = BandPass(WhiteNoise(n2), 2200.0, 10500.0);
        double phTear = 0.0, phZip = 0.0;

        for (int i = 0; i < n2; i++)
        {
            double t = i / (double)SR;
            double fTear = 240.0 * Math.Pow(42.0 / 240.0, Clamp(t / 0.14, 0.0, 1.0));
            phTear += 2.0 * Math.PI * fTear / SR;
            double sub = Math.Sin(phTear) * EnvAD(t, dur2, 0.002, 3.0) * 1.15;

            double fZip = 2200.0 * Math.Exp(-t * 18.0) + 180.0;
            phZip += 2.0 * Math.PI * fZip / SR;
            double zip = Math.Sin(phZip + Math.Sin(2.0 * Math.PI * 620.0 * t) * 2.0) * EnvAD(t, dur2, 0.001, 5.2) * 0.55;

            mono[gapEnd + i] = sub + zip + spark[i] * EnvAD(t, dur2, 0.001, 4.8) * 0.80;
        }
        return FinalizeStereo(StereoReverb(mono, 0.32, 4500.0), 2.0, 0.94);
    }

    private static double[][] SfxCircleOfVigourChime()
    {
        double dur = 1.25;
        int n = (int)(SR * dur);
        double[] freqs = { 73.42, 146.83, 220.00, 329.63, 349.23, 440.00, 659.25 };
        double[] amps  = { 0.55,  0.45,   0.38,   0.30,   0.25,   0.22,   0.14 };

        double[] left = new double[n];
        double[] right = new double[n];
        double[] mid = new double[n];
        double[] shim = BandPass(WhiteNoise(n), 2800.0, 8500.0);

        for (int i = 0; i < n; i++)
        {
            double t = i / (double)SR;
            double l = 0.0, r = 0.0;
            for (int k = 0; k < freqs.Length; k++)
            {
                double det = (k % 2 == 0) ? 1.0035 : 0.9965;
                double lfo = 1.0 + 0.004 * Math.Sin(2.0 * Math.PI * (2.6 + k * 0.4) * t);
                double env = EnvAD(t, dur, 0.045 + k * 0.012, 1.65 + k * 0.15) * amps[k];
                l += Math.Sin(2.0 * Math.PI * freqs[k] * lfo * t) * env;
                r += Math.Sin(2.0 * Math.PI * (freqs[k] * det) * lfo * t + 0.4 * k) * env;
            }
            double sEnv = EnvAD(t, dur, 0.06, 2.2) * 0.14;
            l += shim[i] * sEnv;
            r += shim[(i + 310) % n] * sEnv;

            left[i] = l;
            right[i] = r;
            mid[i] = (l + r) * 0.5;
        }

        double[][] rev = StereoReverb(mid, 0.50, 4200.0);
        for (int i = 0; i < n; i++)
        {
            left[i] = left[i] * 0.65 + rev[0][i] * 0.55;
            right[i] = right[i] * 0.65 + rev[1][i] * 0.55;
        }
        return FinalizeStereo(new double[][] { left, right }, 1.25, 0.94);
    }

    private static double[][] SfxOmegaSawSpin()
    {
        double dur = 0.62;
        int n = (int)(SR * dur);
        double[] bladeRaw = new double[n];
        double[] subBuf = new double[n];
        double[] sparks = BandPass(WhiteNoise(n), 1600.0, 9200.0);
        double phBase = 0.0, phSub = 0.0;

        for (int i = 0; i < n; i++)
        {
            double t = i / (double)SR;
            double f = 95.0 + 185.0 * (1.0 - Math.Exp(-t * 7.0));
            phBase += 2.0 * Math.PI * f / SR;
            phSub += 2.0 * Math.PI * (f * 0.5) / SR;
            double mod = Math.Sin(2.0 * Math.PI * (f * 2.73) * t) * 4.5 + Math.Sin(2.0 * Math.PI * (f * 5.14) * t) * 2.0;

            bladeRaw[i] = SawWave(phBase + mod);
            subBuf[i] = Math.Sin(phSub) * EnvAD(t, dur, 0.02, 1.8) * 0.85;
        }

        double[] blade = BandPass(bladeRaw, 140.0, 6800.0);
        double[] mono = new double[n];
        for (int i = 0; i < n; i++)
        {
            double t = i / (double)SR;
            double b = blade[i] * EnvAD(t, dur, 0.03, 1.5) * 0.78;
            double sp = sparks[i] * (0.5 + 0.5 * Math.Sin(2.0 * Math.PI * 48.0 * t)) * EnvAD(t, dur, 0.015, 2.0) * 0.55;
            mono[i] = Sat(b + subBuf[i], 2.6) + sp;
        }
        return FinalizeStereo(StereoReverb(mono, 0.30, 3800.0), 2.2, 0.94);
    }

    private static double[][] SfxOmegaSawReturn()
    {
        double dur = 0.78;
        int n = (int)(SR * dur);
        double[] screechRaw = new double[n];
        double[] braamBuf = new double[n];
        double[] air = BandPass(WhiteNoise(n), 700.0, 7800.0);
        double phSub = 0.0, phScr = 0.0;

        for (int i = 0; i < n; i++)
        {
            double t = i / (double)SR;
            double fSub = 115.0 * Math.Pow(29.0 / 115.0, Clamp(t / 0.55, 0.0, 1.0));
            phSub += 2.0 * Math.PI * fSub / SR;
            braamBuf[i] = Sat(SawWave(phSub) * 1.4, 3.0) * EnvAD(t, dur, 0.012, 1.7) * 1.15;

            double fScr = 920.0 * Math.Pow(380.0 / 920.0, t / dur) + 45.0 * Math.Sin(2.0 * Math.PI * 36.0 * t);
            phScr += 2.0 * Math.PI * fScr / SR;
            double fm = Math.Sin(2.0 * Math.PI * (fScr * 1.618) * t) * 5.2;
            screechRaw[i] = Math.Sin(phScr + fm);
        }

        double[] screech = BandPass(screechRaw, 450.0, 6500.0);
        double[] mono = new double[n];
        for (int i = 0; i < n; i++)
        {
            double t = i / (double)SR;
            mono[i] = braamBuf[i] + screech[i] * EnvAD(t, dur, 0.008, 2.1) * 0.65 + air[i] * EnvAD(t, dur, 0.005, 2.8) * 0.75;
        }
        return FinalizeStereo(StereoReverb(mono, 0.45, 3000.0), 2.5, 0.94);
    }

    private static double[][] SfxBlackHoleLaunch()
    {
        double dur = 1.05;
        int n = (int)(SR * dur);
        double[] rumble = BandPass(WhiteNoise(n), 35.0, 420.0);
        double[] swirl = BandPass(WhiteNoise(n), 280.0, 1800.0);
        double[] mono = new double[n];
        double phSub = 0.0;

        for (int i = 0; i < n; i++)
        {
            double t = i / (double)SR;
            double fSub = 115.0 * Math.Pow(26.0 / 115.0, Clamp(t / 0.72, 0.0, 1.0));
            phSub += 2.0 * Math.PI * fSub / SR;
            double sub = Math.Sin(phSub) * EnvAD(t, dur, 0.04, 1.5) * 1.35;

            double wobble = 0.65 + 0.35 * Math.Sin(2.0 * Math.PI * (7.5 + 8.0 * t) * t);
            double r = rumble[i] * wobble * EnvAD(t, dur, 0.06, 1.6) * 1.05;
            double sw = swirl[i] * EnvAD(t, dur, 0.14, 1.8) * 0.55;
            mono[i] = Sat(sub + r, 2.4) + sw;
        }
        return FinalizeStereo(StereoReverb(mono, 0.52, 1500.0), 2.2, 0.94);
    }

    private static double[][] SfxBlackHoleImplode()
    {
        double dur = 1.05;
        int n = (int)(SR * dur);
        int suckEnd = (int)(0.18 * SR);
        int gapEnd = (int)(0.198 * SR);
        double[] mono = new double[n];

        double[] suckNoise = BandPass(WhiteNoise(suckEnd), 160.0, 3200.0);
        double phSuck = 0.0;
        for (int i = 0; i < suckEnd; i++)
        {
            double u = i / (double)(suckEnd - 1);
            double env = Math.Pow(u, 2.6);
            phSuck += 2.0 * Math.PI * (35.0 + 130.0 * u * u) / SR;
            mono[i] = suckNoise[i] * env * 0.90 + Math.Sin(phSuck) * env * 0.85;
        }

        int n2 = n - gapEnd;
        double dur2 = n2 / (double)SR;
        double[] roar = BandPass(WhiteNoise(n2), 45.0, 950.0);
        double[] shatter = BandPass(WhiteNoise(n2), 2800.0, 11000.0);
        double phBoom = 0.0, phGlass = 0.0;

        for (int i = 0; i < n2; i++)
        {
            double t = i / (double)SR;
            double fBoom = 195.0 * Math.Pow(24.0 / 195.0, Clamp(t / 0.45, 0.0, 1.0));
            phBoom += 2.0 * Math.PI * fBoom / SR;
            double boom = Sat(Math.Sin(phBoom) * 1.5, 3.0) * EnvAD(t, dur2, 0.003, 1.75) * 1.35;

            phGlass += 2.0 * Math.PI * 1340.0 / SR;
            double glass = Math.Sin(phGlass + Math.Sin(2.0 * Math.PI * 2190.0 * t) * 3.0) * EnvAD(t, dur2, 0.002, 5.5) * 0.35;

            mono[gapEnd + i] = boom + roar[i] * EnvAD(t, dur2, 0.004, 2.0) * 1.05 + shatter[i] * EnvAD(t, dur2, 0.002, 3.8) * 0.65 + glass;
        }
        return FinalizeStereo(StereoReverb(mono, 0.55, 2100.0), 2.5, 0.94);
    }

    private static double[][] SfxLuminousDrillBeam()
    {
        double dur = 0.42;
        int n = (int)(SR * dur);
        double[] plasmaRaw = new double[n];
        double[] sizzle = BandPass(WhiteNoise(n), 3000.0, 11000.0);
        double phZip = 0.0, phPl = 0.0, phHum = 0.0;

        double[] zipBuf = new double[n];
        double[] humBuf = new double[n];
        for (int i = 0; i < n; i++)
        {
            double t = i / (double)SR;
            double fZip = 2800.0 * Math.Pow(220.0 / 2800.0, Clamp(t / 0.055, 0.0, 1.0));
            phZip += 2.0 * Math.PI * fZip / SR;
            zipBuf[i] = Math.Sin(phZip) * EnvAD(t, dur, 0.001, 7.0) * 0.85;

            phPl += 2.0 * Math.PI * 160.0 / SR;
            plasmaRaw[i] = SawWave(phPl + Math.Sin(2.0 * Math.PI * 640.0 * t) * 3.4);

            phHum += 2.0 * Math.PI * 72.0 / SR;
            humBuf[i] = Math.Sin(phHum) * EnvAD(t, dur, 0.005, 2.4) * 0.75;
        }

        double[] plasma = BandPass(plasmaRaw, 120.0, 7600.0);
        double[] mono = new double[n];
        for (int i = 0; i < n; i++)
        {
            double t = i / (double)SR;
            mono[i] = zipBuf[i] + plasma[i] * EnvAD(t, dur, 0.004, 2.2) * 0.72 + humBuf[i] + sizzle[i] * EnvAD(t, dur, 0.003, 3.0) * 0.50;
        }
        return FinalizeStereo(StereoReverb(mono, 0.25, 4500.0), 2.1, 0.94);
    }

    private static double[][] SfxTriggerDetonate()
    {
        double dur = 0.32;
        int n = (int)(SR * dur);
        double[] highs = BandPass(WhiteNoise(n), 3200.0, 12000.0);
        double[] mono = new double[n];
        double phPunch = 0.0, phCrys = 0.0;

        for (int i = 0; i < n; i++)
        {
            double t = i / (double)SR;
            double fP = 240.0 * Math.Pow(58.0 / 240.0, Clamp(t / 0.09, 0.0, 1.0));
            phPunch += 2.0 * Math.PI * fP / SR;
            double punch = Math.Sin(phPunch) * EnvAD(t, dur, 0.001, 4.2) * 0.90;

            phCrys += 2.0 * Math.PI * 1120.0 / SR;
            double fm = Math.Sin(2.0 * Math.PI * 1790.0 * t) * 4.0 * Math.Exp(-t * 28.0);
            double crys = Math.Sin(phCrys + fm) * EnvAD(t, dur, 0.001, 6.0) * 0.60;

            mono[i] = punch + crys + highs[i] * EnvAD(t, dur, 0.001, 7.5) * 0.65;
        }
        return FinalizeStereo(StereoReverb(mono, 0.30, 5000.0), 1.8, 0.94);
    }

    private static double[][] SfxWandExplosion()
    {
        double dur = 0.88;
        int n = (int)(SR * dur);
        double[] crack = BandPass(WhiteNoise(n), 900.0, 9000.0);
        double[] body = BandPass(WhiteNoise(n), 45.0, 1150.0);
        double[] debris = BandPass(WhiteNoise(n), 1100.0, 3800.0);
        double[] mono = new double[n];
        double phSub = 0.0;

        for (int i = 0; i < n; i++)
        {
            double t = i / (double)SR;
            double fSub = 140.0 * Math.Pow(28.0 / 140.0, Clamp(t / 0.35, 0.0, 1.0));
            phSub += 2.0 * Math.PI * fSub / SR;
            double sub = Sat(Math.Sin(phSub) * 1.4, 2.8) * EnvAD(t, dur, 0.003, 1.9) * 1.35;

            mono[i] = crack[i] * EnvAD(t, dur, 0.001, 14.0) * 1.15
                    + sub
                    + body[i] * EnvAD(t, dur, 0.008, 2.2) * 1.15
                    + debris[i] * EnvAD(t, dur, 0.02, 3.2) * 0.50;
        }
        return FinalizeStereo(StereoReverb(mono, 0.48, 1700.0), 2.6, 0.94);
    }
}
'@

if (-not ("TinkerSfxGenerator" -as [type])) {
    Add-Type -TypeDefinition $csharpCode -Language CSharp
}

$outDir = Join-Path (Get-Location).Path "Content\Assets\Sounds\TinkerWands"
[TinkerSfxGenerator]::GenerateAll($outDir)