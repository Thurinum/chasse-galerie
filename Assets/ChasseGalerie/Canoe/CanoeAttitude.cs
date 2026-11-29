using UnityEngine;
using Zenject;

namespace ChasseGalerie
{
    public sealed class CanoeAttitude : MonoBehaviour
    {
        CanoeAttitudeConfig _config;
        ICanoeMotion _canoe;
        Rigidbody _body;
        float _lastRollInput = float.NegativeInfinity;

        public float LastLevelTorque { get; private set; }

        [Inject]
        void Construct(ICanoeMotion canoe, CanoeAttitudeConfig config)
        {
            _canoe = canoe;
            _config = config;
        }

        void Awake()
        {
            _body = GetComponent<Rigidbody>();
        }

        void Start()
        {
            _body.maxAngularVelocity = _config.MaxAngularSpeed;
        }

        public void NotifyRollInput()
        {
            _lastRollInput = Time.time;
        }

        void FixedUpdate()
        {
            LastLevelTorque = 0f;

            var localAngular = transform.InverseTransformDirection(_body.angularVelocity);

            var angularDrag = new Vector3(
                -localAngular.x * _config.PitchDrag,
                -localAngular.y * _config.YawDrag,
                -localAngular.z * _config.RollDrag);

            _body.AddTorque(transform.TransformDirection(angularDrag), ForceMode.Acceleration);

            if (Time.time - _lastRollInput < _config.RestabilizeDelay)
                return;

            var up = transform.up;
            var axis = Vector3.Cross(up, Vector3.up);

            if (axis.sqrMagnitude < 0.0001f)
            {
                if (up.y >= 0f)
                    return;

                axis = transform.forward;
            }

            axis.Normalize();
            var angle = Vector3.Angle(up, Vector3.up) * Mathf.Deg2Rad;
            var levelSpeed = Vector3.Dot(_body.angularVelocity, axis);

            LastLevelTorque = angle * _config.LevelSpring - levelSpeed * _config.LevelDamping;
            _body.AddTorque(axis * LastLevelTorque, ForceMode.Acceleration);
        }
    }
}
