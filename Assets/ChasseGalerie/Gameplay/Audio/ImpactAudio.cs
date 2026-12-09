using System;
using System.Collections.Generic;
using UnityEngine;
using Zenject;

namespace ChasseGalerie.Gameplay.Audio
{
    public sealed class ImpactAudio : IInitializable, IDisposable
    {
        [Inject] private AudioConfig _config;
        [Inject] private CanoeDriver _canoe;
        [Inject] private CanoeCrashSequence _crash;

        private AudioSource[] _obstacle = Array.Empty<AudioSource>();
        private AudioSource[] _ground = Array.Empty<AudioSource>();
        private AudioSource[] _leaves = Array.Empty<AudioSource>();
        private CanoeObstacleCollision _obstacleCollision;
        private CanoeTerrainCollision _terrainCollision;
        private int _nextObstacle;
        private int _nextGround;
        private int _nextLeaf;
        private float _nextGroundAt;
        private float _nextLeafAt;

        public void Initialize()
        {
            if (_config == null)
                return;

            var voices = Mathf.Clamp(_config.ImpactVoices, 1, 8);

            _obstacle = CreatePool("Obstacle Impact", _config.ObstacleImpactClip, voices);
            _ground = CreatePool("Ground Impact", _config.GroundImpactClip, voices);
            _leaves = CreateLeafPool(_config.LeafRustleClips);

            _obstacleCollision = _canoe != null ? _canoe.GetComponent<CanoeObstacleCollision>() : null;
            _terrainCollision = _canoe != null ? _canoe.GetComponent<CanoeTerrainCollision>() : null;

            if (_obstacleCollision != null)
                _obstacleCollision.Impacted += OnObstacleImpacted;

            if (_terrainCollision != null)
                _terrainCollision.Impacted += OnTerrainImpacted;

            if (_crash != null)
                _crash.GroundImpacted += OnGroundImpacted;
        }

        public void Dispose()
        {
            if (_obstacleCollision != null)
                _obstacleCollision.Impacted -= OnObstacleImpacted;

            if (_terrainCollision != null)
                _terrainCollision.Impacted -= OnTerrainImpacted;

            if (_crash != null)
                _crash.GroundImpacted -= OnGroundImpacted;
        }

        private AudioSource[] CreatePool(string name, AudioClip clip, int voices)
        {
            if (clip == null)
                return Array.Empty<AudioSource>();

            var pool = new AudioSource[voices];

            for (var i = 0; i < voices; i++)
                pool[i] = CreateSource($"{name} {i + 1}", clip);

            return pool;
        }

        private AudioSource[] CreateLeafPool(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0)
                return Array.Empty<AudioSource>();

            var pool = new List<AudioSource>(clips.Length);

            for (var i = 0; i < clips.Length; i++)
            {
                var clip = clips[i];
                if (clip == null)
                    continue;

                pool.Add(CreateSource($"Leaves Rustle {i + 1}", clip));
            }

            return pool.ToArray();
        }

        private AudioSource CreateSource(string name, AudioClip clip)
        {
            var host = new GameObject(name);
            var source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.clip = clip;
            source.spatialize = true;
            source.spatialBlend = 1f;
            source.dopplerLevel = 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = Mathf.Max(0.1f, _config.ImpactMinDistance);
            source.maxDistance = Mathf.Max(source.minDistance, _config.ImpactMaxDistance);
            source.priority = 64;
            source.volume = 0f;
            return source;
        }

        public void PlayObstacleImpact(Vector3 position, float speed)
        {
            PlayThud(_obstacle, ref _nextObstacle, position, Strength(speed));
        }

        private void OnObstacleImpacted(Vector3 position, float speed)
        {
            var strength = Strength(speed);

            PlayThud(_obstacle, ref _nextObstacle, position, strength);

            if (Time.time < _nextLeafAt)
                return;

            _nextLeafAt = Time.time + Mathf.Max(0f, _config.LeafRustleCooldown);
            PlayLeaves(position, strength);
        }

        private void OnTerrainImpacted(Vector3 position, float speed)
        {
            PlayGroundImpact(position, speed);
        }

        private void OnGroundImpacted(Vector3 position, float speed)
        {
            PlayGroundImpact(position, speed);
        }

        private void PlayGroundImpact(Vector3 position, float speed)
        {
            if (Time.time < _nextGroundAt)
                return;

            _nextGroundAt = Time.time + Mathf.Max(0f, _config.ImpactCooldown);
            PlayThud(_ground, ref _nextGround, position, Strength(speed));
        }

        private void PlayThud(AudioSource[] pool, ref int next, Vector3 position, float strength)
        {
            if (pool.Length == 0)
                return;

            var source = pool[next];
            next = (next + 1) % pool.Length;

            var pitchJitter = Mathf.Clamp(_config.ImpactPitchJitter, 0f, 0.5f);
            var volumeJitter = Mathf.Clamp(_config.ImpactVolumeJitter, 0f, 0.5f);

            source.transform.position = position;
            source.pitch = Mathf.Lerp(1.05f, 0.97f, strength) *
                           UnityEngine.Random.Range(1f - pitchJitter, 1f + pitchJitter);
            source.volume = Mathf.Clamp01(_config.ImpactVolume *
                                          Mathf.Lerp(0.6f, 1f, strength) *
                                          UnityEngine.Random.Range(1f - volumeJitter, 1f));
            source.Play();
        }

        private void PlayLeaves(Vector3 position, float strength)
        {
            if (_leaves.Length == 0)
                return;

            var source = _leaves[_nextLeaf];
            _nextLeaf = (_nextLeaf + 1) % _leaves.Length;

            var clip = source.clip;
            var duration = Mathf.Clamp(_config.LeafRustleDuration, 0.1f, clip.length);
            var pitch = UnityEngine.Random.Range(_config.LeafRustlePitchMin, _config.LeafRustlePitchMax);

            source.transform.position = position + new Vector3(
                UnityEngine.Random.Range(-0.6f, 0.6f),
                UnityEngine.Random.Range(0f, 1.4f),
                UnityEngine.Random.Range(-0.6f, 0.6f));

            source.pitch = pitch;
            source.volume = Mathf.Clamp01(_config.LeafRustleVolume * Mathf.Lerp(0.65f, 1f, strength));
            source.Stop();
            source.time = UnityEngine.Random.Range(0f, Mathf.Max(0f, clip.length - duration));

            var start = AudioSettings.dspTime + 0.02;
            source.PlayScheduled(start);
            source.SetScheduledEndTime(start + duration / Mathf.Max(0.01f, pitch));
        }

        private float Strength(float speed)
        {
            return _config.ImpactSpeedMax > _config.ImpactSpeedMin
                ? Mathf.InverseLerp(_config.ImpactSpeedMin, _config.ImpactSpeedMax, speed)
                : 1f;
        }
    }
}
