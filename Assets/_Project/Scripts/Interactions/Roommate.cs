using CampusRx.Core;
using CampusRx.Player;
using UnityEngine;

namespace CampusRx.Interactions
{
    /// <summary>
    /// A roommate in your 四人间: sits at their desk by day, sleeps in their bunk at night.
    /// Interact = chat (a rotating line); the first chat each day adds 人情值 (favor), which roll calls spend.
    /// </summary>
    public sealed class Roommate : Interactable
    {
        [SerializeField] GameSession session;
        [SerializeField] InteractionBalance balance;
        [Tooltip("Localization key of the name (shared with the phone sender), e.g. phone.sender.roommate1")]
        [SerializeField] string nameKey;
        [Tooltip("Line keys are <id>.line.1 .. N, e.g. roommate.boss")]
        [SerializeField] string lineKeyPrefix;
        [SerializeField] Transform seat;
        [SerializeField] Transform bed;
        [SerializeField] Transform body;
        [Tooltip("Look when the player is a boy / a girl (girls' room).")]
        [SerializeField] CampusRx.Characters.CharacterAppearance maleLook;
        [SerializeField] CampusRx.Characters.CharacterAppearance femaleLook;

        int chattedDay = -1;
        int lineIndex;
        bool asleep;
        GameClock subscribedClock;

        public override string PromptKey => "interact.chat_roommate";
        public override bool IsAvailable(GameSession s) => !asleep;

        protected override void OnEnable()
        {
            base.OnEnable();
            subscribedClock = session != null ? session.Clock : null;
            if (subscribedClock != null)
            {
                subscribedClock.MinuteChanged += OnMinute;
                subscribedClock.Jumped += OnJumped;
                OnMinute(subscribedClock.Now);
            }
            lineIndex = Random.Range(0, 100);
            if (session != null)
            {
                session.GenderChanged += OnGenderChanged;
                if (session.Gender != PlayerGender.Male) OnGenderChanged();
            }
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (session != null) session.GenderChanged -= OnGenderChanged;
            if (subscribedClock == null) return;
            subscribedClock.MinuteChanged -= OnMinute;
            subscribedClock.Jumped -= OnJumped;
            subscribedClock = null;
        }

        void OnJumped(GameTime from, GameTime to) => OnMinute(to);

        void OnMinute(GameTime now)
        {
            if (balance == null || body == null) return;
            int m = now.MinuteOfDay, bedtime = balance.roommateBedtime.Minutes, wake = balance.roommateWakeTime.Minutes;
            bool shouldSleep = bedtime > wake ? (m >= bedtime || m < wake) : (m >= bedtime && m < wake);
            if (shouldSleep == asleep && body.hasChanged == false) return;
            asleep = shouldSleep;
            var spot = asleep ? bed : seat;
            if (spot == null) return;
            SetSleepyFace(asleep);
            if (asleep)
                body.SetPositionAndRotation(spot.position + Vector3.up * 0.42f, Quaternion.Euler(-90f, 0f, 0f)); // on the back, along the bed
            else
                body.SetPositionAndRotation(spot.position + Vector3.up * 0.65f, spot.rotation);
            body.hasChanged = false;
        }

        public override void Interact(GameSession s)
        {
            if (asleep) return;
            int count = balance != null ? balance.roommateLineCount : 1;
            string nag = DormChores.Current != null ? DormChores.Current.NagLineKey() : null; // "该你打扫卫生了"
            string line;
            if (nag != null)
                line = Loc.Get(nag);
            else
            {
                line = Loc.Get($"{lineKeyPrefix}.line.{lineIndex % count + 1}");
                lineIndex++;
            }
            s.Toast("roommate.say", Loc.Get(nameKey), line);
            CampusRx.Quests.QuestEvents.Raise("roommate.chat");
            int day = s.Clock != null ? s.Clock.Now.Day : 0;
            if (day != chattedDay && balance != null && balance.roommateChatFavor > 0)
            {
                chattedDay = day;
                s.ModifyStats(favor: balance.roommateChatFavor);
                s.Toast("roommate.favor_up", Loc.Get(nameKey), balance.roommateChatFavor);
            }
        }

        CampusRx.Characters.CharacterRig rig;
        CampusRx.Characters.FaceStyle awakeFace;
        bool faceKnown;

        /// <summary>Closed eyes in bed, the character's own face otherwise.</summary>
        void SetSleepyFace(bool sleeping)
        {
            if (rig == null) rig = body.GetComponentInChildren<CampusRx.Characters.CharacterRig>();
            if (rig == null || rig.Appearance == null) return;
            if (!faceKnown) { awakeFace = rig.Appearance.face; faceKnown = true; }
            var want = sleeping ? CampusRx.Characters.FaceStyle.Sleepy : awakeFace;
            if (rig.Appearance.face == want) return;
            var look = rig.Appearance.Clone();
            look.face = want;
            rig.Apply(look);
        }

        /// <summary>Boys' or girls' room: dress as the player's gender (name and lines switch through the Loc "f" variant).</summary>
        void OnGenderChanged()
        {
            if (session == null) return;
            var look = session.Gender == PlayerGender.Female ? femaleLook : maleLook;
            if (look == null || string.IsNullOrEmpty(look.top)) return;
            if (rig == null && body != null) rig = body.GetComponentInChildren<CampusRx.Characters.CharacterRig>();
            if (rig == null) return;
            var l = look.Clone();
            if (asleep) l.face = CampusRx.Characters.FaceStyle.Sleepy;
            awakeFace = look.face;
            faceKnown = true;
            rig.Apply(l);
        }

#if UNITY_EDITOR
        public void Configure(GameSession owner, InteractionBalance settings, string name, string linePrefix, Transform seatPoint, Transform bedPoint, Transform bodyTransform,
            CampusRx.Characters.CharacterAppearance boyLook = null, CampusRx.Characters.CharacterAppearance girlLook = null)
        {
            session = owner; balance = settings; nameKey = name; lineKeyPrefix = linePrefix; seat = seatPoint; bed = bedPoint; body = bodyTransform;
            maleLook = boyLook; femaleLook = girlLook;
        }
#endif
    }
}
