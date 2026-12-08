using System;
using UnityEngine;
using Zenject;

namespace ChasseGalerie.Gameplay.Audio
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Chasse Galerie/Audio/Room Acoustics")]
    public sealed class RoomAcoustics : MonoBehaviour
    {
        [Serializable]
        public sealed class Preset
        {
            [Tooltip("Room dimensions in metres.")]
            public Vector3 Size = new Vector3(240f, 80f, 240f);

            public MetaXRAudioRoomAcousticProperties.MaterialPreset Left = MetaXRAudioRoomAcousticProperties.MaterialPreset.Foliage;
            public MetaXRAudioRoomAcousticProperties.MaterialPreset Right = MetaXRAudioRoomAcousticProperties.MaterialPreset.Foliage;
            public MetaXRAudioRoomAcousticProperties.MaterialPreset Ceiling = MetaXRAudioRoomAcousticProperties.MaterialPreset.Foliage;
            public MetaXRAudioRoomAcousticProperties.MaterialPreset Floor = MetaXRAudioRoomAcousticProperties.MaterialPreset.Snow;
            public MetaXRAudioRoomAcousticProperties.MaterialPreset Front = MetaXRAudioRoomAcousticProperties.MaterialPreset.Foliage;
            public MetaXRAudioRoomAcousticProperties.MaterialPreset Back = MetaXRAudioRoomAcousticProperties.MaterialPreset.Foliage;

            [Tooltip("Diffusion of the reflections. Zero is an empty room.")]
            [Range(0f, 1f)] public float Clutter = 0.2f;
        }

        [Inject] private PlayerCharacter _player;

        [Tooltip("The Meta XR Audio room this component drives. The SDK allows only one per scene.")]
        [SerializeField] private MetaXRAudioRoomAcousticProperties room;

        [Tooltip("Volume that selects the interior preset. Leave empty to stay on the exterior preset.")]
        [SerializeField] private AmbienceVolume volume;

        [Tooltip("Acoustics outside the volume.")]
        [SerializeField] private Preset exterior = new Preset();

        [Tooltip("Acoustics inside the volume.")]
        [SerializeField] private Preset interior = new Preset
        {
            Size = new Vector3(46f, 26f, 46f),
            Left = MetaXRAudioRoomAcousticProperties.MaterialPreset.Concrete,
            Right = MetaXRAudioRoomAcousticProperties.MaterialPreset.Concrete,
            Ceiling = MetaXRAudioRoomAcousticProperties.MaterialPreset.ConcreteRough,
            Floor = MetaXRAudioRoomAcousticProperties.MaterialPreset.Stone,
            Front = MetaXRAudioRoomAcousticProperties.MaterialPreset.Concrete,
            Back = MetaXRAudioRoomAcousticProperties.MaterialPreset.Concrete,
            Clutter = 0.6f
        };

        [Tooltip("Volume weight above which the interior preset is used.")]
        [Range(0f, 1f)] [SerializeField] private float switchThreshold = 0.5f;

        private bool _interior;

        public bool IsInterior => _interior;

        private void Awake()
        {
            if (room == null)
                room = GetComponent<MetaXRAudioRoomAcousticProperties>();

            if (room != null)
            {
                room.lockPositionToListener = true;
                Apply(exterior);
            }

            _interior = false;
        }

        private void Update()
        {
            if (room == null || volume == null)
                return;

            var listener = ResolveListener();
            if (listener == null)
                return;

            var weight = volume.EvaluateWeight(listener.position);
            var interior = weight >= switchThreshold;

            if (interior == _interior)
                return;

            _interior = interior;
            Apply(interior ? this.interior : exterior);
        }

        private void Apply(Preset preset)
        {
            if (preset == null)
                return;

            room.width = Mathf.Max(0.1f, preset.Size.x);
            room.height = Mathf.Max(0.1f, preset.Size.y);
            room.depth = Mathf.Max(0.1f, preset.Size.z);
            room.leftMaterial = preset.Left;
            room.rightMaterial = preset.Right;
            room.ceilingMaterial = preset.Ceiling;
            room.floorMaterial = preset.Floor;
            room.frontMaterial = preset.Front;
            room.backMaterial = preset.Back;
            room.clutterFactor = Mathf.Clamp01(preset.Clutter);
        }

        private Transform ResolveListener()
        {
            if (_player != null && _player.Head != null)
                return _player.Head;

            var camera = Camera.main;
            return camera != null ? camera.transform : null;
        }
    }
}
