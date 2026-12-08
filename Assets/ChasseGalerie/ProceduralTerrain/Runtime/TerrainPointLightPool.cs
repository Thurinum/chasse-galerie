using System.Collections.Generic;
using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain
{
    public sealed class TerrainPointLightPool
    {
        readonly List<Light> _lights = new List<Light>();
        readonly int _maxLights;
        GameObject _root;
        int _active;

        public TerrainPointLightPool(int maxLights)
        {
            _maxLights = Mathf.Max(0, maxLights);
            _root = FindOrCreateRoot();
        }

        static GameObject FindOrCreateRoot()
        {
            GameObject root = null;
            var objects = Resources.FindObjectsOfTypeAll<GameObject>();

            for (var i = 0; i < objects.Length; i++)
            {
                var candidate = objects[i];

                if (candidate == null ||
                    candidate.name != "Procedural Terrain Point Lights" ||
                    !candidate.scene.IsValid() ||
                    candidate.transform.parent != null ||
                    (candidate.hideFlags & HideFlags.DontSave) == 0)
                    continue;

                if (root == null)
                {
                    root = candidate;

                    for (var child = root.transform.childCount - 1; child >= 0; child--)
                        DestroyObject(root.transform.GetChild(child).gameObject);
                }
                else
                {
                    DestroyObject(candidate);
                }
            }

            return root != null
                ? root
                : new GameObject("Procedural Terrain Point Lights") { hideFlags = HideFlags.DontSave };
        }

        static void DestroyObject(Object target)
        {
            if (Application.isPlaying)
                Object.Destroy(target);
            else
                Object.DestroyImmediate(target);
        }

        public void Begin()
        {
            _active = 0;
        }

        public void Add(TerrainPoint point, in TerrainPointLightAttachment attachment)
        {
            if (_active >= _maxLights || attachment.intensity <= 0f || attachment.range <= 0f)
                return;

            var light = EnsureLight(_active);
            var position = point.Position + point.Rotation * Vector3.Scale(attachment.localPosition, point.Scale);
            var rotation = point.Rotation * Quaternion.Euler(attachment.localEulerAngles);
            var horizontalScale = Mathf.Max(Mathf.Abs(point.Scale.x), Mathf.Abs(point.Scale.z));

            light.transform.SetPositionAndRotation(position, rotation);
            light.type = attachment.type == LightType.Spot ? LightType.Spot : LightType.Point;
            light.color = attachment.color;
            light.intensity = attachment.intensity;
            light.range = attachment.range * Mathf.Max(0.001f, horizontalScale);
            light.spotAngle = attachment.spotAngle;
            light.shadows = attachment.castShadows ? LightShadows.Soft : LightShadows.None;
            light.enabled = true;
            _active++;
        }

        public void End()
        {
            for (var i = _active; i < _lights.Count; i++)
            {
                if (_lights[i] != null && _lights[i].enabled)
                    _lights[i].enabled = false;
            }
        }

        Light EnsureLight(int index)
        {
            while (_lights.Count <= index)
            {
                var lightObject = new GameObject($"Procedural Point Light {_lights.Count}")
                {
                    hideFlags = HideFlags.DontSave
                };
                lightObject.transform.SetParent(_root.transform, false);

                var light = lightObject.AddComponent<Light>();
                light.type = LightType.Point;
                light.shadows = LightShadows.None;
                light.bounceIntensity = 0f;
                light.renderMode = LightRenderMode.Auto;
                light.enabled = false;
                _lights.Add(light);
            }

            return _lights[index];
        }

        public void Dispose()
        {
            _lights.Clear();
            _active = 0;

            if (_root == null)
                return;

            if (Application.isPlaying)
                Object.Destroy(_root);
            else
                Object.DestroyImmediate(_root);

            _root = null;
        }
    }
}
