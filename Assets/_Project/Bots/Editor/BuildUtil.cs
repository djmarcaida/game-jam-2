using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace KnownIssues.Bots.EditorTools
{
    /// <summary>Small scene-building helpers shared by the Room 3 builders.</summary>
    internal static class BuildUtil
    {
        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            int slash = path.LastIndexOf('/');
            if (slash <= 0)
            {
                throw new ArgumentException($"Cannot create folder {path}.", nameof(path));
            }

            string parent = path.Substring(0, slash);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
        }

        public static Transform Child(Transform parent, string childName, Vector3 localPosition)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            return go.transform;
        }

        public static Transform Child(Transform parent, string childName) => Child(parent, childName, Vector3.zero);

        /// <summary>A static cube with a collider: walls, floors, blockers. Goes under Geometry so it bakes.</summary>
        public static GameObject Solid(Transform parent, string blockName, Vector3 center, Vector3 size, Material material)
        {
            GameObject block = Primitive(PrimitiveType.Cube, parent, blockName, center, size, material);
            block.isStatic = true;
            return block;
        }

        /// <summary>A solid block given by its minimum and maximum corners.</summary>
        public static GameObject SolidBetween(Transform parent, string blockName, Vector3 min, Vector3 max, Material material) =>
            Solid(parent, blockName, (min + max) * 0.5f, max - min, material);

        /// <summary>A visual-only primitive: no collider, never part of the bake.</summary>
        public static GameObject Decor(PrimitiveType type, Transform parent, string decorName, Vector3 center, Vector3 size,
            Material material, bool castShadows = true)
        {
            GameObject decor = Primitive(type, parent, decorName, center, size, material);
            Collider collider = decor.GetComponent<Collider>();
            if (collider != null)
            {
                Object.DestroyImmediate(collider);
            }

            if (!castShadows)
            {
                decor.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            return decor;
        }

        public static GameObject Decor(Transform parent, string decorName, Vector3 center, Vector3 size, Material material,
            bool castShadows = true) =>
            Decor(PrimitiveType.Cube, parent, decorName, center, size, material, castShadows);

        static GameObject Primitive(PrimitiveType type, Transform parent, string objectName, Vector3 center, Vector3 size,
            Material material)
        {
            GameObject primitive = GameObject.CreatePrimitive(type);
            primitive.name = objectName;
            primitive.transform.SetParent(parent, false);
            primitive.transform.localPosition = center;
            primitive.transform.localScale = size;
            primitive.GetComponent<MeshRenderer>().sharedMaterial = material
                ? material
                : throw new ArgumentNullException(nameof(material), $"{objectName} has no material.");
            return primitive;
        }

        public static Light PointLight(Transform parent, string lightName, Vector3 position, Color color, float intensity, float range)
        {
            Transform lightTransform = Child(parent, lightName, position);
            Light point = lightTransform.gameObject.AddComponent<Light>();
            point.type = LightType.Point;
            point.color = color;
            point.intensity = intensity;
            point.range = range;
            point.shadows = LightShadows.None;
            return point;
        }

        /// <summary>
        /// Like <see cref="GetOrAdd{T}"/>, but an existing component gets its code defaults back (its fileID is kept),
        /// so tuning a default in code reaches prefabs that were built before.
        /// </summary>
        public static T GetOrAddWithDefaults<T>(GameObject go) where T : Component
        {
            T existing = go.GetComponent<T>();
            if (existing == null)
            {
                return go.AddComponent<T>();
            }

            var temp = new GameObject("DefaultsSource") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                T fresh = temp.AddComponent<T>();
                if (!UnityEditorInternal.ComponentUtility.CopyComponent(fresh)
                    || !UnityEditorInternal.ComponentUtility.PasteComponentValues(existing))
                {
                    throw new InvalidOperationException($"Could not reset {typeof(T).Name} to its defaults.");
                }
            }
            finally
            {
                Object.DestroyImmediate(temp);
            }

            return existing;
        }

        /// <summary>Destroys every child of <paramref name="parent"/> except the ones listed.</summary>
        public static void DestroyChildrenExcept(Transform parent, params Transform[] keep)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Transform child = parent.GetChild(i);
                if (Array.IndexOf(keep, child) < 0)
                {
                    Object.DestroyImmediate(child.gameObject);
                }
            }
        }

        public static T GetOrAdd<T>(GameObject go) where T : Component
        {
            T existing = go.GetComponent<T>();
            return existing != null ? existing : go.AddComponent<T>();
        }

        /// <summary>
        /// Saves only the assets in <paramref name="folder"/> (recursively). The builder never calls
        /// AssetDatabase.SaveAssets, so assets it merely touched (for example the TMP font, which upgrades its
        /// serialization on load) are not rewritten.
        /// </summary>
        public static void SaveFolder(string folder)
        {
            foreach (string guid in AssetDatabase.FindAssets("", new[] { folder }))
            {
                AssetDatabase.SaveAssetIfDirty(new GUID(guid));
            }
        }

        public static void SetFloat(Object target, string propertyName, float value)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(propertyName)
                ?? throw new InvalidOperationException($"{target.GetType().Name} has no serialized field '{propertyName}'.");
            property.floatValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetString(Object target, string propertyName, string value)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(propertyName)
                ?? throw new InvalidOperationException($"{target.GetType().Name} has no serialized field '{propertyName}'.");
            property.stringValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
