using UnityEngine;
using Zenject;

namespace ChasseGalerie
{
    [DefaultExecutionOrder(100)]
    public sealed class OarControls : MonoBehaviour
    {
        [SerializeField] private Oar leftOar;
        [SerializeField] private Oar rightOar;

        private CanoeControlService _controls;
        private PaddleMotionConfig _motion;
        private PlayerConfig _player;
        private float _leftNeutralZ;
        private float _rightNeutralZ;
        private bool _leftNeutralReady;
        private bool _rightNeutralReady;

        [Inject]
        private void Construct(CanoeControlService controls, PaddleMotionConfig motion, PlayerConfig player)
        {
            _controls = controls;
            _motion = motion;
            _player = player;
        }

        private void FixedUpdate()
        {
            if (_player.UseDesktopControls)
                return;

            UpdateNeutral(leftOar, ref _leftNeutralZ, ref _leftNeutralReady);
            UpdateNeutral(rightOar, ref _rightNeutralZ, ref _rightNeutralReady);

            var leftForward = ActiveForward(leftOar);
            var rightForward = ActiveForward(rightOar);
            var leftBack = BackstrokeSpeed(leftOar, _leftNeutralZ);
            var rightBack = BackstrokeSpeed(rightOar, _rightNeutralZ);
            var forward = (leftForward + rightForward) / _motion.FullStrokeSpeed;
            var back = leftBack > 0f && rightBack > 0f
                ? (leftBack + rightBack) / _motion.FullStrokeSpeed
                : 0f;

            _controls.Paddle(forward > 0f ? forward : -back);
            _controls.SteerWithOars(SteerEffort(leftOar), SteerEffort(rightOar));
        }

        private float ActiveForward(Oar oar)
        {
            if (!oar.StrokeReady)
                return 0f;

            var value = oar.ForwardSpeed;

            return value >= _motion.MinStrokeSpeed ? value : 0f;
        }

        private float SteerEffort(Oar oar)
        {
            if (!oar.StrokeReady)
                return 0f;

            var forward = oar.ForwardSpeed;
            var lateral = oar.LateralSpeed;
            var speed = Mathf.Sqrt(forward * forward + lateral * lateral);

            return speed >= _motion.MinStrokeSpeed ? speed : 0f;
        }

        private float BackstrokeSpeed(Oar oar, float neutralZ)
        {
            if (!oar.StrokeReady)
                return 0f;

            var value = oar.ForwardSpeed;

            if (value > -_motion.MinStrokeSpeed)
                return 0f;

            var depth = neutralZ - oar.HandLocal.z;

            return depth >= _motion.BackstrokeMargin ? -value : 0f;
        }

        private void UpdateNeutral(Oar oar, ref float neutralZ, ref bool ready)
        {
            if (!oar.IsSelected)
            {
                ready = false;
                return;
            }

            if (!oar.StrokeReady)
                return;

            if (!ready)
            {
                neutralZ = oar.HandLocal.z;
                ready = true;
                return;
            }

            if (Mathf.Abs(oar.ForwardSpeed) < _motion.MinStrokeSpeed)
                neutralZ = oar.HandLocal.z;
        }
    }
}
