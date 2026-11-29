using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using ChasseGalerie;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace ChasseGalerie.FDR
{
    [DefaultExecutionOrder(300)]
    public sealed class FlightDataRecorder : MonoBehaviour
    {
        [SerializeField] bool recordOnPlay = true;
        [SerializeField] bool recordInPlayer = false;
        [SerializeField] string filePrefix = "canoe";

        const string k_Header =
            "frame,time,fixedTime,dt," +
            "cx,cy,cz,cqx,cqy,cqz,cqw,cvx,cvy,cvz,cwx,cwy,cwz,clx,cly,clz," +
            "plx,ply,plz,plyaw,olx,oly,olz,ofx,ofy,ofz," +
            "htx,hty,htz,hfx,hfy,hfz,hwx,hwy,hwz,hqx,hqy,hqz,hqw,box,boy,boz," +
            "lActive,lpx,lpy,lpz,lqx,lqy,lqz,lqw,lvx,lvy,lvz," +
            "rActive,rpx,rpy,rpz,rqx,rqy,rqz,rqw,rvx,rvy,rvz," +
            "oLsel,oLhx,oLhy,oLhz,oLvx,oLvy,oLvz,oLf,oLl,oLpx,oLpy,oLpz,oLex,oLey,oLez," +
            "oRsel,oRhx,oRhy,oRhz,oRvx,oRvy,oRvz,oRf,oRl,oRpx,oRpy,oRpz,oRex,oRey,oRez," +
            "thrust,steer,roll,actL,actR," +
            "levelTorque,alx,aly,alz," +
            "liftInput,liftForce,rawL,rawR,rawLX,rawRX,rollInput,brake,pitchAngle,targetPitch,replay," +
            "sLgrab,sLpull,sLforce,sRgrab,sRpull,sRforce," +
            "selected,simulator";

        StreamWriter _writer;
        readonly StringBuilder _line = new(4096);
        Rigidbody _body;
        Transform _canoe;
        Transform _player;
        Transform _origin;
        Transform _offset;
        Transform _headTransform;
        FixedHeadPosition _head;
        Transform _left;
        Transform _right;
        Oar _oarL;
        Oar _oarR;
        PaddlePropulsion _propulsion;
        CanoeAttitude _attitude;
        CanoeLift _lift;
        CanoeTether _tetherL;
        CanoeTether _tetherR;
        XRBaseInteractable[] _interactables;
        Vector3 _lastLeftLocal;
        Vector3 _lastRightLocal;
        bool _hasLastHands;
        float _lastSampleTime;
        float _lastFlushTime;
        bool _simulatorPresent;
        int _frames;

        public string CapturePath { get; private set; }
        public bool Recording => _writer != null;

        void Start()
        {
            if (!recordOnPlay || (!Application.isEditor && !recordInPlayer))
                return;

            CacheScene();
            Begin();
        }

        void OnDestroy()
        {
            End();
        }

        void CacheScene()
        {
            var canoe = GameObject.Find("Canoe");

            if (canoe != null)
            {
                _canoe = canoe.transform;
                _body = canoe.GetComponent<Rigidbody>();
            }

            _player = GameObject.Find("Canoe/Player")?.transform;
            _origin = GameObject.Find("Canoe/Player/XR Origin")?.transform;
            _offset = GameObject.Find("Canoe/Player/XR Origin/Camera Offset")?.transform;

            if (_offset != null)
            {
                var camera = _offset.GetComponentInChildren<Camera>();
                _headTransform = camera != null ? camera.transform : null;
                _head = camera != null ? camera.GetComponent<FixedHeadPosition>() : null;
            }

            _left = GameObject.Find("Canoe/Player/XR Origin/Camera Offset/Left Controller")?.transform;
            _right = GameObject.Find("Canoe/Player/XR Origin/Camera Offset/Right Controller")?.transform;
            _oarL = GameObject.Find("Canoe/Oar_L")?.GetComponent<Oar>();
            _oarR = GameObject.Find("Canoe/Oar_R")?.GetComponent<Oar>();
            _propulsion = _canoe != null ? _canoe.GetComponent<PaddlePropulsion>() : null;
            _attitude = _canoe != null ? _canoe.GetComponent<CanoeAttitude>() : null;
            _lift = _canoe != null ? _canoe.GetComponent<CanoeLift>() : null;
            _tetherL = GameObject.Find("Canoe/String_L")?.GetComponent<CanoeTether>();
            _tetherR = GameObject.Find("Canoe/String_R")?.GetComponent<CanoeTether>();
            _interactables = FindObjectsByType<XRBaseInteractable>(FindObjectsSortMode.None);
            _simulatorPresent = FindAnyObjectByType<UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation.XRInteractionSimulator>() != null;
        }

        public void Begin()
        {
            if (_writer != null)
                return;

            var root = Application.isEditor
                ? Path.GetFullPath(Path.Combine(Application.dataPath, ".."))
                : Application.persistentDataPath;
            var directory = Path.Combine(root, "Logs", "Captures");
            Directory.CreateDirectory(directory);

            var stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
            CapturePath = Path.Combine(directory, filePrefix + "_" + stamp + ".csv");
            _writer = new StreamWriter(CapturePath, false, Encoding.UTF8, 65536) { AutoFlush = false };
            _writer.WriteLine("# capture " + stamp);
            _writer.WriteLine("# scene " + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
            _writer.WriteLine("# unity " + Application.unityVersion);
            _writer.WriteLine("# path " + CapturePath);
            _writer.WriteLine(k_Header);
            _lastSampleTime = Time.time;
            _lastFlushTime = Time.unscaledTime;
            _hasLastHands = false;
            _frames = 0;
        }

        public void End()
        {
            if (_writer == null)
                return;

            _writer.Dispose();
            _writer = null;
        }

        void LateUpdate()
        {
            if (_writer == null)
                return;

            var now = Time.time;
            var dt = now - _lastSampleTime;
            _lastSampleTime = now;

            var leftLocal = _left != null ? _left.localPosition : Vector3.zero;
            var rightLocal = _right != null ? _right.localPosition : Vector3.zero;
            var leftVelocity = Vector3.zero;
            var rightVelocity = Vector3.zero;

            if (_hasLastHands && dt > 0.0001f)
            {
                leftVelocity = (leftLocal - _lastLeftLocal) / dt;
                rightVelocity = (rightLocal - _lastRightLocal) / dt;
            }

            _lastLeftLocal = leftLocal;
            _lastRightLocal = rightLocal;
            _hasLastHands = true;

            _line.Clear();
            Append(_frames++);
            Append(now);
            Append(Time.fixedTime);
            Append(dt);

            if (_canoe != null)
            {
                Append(_canoe.position);
                Append(_canoe.rotation);
                Append(_body != null ? _body.linearVelocity : Vector3.zero);
                Append(_body != null ? _body.angularVelocity : Vector3.zero);
                Append(_body != null ? _canoe.InverseTransformDirection(_body.angularVelocity) : Vector3.zero);
            }
            else
            {
                Append(Vector3.zero); Append(Quaternion.identity); Append(Vector3.zero); Append(Vector3.zero); Append(Vector3.zero);
            }

            Append(_player != null ? _player.localPosition : Vector3.zero);
            Append(_player != null ? _player.eulerAngles.y : 0f);
            Append(_origin != null ? _origin.localPosition : Vector3.zero);
            Append(_offset != null ? _offset.localPosition : Vector3.zero);

            Append(_head != null ? _head.TrackedLocalPosition : Vector3.zero);
            Append(_head != null ? _head.LocalPosition : Vector3.zero);
            Append(_headTransform != null ? _headTransform.position : Vector3.zero);
            Append(_headTransform != null ? _headTransform.rotation : Quaternion.identity);
            Append(_head != null ? _head.BodyOffset : Vector3.zero);

            AppendHand(_left, leftLocal, leftVelocity);
            AppendHand(_right, rightLocal, rightVelocity);
            AppendOar(_oarL);
            AppendOar(_oarR);

            Append(_propulsion != null ? _propulsion.LastThrust : 0f);
            Append(_propulsion != null ? _propulsion.LastSteerTorque : 0f);
            Append(_propulsion != null ? _propulsion.LastRollTorque : 0f);
            Append(_propulsion != null ? _propulsion.LeftActivity : 0f);
            Append(_propulsion != null ? _propulsion.RightActivity : 0f);

            Append(_attitude != null ? _attitude.LastLevelTorque : 0f);

            if (_canoe != null && _body != null)
                Append(_canoe.InverseTransformDirection(_body.angularVelocity));
            else
                Append(Vector3.zero);

            Append(_lift != null ? _lift.Input : 0f);
            Append(_lift != null ? _lift.LastForce : 0f);
            Append(_lift != null ? _lift.RawLeft : 0f);
            Append(_lift != null ? _lift.RawRight : 0f);
            Append(_lift != null ? _lift.RawLeftX : 0f);
            Append(_lift != null ? _lift.RawRightX : 0f);
            Append(_lift != null ? _lift.RollInput : 0f);
            Append(_propulsion != null ? _propulsion.LastBrake : 0f);
            Append(_attitude != null ? _attitude.PitchAngle : 0f);
            Append(_attitude != null ? _attitude.TargetPitch : 0f);
            Append(_lift != null && _lift.ReplayInput.HasValue);

            AppendTether(_tetherL);
            AppendTether(_tetherR);

            _line.Append('"');
            if (_interactables != null)
            {
                for (var i = 0; i < _interactables.Length; i++)
                {
                    var interactable = _interactables[i];
                    if (interactable == null || !interactable.isSelected)
                        continue;

                    if (_line.Length > 1 && _line[_line.Length - 1] != '"')
                        _line.Append('|');

                    _line.Append(interactable.name);
                }
            }
            _line.Append('"').Append(',');

            Append(_simulatorPresent);

            _writer.WriteLine(_line.ToString());

            if (Time.unscaledTime - _lastFlushTime >= 0.5f)
            {
                _writer.Flush();
                _lastFlushTime = Time.unscaledTime;
            }
        }

        void AppendHand(Transform hand, Vector3 local, Vector3 velocity)
        {
            Append(hand != null && hand.gameObject.activeInHierarchy);
            Append(local);
            Append(hand != null ? hand.localRotation : Quaternion.identity);
            Append(velocity);
        }

        void AppendOar(Oar oar)
        {
            if (oar == null)
            {
                Append(false); Append(0f); Append(0f); Append(0f); Append(0f);
                Append(0f); Append(0f); Append(0f); Append(0f); Append(0f); Append(0f);
                Append(0f); Append(0f); Append(0f);
                return;
            }

            Append(oar.IsSelected);
            Append(oar.HandLocal);
            Append(oar.HandVelocity);
            Append(oar.ForwardSpeed);
            Append(oar.LateralSpeed);
            Append(oar.transform.localPosition);
            Append(oar.transform.localEulerAngles);
        }

        void AppendTether(CanoeTether tether)
        {
            Append(tether != null && tether.IsGrabbed);
            Append(tether != null ? tether.Pull : 0f);
            Append(tether != null ? tether.LastLiftForce : 0f);
        }

        void Append(int value) => _line.Append(value.ToString(CultureInfo.InvariantCulture)).Append(',');

        void Append(bool value) => _line.Append(value ? '1' : '0').Append(',');

        void Append(float value) => _line.Append(value.ToString("F6", CultureInfo.InvariantCulture)).Append(',');

        void Append(Vector3 value)
        {
            Append(value.x);
            Append(value.y);
            Append(value.z);
        }

        void Append(Quaternion value)
        {
            Append(value.x);
            Append(value.y);
            Append(value.z);
            Append(value.w);
        }
    }
}
