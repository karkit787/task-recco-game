using TaskReccoGame.Player;
using UnityEditor;
using UnityEngine;

namespace TaskReccoGame.Editor
{
    [CustomEditor(typeof(PlayerPerception))]
    public sealed class PlayerPerceptionEditor : UnityEditor.Editor
    {
        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            if (Application.isPlaying)
            {
                var perception = (PlayerPerception)target;
                EditorGUILayout.LabelField("Perceived Objectives", perception.PerceivedObjectives.Count.ToString());
            }
        }
    }
}
