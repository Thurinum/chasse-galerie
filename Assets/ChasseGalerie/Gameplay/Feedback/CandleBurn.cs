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

            if (candleLight != null)
                _initialLight = candleLight.intensity;
        }

        private void Start()
        {
            if (_loop == null)
                return;

            _loop.ClockUpdated += Apply;
            Apply(_loop.Progress);
        }

        private void OnDestroy()
        {
            if (_loop != null)
                _loop.ClockUpdated -= Apply;
        }

        private Vector3 ComputeBottomWorld()
        {
            var hasBounds = false;
            var bounds = new Bounds(transform.position, Vector3.zero);

            foreach (var source in _renderers)
            {
                if (source == null)
                    continue;

                if (!hasBounds)
                {
                    bounds = source.bounds;
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(source.bounds);
                }
            }

            return new Vector3(transform.position.x, bounds.min.y, transform.position.z);
        }

        private void Apply(float progress)
        {
            var t = Mathf.Clamp01(progress);
            var minScale = _config != null ? _config.CandleMinScale : 0.2f;
            var scale = Mathf.LerpUnclamped(1f, minScale, t);

            var scaledBottom = transform.localRotation * Vector3.Scale(_bottomLocal, _initialScale * scale);

            transform.localScale = _initialScale * scale;
            transform.localPosition = _bottomParent - scaledBottom;

            if (candleLight == null)
                return;

            var minLight = _config != null ? _config.CandleMinLight : 0.15f;
            candleLight.intensity = Mathf.LerpUnclamped(_initialLight, _initialLight * minLight, t);
        }
    }
}
