using System;
using CampusRx.Core;

namespace CampusRx.Phone
{
    /// <summary>One chat message. Text is a localization key + already-formatted args, so F1 re-renders it.</summary>
    public sealed class PhoneMessage
    {
        public string threadId;
        public string senderKey;
        public string textKey;
        public object[] args;
        public GameTime time;
        /// <summary>Answers the player can pick (null = plain message). Cleared once one is picked.</summary>
        public PhoneReply[] replies;
        public int chosen = -1;

        public bool AwaitingReply => replies != null && replies.Length > 0 && chosen < 0;
    }

    public sealed class PhoneReply
    {
        public string labelKey;
        public Action onChosen;
        /// <summary>Optional format arguments for the label (e.g. an amount).</summary>
        public object[] args;

        public PhoneReply(string labelKey, Action onChosen, params object[] args)
        {
            this.labelKey = labelKey;
            this.onChosen = onChosen;
            this.args = args;
        }
    }

    /// <summary>Chat threads (localized names: phone.thread.&lt;id&gt;).</summary>
    public static class PhoneThreads
    {
        public const string Dorm = "dorm";
        public const string Class = "class";
        public const string Counselor = "counselor";
        public const string Errand = "errand";
        /// <summary>本草馆 陈馆长 (main story).</summary>
        public const string Curator = "curator";
        /// <summary>家人 (Mum's weekly letter).</summary>
        public const string Family = "family";
        /// <summary>社团 (club presidents: weekly activities, 社团招新).</summary>
        public const string Club = "club";
        public static readonly string[] All = { Dorm, Class, Counselor, Errand, Curator, Family, Club };
    }
}
