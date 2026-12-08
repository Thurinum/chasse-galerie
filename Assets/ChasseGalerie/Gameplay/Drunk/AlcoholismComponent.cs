using System;
using UnityEngine;
using UnityEngine.Rendering;
using Zenject;

namespace ChasseGalerie.Gameplay
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Chasse Galerie/Gameplay/Alcoholism")]
    public sealed class AlcoholismComponent : MonoBehaviour
    {
        private static readonly int BlurId = Shader.PropertyToID("_DrunkenBlur");
        private static readonly int DiplopiaId = Shader.PropertyToID("_DrunkenDiplopia");
        private static readonly int SwirlId = Shader.PropertyToID("_DrunkenSwirl");
        private static readonly int WarpId = Shader.PropertyToID("_DrunkenWarp");

        [Inject] private Alcoholism _alcoholism;
        [Inject] private AlcoholismConfig _config;
        [Inject] private PlayerCharacter _player;

        [Tooltip("Volume driven by the drunkenness level. Put the bloom and vignette overrides on its profile.")]
        [SerializeField] private Volume visionVolume;

        public event Action DrinkStarted;

        private float _lastDrinkAt = float.NegativeInfinity;
        private bool _drinking;

        public float Level => _alcoholism.Level;
        public Alcoholism Model => _alcoholism;
        public bool IsDrinking => _drinking;

        public Vector3 MouthPosition
        {
            get
            {
                var head = _player.Head;
                return head.position + head.rotation * _config.MouthOffset;
            }
        }

        public void Drink(float amount)
        {
            _alcoholism.Drink(amount);

            if (amount <= 0f)
                return;

            _lastDrinkAt = Time.time;

            if (_drinking)
                return;

            _drinking = true;
            DrinkStarted?.Invoke();
        }

        public void Sober()
        {
            _alcoholism.Drink(-_alcoholism.Level);
        }

        private void Awake()
        {
            if (visionVolume == null)
                visionVolume = GetComponent<Volume>();
        }

        private void Update()
        {
            _alcoholism.Tick(Time.deltaTime);

            if (_drinking && Time.time - _lastDrinkAt > 0.25f)
                _drinking = false;

            if (visionVolume != null)
                visionVolume.weight = _alcoholism.Smoothed;

            Shader.SetGlobalFloat(BlurId, _alcoholism.Blur);
            Shader.SetGlobalFloat(DiplopiaId, _alcoholism.Diplopia);
            Shader.SetGlobalFloat(SwirlId, _alcoholism.Swirl);
            Shader.SetGlobalFloat(WarpId, _alcoholism.Warp);
        }

        private void OnDisable()
        {
            if (visionVolume != null)
                visionVolume.weight = 0f;

            Shader.SetGlobalFloat(BlurId, 0f);
            Shader.SetGlobalFloat(DiplopiaId, 0f);
            Shader.SetGlobalFloat(SwirlId, 0f);
            Shader.SetGlobalFloat(WarpId, 0f);
        }
    }
}
