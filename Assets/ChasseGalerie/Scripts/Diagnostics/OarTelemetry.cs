using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ChasseGalerie
{
    public sealed class OarTelemetry : MonoBehaviour
    {
        const BindingFlags k_Fields = BindingFlags.Instance | BindingFlags.NonPublic;
        const string k_File = "OarTelemetry.csv";

        static readonly FieldInfo k_Grabbed = typeof(Oar).GetField("_isGrabbed", k_Fields);
        static readonly FieldInfo k_Interactor = typeof(Oar).GetField("_interactor", k_Fields);
        static readonly FieldInfo k_TargetRotation = typeof(Oar).GetField("_targetLocalRotation", k_Fields);
        static readonly FieldInfo k_TargetPosition = typeof(Oar).GetField("_targetLocalPosition", k_Fields);
        static readonly FieldInfo k_Grip = typeof(Oar).GetField("grip", k_Fields);
        static readonly FieldInfo k_Handle = typeof(Oar).GetField("handle", k_Fields);

        sealed class Tracked
        {
            public Oar oar;
            public XRGrabInteractable grip;
            public Transform handle;
            public Rigidbody body;
            public Transform parent;
            public Vector3 restLossyScale;
            public Vector3 lastWorldPosition;
            public bool selected;
            public bool grabbed;
            public bool hasLast;
        }

        Tracked[] _tracked;
        Transform _canoe;
        StreamWriter _writer;
        readonly StringBuilder _line = new(640);

        void Awake()
        {
            if (!Application.isEditor)
            {
                enabled = false;
                return;
            }

            var canoe = GameObject.Find("Canoe");

            if (canoe == null)
            {
                enabled = false;
                return;
            }

            _canoe = canoe.transform;

            var oars = FindObjectsByType<Oar>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            _tracked = new Tracked[oars.Length];

            for (var i = 0; i < oars.Length; i++)
            {
                var oar = oars[i];
                _tracked[i] = new Tracked
                {
                    oar = oar,
                    grip = k_Grip.GetValue(oar) as XRGrabInteractable,
                    handle = k_Handle.GetValue(oar) as Transform,
                    body = oar.GetComponent<Rigidbody>(),
                    parent = oar.transform.parent,
                    restLossyScale = oar.transform.lossyScale,
                };
            }

            var directory = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs"));
            Directory.CreateDirectory(directory);
            _writer = new StreamWriter(Path.Combine(directory, k_File), false) { AutoFlush = true };
            _writer.WriteLine(
                "phase,event,frame,time,oar,parent,parentChanged,localPosition,localScale,lossyScale,selected,grabbed,interactor,interactorType,attach,attachParent,handWorld,handCanoe,handleWorld,handleCanoe,oarWorld,oarCanoe,oarEulerLocal,targetEulerLocal,targetLocalPosition,jump,handHandleDistance,isKinematic,hasJoint");
        }

        void OnDestroy()
        {
            _writer?.Dispose();
            _writer = null;
        }

        void LateUpdate()
        {
            if (_writer == null || _tracked == null)
                return;

            foreach (var t in _tracked)
                Sample(t);
        }

        void Sample(Tracked t)
        {
            if (t.oar == null)
                return;

            var transform = t.oar.transform;
            var worldPosition = transform.position;
            var localScale = transform.localScale;
            var lossyScale = transform.lossyScale;
            var parent = transform.parent;
            var selected = t.grip != null && t.grip.isSelected;
            var grabbed = k_Grabbed != null && (bool)k_Grabbed.GetValue(t.oar);
            var interactor = (IXRSelectInteractor)k_Interactor.GetValue(t.oar);

            if (!t.hasLast)
            {
                t.lastWorldPosition = worldPosition;
                t.hasLast = true;
            }

            var jump = Vector3.Distance(worldPosition, t.lastWorldPosition);

            if (parent != t.parent)
                Write("Late", "REPARENT", t, interactor, selected, grabbed, jump);

            if (!Approximately(lossyScale, t.restLossyScale))
                Write("Late", "SCALE", t, interactor, selected, grabbed, jump);

            if (jump > 0.35f)
                Write("Late", "JUMP", t, interactor, selected, grabbed, jump);

            if (selected != t.selected)
                Write("Late", selected ? "SELECTED" : "DESELECTED", t, interactor, selected, grabbed, jump);

            if (grabbed != t.grabbed)
                Write("Late", grabbed ? "GRABBED" : "RELEASED", t, interactor, selected, grabbed, jump);

            var handWorld = interactor != null ? interactor.transform.position : Vector3.zero;
            var handleWorld = t.handle != null ? t.handle.position : Vector3.zero;
            var distance = interactor != null && t.handle != null
                ? Vector3.Distance(handWorld, handleWorld)
                : -1f;

            if (grabbed && distance > 0.05f)
                Write("Late", "MISMATCH", t, interactor, selected, grabbed, jump);

            if (!IsFinite(worldPosition) || !IsFinite(lossyScale) || lossyScale.sqrMagnitude < 1e-6f)
                Write("Late", "INVALID", t, interactor, selected, grabbed, jump);

            Write("Late", "none", t, interactor, selected, grabbed, jump);

            t.lastWorldPosition = worldPosition;
            t.selected = selected;
            t.grabbed = grabbed;
        }

        void Write(string phase, string name, Tracked t, IXRSelectInteractor interactor, bool selected, bool grabbed, float jump)
        {
            var oar = t.oar;
            var transform = oar.transform;
            var grip = t.grip;
            var handle = t.handle;
            var target = k_TargetRotation != null ? (Quaternion)k_TargetRotation.GetValue(oar) : Quaternion.identity;
            var targetPosition = k_TargetPosition != null ? (Vector3)k_TargetPosition.GetValue(oar) : Vector3.zero;
            var oarLocal = Quaternion.Inverse(_canoe.rotation) * transform.rotation;

            var handWorld = Vector3.zero;
            var handCanoe = Vector3.zero;
            var attachName = "none";
            var attachParent = "none";

            if (interactor != null && grip != null)
            {
                handWorld = interactor.transform.position;
                handCanoe = _canoe.InverseTransformPoint(handWorld);
                var attach = interactor.GetAttachTransform(grip);

                if (attach != null)
                {
                    attachName = attach.name;
                    attachParent = attach.parent != null ? attach.parent.name : "scene";
                }
            }

            var handleWorld = handle != null ? handle.position : Vector3.zero;
            var handleCanoe = handle != null ? _canoe.InverseTransformPoint(handleWorld) : Vector3.zero;

            _line.Clear();
            Append(phase);
            Append(name);
            Append(Time.frameCount);
            Append(Time.time);
            Append(oar.name);
            Append(transform.parent != null ? transform.parent.name : "scene");
            Append(transform.parent != t.parent);
            Append(transform.localPosition);
            Append(transform.localScale);
            Append(transform.lossyScale);
            Append(selected);
            Append(grabbed);
            Append(interactor != null ? interactor.transform.name : "none");
            Append(interactor != null ? interactor.GetType().Name : "none");
            Append(attachName);
            Append(attachParent);
            Append(handWorld);
            Append(handCanoe);
            Append(handleWorld);
            Append(handleCanoe);
            Append(transform.position);
            Append(_canoe.InverseTransformPoint(transform.position));
            Append(oarLocal.eulerAngles);
            Append(target.eulerAngles);
            Append(targetPosition);
            Append(jump);
            Append(interactor != null && handle != null ? Vector3.Distance(handWorld, handleWorld) : -1f);
            Append(t.body != null && t.body.isKinematic);
            Append(oar.GetComponent<ConfigurableJoint>() != null);
            _writer.WriteLine(_line.ToString());
        }

        static bool Approximately(Vector3 a, Vector3 b)
        {
            return Mathf.Abs(a.x - b.x) <= 0.01f * Mathf.Max(1f, Mathf.Abs(b.x)) &&
                   Mathf.Abs(a.y - b.y) <= 0.01f * Mathf.Max(1f, Mathf.Abs(b.y)) &&
                   Mathf.Abs(a.z - b.z) <= 0.01f * Mathf.Max(1f, Mathf.Abs(b.z));
        }

        static bool IsFinite(Vector3 value)
        {
            return float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z);
        }

        void Append(string value)
        {
            _line.Append(value).Append(',');
        }

        void Append(bool value)
        {
            _line.Append(value ? '1' : '0').Append(',');
        }

        void Append(int value)
        {
            _line.Append(value.ToString(CultureInfo.InvariantCulture)).Append(',');
        }

        void Append(float value)
        {
            _line.Append(value.ToString("F6", CultureInfo.InvariantCulture)).Append(',');
        }

        void Append(Vector3 value)
        {
            _line.Append(value.x.ToString("F6", CultureInfo.InvariantCulture)).Append('|')
                .Append(value.y.ToString("F6", CultureInfo.InvariantCulture)).Append('|')
                .Append(value.z.ToString("F6", CultureInfo.InvariantCulture)).Append(',');
        }
    }
}
