using UnityEditor;
using UnityEngine;

namespace ChasseGalerie.Gameplay.EditorTools
{
    [CustomEditor(typeof(TimeOfDayController))]
    public sealed class TimeOfDayControllerEditor : Editor
    {
        private static readonly (string Label, float Hour)[] Presets =
        {
            ("00:00", 0f),
            ("04:30", 4.5f),
            ("05:30", 5.5f),
            ("06:00", 6f),
            ("12:00", 12f),
            ("18:00", 18f),
            ("21:00", 21f)
        };

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            var playing = Application.isPlaying;

            EditorGUILayout.HelpBox(
                playing
                    ? "Preview control. Dragging the slider seeks the game clock and it keeps running from there."
                    : "Preview control. At runtime the GameLoopService drives the clock from StartHour to DeadlineHour.",
                MessageType.Info);

            var timeProperty = serializedObject.FindProperty("timeOfDay");
            var hour = timeProperty.floatValue;

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUI.BeginChangeCheck();
                hour = EditorGUILayout.Slider("Time", hour, 0f, 24f);
                if (EditorGUI.EndChangeCheck())
                    Apply(hour);

                GUILayout.Label(Format(hour), GUILayout.Width(52f));
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                foreach (var preset in Presets)
                {
                    if (GUILayout.Button(preset.Label))
                        Apply(preset.Hour);
                }
            }

            EditorGUILayout.Space();
            DrawPropertiesExcluding(serializedObject, "m_Script", "timeOfDay");
            serializedObject.ApplyModifiedProperties();

            if (playing)
                Repaint();
        }

        private void Apply(float hour)
        {
            var controller = (TimeOfDayController)target;

            if (Application.isPlaying)
            {
                controller.SetPreviewTime(hour);
                serializedObject.Update();
                return;
            }

            Undo.RecordObject(controller, "Set Time of Day");
            controller.SetTimeOfDay(hour);
            EditorUtility.SetDirty(controller);

            serializedObject.Update();
        }

        private static string Format(float hour)
        {
            var totalMinutes = Mathf.RoundToInt(Mathf.Repeat(hour, 24f) * 60f) % (24 * 60);
            return $"{totalMinutes / 60:00}:{totalMinutes % 60:00}";
        }
    }
}
