using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using Zenject;

namespace ChasseGalerie
{
    public sealed class Oar : MonoBehaviour
    {
        [SerializeField] XRGrabInteractable grip;
        [SerializeField] Transform bladeTip;

        [Header("Rotation Limits")]
        [SerializeField, Min(0f)] float maxSweepAngle = 55f;
        [SerializeField] float minPitchAngle = -25f;
        [SerializeField] float maxPitchAngle = 55f;
        [SerializeField, Min(0f)] float followDegreesPerSecond = 900f;
        [SerializeField, Min(0f)] float returnDegreesPerSecond = 120f;

        [Header("Grip")]
        [SerializeField, Min(0f)] float releaseDistance = 0.5f;

        [Header("Blade")]
        [SerializeField, Min(0f)] float bladeDrag = 25f;
        [SerializeField, Min(0f)] float maxBladeForce = 350f;
        [SerializeField, Min(0.01f)] float bladeVelocitySmoothing = 14f;

        [Header("Haptics")]
        [SerializeField, Min(0f)] float hapticForceThreshold = 25f;
        [SerializeField, Range(0f, 1f)] float hapticAmplitude = 0.15f;
        [SerializeField, Min(0f)] float hapticDuration = 0.05f;
        [SerializeField, Min(0f)] float hapticInterval = 0.08f;

        ICanoeMotion _canoe;
        ICanoePropulsion _propulsion;
        IPlayerCharacter _player;

        Quaternion _restLocalRotation;
        Vector3 _previousBladePosition;
        Vector3 _smoothedBladeVelocity;
        bool _hasBladeSample;
        bool _isGrabbed;
        IXRSelectInteractor _interactor;
        float _hapticTimer;

        [Inject]
        void Construct(ICanoeMotion canoe, ICanoePropulsion propulsion, IPlayerCharacter player)
        {
            _canoe = canoe;
            _propulsion = propulsion;
            _player = player;
        }

        void Awake()
        {
            _restLocalRotation = transform.localRotation;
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
            _hasBladeSample = false;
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
        }

        void Update()
        {
            if (grip == null || bladeTip == null)
                return;

            var deltaTime = Time.deltaTime;

            if (_isGrabbed && _interactor != null)
            {
                var handPosition = _interactor.transform.position;

                if ((handPosition - grip.transform.position).sqrMagnitude > releaseDistance * releaseDistance)
                {
                    var interactor = _interactor;
                    _isGrabbed = false;
                    _interactor = null;

                    if (grip.interactionManager != null)
                        grip.interactionManager.SelectExit(interactor, grip);

                    ReturnToRest(deltaTime);
                    return;
                }

                RotateTowardsHand(handPosition, deltaTime);
                SampleBladeVelocity(deltaTime);
                ApplyHaptics(deltaTime);
                return;
            }

            ReturnToRest(deltaTime);
            _hasBladeSample = false;
            _smoothedBladeVelocity = Vector3.zero;
        }

        void FixedUpdate()
        {
            if (!_isGrabbed || _interactor == null || !_hasBladeSample)
                return;

            var bladePosition = bladeTip.position;
            var bladeNormal = transform.right;
            var normalSpeed = Vector3.Dot(_smoothedBladeVelocity, bladeNormal);
            var dragForce = -bladeNormal * (normalSpeed * Mathf.Abs(normalSpeed) * bladeDrag);
            var force = Vector3.ClampMagnitude(dragForce, maxBladeForce);

            if (force.sqrMagnitude > 0.0001f)
            {
                _canoe.ApplyForce(force, bladePosition);
                _propulsion.Engage();
            }
        }

        void RotateTowardsHand(Vector3 handPosition, float deltaTime)
        {
            var pivotLocal = transform.localPosition;
            var handLocal = transform.parent.InverseTransformPoint(handPosition);
            var toHand = handLocal - pivotLocal;

            if (toHand.sqrMagnitude < 0.0001f)
                return;

            var inboard = (_restLocalRotation * Vector3.forward).normalized;
            var forward = Vector3.ProjectOnPlane(Vector3.forward, inboard);

            if (forward.sqrMagnitude < 0.0001f)
                forward = Vector3.ProjectOnPlane(Vector3.right, inboard);

            forward.Normalize();

            var yaw = Mathf.Atan2(Vector3.Dot(toHand, forward), Vector3.Dot(toHand, inboard));
            var pitch = Mathf.Asin(Mathf.Clamp(Vector3.Dot(toHand.normalized, Vector3.up), -1f, 1f));

            yaw = Mathf.Clamp(yaw, -maxSweepAngle * Mathf.Deg2Rad, maxSweepAngle * Mathf.Deg2Rad);
            pitch = Mathf.Clamp(pitch, minPitchAngle * Mathf.Deg2Rad, maxPitchAngle * Mathf.Deg2Rad);

            var direction = inboard * (Mathf.Cos(pitch) * Mathf.Cos(yaw))
                            + forward * (Mathf.Cos(pitch) * Mathf.Sin(yaw))
                            + Vector3.up * Mathf.Sin(pitch);

            var targetRotation = Quaternion.LookRotation(direction, Vector3.up);
            transform.localRotation = Quaternion.RotateTowards(
                transform.localRotation,
                targetRotation,
                followDegreesPerSecond * deltaTime);
        }

        void SampleBladeVelocity(float deltaTime)
        {
            var bladePosition = bladeTip.position;

            if (!_hasBladeSample)
            {
                _previousBladePosition = bladePosition;
                _hasBladeSample = true;
                return;
            }

            var bladeVelocity = (bladePosition - _previousBladePosition) / deltaTime;
            _previousBladePosition = bladePosition;

            var relativeVelocity = bladeVelocity - _canoe.GetPointVelocity(bladePosition);
            var blend = 1f - Mathf.Exp(-bladeVelocitySmoothing * deltaTime);
            _smoothedBladeVelocity = Vector3.Lerp(_smoothedBladeVelocity, relativeVelocity, blend);
        }

        void ApplyHaptics(float deltaTime)
        {
            _hapticTimer -= deltaTime;

            if (_hapticTimer > 0f)
                return;

            var intensity = _smoothedBladeVelocity.magnitude * bladeDrag;

            if (intensity < hapticForceThreshold)
                return;

            _player.SendHaptic(
                _interactor,
                hapticAmplitude * Mathf.Clamp01(intensity / maxBladeForce),
                hapticDuration);
            _hapticTimer = hapticInterval;
        }

        void ReturnToRest(float deltaTime)
        {
            transform.localRotation = Quaternion.RotateTowards(
                transform.localRotation,
                _restLocalRotation,
                returnDegreesPerSecond * deltaTime);
        }
    }
}
