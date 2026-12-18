using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// Draw-call reduction for generated buildings: the interiors are hundreds of small static cubes (desks, chairs,
    /// lamps, window frames). This merges, per building, every purely decorative static renderer into one mesh per
    /// material / shadow mode. Colliders stay on their own GameObjects (only the renderer is removed); anything with a
    /// script on it or above it (inside the building), or referenced from any script's serialized fields, is left alone.
    /// </summary>
    internal static class MeshMerger
    {
        /// <summary>All objects referenced from MonoBehaviour serialized fields in the active scene.</summary>
        public static HashSet<Object> SceneReferences()
        {
            var set = new HashSet<Object>();
            foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
            {
                if (mb == null) continue;
                var it = new SerializedObject(mb).GetIterator();
                while (it.Next(true))
                    if (it.propertyType == SerializedPropertyType.ObjectReference && it.objectReferenceValue != null)
                        set.Add(it.objectReferenceValue);
            }
            return set;
        }

        public static int Merge(Transform root, List<Mesh> meshes, HashSet<Object> referenced)
        {
            var groups = new Dictionary<(Material, ShadowCastingMode, bool, int), List<MeshRenderer>>();
            foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (!Eligible(mr, root, referenced)) continue;
                var key = (mr.sharedMaterial, mr.shadowCastingMode, mr.receiveShadows, mr.gameObject.layer);
                if (!groups.TryGetValue(key, out var list)) groups[key] = list = new List<MeshRenderer>();
                list.Add(mr);
            }

            int merged = 0;
            var toLocal = root.worldToLocalMatrix;
            foreach (var kv in groups)
            {
                var list = kv.Value;
                if (list.Count < 2) continue;
                var combine = new CombineInstance[list.Count];
                for (int i = 0; i < list.Count; i++)
                    combine[i] = new CombineInstance
                    {
                        mesh = list[i].GetComponent<MeshFilter>().sharedMesh,
                        subMeshIndex = 0,
                        transform = toLocal * list[i].localToWorldMatrix,
                    };
                var mesh = new Mesh { name = $"Merged_{root.name}_{kv.Key.Item1.name}", indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(combine, true, true, false);
                mesh.RecalculateBounds();
                meshes.Add(mesh);

                var go = new GameObject($"Merged_{kv.Key.Item1.name}");
                go.transform.SetParent(root, false);
                go.layer = kv.Key.Item4;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = kv.Key.Item1;
                r.shadowCastingMode = kv.Key.Item2;
                r.receiveShadows = kv.Key.Item3;
                go.isStatic = true;

                foreach (var src in list)
                {
                    var g = src.gameObject;
                    bool keep = g.GetComponent<Collider>() != null || g.transform.childCount > 0;
                    if (keep)
                    {
                        Object.DestroyImmediate(src);
                        Object.DestroyImmediate(g.GetComponent<MeshFilter>());
                    }
                    else
                        Object.DestroyImmediate(g);
                }
                merged += list.Count;
            }
            return merged;
        }

        static bool Eligible(MeshRenderer mr, Transform root, HashSet<Object> referenced)
        {
            if (!mr.enabled || !mr.gameObject.isStatic || mr.sharedMaterials.Length != 1 || mr.sharedMaterial == null)
                return false;
            if (!mr.TryGetComponent<MeshFilter>(out var mf) || mf.sharedMesh == null || mf.sharedMesh.subMeshCount != 1)
                return false;
            if (mr.transform.localToWorldMatrix.determinant <= 0f)
                return false; // mirrored: combining would flip the winding
            if (referenced.Contains(mr) || referenced.Contains(mf) || referenced.Contains(mr.gameObject) || referenced.Contains(mr.transform))
                return false;
            foreach (var c in mr.GetComponents<Component>())
                if (!(c is Transform || c is MeshFilter || c is MeshRenderer || c is Collider))
                    return false;
            for (var t = mr.transform.parent; t != null && t != root; t = t.parent)
                if (t.GetComponent<MonoBehaviour>() != null || referenced.Contains(t.gameObject) || referenced.Contains(t))
                    return false;
            return true;
        }
    }
}
