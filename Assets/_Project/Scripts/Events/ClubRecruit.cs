using System.Collections;
using System.Collections.Generic;
using CampusRx.Core;
using CampusRx.Exams;
using CampusRx.Interactions;
using CampusRx.Phone;
using CampusRx.Quests;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>
    /// 社团招新 · 百团大战: on a Sunday early in each autumn semester eight club booths line the square outside 二食堂
    /// (<see cref="RecruitBooth"/>): the first E gets the pitch and a flyer (and a sweet), the second joins. The music and
    /// dubbing clubs are the club stage's (<see cref="ClubStage.JoinClub"/>); every other club you join posts a weekly
    /// activity in the 社团 chat at <see cref="ClubRecruitConfig.inviteAt"/> on its day — reply 去 and at
    /// <see cref="ClubRecruitConfig.activityAt"/> (when free) the screen fades, time passes and mood rises.
    /// Saved as flags "recruit.*"; world events recruit.flyer, club.&lt;id&gt;.join, club.activity, club.&lt;id&gt;.activity.
    /// </summary>
    public sealed class ClubRecruit : MonoBehaviour
    {
        const string Prefix = "recruit.";

        [SerializeField] GameSession session;
        [SerializeField] ClubRecruitConfig config;
        [SerializeField] PhoneService phone;
        [SerializeField] SaveService save;
        [SerializeField] FinalExamService semester;
        [SerializeField] InteractionBalance balance;
        [Tooltip("Booth dressing (shown only during the fair).")]
        [SerializeField] GameObject props;

        readonly HashSet<string> joined = new HashSet<string>();
        readonly HashSet<string> flyers = new HashSet<string>();
        readonly Dictionary<string, int> goingDay = new Dictionary<string, int>();
        readonly Dictionary<string, int> invitedDay = new Dictionary<string, int>();
        int announcedSem = -1, activityDoneDay = -1;
        bool running;

        public ClubRecruitConfig Config => config;
        int StartWeek => semester != null ? semester.SemesterStartWeek : 1;
        int Sem => semester != null ? semester.Semester : 1;
        public bool ThisSemester => config != null && Sem % 2 == config.semesterParity;
        public int FairDay => (StartWeek + config.weekOfSemester - 2) * 7 + (int)config.day;
        public int FlyerCount => flyers.Count;
        public bool ActivityRunning => running;

        public bool IsOn
        {
            get
            {
                if (session == null || session.Clock == null || config == null || !ThisSemester) return false;
                var now = session.Clock.Now;
                return now.Day == FairDay && now.MinuteOfDay >= config.start.Minutes && now.MinuteOfDay < config.end.Minutes;
            }
        }

        public bool IsJoined(string id)
        {
            var c = config != null ? config.Find(id) : null;
            if (c != null && c.stageClub) return ClubStage.IsClubJoined(id);
            return joined.Contains(id);
        }

        public bool HasFlyer(string id) => flyers.Contains(id);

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
            if (session == null || session.Clock == null || config == null) return;
            bool on = IsOn;
            if (props != null && props.activeSelf != on) props.SetActive(on);
            var now = session.Clock.Now;
            if (phone == null) return;

            // The evening before: the monitor mentions the fair.
            if (ThisSemester && announcedSem != Sem && now.Day == FairDay - 1 && now.MinuteOfDay >= config.announceAt.Minutes)
            {
                announcedSem = Sem;
                phone.Post(PhoneThreads.Class, "phone.sender.monitor", "recruit.announce", new object[] { config.start.ToString(), config.end.ToString() });
            }

            if (config.clubs == null || running) return;
            foreach (var c in config.clubs)
            {
                if (c == null || c.stageClub || !joined.Contains(c.id) || now.Weekday != c.activityDay) continue;
                // Invite.
                if (now.MinuteOfDay >= config.inviteAt.Minutes && now.MinuteOfDay < config.activityAt.Minutes + config.lateMinutes
                    && (!invitedDay.TryGetValue(c.id, out var inv) || inv != now.Day))
                {
                    invitedDay[c.id] = now.Day;
                    Invite(c, now);
                }
                // The activity itself.
                if (goingDay.TryGetValue(c.id, out var g) && g == now.Day && activityDoneDay != now.Day)
                {
                    int m = now.MinuteOfDay;
                    if (m >= config.activityAt.Minutes && m <= config.activityAt.Minutes + config.lateMinutes)
                    {
                        if (!session.IsBusy && !session.UiOpen) StartCoroutine(Activity(c, Variant(c, now)));
                        return;
                    }
                    if (m > config.activityAt.Minutes + config.lateMinutes)
                    {
                        goingDay.Remove(c.id);
                        phone.Post(PhoneThreads.Club, "club." + c.id + ".name", "recruit.missed");
                    }
                }
            }
        }

        int Variant(ClubRecruitConfig.Club c, GameTime now) => Mathf.Abs(now.Week + c.id.Length) % Mathf.Max(1, config.activityVariants);

        void Invite(ClubRecruitConfig.Club c, GameTime now)
        {
            int v = Variant(c, now);
            string id = c.id;
            int day = now.Day;
            phone.Post(PhoneThreads.Club, "club." + id + ".name", $"club.{id}.act.{v}.invite", new object[] { config.activityAt.ToString() },
                new[]
                {
                    new PhoneReply("recruit.reply_go", () => { goingDay[id] = day; }),
                    new PhoneReply("recruit.reply_skip", () => { goingDay.Remove(id); }),
                });
        }

        IEnumerator Activity(ClubRecruitConfig.Club c, int variant)
        {
            running = true;
            var now = session.Clock.Now;
            activityDoneDay = now.Day;
            goingDay.Remove(c.id);
            bool wasPaused = session.Clock.Paused;
            session.SetBusy(true);
            session.Clock.Paused = true;
            yield return new WaitForSecondsRealtime(balance != null ? balance.blackoutSeconds : 0.6f);
            bool prev = session.SuppressTimeDrain;
            session.SuppressTimeDrain = true;
            try { session.Clock.JumpTo(now.AddMinutes(config.activityMinutes)); }
            finally { session.SuppressTimeDrain = prev; }
            session.ModifyStats(mood: config.activityMood, energy: config.activityEnergy);
            QuestEvents.Raise("club.activity");
            QuestEvents.Raise("club." + c.id + ".activity");
            yield return new WaitForSecondsRealtime(balance != null ? balance.settleSeconds : 0.4f);
            session.Clock.Paused = wasPaused;
            session.SetBusy(false);
            session.Toast($"club.{c.id}.act.{variant}.done");
            running = false;
        }

        /// <summary>A booth's E: the pitch + flyer first, then joining.</summary>
        public void Visit(string id)
        {
            var c = config != null ? config.Find(id) : null;
            if (c == null || session == null) return;
            if (IsJoined(id)) { session.Toast("recruit.already", Loc.Get("club." + id + ".name")); return; }
            if (!flyers.Contains(id))
            {
                flyers.Add(id);
                session.ModifyStats(mood: config.flyerMood, notify: false);
                session.Toast("club." + id + ".pitch");
                QuestEvents.Raise("recruit.flyer");
                return;
            }
            if (c.stageClub) ClubStage.JoinClub(id);
            else joined.Add(id);
            session.ModifyStats(mood: config.joinMood);
            session.Toast("recruit.joined", Loc.Get("club." + id + ".name"));
            CampusRx.Audio.EventSfx.Play(CampusRx.Audio.EventSfx.Kind.Applause, 0.45f);
            QuestEvents.Raise("club." + id + ".join");
            QuestEvents.Raise("recruit.join");
            if (!c.stageClub && phone != null)
                phone.Post(PhoneThreads.Club, "club." + id + ".name", "club." + id + ".welcome",
                    new object[] { Loc.Get("weekday." + (int)c.activityDay), config.activityAt.ToString() });
            else if (phone != null)
                phone.Post(PhoneThreads.Club, "club." + id + ".name", "recruit.welcome_stage");
        }

        /// <summary>Tests: answer this week's invite as if replying 去 (true if one was pending).</summary>
        public bool DebugGoing(string id) => goingDay.ContainsKey(id);

        void OnSaving(SaveData data)
        {
            data.flags.RemoveAll(f => f.StartsWith(Prefix));
            data.flags.Add($"{Prefix}joined={string.Join(",", joined)}");
            data.flags.Add($"{Prefix}flyers={string.Join(",", flyers)}");
            data.flags.Add($"{Prefix}ann={announcedSem}");
        }

        void OnLoaded(SaveData data)
        {
            joined.Clear(); flyers.Clear(); goingDay.Clear(); invitedDay.Clear();
            announcedSem = -1; activityDoneDay = -1;
            foreach (var f in data.flags)
            {
                if (!f.StartsWith(Prefix)) continue;
                int eq = f.IndexOf('=');
                if (eq < 0) continue;
                string k = f.Substring(Prefix.Length, eq - Prefix.Length), v = f.Substring(eq + 1);
                if (k == "joined") { foreach (var s in v.Split(',')) if (s.Length > 0) joined.Add(s); }
                else if (k == "flyers") { foreach (var s in v.Split(',')) if (s.Length > 0) flyers.Add(s); }
                else if (k == "ann" && int.TryParse(v, out var a)) announcedSem = a;
            }
        }

#if UNITY_EDITOR
        public void Configure(GameSession s, ClubRecruitConfig c, PhoneService p, SaveService sv, FinalExamService sem, InteractionBalance b, GameObject booths)
        { session = s; config = c; phone = p; save = sv; semester = sem; balance = b; props = booths; }
#endif
    }
}
