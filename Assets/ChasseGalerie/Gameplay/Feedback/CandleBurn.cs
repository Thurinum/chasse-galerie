using UnityEngine;
using Zenject;

namespace ChasseGalerie.Gameplay
{
    public sealed class CandleBurn : MonoBehaviour
    {
        [SerializeField] private Light candleLight;

        private GameLoopService _loop;
        private GameLoopConfig _config;
        private Renderer[] _renderers;
        private Vector3 _initialScale;
        private Vector3 _bottomLocal;
        private Vector3 _bottomParent;
        private float _initialLight;

        [Inject]
        private void Construct(GameLoopService loop, GameLoopConfig config)
        {
            _loop = loop;
            _config = config;
        }

        private void Awake()
        {
            _renderers = GetComponentsInChildren<Renderer>(true);
            _initialScale = transform.localScale;

            var bottomWorld = ComputeBottomWorld();
            _bottomLocal = transform.InverseTransformPoint(bottomWorld);
            _bottomParent = transform.localPosition
                + transform.localRotation * Vector3.Scale(_bottomLocal, _initialScale);
            _initialLight = candleLight.intensity;
        }

        private void Start()
        {
            _loop.ClockUpdated += Apply;
            Apply(_loop.Progress);
        }

        private void OnDestroy()
        {
            _loop.ClockUpdated -= Apply;
        }

        private Vector3 ComputeBottomWorld()
        {
            var bounds = _renderers[0].bounds;

            for (var i = 1; i < _renderers.Length; i++)
                bounds.Encapsulate(_renderers[i].bounds);

            return new Vector3(transform.position.x, bounds.min.y, transform.position.z);
        }

        private void Apply(float progress)
        {
            var t = Mathf.Clamp01(progress);
            var scale = Mathf.LerpUnclamped(1f, _config.CandleMinScale, t);
            var scaledBottom = transform.localRotation * Vector3.Scale(_bottomLocal, _initialScale * scale);

            transform.localScale = _initialScale * scale;
            transform.localPosition = _bottomParent - scaledBottom;
            candleLight.intensity = Mathf.LerpUnclamped(_initialLight, _initialLight * _config.CandleMinLight, t);
        }
    }
}
