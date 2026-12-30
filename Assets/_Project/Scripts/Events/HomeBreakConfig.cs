using System;
using CampusRx.Core;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>
    /// 寒假 / 暑假回家: the story cards shown between semesters. Each card's text is localized as
    /// home.&lt;card&gt;.title / home.&lt;card&gt;.text (or .text.&lt;n&gt; with variants), each option as
    /// home.&lt;card&gt;.&lt;option&gt; with its result home.&lt;card&gt;.&lt;option&gt;.result (.result_good when the last
    /// semester's grade is in <see cref="HomeBreakOption.goodGrades"/>).
    /// </summary>
    [CreateAssetMenu(menuName = "Campus Rx/Events/Home Break Config", fileName = "HomeBreakConfig")]
    public sealed class HomeBreakConfig : ScriptableObject
    {
        [Tooltip("Game minutes after the report card before the break starts (once the player is free).")]
        [Min(0)] public int startDelayMinutes = 90;
        [Tooltip("Back on campus at this time the evening before the new semester.")]
        public ClockTime returnAt = new ClockTime(18, 0);
        [Tooltip("Who posts in the dorm chat when everyone is back.")]
        public string returnSenderKey = "phone.sender.roommate1";

        public HomeBreakCard[] winter =
        {
            new HomeBreakCard("ticket", 1,
                new HomeBreakOption("night", -120, 0, 2f, -15f),
                new HomeBreakOption("stand", -50, 0, -3f, -25f),
                new HomeBreakOption("carpool", -80, 0, 1f, -10f)),
            new HomeBreakCard("arrive", 3,
                new HomeBreakOption("eat", 0, 0, 5f, 30f)),
            new HomeBreakCard("relatives", 3,
                new HomeBreakOption("honest", 0, 0, -1f, 0f) { goodGrades = "A", goodMoney = 100, goodMood = 5f },
                new HomeBreakOption("pharmacist", 0, 0, -1f, -5f),
                new HomeBreakOption("lecture", 0, 0, 3f, 0f)),
            new HomeBreakCard("hongbao", 1,
                new HomeBreakOption("collect", 300, 700, 4f, -5f) { keepHalf = true, goodGrades = "AB", goodMoney = 100 }),
            new HomeBreakCard("reunion", 1,
                new HomeBreakOption("party", -60, 0, 5f, -10f),
                new HomeBreakOption("sleep", 0, 0, 2f, 30f),
                new HomeBreakOption("tutor", 80, 0, -2f, -10f)),
            new HomeBreakCard("leave", 2,
                new HomeBreakOption("go", 0, 0, 3f, 0f)),
        };

        public HomeBreakCard[] summer =
        {
            new HomeBreakCard("summer_go", 1,
                new HomeBreakOption("go", -100, 0, 2f, -10f)),
            new HomeBreakCard("summer_plan", 1,
                new HomeBreakOption("pharmacy", 400, 0, -2f, -20f),
                new HomeBreakOption("rest", 0, 0, 8f, 40f),
                new HomeBreakOption("trip", -300, 0, 10f, -10f)),
            new HomeBreakCard("medbox", 1,
                new HomeBreakOption("sort", 0, 0, 3f, 0f),
                new HomeBreakOption("ignore", 0, 0, 0f, 10f)),
            new HomeBreakCard("summer_back", 2,
                new HomeBreakOption("go", 0, 0, 4f, 0f)),
        };
    }

    [Serializable]
    public sealed class HomeBreakCard
    {
        public string id;
        [Tooltip("Number of alternative texts (home.<id>.text.0 ..); 1 = just home.<id>.text.")]
        [Min(1)] public int variants = 1;
        public HomeBreakOption[] options;

        public HomeBreakCard() { }
        public HomeBreakCard(string id, int variants, params HomeBreakOption[] options) { this.id = id; this.variants = variants; this.options = options; }
    }

    [Serializable]
    public sealed class HomeBreakOption
    {
        public string id;
        [Tooltip("Money gained (negative = spent). With moneyMax > money the amount is random in [money, moneyMax].")]
        public int money;
        public int moneyMax;
        public float mood, energy;
        [Tooltip("Mum keeps half 「先帮你存着」 (红包).")]
        public bool keepHalf;
        [Tooltip("Grade letters (e.g. \"AB\") of the last semester that count as good: adds the bonus below and uses .result_good.")]
        public string goodGrades = "";
        public int goodMoney;
        public float goodMood;

        public HomeBreakOption() { }
        public HomeBreakOption(string id, int money, int moneyMax, float mood, float energy)
        { this.id = id; this.money = money; this.moneyMax = moneyMax; this.mood = mood; this.energy = energy; }
    }
}
