using UnityEngine;
using UnityEngine.InputSystem;
using Zenject;

namespace ChasseGalerie.Gameplay
{
    public sealed class DesktopControls : MonoBehaviour
    {
        private CanoeControlService _controls;
        private PlayerConfig _config;
        private float _pitchTrim;

        [Inject]
        private void Construct(CanoeControlService controls, PlayerConfig config)
        {
            _controls = controls;
            _config = config;
        }

        private void Update()
        {
            if (!_config.UseDesktopControls)
                return;

            var keyboard = Keyboard.current;

            if (keyboard == null)
                return;

            var paddle = 0f;
            if (keyboard.wKey.isPressed) paddle += 1f;
            if (keyboard.sKey.isPressed) paddle -= 1f;

            var turn = 0f;
            if (keyboard.dKey.isPressed) turn += 1f;
            if (keyboard.aKey.isPressed) turn -= 1f;

            _controls.Paddle(paddle * _config.DesktopThrottle);
            _controls.Steer(turn * _config.DesktopTurn);

            var scroll = Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
            var roll = 0f;

            if (scroll != 0f)
            {
                var shift = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;

                if (shift)
                    roll = Mathf.Sign(scroll) * _config.WheelRollStep;
                else
                    _pitchTrim = Mathf.Clamp(_pitchTrim + Mathf.Sign(scroll) * _config.WheelPitchStep, -1f, 1f);
            }

            _controls.Pitch(_pitchTrim);
            _controls.Roll(roll);
        }
    }
}
