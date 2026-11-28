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

        [Header("Rotation Limits")]
        [SerializeField, Min(0f)] float maxSweepAngle = 55f;
        [SerializeField] float minPitchAngle = -25f;
        [SerializeField] float maxPitchAngle = 55f;

        [Header("Hand Follow")]
        [SerializeField, Min(0f)] float followSpring = 60f;
        [SerializeField, Min(0f)] float followDamping = 20f;
        [SerializeField, Min(0f)] float maxFollowTorque = 40f;
        [SerializeField, Min(0f)] float releaseDistance = 0.75f;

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

        Rigidbody _body;
        ConfigurableJoint _joint;

        Quaternion _restLocalRotation;
        Vector3 _restHandleDirectionLocal;
        Quaternion _targetRotation;
        Vector3 _smoothedBladeVelocity;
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
            _body = GetComponent<Rigidbody>();
            _body.useGravity = false;
            _body.interpolation = RigidbodyInterpolation.Interpolate;
            _body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            _body.maxAngularVelocity = 10f;

            _restLocalRotation = transform.localRotation;
            _restHandleDirectionLocal = transform.parent.InverseTransformDirection(
                (handle.position - pivot.position).normalized);

            _body.centerOfMass = transform.InverseTransformPoint((handle.position + bladeTip.position) * 0.5f);

            var length = Vector3.Distance(handle.position, bladeTip.position);
            var inertia = _body.mass * length * length / 12f;
            _body.inertiaTensor = new Vector3(inertia, inertia, 0.5f);
            _body.inertiaTensorRotation = Quaternion.identity;

            _targetRotation = transform.rotation;
        }

        void Start()
        {
            transform.SetParent(null, true);

            _joint = gameObject.AddComponent<ConfigurableJoint>();
            _joint.connectedBody = _canoe.Body;
            _joint.autoConfigureConnectedAnchor = false;
            _joint.anchor = transform.InverseTransformPoint(pivot.position);
            _joint.connectedAnchor = _canoe.Body.transform.InverseTransformPoint(oarlock.position);

            _joint.xMotion = ConfigurableJointMotion.Locked;
            _joint.yMotion = ConfigurableJointMotion.Locked;
            _joint.zMotion = ConfigurableJointMotion.Locked;
            _joint.angularXMotion = ConfigurableJointMotion.Free;
            _joint.angularYMotion = ConfigurableJointMotion.Free;
            _joint.angularZMotion = ConfigurableJointMotion.Free;

            _joint.projectionMode = JointProjectionMode.PositionAndRotation;
            _joint.projectionDistance = 0.1f;
            _joint.projectionAngle = 10f;
            _joint.enableCollision = false;
            _joint.enablePreprocessing = true;
            _joint.breakForce = Mathf.Infinity;
            _joint.breakTorque = Mathf.Infinity;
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
        }

        void Update()
        {
            if (grip == null || handle == null || pivot == null || oarlock == null || bladeTip == null)
                return;

            if (_isGrabbed && _interactor != null)
            {
                var handPosition = _interactor.transform.position;

                if ((handPosition - handle.position).sqrMagnitude > releaseDistance * releaseDistance)
                {
                    var interactor = _interactor;
                    _isGrabbed = false;
                    _interactor = null;

                    if (grip.interactionManager != null)
                        grip.interactionManager.SelectExit(interactor, grip);
                }
                else
                {
                    UpdateTargetRotation(handPosition);
                    ApplyHaptics(Time.deltaTime);
                    return;
                }
            }

            _targetRotation = _canoe.Body.transform.rotation * _restLocalRotation;
            _smoothedBladeVelocity = Vector3.zero;
        }

        void FixedUpdate()
        {
            if (_canoe == null || _body == null)
                return;

            ApplyFollowTorque();
            ApplyBladeForce();
        }

        void UpdateTargetRotation(Vector3 handPosition)
        {
            var canoeRotation = _canoe.Body.transform.rotation;
            var handLocal = _canoe.Body.transform.InverseTransformPoint(handPosition);
            var pivotLocal = _canoe.Body.transform.InverseTransformPoint(pivot.position);
            var toHand = handLocal - pivotLocal;

            if (toHand.sqrMagnitude < 0.0001f)
                return;

            var inboard = _restHandleDirectionLocal;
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

            var targetLocal = Quaternion.FromToRotation(_restHandleDirectionLocal, direction) * _restLocalRotation;
            _targetRotation = canoeRotation * targetLocal;
        }

        void ApplyFollowTorque()
        {
            var delta = _targetRotation * Quaternion.Inverse(_body.rotation);
            delta.ToAngleAxis(out var angle, out var axis);

            if (angle > 180f)
                angle -= 360f;

            var torque = axis * (angle * Mathf.Deg2Rad * followSpring) - _body.angularVelocity * followDamping;
            torque = Vector3.ClampMagnitude(torque, maxFollowTorque);

            if (torque.sqrMagnitude > 0.0001f)
                _body.AddTorque(torque, ForceMode.Force);
        }

        void ApplyBladeForce()
        {
            if (!_isGrabbed || _interactor == null)
            {
                _smoothedBladeVelocity = Vector3.zero;
                return;
            }

            var bladePosition = bladeTip.position;
            var relativeVelocity = _body.GetPointVelocity(bladePosition) - _canoe.GetPointVelocity(bladePosition);
            var blend = 1f - Mathf.Exp(-bladeVelocitySmoothing * Time.fixedDeltaTime);
            _smoothedBladeVelocity = Vector3.Lerp(_smoothedBladeVelocity, relativeVelocity, blend);

            var bladeNormal = Vector3.ProjectOnPlane(transform.right, Vector3.up);

            if (bladeNormal.sqrMagnitude < 0.0001f)
                bladeNormal = transform.right;

            bladeNormal.Normalize();
            var normalSpeed = Vector3.Dot(_smoothedBladeVelocity, bladeNormal);
            var dragForce = -bladeNormal * (normalSpeed * Mathf.Abs(normalSpeed) * bladeDrag);
            var force = Vector3.ClampMagnitude(dragForce, maxBladeForce);

            if (force.sqrMagnitude > 0.0001f)
            {
                _canoe.ApplyForce(force, bladePosition);
                _propulsion.Engage();
            }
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
    }
}
