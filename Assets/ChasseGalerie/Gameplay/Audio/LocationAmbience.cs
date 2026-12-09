using UnityEngine;
using Zenject;

namespace ChasseGalerie.Gameplay.Audio
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(AudioSource))]
    [AddComponentMenu("Chasse Galerie/Audio/Location Ambience")]
    public sealed class LocationAmbience : MonoBehaviour
    {
        [Inject] private PlayerCharacter _player;

        [SerializeField] private AudioClip clip;
        [SerializeField] private AmbienceVolume volume;

        [Range(0f, 1f)] [SerializeField] private float gain = 0.85f;

        [Tooltip("Seconds the layer takes to fade in or out.")]
        [Min(0f)] [SerializeField] private float fadeSeconds = 3f;

        [Range(0f, 0.5f)] [SerializeField] private float driftDepth = 0.08f;

        [Tooltip("Seconds per drift cycle.")]
        [Min(0.1f)] [SerializeField] private float driftSeconds = 24f;

        private AudioSource _source;
        private float _weight;
        private float _target;
        private float _phase;
        private bool _built;

        private void Start()
        {
            _source = GetComponent<AudioSource>();

            if (clip == null || _source == null)
            {
                enabled = false;
                return;
            }

            _source.clip = clip;
            _source.loop = true;
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
            _source.spatialize = false;
            _source.dopplerLevel = 0f;
            _source.volume = 0f;
            _source.priority = 128;

            _phase = Random.value * Mathf.PI * 2f;
            _source.Play();

            _built = true;
        }

        private void LateUpdate()
        {
            if (!_built)
                return;

            var dt = Time.deltaTime;
            var listener = ResolveListener();

            if (volume != null && listener != null)
                _target = volume.EvaluateWeight(listener.position);

            _weight = Mathf.MoveTowards(_weight, _target, dt / Mathf.Max(0.01f, fadeSeconds));

            var wobble = 1f + driftDepth * Mathf.Sin(Time.time * (Mathf.PI * 2f / Mathf.Max(0.1f, driftSeconds)) + _phase);
            _source.volume = gain * _weight * wobble;
        }

        private Transform ResolveListener()
        {
            if (_player != null && _player.Head != null)
                return _player.Head;

            var camera = Camera.main;
            return camera != null ? camera.transform : null;
        }

        private void OnDisable()
        {
            if (_source != null)
                _source.Stop();
        }
    }
}
