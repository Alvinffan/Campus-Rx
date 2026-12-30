using CampusRx.Core;
using CampusRx.Phone;
using UnityEngine;

namespace CampusRx.Errands
{
    /// <summary>
    /// 送外卖: during meal windows an order is posted in the 校园跑腿群 phone thread. Pick the bag up at the
    /// delivery rack by the 南门 (<see cref="DeliveryRack"/>), run it to the dorm entrance (<see cref="DeliveryDropPoint"/>)
    /// before the limit for full pay + tip; late still pays the base. The phone map highlights the target.
    /// </summary>
    public sealed class DeliveryService : MonoBehaviour
    {
        public enum State { None, Waiting, Carrying }

        [SerializeField] GameSession session;
        [SerializeField] PhoneService phone;
        [SerializeField] DeliveryConfig config;
        [Tooltip("Where orders are picked up (the rack by the gate).")]
        [SerializeField] Transform rack;
        [Tooltip("The bag shown on the player's back while carrying.")]
        [SerializeField] GameObject carriedBag;

        GameClock subscribedClock;
        int windowDay = -1;
        int windowIndex = -1;
        int ordersThisWindow;
        GameTime nextOrderAt;

        public State Current { get; private set; }
        public string TargetPlaceId { get; private set; }
        public GameTime Deadline { get; private set; }
        GameTime expiresAt;
        int pay;

        void OnEnable()
        {
            subscribedClock = session != null ? session.Clock : null;
            if (subscribedClock == null) return;
            subscribedClock.MinuteChanged += OnMinute;
            subscribedClock.Jumped += OnJumped;
        }

        void OnDisable()
        {
            if (subscribedClock == null) return;
            subscribedClock.MinuteChanged -= OnMinute;
            subscribedClock.Jumped -= OnJumped;
            subscribedClock = null;
        }

        void Start()
        {
            if (carriedBag != null) carriedBag.SetActive(false);
        }

        void OnJumped(GameTime from, GameTime to)
        {
            // Sleeping / class skip past an order: it goes to someone else.
            if (Current == State.Waiting && to >= expiresAt) Expire();
            if (Current == State.Carrying && to.Day != from.Day) Cancel("delivery.spoiled");
            OnMinute(to);
        }

        void OnMinute(GameTime now)
        {
            if (config == null) return;
            if (Current == State.Waiting && now >= expiresAt)
            {
                Expire();
                return;
            }
            if (Current != State.None) return;
            if (now.Day < config.firstOrderDay) return;
            // Ignored a few in a row: the errand group goes quiet (one order a day) until you take one.
            if (ignoredStreak >= config.quietAfterIgnored && lastOrderDay == now.Day) return;

            int w = WindowAt(now.MinuteOfDay);
            if (w < 0) return;
            if (w != windowIndex || now.Day != windowDay)
            {
                windowIndex = w;
                windowDay = now.Day;
                ordersThisWindow = 0;
                nextOrderAt = now.AddMinutes(Random.Range(2, 10));
            }
            if (ordersThisWindow < config.windows[w].orders && now >= nextOrderAt)
                PostOrder(now);
        }

        int WindowAt(int minuteOfDay)
        {
            for (int i = 0; i < config.windows.Length; i++)
                if (minuteOfDay >= config.windows[i].from.Minutes && minuteOfDay < config.windows[i].until.Minutes)
                    return i;
            return -1;
        }

        /// <summary>Post a new order now (also used by tests). False if one is already running.</summary>
        public bool PostOrder(GameTime now)
        {
            if (Current != State.None || config.targetPlaceIds.Length == 0 || session.Campus == null || rack == null) return false;
            string target = config.targetPlaceIds[Random.Range(0, config.targetPlaceIds.Length)];
            if (!session.Campus.TryGet(target, out var place)) return false;
            float metres = Vector3.Distance(Flat(rack.position), Flat(place.Entrance));
            pay = config.basePay + Mathf.RoundToInt(metres / 100f * config.payPer100m);
            float secondsPerMinute = session.Clock.Config != null ? session.Clock.Config.realSecondsPerGameMinute : 1f;
            int limit = Mathf.CeilToInt(metres * config.detourFactor / config.limitSpeed / secondsPerMinute) + config.extraMinutes;
            TargetPlaceId = target;
            Deadline = now.AddMinutes(limit); // provisional; restarts at pickup
            expiresAt = now.AddMinutes(config.pickupMinutes);
            Current = State.Waiting;
            ordersThisWindow++;
            lastOrderDay = now.Day;
            nextOrderAt = now.AddMinutes(config.minutesBetweenOrders);
            limitMinutes = limit;
            phone.Post(PhoneThreads.Errand, "phone.sender.errand", "delivery.order",
                new object[] { Loc.Get("place." + target), pay, limit, config.onTimeTip });
            return true;
        }

        int limitMinutes;

        /// <summary>Called by the rack.</summary>
        public void PickUp()
        {
            if (Current != State.Waiting) return;
            Current = State.Carrying;
            ignoredStreak = 0;
            Deadline = session.Clock.Now.AddMinutes(limitMinutes);
            session.NavigationTargetId = TargetPlaceId;
            if (carriedBag != null) carriedBag.SetActive(true);
            session.Toast("delivery.picked_up", Loc.Get("place." + TargetPlaceId), limitMinutes);
        }

        /// <summary>Called by the drop point at the target dorm.</summary>
        public void Deliver()
        {
            if (Current != State.Carrying) return;
            var now = session.Clock.Now;
            bool onTime = now <= Deadline;
            int earned = pay + (onTime ? config.onTimeTip : 0);
            session.ModifyStats(money: earned, mood: onTime ? config.onTimeMood : config.lateMood, energy: -config.energyCost);
            session.Toast(onTime ? "delivery.done_on_time" : "delivery.done_late", earned);
            phone.Post(PhoneThreads.Errand, "phone.sender.customer", onTime ? "delivery.thanks" : "delivery.complain");
            Finish();
        }

        int ignoredStreak, lastOrderDay = -1;

        /// <summary>Nobody picked it up in time: someone else took it — quietly (no toast for an order you never touched).</summary>
        void Expire()
        {
            ignoredStreak++;
            Finish();
        }

        void Cancel(string toastKey)
        {
            session.Toast(toastKey);
            Finish();
        }

        void Finish()
        {
            Current = State.None;
            if (session.NavigationTargetId == TargetPlaceId) session.NavigationTargetId = null;
            TargetPlaceId = null;
            if (carriedBag != null) carriedBag.SetActive(false);
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

#if UNITY_EDITOR
        public void Configure(GameSession owner, PhoneService phoneService, DeliveryConfig settings, Transform rackPoint, GameObject bag)
        {
            session = owner; phone = phoneService; config = settings; rack = rackPoint; carriedBag = bag;
        }
#endif
    }
}
