using System;
using UnityEngine;
using Zenject;

namespace ChasseGalerie.Gameplay.Audio
{
    public sealed class DrinkAudio : IInitializable, IDisposable
    {
        [Inject] private AudioConfig _config;
        [Inject] private AlcoholismComponent _alcoholism;
        [Inject] private PlayerCharacter _player;

        private AudioSource _source;
        private float _nextPlayAt;

        public void Initialize()
        {
            if (_config == null || _alcoholism == null || _config.DrinkClip == null)
                return;

            var host = new GameObject("Drink Audio");
            _source = host.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.loop = false;
            _source.clip = _config.DrinkClip;
            _source.spatialize = true;
            _source.spatialBlend = 1f;
            _source.dopplerLevel = 0f;
            _source.rolloffMode = AudioRolloffMode.Linear;
            _source.minDistance = 0.4f;
            _source.maxDistance = 8f;
            _source.volume = 0f;

            _alcoholism.DrinkStarted += OnDrinkStarted;
        }

        public void Dispose()
        {
            if (_alcoholism != null)
                _alcoholism.DrinkStarted -= OnDrinkStarted;
        }

        private void OnDrinkStarted()
        {
            if (_source == null || Time.time < _nextPlayAt)
                return;

            _nextPlayAt = Time.time + Mathf.Max(0f, _config.DrinkCooldown);

            var jitter = Mathf.Clamp(_config.DrinkPitchJitter, 0f, 0.5f);
            _source.pitch = 1f + UnityEngine.Random.Range(-jitter, jitter);
            _source.volume = Mathf.Clamp01(_config.DrinkVolume);
            _source.transform.position = _alcoholism != null ? _alcoholism.MouthPosition : ResolveHead();
            _source.Play();
        }

        private Vector3 ResolveHead()
        {
            if (_player != null && _player.Head != null)
                return _player.Head.position;

            var camera = Camera.main;
            return camera != null ? camera.transform.position : Vector3.zero;
        }
    }
}
