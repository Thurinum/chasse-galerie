using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ChasseGalerie.Gameplay;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ChasseGalerie.FDR
{
    // Lets your AI agent replay your inputs in play mode to debug things
    [DefaultExecutionOrder(400)]
    public sealed class FlightDataReplay : MonoBehaviour
    {
        [SerializeField] private string capturePath = "";
        [SerializeField] private bool replayOnPlay;

        private struct Row
        {
            public float time;
            public Vector3 leftPos;
            public Quaternion leftRot;
            public Vector3 rightPos;
            public Quaternion rightRot;
            public Vector3 headPos;
            public Quaternion headRot;
            public float lift;
            public bool oarLeft;
            public bool oarRight;
            public bool stringLeft;
            public bool stringRight;
        }

        private readonly List<Row> _rows = new();
        private int _index;
        private float _startTime;
        private float _firstTime;
        private bool _loaded;
        private Transform _camera;
        private Transform _left;
        private Transform _right;
        private XRInteractionManager _manager;
        private NearFarInteractor _leftInteractor;
        private NearFarInteractor _rightInteractor;
        private XRGrabInteractable _oarLeft;
        private XRGrabInteractable _oarRight;
        private XRGrabInteractable _stringLeft;
        private XRGrabInteractable _stringRight;
        private CanoeControlService _controls;
        private bool _oL;
        private bool _oR;
        private bool _sL;
        private bool _sR;

        private void Start()
        {
            if (!replayOnPlay)
                return;

            if (!Load())
                return;

            CacheScene();
            DisableTracking();

            _firstTime = _rows[0].time;
            _startTime = Time.time;

            ApplySelection(_rows[0], force: true);
            Apply(_rows[0]);
        }

        private void LateUpdate()
        {
            if (!_loaded || _rows.Count == 0)
                return;

            var target = _firstTime + (Time.time - _startTime);

            while (_index + 1 < _rows.Count && _rows[_index + 1].time <= target)
                _index++;

            var row = _rows[_index];
            ApplySelection(row, force: false);
            Apply(row);
        }

        private bool Load()
        {
            if (string.IsNullOrEmpty(capturePath))
                return false;

            var path = capturePath;
            if (!Path.IsPathRooted(path))
                path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", path));

            if (!File.Exists(path))
            {
                Debug.LogWarning("FlightDataReplay: missing " + path);
                return false;
            }

            var lines = File.ReadAllLines(path);
            var header = -1;

            for (var i = 0; i < lines.Length; i++)
            {
                if (lines[i].StartsWith("frame,"))
                {
                    header = i;
                    break;
                }
            }

            if (header < 0)
                return false;

            var columns = lines[header].Split(',');
            var index = new Dictionary<string, int>();

            for (var i = 0; i < columns.Length; i++)
                index[columns[i]] = i;

            for (var i = header + 1; i < lines.Length; i++)
            {
                var fields = lines[i].Split(',');

                if (fields.Length < columns.Length)
                    continue;

                _rows.Add(new Row
                {
                    time = F(fields, index, "time"),
                    leftPos = V(fields, index, "lpx", "lpy", "lpz"),
                    leftRot = Q(fields, index, "lqx", "lqy", "lqz", "lqw"),
                    rightPos = V(fields, index, "rpx", "rpy", "rpz"),
                    rightRot = Q(fields, index, "rqx", "rqy", "rqz", "rqw"),
                    headPos = V(fields, index, "hfx", "hfy", "hfz"),
                    headRot = Q(fields, index, "hqx", "hqy", "hqz", "hqw"),
                    lift = F(fields, index, "liftInput"),
                    oarLeft = B(fields, index, "oLsel"),
                    oarRight = B(fields, index, "oRsel"),
                    stringLeft = B(fields, index, "sLgrab"),
                    stringRight = B(fields, index, "sRgrab"),
                });
            }

            _loaded = _rows.Count > 0;
            return _loaded;
        }

        private void CacheScene()
        {
            _camera = GameObject.Find("Canoe/Player/XR Origin/Camera Offset")?.GetComponentInChildren<Camera>()?.transform;
            _left = GameObject.Find("Canoe/Player/XR Origin/Camera Offset/Left Controller")?.transform;
            _right = GameObject.Find("Canoe/Player/XR Origin/Camera Offset/Right Controller")?.transform;
            _manager = GameObject.Find("DI")?.GetComponent<XRInteractionManager>();
            _leftInteractor = _left != null ? _left.Find("Near-Far Interactor")?.GetComponent<NearFarInteractor>() : null;
            _rightInteractor = _right != null ? _right.Find("Near-Far Interactor")?.GetComponent<NearFarInteractor>() : null;
            _oarLeft = GameObject.Find("Canoe/Oar_L")?.GetComponent<XRGrabInteractable>();
            _oarRight = GameObject.Find("Canoe/Oar_R")?.GetComponent<XRGrabInteractable>();
            _stringLeft = GameObject.Find("Canoe/String_L/Grip")?.GetComponent<XRGrabInteractable>();
            _stringRight = GameObject.Find("Canoe/String_R/Grip")?.GetComponent<XRGrabInteractable>();
            _controls = GameObject.Find("Canoe")?.GetComponent<CanoeControlService>();
        }

        private void DisableTracking()
        {
            var head = GameObject.Find("Canoe/Player/XR Origin/Camera Offset")?.GetComponentInChildren<Camera>();
            Disable(head != null ? head.GetComponent("TrackedPoseDriver") : null);
            Disable(GameObject.Find("Canoe/Player/XR Origin/Camera Offset")?.GetComponent<FixedHeadPosition>());
            Disable(GameObject.Find("Canoe/Player/XR Origin/Camera Offset")?.GetComponent<StationaryControls>());
            Disable(GameObject.Find("Canoe/Player")?.GetComponent<DesktopControls>());
            Disable(_left != null ? _left.GetComponent("TrackedPoseDriver") : null);
            Disable(_right != null ? _right.GetComponent("TrackedPoseDriver") : null);
        }

        private static void Disable(UnityEngine.Object component)
        {
            if (component is Behaviour behaviour)
                behaviour.enabled = false;
        }

        private void Apply(Row row)
        {
            if (_camera != null)
            {
                _camera.localPosition = row.headPos;
                _camera.rotation = row.headRot;
            }

            if (_left != null)
            {
                _left.localPosition = row.leftPos;
                _left.localRotation = row.leftRot;
            }

            if (_right != null)
            {
                _right.localPosition = row.rightPos;
                _right.localRotation = row.rightRot;
            }

            if (_controls != null)
                _controls.ReplayInput = row.lift;
        }

        private void ApplySelection(Row row, bool force)
        {
            if (_manager == null)
                return;

            SetSelected(ref _oL, _oarLeft, _leftInteractor, row.oarLeft, force);
            SetSelected(ref _oR, _oarRight, _rightInteractor, row.oarRight, force);
            SetSelected(ref _sL, _stringLeft, _leftInteractor, row.stringLeft, force);
            SetSelected(ref _sR, _stringRight, _rightInteractor, row.stringRight, force);
        }

        private void SetSelected(ref bool state, XRGrabInteractable grab, NearFarInteractor interactor, bool target, bool force)
        {
            if (grab == null || interactor == null || (!force && state == target))
                return;

            var selectInteractor = (IXRSelectInteractor)interactor;
            var selectInteractable = (IXRSelectInteractable)grab;

            if (target)
                _manager.SelectEnter(selectInteractor, selectInteractable);
            else
                _manager.SelectExit(selectInteractor, selectInteractable);

            state = target;
        }

        private static float F(string[] fields, Dictionary<string, int> index, string name)
        {
            return index.TryGetValue(name, out var i) && i < fields.Length
                ? float.Parse(fields[i], CultureInfo.InvariantCulture)
                : 0f;
        }

        private static bool B(string[] fields, Dictionary<string, int> index, string name)
        {
            return F(fields, index, name) > 0.5f;
        }

        private static Vector3 V(string[] fields, Dictionary<string, int> index, string x, string y, string z)
        {
            return new Vector3(F(fields, index, x), F(fields, index, y), F(fields, index, z));
        }

        private static Quaternion Q(string[] fields, Dictionary<string, int> index, string x, string y, string z, string w)
        {
            return new Quaternion(F(fields, index, x), F(fields, index, y), F(fields, index, z), F(fields, index, w));
        }
    }
}
