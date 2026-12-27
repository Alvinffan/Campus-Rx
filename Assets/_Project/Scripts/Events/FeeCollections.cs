using System.Collections.Generic;
using CampusRx.Core;
using CampusRx.Exams;
using CampusRx.Phone;
using CampusRx.Quests;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>
    /// 交材料费 / 宿舍电费 — the small bills of dorm life, paid from a reply in the phone chat.
    /// Materials: early each semester the monitor collects the lab fee in the class chat (转给班长 / 这两天手头紧); unpaid,
    /// they remind every couple of days, then the counselor asks — kindly — whether you are short of money, and waives
    /// the fee if you really are. Electricity: every ~10 days the eldest roommate says the meter is low and asks for your
    /// share; if you can't pay they cover you, but ignore it and the meter runs out: the room lights go off and mood
    /// drops each day until you pay. Saved as SaveData.flags "fees.*"; world events fee.material.* / fee.power.*.
    /// </summary>
    public sealed class FeeCollections : MonoBehaviour
    {
        const string Prefix = "fees.";
        const string MonitorKey = "phone.sender.monitor", CounselorKey = "phone.sender.counselor", RoommateKey = "phone.sender.roommate1";

        [SerializeField] GameSession session;
        [SerializeField] FeeConfig config;
        [SerializeField] PhoneService phone;
        [SerializeField] SaveService save;
        [SerializeField] FinalExamService finals;
        [Tooltip("The player's room lights, switched off while the meter is empty.")]
        [SerializeField] Light[] roomLights;

        // materials
        int matAskedSemester, matReminders, matNextRemind = -1, matPaid;
        bool matOwed, matCounselorAsked;
        // electricity
        int elecNext = -1, elecSince, elecNextNag = -1, elecPaid, elecCutDay = -1;
        bool elecOwed, elecCovered, elecCut;
        int lastCheckedMinute = -1;
        bool loadedOwed;

        readonly List<PhoneMessage> matMessages = new List<PhoneMessage>(), elecMessages = new List<PhoneMessage>();

        public bool MaterialOwed => matOwed;
        public bool PowerOwed => elecOwed;
        public bool PowerCut => elecCut;
        public int MaterialPaidCount => matPaid;

        int Semester => finals != null ? finals.Semester : 1 + Day / 28;
        int SemesterStartDay => finals != null ? (finals.SemesterStartWeek - 1) * 7 : (Semester - 1) * 28;
        int Day => session.Clock.Now.Day;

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
            if (session == null || session.Clock == null || config == null || phone == null || session.Stats == null) return;
            var now = session.Clock.Now;
            int stamp = now.Day * 1440 + now.MinuteOfDay;
            if (stamp == lastCheckedMinute) return;
            lastCheckedMinute = stamp;
            if (elecNext < 0) elecNext = config.firstElectricityDay;
            if (loadedOwed) { loadedOwed = false; RepostAfterLoad(); }

            // Materials: once per semester, from its fee day on (a semester that started late still gets asked).
            int feeDay = SemesterStartDay + config.materialSemesterDay;
            if (Semester > matAskedSemester && !matOwed && (now.Day > feeDay || (now.Day == feeDay && now.MinuteOfDay >= config.materialAt.Minutes)))
                AskMaterial();
            if (matOwed && matNextRemind >= 0 && (now.Day > matNextRemind || (now.Day == matNextRemind && now.MinuteOfDay >= config.materialAt.Minutes)))
                RemindMaterial();

            // Electricity.
            if (!elecOwed && (now.Day > elecNext || (now.Day == elecNext && now.MinuteOfDay >= config.electricityAt.Minutes)))
                AskPower();
            if (elecOwed && !elecCut && !elecCovered && now.Day - elecSince >= config.cutAfterDays && now.MinuteOfDay >= config.electricityAt.Minutes)
                CutPower();
            if (elecOwed && elecNextNag >= 0 && (now.Day > elecNextNag || (now.Day == elecNextNag && now.MinuteOfDay >= config.electricityAt.Minutes)))
                NagPower();
            if (elecCut && elecCutDay != now.Day) { elecCutDay = now.Day; session.ModifyStats(mood: config.moodPerDayCut); }
        }

        // ---------------- materials ----------------

        /// <summary>The monitor asks for this semester's materials fee (also the playtest hook).</summary>
        public void AskMaterial()
        {
            matAskedSemester = Semester;
            matOwed = true; matReminders = 0; matCounselorAsked = false;
            matNextRemind = Day + config.materialRemindEveryDays;
            PostMaterial(PhoneThreads.Class, MonitorKey, "fees.material.ask", withDefer: true);
        }

        void RemindMaterial()
        {
            matReminders++;
            matNextRemind = Day + config.materialRemindEveryDays;
            if (matReminders >= config.counselorAfterReminders && !matCounselorAsked)
            {
                matCounselorAsked = true;
                QuestEvents.Raise("fee.material.late");
                PostCounselor();
            }
            else PostMaterial(PhoneThreads.Class, MonitorKey, "fees.material.remind", withDefer: true);
        }

        void PostMaterial(string thread, string sender, string textKey, bool withDefer)
        {
            var replies = new List<PhoneReply> { new PhoneReply("fees.material.pay", PayMaterial, config.materialAmount) };
            if (withDefer) replies.Add(new PhoneReply("fees.material.defer", DeferMaterial));
            matMessages.Add(phone.Post(thread, sender, textKey, new object[] { config.materialAmount }, replies.ToArray()));
        }

        void PostCounselor()
        {
            matMessages.Add(phone.Post(PhoneThreads.Counselor, CounselorKey, "fees.material.counselor", new object[] { config.materialAmount },
                new[] { new PhoneReply("fees.material.pay_now", PayMaterial, config.materialAmount), new PhoneReply("fees.material.hardship", Hardship) }));
        }

        void PayMaterial()
        {
            if (!matOwed) return;
            ExpireAll(matMessages);
            if (session.Stats.money < config.materialAmount)
            {
                matNextRemind = Day + config.materialDeferDays;
                phone.Post(PhoneThreads.Class, MonitorKey, "fees.material.short");
                return;
            }
            matOwed = false; matPaid++; matNextRemind = -1;
            session.ModifyStats(money: -config.materialAmount);
            session.Toast("fees.paid", config.materialAmount);
            phone.Post(PhoneThreads.Class, MonitorKey, "fees.material.thanks");
            QuestEvents.Raise("fee.material.paid");
        }

        void DeferMaterial()
        {
            ExpireAll(matMessages);
            matNextRemind = Day + config.materialDeferDays;
            phone.Post(PhoneThreads.Class, MonitorKey, "fees.material.deferred");
        }

        void Hardship()
        {
            ExpireAll(matMessages);
            if (session.Stats.money < config.waiveBelowMoney)
            {
                matOwed = false; matNextRemind = -1;
                phone.Post(PhoneThreads.Counselor, CounselorKey, "fees.material.waived");
                session.ModifyStats(mood: 3f);
                QuestEvents.Raise("fee.material.waived");
            }
            else
            {
                matNextRemind = Day + config.materialDeferDays;
                phone.Post(PhoneThreads.Counselor, CounselorKey, "fees.material.not_waived");
            }
        }

        // ---------------- electricity ----------------

        /// <summary>The roommate says the meter is low and asks for your share (also the playtest hook).</summary>
        public void AskPower()
        {
            elecOwed = true; elecCovered = false; elecSince = Day; elecNextNag = -1;
            elecNext = Day + config.electricityEveryDays;
            int kwh = Random.Range(config.kwhLeft.x, config.kwhLeft.y + 1);
            int variant = elecPaid % Mathf.Max(1, config.electricityVariants) + 1;
            PostPower($"fees.power.ask.{variant}", new object[] { kwh, config.electricityShare });
        }

        void PostPower(string textKey, object[] args)
        {
            elecMessages.Add(phone.Post(PhoneThreads.Dorm, RoommateKey, textKey, args,
                new[] { new PhoneReply("fees.power.pay", PayPower, config.electricityShare), new PhoneReply("fees.power.later", PowerLater) }));
        }

        /// <summary>The meter runs out (also the playtest hook).</summary>
        public void CutPower()
        {
            if (!elecOwed) return;
            ExpireAll(elecMessages);
            elecCut = true; elecCutDay = Day;
            session.ModifyStats(mood: config.moodPerDayCut);
            SetLights(false);
            elecNextNag = Day + 1;
            PostPower("fees.power.cut", new object[] { config.electricityShare });
            QuestEvents.Raise("fee.power.cut");
        }

        void NagPower()
        {
            ExpireAll(elecMessages);
            elecNextNag = Day + (elecCovered ? config.coveredRemindDays : 1);
            PostPower(elecCut ? "fees.power.still_dark" : "fees.power.remind", new object[] { config.electricityShare });
        }

        void PayPower()
        {
            if (!elecOwed) return;
            ExpireAll(elecMessages);
            if (session.Stats.money < config.electricityShare)
            {
                // the roommate covers you: no blackout, asked again in a few days
                elecCovered = true;
                elecNextNag = Day + config.coveredRemindDays;
                phone.Post(PhoneThreads.Dorm, RoommateKey, "fees.power.covered");
                if (elecCut) RestorePower();
                return;
            }
            bool wasCut = elecCut;
            elecOwed = false; elecCovered = false; elecNextNag = -1; elecPaid++;
            session.ModifyStats(money: -config.electricityShare);
            session.Toast("fees.paid", config.electricityShare);
            if (wasCut) RestorePower();
            phone.Post(PhoneThreads.Dorm, RoommateKey, wasCut ? "fees.power.thanks_restored" : "fees.power.thanks");
            QuestEvents.Raise("fee.power.paid");
        }

        void PowerLater()
        {
            ExpireAll(elecMessages);
            if (!elecCut) elecNextNag = Day + 1;
            phone.Post(PhoneThreads.Dorm, RoommateKey, elecCut ? "fees.power.later_dark" : "fees.power.later_ok");
        }

        void RestorePower()
        {
            elecCut = false; elecCutDay = -1;
            SetLights(true);
        }

        void SetLights(bool on)
        {
            if (roomLights == null) return;
            foreach (var l in roomLights) if (l != null) l.enabled = on;
        }

        void ExpireAll(List<PhoneMessage> list)
        {
            foreach (var m in list) phone.Expire(m);
            list.Clear();
        }

        /// <summary>Bills restored from a save have lost their reply buttons: post a fresh reminder with them.</summary>
        void RepostAfterLoad()
        {
            if (matOwed)
            {
                if (matCounselorAsked) PostCounselor();
                else PostMaterial(PhoneThreads.Class, MonitorKey, "fees.material.remind", withDefer: true);
            }
            if (elecOwed) PostPower(elecCut ? "fees.power.still_dark" : "fees.power.remind", new object[] { config.electricityShare });
            if (elecCut) SetLights(false);
        }

        // ---------------- save ----------------

        void OnSaving(SaveData data)
        {
            data.flags.RemoveAll(f => f.StartsWith(Prefix));
            void Add(string k, int v) => data.flags.Add(Prefix + k + "=" + v);
            Add("mat.sem", matAskedSemester); Add("mat.rem", matReminders); Add("mat.next", matNextRemind); Add("mat.paid", matPaid);
            Add("mat.owed", matOwed ? 1 : 0); Add("mat.counselor", matCounselorAsked ? 1 : 0);
            Add("elec.next", elecNext); Add("elec.since", elecSince); Add("elec.nag", elecNextNag); Add("elec.paid", elecPaid);
            Add("elec.cutday", elecCutDay); Add("elec.owed", elecOwed ? 1 : 0); Add("elec.covered", elecCovered ? 1 : 0); Add("elec.cut", elecCut ? 1 : 0);
        }

        void OnLoaded(SaveData data)
        {
            matAskedSemester = 0; matReminders = 0; matNextRemind = -1; matPaid = 0; matOwed = false; matCounselorAsked = false;
            elecNext = -1; elecSince = 0; elecNextNag = -1; elecPaid = 0; elecCutDay = -1; elecOwed = false; elecCovered = false;
            if (elecCut) SetLights(true);
            elecCut = false;
            matMessages.Clear(); elecMessages.Clear();
            lastCheckedMinute = -1;
            if (data.flags != null)
                foreach (var f in data.flags)
                {
                    if (!f.StartsWith(Prefix)) continue;
                    int eq = f.LastIndexOf('=');
                    if (eq < 0 || !int.TryParse(f.Substring(eq + 1), out int v)) continue;
                    switch (f.Substring(Prefix.Length, eq - Prefix.Length))
                    {
                        case "mat.sem": matAskedSemester = v; break;
                        case "mat.rem": matReminders = v; break;
                        case "mat.next": matNextRemind = v; break;
                        case "mat.paid": matPaid = v; break;
                        case "mat.owed": matOwed = v != 0; break;
                        case "mat.counselor": matCounselorAsked = v != 0; break;
                        case "elec.next": elecNext = v; break;
                        case "elec.since": elecSince = v; break;
                        case "elec.nag": elecNextNag = v; break;
                        case "elec.paid": elecPaid = v; break;
                        case "elec.cutday": elecCutDay = v; break;
                        case "elec.owed": elecOwed = v != 0; break;
                        case "elec.covered": elecCovered = v != 0; break;
                        case "elec.cut": elecCut = v != 0; break;
                    }
                }
            loadedOwed = matOwed || elecOwed;
        }

#if UNITY_EDITOR
        public void Configure(GameSession s, FeeConfig c, PhoneService p, SaveService sv, FinalExamService f, Light[] lights)
        {
            session = s; config = c; phone = p; save = sv; finals = f; roomLights = lights;
        }
#endif
    }
}
