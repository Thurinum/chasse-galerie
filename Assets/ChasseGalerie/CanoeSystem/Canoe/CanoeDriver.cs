using System.Linq;
using UnityEngine;
using Zenject;

namespace ChasseGalerie
{
    public sealed class CanoeDriver : MonoBehaviour
    {
        [Inject] private CanoeControlMode _mode;
        [Inject] private CanoePropulsion _propulsion;
        [Inject] private CanoeAttitude _attitude;
        [Inject] private CanoeFlight _flight;
        [Inject] private OarController _oars;
        [Inject] private Alcoholism _alcoholism;

        private Oar _leftOar;
        private Oar _rightOar;

        public Rigidbody Body { get; private set; }
        public CanoePropulsion Propulsion => _propulsion;
        public CanoeAttitude Attitude => _attitude;

        private void Awake()
        {
            Body = GetComponent<Rigidbody>();

            var oars = GetComponentsInChildren<Oar>(true)
                .OrderBy(oar => oar.transform.localPosition.x)
                .ToArray();

            _leftOar = oars.Length > 0 ? oars[0] : null;
            _rightOar = oars.Length > 1 ? oars[1] : null;
        }

        private void Start()
        {
            Body.inertiaTensor = _attitude.InertiaTensor;
            Body.inertiaTensorRotation = Quaternion.identity;
            Body.useGravity = false;
            Body.linearDamping = 0f;
            Body.angularDamping = 0f;
            Body.maxAngularVelocity = _attitude.MaxAngularSpeed;
        }

        private void FixedUpdate()
        {
            var dt = Time.fixedDeltaTime;
            var body = Body;

            _oars.Tick(_leftOar, _rightOar, dt);

            var useOars = _mode.UseOars;
            var stroke = useOars ? _oars.Paddle : _propulsion.Paddle;
            var turn = useOars ? _propulsion.SteerFromOars(_oars.LeftEffort, _oars.RightEffort) : _propulsion.Steer;

            var paddle = stroke > 0f ? stroke * _alcoholism.StrokeMultiplier : stroke;
            var wobbleScale = Mathf.Min(1f, Mathf.Abs(stroke) * 2f);

            turn = Mathf.Clamp(turn * _alcoholism.SteerAuthority + _alcoholism.SteerWobble * wobbleScale, -1f, 1f);
            _propulsion.SpeedLimitScale = _alcoholism.SpeedLimitMultiplier;

            _attitude.Tick(body, dt);
            _flight.Tick(body, dt);
            _propulsion.Tick(body, paddle, turn, dt);
        }
    }
}
