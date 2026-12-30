using System;
using CampusRx.Core;
using CampusRx.Player;
using UnityEngine;

namespace CampusRx.NPC
{
    /// <summary>
    /// Press E near a student: they stop, turn to the player and say a line that fits what they're doing
    /// (DESIGN.md: 交互与对话). Small mood gain, limited per NPC per in-game day. Added by <see cref="NpcSpawner"/>.
    /// </summary>
    [RequireComponent(typeof(NpcAgent))]
    public sealed class NpcTalk : Interactable
    {
        [Tooltip("Debug: localization key of this student's name.")]
        [SerializeField] string nameKey;

        NpcAgent npc;
        NpcTalkConfig config;
        NpcLinePicker picker;
        NpcTalkBubble bubble;
        int talkDay = -1;
        int talksToday;
        CampusRx.Social.ReputationService reputation;
        string circleId;

        public string CircleId => circleId;

        /// <summary>The campus circle this student belongs to (校园人缘): shown in the bubble, colours some lines.</summary>
        public void SetCircle(CampusRx.Social.ReputationService service, string circle)
        {
            reputation = service;
            circleId = circle;
        }

        public override string PromptKey => "interact.talk";
        public string NameKey => nameKey;
        public string DisplayName => Loc.Get(nameKey);

        public void Initialize(NpcAgent agent, NpcTalkConfig talkConfig, NpcLinePicker linePicker, NpcTalkBubble sharedBubble, string studentNameKey)
        {
            npc = agent;
            config = talkConfig;
            picker = linePicker;
            bubble = sharedBubble;
            nameKey = studentNameKey;
        }

        public override bool IsAvailable(GameSession session) => npc != null && config != null && !npc.IsHidden;

        public override void Interact(GameSession session)
        {
            if (npc == null || config == null || picker == null)
                return;
            int day = session.Clock != null ? session.Clock.Now.Day : 0;
            if (day != talkDay)
            {
                talkDay = day;
                talksToday = 0;
            }
            bool rewarded = talksToday < config.rewardedTalksPerNpcPerDay;
            var context = ChooseContext(session, rewarded, talksToday == 0);
            string lineKey = picker.Pick(context) ?? picker.Pick(NpcTalkContext.Greeting);
            if (context != NpcTalkContext.LimitReached && context != NpcTalkContext.PlayerTired && NpcTopics.Instance != null)
            {
                var topic = NpcTopics.Instance.Pick(); // 校园八卦 / this week's event / rain …
                if (topic != null) lineKey = topic;
            }
            bool friendly = false;
            var rep = reputation != null && !string.IsNullOrEmpty(circleId) ? reputation.Config : null;
            if (rep != null)
            {
                friendly = reputation.IsFriendly(circleId);
                bool cold = !friendly && reputation.IsCold(circleId);
                if ((friendly || cold) && context != NpcTalkContext.LimitReached && UnityEngine.Random.value < rep.npcStandingLineChance)
                    lineKey = $"rep.npc.{circleId}.{(friendly ? "friendly" : "cold")}.{UnityEngine.Random.Range(1, rep.npcLinesPerStanding + 1)}";
            }

            npc.PauseAndFace(session.Player, config.pauseSeconds, config.turnDegreesPerSecond);
            if (bubble != null && lineKey != null)
            {
                string text = rep != null
                    ? Loc.Get("rep.npc.bubble", Loc.Get(nameKey), Loc.Get(lineKey), Loc.Get("rep.group." + circleId))
                    : Loc.Get(config.bubbleFormatKey, Loc.Get(nameKey), Loc.Get(lineKey));
                bubble.Show(npc, text);
            }

            if (rewarded)
            {
                talksToday++;
                float mood = config.moodPerTalk + (friendly ? rep.npcFriendlyMood : 0f);
                if (!Mathf.Approximately(mood, 0f))
                    session.ModifyStats(mood: mood);
                if (!string.IsNullOrEmpty(circleId)) CampusRx.Quests.QuestEvents.Raise("npc.chat." + circleId);
            }
        }

        NpcTalkContext ChooseContext(GameSession session, bool rewarded, bool firstToday)
        {
            if (!rewarded && picker.HasLines(NpcTalkContext.LimitReached))
                return NpcTalkContext.LimitReached;

            var plan = npc.CurrentPlan;
            var stats = session.Stats;
            if (stats != null && stats.energy <= config.playerTiredEnergy && Roll(NpcTalkContext.PlayerTired))
                return NpcTalkContext.PlayerTired;
            if (config.IsLazy(npc.Routine) && IsSkippingClass(session, plan) && Roll(NpcTalkContext.LazySkipping))
                return NpcTalkContext.LazySkipping;

            if (session.Clock != null)
            {
                int minute = session.Clock.Now.MinuteOfDay;
                if (NpcTalkConfig.InRange(minute, config.lateNightStart, config.lateNightEnd) && Roll(NpcTalkContext.LateNight))
                    return NpcTalkContext.LateNight;
                if (NpcTalkConfig.InRange(minute, config.earlyMorningStart, config.earlyMorningEnd) && Roll(NpcTalkContext.EarlyMorning))
                    return NpcTalkContext.EarlyMorning;
            }

            if (firstToday ? Roll(NpcTalkContext.Greeting) : Roll(NpcTalkContext.Repeat))
                return firstToday ? NpcTalkContext.Greeting : NpcTalkContext.Repeat;

            var activity = Activity(plan);
            if (picker.HasLines(activity))
                return activity;
            return picker.HasLines(NpcTalkContext.HangingOut) ? NpcTalkContext.HangingOut : NpcTalkContext.Greeting;
        }

        NpcTalkContext Activity(in NpcPlan plan)
        {
            if (plan.InClass)
                return npc.IsTravelling ? NpcTalkContext.GoingToClass : NpcTalkContext.InClass;
            if (plan.IsLake)
                return NpcTalkContext.Lake;
            if (!string.IsNullOrEmpty(plan.PlaceId))
            {
                if (string.Equals(plan.PlaceId, npc.HomeDormId, StringComparison.Ordinal))
                    return NpcTalkContext.GoingHome;
                if (Contains(config.canteenPlaceIds, plan.PlaceId))
                    return NpcTalkContext.Eating;
                if (Contains(config.studyPlaceIds, plan.PlaceId))
                    return NpcTalkContext.Studying;
            }
            return NpcTalkContext.HangingOut;
        }

        /// <summary>The routine step says "attend class", a class is on (or about to be), but the NPC isn't going.</summary>
        bool IsSkippingClass(GameSession session, in NpcPlan plan)
        {
            var routine = npc.Routine;
            var schedule = session.Schedule;
            if (plan.InClass || routine == null || routine.steps == null || schedule == null || session.Clock == null)
                return false;
            int i = plan.StepIndex;
            if (i < 0 || i >= routine.steps.Length || routine.steps[i] == null || routine.steps[i].target != NpcTargetKind.AttendClass)
                return false;
            var now = session.Clock.Now;
            return schedule.TryGetCurrent(now, out _)
                   || (schedule.TryGetNext(now, out _, out var startsAt) && startsAt - now <= routine.classLeadMinutes);
        }

        bool Roll(NpcTalkContext context)
        {
            float chance = picker.Chance(context);
            return chance > 0f && UnityEngine.Random.value < chance;
        }

        static bool Contains(string[] ids, string id)
        {
            if (ids == null)
                return false;
            for (int i = 0; i < ids.Length; i++)
                if (string.Equals(ids[i], id, StringComparison.Ordinal))
                    return true;
            return false;
        }
    }
}
