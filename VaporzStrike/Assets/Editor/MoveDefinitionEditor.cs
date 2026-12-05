using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(MoveDefinition))]
[CanEditMultipleObjects]
public class MoveDefinitionEditor : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        bool projectile = false;
        bool prop = false;
        bool displacement = false;
        SerializedProperty field = serializedObject.GetIterator();
        bool enterChildren = true;
        while (field.NextVisible(enterChildren))
        {
            enterChildren = false;
            switch (field.name)
            {
                case "m_Script":
                    using (new EditorGUI.DisabledScope(true)) EditorGUILayout.PropertyField(field);
                    continue;
                case "projectilePrefab":
                case "projectileFrame":
                case "projectileSpawnPoint":
                    if (!projectile) continue;
                    break;
                case "propLocalPosition":
                case "propLocalEulerAngles":
                    if (!prop) continue;
                    break;
                case "displacementDirection":
                case "displacementMagnitude":
                case "displacementStartFrame":
                case "displacementEndFrame":
                    if (!displacement) continue;
                    break;
            }
            EditorGUILayout.PropertyField(field, true);
            if (field.name == "isProjectileMove") projectile = !field.hasMultipleDifferentValues && field.boolValue;
            if (field.name == "propPrefab") prop = !field.hasMultipleDifferentValues && field.objectReferenceValue != null;
            if (field.name == "hasDisplacement") displacement = field.boolValue || field.hasMultipleDifferentValues;
        }
        serializedObject.ApplyModifiedProperties();
    }
}
