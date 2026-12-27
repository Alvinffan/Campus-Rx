using CampusRx.Core;
using CampusRx.Phone;
using CampusRx.Quests;
using UnityEngine;

namespace CampusRx.Health
{
    /// <summary>
    /// 病假条: after a clinic visit the doctor's electronic sick note arrives in the counselor chat; 转发给王老师 and the
    /// leave is approved. While approved leave covers a day, a roll call, a missed weekly test or a missed drill costs
    /// nothing (those services ask <see cref="Covers"/>). An unforwarded note simply lapses when its days are over.
    /// Saved as SaveData.flags "leave.*"; world events leave.approved / leave.used.
    /// </summary>
    public sealed class SickLeave : MonoBehaviour
    {
        const string Prefix = "leave.";
        const string ClinicKey = "phone.sender.clinic", CounselorKey = "phone.sender.counselor";

        [SerializeField] GameSession session;
        [SerializeField] PhoneService phone;
        [SerializeField] SaveService save;

        int from = -1, to = -1, used;
        bool approved, pendingNote, repost;
        string illnessKey = "";
        PhoneMessage note;

        public bool Approved => approved;
        public bool NoteWaiting => pendingNote;
        public int UsedCount => used;

        void OnEnable()
        {
            if (save == null) return;
            save.Saving += OnSaving;
            save.Loaded += OnLoaded;
        }

        void OnDisable()
        {
            if (save == null) return;
            save.Saving -= OnSaving;
            save.Loaded -= OnLoaded;
        }

        void Update()
        {
            if (session == null || session.Clock == null || phone == null) return;
            int day = session.Clock.Now.Day;
            if (repost) { repost = false; if (pendingNote && day <= to) PostNote(); }
            if (pendingNote && day > to) { pendingNote = false; phone.Expire(note); note = null; }
        }

        /// <summary>The doctor writes a note covering days <paramref name="fromDay"/>..<paramref name="toDay"/>.</summary>
        public void Issue(string illness, int fromDay, int toDay)
        {
            if (phone != null && note != null) phone.Expire(note);
            illnessKey = illness ?? "";
            from = fromDay; to = toDay; approved = false; pendingNote = true;
            PostNote();
        }

        void PostNote()
        {
            if (phone == null) return;
            int days = to - from + 1;
            note = phone.Post(PhoneThreads.Counselor, ClinicKey, "leave.note",
                new object[] { Loc.Get(illnessKey), days, DayRange() },
                new[] { new PhoneReply("leave.forward", Forward) });
        }

        string DayRange()
        {
            string Wd(int d) => Loc.Get("weekday." + (int)new GameTime(d, 0).Weekday);
            return from == to ? Wd(from) : Loc.Get("leave.range", Wd(from), Wd(to));
        }

        void Forward()
        {
            if (!pendingNote) return;
            pendingNote = false; approved = true; note = null;
            phone.Post(PhoneThreads.Counselor, CounselorKey, "leave.approved", new object[] { DayRange() });
            session.Toast("leave.toast", DayRange());
            QuestEvents.Raise("leave.approved");
        }

        /// <summary>Approved leave covers this game day.</summary>
        public bool Covers(int day) => approved && day >= from && day <= to;

        /// <summary>Called by a service that let you off thanks to the leave (counts it, for stats and tests).</summary>
        public void MarkUsed()
        {
            used++;
            QuestEvents.Raise("leave.used");
        }

        void OnSaving(SaveData data)
        {
            data.flags.RemoveAll(f => f.StartsWith(Prefix));
            data.flags.Add($"{Prefix}range={from}:{to}:{(approved ? 1 : 0)}:{(pendingNote ? 1 : 0)}:{used}");
            data.flags.Add($"{Prefix}illness={illnessKey}");
        }

        void OnLoaded(SaveData data)
        {
            from = -1; to = -1; used = 0; approved = false; pendingNote = false; illnessKey = ""; note = null;
            if (data.flags == null) return;
            foreach (var f in data.flags)
            {
                if (f.StartsWith(Prefix + "illness=")) illnessKey = f.Substring((Prefix + "illness=").Length);
                else if (f.StartsWith(Prefix + "range="))
                {
                    var p = f.Substring((Prefix + "range=").Length).Split(':');
                    if (p.Length == 5)
                    {
                        int.TryParse(p[0], out from); int.TryParse(p[1], out to);
                        approved = p[2] == "1"; pendingNote = p[3] == "1"; int.TryParse(p[4], out used);
                    }
                }
            }
            repost = pendingNote;
        }

#if UNITY_EDITOR
        public void Configure(GameSession s, PhoneService p, SaveService sv) { session = s; phone = p; save = sv; }
#endif
    }
}
