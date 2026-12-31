using System;
using System.Collections;
using System.IO;
using Casino.Shared;
using UnityEngine;

namespace Casino.Client;

// The supplied recording, cached once and varied slightly between rolls.
internal static class DiceImpactAudio
{
    private static AudioSource _source;
    private static AudioClip _clip;
    private static Coroutine _fade;

    internal static void Preload()
    {
        if (_clip != null) return;
        var path = Path.Combine(Host.AssetFolder, "sounds", "dice-roll.wav");
        try
        {
            var wave = DiceWaveFile.Read(path);
            var clip = AudioClip.Create("RecordedDiceRoll", wave.Samples.Length / wave.Channels, wave.Channels, wave.SampleRate, false);
            if (!clip.SetData(wave.Samples, 0))
            {
                UnityEngine.Object.Destroy(clip);
                throw new InvalidDataException("Unity refused the recording's PCM samples.");
            }
            clip.hideFlags = HideFlags.HideAndDontSave;
            _clip = clip;
            Host.Log?.LogInfo("[Dice audio] Loaded PCM recording: " + wave.SampleRate + " Hz, " + wave.Channels + " channel(s).");
        }
        catch (Exception ex) { Host.Warn("[Dice audio] Could not load " + path + ": " + ex.Message); }
    }

    internal static void Play(PhysicalDiceRoll roll, float playbackRate = 1)
    {
        try
        {
            Stop();
            Preload(); // Retry a previous failure instead of staying silent for the session.
            if (_clip == null) return; // No synthetic fallback.
            if (_source == null)
            {
                _source = CasinoPlugin.Instance.gameObject.AddComponent<AudioSource>();
                _source.playOnAwake = false; _source.spatialBlend = 0; _source.loop = false;
            }
            _source.clip = _clip;
            _source.pitch = UnityEngine.Random.Range(.95f, 1.05f);
            _source.volume = UnityEngine.Random.Range(.66f, .76f);
            _source.Play();
            _fade = CasinoPlugin.Instance.StartCoroutine(FadeAtRest(roll.Duration / playbackRate));
        }
        catch (Exception ex) { CasinoPlugin.Log.LogWarning("[Casino] Dice audio: " + ex.Message); }
    }
    private static IEnumerator FadeAtRest(float duration)
    {
        const float fadeSeconds = .08f;
        yield return new WaitForSecondsRealtime(Math.Max(0, duration - fadeSeconds));
        if (_source == null || !_source.isPlaying) { _fade = null; yield break; }
        float volume = _source.volume;
        for (float elapsed = 0; elapsed < fadeSeconds; elapsed += Time.unscaledDeltaTime)
        {
            if (_source == null) yield break;
            _source.volume = volume * (1 - Mathf.Clamp01(elapsed / fadeSeconds));
            yield return null;
        }
        if (_source != null) _source.Stop();
        _fade = null;
    }
    internal static void Stop()
    {
        if (_fade != null && CasinoPlugin.Instance != null) CasinoPlugin.Instance.StopCoroutine(_fade);
        _fade = null;
        if (_source != null) _source.Stop();
    }
}
