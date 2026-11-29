using System;
using System.Collections.Generic;
using UnityEngine;

namespace SlotGame.Audio
{
    /// <summary>Every sound the game can play. The order matches the clip table in the scene.</summary>
    public enum Sfx
    {
        Button,
        Spin,
        Tick,
        Stop,
        WinSmall,
        WinMedium,
        WinBig,
        Collect,
        GambleWin,
        GambleLose
    }

    /// <summary>
    /// Owns the audio sources: a small pool for one-shots (so overlapping reel ticks do not
    /// cut each other off) and one looping source for the music bed.
    ///
    /// Exposed as a static instance because sound is a cross-cutting concern - buttons
    /// scattered across the UI need to click without every widget holding a reference.
    /// </summary>
    public sealed class AudioService : MonoBehaviour
    {
        private const int PoolSize = 8;
        private const string MuteKey = "slot.sound";

        [Serializable]
        public sealed class ClipEntry
        {
            public Sfx id;
            public AudioClip clip;
        }

        [SerializeField] private ClipEntry[] clips = Array.Empty<ClipEntry>();
        [SerializeField] private AudioClip music;
        [SerializeField, Range(0f, 1f)] private float musicVolume = 0.35f;
        [SerializeField, Range(0f, 1f)] private float sfxVolume = 0.85f;

        private readonly Dictionary<Sfx, AudioClip> _lookup = new Dictionary<Sfx, AudioClip>();
        private AudioSource[] _pool = Array.Empty<AudioSource>();
        private AudioSource _musicSource;
        private int _next;
        private float _duck = 1f;
        private float _targetDuck = 1f;
        private bool _muted;

        public static AudioService Instance { get; private set; }

        public bool IsMuted => _muted;
        public int ClipCount => _lookup.Count;
        public bool IsMusicPlaying => _musicSource != null && _musicSource.isPlaying;

        /// <summary>Authoring helper: supplies the clip table and the music loop.</summary>
        public void Configure(ClipEntry[] entries, AudioClip musicClip)
        {
            clips = entries;
            music = musicClip;
        }

        private void Awake()
        {
            Instance = this;

            foreach (ClipEntry entry in clips)
            {
                if (entry != null && entry.clip != null)
                {
                    _lookup[entry.id] = entry.clip;
                }
            }

            _pool = new AudioSource[PoolSize];
            for (int i = 0; i < PoolSize; i++)
            {
                _pool[i] = CreateSource($"SfxSource_{i}");
            }

            _musicSource = CreateSource("MusicSource");
            _musicSource.loop = true;
            _musicSource.clip = music;

            _muted = PlayerPrefs.GetInt(MuteKey, 0) == 1;
            ApplyMusicVolume();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Start()
        {
            // Deliberately does NOT start the music. In WebGL, playing before the browser has
            // created an audio context (which needs a user gesture) crashes the Unity runtime,
            // so the first play is deferred to the first input instead.
#if !UNITY_WEBGL
            EnsureStarted();
#endif
        }

        private void Update()
        {
            // If the browser blocked the initial play, the first interaction anywhere in the
            // game (not just SPIN) starts the music, which is what players expect.
            if (_musicSource != null && !_musicSource.isPlaying
                && (Input.anyKeyDown || Input.GetMouseButtonDown(0)))
            {
                EnsureStarted();
            }

            if (Mathf.Approximately(_duck, _targetDuck))
            {
                return;
            }

            _duck = Mathf.MoveTowards(_duck, _targetDuck, Time.unscaledDeltaTime * 2f);
            ApplyMusicVolume();
        }

        /// <summary>Starts the music the first time the player touches the game (WebGL needs a gesture).</summary>
        public void EnsureStarted()
        {
            if (_musicSource == null || music == null || _musicSource.isPlaying)
            {
                return;
            }

            _musicSource.Play();
            Debug.Log("[Audio] music started");
        }

        public void Play(Sfx id, float volume = 1f, float pitch = 1f)
        {
            if (_muted || _pool.Length == 0)
            {
                return;
            }

            if (!_lookup.TryGetValue(id, out AudioClip clip) || clip == null)
            {
                return;
            }

            AudioSource source = _pool[_next];
            _next = (_next + 1) % _pool.Length;
            source.pitch = pitch;
            source.PlayOneShot(clip, Mathf.Clamp01(volume * sfxVolume));
        }

        /// <summary>Music dips under the reels and comes back up for the result.</summary>
        public void SetDuck(float amount)
        {
            _targetDuck = Mathf.Clamp01(amount);
        }

        public void ToggleMute()
        {
            _muted = !_muted;
            PlayerPrefs.SetInt(MuteKey, _muted ? 1 : 0);
            PlayerPrefs.Save();
            ApplyMusicVolume();
        }

        private void ApplyMusicVolume()
        {
            if (_musicSource != null)
            {
                _musicSource.volume = _muted ? 0f : musicVolume * _duck;
            }
        }

        private AudioSource CreateSource(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            AudioSource source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            return source;
        }
    }
}
