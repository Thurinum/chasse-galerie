using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace ChasseGalerie.ProceduralTerrain.Demo
{
    [DefaultExecutionOrder(-50)]
    public sealed class TerrainFlyCamera : MonoBehaviour
    {
        public ProceduralTerrainWorld world;
        public float moveSpeed = 32f;
        public float sprintMultiplier = 4.5f;
        public float lookSensitivity = 0.12f;
        public float minPitch = -85f;
        public float maxPitch = 85f;
        public bool lockCursorOnEnable = true;

        float _pitch;
        TerrainDemoOrbitViewer _orbit;

        void Awake()
        {
            _orbit = GetComponent<TerrainDemoOrbitViewer>();
            if (_orbit != null)
                _orbit.enabled = false;

            _pitch = NormalizePitch(transform.eulerAngles.x);
        }

        void OnEnable()
        {
            if (world == null)
                world = FindFirstObjectByType<ProceduralTerrainWorld>();

            if (world != null)
                world.SetViewer(transform);

            if (lockCursorOnEnable)
                LockCursor(true);
        }

        void OnDisable()
        {
            if (lockCursorOnEnable)
                LockCursor(false);
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (keyboard == null)
                return;

            if (mouse != null)
            {
                if (keyboard.escapeKey.wasPressedThisFrame)
                    LockCursor(false);
                else if (mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
                    LockCursor(true);

                if (Cursor.lockState == CursorLockMode.Locked)
                {
                    var look = mouse.delta.ReadValue() * lookSensitivity;
                    _pitch = Mathf.Clamp(_pitch - look.y, minPitch, maxPitch);
                    var yaw = transform.eulerAngles.y + look.x;
                    transform.rotation = Quaternion.Euler(_pitch, yaw, 0f);
                }
            }

            var x = Axis(keyboard.dKey, keyboard.aKey);
            var z = Axis(keyboard.wKey, keyboard.sKey);
            var y = Axis(keyboard.eKey, keyboard.qKey) + Axis(keyboard.spaceKey, keyboard.leftCtrlKey);
            y = Mathf.Clamp(y, -1f, 1f);

            var direction = transform.right * x + transform.forward * z + Vector3.up * y;
            if (direction.sqrMagnitude > 1f)
                direction.Normalize();

            var sprint = keyboard.leftShiftKey.isPressed ? sprintMultiplier : 1f;
            transform.position += direction * (moveSpeed * sprint * Time.deltaTime);
        }

        static float Axis(KeyControl positive, KeyControl negative)
        {
            var value = 0f;
            if (positive != null && positive.isPressed)
                value += 1f;
            if (negative != null && negative.isPressed)
                value -= 1f;
            return value;
        }

        static float NormalizePitch(float pitch)
        {
            if (pitch > 180f)
                pitch -= 360f;
            return Mathf.Clamp(pitch, -85f, 85f);
        }

        static void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
