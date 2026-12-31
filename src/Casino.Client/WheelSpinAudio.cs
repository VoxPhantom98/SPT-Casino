using System;
using UnityEngine;

namespace Casino.Client;

// Short pointer clicks follow the actual wedge crossings, including the slowdown.
internal static class WheelSpinAudio
{
    private static AudioSource _source;
    private static AudioClip _click;
    private static float _nextClick;
    private static bool _active;

    internal static void Begin()
    {
        Stop();
        try
        {
            if (_click == null)
            {
                const int rate = 44100;
                var samples = new float[882];
                uint noise = 19471;
                float previous = 0;
                for (int i = 0; i < samples.Length; i++)
                {
                    noise ^= noise << 13; noise ^= noise >> 17; noise ^= noise << 5;
                    float current = (noise & 65535) / 32767.5f - 1;
                    float time = i / (float)rate;
                    float attack = Math.Min(1, i / 12f);
                    float tail = 1 - i / (float)(samples.Length - 1);
                    samples[i] = (current + previous) * .28f * attack * tail * MathF.Exp(-time * 300);
                    previous = current;
                }
                _click = AudioClip.Create("WheelPointerClick", samples.Length, 1, rate, false);
                if (!_click.SetData(samples, 0)) throw new InvalidOperationException("Unity refused wheel PCM samples.");
                _click.hideFlags = HideFlags.HideAndDontSave;
            }
            if (_source == null)
            {
                _source = CasinoPlugin.Instance.gameObject.AddComponent<AudioSource>();
                _source.playOnAwake = false; _source.spatialBlend = 0; _source.loop = false;
            }
            _source.clip = _click; _source.volume = .32f; _source.pitch = 1;
            _active = true; _nextClick = 0; Tick();
        }
        catch (Exception ex) { Stop(); CasinoPlugin.Log.LogWarning("[Wheel audio] " + ex.Message); }
    }

    internal static void Tick()
    {
        if (!_active || _source == null || Time.unscaledTime < _nextClick) return;
        _source.Play(); _nextClick = Time.unscaledTime + .025f;
    }

    internal static void Stop()
    {
        _active = false;
        if (_source != null) _source.Stop();
    }
}
