using System.Collections;
using System.Collections.Generic;
using CampusRx.Core;
using CampusRx.Interactions;
using CampusRx.Quests;
using UnityEngine;

namespace CampusRx.Health
{
    /// <summary>One clinic visit's bill: itemised lines, then insurance and the school's subsidy, then what you pay.</summary>
    public sealed class ClinicBill
    {
        public readonly List<ClinicBillItem> lines = new List<ClinicBillItem>();
        public string illnessKey, doctorKey;
        public bool emergency;
        public GameTime time;
        public float total, insurance, subsidy;
        public int personal;
        /// <summary>病假条: days of leave written (0 = none) and the first / last day it covers.</summary>
        public int leaveDays, leaveFrom, leaveTo;
    }

    /// <summary>
    /// 校医院 registration window (综合门诊楼 south door): if you are ill, a doctor sees you (visitMinutes pass), you are
    /// cured and a <see cref="ClinicBillView"/> shows the bill — the full price, what 医保统筹 and the school's 学生医疗补助
    /// cover, and the few yuan you pay. Outside opening hours it is 急诊 (higher 挂号费). Well? The nurse sends you home.
    /// </summary>
    public sealed class ClinicDesk : ScriptedInteractable
    {
        [SerializeField] SicknessService sickness;
        [SerializeField] SicknessConfig config;
        [SerializeField] ClinicBillView billView;
        [SerializeField] SickLeave sickLeave;

        ClinicBill pending;

        /// <summary>The last bill (tests).</summary>
        public ClinicBill LastBill { get; private set; }

        public override string PromptKey => "interact.clinic";

        public override void Interact(GameSession session)
        {
            if (!CanStart(session) || config == null || sickness == null) return;
            if (!sickness.IsIll)
            {
                session.Toast("health.healthy");
                return;
            }
            pending = null;
            RunScripted(session);
            StartCoroutine(ShowBillWhenDone(session));
        }

        protected override void ApplyScripted(GameSession session)
        {
            var ill = sickness.Current;
            if (ill == null) return;
            var now = session.Clock.Now;
            var bill = new ClinicBill
            {
                illnessKey = ill.nameKey, doctorKey = ill.doctorKey, emergency = !config.IsOpenAt(now.MinuteOfDay), time = now,
            };
            bill.lines.Add(new ClinicBillItem(bill.emergency ? "health.bill.emergency_fee" : "health.bill.registration",
                bill.emergency ? config.emergencyFee : config.registrationFee));
            if (ill.bill != null) bill.lines.AddRange(ill.bill);
            foreach (var l in bill.lines) bill.total += l.price;
            bill.total = Round2(bill.total);
            bill.insurance = Round2(bill.total * config.insuranceRate);
            float rest = bill.total - bill.insurance;
            // You pay a whole number of yuan; the subsidy takes the rest (so the receipt adds up exactly).
            bill.personal = Mathf.Max(1, Mathf.RoundToInt(rest * (1f - config.subsidyRate)));
            bill.subsidy = Round2(Mathf.Max(0f, rest - bill.personal));

            bill.leaveDays = ill.sickLeaveDays;
            bill.leaveFrom = now.Day;
            bill.leaveTo = now.Day + Mathf.Max(0, ill.sickLeaveDays - 1);
            JumpClockWithoutDrain(session, now.AddMinutes(config.visitMinutes));
            sickness.Cure();
            session.ModifyStats(money: -bill.personal, mood: config.moodAfterVisit);
            QuestEvents.Raise("clinic.visit");
            if (sickLeave != null && bill.leaveDays > 0) sickLeave.Issue(bill.illnessKey, bill.leaveFrom, bill.leaveTo);
            LastBill = bill;
            pending = bill;
        }

        IEnumerator ShowBillWhenDone(GameSession session)
        {
            while (pending == null || session.IsBusy) yield return null;
            var bill = pending;
            pending = null;
            if (billView != null) billView.Show(bill);
            else session.Toast("health.paid", bill.personal);
        }

        static float Round2(float v) => Mathf.Round(v * 100f) / 100f;

#if UNITY_EDITOR
        public void ConfigureClinic(SicknessService s, SicknessConfig c, ClinicBillView v) { sickness = s; config = c; billView = v; }
#endif
    }
}
