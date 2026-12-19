using System;
using System.Collections;
using CampusRx.Core;
using CampusRx.MiniGames;
using UnityEngine;

namespace CampusRx.Interactions
{
    /// <summary>
    /// A seat in a classroom (博学楼) or lab: attend the class scheduled here now (or starting soon),
    /// skipping to its end for credits. Each class (day + course) can be attended once.
    /// With a <see cref="MiniGameRunner"/> and the class-quiz definition assigned, the teacher may pick on you
    /// (课堂提问) after the fade to black; the clock jumps to the class end only once the quiz is over.
    /// Without them, attending works exactly as before.
    /// </summary>
    public sealed class ClassroomSeat : ScriptedInteractable
    {
        [Tooltip("CampusPlace id whose classes this seat attends: teaching or lab.")]
        [SerializeField] string placeId = "teaching";
        [Tooltip("Keeps the attended-class log (and saves it).")]
        [SerializeField] SaveService saveService;
        [Header("Pop quiz (optional)")]
        [Tooltip("Runs mini-games (on Game Systems). Leave empty to attend without the quiz.")]
        [SerializeField] MiniGameRunner miniGames;
        [Tooltip("The class quiz mini-game (Data/MiniGames/ClassQuiz/ClassQuiz.asset).")]
        [SerializeField] MiniGameDefinition classQuiz;
        [Tooltip("Run the mini-game every class instead of by InteractionBalance.classQuizChance (lab benches: the experiment is the class).")]
        [SerializeField] bool alwaysRunMiniGame;
        [Tooltip("Course-specific mini-games (e.g. 中药学基础 → 抓药 dispensing practice); other courses use classQuiz.")]
        [SerializeField] CourseGame[] courseGames;
        [Tooltip("周测: on the test day this class's quiz becomes the weekly test. Optional.")]
        [SerializeField] CampusRx.Exams.WeeklyTest weeklyTest;

        ClassSession pendingClass;
        int pendingDay;
        bool pendingLate;

        Coroutine quizRoutine;
        GameSession quizSession;
        bool quizClockWasPaused;

        public string PlaceId => placeId;
        public override string PromptKey => "interact.attend_class";

        public override void Interact(GameSession session)
        {
            if (!CanStart(session) || quizRoutine != null)
                return;
            if (session.Schedule == null || session.Schedule.sessions == null)
            {
                Debug.LogError($"[Campus Rx] ClassroomSeat '{name}': session has no ClassSchedule.", this);
                return;
            }

            var now = session.Clock.Now;
            var current = FindJoinable(session.Schedule, now, out ClassSession alreadyAttended);
            if (current != null)
            {
                pendingClass = current;
                pendingDay = now.Day;
                pendingLate = now.MinuteOfDay > current.start.Minutes + Balance.lateGraceMinutes;
                if (ShouldRunQuiz(current, now.Day))
                    quizRoutine = StartCoroutine(QuizSequence(session));
                else
                    RunScripted(session);
                return;
            }
            if (alreadyAttended != null)
            {
                session.Toast("toast.class_already", Loc.Get(alreadyAttended.nameKey));
                return;
            }
            ToastNoClass(session, now);
        }

        /// <summary>A class at this place today that can be joined now and hasn't been attended yet.</summary>
        ClassSession FindJoinable(ClassSchedule schedule, GameTime now, out ClassSession alreadyAttended)
        {
            alreadyAttended = null;
            int minute = now.MinuteOfDay;
            foreach (var s in schedule.sessions)
            {
                if (s == null || s.placeId != placeId || !s.IsOn(now.Weekday))
                    continue;
                if (minute < s.start.Minutes - Balance.earlyArrivalMinutes || minute >= s.end.Minutes)
                    continue;
                if (saveService != null && saveService.Attendance.Has(now.Day, s.courseId))
                {
                    alreadyAttended = s;
                    continue;
                }
                return s;
            }
            return null;
        }

        void ToastNoClass(GameSession session, GameTime now)
        {
            ClassSession next = null;
            GameTime nextStart = default;
            for (int d = 0; d <= 7 && next == null; d++)
            {
                int day = now.Day + d;
                var weekday = (Weekday)(day % 7);
                foreach (var s in session.Schedule.sessions)
                {
                    if (s == null || s.placeId != placeId || !s.IsOn(weekday))
                        continue;
                    var start = s.StartOn(day);
                    if (start <= now || (next != null && start >= nextStart))
                        continue;
                    next = s;
                    nextStart = start;
                }
            }

            if (next == null)
                session.Toast("toast.class_none");
            else if (nextStart.Day == now.Day)
                session.Toast("toast.class_none_next_today", Loc.Get(next.nameKey), nextStart.Hour, nextStart.Minute);
            else
                session.Toast("toast.class_none_next", Loc.Get(next.nameKey), WeekdayName(nextStart.Weekday), nextStart.Hour, nextStart.Minute);
        }

        protected override void ApplyScripted(GameSession session)
        {
            if (ApplyClass(session, out string toastKey, out object[] toastArgs))
                QueueToast(toastKey, toastArgs);
        }

        /// <summary>Jump to the class end, award the class, log attendance. False if there was no pending class.</summary>
        bool ApplyClass(GameSession session, out string toastKey, out object[] toastArgs)
        {
            toastKey = null;
            toastArgs = null;
            var course = pendingClass;
            pendingClass = null;
            if (course == null)
                return false;
            var balance = Balance;

            JumpClockWithoutDrain(session, course.EndOn(pendingDay));
            int credits = pendingLate
                ? Mathf.RoundToInt(balance.classCredits * balance.lateCreditMultiplier)
                : balance.classCredits;
            session.ModifyStats(credits: credits, energy: -balance.classEnergyCost, mood: balance.classMoodChange);
            if (saveService != null)
                saveService.Attendance.Add(pendingDay, course.courseId);
            else
                Debug.LogWarning($"[Campus Rx] ClassroomSeat '{name}' has no SaveService; attendance is not tracked.", this);

            CampusRx.Quests.QuestEvents.Raise("class.attend");
            CampusRx.Quests.QuestEvents.Raise("class.attend." + placeId); // e.g. class.attend.lab (主线 chapter 4)
            CampusRx.Quests.QuestEvents.Raise("class.course." + course.courseId); // e.g. class.course.english
            toastKey = pendingLate ? "toast.class_done_late" : "toast.class_done";
            toastArgs = new object[] { Loc.Get(course.nameKey), credits };
            return true;
        }

        // ------------------------------------------------------------------ pop quiz

        bool IsWeeklyTest(ClassSession course, int day) => weeklyTest != null && weeklyTest.IsTest(course, day);

        /// <summary>A mini-game that replaces the class quiz for one course.</summary>
        [Serializable]
        public sealed class CourseGame
        {
            public string courseId;
            public MiniGameDefinition game;
            [Tooltip("Run it every class (practice classes) instead of by the quiz chance.")]
            public bool everyClass = true;
        }

        CourseGame CourseGameFor(ClassSession course)
        {
            if (course == null || courseGames == null) return null;
            foreach (var g in courseGames)
                if (g != null && g.game != null && g.courseId == course.courseId) return g;
            return null;
        }

        /// <summary>The mini-game this class runs: the weekly test and plain classes use classQuiz.</summary>
        MiniGameDefinition GameFor(ClassSession course, int day)
        {
            var cg = IsWeeklyTest(course, day) ? null : CourseGameFor(course);
            return cg != null ? cg.game : classQuiz;
        }

        bool ShouldRunQuiz(ClassSession course, int day)
        {
            var balance = Balance;
            var game = GameFor(course, day);
            if (miniGames == null || !miniGames.CanRun(game))
                return false;
            if (alwaysRunMiniGame || IsWeeklyTest(course, day))
                return true;
            if (!balance.classQuizEnabled)
                return false; // master switch for in-class mini-games (course practice included)
            if (game != classQuiz && CourseGameFor(course) is { everyClass: true })
                return true;
            return UnityEngine.Random.value < balance.classQuizChance;
        }

        /// <summary>
        /// Like the base fade sequence, but runs the quiz while the screen is black (the quiz UI draws above the
        /// HUD fade) and only then applies the class. The runner has already applied the quiz's own rewards.
        /// </summary>
        IEnumerator QuizSequence(GameSession session)
        {
            var balance = Balance;
            quizSession = session;
            quizClockWasPaused = session.Clock.Paused;
            session.SetBusy(true);
            if (balance.pauseClockWhileBusy)
                session.Clock.Paused = true;

            yield return new WaitForSecondsRealtime(balance.blackoutSeconds);

            var course = pendingClass;
            MiniGameResult quizResult = null;
            bool quizDone = false;
            var game = course != null ? GameFor(course, pendingDay) : classQuiz;
            var request = course != null
                ? new MiniGameRequest(game.id, course.courseId, course.nameKey,
                    balance.classQuizDifficulty, UnityEngine.Random.Range(int.MinValue, int.MaxValue))
                : null;
            int testDay = pendingDay;
            bool exam = request != null && IsWeeklyTest(course, testDay);
            if (exam)
                weeklyTest.Prepare(request);
            if (request != null && miniGames != null && miniGames.TryRun(game, request, r =>
                {
                    quizResult = r;
                    quizDone = true;
                }))
            {
                while (!quizDone)
                    yield return null;
            }

            string toastKey = null;
            object[] toastArgs = null;
            try
            {
                ApplyClass(session, out toastKey, out toastArgs);
            }
            catch (Exception e)
            {
                Debug.LogException(e, this);
            }
            yield return new WaitForSecondsRealtime(balance.settleSeconds);

            FinishQuizSequence();
            if (toastKey != null)
                session.Toast(toastKey, toastArgs);
            if (quizResult != null && quizResult.Completed && quizResult.HasSummary)
                session.Toast(quizResult.summaryKey, quizResult.summaryArgs);
            if (exam && quizResult != null)
            {
                weeklyTest.Grade(quizResult, testDay, out string examKey, out object[] examArgs);
                if (examKey != null)
                    session.Toast(examKey, examArgs);
            }
        }

        void FinishQuizSequence()
        {
            var session = quizSession;
            quizSession = null;
            quizRoutine = null;
            if (session == null)
                return;
            if (Balance != null && Balance.pauseClockWhileBusy && session.Clock != null)
                session.Clock.Paused = quizClockWasPaused;
            session.SetBusy(false);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (quizRoutine != null)
            {
                StopCoroutine(quizRoutine);
                FinishQuizSequence(); // never leave the game stuck busy
            }
        }
    }
}
