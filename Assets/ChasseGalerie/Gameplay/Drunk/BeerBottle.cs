using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using Zenject;

namespace ChasseGalerie.Gameplay
{
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(XRGrabInteractable))]
    [AddComponentMenu("Chasse Galerie/Gameplay/Beer Bottle")]
    public sealed class BeerBottle : MonoBehaviour
    {
        [Inject] private AlcoholismComponent _alcoholism;
        [Inject] private AlcoholismConfig _config;

        [Tooltip("Selection source for the bottle.")]
        [SerializeField] private XRGrabInteractable grip;

        [Tooltip("Point of the bottle the hand holds. The bottle snaps so this point sits in the palm.")]
        [SerializeField] private Transform gripPoint;

        [Tooltip("Neck opening of the bottle. Drinking is measured from here.")]
        [SerializeField] private Transform opening;

        [Tooltip("Only these hand roots can grab the bottle. Empty on a prefab: resolved at runtime.")]
        [SerializeField] private Transform[] rightHandRoots;

        private Rigidbody _body;
        private Transform _attach;
        private Transform _canoe;
        private XRSelectFilterDelegate _rightHandFilter;
        private Vector3 _localPosition;
        private Quaternion _localRotation;
        private Vector3 _localVelocity;
        private bool _localReady;
        private bool _held;

        public bool IsHeld => _held;

        public void SetCanoe(Transform canoe)
        {
            _canoe = canoe;
            _localReady = false;

            if (canoe != null && transform.parent != canoe)
                transform.SetParent(canoe, true);
        }

        private void Awake()
        {
            _body = GetComponent<Rigidbody>();
            _body.useGravity = false;
            _body.isKinematic = true;
            _body.interpolation = RigidbodyInterpolation.None;
            _body.collisionDetectionMode = CollisionDetectionMode.Discrete;

            if (grip == null)
                grip = GetComponent<XRGrabInteractable>();

            if (gripPoint == null)
                gripPoint = transform;

            if (opening == null)
                opening = transform;

            if (rightHandRoots == null || rightHandRoots.Length == 0)
                rightHandRoots = FindRightHandRoots();

            AlignVisualToCollider();

            if (grip != null)
            {
                grip.movementType = XRBaseInteractable.MovementType.Instantaneous;
                grip.trackPosition = false;
                grip.trackRotation = false;
                grip.trackScale = false;
                grip.addDefaultGrabTransformers = false;
                grip.unparentTransformOnGrab = false;
                grip.retainTransformParent = true;
                grip.throwOnDetach = false;

                if (rightHandRoots.Length > 0)
                {
                    _rightHandFilter = new XRSelectFilterDelegate(IsRightHand);
                    grip.selectFilters.Add(_rightHandFilter);
                }
            }
        }

        private void Start()
        {
            var canoe = ResolveCanoe();

            if (canoe != null && transform.parent != canoe)
                transform.SetParent(canoe, true);

            BeginFreefall();
        }

        private void AlignVisualToCollider()
        {
            var collider = GetComponent<Collider>();

            if (collider == null)
                return;

            Transform model = null;

            foreach (Transform child in transform)
            {
                if (child.GetComponentInChildren<MeshRenderer>(true) != null)
                {
                    model = child;
                    break;
                }
            }

            if (model == null)
                return;

            var bounds = new Bounds();
            var hasBounds = false;
            var rootToLocal = transform.worldToLocalMatrix;

            foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                var filter = renderer.GetComponent<MeshFilter>();

                if (filter == null || filter.sharedMesh == null)
                    continue;

                var meshBounds = filter.sharedMesh.bounds;
                var matrix = rootToLocal * renderer.localToWorldMatrix;

                for (var i = 0; i < 8; i++)
                {
                    var corner = new Vector3(
                        (i & 1) == 0 ? meshBounds.min.x : meshBounds.max.x,
                        (i & 2) == 0 ? meshBounds.min.y : meshBounds.max.y,
                        (i & 4) == 0 ? meshBounds.min.z : meshBounds.max.z);
                    var point = matrix.MultiplyPoint3x4(corner);

                    if (!hasBounds)
                    {
                        bounds = new Bounds(point, Vector3.zero);
                        hasBounds = true;
                    }
                    else
                    {
                        bounds.Encapsulate(point);
                    }
                }
            }

            if (!hasBounds)
                return;

            float desiredBottom;

            if (collider is CapsuleCollider capsule)
                desiredBottom = capsule.center.y - capsule.height * 0.5f;
            else if (collider is BoxCollider box)
                desiredBottom = box.center.y - box.size.y * 0.5f;
            else
                desiredBottom = 0f;

            var delta = desiredBottom - bounds.min.y;

            if (Mathf.Abs(delta) < 0.001f)
                return;

            model.localPosition += new Vector3(0f, delta, 0f);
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
            Release();
        }

        private void OnDestroy()
        {
            if (grip != null && _rightHandFilter != null)
                grip.selectFilters.Remove(_rightHandFilter);
        }

        private static Transform[] FindRightHandRoots()
        {
            var roots = new List<Transform>();
            var transforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            foreach (var candidate in transforms)
            {
                if (candidate.name != "Right Controller" && candidate.name != "Right Hand")
                    continue;

                if (candidate.parent != null && candidate.parent.name == "Camera Offset")
                    roots.Add(candidate);
            }

            return roots.ToArray();
        }

        private bool IsRightHand(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
        {
            if (interactor == null)
                return false;

            if (rightHandRoots == null || rightHandRoots.Length == 0)
                return true;

            foreach (var root in rightHandRoots)
            {
                if (root != null && interactor.transform.IsChildOf(root))
                    return true;
            }

            return false;
        }

        private void OnSelectEntered(SelectEnterEventArgs args)
        {
            _held = true;
            _body.isKinematic = true;
            _attach = args.interactorObject.GetAttachTransform(grip);
        }

        private void OnSelectExited(SelectExitEventArgs args)
        {
            if (grip != null && grip.isSelected && grip.interactorsSelecting.Count > 0)
            {
                _attach = grip.interactorsSelecting[0].GetAttachTransform(grip);
                return;
            }

            Release();
        }

        private void Release()
        {
            _held = false;
            _attach = null;
            BeginFreefall();
        }

        public void PlaceAt(Vector3 position, Quaternion rotation)
        {
            _held = false;
            _attach = null;

            var canoe = ResolveCanoe();

            if (canoe != null && transform.parent != canoe)
                transform.SetParent(canoe, true);

            transform.SetPositionAndRotation(position, rotation);
            BeginFreefall();
        }

        private void BeginFreefall()
        {
            _localReady = false;
            _localVelocity = Vector3.zero;

            if (_body != null)
            {
                _body.isKinematic = true;
                _body.useGravity = false;
            }
        }

        private void Update()
        {
            if (_held && (grip == null || !grip.isSelected))
                Release();

            if (!_held)
                return;

            var mouth = _alcoholism.MouthPosition;
            var openingPosition = opening.position;

            bool nearMouth = (openingPosition - mouth).sqrMagnitude <= _config.SipDistance * _config.SipDistance;
            bool tipped = Vector3.Angle(transform.up, Vector3.up) >= _config.SipTiltDegrees;

            if (nearMouth && tipped)
                _alcoholism.Drink(_config.DrinkRate * Time.deltaTime);
        }

        private void LateUpdate()
        {
            if (!_held || _attach == null)
                return;

            var handRotation = _attach.rotation;
            var gripLocalRotation = gripPoint.localRotation;
            var targetRotation = handRotation * Quaternion.Inverse(gripLocalRotation);
            var targetPosition = _attach.position - targetRotation * gripPoint.localPosition;

            if (!IsFinite(targetPosition))
                return;

            transform.SetPositionAndRotation(targetPosition, targetRotation);
        }

        private void FixedUpdate()
        {
            if (_held)
                return;

            var canoe = ResolveCanoe();

            if (canoe == null)
                return;

            if (transform.parent != canoe)
                transform.SetParent(canoe, true);

            if (!_localReady)
            {
                _localPosition = transform.localPosition;
                _localRotation = transform.localRotation;
                _localVelocity = Vector3.zero;
                _localReady = true;
            }

            float dt = Time.fixedDeltaTime;
            var min = _config.ContainMin;
            var max = _config.ContainMax;

            var gravity = canoe.InverseTransformDirection(Physics.gravity);
            _localVelocity += gravity * dt;
            _localVelocity *= Mathf.Clamp01(1f - _config.BottleDrag * dt);
            _localPosition += _localVelocity * dt;

            ClampAxis(ref _localPosition.x, ref _localVelocity.x, min.x, max.x);
            ClampAxis(ref _localPosition.y, ref _localVelocity.y, min.y, max.y);
            ClampAxis(ref _localPosition.z, ref _localVelocity.z, min.z, max.z);

            _localRotation = Quaternion.RotateTowards(
                _localRotation,
                Quaternion.identity,
                _config.BottleUprightSpeed * dt);

            transform.localPosition = _localPosition;
            transform.localRotation = _localRotation;
        }

        private void ClampAxis(ref float position, ref float velocity, float min, float max)
        {
            if (position < min)
            {
                position = min;

                if (velocity < 0f)
                    velocity = -velocity * _config.BottleBounce;
            }
            else if (position > max)
            {
                position = max;

                if (velocity > 0f)
                    velocity = -velocity * _config.BottleBounce;
            }
        }

        private Transform ResolveCanoe()
        {
            if (_canoe != null)
                return _canoe;

            var parent = transform.parent;

            if (parent != null && parent.name == "Canoe")
            {
                _canoe = parent;
                return _canoe;
            }

            var canoeObject = GameObject.Find("Canoe");

            if (canoeObject != null)
                _canoe = canoeObject.transform;

            return _canoe;
        }

        private static bool IsFinite(Vector3 value)
        {
            return float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z);
        }
    }
}
