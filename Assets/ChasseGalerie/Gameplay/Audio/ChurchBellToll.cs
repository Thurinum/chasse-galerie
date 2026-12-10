using UnityEngine;
using Zenject;

namespace ChasseGalerie.Gameplay.Audio
{
    public sealed class ChurchBellToll : IInitializable, ITickable
    {
        [Inject] private AudioConfig _config;

        private AudioSource _source;
        private float _startVolume;
        private float _elapsed;
        private bool _tolling;

        public void Initialize()
        {
            EnsureSource();
        }

        public void Toll()
        {
            EnsureSource();

            if (_source == null)
                return;

            _startVolume = Mathf.Clamp01(_config.ChurchBellVolume);
            _elapsed = 0f;
            _tolling = true;
            _source.volume = _startVolume;
            _source.time = 0f;
            _source.Play();
        }

        public void Tick()
        {
            if (!_tolling)
                return;

            _elapsed += Time.unscaledDeltaTime;

            var hold = Mathf.Max(0f, _config.ChurchBellHoldSeconds);

            if (_elapsed <= hold)
                return;

            var fade = Mathf.Max(0.0001f, _config.ChurchBellFadeOutSeconds);
            var fadeProgress = Mathf.Clamp01((_elapsed - hold) / fade);
            _source.volume = _startVolume * (1f - fadeProgress);

            if (fadeProgress >= 1f)
                Stop();
        }

        public void Stop()
        {
            _tolling = false;

            if (_source != null)
                _source.Stop();
        }

        private void EnsureSource()
        {
            if (_source != null || _config == null || _config.ChurchBellClip == null)
                return;

            var host = new GameObject("Church Bell Toll");
            _source = host.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.loop = false;
            _source.clip = _config.ChurchBellClip;
            _source.spatialize = false;
            _source.spatialBlend = 0f;
            _source.dopplerLevel = 0f;
            _source.volume = 0f;
        }
    }
}
