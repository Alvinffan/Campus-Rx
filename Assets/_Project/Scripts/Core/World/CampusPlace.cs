using UnityEngine;

namespace CampusRx.Core
{
    /// <summary>
    /// A named location on campus (a building, the gate). Placed by the campus builder.
    /// <see cref="Entrance"/> is just outside the door; <see cref="Inside"/> is a walkable spot in the ground floor
    /// (equal to Entrance for buildings you can't enter).
    /// </summary>
    public sealed class CampusPlace : MonoBehaviour
    {
        [SerializeField] string placeId;
        [SerializeField] Transform entrance;
        [SerializeField] Transform inside;
        [SerializeField] bool enterable;
        [Tooltip("Half-size of the walkable interior (local X/Z), metres. NPCs pick random spots within it.")]
        [SerializeField] Vector2 interiorHalfExtents;

        public string PlaceId => placeId;
        public bool Enterable => enterable;
        public Vector3 Entrance => entrance != null ? entrance.position : transform.position;
        public Vector3 Inside => inside != null ? inside.position : Entrance;

        /// <summary>True if <paramref name="point"/> is inside this enterable building (interior extents + margin).</summary>
        public bool ContainsPoint(Vector3 point, float margin = 2f)
        {
            if (!enterable || inside == null) return false;
            var l = inside.InverseTransformPoint(point);
            return Mathf.Abs(l.x) <= interiorHalfExtents.x + margin && Mathf.Abs(l.z) <= interiorHalfExtents.y + margin && l.y > -2f && l.y < 40f;
        }

        /// <summary>A random point on the interior floor (or the entrance if not enterable).</summary>
        public Vector3 RandomInsidePoint()
        {
            if (!enterable || inside == null)
                return Entrance;
            var local = new Vector3(Random.Range(-interiorHalfExtents.x, interiorHalfExtents.x), 0f,
                Random.Range(-interiorHalfExtents.y, interiorHalfExtents.y));
            return inside.TransformPoint(local);
        }

#if UNITY_EDITOR
        /// <summary>Editor/builder setup.</summary>
        public void Configure(string id, Transform entrancePoint, Transform insidePoint, bool isEnterable, Vector2 halfExtents)
        {
            placeId = id;
            entrance = entrancePoint;
            inside = insidePoint;
            enterable = isEnterable;
            interiorHalfExtents = halfExtents;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(Entrance, 0.6f);
            if (enterable)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawWireSphere(Inside, 0.6f);
            }
        }
#endif
    }
}
