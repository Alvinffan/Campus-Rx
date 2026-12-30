using CampusRx.Core;
using UnityEngine;

namespace CampusRx.Interactions
{
    /// <summary>
    /// The dorm bed: sleep until the morning (or nap when exhausted during the day), then save.
    /// DESIGN.md: 回宿舍存档.
    /// </summary>
    public sealed class Bed : ScriptedInteractable
    {
        [SerializeField] SaveService saveService;
        [Tooltip("CampusPlace id of the dorm this bed is in (stored in the save).")]
        [SerializeField] string placeId = "dorm_a";
        [Tooltip("Where the player stands after waking up (and after loading). Defaults to this transform.")]
        [SerializeField] Transform wakePoint;
        [Tooltip("Facing (degrees around Y) after waking up.")]
        [SerializeField] float wakeYaw;
        [Tooltip("卧谈会: may hold a late-night chat before the night's sleep (set by DormNightTalkSetup).")]
        [SerializeField] CampusRx.Events.DormNightTalk nightTalk;

        bool napping;

        public override string PromptKey => "interact.sleep";

        public override void Interact(GameSession session)
        {
            if (!CanStart(session))
                return;
            var balance = Balance;
            if (IsSleepTime(session.Clock.Now.MinuteOfDay))
            {
                napping = false;
            }
            else if (session.Stats.energy < balance.tiredEnergyThreshold)
            {
                napping = true;
            }
            else
            {
                session.Toast("toast.not_sleepy", balance.sleepFrom.hour, balance.sleepFrom.minute);
                return;
            }
            if (!napping && nightTalk != null && nightTalk.TryStart(() => RunScripted(session)))
                return;
            RunScripted(session);
        }

        public void SetNightTalk(CampusRx.Events.DormNightTalk talk) => nightTalk = talk;

        bool IsSleepTime(int minuteOfDay)
        {
            int from = Balance.sleepFrom.Minutes;
            int wake = Balance.wakeTime.Minutes;
            return from > wake
                ? minuteOfDay >= from || minuteOfDay < wake // window wraps past midnight
                : minuteOfDay >= from && minuteOfDay < wake;
        }

        protected override void ApplyScripted(GameSession session)
        {
            var balance = Balance;
            var now = session.Clock.Now;
            float maxEnergy = session.StatsConfig != null ? session.StatsConfig.maxEnergy : 100f;

            if (napping)
            {
                JumpClockWithoutDrain(session, now.AddMinutes(balance.napMinutes));
                session.ModifyStats(energy: balance.napEnergy, mood: balance.napMoodGain);
            }
            else
            {
                JumpClockWithoutDrain(session, now.Next(balance.wakeTime.Minutes));
                session.ModifyStats(energy: maxEnergy, mood: balance.sleepMoodGain);
            }

            var point = wakePoint != null ? wakePoint.position : transform.position;
            session.TeleportPlayer(point, wakeYaw);

            var after = session.Clock.Now;
            if (saveService != null)
            {
                saveService.SetWakePoint(placeId, point, wakeYaw);
                if (saveService.Save())
                    QueueToast(napping ? "toast.napped_saved" : "toast.slept_saved", after.Week, WeekdayName(after.Weekday));
                else
                    QueueToast("toast.save_failed");
            }
            else
            {
                Debug.LogWarning($"[Campus Rx] Bed '{name}' has no SaveService; slept without saving.", this);
                QueueToast(napping ? "toast.napped" : "toast.slept", after.Week, WeekdayName(after.Weekday));
            }
        }
    }
}
