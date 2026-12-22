using CampusRx.Core;
using CampusRx.Interactions;
using UnityEngine;

namespace CampusRx.UI
{
    /// <summary>
    /// GTA-style pink light beam on where you are going: the navigation target (a place picked on the big map, the
    /// next class's building, an errand / quest spot), and, once you are inside the building of your current or next
    /// class, a smaller beam on the nearest free seat (where you press E). Hidden when you stand right on it.
    /// </summary>
    public sealed class NavigationBeacon : MonoBehaviour
    {
        [SerializeField] GameSession session;
        [SerializeField] NavigationGuide guide;
        [Tooltip("Tall beam over the navigation target (scaled pivot at its foot).")]
        [SerializeField] Transform beam;
        [Tooltip("Small beam over the classroom seat to use.")]
        [SerializeField] Transform seatBeam;
        [SerializeField] ClassroomSeat[] seats = new ClassroomSeat[0];
        [Tooltip("Hide a beam when the player is this close (m).")]
        [SerializeField, Min(0.5f)] float hideWithin = 2.5f;
        [Tooltip("Lead time (game minutes) before a class when its seat is marked.")]
        [SerializeField, Min(0)] int classLeadMinutes = 60;
        [SerializeField, Min(0.05f)] float checkInterval = 0.25f;
        [Tooltip("Pulse speed and amount of the beam width.")]
        [SerializeField] float pulseSpeed = 2.2f;
        [SerializeField] float pulseAmount = 0.12f;

        float nextCheck;
        Vector3 beamScale, seatScale;
        bool beamOn, seatOn;

        public bool BeamShown => beamOn;
        public bool SeatBeamShown => seatOn;
        public Vector3 BeamPosition => beam != null ? beam.position : default;
        public Vector3 SeatBeamPosition => seatBeam != null ? seatBeam.position : default;

        void Awake()
        {
            if (beam != null) { beamScale = beam.localScale; beam.gameObject.SetActive(false); }
            if (seatBeam != null) { seatScale = seatBeam.localScale; seatBeam.gameObject.SetActive(false); }
        }

        void Update()
        {
            if (session == null || session.Player == null) return;
            if (Time.time >= nextCheck)
            {
                nextCheck = Time.time + checkInterval;
                Refresh();
            }
            float k = 1f + Mathf.Sin(Time.time * pulseSpeed) * pulseAmount;
            if (beamOn) beam.localScale = new Vector3(beamScale.x * k, beamScale.y, beamScale.z * k);
            if (seatOn) seatBeam.localScale = new Vector3(seatScale.x * k, seatScale.y, seatScale.z * k);
        }

        void Refresh()
        {
            var player = session.Player.position;
            bool hidden = session.InputLocked || session.IsBusy;

            // Big beam: wherever the guide is leading.
            bool showBeam = !hidden && guide != null && guide.HasTarget && Flat(guide.TargetPosition - player) > hideWithin;
            if (showBeam) beam.position = guide.TargetPosition;
            Set(beam, ref beamOn, showBeam);

            // Seat beam: inside the building of the current / next class.
            bool showSeat = false;
            if (!hidden && seatBeam != null && TryClassPlace(out string placeId) && session.Campus != null
                && session.Campus.TryGet(placeId, out var place) && place.ContainsPoint(player))
            {
                ClassroomSeat best = null;
                float bestD = float.MaxValue;
                foreach (var s in seats)
                {
                    if (s == null || s.PlaceId != placeId || !s.isActiveAndEnabled || !s.IsAvailable(session)) continue;
                    float d = (s.Position - player).sqrMagnitude;
                    if (d < bestD) { bestD = d; best = s; }
                }
                if (best != null && Mathf.Sqrt(bestD) > 1.2f)
                {
                    seatBeam.position = best.Position;
                    showSeat = true;
                }
            }
            Set(seatBeam, ref seatOn, showSeat);
        }

        bool TryClassPlace(out string placeId)
        {
            placeId = null;
            var schedule = session.Schedule;
            if (schedule == null || session.Clock == null) return false;
            var now = session.Clock.Now;
            if (schedule.TryGetCurrent(now, out var current)) { placeId = current.placeId; return true; }
            if (schedule.TryGetNext(now, out var next, out var startsAt) && startsAt - now <= classLeadMinutes) { placeId = next.placeId; return true; }
            return false;
        }

        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

        static void Set(Transform t, ref bool state, bool on)
        {
            if (t == null || state == on) return;
            state = on;
            t.gameObject.SetActive(on);
        }

#if UNITY_EDITOR
        public void Configure(GameSession owner, NavigationGuide navigation, Transform bigBeam, Transform smallBeam, ClassroomSeat[] classroomSeats)
        { session = owner; guide = navigation; beam = bigBeam; seatBeam = smallBeam; seats = classroomSeats; }
#endif
    }
}
