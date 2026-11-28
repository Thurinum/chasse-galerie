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
        static readonly FieldInfo k_Pivot = typeof(Oar).GetField("pivot", k_Fields);
        static readonly FieldInfo k_Oarlock = typeof(Oar).GetField("oarlock", k_Fields);

        Oar[] _oars;
        Transform _canoe;
        StreamWriter _writer;
        readonly StringBuilder _line = new(512);

        void Awake()
        {
            if (!Application.isEditor)
            {
                enabled = false;
                return;
            }

            _canoe = GameObject.Find("Canoe").transform;
            _oars = FindObjectsByType<Oar>(FindObjectsSortMode.None);

            var directory = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs"));
            Directory.CreateDirectory(directory);
            _writer = new StreamWriter(Path.Combine(directory, k_File), false);
            _writer.AutoFlush = true;
            _writer.WriteLine(
                "phase,time,fixedTime,frame,oar,parent,oarLocalPosition,oarLocalScale,lossyScale,selected,grabbed,interactor,handWorld,handCanoe,attachWorld,handleWorld,handleCanoe,oarWorld,oarCanoe,oarEulerLocal,targetEulerLocal,targetLocalPosition,bodyAngular,bodyLinear,handHandleDistance,attachHandleDistance,pivotWorld,oarlockWorld,jointAnchorWorld,jointConnectedAnchorWorld,isKinematic");
        }

        void OnDestroy()
        {
            _writer?.Dispose();
            _writer = null;
        }

        void FixedUpdate()
        {
            Write("Fixed");
        }

        void LateUpdate()
        {
            Write("Late");
        }

        void Write(string phase)
        {
            if (_writer == null || _oars == null || _canoe == null)
                return;

            foreach (var oar in _oars)
            {
                if (oar == null)
                    continue;

                var grip = (XRGrabInteractable)k_Grip.GetValue(oar);
                var interactor = (IXRSelectInteractor)k_Interactor.GetValue(oar);
                var handle = (Transform)k_Handle.GetValue(oar);
                var pivot = (Transform)k_Pivot.GetValue(oar);
                var oarlock = (Transform)k_Oarlock.GetValue(oar);
                var target = (Quaternion)k_TargetRotation.GetValue(oar);
                var targetPosition = (Vector3)k_TargetPosition.GetValue(oar);
                var body = oar.GetComponent<Rigidbody>();
                var joint = oar.GetComponent<ConfigurableJoint>();

                Vector3 handWorld = Vector3.zero;
                Vector3 handCanoe = Vector3.zero;
                Vector3 attachWorld = Vector3.zero;
                Transform attach = null;

                if (interactor != null && grip != null)
                {
                    handWorld = interactor.transform.position;
                    handCanoe = _canoe.InverseTransformPoint(handWorld);
                    attach = interactor.GetAttachTransform(grip);

                    if (attach != null)
                        attachWorld = attach.position;
                }

                var handleWorld = handle != null ? handle.position : Vector3.zero;
                var handleCanoe = handle != null ? _canoe.InverseTransformPoint(handleWorld) : Vector3.zero;
                var oarWorld = oar.transform.position;
                var oarCanoe = _canoe.InverseTransformPoint(oarWorld);
                var oarLocal = Quaternion.Inverse(_canoe.rotation) * oar.transform.rotation;
                var targetLocal = target;

                _line.Clear();
                Append(phase);
                Append(Time.time);
                Append(Time.fixedTime);
                Append(Time.frameCount);
                Append(oar.name);
                Append(oar.transform.parent != null ? oar.transform.parent.name : "scene");
                Append(oar.transform.localPosition);
                Append(oar.transform.localScale);
                Append(oar.transform.lossyScale);
                Append(grip != null && grip.isSelected);
                Append((bool)k_Grabbed.GetValue(oar));
                Append(interactor != null ? interactor.transform.name : "none");
                Append(handWorld);
                Append(handCanoe);
                Append(attachWorld);
                Append(handleWorld);
                Append(handleCanoe);
                Append(oarWorld);
                Append(oarCanoe);
                Append(oarLocal.eulerAngles);
                Append(targetLocal.eulerAngles);
                Append(targetPosition);
                Append(body != null ? body.angularVelocity : Vector3.zero);
                Append(body != null ? body.linearVelocity : Vector3.zero);
                Append(interactor != null ? Vector3.Distance(handWorld, handleWorld) : -1f);
                Append(attach != null ? Vector3.Distance(attachWorld, handleWorld) : -1f);
                Append(pivot != null ? pivot.position : Vector3.zero);
                Append(oarlock != null ? oarlock.position : Vector3.zero);
                Append(joint != null ? oar.transform.TransformPoint(joint.anchor) : Vector3.zero);
                Append(joint != null && joint.connectedBody != null
                    ? joint.connectedBody.transform.TransformPoint(joint.connectedAnchor)
                    : Vector3.zero);
                Append(body != null && body.isKinematic);
                _writer.WriteLine(_line.ToString());
            }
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
