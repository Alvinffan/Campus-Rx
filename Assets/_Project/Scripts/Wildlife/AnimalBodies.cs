using UnityEngine;

namespace CampusRx.Wildlife
{
    /// <summary>
    /// Placeholder low-poly animal bodies made of primitives (no colliders). Facing +Z, feet at y = 0.
    /// Replaced by real models in the art pass. Only called at spawn time, never per frame.
    /// </summary>
    public static class AnimalBodies
    {
        static Transform Part(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            // Editor tools (e.g. the kitten box) build bodies in edit mode, where Destroy is refused.
            if (Application.isPlaying) Object.Destroy(go.GetComponent<Collider>());
            else Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        /// <summary>Black swan: ~1.1 m long, S-neck, red beak. Returns the root.</summary>
        public static Transform Swan(Transform parent, Material body, Material beak)
        {
            var root = new GameObject("Swan").transform;
            root.SetParent(parent, false);
            Part(root, PrimitiveType.Sphere, "Body", new Vector3(0f, 0.18f, 0f), new Vector3(0.42f, 0.3f, 0.8f), body);
            Part(root, PrimitiveType.Sphere, "Tail", new Vector3(0f, 0.28f, -0.36f), new Vector3(0.28f, 0.2f, 0.25f), body, new Vector3(-25f, 0f, 0f));
            Part(root, PrimitiveType.Capsule, "Neck_Low", new Vector3(0f, 0.38f, 0.3f), new Vector3(0.09f, 0.16f, 0.09f), body, new Vector3(25f, 0f, 0f));
            Part(root, PrimitiveType.Capsule, "Neck_High", new Vector3(0f, 0.62f, 0.35f), new Vector3(0.08f, 0.14f, 0.08f), body, new Vector3(-10f, 0f, 0f));
            Part(root, PrimitiveType.Sphere, "Head", new Vector3(0f, 0.76f, 0.38f), new Vector3(0.11f, 0.1f, 0.15f), body);
            Part(root, PrimitiveType.Cube, "Beak", new Vector3(0f, 0.74f, 0.5f), new Vector3(0.045f, 0.035f, 0.12f), beak, new Vector3(12f, 0f, 0f));
            return root;
        }

        /// <summary>Fluffy pale cygnet, ~0.3 m.</summary>
        public static Transform Cygnet(Transform parent, Material body, Material beak)
        {
            var root = new GameObject("Cygnet").transform;
            root.SetParent(parent, false);
            Part(root, PrimitiveType.Sphere, "Body", new Vector3(0f, 0.09f, 0f), new Vector3(0.2f, 0.17f, 0.27f), body);
            Part(root, PrimitiveType.Sphere, "Head", new Vector3(0f, 0.21f, 0.1f), new Vector3(0.11f, 0.11f, 0.12f), body);
            Part(root, PrimitiveType.Cube, "Beak", new Vector3(0f, 0.2f, 0.17f), new Vector3(0.03f, 0.02f, 0.05f), beak);
            return root;
        }

        /// <summary>Cat ~0.45 m long. Child "Body" is posed by <see cref="CampusCat"/>.</summary>
        public static Transform Cat(Transform parent, Material coat, Material detail)
        {
            var root = new GameObject("Cat").transform;
            root.SetParent(parent, false);
            var body = new GameObject("Pose").transform;
            body.SetParent(root, false);
            Part(body, PrimitiveType.Capsule, "Torso", new Vector3(0f, 0.2f, 0f), new Vector3(0.18f, 0.2f, 0.18f), coat, new Vector3(90f, 0f, 0f));
            Part(body, PrimitiveType.Sphere, "Head", new Vector3(0f, 0.3f, 0.23f), new Vector3(0.16f, 0.14f, 0.15f), coat);
            Part(body, PrimitiveType.Cube, "Ear_L", new Vector3(-0.05f, 0.38f, 0.23f), new Vector3(0.04f, 0.06f, 0.02f), coat, new Vector3(0f, 0f, 15f));
            Part(body, PrimitiveType.Cube, "Ear_R", new Vector3(0.05f, 0.38f, 0.23f), new Vector3(0.04f, 0.06f, 0.02f), coat, new Vector3(0f, 0f, -15f));
            Part(body, PrimitiveType.Cube, "Nose", new Vector3(0f, 0.29f, 0.305f), new Vector3(0.025f, 0.02f, 0.01f), detail);
            Part(body, PrimitiveType.Capsule, "Tail", new Vector3(0f, 0.3f, -0.25f), new Vector3(0.04f, 0.14f, 0.04f), coat, new Vector3(-30f, 0f, 0f));
            foreach (var (x, z) in new[] { (-0.05f, 0.12f), (0.05f, 0.12f), (-0.05f, -0.12f), (0.05f, -0.12f) })
                Part(body, PrimitiveType.Cube, "Leg", new Vector3(x, 0.06f, z), new Vector3(0.04f, 0.12f, 0.04f), coat);
            return root;
        }
    }
}
