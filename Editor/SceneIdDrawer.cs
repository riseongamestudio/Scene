using System;
using System.Linq;
using RiseOn.Core.Editor;
using Sirenix.OdinInspector.Editor;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Scene.Editor {
    internal static class SceneIdField {
        internal static void Draw(Rect rect, GUIContent label, SceneId value, Action<SceneId> set) {
            var choices = SceneBuild.Effective.Where(scene => scene.enabled).Select(scene => (SceneBuild.Identifier(scene.path), new SceneId(AssetDatabase.AssetPathToGUID(scene.path)))).ToList();
            choices.Insert(0, ("None", default));
            var missing = !value.IsEmpty && !choices.Any(choice => choice.Item2 == value);
            if (missing) choices.Add(("Missing / disabled: " + value.Guid, value));
            var previous = GUI.color; if (missing) GUI.color = new Color(1, .4f, .4f);
            var field = EditorGUI.PrefixLabel(rect, label);
            ChoiceFieldUtility.Value(field, choices, value, set);
            GUI.color = previous;
            if (field.Contains(Event.current.mousePosition) && Event.current.type is EventType.DragUpdated or EventType.DragPerform && DragAndDrop.objectReferences.Length is 1 && DragAndDrop.objectReferences[0] is SceneAsset sceneAsset) {
                var path = AssetDatabase.GetAssetPath(sceneAsset);
                var allowed = SceneBuild.Effective.Any(scene => scene.enabled && scene.path == path);
                DragAndDrop.visualMode = allowed ? DragAndDropVisualMode.Copy : DragAndDropVisualMode.Rejected;
                if (allowed && Event.current.type is EventType.DragPerform) { DragAndDrop.AcceptDrag(); set(new SceneId(AssetDatabase.AssetPathToGUID(path))); }
                Event.current.Use();
            }
        }
    }
    [CustomPropertyDrawer(typeof(SceneId))]
    internal sealed class SceneIdDrawer : PropertyDrawer {
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label) {
            var field = property.FindPropertyRelative("guid");
            SceneId value = string.IsNullOrEmpty(field.stringValue) ? default : new SceneId(field.stringValue);
            EditorGUI.BeginProperty(position, label, property);
            SceneIdField.Draw(position, label, value, picked => { field.stringValue = picked.Guid; property.serializedObject.ApplyModifiedProperties(); DeferredSave.Request(property.serializedObject.targetObject); });
            EditorGUI.EndProperty();
        }
    }
    internal sealed class SceneIdOdinDrawer : OdinValueDrawer<SceneId> {
        protected override void DrawPropertyLayout(GUIContent label) {
            SceneIdField.Draw(EditorGUILayout.GetControlRect(), label ?? GUIContent.none, ValueEntry.SmartValue, value => ValueEntry.SmartValue = value);
        }
    }
}