using System.Collections.Generic;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>
    /// The caught-you moment: the player's reply, played back at them through the radio, cut into two or three pieces
    /// at its pauses with dead air between, in the Echo's flat rhythm. Built from the reply's own clip at runtime.
    /// </summary>
    public static class EchoReplay
    {
        const float Window = 0.02f;

        /// <summary>The reply cut up and put through a radio filter, or null if the clip's samples can't be read.</summary>
        public static AudioClip Make(AudioClip source, System.Random rng)
        {
            if (source == null) return null;
            if (source.loadState != AudioDataLoadState.Loaded) source.LoadAudioData();
            int ch = source.channels, freq = source.frequency;
            var raw = new float[source.samples * ch];
            if (source.samples == 0 || !source.GetData(raw, 0)) return null;
            var mono = new float[source.samples];
            for (int i = 0; i < mono.Length; i++)
            {
                float sum = 0f;
                for (int c = 0; c < ch; c++) sum += raw[i * ch + c];
                mono[i] = sum / ch;
            }

            // loudness every 20 ms, to find where the words are and the pauses between them
            int win = Mathf.Max(1, Mathf.RoundToInt(freq * Window));
            int windows = mono.Length / win;
            if (windows < 10) return null;
            var rms = new float[windows];
            float peak = 0f;
            for (int w = 0; w < windows; w++)
            {
                float e = 0f;
                for (int i = w * win; i < (w + 1) * win; i++) e += mono[i] * mono[i];
                rms[w] = Mathf.Sqrt(e / win);
                peak = Mathf.Max(peak, rms[w]);
            }
            float quiet = peak * 0.12f;
            int first = 0, last = windows - 1;
            while (first < last && rms[first] < quiet) first++;
            while (last > first && rms[last] < quiet) last--;

            // cut at the quietest spots in the middle of the speech, or evenly if it never pauses
            int pieces = rng.Next(2, 4);
            var cuts = new List<int>();
            for (int k = 1; k < pieces; k++)
            {
                int centre = first + (last - first) * k / pieces;
                int span = Mathf.Max(1, (last - first) / (pieces * 3));
                int best = centre;
                for (int w = Mathf.Max(first + 1, centre - span); w <= Mathf.Min(last - 1, centre + span); w++)
                    if (rms[w] < rms[best]) best = w;
                if (cuts.Count == 0 || best > cuts[cuts.Count - 1] + 3) cuts.Add(best);
            }

            var output = new List<float>();
            int start = first * win;
            cuts.Add(last + 1);
            AddClick(output, freq);
            foreach (int cut in cuts)
            {
                int end = Mathf.Min(mono.Length, cut * win);
                for (int i = start; i < end; i++) output.Add(mono[i]);
                if (cut != last + 1)
                {
                    int gap = Mathf.RoundToInt(freq * Mathf.Lerp(0.15f, 0.4f, (float)rng.NextDouble()));
                    for (int i = 0; i < gap; i++) output.Add(0f);
                }
                start = end;
            }

            var samples = output.ToArray();
            RadioFilter(samples, freq, rng);
            var clip = AudioClip.Create("Echo " + source.name, samples.Length, 1, freq, false);
            clip.SetData(samples, 0);
            return clip;
        }

        static void AddClick(List<float> output, int freq)
        {
            int n = freq / 100;
            for (int i = 0; i < n; i++) output.Add((i < 6 ? 0.5f : 0f) * (i % 2 == 0 ? 1f : -1f));
        }

        /// <summary>About 250–3,400 Hz, a little drive, and a low hiss.</summary>
        static void RadioFilter(float[] s, int freq, System.Random rng)
        {
            float dt = 1f / freq;
            float hpA = 1f / (1f + 2f * Mathf.PI * 250f * dt);
            float lpA = 2f * Mathf.PI * 3400f * dt / (1f + 2f * Mathf.PI * 3400f * dt);
            float prevIn = 0f, hp = 0f, lp = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float x = s[i];
                hp = hpA * (hp + x - prevIn);
                prevIn = x;
                lp += lpA * (hp - lp);
                float driven = (float)System.Math.Tanh(lp * 2.2f) * 0.8f;
                float hiss = ((float)rng.NextDouble() * 2f - 1f) * 0.018f;
                s[i] = driven + hiss;
            }
        }
    }
}
