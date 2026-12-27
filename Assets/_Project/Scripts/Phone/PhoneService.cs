using System;
using System.Collections.Generic;
using CampusRx.Core;
using UnityEngine;

namespace CampusRx.Phone
{
    /// <summary>
    /// The phone's data side: chat threads (宿舍群 / 班级群 / 辅导员), unread counts, replies.
    /// Gameplay posts here (roll call, reminders...); <see cref="PhoneView"/> shows it.
    /// Messages live for the session only (not saved yet).
    /// </summary>
    public sealed class PhoneService : MonoBehaviour
    {
        [SerializeField] GameSession session;
        [SerializeField] PhoneConfig config;
        [Tooltip("Optional: chats are saved and loaded with the game.")]
        [SerializeField] SaveService saveService;

        readonly Dictionary<string, List<PhoneMessage>> threads = new Dictionary<string, List<PhoneMessage>>();
        readonly Dictionary<string, int> unread = new Dictionary<string, int>();

        public event Action<PhoneMessage> Posted;
        public event Action Changed;

        /// <summary>True while the phone is open on this thread (its messages arrive already read).</summary>
        public string ViewingThread { get; set; }

        void Awake()
        {
            foreach (var id in PhoneThreads.All)
            {
                threads[id] = new List<PhoneMessage>();
                unread[id] = 0;
            }
        }

        void OnEnable()
        {
            if (saveService == null) return;
            saveService.Saving += OnSaving;
            saveService.Loaded += OnLoaded;
        }

        void OnDisable()
        {
            if (saveService == null) return;
            saveService.Saving -= OnSaving;
            saveService.Loaded -= OnLoaded;
        }

        void Start()
        {
            // First-day welcome messages (a loaded save brings its own chats).
            if (saveService != null && saveService.HasSave) return;
            Post(PhoneThreads.Class, "phone.sender.monitor", "phone.msg.welcome_class");
            Post(PhoneThreads.Dorm, "phone.sender.roommate1", "phone.msg.welcome_dorm");
        }

        void OnSaving(SaveData data)
        {
            data.phoneMessages.Clear();
            foreach (var id in PhoneThreads.All)
                foreach (var m in threads[id])
                {
                    var args = new string[m.args.Length];
                    for (int i = 0; i < args.Length; i++)
                        args[i] = System.Convert.ToString(m.args[i], System.Globalization.CultureInfo.InvariantCulture);
                    data.phoneMessages.Add(new SavedPhoneMessage
                    {
                        threadId = m.threadId, senderKey = m.senderKey, textKey = m.textKey, args = args, time = m.time,
                        expired = m.AwaitingReply || m.chosen == int.MaxValue,
                    });
                }
        }

        void OnLoaded(SaveData data)
        {
            foreach (var id in PhoneThreads.All)
            {
                threads[id].Clear();
                unread[id] = 0;
            }
            if (data.phoneMessages != null)
                foreach (var saved in data.phoneMessages)
                {
                    if (saved == null || !threads.TryGetValue(saved.threadId, out var list)) continue;
                    list.Add(new PhoneMessage
                    {
                        threadId = saved.threadId, senderKey = saved.senderKey, textKey = saved.textKey,
                        args = saved.args ?? Array.Empty<object>(), time = saved.time, chosen = saved.expired ? int.MaxValue : -1,
                    });
                }
            Changed?.Invoke();
        }

        public IReadOnlyList<PhoneMessage> Thread(string id) => threads.TryGetValue(id, out var list) ? list : (IReadOnlyList<PhoneMessage>)Array.Empty<PhoneMessage>();
        public int Unread(string id) => unread.TryGetValue(id, out int n) ? n : 0;

        public int TotalUnread
        {
            get
            {
                int n = 0;
                foreach (var kv in unread) n += kv.Value;
                return n;
            }
        }

        public PhoneMessage Post(string threadId, string senderKey, string textKey, object[] args = null, PhoneReply[] replies = null)
        {
            if (!threads.TryGetValue(threadId, out var list))
            {
                Debug.LogWarning($"[Campus Rx] Unknown phone thread '{threadId}'.", this);
                return null;
            }
            var msg = new PhoneMessage
            {
                threadId = threadId, senderKey = senderKey, textKey = textKey, args = args ?? Array.Empty<object>(),
                time = session != null && session.Clock != null ? session.Clock.Now : default, replies = replies,
            };
            list.Add(msg);
            int keep = config != null ? config.keepPerThread : 40;
            if (list.Count > keep)
                list.RemoveRange(0, list.Count - keep);
            if (ViewingThread != threadId)
            {
                unread[threadId]++;
                if (session != null && !session.UiOpen)
                    session.Toast("phone.toast_new", Loc.Get("phone.thread." + threadId), Loc.Get(senderKey));
            }
            Posted?.Invoke(msg);
            Changed?.Invoke();
            return msg;
        }

        public void MarkRead(string threadId)
        {
            if (unread.TryGetValue(threadId, out int n) && n > 0)
            {
                unread[threadId] = 0;
                Changed?.Invoke();
            }
        }

        /// <summary>Pick a reply: records it as the player's own message and runs its action.</summary>
        public void Reply(PhoneMessage msg, int index)
        {
            if (msg == null || !msg.AwaitingReply || index < 0 || index >= msg.replies.Length)
                return;
            msg.chosen = index;
            var reply = msg.replies[index];
            Post(msg.threadId, "phone.sender.me", reply.labelKey, reply.args != null && reply.args.Length > 0 ? reply.args : null);
            reply.onChosen?.Invoke();
        }

        /// <summary>Close an unanswered question (e.g. the deadline passed).</summary>
        public void Expire(PhoneMessage msg)
        {
            if (msg != null && msg.AwaitingReply)
            {
                msg.chosen = int.MaxValue;
                Changed?.Invoke();
            }
        }
    }
}
