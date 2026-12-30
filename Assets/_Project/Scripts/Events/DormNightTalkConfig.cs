using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>卧谈会: sometimes, when you go to bed at night, the roommates start talking. One story card, then sleep.</summary>
    [CreateAssetMenu(menuName = "Campus Rx/Events/Dorm Night Talk Config", fileName = "DormNightTalkConfig")]
    public sealed class DormNightTalkConfig : ScriptableObject
    {
        [Tooltip("Chance per night's sleep (not naps); at most once every minGapDays days; never on the first nights.")]
        [Range(0, 1)] public float chance = 0.35f;
        [Min(1)] public int minGapDays = 2;
        [Min(0)] public int firstDay = 2;

        [Tooltip("Topics; text in nighttalk.csv: night.<id>.title / .text ({0}–{2} = roommates' names) / .<option> / .<option>.result.")]
        public HomeBreakCard[] topics =
        {
            new HomeBreakCard("ghost", 1, O("scarier", 3f, -3f), O("cover", 1f, 0f), O("guard", 2f, 0f)),
            new HomeBreakCard("breakfast", 1, O("duck", 3f, 0f), O("bun", 3f, 0f), O("skip", 1f, 0f)),
            new HomeBreakCard("crush", 1, O("confess", 4f, 0f), O("sleep", 1f, 0f), O("turn", 3f, 0f)),
            new HomeBreakCard("future", 1, O("pharmacist", 3f, 0f), O("phd", 2f, 0f), O("tea", 4f, 0f)),
            new HomeBreakCard("tofu", 1, O("sweet", 3f, 0f), O("salty", 3f, 0f), O("spicy", 4f, 0f)),
            new HomeBreakCard("snore", 1, O("pillow", 3f, 0f), O("earplug", 1f, 0f), O("record", 4f, 0f)),
            new HomeBreakCard("game", 1, O("play", 5f, -12f), O("class", 0f, 0f), O("watch", 3f, -5f)),
            new HomeBreakCard("home", 1, O("dish", 4f, 0f), O("call", 3f, 0f), O("quiet", 1f, 0f)),
        };

        static HomeBreakOption O(string id, float mood, float energy) => new HomeBreakOption(id, 0, 0, mood, energy);
    }
}
