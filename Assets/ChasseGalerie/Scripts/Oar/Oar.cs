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
        [SerializeField, Min(0f)] float maxSweepAngle = 85f;
        [SerializeField] float minPitchAngle = -25f;
        [SerializeField] float maxPitchAngle = 55f;

        [Header("Hand Follow")]
        [SerializeField, Min(0f)] float followSpring = 120f;
        [SerializeField, Min(0f)] float followDamping = 22f;
        [SerializeField, Min(0f)] float maxFollowTorque = 100f;
        [SerializeField, Min(0.01f)] float handSmoothing = 25f;

        [Header("Blade")]
        [SerializeField, Min(0f)] float bladeDrag = 25f;
        [SerializeField, Min(0f)] float maxBladeForce = 350f;
        [SerializeField, Min(0.01f)] float bladeVelocitySmoothing = 14f;

        ICanoeMotion _canoe;
        ICanoePropulsion _propulsion;

        Rigidbody _body;
        ConfigurableJoint _joint;

        Quaternion _restLocalRotation;
        Vector3 _restHandleDirectionLocal;
        Quaternion _targetRotation;
        Vector3 _smoothedBladeVelocity;
        bool _isGrabbed;
        IXRSelectInteractor _interactor;
        Vector3 _smoothedHandPosition;
        bool _hasSmoothedHand;

        [Inject]
        void Construct(ICanoeMotion canoe, ICanoePropulsion propulsion)
        {
            _canoe = canoe;
            _propulsion = propulsion;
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

            var gripCollider = handle.GetComponent<Collider>();

            if (gripCollider != null && transform.parent != null)
            {
                IgnoreCollisionsWith(gripCollider, "Oar_L/Grip");
                IgnoreCollisionsWith(gripCollider, "Oar_R/Grip");
                IgnoreCollisionsWith(gripCollider, "String_L/Grip");
                IgnoreCollisionsWith(gripCollider, "String_R/Grip");
            }
        }

        void IgnoreCollisionsWith(Collider collider, string path)
        {
            var other = transform.parent.Find(path);

            if (other == null)
                return;

            var otherCollider = other.GetComponent<Collider>();

            if (otherCollider != null && otherCollider != collider)
                Physics.IgnoreCollision(collider, otherCollider);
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
            _joint.angularXMotion = ConfigurableJointMotion.Limited;
            _joint.angularYMotion = ConfigurableJointMotion.Limited;
            _joint.angularZMotion = ConfigurableJointMotion.Limited;
            _joint.lowAngularXLimit = new SoftJointLimit { limit = -110f };
            _joint.highAngularXLimit = new SoftJointLimit { limit = 110f };
            _joint.angularYLimit = new SoftJointLimit { limit = 110f };
            _joint.angularZLimit = new SoftJointLimit { limit = 110f };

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
            _smoothedHandPosition = _interactor.transform.position;
            _hasSmoothedHand = true;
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
            _hasSmoothedHand = false;
        }

        void Update()
        {
            if (grip == null || handle == null || pivot == null || oarlock == null || bladeTip == null)
                return;

            if (_isGrabbed && _interactor != null)
            {
                var handPosition = _interactor.transform.position;

                if (!_hasSmoothedHand)
                {
                    _smoothedHandPosition = handPosition;
                    _hasSmoothedHand = true;
                }

                var blend = 1f - Mathf.Exp(-handSmoothing * Time.deltaTime);
                _smoothedHandPosition = Vector3.Lerp(_smoothedHandPosition, handPosition, blend);
                UpdateTargetRotation(_smoothedHandPosition);
                return;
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

            var targetLocal = Quaternion.LookRotation(direction, Vector3.up);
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

    }
}
