using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using Zenject;

namespace ChasseGalerie
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class Oar : MonoBehaviour
    {
        [SerializeField] private XRGrabInteractable grip;
        [SerializeField] private Transform handle;
        [SerializeField] private Transform pivot;
        [SerializeField] private Transform oarlock;
        [SerializeField] private Transform bladeTip;

        private ICanoeMotion _canoe;
        private OarConfig _config;

        private Rigidbody _body;
        private Vector3 _restLocalPosition;
        private Vector3 _restLocalScale;
        private Quaternion _restLocalRotation;
        private Vector3 _handleLocal;
        private Vector3 _pivotLocal;
        private Vector3 _smoothedHandLocal;
        private Vector3 _targetLocalPosition;
        private Quaternion _targetLocalRotation;
        private Vector3 _previousHandLocal;
        private Vector3 _smoothedHandVelocity;
        private bool _hasSmoothedHand;
        private bool _hasTarget;
        private bool _hasHandSample;
        private bool _isGrabbed;
        private IXRSelectInteractor _interactor;
        private float _selectedAt;

        public float ForwardSpeed { get; private set; }
        public float LateralSpeed { get; private set; }
        public Vector3 HandLocal { get; private set; }
        public Vector3 HandVelocity { get; private set; }
        public bool IsSelected => grip != null && grip.isSelected;
        public bool StrokeReady => Time.time - _selectedAt >= _config.GrabSettleTime;

        [Inject]
        private void Construct(ICanoeMotion canoe, OarConfig config)
        {
            _canoe = canoe;
            _config = config;
        }

        private void Awake()
        {
            _body = GetComponent<Rigidbody>();
            _body.useGravity = false;
            _body.isKinematic = true;
            _body.interpolation = RigidbodyInterpolation.None;
            _body.collisionDetectionMode = CollisionDetectionMode.Discrete;

            if (grip != null)
            {
                grip.movementType = XRBaseInteractable.MovementType.Instantaneous;
                grip.trackPosition = false;
                grip.trackRotation = false;
                grip.trackScale = false;
                grip.addDefaultGrabTransformers = false;
                grip.unparentTransformOnGrab = false;
                grip.retainTransformParent = true;
            }

            _restLocalPosition = transform.localPosition;
            _restLocalScale = transform.localScale;
            _restLocalRotation = transform.localRotation;
            _handleLocal = handle.localPosition;
            _pivotLocal = pivot.localPosition;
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
            _isGrabbed = true;
            _selectedAt = Time.time;
            _interactor = args.interactorObject;
            _smoothedHandLocal = _canoe.Body.transform.InverseTransformPoint(handle.position);
            _hasSmoothedHand = true;
            _hasHandSample = false;
            _smoothedHandVelocity = Vector3.zero;
        }

        private void OnSelectExited(SelectExitEventArgs args)
        {
            if (grip != null && grip.isSelected && grip.interactorsSelecting.Count > 0)
            {
                _interactor = grip.interactorsSelecting[0];
                return;
            }

            _isGrabbed = false;
            _interactor = null;
            _hasTarget = false;
            _hasSmoothedHand = false;
            _hasHandSample = false;
            _smoothedHandVelocity = Vector3.zero;
            ForwardSpeed = 0f;
            LateralSpeed = 0f;
        }

        private void Update()
        {
            if (grip == null || handle == null || pivot == null || oarlock == null || bladeTip == null)
                return;

            if (_isGrabbed && _interactor != null)
            {
                var canoe = _canoe.Body.transform;
                var handLocal = canoe.InverseTransformPoint(_interactor.transform.position);

                if (!IsFinite(handLocal) || handLocal.sqrMagnitude > _config.MaxHandDistance * _config.MaxHandDistance)
                {
                    _hasTarget = false;
                    return;
                }

                if (!_hasSmoothedHand)
                {
                    _smoothedHandLocal = handLocal;
                    _hasSmoothedHand = true;
                }

                var blend = 1f - Mathf.Exp(-_config.HandSmoothing * Time.deltaTime);
                _smoothedHandLocal = Vector3.Lerp(_smoothedHandLocal, handLocal, blend);
                _hasTarget = true;
                UpdateTarget(_smoothedHandLocal);
                return;
            }

            _hasTarget = false;
        }

        private void LateUpdate()
        {
            var deltaTime = Time.deltaTime;

            transform.localScale = _restLocalScale;

            if (_hasTarget)
            {
                transform.localRotation = _targetLocalRotation;
                transform.localPosition = _targetLocalPosition;
                return;
            }

            transform.localPosition = Vector3.MoveTowards(
                transform.localPosition,
                _restLocalPosition,
                _config.ReturnPositionSpeed * deltaTime);
            transform.localRotation = Quaternion.RotateTowards(
                transform.localRotation,
                _restLocalRotation,
                _config.ReturnRotationSpeed * deltaTime);
        }

        private void FixedUpdate()
        {
            ForwardSpeed = 0f;
            LateralSpeed = 0f;
            HandVelocity = Vector3.zero;

            if (!_isGrabbed || _interactor == null)
            {
                _hasHandSample = false;
                _smoothedHandVelocity = Vector3.zero;
                return;
            }

            var canoe = _canoe.Body.transform;
            var handLocal = canoe.InverseTransformPoint(_interactor.transform.position);

            if (!IsFinite(handLocal))
                return;

            if (!_hasHandSample)
            {
                _previousHandLocal = handLocal;
                _hasHandSample = true;
                return;
            }

            var deltaTime = Time.fixedDeltaTime;
            var handVelocity = (handLocal - _previousHandLocal) / deltaTime;
            _previousHandLocal = handLocal;

            var blend = 1f - Mathf.Exp(-_config.BladeVelocitySmoothing * deltaTime);
            _smoothedHandVelocity = Vector3.Lerp(_smoothedHandVelocity, handVelocity, blend);

            HandLocal = handLocal;
            HandVelocity = _smoothedHandVelocity;
            ForwardSpeed = Vector3.Dot(_smoothedHandVelocity, canoe.forward);
            LateralSpeed = Vector3.Dot(_smoothedHandVelocity, canoe.right);
        }

        private void UpdateTarget(Vector3 handLocal)
        {
            var oarlockLocal = _canoe.Body.transform.InverseTransformPoint(oarlock.position);
            var desiredDirection = handLocal - oarlockLocal;

            if (desiredDirection.sqrMagnitude < 0.0001f)
                return;

            desiredDirection.Normalize();

            var shaftLocal = _handleLocal - _pivotLocal;

            if (shaftLocal.sqrMagnitude < 0.0001f)
                return;

            shaftLocal.Normalize();

            var restShaftInCanoe = _restLocalRotation * shaftLocal;
            var restFrame = Quaternion.LookRotation(restShaftInCanoe, Vector3.up);
            var desiredFrame = Quaternion.LookRotation(desiredDirection, Vector3.up);
            var targetLocalRotation = desiredFrame * Quaternion.Inverse(restFrame) * _restLocalRotation;
            var targetLocalPosition = handLocal - targetLocalRotation * _handleLocal;

            if (!IsFinite(targetLocalPosition))
                return;

            _targetLocalRotation = targetLocalRotation;
            _targetLocalPosition = targetLocalPosition;
        }

        private static bool IsFinite(Vector3 value)
        {
            return float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z);
        }
    }
}
