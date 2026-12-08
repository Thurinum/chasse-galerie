using System;
using UnityEngine;
using Zenject;

namespace ChasseGalerie
{
    public sealed class OarController
    {
        [Inject] private PaddleMotionConfig _motion;

        private readonly bool[] _stroking = new bool[2];

        private float _leftNeutralZ;
        private float _rightNeutralZ;
        private bool _leftNeutralReady;
        private bool _rightNeutralReady;

        public event Action<int, float> StrokeStarted;

        public float Paddle { get; private set; }
        public float LeftEffort { get; private set; }
        public float RightEffort { get; private set; }

        public void Tick(Oar leftOar, Oar rightOar, float dt)
        {
            if (leftOar == null || rightOar == null)
            {
                Paddle = 0f;
                LeftEffort = 0f;
                RightEffort = 0f;
                _stroking[0] = false;
                _stroking[1] = false;
                return;
            }

            leftOar.Sample(dt);
            rightOar.Sample(dt);

            UpdateNeutral(leftOar, ref _leftNeutralZ, ref _leftNeutralReady);
            UpdateNeutral(rightOar, ref _rightNeutralZ, ref _rightNeutralReady);

            float leftForward = ActiveForward(leftOar);
            float rightForward = ActiveForward(rightOar);
            float leftBack = BackstrokeSpeed(leftOar, _leftNeutralZ);
            float rightBack = BackstrokeSpeed(rightOar, _rightNeutralZ);
            float forward = (leftForward + rightForward) / _motion.FullStrokeSpeed;
            float back = leftBack > 0f && rightBack > 0f
                ? (leftBack + rightBack) / _motion.FullStrokeSpeed
                : 0f;

            Paddle = Mathf.Clamp(forward > 0f ? forward : -back, -1f, 1f);
            LeftEffort = SteerEffort(leftOar);
            RightEffort = SteerEffort(rightOar);

            UpdateStroke(0, leftOar);
            UpdateStroke(1, rightOar);
        }

        private void UpdateStroke(int side, Oar oar)
        {
            var speed = oar.StrokeReady ? Mathf.Abs(oar.ForwardSpeed) : 0f;
            var active = speed >= _motion.MinStrokeSpeed;

            if (active == _stroking[side])
                return;

            _stroking[side] = active;

            if (active)
                StrokeStarted?.Invoke(side, Mathf.Clamp01(speed / _motion.FullStrokeSpeed));
        }

        private float ActiveForward(Oar oar)
        {
            if (!oar.StrokeReady)
                return 0f;

            float value = oar.ForwardSpeed;

            return value >= _motion.MinStrokeSpeed ? value : 0f;
        }

        private float SteerEffort(Oar oar)
        {
            if (!oar.StrokeReady)
                return 0f;

            float forward = oar.ForwardSpeed;
            float lateral = oar.LateralSpeed;
            float speed = Mathf.Sqrt(forward * forward + lateral * lateral);

            return speed >= _motion.MinStrokeSpeed ? speed : 0f;
        }

        private float BackstrokeSpeed(Oar oar, float neutralZ)
        {
            if (!oar.StrokeReady)
                return 0f;

            float value = oar.ForwardSpeed;

            if (value > -_motion.MinStrokeSpeed)
                return 0f;

            float depth = neutralZ - oar.HandLocal.z;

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
