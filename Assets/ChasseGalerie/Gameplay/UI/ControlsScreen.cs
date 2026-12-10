using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR;
using Zenject;
using InputDevice = UnityEngine.XR.InputDevice;

namespace ChasseGalerie.Gameplay
{
    public sealed class ControlsScreen : MonoBehaviour
    {
        [SerializeField] private float distance = 1.4f;
        [SerializeField] private float worldScale = 0.00135f;
        [SerializeField] private float startInputDelay = 0.4f;
        [SerializeField] private float cardFadeSeconds = 0.35f;
        [SerializeField] private float revealSeconds = 1.2f;

        private const float CanvasWidth = 1200f;
        private const float CanvasHeight = 760f;
        private const float CardWidth = 1120f;
        private const float CardHeight = 700f;
        private const float RowHeight = 46f;

        private static readonly Color PanelColor = new(0.11f, 0.11f, 0.11f, 0.96f);
        private static readonly Color TextColor = Color.white;
        private static readonly Color KeyColor = new(0.9f, 0.9f, 0.9f, 1f);
        private static readonly Color KeyTextColor = new(0.1f, 0.1f, 0.1f, 1f);

        [Inject] private PlayerConfig _config;
        [Inject] private PlayerCharacter _player;
        [Inject] private ScreenFader _fader;
        [Inject] private GameLoopService _gameLoop;

        private Camera _camera;
        private CanvasGroup _group;
        private Font _font;
        private bool _desktop;
        private bool _dismissing;
        private bool _cameraCaptured;
        private float _openedAt;
        private int _uiLayer;
        private int _savedCullingMask;
        private CameraClearFlags _savedClearFlags;
        private Color _savedBackgroundColor;
        private bool _leftHandPressed;
        private bool _rightHandPressed;

        private void Start()
        {
            _camera = ResolveCamera();

            if (_camera == null)
            {
                enabled = false;
                return;
            }

            if (_fader == null)
                _fader = _camera.GetComponent<ScreenFader>();

            _desktop = _config == null || _config.UseDesktopControls;
            _uiLayer = LayerMask.NameToLayer("UI");

            if (_uiLayer < 0)
                _uiLayer = 5;

            CaptureCamera();

            if (_fader != null)
                StartCoroutine(_fader.FadeTo(1f, 0f));

            if (_player != null)
                _player.MovementLocked = true;

            if (_gameLoop != null)
                _gameLoop.Paused = true;

            BuildScreen();
            _openedAt = Time.unscaledTime;
            UnlockCursor();
        }

        private void Update()
        {
            if (_dismissing)
                return;

            UnlockCursor();

            var pressed = ReadStartInput();

            if (Time.unscaledTime - _openedAt < startInputDelay)
                return;

            if (!pressed)
                return;

            _dismissing = true;
            StartCoroutine(Dismiss());
        }

        private void OnDestroy()
        {
            RestoreCamera();
        }

        private Camera ResolveCamera()
        {
            if (_player != null)
            {
                var head = _player.Head;

                if (head != null)
                {
                    var camera = head.GetComponent<Camera>();

                    if (camera != null)
                        return camera;
                }
            }

            return Camera.main;
        }

        private void CaptureCamera()
        {
            if (_cameraCaptured)
                return;

            _savedCullingMask = _camera.cullingMask;
            _savedClearFlags = _camera.clearFlags;
            _savedBackgroundColor = _camera.backgroundColor;
            _cameraCaptured = true;

            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = Color.black;
            _camera.cullingMask = 1 << _uiLayer;
        }

        private void RestoreCamera()
        {
            if (!_cameraCaptured || _camera == null)
                return;

            _camera.cullingMask = _savedCullingMask;
            _camera.clearFlags = _savedClearFlags;
            _camera.backgroundColor = _savedBackgroundColor;
            _cameraCaptured = false;
        }

        private bool ReadStartInput()
        {
            var keyboard = Keyboard.current;

            if (keyboard != null)
            {
                foreach (var key in keyboard.allKeys)
                {
                    if (key.wasPressedThisFrame && key != keyboard.rKey && key != keyboard.escapeKey)
                        return true;
                }
            }

            var mouse = Mouse.current;

            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
                return true;

            var left = ReadHand(XRNode.LeftHand, ref _leftHandPressed);
            var right = ReadHand(XRNode.RightHand, ref _rightHandPressed);
            return left || right;
        }

        private static bool ReadHand(XRNode node, ref bool wasPressed)
        {
            var device = InputDevices.GetDeviceAtXRNode(node);
            var pressed = false;

            if (device.isValid)
            {
                pressed = Held(device, UnityEngine.XR.CommonUsages.triggerButton)
                    || Held(device, UnityEngine.XR.CommonUsages.gripButton)
                    || Held(device, UnityEngine.XR.CommonUsages.primaryButton)
                    || Held(device, UnityEngine.XR.CommonUsages.secondaryButton)
                    || Held(device, UnityEngine.XR.CommonUsages.primary2DAxisClick)
                    || Held(device, UnityEngine.XR.CommonUsages.secondary2DAxisClick)
                    || Held(device, UnityEngine.XR.CommonUsages.menuButton);
            }

            var started = pressed && !wasPressed;
            wasPressed = pressed;
            return started;
        }

        private static bool Held(InputDevice device, InputFeatureUsage<bool> usage)
        {
            return device.TryGetFeatureValue(usage, out var value) && value;
        }

        private IEnumerator Dismiss()
        {
            yield return FadeCard(1f, 0f, cardFadeSeconds);

            RestoreCamera();

            if (_player != null)
                _player.MovementLocked = false;

            if (_gameLoop != null)
                _gameLoop.Paused = false;

            if (_desktop)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }

            if (_fader != null)
                yield return _fader.FadeTo(0f, revealSeconds);
            else
                yield return new WaitForSecondsRealtime(revealSeconds);

            if (_group != null)
            {
                Destroy(_group.gameObject);
                _group = null;
            }

            enabled = false;
        }

        private IEnumerator FadeCard(float from, float to, float duration)
        {
            if (_group == null)
                yield break;

            if (duration <= 0f)
            {
                _group.alpha = to;
                yield break;
            }

            var elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                _group.alpha = Mathf.Lerp(from, to, elapsed / duration);
                yield return null;
            }

            _group.alpha = to;
        }

        private static void UnlockCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void BuildScreen()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var canvasObject = new GameObject("Controls Screen Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            canvasObject.layer = _uiLayer;

            var canvasRect = (RectTransform)canvasObject.transform;
            canvasRect.SetParent(_camera.transform, false);
            canvasRect.anchorMin = new Vector2(0.5f, 0.5f);
            canvasRect.anchorMax = new Vector2(0.5f, 0.5f);
            canvasRect.pivot = new Vector2(0.5f, 0.5f);
            canvasRect.localPosition = new Vector3(0f, 0f, distance);
            canvasRect.localRotation = Quaternion.identity;
            canvasRect.localScale = Vector3.one * worldScale;
            canvasRect.sizeDelta = new Vector2(CanvasWidth, CanvasHeight);

            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = _camera;
            canvas.sortingOrder = 100;

            _group = canvasObject.GetComponent<CanvasGroup>();
            _group.alpha = 1f;
            _group.interactable = false;
            _group.blocksRaycasts = false;

            AddImage(canvasRect, "Panel", PanelColor, new Vector2(CardWidth, CardHeight), Vector2.zero);

            AddText(canvasRect, "Title", "Follow the particle trail home. Don't crash!", 32, TextColor, new Vector2(1040f, 50f), new Vector2(0f, 270f));

            const float keysRight = -260f;
            const float labelLeft = -220f;
            const float labelRight = 480f;

            AddRow(canvasRect, keysRight, labelLeft, labelRight, 180f, "Grab an oar", "TRIGGER");
            AddRow(canvasRect, keysRight, labelLeft, labelRight, 120f, "Push forward to paddle", "BOTH OARS");
            AddRow(canvasRect, keysRight, labelLeft, labelRight, 60f, "Sweep to turn", "ONE OAR");
            AddRow(canvasRect, keysRight, labelLeft, labelRight, 0f, "Pull back to brake", "BOTH OARS");
            AddRow(canvasRect, keysRight, labelLeft, labelRight, -60f, "Pitch up / down", "STICK");
            AddRow(canvasRect, keysRight, labelLeft, labelRight, -120f, "Roll left / right", "STICK");
            AddRow(canvasRect, keysRight, labelLeft, labelRight, -180f, "Recenter the view", "B");
            AddRow(canvasRect, keysRight, labelLeft, labelRight, -240f, "Restart the run", "Y");

            AddText(canvasRect, "Prompt", "Press any button to start", 20, TextColor, new Vector2(1000f, 34f), new Vector2(0f, -310f));
        }

        private void AddRow(Transform parent, float keysRight, float labelLeft, float labelRight, float y, string action, params string[] keys)
        {
            var total = 0f;

            for (var i = 0; i < keys.Length; i++)
            {
                total += ChipWidth(keys[i]);

                if (i < keys.Length - 1)
                    total += 8f;
            }

            var x = keysRight - total;

            for (var i = 0; i < keys.Length; i++)
            {
                var key = keys[i];
                var width = ChipWidth(key);
                var chip = AddImage(parent, "Key " + key, KeyColor, new Vector2(width, RowHeight), new Vector2(x + width * 0.5f, y));
                AddText(chip.rectTransform, "Label", key, 22, KeyTextColor, new Vector2(width, RowHeight), Vector2.zero);
                x += width;

                if (i < keys.Length - 1)
                    x += 8f;
            }

            AddText(
                parent,
                "Action",
                action,
                26,
                TextColor,
                new Vector2(labelRight - labelLeft, RowHeight),
                new Vector2(labelLeft, y),
                TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f));
        }

        private Image AddImage(Transform parent, string name, Color color, Vector2 size, Vector2 position)
        {
            var rect = CreateRect(name, parent, size, position, new Vector2(0.5f, 0.5f));
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private Text AddText(
            Transform parent,
            string name,
            string value,
            int fontSize,
            Color color,
            Vector2 size,
            Vector2 position,
            TextAnchor alignment = TextAnchor.MiddleCenter,
            Vector2? pivot = null)
        {
            var rect = CreateRect(name, parent, size, position, pivot ?? new Vector2(0.5f, 0.5f));
            var text = rect.gameObject.AddComponent<Text>();
            text.font = _font;
            text.text = value;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.supportRichText = false;
            text.raycastTarget = false;
            return text;
        }

        private RectTransform CreateRect(string name, Transform parent, Vector2 size, Vector2 position, Vector2 pivot)
        {
            var gameObject = new GameObject(name, typeof(RectTransform));
            gameObject.layer = _uiLayer;

            var rect = (RectTransform)gameObject.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = pivot;
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            return rect;
        }

        private static float ChipWidth(string key)
        {
            return Mathf.Max(56f, 24f + key.Length * 13f);
        }
    }
}
