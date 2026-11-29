using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using Zenject;

namespace ChasseGalerie
{
    public sealed class CanoeTether : MonoBehaviour
    {
        [SerializeField] private XRGrabInteractable grip;
        [SerializeField] private Transform topAnchor;
        [SerializeField] private LineRenderer line;

        private ICanoeMotion _canoe;
        private CanoeTetherConfig _config;

        private Vector3 _restGripLocalPosition;
        private Quaternion _restGripLocalRotation;
        private Vector3 _grabWorldOffset;
        private float _grabStartLocalY;
        private IXRInteractor _interactor;

        public bool IsGrabbed { get; private set; }
        public float Pull { get; private set; }
        public float LastLiftForce { get; private set; }

        [Inject]
        private void Construct(ICanoeMotion canoe, CanoeTetherConfig config)
        {
            _canoe = canoe;
            _config = config;
        }

        private void Awake()
        {
            if (grip == null)
                return;

            _restGripLocalPosition = grip.transform.localPosition;
            _restGripLocalRotation = grip.transform.localRotation;

            if (line != null)
                line.positionCount = 3;
        }

        private void OnEnable()
        {
            if (grip == null)
                return;

            grip.selectEntered.AddListener(OnSelectEntered);
            grip.selectExited.AddListener(OnSelectExited);
        }

        private void OnDisable()
        {
            if (grip == null)
                return;

            grip.selectEntered.RemoveListener(OnSelectEntered);
            grip.selectExited.RemoveListener(OnSelectExited);
        }

        private void OnSelectEntered(SelectEnterEventArgs args)
        {
            IsGrabbed = true;
            _interactor = args.interactorObject;
            _grabWorldOffset = grip.transform.position - _interactor.transform.position;
            _grabStartLocalY = grip.transform.localPosition.y;
        }

        private void OnSelectExited(SelectExitEventArgs args)
        {
            if (grip != null && grip.isSelected && grip.interactorsSelecting.Count > 0)
            {
                _interactor = grip.interactorsSelecting[0];
                return;
            }

            IsGrabbed = false;
            _interactor = null;
        }

        private void FixedUpdate()
        {
            if (grip == null)
                return;

            var deltaTime = Time.fixedDeltaTime;
            LastLiftForce = 0f;

            if (IsGrabbed && _interactor != null)
            {
                var offset = _grabStartLocalY - grip.transform.localPosition.y;
                var targetPull = Mathf.Clamp(offset / _config.PullRange, -1f, 1f);
                var blend = 1f - Mathf.Exp(-_config.InputSmoothing * deltaTime);
                Pull = Mathf.Lerp(Pull, targetPull, blend);

                if (Mathf.Abs(Pull) <= 0.001f)
                    return;

                LastLiftForce = Pull * _config.LiftForce;
                _canoe.ApplyForce(Vector3.up * LastLiftForce, transform.position);
                return;
            }

            Pull = 0f;
            grip.transform.localPosition = Vector3.MoveTowards(
                grip.transform.localPosition,
                _restGripLocalPosition,
                _config.ReturnSpeed * deltaTime);
            grip.transform.localRotation = Quaternion.RotateTowards(
                grip.transform.localRotation,
                _restGripLocalRotation,
                _config.ReturnSpeed * Mathf.Rad2Deg * deltaTime);
        }

        private void LateUpdate()
        {
            if (grip == null)
                return;

            if (IsGrabbed && _interactor != null)
                grip.transform.position = _interactor.transform.position + _grabWorldOffset;

            if (line == null || topAnchor == null)
                return;

            line.SetPosition(0, topAnchor.position);
            line.SetPosition(1, grip.transform.position);
            line.SetPosition(2, transform.position);
        }
    }
}
