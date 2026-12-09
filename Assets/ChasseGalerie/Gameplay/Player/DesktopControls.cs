using UnityEngine;
using UnityEngine.InputSystem;
using Zenject;

namespace ChasseGalerie.Gameplay
{
    public sealed class DesktopControls : MonoBehaviour
    {
        [Inject] private CanoePropulsion _controls;
        [Inject] private CanoeAttitude _attitude;
        [Inject] private PlayerCharacter _player;
        [Inject] private PlayerConfig _config;

        private float _pitchTrim;

        private void Start()
        {
            if (_config.UseDesktopControls)
                LockCursor();
        }

        private void OnDisable()
        {
            if (_config.UseDesktopControls)
                UnlockCursor();
        }

        private void Update()
        {
            if (!_config.UseDesktopControls)
                return;

            var keyboard = Keyboard.current;

            if (keyboard == null)
                return;

            if (keyboard.rKey.wasPressedThisFrame)
            {
                GameRestarter.Restart();
                return;
            }

            if (keyboard.escapeKey.wasPressedThisFrame)
                UnlockCursor();

            var mouse = Mouse.current;

            if (mouse != null && Cursor.lockState != CursorLockMode.Locked && mouse.leftButton.wasPressedThisFrame)
                LockCursor();

            if (mouse != null && Cursor.lockState == CursorLockMode.Locked)
            {
                var delta = mouse.delta.ReadValue();

                _player.Look(delta.x * _config.MouseSensitivity, delta.y * _config.MouseSensitivity);
            }

            if (_player.MovementLocked)
            {
                _controls.Paddle = 0f;
                _controls.Steer = 0f;
                _attitude.PitchInput = 0f;
                _attitude.RollInput = 0f;
                return;
            }

            var paddle = 0f;
            if (keyboard.wKey.isPressed) paddle += 1f;
            if (keyboard.sKey.isPressed) paddle -= 1f;

            var turn = 0f;
            if (keyboard.dKey.isPressed) turn += 1f;
            if (keyboard.aKey.isPressed) turn -= 1f;

            _controls.Paddle = paddle * _config.DesktopThrottle;
            _controls.Steer = turn * _config.DesktopTurn;

            var scroll = mouse != null ? mouse.scroll.ReadValue().y : 0f;
            var roll = 0f;

            if (scroll != 0f)
            {
                var shift = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;

                if (shift)
                    roll = Mathf.Sign(scroll) * _config.WheelRollStep;
                else
                    _pitchTrim = Mathf.Clamp(_pitchTrim + Mathf.Sign(scroll) * _config.WheelPitchStep, -1f, 1f);
            }

            _attitude.PitchInput = _pitchTrim;
            _attitude.RollInput = roll;
        }

        private static void LockCursor()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private static void UnlockCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}
