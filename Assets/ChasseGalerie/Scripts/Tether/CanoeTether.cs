using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using Zenject;

namespace ChasseGalerie
{
    public sealed class CanoeTether : MonoBehaviour
    {
        [SerializeField] XRGrabInteractable grip;
        [SerializeField] Transform topAnchor;
        [SerializeField] LineRenderer line;

        [Header("Lift")]
        [SerializeField, Min(0.01f)] float pullRange = 0.35f;
        [SerializeField, Min(0f)] float liftForce = 300f;
        [SerializeField, Min(0.01f)] float inputSmoothing = 12f;
        [SerializeField, Min(0f)] float returnSpeed = 2.5f;

        [Header("Haptics")]
        [SerializeField, Range(0f, 0.25f)] float pullDeadZone = 0.15f;
        [SerializeField, Range(0f, 1f)] float hapticAmplitude = 0.06f;
        [SerializeField, Min(0f)] float hapticDuration = 0.05f;
        [SerializeField, Min(0f)] float hapticInterval = 0.1f;

        ICanoeMotion _canoe;
        IPlayerCharacter _player;

        Vector3 _restGripLocalPosition;
        Quaternion _restGripLocalRotation;
        Vector3 _grabWorldOffset;
        float _grabStartLocalY;
        IXRInteractor _interactor;
        bool _isGrabbed;
        float _pull;
        float _hapticTimer;

        [Inject]
        void Construct(ICanoeMotion canoe, IPlayerCharacter player)
        {
            _canoe = canoe;
            _player = player;
        }

        void Awake()
        {
            if (grip == null)
                return;

            _restGripLocalPosition = grip.transform.localPosition;
            _restGripLocalRotation = grip.transform.localRotation;

            if (line != null)
                line.positionCount = 3;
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
            _grabWorldOffset = grip.transform.position - _interactor.transform.position;
            _grabStartLocalY = grip.transform.localPosition.y;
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

        void FixedUpdate()
        {
            if (grip == null)
                return;

            var deltaTime = Time.fixedDeltaTime;

            if (_isGrabbed && _interactor != null)
            {
                var offset = _grabStartLocalY - grip.transform.localPosition.y;
                var targetPull = Mathf.Clamp(offset / pullRange, -1f, 1f);
                var blend = 1f - Mathf.Exp(-inputSmoothing * deltaTime);
                _pull = Mathf.Lerp(_pull, targetPull, blend);

                if (Mathf.Abs(_pull) > 0.001f)
                    _canoe.ApplyForce(Vector3.up * (_pull * liftForce), transform.position);

                ApplyHaptics(deltaTime);
                return;
            }

            _pull = 0f;
            grip.transform.localPosition = Vector3.MoveTowards(
                grip.transform.localPosition,
                _restGripLocalPosition,
                returnSpeed * deltaTime);
            grip.transform.localRotation = Quaternion.RotateTowards(
                grip.transform.localRotation,
                _restGripLocalRotation,
                returnSpeed * Mathf.Rad2Deg * deltaTime);
        }

        void LateUpdate()
        {
            if (grip == null)
                return;

            if (_isGrabbed && _interactor != null)
                grip.transform.position = _interactor.transform.position + _grabWorldOffset;

            if (line == null || topAnchor == null)
                return;

            line.SetPosition(0, topAnchor.position);
            line.SetPosition(1, grip.transform.position);
            line.SetPosition(2, transform.position);
        }

        void ApplyHaptics(float deltaTime)
        {
            _hapticTimer -= deltaTime;

            if (_hapticTimer > 0f || Mathf.Abs(_pull) < pullDeadZone)
                return;

            _player.SendHaptic(
                _interactor,
                hapticAmplitude * Mathf.Clamp01(Mathf.Abs(_pull)),
                hapticDuration);
            _hapticTimer = hapticInterval;
        }
    }
}
