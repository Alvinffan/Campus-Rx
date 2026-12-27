using System.Collections.Generic;
using CampusRx.Core;
using CampusRx.Phone;
using CampusRx.Quests;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>
    /// 家里转账: every "month" (<see cref="FamilyTransferConfig.allowanceEveryDays"/>) Mum sends the living allowance in
    /// the family chat — 「这个月的生活费转你了，记得按时吃饭」 — and once or twice a semester a small payday treat
    /// (「今天妈妈发工资了，给你转 20，买杯奶茶」). The money arrives when you open the chat and pick 收款. A transfer still
    /// waiting after a save/load is re-sent as a reminder; one ignored for days is put straight on your card.
    /// Saved as SaveData.flags "family.*"; world events family.allowance / family.treat.
    /// </summary>
    public sealed class FamilyTransfers : MonoBehaviour
    {
        const string Prefix = "family.";

        [SerializeField] GameSession session;
        [SerializeField] FamilyTransferConfig config;
        [SerializeField] PhoneService phone;
        [SerializeField] SaveService save;

        sealed class Pending
        {
            public int amount, day;
            public bool treat;
            public PhoneMessage msg;
        }

        readonly List<Pending> pending = new List<Pending>();
        int nextAllowanceDay = -1, allowances, treats, treatBlock = -1, lastMoneyDay = -999, treatCheckedDay = -1;
        bool loadedPending;

        public int Allowances => allowances;
        public int PendingCount => pending.Count;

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
            if (nextAllowanceDay < 0) nextAllowanceDay = config.firstAllowanceDay;
            if (loadedPending) { loadedPending = false; Remind(); }

            if (now.Day > nextAllowanceDay || (now.Day == nextAllowanceDay && now.MinuteOfDay >= config.allowanceAt.Minutes))
            {
                SendAllowance(now.Day);
                // after a long clock jump only one allowance is sent; the next one follows the usual rhythm
                while (nextAllowanceDay <= now.Day) nextAllowanceDay += config.allowanceEveryDays;
            }

            if (now.Day != treatCheckedDay && now.MinuteOfDay >= config.treatAt.Minutes)
            {
                treatCheckedDay = now.Day;
                int block = now.Day / Mathf.Max(1, config.semesterDays);
                if (block != treatBlock) { treatBlock = block; treats = 0; }
                if (treats < config.treatsPerSemester && now.Day - lastMoneyDay >= config.treatMinGapDays
                    && Random.value < config.treatChancePerDay)
                    SendTreat(now.Day);
            }

            for (int i = pending.Count - 1; i >= 0; i--)
                if (now.Day - pending[i].day >= config.refundAfterDays) CreditIgnored(pending[i]);
        }

        /// <summary>Send this month's allowance now (also the playtest hook).</summary>
        public void SendAllowance(int day)
        {
            int variant = allowances % Mathf.Max(1, config.allowanceVariants) + 1;
            allowances++;
            Send(config.allowanceAmount, false, $"family.allowance.{variant}", day);
            QuestEvents.Raise("family.allowance");
        }

        /// <summary>Send a payday treat now (also the playtest hook).</summary>
        public void SendTreat(int day)
        {
            treats++;
            Send(config.treatAmount, true, $"family.treat.{Random.Range(1, Mathf.Max(1, config.treatVariants) + 1)}", day);
            QuestEvents.Raise("family.treat");
        }

        void Send(int amount, bool treat, string textKey, int day)
        {
            lastMoneyDay = day;
            var p = new Pending { amount = amount, day = day, treat = treat };
            Post(p, textKey);
            pending.Add(p);
        }

        void Post(Pending p, string textKey)
        {
            p.msg = phone.Post(PhoneThreads.Family, config.senderKey, textKey, new object[] { p.amount },
                new[] { new PhoneReply(p.treat ? "family.accept_treat" : "family.accept", () => Accept(p)) });
        }

        void Accept(Pending p)
        {
            if (!pending.Remove(p)) return;
            session.ModifyStats(money: p.amount, mood: config.moodOnAccept);
            session.Toast("family.received", p.amount);
        }

        void CreditIgnored(Pending p)
        {
            pending.Remove(p);
            phone.Expire(p.msg);
            phone.Post(PhoneThreads.Family, config.senderKey, "family.auto_credit", new object[] { p.amount });
            session.ModifyStats(money: p.amount, notify: false);
        }

        /// <summary>Transfers restored from a save have lost their reply buttons: Mum reminds you, with a fresh 收款.</summary>
        void Remind()
        {
            foreach (var p in pending) Post(p, "family.reminder");
        }

        void OnSaving(SaveData data)
        {
            data.flags.RemoveAll(f => f.StartsWith(Prefix));
            data.flags.Add(Prefix + "next=" + nextAllowanceDay);
            data.flags.Add(Prefix + "allowances=" + allowances);
            data.flags.Add(Prefix + "treats=" + treats);
            data.flags.Add(Prefix + "treatblock=" + treatBlock);
            data.flags.Add(Prefix + "lastmoney=" + lastMoneyDay);
            data.flags.Add(Prefix + "checked=" + treatCheckedDay);
            foreach (var p in pending) data.flags.Add($"{Prefix}pending.{(p.treat ? "t" : "a")}.{p.day}={p.amount}");
        }

        void OnLoaded(SaveData data)
        {
            nextAllowanceDay = -1; allowances = 0; treats = 0; treatBlock = -1; lastMoneyDay = -999; treatCheckedDay = -1;
            pending.Clear();
            if (data.flags == null) return;
            foreach (var f in data.flags)
            {
                if (!f.StartsWith(Prefix)) continue;
                int eq = f.LastIndexOf('=');
                if (eq < 0 || !int.TryParse(f.Substring(eq + 1), out int v)) continue;
                string key = f.Substring(Prefix.Length, eq - Prefix.Length);
                switch (key)
                {
                    case "next": nextAllowanceDay = v; break;
                    case "allowances": allowances = v; break;
                    case "treats": treats = v; break;
                    case "treatblock": treatBlock = v; break;
                    case "lastmoney": lastMoneyDay = v; break;
                    case "checked": treatCheckedDay = v; break;
                    default:
                        if (key.StartsWith("pending."))
                        {
                            var parts = key.Split('.');
                            if (parts.Length == 3 && int.TryParse(parts[2], out int day))
                                pending.Add(new Pending { amount = v, day = day, treat = parts[1] == "t" });
                        }
                        break;
                }
            }
            loadedPending = pending.Count > 0;
        }

#if UNITY_EDITOR
        public void Configure(GameSession s, FamilyTransferConfig c, PhoneService p, SaveService sv)
        {
            session = s; config = c; phone = p; save = sv;
        }
#endif
    }
}
