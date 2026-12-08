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
        private XRSelectFilterDelegate _rightHandFilter;
        private bool _held;

        public bool IsHeld => _held;

        private void Awake()
        {
            _body = GetComponent<Rigidbody>();
            _body.useGravity = false;
            _body.isKinematic = true;
            _body.interpolation = RigidbodyInterpolation.Interpolate;
            _body.collisionDetectionMode = CollisionDetectionMode.Discrete;

            if (grip == null)
                grip = GetComponent<XRGrabInteractable>();

            if (gripPoint == null)
                gripPoint = transform;

            if (opening == null)
                opening = transform;

            if (rightHandRoots == null || rightHandRoots.Length == 0)
                rightHandRoots = FindRightHandRoots();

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
            if (transform.parent != null)
                transform.SetParent(null, true);

            Drop();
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
            _body.useGravity = false;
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
            Drop();
        }

        private void Drop()
        {
            if (_body == null)
                return;

            _body.isKinematic = false;
            _body.useGravity = true;
            _body.linearVelocity = Vector3.zero;
            _body.angularVelocity = Vector3.zero;
        }

        private void Update()
        {
            if (!_held)
            {
                EnsureFreeBody();
                return;
            }

            var mouth = _alcoholism.MouthPosition;
            var openingPosition = opening.position;

            bool nearMouth = (openingPosition - mouth).sqrMagnitude <= _config.SipDistance * _config.SipDistance;
            bool tipped = Vector3.Angle(transform.up, Vector3.up) >= _config.SipTiltDegrees;

            if (nearMouth && tipped)
                _alcoholism.Drink(_config.DrinkRate * Time.deltaTime);
        }

        private void EnsureFreeBody()
        {
            if (transform.parent != null)
                transform.SetParent(null, true);

            if (_body.isKinematic || !_body.useGravity)
                Drop();
        }

        public void PlaceAt(Vector3 position, Quaternion rotation)
        {
            _held = false;
            _attach = null;

            transform.SetParent(null, true);
            transform.SetPositionAndRotation(position, rotation);
            Drop();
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

        private static bool IsFinite(Vector3 value)
        {
            return float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z);
        }
    }
}
