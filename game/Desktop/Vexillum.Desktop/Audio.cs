using System;
using System.Collections.Generic;
using System.IO;
using Raylib_cs;

namespace Vexillum.Desktop
{
    public enum Sfx
    {
        Click, Select, Order, Place, Complete, Trained, Regiment, Alert, Error, Clash, Arrow, Victory, Defeat, Worker,
    }

    /// <summary>
    /// Musica ed effetti sonori sintetizzati nel codice all'avvio (nessun file audio, nessuna licenza di terzi):
    /// liuto pizzicato (Karplus-Strong), bordone, tamburo a cornice, corni, campane e rumori filtrati.
    /// Se la scheda audio manca il gioco resta muto senza errori.
    /// </summary>
    public static class Audio
    {
        const int Rate = 22050;
        static bool _ok;
        static readonly Dictionary<Sfx, Sound[]> _sounds = new Dictionary<Sfx, Sound[]>();
        static readonly Dictionary<Sfx, int> _next = new Dictionary<Sfx, int>();
        static readonly Dictionary<Sfx, double> _lastPlayed = new Dictionary<Sfx, double>();
        static Music _music;
        static bool _musicLoaded;
        static unsafe byte* _musicData;
        static float _musicFade = 1f;

        public static bool Ready { get { return _ok; } }

        public static unsafe void Init()
        {
            try
            {
                Raylib.InitAudioDevice();
                _ok = Raylib.IsAudioDeviceReady();
            }
            catch (Exception) { _ok = false; }
            if (!_ok) return;
            try
            {
                Add(Sfx.Click, MakeClick(), 3);
                Add(Sfx.Select, MakeSelect(), 3);
                Add(Sfx.Order, MakeOrder(), 3);
                Add(Sfx.Place, MakePlace(), 2);
                Add(Sfx.Complete, MakeComplete(), 2);
                Add(Sfx.Trained, MakeTrained(), 2);
                Add(Sfx.Regiment, MakeHorn(new[] { 0, 7, 12 }, 0.16f), 2);
                Add(Sfx.Alert, MakeAlert(), 1);
                Add(Sfx.Error, MakeError(), 2);
                Add(Sfx.Clash, MakeClash(), 6);
                Add(Sfx.Arrow, MakeArrow(), 4);
                Add(Sfx.Victory, MakeHorn(new[] { 0, 4, 7, 12, 7, 12 }, 0.22f), 1);
                Add(Sfx.Defeat, MakeHorn(new[] { 0, -2, -5, -9 }, 0.32f), 1);
                Add(Sfx.Worker, MakeWorker(), 2);
                var wav = Wav(MakeMusic(), Rate);
                _musicData = (byte*)System.Runtime.InteropServices.NativeMemory.Alloc((nuint)wav.Length);
                for (int i = 0; i < wav.Length; i++) _musicData[i] = wav[i];
                sbyte* ext = stackalloc sbyte[] { (sbyte)'.', (sbyte)'w', (sbyte)'a', (sbyte)'v', 0 };
                _music = Raylib.LoadMusicStreamFromMemory(ext, _musicData, wav.Length);
                _music.Looping = true;
                _musicLoaded = true;
                Raylib.PlayMusicStream(_music);
            }
            catch (Exception) { }
            ApplyVolumes();
        }

        static float Vol(int v) { return Math.Clamp(v / 100f, 0f, 1f); }

        public static void ApplyVolumes()
        {
            if (!_ok) return;
            bool mute = Settings.MuteWhenUnfocused && !Raylib.IsWindowFocused();
            Raylib.SetMasterVolume(mute ? 0f : Vol(Settings.MasterVolume));
            if (_musicLoaded) Raylib.SetMusicVolume(_music, Vol(Settings.MusicVolume) * 0.6f * _musicFade);
        }

        /// <summary>Da chiamare a ogni fotogramma: alimenta la musica e segue il fuoco della finestra.</summary>
        public static void Update(bool inBattle)
        {
            if (!_ok) return;
            // In battaglia la musica si abbassa un poco: si sentono meglio scontri e avvisi
            float want = inBattle ? 0.55f : 1f;
            _musicFade += (want - _musicFade) * 0.02f;
            ApplyVolumes();
            if (_musicLoaded) Raylib.UpdateMusicStream(_music);
        }

        /// <summary>Suona un effetto; <paramref name="minGap"/> evita ripetizioni troppo fitte dello stesso suono.</summary>
        public static void Play(Sfx s, float volume = 1f, float pitch = 1f, float pan = 0.5f, double minGap = 0.04)
        {
            if (!_ok || !_sounds.TryGetValue(s, out var arr)) return;
            double now = Raylib.GetTime();
            if (_lastPlayed.TryGetValue(s, out double last) && now - last < minGap) return;
            _lastPlayed[s] = now;
            int i = _next[s];
            _next[s] = (i + 1) % arr.Length;
            var snd = arr[i];
            float cat = s == Sfx.Alert || s == Sfx.Victory || s == Sfx.Defeat ? Vol(Settings.AlertVolume) : Vol(Settings.SfxVolume);
            Raylib.SetSoundVolume(snd, Math.Clamp(volume * cat, 0f, 1f));
            Raylib.SetSoundPitch(snd, pitch);
            Raylib.SetSoundPan(snd, Math.Clamp(pan, 0f, 1f));
            Raylib.PlaySound(snd);
        }

        static unsafe void Add(Sfx s, float[] samples, int voices)
        {
            var pcm = new short[samples.Length];
            for (int i = 0; i < samples.Length; i++) pcm[i] = (short)(Math.Clamp(samples[i], -1f, 1f) * 32000f);
            Sound baseSound;
            fixed (short* p = pcm)
            {
                var w = new Wave { FrameCount = (uint)pcm.Length, SampleRate = Rate, SampleSize = 16, Channels = 1, Data = p };
                baseSound = Raylib.LoadSoundFromWave(w);
            }
            var arr = new Sound[voices];
            arr[0] = baseSound;
            for (int k = 1; k < voices; k++) arr[k] = Raylib.LoadSoundAlias(baseSound);
            _sounds[s] = arr;
            _next[s] = 0;
        }

        // ───────────── Sintesi ─────────────

        static uint _rng = 0x12345678u;
        static float Noise() { _rng ^= _rng << 13; _rng ^= _rng >> 17; _rng ^= _rng << 5; return (_rng & 0xFFFFFF) / (float)0x7FFFFF - 1f; }
        static float Freq(int semitonesFromA4) { return 440f * MathF.Pow(2f, semitonesFromA4 / 12f); }
        static float[] Buf(float seconds) { return new float[(int)(seconds * Rate)]; }

        static void Normalize(float[] b, float peak)
        {
            float m = 1e-6f;
            foreach (var v in b) m = Math.Max(m, Math.Abs(v));
            for (int i = 0; i < b.Length; i++) b[i] *= peak / m;
        }

        /// <summary>Campana: parziali inarmoniche che decadono.</summary>
        static void Bell(float[] b, int start, float f, float amp, float decay)
        {
            float[] ratio = { 1f, 2.0f, 2.76f, 4.07f, 5.4f };
            float[] gain = { 1f, 0.5f, 0.35f, 0.2f, 0.12f };
            for (int i = start; i < b.Length; i++)
            {
                float t = (i - start) / (float)Rate;
                float env = MathF.Exp(-t * decay) * Math.Min(1f, t * 400f);
                if (env < 1e-4f) break;
                float s = 0f;
                for (int k = 0; k < ratio.Length; k++) s += gain[k] * MathF.Sin(2f * MathF.PI * f * ratio[k] * t) * MathF.Exp(-t * decay * k * 0.4f);
                b[i] += amp * env * s;
            }
        }

        /// <summary>Corda pizzicata (Karplus-Strong).</summary>
        static void Pluck(float[] b, int start, float f, float amp, float damp = 0.996f)
        {
            int n = Math.Max(2, (int)(Rate / f));
            var ring = new float[n];
            for (int i = 0; i < n; i++) ring[i] = Noise();
            int idx = 0;
            float prev = 0f;
            for (int i = start; i < b.Length && i < start + Rate * 3; i++)
            {
                float v = ring[idx];
                float nv = damp * 0.5f * (v + prev);
                prev = v;
                ring[idx] = nv;
                idx = (idx + 1) % n;
                b[i] += amp * v;
            }
        }

        /// <summary>Corno: dente di sega addolcito con vibrato e attacco morbido.</summary>
        static void HornNote(float[] b, int start, int len, float f, float amp)
        {
            float phase = 0f, lp = 0f;
            for (int i = 0; i < len && start + i < b.Length; i++)
            {
                float t = i / (float)Rate;
                float vib = 1f + 0.006f * MathF.Sin(2f * MathF.PI * 5.5f * t);
                phase += f * vib / Rate;
                phase -= MathF.Floor(phase);
                float saw = 2f * phase - 1f;
                lp += 0.18f * (saw - lp);
                float env = Math.Min(1f, t * 25f) * Math.Min(1f, (len - i) / (Rate * 0.05f));
                b[start + i] += amp * env * (lp * 0.8f + 0.3f * MathF.Sin(2f * MathF.PI * phase));
            }
        }

        static void Drum(float[] b, int start, float f, float amp, float decay)
        {
            float lp = 0f;
            for (int i = start; i < b.Length; i++)
            {
                float t = (i - start) / (float)Rate;
                float env = MathF.Exp(-t * decay);
                if (env < 1e-4f) break;
                float pitch = f * (1f + 0.6f * MathF.Exp(-t * 30f));
                lp += 0.1f * (Noise() - lp);
                b[i] += amp * env * (MathF.Sin(2f * MathF.PI * pitch * t) + lp * 0.5f * MathF.Exp(-t * 25f));
            }
        }

        static float[] MakeClick()
        {
            var b = Buf(0.05f);
            for (int i = 0; i < b.Length; i++) { float t = i / (float)Rate; b[i] = MathF.Sin(2f * MathF.PI * 1800f * t) * MathF.Exp(-t * 120f); }
            Normalize(b, 0.4f); return b;
        }

        static float[] MakeSelect()
        {
            var b = Buf(0.12f);
            Drum(b, 0, 420f, 0.6f, 45f);
            Drum(b, (int)(0.04f * Rate), 560f, 0.4f, 50f);
            Normalize(b, 0.45f); return b;
        }

        static float[] MakeOrder()
        {
            var b = Buf(0.22f);
            HornNote(b, 0, (int)(0.08f * Rate), Freq(-5), 0.5f);
            HornNote(b, (int)(0.09f * Rate), (int)(0.12f * Rate), Freq(0), 0.5f);
            Normalize(b, 0.35f); return b;
        }

        static float[] MakePlace()
        {
            var b = Buf(0.6f);
            Drum(b, 0, 90f, 1f, 9f);
            for (int k = 0; k < 3; k++) Drum(b, (int)((0.15f + k * 0.13f) * Rate), 700f + k * 60f, 0.35f, 40f);
            Normalize(b, 0.55f); return b;
        }

        static float[] MakeComplete()
        {
            var b = Buf(1.6f);
            int[] notes = { 3, 7, 10, 15 };
            for (int k = 0; k < notes.Length; k++) Bell(b, (int)(k * 0.09f * Rate), Freq(notes[k]), 0.5f, 3.5f);
            Normalize(b, 0.5f); return b;
        }

        static float[] MakeTrained()
        {
            var b = Buf(0.5f);
            Pluck(b, 0, Freq(-9), 0.6f);
            Pluck(b, (int)(0.07f * Rate), Freq(-2), 0.5f);
            Normalize(b, 0.4f); return b;
        }

        static float[] MakeWorker()
        {
            var b = Buf(0.35f);
            Drum(b, 0, 900f, 0.5f, 35f);
            Drum(b, (int)(0.12f * Rate), 950f, 0.4f, 35f);
            Normalize(b, 0.35f); return b;
        }

        static float[] MakeHorn(int[] notes, float each)
        {
            var b = Buf(notes.Length * each + 0.4f);
            for (int k = 0; k < notes.Length; k++)
            {
                int len = (int)((k == notes.Length - 1 ? each * 2.2f : each * 0.95f) * Rate);
                HornNote(b, (int)(k * each * Rate), len, Freq(notes[k] - 12), 0.5f);
                HornNote(b, (int)(k * each * Rate), len, Freq(notes[k] - 5), 0.25f);
            }
            Normalize(b, 0.6f); return b;
        }

        static float[] MakeAlert()
        {
            // Tamburo di guerra (tre colpi) e corno basso a due note: inconfondibile
            var b = Buf(1.5f);
            for (int k = 0; k < 3; k++) Drum(b, (int)(k * 0.16f * Rate), 70f, 1f, 7f);
            HornNote(b, (int)(0.45f * Rate), (int)(0.35f * Rate), Freq(-17), 0.8f);
            HornNote(b, (int)(0.82f * Rate), (int)(0.6f * Rate), Freq(-19), 0.8f);
            Normalize(b, 0.8f); return b;
        }

        static float[] MakeError()
        {
            var b = Buf(0.3f);
            for (int k = 0; k < 2; k++)
                for (int i = 0; i < (int)(0.09f * Rate); i++)
                {
                    float t = i / (float)Rate;
                    int j = (int)(k * 0.13f * Rate) + i;
                    b[j] += (MathF.Sin(2f * MathF.PI * 180f * t) > 0 ? 0.5f : -0.5f) * MathF.Exp(-t * 18f);
                }
            float lp = 0f;
            for (int i = 0; i < b.Length; i++) { lp += 0.25f * (b[i] - lp); b[i] = lp; }
            Normalize(b, 0.35f); return b;
        }

        static float[] MakeClash()
        {
            // Spade che cozzano: parziali metalliche inarmoniche brevi più un fruscio
            var b = Buf(0.4f);
            Bell(b, 0, 1350f, 0.5f, 14f);
            Bell(b, (int)(0.004f * Rate), 2210f, 0.35f, 18f);
            for (int i = 0; i < (int)(0.05f * Rate); i++) b[i] += Noise() * 0.4f * (1f - i / (0.05f * Rate));
            Normalize(b, 0.5f); return b;
        }

        static float[] MakeArrow()
        {
            var b = Buf(0.25f);
            float lp = 0f, hp = 0f;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)Rate;
                float n = Noise();
                lp += 0.35f * (n - lp);
                hp = n - lp;
                b[i] = hp * MathF.Sin(MathF.PI * Math.Min(1f, t / 0.25f)) * 0.6f;
            }
            Normalize(b, 0.25f); return b;
        }

        /// <summary>
        /// Musica di sottofondo: brano modale (re dorico) di 32 battute a 84 bpm per liuto, bordone di quinta e tamburo a cornice,
        /// generato con un seme fisso: è sempre lo stesso brano, in ciclo.
        /// </summary>
        static float[] MakeMusic()
        {
            const float bpm = 84f;
            float beat = 60f / bpm;
            int bars = 32;
            var b = Buf(bars * 4 * beat + 0.01f);
            // Re dorico, in semitoni da La4: re3 = -19
            int[] scale = { 0, 2, 3, 5, 7, 9, 10, 12, 14, 15, 17 };
            int root = -19;
            // Progressione (gradi della scala per il basso), 8 battute ripetute con variazioni
            int[] prog = { 0, 0, 6, 6, 3, 3, 4, 4, 0, 0, 5, 5, 3, 4, 0, 0 };
            uint seed = 7;
            int Rnd(int n) { seed = seed * 1664525u + 1013904223u; return (int)((seed >> 16) % (uint)n); }

            // Bordone continuo (re e la), che respira lentamente
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)Rate;
                float breathe = 0.6f + 0.4f * MathF.Sin(2f * MathF.PI * t / (beat * 16f));
                b[i] += 0.05f * breathe * (MathF.Sin(2f * MathF.PI * Freq(root - 12) * t) + 0.6f * MathF.Sin(2f * MathF.PI * Freq(root - 5) * t) + 0.2f * MathF.Sin(2f * MathF.PI * Freq(root) * t * 1.001f));
            }
            int degree = 4;
            for (int bar = 0; bar < bars; bar++)
            {
                int chord = prog[bar % prog.Length];
                int barStart = (int)(bar * 4 * beat * Rate);
                // Basso pizzicato sul primo e terzo tempo
                Pluck(b, barStart, Freq(root - 12 + scale[chord % 7]), 0.35f, 0.994f);
                Pluck(b, barStart + (int)(2 * beat * Rate), Freq(root - 12 + scale[(chord + 4) % 7]), 0.25f, 0.994f);
                // Tamburo a cornice: tum . ta tum
                Drum(b, barStart, 85f, 0.22f, 10f);
                Drum(b, barStart + (int)(1.5f * beat * Rate), 160f, 0.1f, 18f);
                Drum(b, barStart + (int)(2 * beat * Rate), 85f, 0.16f, 10f);
                // Melodia: passeggiata sulla scala attorno all'accordo, crome e semiminime; ultime battute di ogni frase più rade
                bool phraseEnd = bar % 8 == 7;
                float pos = 0f;
                while (pos < 4f - 1e-3f)
                {
                    float len = phraseEnd ? (pos == 0f ? 2f : 2f) : Rnd(3) == 0 ? 1f : 0.5f;
                    if (pos + len > 4f) len = 4f - pos;
                    int step = Rnd(5) - 2;
                    if (pos == 0f) degree = chord + (Rnd(2) == 0 ? 2 : 4); // tempo forte: nota dell'accordo
                    else degree = Math.Clamp(degree + step, 0, scale.Length - 1);
                    if (!(Rnd(9) == 0 && pos > 0f))
                        Pluck(b, barStart + (int)(pos * beat * Rate), Freq(root + 12 + scale[degree]), phraseEnd ? 0.32f : 0.26f, 0.997f);
                    pos += len;
                }
            }
            // Sfumatura agli estremi per un ciclo senza scatti
            int fade = Rate / 4;
            for (int i = 0; i < fade && i < b.Length; i++) { float k = i / (float)fade; b[i] *= k; b[b.Length - 1 - i] *= k; }
            // Riverbero leggero (due ritardi)
            int d1 = (int)(0.093f * Rate), d2 = (int)(0.151f * Rate);
            for (int i = d2; i < b.Length; i++) b[i] += 0.22f * b[i - d1] + 0.14f * b[i - d2];
            Normalize(b, 0.7f);
            return b;
        }

        static byte[] Wav(float[] samples, int rate)
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                int data = samples.Length * 2;
                w.Write(new[] { (byte)'R', (byte)'I', (byte)'F', (byte)'F' }); w.Write(36 + data);
                w.Write(new[] { (byte)'W', (byte)'A', (byte)'V', (byte)'E', (byte)'f', (byte)'m', (byte)'t', (byte)' ' });
                w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
                w.Write(new[] { (byte)'d', (byte)'a', (byte)'t', (byte)'a' }); w.Write(data);
                foreach (var s in samples) w.Write((short)(Math.Clamp(s, -1f, 1f) * 32000f));
                return ms.ToArray();
            }
        }

        public static void Close()
        {
            if (!_ok) return;
            try { Raylib.CloseAudioDevice(); } catch (Exception) { }
        }
    }
}
