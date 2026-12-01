using System.Collections.Generic;
using UnityEngine;

namespace CleanInstall
{
    /// <summary>
    /// All sound goes through here. Clips are looked up by file name in Resources/Audio, so replacing a
    /// placeholder is just a matter of dropping in a file with the same name.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        const int PoolSize = 14;

        /// <summary>A looping bed that crossfades between two sources.</summary>
        class Channel
        {
            public AudioSource a, b;
            public float gainA, gainB;          // crossfade gains, 0..1
            public float volA = 1f, volB = 1f;  // current per-clip volume
            public float targetA = 1f, targetB = 1f;
            public float fadeSpeed = 0.5f;      // units per second
            public bool aIsActive = true;
            public string id;

            public AudioSource Active => aIsActive ? a : b;
            public AudioSource Idle => aIsActive ? b : a;
        }

        AudioSource[] pool;
        int next;
        AudioSource ui;
        Channel music, ambience, layer;
        readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();
        readonly HashSet<string> missing = new HashSet<string>();
        float duck = 1f, duckTarget = 1f;
        float blipTimer;

        GameSettings Settings => Game.I != null ? Game.I.Settings : null;
        float MusicVolume => Settings != null ? Settings.musicVolume : 0.7f;
        float SfxVolume => Settings != null ? Settings.sfxVolume : 0.9f;

        void Awake()
        {
            pool = new AudioSource[PoolSize];
            for (int i = 0; i < PoolSize; i++) pool[i] = NewSource("Sfx " + i, false);
            ui = NewSource("UI", false);
            ui.ignoreListenerPause = true;
            music = NewChannel("Music");
            ambience = NewChannel("Ambience");
            layer = NewChannel("Layer");
        }

        AudioSource NewSource(string sourceName, bool loop)
        {
            var go = new GameObject(sourceName);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = loop;
            s.spatialBlend = 0f;
            s.dopplerLevel = 0f;
            return s;
        }

        Channel NewChannel(string channelName)
        {
            var c = new Channel { a = NewSource(channelName + " A", true), b = NewSource(channelName + " B", true) };
            c.a.ignoreListenerPause = c.b.ignoreListenerPause = true;
            c.a.volume = c.b.volume = 0f;
            return c;
        }

        public AudioClip Clip(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (cache.TryGetValue(id, out var clip)) return clip;
            clip = Resources.Load<AudioClip>("Audio/" + id);
            if (clip == null)
            {
                if (missing.Add(id)) Debug.LogWarning("Audio clip not found: Resources/Audio/" + id);
                return null;
            }
            cache[id] = clip;
            return clip;
        }

        // ------------------------------------------------------------------ one-shots
        public void Sfx(string id, float volume = 1f, float pitch = 1f, float pan = 0f)
        {
            var clip = Clip(id);
            if (clip == null) return;
            var s = pool[next];
            next = (next + 1) % PoolSize;
            s.pitch = pitch;
            s.panStereo = pan;
            s.PlayOneShot(clip, volume * SfxVolume);
        }

        /// <summary>A one-shot with a little random pitch so repeats do not sound mechanical.</summary>
        public void SfxVaried(string id, float volume = 1f, float spread = 0.06f)
        {
            Sfx(id, volume, 1f + Random.Range(-spread, spread));
        }

        public void SfxAt(string id, Vector3 position, float volume = 1f, float pitch = 1f, float minDistance = 1.5f, float maxDistance = 16f)
        {
            var clip = Clip(id);
            if (clip == null) return;
            var go = new GameObject("Sfx3D " + id);
            go.transform.position = position;
            var s = go.AddComponent<AudioSource>();
            s.clip = clip;
            s.volume = volume * SfxVolume;
            s.pitch = pitch;
            s.spatialBlend = 1f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = minDistance;
            s.maxDistance = maxDistance;
            s.dopplerLevel = 0f;
            s.Play();
            Destroy(go, clip.length / Mathf.Max(0.1f, pitch) + 0.2f);
        }

        /// <summary>Interface sounds keep playing while the game is paused.</summary>
        public void Ui(string id, float volume = 1f, float pitch = 1f)
        {
            var clip = Clip(id);
            if (clip == null) return;
            ui.pitch = pitch;
            ui.PlayOneShot(clip, volume * SfxVolume);
        }

        /// <summary>One typed-text blip for a speaker; rate-limited so fast text does not turn into a buzz.</summary>
        public void Blip(Speaker speaker)
        {
            if (speaker == null || Settings == null || !Settings.voiceBlips) return;
            if (blipTimer > 0f) return;
            blipTimer = 0.055f;
            var clip = Clip(speaker.blip);
            if (clip == null) return;
            ui.pitch = speaker.pitch * Random.Range(0.96f, 1.05f);
            ui.PlayOneShot(clip, 0.32f * SfxVolume);
        }

        public void Step(string surface)
        {
            Sfx("step_" + surface + "_" + Random.Range(1, 5), 0.42f, Random.Range(0.92f, 1.08f));
        }

        // ------------------------------------------------------------------ loops
        public void Music(string id, float fade = 2f, float volume = 1f) => Set(music, id, fade, volume, false);
        public void Ambience(string id, float fade = 2f, float volume = 1f) => Set(ambience, id, fade, volume, false);

        /// <summary>An extra bed on top of the music. With sync, it starts at the music's playback position.</summary>
        public void Layer(string id, float volume, float fade = 1.5f, bool sync = false) => Set(layer, id, fade, volume, sync);

        public void StopLoops(float fade = 1.5f)
        {
            Music(null, fade);
            Ambience(null, fade);
            Layer(null, 0f, fade);
        }

        public void Duck(float amount) => duckTarget = Mathf.Clamp01(amount);

        void Set(Channel c, string id, float fade, float volume, bool sync)
        {
            c.fadeSpeed = fade <= 0.01f ? 1000f : 1f / fade;
            if (c.id == id)
            {
                if (c.aIsActive) c.targetA = volume; else c.targetB = volume;
                return;
            }
            c.id = id;
            c.aIsActive = !c.aIsActive;
            var s = c.Active;
            if (c.aIsActive) { c.gainA = 0f; c.volA = c.targetA = volume; }
            else { c.gainB = 0f; c.volB = c.targetB = volume; }
            var clip = Clip(id);
            s.Stop();
            s.clip = clip;
            s.volume = 0f;
            if (clip == null) return;
            s.Play();
            if (sync && music.Active.clip != null && music.Active.isPlaying && music.Active.clip.samples == clip.samples)
                s.timeSamples = music.Active.timeSamples;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            blipTimer -= dt;
            duck = Mathf.MoveTowards(duck, duckTarget, dt * 1.5f);
            Tick(music, dt, MusicVolume * duck);
            Tick(ambience, dt, MusicVolume * Mathf.Lerp(0.5f, 1f, duck));
            Tick(layer, dt, MusicVolume * duck);
        }

        static void Tick(Channel c, float dt, float master)
        {
            float step = dt * c.fadeSpeed;
            bool playing = c.Active.clip != null;
            c.gainA = Mathf.MoveTowards(c.gainA, c.aIsActive && playing ? 1f : 0f, step);
            c.gainB = Mathf.MoveTowards(c.gainB, !c.aIsActive && playing ? 1f : 0f, step);
            c.volA = Mathf.MoveTowards(c.volA, c.targetA, step);
            c.volB = Mathf.MoveTowards(c.volB, c.targetB, step);
            c.a.volume = Smooth(c.gainA) * c.volA * master;
            c.b.volume = Smooth(c.gainB) * c.volB * master;
            if (c.a.isPlaying && c.gainA <= 0f && !c.aIsActive) c.a.Stop();
            if (c.b.isPlaying && c.gainB <= 0f && c.aIsActive) c.b.Stop();
        }

        static float Smooth(float g) => g * g * (3f - 2f * g);
    }
}
