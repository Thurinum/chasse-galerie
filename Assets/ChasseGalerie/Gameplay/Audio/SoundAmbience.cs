using System;
using UnityEngine;
using Zenject;

namespace ChasseGalerie.Gameplay.Audio
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Chasse Galerie/Audio/Sound Ambience")]
    public sealed class SoundAmbience : MonoBehaviour
    {
        [Inject] private AudioConfig _config;
        [Inject] private PlayerCharacter _player;

        [Header("Stems")]
        [Tooltip("First-order ambisonic clips (AmbiX, ACN/SN3D). Each stem drives one Audio Source.")]
        [SerializeField] private AudioClip[] stems = Array.Empty<AudioClip>();

        [Tooltip("Per-stem volume, matched to the stems array by index.")]
        [SerializeField] private float[] stemVolumes = Array.Empty<float>();

        [Tooltip("Per-stem drift multiplier, matched to the stems array by index.")]
        [SerializeField] private float[] stemDrifts = Array.Empty<float>();

        [Header("Layer")]
        [Tooltip("Volume that raises the overlay stems. Leave empty to keep every stem in the base bed.")]
        [SerializeField] private AmbienceVolume overlay;

        [Tooltip("Index of the first stem that belongs to the overlay layer.")]
        [SerializeField] private int overlayFirstStem = -1;

        [Range(0f, 1f)] [SerializeField] private float baseGain = 1f;

        [Range(0f, 1f)] [SerializeField] private float overlayGain = 1f;

        [Tooltip("Starts silent and fades in on enable.")]
        [SerializeField] private bool startSilent = true;

        [Tooltip("Keeps the bed centred on the listener. The source rotation stays world-aligned so head tracking rotates the soundfield.")]
        [SerializeField] private bool followListener = true;

        private AudioSource[] _sources;
        private float[] _phases;
        private float[] _rates;
        private float[] _current;
        private float[] _drift;
        private float _overlayWeight;
        private float _overlayTarget;
        private float _bedFade;
        private bool _built;

        public float OverlayWeight => _overlayWeight;

        public void SetOverlayTarget(float weight)
        {
            _overlayTarget = Mathf.Clamp01(weight);
        }

        private void Start()
        {
            Build();
        }

        private void OnEnable()
        {
            if (!_built)
                return;

            for (var i = 0; i < _sources.Length; i++)
            {
                if (_sources[i] != null && !_sources[i].isPlaying)
                    _sources[i].Play();
            }
        }

        private void OnDisable()
        {
            if (!_built)
                return;

            for (var i = 0; i < _sources.Length; i++)
            {
                if (_sources[i] != null)
                {
                    _sources[i].Stop();
                    _sources[i].volume = 0f;
                }
            }
        }

        private void Build()
        {
            if (_built)
                return;

            _built = true;

            var count = stems != null ? stems.Length : 0;
            _sources = new AudioSource[count];
            _phases = new float[count];
            _rates = new float[count];
            _current = new float[count];
            _drift = new float[count];

            var rateMin = Mathf.Max(0.001f, _config != null ? _config.AmbienceDriftRateMin : 0.02f);
            var rateMax = Mathf.Max(rateMin, _config != null ? _config.AmbienceDriftRateMax : 0.07f);

            for (var i = 0; i < count; i++)
            {
                var clip = stems[i];
                _phases[i] = UnityEngine.Random.value * Mathf.PI * 2f;
                _rates[i] = UnityEngine.Random.Range(rateMin, rateMax);
                _drift[i] = stemDrifts != null && i < stemDrifts.Length ? stemDrifts[i] : 1f;

                if (clip == null)
                    continue;

                if (clip.channels != 4)
                {
                    Debug.LogWarning($"SoundAmbience stem '{clip.name}' has {clip.channels} channels. First-order ambisonic clips need 4 (AmbiX, ACN/SN3D).", this);
                }

                var host = new GameObject(clip.name);
                host.transform.SetParent(transform, false);

                var source = host.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = true;
                source.clip = clip;
                source.spatialize = false;
                source.spatialBlend = 0f;
                source.dopplerLevel = 0f;
                source.volume = 0f;
                source.priority = 96;
                source.time = count > 1 ? UnityEngine.Random.Range(0f, Mathf.Max(0.01f, clip.length)) : 0f;
                source.Play();

                _sources[i] = source;
            }

            _bedFade = startSilent ? 0f : 1f;
            _overlayWeight = 0f;
            _overlayTarget = 0f;
        }

        private void LateUpdate()
        {
            if (!_built)
                return;

            var dt = Time.deltaTime;

            if (followListener)
            {
                var listener = ResolveListener();
                if (listener != null)
                    transform.SetPositionAndRotation(listener.position, Quaternion.identity);
            }

            var overlayFade = _config != null ? _config.AmbienceOverlayFadeTime : 0.6f;
            var bedFade = _config != null ? _config.AmbienceFadeTime : 3f;
            var depth = _config != null ? _config.AmbienceDriftDepth : 0.1f;

            if (overlay != null)
            {
                var listener = ResolveListener();
                if (listener != null)
                    _overlayTarget = overlay.EvaluateWeight(listener.position);
            }

            _overlayWeight = Mathf.MoveTowards(_overlayWeight, _overlayTarget, dt / Mathf.Max(0.01f, overlayFade));
            _bedFade = Mathf.MoveTowards(_bedFade, 1f, dt / Mathf.Max(0.01f, bedFade));

            var baseLayer = baseGain * Mathf.Cos(_overlayWeight * Mathf.PI * 0.5f);
            var overlayLayer = overlayGain * Mathf.Sin(_overlayWeight * Mathf.PI * 0.5f);

            for (var i = 0; i < _sources.Length; i++)
            {
                var source = _sources[i];
                if (source == null)
                    continue;

                var isOverlay = overlay != null && overlayFirstStem >= 0 && i >= overlayFirstStem;
                var layer = isOverlay ? overlayLayer : baseLayer;
                var volume = stemVolumes != null && i < stemVolumes.Length ? stemVolumes[i] : 1f;

                var target = volume * layer * _bedFade;
                var wobble = 1f + depth * _drift[i] * Mathf.Sin(Time.time * _rates[i] * Mathf.PI * 2f + _phases[i]);
                target *= wobble;

                _current[i] = Approach(_current[i], target, 0.05f, dt);
                source.volume = _current[i];
            }
        }

        private Transform ResolveListener()
        {
            if (_player != null && _player.Head != null)
                return _player.Head;

            var camera = Camera.main;
            return camera != null ? camera.transform : null;
        }

        private static float Approach(float current, float target, float time, float dt)
        {
            if (time <= 0.0001f)
                return target;

            var blend = 1f - Mathf.Exp(-dt / time);
            return current + (target - current) * blend;
        }
    }
}
