using System.Collections.Generic;
using CampusRx.Core;
using CampusRx.Phone;
using CampusRx.Quests;
using UnityEngine;

namespace CampusRx.Errands
{
    /// <summary>
    /// 快递: every few days (<see cref="ParcelConfig"/>) a parcel arrives at the campus parcel station and the errand
    /// chat gets a pickup code. Picking it up at the station (<see cref="ParcelShelf"/>) opens it: snacks from home,
    /// a letter, a revision book for the weekly test... Unclaimed parcels get a reminder. Saved in SaveData.flags.
    /// </summary>
    public sealed class ParcelService : MonoBehaviour
    {
        const string NextFlag = "parcel.next=", WaitingFlag = "parcel.waiting=", CountFlag = "parcel.count=";

        [SerializeField] GameSession session;
        [SerializeField] ParcelConfig config;
        [SerializeField] SaveService save;
        [SerializeField] PhoneService phone;
        [SerializeField] CampusRx.Exams.WeeklyTest weeklyTest;

        sealed class Waiting { public string contentId; public int day; public int code; public bool reminded; }

        readonly List<Waiting> waiting = new List<Waiting>();
        int nextDay = -1;
        int picked;
        bool dirty;

        public int WaitingCount => waiting.Count;
        public int PickedTotal => picked;
        public ParcelConfig Config => config;

        public void Configure(GameSession session, ParcelConfig config, SaveService save, PhoneService phone, CampusRx.Exams.WeeklyTest weeklyTest)
        {
            this.session = session; this.config = config; this.save = save; this.phone = phone; this.weeklyTest = weeklyTest;
        }

        void OnEnable()
        {
            if (session != null && session.Clock != null)
            {
                session.Clock.MinuteChanged += OnMinute;
                session.Clock.Jumped += OnJumped;
            }
            if (save == null) return;
            save.Saving += OnSaving;
            save.Loaded += OnLoaded;
        }

        void OnDisable()
        {
            if (session != null && session.Clock != null)
            {
                session.Clock.MinuteChanged -= OnMinute;
                session.Clock.Jumped -= OnJumped;
            }
            if (save == null) return;
            save.Saving -= OnSaving;
            save.Loaded -= OnLoaded;
        }

        // Evaluated a frame later: loading a save jumps the clock before the saved flags arrive.
        void OnMinute(GameTime now) => dirty = true;
        void OnJumped(GameTime from, GameTime to) => dirty = true;

        void LateUpdate()
        {
            if (!dirty || session == null || session.Clock == null || config == null) return;
            dirty = false;
            var now = session.Clock.Now;
            if (nextDay < 0) nextDay = Mathf.Max(config.firstDay, now.Day);
            if (now.Day > nextDay || (now.Day == nextDay && now.Hour >= config.notifyHour))
            {
                Arrive(now.Day);
                nextDay = now.Day + Random.Range(config.everyDays.x, config.everyDays.y + 1);
            }
            foreach (var w in waiting)
                if (!w.reminded && now.Day - w.day >= config.reminderAfterDays && now.Hour >= config.notifyHour)
                {
                    w.reminded = true;
                    phone?.Post(PhoneThreads.Errand, "phone.sender.parcel", "parcel.reminder", new object[] { CodeText(w.code) });
                }
        }

        void Arrive(int day)
        {
            if (waiting.Count >= config.maxWaiting) return;
            var content = Pick();
            if (content == null) return;
            var w = new Waiting { contentId = content.id, day = day, code = Random.Range(1, 4) * 10000 + Random.Range(1, 7) * 1000 + Random.Range(0, 1000) };
            waiting.Add(w);
            phone?.Post(PhoneThreads.Errand, "phone.sender.parcel", "parcel.arrived", new object[] { CodeText(w.code), config.openHour, config.closeHour });
        }

        ParcelContent Pick()
        {
            float total = 0f;
            foreach (var c in config.contents) if (c != null) total += c.weight;
            if (total <= 0f) return null;
            float r = Random.value * total;
            foreach (var c in config.contents)
            {
                if (c == null) continue;
                r -= c.weight;
                if (r <= 0f) return c;
            }
            return config.contents[config.contents.Length - 1];
        }

        static string CodeText(int code) => $"{code / 10000}-{code / 1000 % 10}-{code % 1000:000}";

        ParcelContent Find(string id)
        {
            foreach (var c in config.contents) if (c != null && c.id == id) return c;
            return null;
        }

        /// <summary>At the station: collect and open every waiting parcel. Returns how many.</summary>
        public int PickUpAll()
        {
            if (session == null || config == null) return 0;
            if (waiting.Count == 0) { session.Toast("parcel.none"); return 0; }
            if (!config.IsOpenAt(session.Clock.Now.MinuteOfDay)) { session.Toast("parcel.closed", config.openHour, config.closeHour); return 0; }
            int n = waiting.Count;
            foreach (var w in waiting)
            {
                var c = Find(w.contentId);
                picked++;
                QuestEvents.Raise("parcel.pickup");
                if (c == null) continue;
                session.ModifyStats(energy: c.energy, mood: c.mood, money: c.money);
                if (c.testHints > 0 && weeklyTest != null) weeklyTest.AddBonusHints(c.testHints);
                if (!string.IsNullOrEmpty(c.openedKey)) session.Toast(c.openedKey, CodeText(w.code));
            }
            waiting.Clear();
            return n;
        }

        void OnSaving(SaveData data)
        {
            data.flags.RemoveAll(f => f.StartsWith("parcel."));
            data.flags.Add(NextFlag + nextDay);
            data.flags.Add(CountFlag + picked);
            foreach (var w in waiting)
                data.flags.Add($"{WaitingFlag}{w.contentId}:{w.day}:{w.code}:{(w.reminded ? 1 : 0)}");
        }

        void OnLoaded(SaveData data)
        {
            waiting.Clear(); nextDay = -1; picked = 0;
            if (data.flags == null) return;
            foreach (var f in data.flags)
            {
                if (f.StartsWith(NextFlag)) int.TryParse(f.Substring(NextFlag.Length), out nextDay);
                else if (f.StartsWith(CountFlag)) int.TryParse(f.Substring(CountFlag.Length), out picked);
                else if (f.StartsWith(WaitingFlag))
                {
                    var p = f.Substring(WaitingFlag.Length).Split(':');
                    if (p.Length != 4) continue;
                    var w = new Waiting { contentId = p[0] };
                    int.TryParse(p[1], out w.day); int.TryParse(p[2], out w.code);
                    w.reminded = p[3] == "1";
                    waiting.Add(w);
                }
            }
        }

        /// <summary>Tests: clear state and make a parcel with <paramref name="contentId"/> arrive now.</summary>
        public void DebugArrive(string contentId)
        {
            var c = Find(contentId);
            if (c == null || session == null) return;
            var w = new Waiting { contentId = c.id, day = session.Clock.Now.Day, code = 21042 };
            waiting.Add(w);
            phone?.Post(PhoneThreads.Errand, "phone.sender.parcel", "parcel.arrived", new object[] { CodeText(w.code), config.openHour, config.closeHour });
        }

        public void DebugReset() { waiting.Clear(); nextDay = int.MaxValue / 2; }
    }
}
