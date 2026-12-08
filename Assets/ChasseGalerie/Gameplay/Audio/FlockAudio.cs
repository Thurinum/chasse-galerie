using UnityEngine;

namespace ChasseGalerie.Gameplay.Audio
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Chasse Galerie/Audio/Flock Audio")]
    public sealed class FlockAudio : MonoBehaviour
    {
        private FlockComponent _flock;
        private AudioConfig _config;
        private Transform _listener;
        private AudioSource _call;
        private AudioSource _whooshLow;
        private AudioSource _whooshHigh;
        private AudioSource _whooshLower;
        private Vector3 _previousAnchor;
        private bool _hasAnchor;
        private bool _approaching = true;

        public void Initialize(FlockComponent flock, AudioConfig config, Transform listener)
        {
            _flock = flock;
            _config = config;
            _listener = listener;

            Build();

            _previousAnchor = flock.Anchor;
            _hasAnchor = true;
        }

        private void Build()
        {
            if (_config == null)
            {
                enabled = false;
                return;
            }

            var call = _flock != null && _flock.IsDangerous && _config.CrowMurderClip != null
                ? _config.CrowMurderClip
                : _config.CrowClip;

            _call = CreateSource("Crow Call", call, true, 8f, Mathf.Max(10f, _config.CrowAudibleDistance));
            _whooshLow = CreateSource("Whoosh Low", _config.WhooshLowClip, false, 2f, Mathf.Max(10f, _config.WhooshAudibleDistance));
            _whooshHigh = CreateSource("Whoosh High", _config.WhooshHighClip, false, 2f, Mathf.Max(10f, _config.WhooshAudibleDistance));
            _whooshLower = CreateSource("Whoosh Lower", _config.WhooshLowerClip, false, 2f, Mathf.Max(10f, _config.WhooshAudibleDistance));

            if (_call != null && _call.clip != null)
            {
                var jitter = Mathf.Clamp(_config.CrowPitchJitter, 0f, 0.5f);
                _call.pitch = 1f + Random.Range(-jitter, jitter);
                _call.time = Random.Range(0f, Mathf.Max(0.01f, _call.clip.length * 0.5f));
                _call.Play();
            }
        }

        private AudioSource CreateSource(string sourceName, AudioClip clip, bool loop, float minDistance, float maxDistance)
        {
            if (clip == null)
                return null;

            var host = new GameObject(sourceName);
            host.transform.SetParent(transform, false);

            var source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.clip = clip;
            source.spatialize = true;
            source.spatialBlend = 1f;
            source.dopplerLevel = 0.6f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = minDistance;
            source.maxDistance = maxDistance;
            source.volume = loop ? Mathf.Clamp01(_config.CrowVolume) : 0f;

            if (!loop)
                source.playOnAwake = false;

            return source;
        }

        private void Update()
        {
            if (_flock == null || _config == null)
                return;

            var listener = ResolveListener();
            if (listener == null)
                return;

            var anchor = _flock.Anchor;

            if (!_hasAnchor)
            {
                _previousAnchor = anchor;
                _hasAnchor = true;
                return;
            }

            var dt = Mathf.Max(Time.deltaTime, 0.0001f);
            var velocity = (anchor - _previousAnchor) / dt;
            _previousAnchor = anchor;

            var toListener = listener.position - anchor;
            var distance = toListener.magnitude;
            var radial = Vector3.Dot(velocity, toListener);

            if (_call != null)
                _call.volume = Mathf.Clamp01(_config.CrowVolume);

            var approaching = radial >= 0f;
            if (approaching)
            {
                _approaching = true;
                return;
            }

            if (!_approaching)
                return;

            _approaching = false;

            if (distance > _config.WhooshAudibleDistance)
                return;

            PlayWhoosh(anchor, velocity.magnitude, distance);
        }

        private void PlayWhoosh(Vector3 position, float speed, float distance)
        {
            var minMiss = Mathf.Max(0f, _config.WhooshMinMissDistance);
            var maxMiss = Mathf.Max(minMiss + 0.01f, _config.WhooshMaxMissDistance);
            var midMiss = Mathf.Clamp(_config.WhooshMidMissDistance, minMiss + 0.01f, maxMiss - 0.01f);

            var miss = Mathf.Clamp(_flock.MissDistance, minMiss, maxMiss);
            var strength = 1f - Mathf.InverseLerp(minMiss, maxMiss, miss);
            var falloff = 1f - Mathf.Clamp01(distance / Mathf.Max(1f, _config.WhooshAudibleDistance));
            var speedFactor = Mathf.InverseLerp(_config.WhooshSpeedMin, Mathf.Max(_config.WhooshSpeedMin + 0.01f, _config.WhooshSpeedMax), speed);
            var far = Mathf.Clamp01((miss - midMiss) / Mathf.Max(0.01f, maxMiss - midMiss));
            var bright = speedFactor * (1f - far);

            var intensity = strength * falloff;
            if (intensity <= 0.001f)
                return;

            var pitch = Mathf.Lerp(_config.WhooshPitchMin, _config.WhooshPitchMax, speedFactor);

            Play(_whooshLow, position, _config.WhooshVolume * intensity * (1f - bright) * (1f - far), pitch);
            Play(_whooshHigh, position, _config.WhooshVolume * intensity * bright, pitch);
            Play(_whooshLower, position, _config.WhooshVolume * intensity * far * 0.8f, pitch * 0.94f);
        }

        private static void Play(AudioSource source, Vector3 position, float volume, float pitch)
        {
            if (source == null || source.clip == null || volume <= 0.001f)
                return;

            source.transform.position = position;
            source.pitch = Mathf.Max(0.1f, pitch);
            source.volume = Mathf.Clamp01(volume);
            source.Play();
        }

        private Transform ResolveListener()
        {
            if (_listener != null)
                return _listener;

            var camera = Camera.main;
            if (camera != null)
                _listener = camera.transform;

            return _listener;
        }
    }
}
