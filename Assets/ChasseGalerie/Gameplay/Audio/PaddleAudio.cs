using System;
using UnityEngine;
using Zenject;

namespace ChasseGalerie.Gameplay.Audio
{
    public sealed class PaddleAudio : IInitializable, IDisposable
    {
        [Inject] private AudioConfig _config;
        [Inject] private OarController _oars;
        [Inject] private CanoeDriver _canoe;

        private readonly AudioSource[] _air = new AudioSource[2];
        private readonly AudioSource[] _accent = new AudioSource[2];
        private int _nextAir;
        private int _nextAccent;

        public void Initialize()
        {
            if (_config == null || _oars == null)
                return;

            _air[0] = CreateSource("Paddle Air L", _config.PaddleClip);
            _air[1] = CreateSource("Paddle Air R", _config.PaddleClip);
            _accent[0] = CreateSource("Paddle Accent L", _config.PaddleAccentClip);
            _accent[1] = CreateSource("Paddle Accent R", _config.PaddleAccentClip);

            _oars.StrokeStarted += OnStrokeStarted;
        }

        public void Dispose()
        {
            if (_oars != null)
                _oars.StrokeStarted -= OnStrokeStarted;
        }

        private AudioSource CreateSource(string sourceName, AudioClip clip)
        {
            if (clip == null)
                return null;

            var host = new GameObject(sourceName);
            var source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.clip = clip;
            source.spatialize = true;
            source.spatialBlend = 1f;
            source.dopplerLevel = 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1f;
            source.maxDistance = 25f;
            source.volume = 0f;
            return source;
        }

        private void OnStrokeStarted(int side, float speed)
        {
            if (_canoe == null || _canoe.transform == null)
                return;

            var position = _canoe.transform.TransformPoint(new Vector3(
                (side == 0 ? -1f : 1f) * _config.PaddleSideOffset,
                0.15f,
                _config.PaddleForwardOffset));

            var index = side == 0 ? 0 : 1;

            var air = _air[index];
            if (air != null)
            {
                air.transform.position = position;
                air.pitch = Mathf.Lerp(_config.PaddlePitchMin, _config.PaddlePitchMax, speed);
                air.volume = Mathf.Clamp01(_config.PaddleVolume * (0.3f + 0.7f * speed));
                air.Play();
            }

            if (speed < _config.PaddleAccentThreshold)
                return;

            var accent = _accent[index];
            if (accent == null)
                return;

            accent.transform.position = position;
            accent.pitch = Mathf.Lerp(_config.PaddlePitchMin, _config.PaddlePitchMax, speed) * 1.05f;
            accent.volume = Mathf.Clamp01(_config.PaddleAccentVolume * speed);
            accent.Play();
        }
    }
}
