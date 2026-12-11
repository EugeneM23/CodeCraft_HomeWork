using Atomic.Entities;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>Fills serialized fields of components the builders make: references, numbers, a MonoEntity's installers.</summary>
    public static class EntityWiring
    {
        public static void SetReference(Object target, string field, Object value)
        {
            SerializedObject serialized = new(target);
            serialized.FindProperty(field).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetFloat(Object target, string field, float value)
        {
            SerializedObject serialized = new(target);
            serialized.FindProperty(field).floatValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetVector3(Object target, string field, Vector3 value)
        {
            SerializedObject serialized = new(target);
            serialized.FindProperty(field).vector3Value = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Adds a MonoEntity that installs itself with these installers on Awake.</summary>
        public static MonoEntity AddEntity(GameObject gameObject, params MonoEntityInstaller[] installers)
        {
            MonoEntity entity = gameObject.AddComponent<MonoEntity>();
            SerializedObject serialized = new(entity);
            SerializedProperty list = serialized.FindProperty("sceneInstallers");
            list.arraySize = installers.Length;
            for (int i = 0; i < installers.Length; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = installers[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return entity;
        }
    }
}
