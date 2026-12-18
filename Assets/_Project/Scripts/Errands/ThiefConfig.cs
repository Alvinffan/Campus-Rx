using UnityEngine;

namespace CampusRx.Errands
{
    /// <summary>抓偷外卖的人: how the suspect behaves (Data/Errands/ThiefConfig.asset).</summary>
    [CreateAssetMenu(fileName = "ThiefConfig", menuName = "Campus Rx/Errands/Thief Config")]
    public sealed class ThiefConfig : ScriptableObject
    {
        [Tooltip("Quest that drives the case and the step index where you must photograph the suspect.")]
        public string questId = "thief";
        [Min(0)] public int photoStep = 1;
        [Tooltip("The suspect hangs around the delivery rack between these hours.")]
        public Vector2Int activeHours = new Vector2Int(8, 21);
        [Tooltip("Wanders within this many metres of the rack.")]
        [Min(2f)] public float loiterRadius = 16f;
        [Min(0.1f)] public float walkSpeed = 1.3f;
        [Min(0.1f)] public float fleeSpeed = 4.5f;
        [Tooltip("Pause at each spot (seconds, random in range).")]
        public Vector2 idleSeconds = new Vector2(2f, 5f);
        [Tooltip("Notices you closer than this when you are in front of him.")]
        [Min(0.5f)] public float noticeRadius = 4.5f;
        [Tooltip("'In front' = dot(his forward, to you) above this.")]
        [Range(-1f, 1f)] public float noticeDot = 0.3f;
        [Tooltip("A sprinting player this close spooks him from any side.")]
        [Min(0f)] public float scareRadius = 8f;
        [Tooltip("Player speed (m/s) that counts as sprinting.")]
        [Min(0f)] public float sprintSpeed = 4f;
        [Tooltip("How far he runs and how long until he comes back.")]
        [Min(2f)] public float fleeDistance = 25f;
        [Min(1f)] public float fleeSeconds = 10f;
    }
}
