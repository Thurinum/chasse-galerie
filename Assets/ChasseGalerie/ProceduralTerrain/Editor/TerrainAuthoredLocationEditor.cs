using ChasseGalerie.Terrain;
using UnityEditor;
using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain.Editor
{
    [CustomEditor(typeof(TerrainAuthoredLocation))]
    public sealed class TerrainAuthoredLocationEditor : UnityEditor.Editor
    {
        int _placementIndex;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var location = (TerrainAuthoredLocation)target;

            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Authoring", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Shape the area with the SplineContainer (closed splines). Placements and scatter distances are relative to this transform.",
                MessageType.None);

            var world = FindWorld();
            using (new EditorGUI.DisabledScope(world == null))
            {
                if (GUILayout.Button("Snap To Geographic Anchor"))
                    SnapToAnchor(location, world);
                if (GUILayout.Button("Refresh Terrain"))
                    RefreshTerrain(location, world);
            }

            if (world == null)
                EditorGUILayout.HelpBox("No ProceduralTerrainWorld found in the open scene.", MessageType.Info);

            EditorGUILayout.LabelField(
                $"{location.Placements.Length} placements, {location.InsideScatter.Length} inside rules, {location.SurroundingScatter.Length} surrounding rules",
                EditorStyles.miniLabel);
        }

        static void RefreshTerrain(TerrainAuthoredLocation location, ProceduralTerrainWorld world)
        {
            if (!Application.isPlaying)
                world.EditorTick();

            location.Invalidate();
            world.RefreshAuthoredLocations();
            SceneView.RepaintAll();
        }

        static void SnapToAnchor(TerrainAuthoredLocation location, ProceduralTerrainWorld world)
        {
            var pack = world.heightmapSource as TerrainPack;
            if (pack == null)
            {
                Debug.LogWarning("Authored locations need a terrain pack with a geographic origin.", location);
                return;
            }

            TerrainGeoProjection.Project(location.Latitude, location.Longitude, out var east, out var north);
            var offset = pack.Origin;
            var local = new Vector2(
                (float)(east - pack.OriginEast) + offset.x,
                (float)(north - pack.OriginNorth) + offset.y);

            var worldPosition = world.transform.TransformPoint(new Vector3(local.x, 0f, local.y));
            worldPosition.y = world.SampleWorldHeight(worldPosition.x, worldPosition.z);

            Undo.RecordObject(location.transform, "Snap authored location");
            location.transform.position = worldPosition;
            location.Invalidate();
            EditorUtility.SetDirty(location.transform);
        }

        void OnSceneGUI()
        {
            var location = (TerrainAuthoredLocation)target;
            var placements = location.Placements;
            if (placements.Length == 0)
                return;

            _placementIndex = Mathf.Clamp(_placementIndex, 0, placements.Length - 1);

            for (var i = 0; i < placements.Length; i++)
            {
                var worldPosition = location.transform.TransformPoint(
                    new Vector3(placements[i].offset.x, 0f, placements[i].offset.y));
                Handles.color = i == _placementIndex ? Color.white : new Color(1f, 0.7f, 0.2f, 0.9f);
                var size = HandleUtility.GetHandleSize(worldPosition) * 0.14f;
                if (!Handles.Button(worldPosition, Quaternion.identity, size, size, Handles.SphereHandleCap))
                    continue;

                _placementIndex = i;
                Repaint();
            }

            var selected = placements[_placementIndex];
            var selectedWorld = location.transform.TransformPoint(
                new Vector3(selected.offset.x, 0f, selected.offset.y));

            EditorGUI.BeginChangeCheck();
            var moved = Handles.PositionHandle(selectedWorld, Quaternion.Euler(0f, selected.rotationY, 0f));
            if (EditorGUI.EndChangeCheck())
            {
                var local = location.transform.InverseTransformPoint(moved);
                Undo.RecordObject(location, "Move authored placement");
                selected.offset = new Vector2(local.x, local.z);
                placements[_placementIndex] = selected;
                location.SetContent(placements, location.InsideScatter, location.SurroundingScatter);
                location.Invalidate();
                EditorUtility.SetDirty(location);
            }

            EditorGUI.BeginChangeCheck();
            Handles.color = new Color(1f, 0.7f, 0.2f, 0.9f);
            var rotation = Handles.RotationHandle(
                Quaternion.Euler(0f, selected.rotationY, 0f),
                selectedWorld);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(location, "Rotate authored placement");
                selected.rotationY = rotation.eulerAngles.y;
                placements[_placementIndex] = selected;
                location.SetContent(placements, location.InsideScatter, location.SurroundingScatter);
                location.Invalidate();
                EditorUtility.SetDirty(location);
            }
        }

        static ProceduralTerrainWorld FindWorld()
        {
            return Object.FindFirstObjectByType<ProceduralTerrainWorld>();
        }
    }
}
