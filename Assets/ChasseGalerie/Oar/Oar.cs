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
        [SerializeField] XRGrabInteractable grip;
        [SerializeField] Transform handle;
        [SerializeField] Transform pivot;
        [SerializeField] Transform oarlock;
        [SerializeField] Transform bladeTip;

        ICanoeMotion _canoe;
        ICanoePropulsion _propulsion;
        OarConfig _config;
        PaddleMotionConfig _motion;

        Rigidbody _body;
        Vector3 _restLocalPosition;
        Vector3 _restLocalScale;
        Quaternion _restLocalRotation;
        Vector3 _handleLocal;
        Vector3 _pivotLocal;
        Vector3 _smoothedHandLocal;
        Vector3 _targetLocalPosition;
        Quaternion _targetLocalRotation;
        Vector3 _previousBladePosition;
        Vector3 _smoothedBladeVelocity;
        bool _hasSmoothedHand;
        bool _hasTarget;
        bool _hasBladeSample;
        bool _isGrabbed;
        IXRSelectInteractor _interactor;

        [Inject]
        void Construct(ICanoeMotion canoe, ICanoePropulsion propulsion, OarConfig config, PaddleMotionConfig motion)
        {
            _canoe = canoe;
            _propulsion = propulsion;
            _config = config;
            _motion = motion;
        }

        void Awake()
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

        void OnEnable()
        {
            if (grip == null)
                return;

            grip.selectEntered.AddListener(OnSelectEntered);
            grip.selectExited.AddListener(OnSelectExited);
        }

        void OnDisable()
        {
            if (grip == null)
                return;

            grip.selectEntered.RemoveListener(OnSelectEntered);
            grip.selectExited.RemoveListener(OnSelectExited);
        }

        void OnSelectEntered(SelectEnterEventArgs args)
        {
            _isGrabbed = true;
            _interactor = args.interactorObject;
            _smoothedHandLocal = _canoe.Body.transform.InverseTransformPoint(handle.position);
            _hasSmoothedHand = true;
            _hasBladeSample = false;
            _smoothedBladeVelocity = Vector3.zero;
        }

        void OnSelectExited(SelectExitEventArgs args)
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
        }

        void Update()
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

        void LateUpdate()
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

        void FixedUpdate()
        {
            if (!_isGrabbed || _interactor == null)
            {
                _hasBladeSample = false;
                _smoothedBladeVelocity = Vector3.zero;
                return;
            }

            var bladePosition = bladeTip.position;

            if (!_hasBladeSample)
            {
                _previousBladePosition = bladePosition;
                _hasBladeSample = true;
                return;
            }

            var deltaTime = Time.fixedDeltaTime;
            var bladeVelocity = (bladePosition - _previousBladePosition) / deltaTime;
            _previousBladePosition = bladePosition;

            var relativeVelocity = bladeVelocity - _canoe.GetPointVelocity(bladePosition);
            var blend = 1f - Mathf.Exp(-_config.BladeVelocitySmoothing * deltaTime);
            _smoothedBladeVelocity = Vector3.Lerp(_smoothedBladeVelocity, relativeVelocity, blend);

            if (Vector3.Dot(_smoothedBladeVelocity, _canoe.Body.transform.forward) >= 0f)
                return;

            var bladeNormal = Vector3.ProjectOnPlane(transform.right, Vector3.up);

            if (bladeNormal.sqrMagnitude < 0.0001f)
                return;

            bladeNormal.Normalize();
            var normalSpeed = Vector3.Dot(_smoothedBladeVelocity, bladeNormal);
            var normalForce = _motion.BladeGrip * normalSpeed
                + _motion.BladeDrag * normalSpeed * Mathf.Abs(normalSpeed);
            var force = Vector3.ClampMagnitude(-bladeNormal * normalForce, _motion.MaxBladeForce);

            if (force.sqrMagnitude > 0.0001f)
            {
                var forward = _canoe.Body.transform.forward;
                var thrust = Vector3.Project(force, forward);

                _canoe.ApplyForce(thrust, _canoe.Body.worldCenterOfMass);
                _canoe.ApplyForce(force - thrust, bladePosition);
                _propulsion.Engage();
            }
        }

        void UpdateTarget(Vector3 handLocal)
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

        static bool IsFinite(Vector3 value)
        {
            return float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z);
        }
    }
}
