using System.Collections.Generic;
using CampusRx.Core;
using CampusRx.MiniGames;
using CampusRx.Player;
using CampusRx.Quests;
using UnityEngine;

namespace CampusRx.Interactions
{
    /// <summary>
    /// A club's spot on the club stage (music club: centre stage; dubbing club: the microphone). The first use joins
    /// the club (saved as flag club.&lt;id&gt;.joined) and goes straight into a performance: the rhythm mini-game
    /// with the club's next song. Open hours, plays per day, energy and time cost come from <see cref="ClubConfig"/>.
    /// Raises quest event club.&lt;id&gt;.perform after a completed show.
    /// </summary>
    public sealed class ClubStage : Interactable
    {
        [SerializeField] string clubId = "band";
        [SerializeField] ClubConfig config;
        [SerializeField] MiniGameRunner runner;
        [Tooltip("The rhythm mini-game (Data/MiniGames/Rhythm/Rhythm.asset).")]
        [SerializeField] MiniGameDefinition game;
        [Tooltip("Keeps the joined flag in the save.")]
        [SerializeField] SaveService save;
        [Tooltip("文艺汇演: while it is on, performing here is the gala show (prize, no open-hours / daily limit).")]
        [SerializeField] CampusRx.Events.ArtGala gala;

        static readonly HashSet<string> Joined = new HashSet<string>();
        int playsDay = -1;
        int playsToday;
        int songIndex;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Joined.Clear();

        string Flag => "club." + clubId + ".joined";
        public bool IsJoined => Joined.Contains(clubId);
        public static bool IsClubJoined(string id) => Joined.Contains(id);
        /// <summary>社团招新 booth: join a stage club without performing (true if newly joined).</summary>
        public static bool JoinClub(string id) => !string.IsNullOrEmpty(id) && Joined.Add(id);
        public string ClubId => clubId;

        bool GalaOn => gala != null && gala.IsOn;

        public override string PromptKey => GalaOn ? "gala.prompt_perform_" + clubId
            : IsJoined ? "interact.club_perform_" + clubId : "interact.club_join_" + clubId;

        public override bool IsAvailable(GameSession session) => runner == null || !runner.IsRunning;

        protected override void OnEnable()
        {
            base.OnEnable();
            if (save != null)
            {
                save.Saving += OnSaving;
                save.Loaded += OnLoaded;
            }
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (save != null)
            {
                save.Saving -= OnSaving;
                save.Loaded -= OnLoaded;
            }
        }

        void OnSaving(SaveData data)
        {
            if (IsJoined && !data.flags.Contains(Flag))
                data.flags.Add(Flag);
        }

        void OnLoaded(SaveData data)
        {
            if (data.flags != null && data.flags.Contains(Flag))
                Joined.Add(clubId);
            else
                Joined.Remove(clubId);
        }

        public override void Interact(GameSession session)
        {
            var club = config != null ? config.Find(clubId) : null;
            if (club == null || runner == null || game == null)
            {
                Debug.LogError($"[Campus Rx] ClubStage '{name}' is missing its config, runner or game (club '{clubId}').", this);
                return;
            }
            if (session.IsBusy || runner.IsRunning)
                return;
            var now = session.Clock.Now;
            bool galaShow = GalaOn;
            if (galaShow && gala.PerformedTonight)
            {
                session.Toast("gala.performed_already");
                return;
            }
            if (!galaShow && (now.Hour < club.openFromHour || now.Hour >= club.openToHour))
            {
                session.Toast("toast.club_closed", Loc.Get(club.nameKey), club.openFromHour, club.openToHour);
                return;
            }
            if (playsDay != now.Day)
            {
                playsDay = now.Day;
                playsToday = 0;
            }
            if (!galaShow && playsToday >= club.playsPerDay)
            {
                session.Toast("toast.club_enough", Loc.Get(club.nameKey));
                return;
            }
            if (session.Stats.energy < club.minEnergy)
            {
                session.Toast("toast.club_tired");
                return;
            }

            if (!IsJoined)
            {
                Joined.Add(clubId);
                session.ModifyStats(mood: club.joinMood);
                session.Toast("toast.club_joined", Loc.Get(club.nameKey));
                QuestEvents.Raise("club." + clubId + ".join");
            }

            string song = club.songs != null && club.songs.Length > 0 ? club.songs[songIndex % club.songs.Length] : clubId;
            var request = new MiniGameRequest(game.id, song, club.nameKey, 1, Random.Range(int.MinValue, int.MaxValue));
            bool started = runner.TryRun(game, request, result =>
            {
                Debug.Log($"[Campus Rx] Club '{clubId}' show ended: {result?.outcome}, score {result?.score}/{result?.maxScore}.");
                if (result == null || !result.Completed)
                    return;
                songIndex++;
                if (galaShow && gala.TryPerform(result, club.nameKey))
                {
                    QuestEvents.Raise("club." + clubId + ".perform");
                    QuestEvents.Raise("club.perform");
                    return;
                }
                playsToday++;
                if (club.minutesPerPerformance > 0)
                {
                    bool prev = session.SuppressTimeDrain;
                    session.SuppressTimeDrain = true;
                    session.Clock.JumpTo(session.Clock.Now.AddMinutes(club.minutesPerPerformance));
                    session.SuppressTimeDrain = prev;
                }
                if (result.HasSummary)
                    session.Toast(result.summaryKey, result.summaryArgs);
                QuestEvents.Raise("club." + clubId + ".perform");
                QuestEvents.Raise("club.perform");
            });
            if (!started)
                Debug.LogWarning($"[Campus Rx] Club '{clubId}': the rhythm game could not start.", this);
        }
    }
}
