using System.Collections.Generic;
using System.Text;
using CampusRx.Core;
using CampusRx.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CampusRx.Phone
{
    /// <summary>
    /// The in-game phone (DESIGN.md: 手机): Tab / gamepad Select opens it. Three apps:
    /// 课表 (today's classes with check-in status + the week), 消息 (宿舍群 / 班级群 / 辅导员, with replies),
    /// 地图 (campus map with you and the places). Left/right switch apps, up/down pick, Enter/A choose, Esc/B back.
    /// Movement and camera pause while it's open (<see cref="GameSession.UiOpen"/>); game time keeps running.
    /// Builds its own canvas; text is rebuilt only on input or events.
    /// </summary>
    public sealed class PhoneView : MonoBehaviour
    {
        enum App { Timetable, Messages, Map, Quests, Achievements, Collection, Reputation, Album }
        const int AppCount = 8;

        [SerializeField] GameSession session;
        [SerializeField] PhoneService phone;
        [SerializeField] PhoneConfig config;
        [SerializeField] HudStyle style;
        [SerializeField] SaveService saveService;
        [Tooltip("Full-screen map (Enter on the map app); optional.")]
        [SerializeField] CampusRx.UI.MapView bigMap;
        [SerializeField] InputActionAsset inputActions;
        [SerializeField] CampusRx.Quests.QuestService quests;
        [Tooltip("Optional: the 成就 app.")]
        [SerializeField] CampusRx.Achievements.AchievementService achievements;
        [SerializeField] CampusRx.Exploration.CollectibleService collectibles;
        [SerializeField] CampusRx.Social.ReputationService reputation;
        [Tooltip("四年相册: the photos app (optional).")]
        [SerializeField] CampusRx.Album.AlbumService album;
        int questIndex;

        readonly string[] weekdayKeys = { "weekday.0", "weekday.1", "weekday.2", "weekday.3", "weekday.4", "weekday.5", "weekday.6" };
        readonly StringBuilder sb = new StringBuilder(512);
        readonly List<Text> placeLabels = new List<Text>();
        readonly List<CampusPlace> labelPlaces = new List<CampusPlace>();

        InputAction phoneAction, navigateAction, submitAction, cancelAction;
        Font font;
        bool ownsFont, built, open;
        float slide; // 0 hidden, 1 shown
        App app;
        int threadIndex;            // selected thread in the list
        string openThread;          // null = thread list
        int replyIndex;
        int navY, navX;             // last navigate direction (edge detection)
        int zoomIndex = 1;
        static readonly float[] ZoomLevels = { 1f, 0.45f, 0.25f }; // fraction of the map shown
        Rect mapCrop = new Rect(0f, 0f, 1f, 1f);

        RectTransform phoneRoot;
        Text statusText, titleText, bodyText, hintText;
        Text[] tabTexts;
        Image[] tabBacks;
        RectTransform mapRoot, playerMarker;
        RawImage mapImage;
        GameClock subscribedClock;

        // ------------------------------------------------------------------ lifecycle

        void Awake()
        {
            if (session == null || phone == null || config == null || style == null || inputActions == null)
            {
                Debug.LogError($"{nameof(PhoneView)} on '{name}' needs Session, Phone, Config, Style and Input Actions.", this);
                enabled = false;
                return;
            }
            phoneAction = inputActions.FindAction("Player/Phone", throwIfNotFound: false);
            navigateAction = inputActions.FindAction("UI/Navigate", throwIfNotFound: false);
            submitAction = inputActions.FindAction("UI/Submit", throwIfNotFound: false);
            cancelAction = inputActions.FindAction("UI/Cancel", throwIfNotFound: false);
            Build();
        }

        void OnEnable()
        {
            if (!built) return;
            phone.Changed += Refresh;
            if (quests != null) quests.Changed += Refresh;
            if (album != null) album.Changed += Refresh;
            Loc.LanguageChanged += Refresh;
            subscribedClock = session.Clock;
            if (subscribedClock != null)
            {
                subscribedClock.MinuteChanged += OnMinute;
                subscribedClock.Jumped += OnJumped;
            }
            phoneAction?.Enable();
        }

        void OnDisable()
        {
            if (!built) return;
            phone.Changed -= Refresh;
            if (quests != null) quests.Changed -= Refresh;
            if (album != null) album.Changed -= Refresh;
            Loc.LanguageChanged -= Refresh;
            if (subscribedClock != null)
            {
                subscribedClock.MinuteChanged -= OnMinute;
                subscribedClock.Jumped -= OnJumped;
                subscribedClock = null;
            }
            if (open) SetOpen(false);
        }

        void Start() => Refresh();

        void OnDestroy()
        {
            if (ownsFont && font != null) Destroy(font);
            if (albumTexture != null) Destroy(albumTexture);
        }

        void OnMinute(GameTime _) { if (open) Refresh(); else RefreshHint(); }
        void OnJumped(GameTime a, GameTime b) => Refresh();

        void Update()
        {
            if (phoneAction != null && phoneAction.WasPressedThisFrame() && (open || (!session.IsBusy && !session.UiOpen)))
                SetOpen(!open);
            if (open && session.IsBusy)
                SetOpen(false);

            float target = open ? 1f : 0f;
            if (slide != target)
            {
                slide = Mathf.MoveTowards(slide, target, Time.unscaledDeltaTime / Mathf.Max(0.01f, config.slideSeconds));
                ApplySlide();
            }
            if (!open) return;

            HandleInput();
            if (app == App.Map)
                UpdateMarker();
        }

        public bool IsOpen => open;

        public void SetOpen(bool value)
        {
            if (open == value) return;
            open = value;
            session.SetUiOpen(value);
            if (value)
            {
                navigateAction?.Enable();
                submitAction?.Enable();
                cancelAction?.Enable();
                // Land on messages if something is waiting.
                if (phone.TotalUnread > 0) { app = App.Messages; openThread = null; threadIndex = FirstUnreadThread(); }
            }
            else
            {
                phone.ViewingThread = null;
            }
            Refresh();
        }

        // ------------------------------------------------------------------ input

        void HandleInput()
        {
            Vector2 nav = navigateAction != null ? navigateAction.ReadValue<Vector2>() : Vector2.zero;
            int x = nav.x > 0.5f ? 1 : nav.x < -0.5f ? -1 : 0;
            int y = nav.y > 0.5f ? 1 : nav.y < -0.5f ? -1 : 0;
            bool left = x == -1 && navX != -1, right = x == 1 && navX != 1;
            bool up = y == 1 && navY != 1, down = y == -1 && navY != -1;
            navX = x; navY = y;
            bool submit = submitAction != null && submitAction.WasPressedThisFrame();
            bool cancel = cancelAction != null && cancelAction.WasPressedThisFrame();

            if (left || right)
            {
                app = (App)(((int)app + (right ? 1 : AppCount - 1)) % AppCount);
                openThread = null;
                phone.ViewingThread = null;
                Refresh();
                return;
            }
            if (cancel)
            {
                if (app == App.Messages && openThread != null) { openThread = null; phone.ViewingThread = null; Refresh(); }
                else SetOpen(false);
                return;
            }
            if (app == App.Map)
            {
                if (submit && bigMap != null)
                {
                    SetOpen(false);
                    bigMap.SetOpen(true);
                    return;
                }
                if (up && zoomIndex < ZoomLevels.Length - 1) zoomIndex++;
                if (down && zoomIndex > 0) zoomIndex--;
                return;
            }
            if (app == App.Quests)
            {
                HandleQuestInput(up, down, submit);
                return;
            }
            if (app == App.Album)
            {
                int n = album != null ? album.Photos.Count : 0;
                if (n > 0 && (up || down)) { albumIndex = (albumIndex + (down ? 1 : n - 1)) % n; Refresh(); }
                return;
            }
            if (app != App.Messages) return;

            if (openThread == null)
            {
                int n = PhoneThreads.All.Length;
                if (up) { threadIndex = (threadIndex + n - 1) % n; Refresh(); }
                if (down) { threadIndex = (threadIndex + 1) % n; Refresh(); }
                if (submit)
                {
                    openThread = PhoneThreads.All[threadIndex];
                    phone.ViewingThread = openThread;
                    phone.MarkRead(openThread);
                    replyIndex = 0;
                    Refresh();
                }
            }
            else
            {
                var pending = PendingQuestion(openThread);
                if (pending == null) return;
                int n = pending.replies.Length;
                if (up) { replyIndex = (replyIndex + n - 1) % n; Refresh(); }
                if (down) { replyIndex = (replyIndex + 1) % n; Refresh(); }
                if (submit) { phone.Reply(pending, Mathf.Clamp(replyIndex, 0, n - 1)); replyIndex = 0; }
            }
        }

        int FirstUnreadThread()
        {
            for (int i = 0; i < PhoneThreads.All.Length; i++)
                if (phone.Unread(PhoneThreads.All[i]) > 0) return i;
            return 0;
        }

        PhoneMessage PendingQuestion(string threadId)
        {
            var list = phone.Thread(threadId);
            for (int i = list.Count - 1; i >= 0; i--)
                if (list[i].AwaitingReply) return list[i];
            return null;
        }

        /// <summary>Test / automation hook: open a thread directly.</summary>
        public void OpenThread(string threadId)
        {
            SetOpen(true);
            app = App.Messages;
            openThread = threadId;
            threadIndex = System.Array.IndexOf(PhoneThreads.All, threadId);
            phone.ViewingThread = threadId;
            phone.MarkRead(threadId);
            Refresh();
        }

        /// <summary>Test / automation hook: switch app (0 timetable, 1 messages, 2 map).</summary>
        public void ShowApp(int index)
        {
            SetOpen(true);
            app = (App)Mathf.Clamp(index, 0, AppCount - 1);
            openThread = null;
            Refresh();
        }

        // ------------------------------------------------------------------ refresh

        void Refresh()
        {
            if (!built || !Loc.IsReady) return;
            RefreshHint();
            var now = session.Clock != null ? session.Clock.Now : default;
            statusText.text = Loc.Get("phone.status", now.Hour, now.Minute, Mathf.RoundToInt(session.Stats.energy));
            for (int i = 0; i < tabTexts.Length; i++)
            {
                bool sel = (int)app == i;
                tabBacks[i].color = sel ? config.accentColor : config.tabBackColor;
                tabTexts[i].color = sel ? Color.white : config.textColor;
            }
            tabTexts[0].text = Loc.Get("phone.app.timetable");
            int unread = phone.TotalUnread;
            tabTexts[1].text = unread > 0 ? Loc.Get("phone.app.messages_unread", unread) : Loc.Get("phone.app.messages");
            tabTexts[2].text = Loc.Get("phone.app.map");
            int offered = QuestCount(CampusRx.Quests.QuestStatus.Offered);
            tabTexts[3].text = offered > 0 ? Loc.Get("phone.app.quests_new", offered) : Loc.Get("phone.app.quests");
            tabTexts[4].text = Loc.Get("phone.app.achievements");
            tabTexts[5].text = Loc.Get("phone.app.collection");
            tabTexts[6].text = Loc.Get("phone.app.reputation");
            tabTexts[7].text = Loc.Get("phone.app.album");

            mapRoot.gameObject.SetActive(app == App.Map);
            albumRoot.gameObject.SetActive(app == App.Album);
            switch (app)
            {
                case App.Timetable: titleText.text = Loc.Get("phone.app.timetable"); bodyText.text = TimetableText(now); break;
                case App.Messages: titleText.text = openThread == null ? Loc.Get("phone.app.messages") : Loc.Get("phone.thread." + openThread); bodyText.text = MessagesText(); break;
                case App.Map: titleText.text = Loc.Get("phone.app.map"); bodyText.text = ""; RefreshMapLabels(now); UpdateMarker(); break;
                case App.Quests: titleText.text = Loc.Get("phone.app.quests"); bodyText.text = QuestsText(); break;
                case App.Achievements: titleText.text = AchievementsTitle(); bodyText.text = AchievementsText(); break;
                case App.Collection: titleText.text = Loc.Get("phone.app.collection"); bodyText.text = CollectionText(); break;
                case App.Reputation: titleText.text = Loc.Get("phone.app.reputation"); bodyText.text = reputation != null ? reputation.PhoneText() + Loc.Get("rep.phone.hint") : Loc.Get("rep.phone.none"); break;
                case App.Album: RefreshAlbum(); break;
            }
            keysText.text = Loc.Get(app == App.Messages ? (openThread == null ? "phone.keys_list" : "phone.keys_thread")
                : app == App.Map ? "phone.keys_map" : app == App.Quests ? "phone.keys_quests" : app == App.Album ? "phone.keys_album" : "phone.keys_app");
            if (open) hintText.text = "";
        }

        void RefreshHint()
        {
            if (!built || !Loc.IsReady || open) return;
            int unread = phone.TotalUnread;
            hintText.text = unread > 0 ? Loc.Get("phone.hint_unread", unread) : Loc.Get("phone.hint");
        }

        string TimetableText(GameTime now)
        {
            sb.Clear();
            var schedule = session.Schedule;
            if (schedule == null) return "";
            sb.AppendLine(Loc.Get("phone.tt.today", Loc.Get(weekdayKeys[(int)now.Weekday]), now.Week));
            bool any = false;
            foreach (var s in schedule.sessions)
            {
                if (s == null || !s.IsOn(now.Weekday)) continue;
                any = true;
                string status;
                bool attended = saveService != null && saveService.Attendance.Has(now.Day, s.courseId);
                int m = now.MinuteOfDay;
                if (attended) status = Loc.Get("phone.tt.attended");
                else if (m >= s.end.Minutes) status = Loc.Get("phone.tt.missed");
                else if (m >= s.start.Minutes) status = Loc.Get("phone.tt.now");
                else status = Loc.Get("phone.tt.upcoming");
                sb.AppendLine(Loc.Get("phone.tt.line", s.start.hour, s.start.minute, s.end.hour, s.end.minute,
                    Loc.Get(s.nameKey), Loc.Get("place." + s.placeId), status));
            }
            if (!any) sb.AppendLine(Loc.Get("phone.tt.free_day"));
            sb.AppendLine();
            sb.AppendLine(Loc.Get("phone.tt.week"));
            for (int d = 0; d < 7; d++)
            {
                sb.Append(Loc.Get(weekdayKeys[d])).Append("  ");
                bool first = true;
                foreach (var s in schedule.sessions)
                {
                    if (s == null || !s.IsOn((Weekday)d)) continue;
                    if (!first) sb.Append(" · ");
                    sb.Append(Loc.Get(s.nameKey));
                    first = false;
                }
                if (first) sb.Append(Loc.Get("phone.tt.none"));
                sb.AppendLine();
            }
            sb.AppendLine();
            sb.Append(Loc.Get("phone.tt.stats", session.Stats.credits, session.Stats.favor));
            return sb.ToString();
        }

        string MessagesText()
        {
            sb.Clear();
            if (openThread == null)
            {
                for (int i = 0; i < PhoneThreads.All.Length; i++)
                {
                    string id = PhoneThreads.All[i];
                    var list = phone.Thread(id);
                    int unread = phone.Unread(id);
                    sb.Append(i == threadIndex ? "▶ " : "   ");
                    sb.Append(Loc.Get("phone.thread." + id));
                    if (unread > 0) sb.Append(Loc.Get("phone.unread_badge", unread));
                    sb.AppendLine();
                    if (list.Count > 0)
                    {
                        var last = list[list.Count - 1];
                        sb.Append("     ").AppendLine(Clip(Loc.Get("phone.preview", Loc.Get(last.senderKey), Loc.Get(last.textKey, last.args)), 22));
                    }
                    sb.AppendLine();
                }
                return sb.ToString();
            }

            var thread = phone.Thread(openThread);
            // Newest messages at the bottom: drop the oldest until the rest and the reply options fit the screen.
            var pending = PendingQuestion(openThread);
            string tail = "";
            if (pending != null)
            {
                sb.AppendLine(Loc.Get("phone.reply_prompt"));
                for (int r = 0; r < pending.replies.Length; r++)
                    sb.Append(r == replyIndex ? "▶ " : "   ").AppendLine(Loc.Get(pending.replies[r].labelKey, pending.replies[r].args ?? System.Array.Empty<object>()));
                tail = sb.ToString();
                sb.Clear();
            }
            int from = Mathf.Max(0, thread.Count - config.messagesShown);
            string body = ThreadBody(thread, from) + tail;
            while (from < thread.Count - 1 && !Fits(body))
            {
                from++;
                body = ThreadBody(thread, from) + tail;
            }
            if (thread.Count == 0) return Loc.Get("phone.empty");
            return body;
        }

        string ThreadBody(System.Collections.Generic.IReadOnlyList<PhoneMessage> thread, int from)
        {
            sb.Clear();
            for (int i = from; i < thread.Count; i++)
            {
                var msg = thread[i];
                sb.AppendLine(Loc.Get("phone.msg_header", Loc.Get(msg.senderKey), msg.time.Hour, msg.time.Minute));
                sb.AppendLine(Loc.Get(msg.textKey, msg.args));
                if (msg.chosen == int.MaxValue) sb.AppendLine(Loc.Get("phone.expired"));
                sb.AppendLine();
            }
            return sb.ToString();
        }

        TextGenerator measure;

        bool Fits(string text)
        {
            var rect = bodyText.rectTransform.rect;
            if (rect.height <= 0f) return true;
            measure ??= new TextGenerator();
            var settings = bodyText.GetGenerationSettings(new Vector2(rect.width, 0f));
            settings.verticalOverflow = VerticalWrapMode.Overflow;
            return measure.GetPreferredHeight(text, settings) / bodyText.pixelsPerUnit <= rect.height;
        }


        static string Clip(string s, int max) => s.Length <= max ? s : s.Substring(0, max) + "…";

        void RefreshMapLabels(GameTime now)
        {
            if (session.Campus == null) return;
            string target = !string.IsNullOrEmpty(session.ManualNavigationPlaceId) ? session.ManualNavigationPlaceId : session.NavigationTargetId;
            if (target == null && session.Schedule != null)
            {
                if (session.Schedule.TryGetCurrent(now, out var cur)) target = cur.placeId;
                else if (session.Schedule.TryGetNext(now, out var next, out var at) && at.Day == now.Day) target = next.placeId;
            }
            for (int i = 0; i < labelPlaces.Count; i++)
            {
                var place = labelPlaces[i];
                var label = placeLabels[i];
                bool isTarget = place.PlaceId == target;
                label.text = isTarget ? Loc.Get("phone.map_target", Loc.Get("place." + place.PlaceId)) : Loc.Get("place." + place.PlaceId);
                label.color = isTarget ? config.warnColor : config.textColor;
            }
        }

        /// <summary>Crop the map around the player at the current zoom; place the marker and labels in the crop.</summary>
        void UpdateMarker()
        {
            if (session.Player == null) return;
            var p = session.Player.position;
            Vector2 uv = WorldToUv(p);
            float z = ZoomLevels[zoomIndex];
            mapCrop = new Rect(Mathf.Clamp(uv.x - z * 0.5f, 0f, 1f - z), Mathf.Clamp(uv.y - z * 0.5f, 0f, 1f - z), z, z);
            mapImage.uvRect = mapCrop;
            playerMarker.anchoredPosition = UvToMap(uv);
            playerMarker.localRotation = Quaternion.Euler(0f, 0f, -session.Player.eulerAngles.y + 45f);
            for (int i = 0; i < labelPlaces.Count; i++)
            {
                Vector2 luv = WorldToUv(labelPlaces[i].transform.position);
                bool visible = mapCrop.Contains(luv);
                var go = placeLabels[i].gameObject;
                if (go.activeSelf != visible) go.SetActive(visible);
                if (visible) placeLabels[i].rectTransform.anchoredPosition = UvToMap(luv);
            }
        }

        Vector2 WorldToUv(Vector3 world) => new Vector2(
            Mathf.InverseLerp(config.mapWorldMin.x, config.mapWorldMax.x, world.x),
            Mathf.InverseLerp(config.mapWorldMin.y, config.mapWorldMax.y, world.z));

        Vector2 UvToMap(Vector2 uv)
        {
            var size = mapRoot.rect.size;
            return new Vector2(((uv.x - mapCrop.x) / mapCrop.width - 0.5f) * size.x, ((uv.y - mapCrop.y) / mapCrop.height - 0.5f) * size.y);
        }

        void ApplySlide()
        {
            float eased = slide * slide * (3f - 2f * slide);
            phoneRoot.anchoredPosition = new Vector2(-config.margin.x, Mathf.Lerp(-config.size.y - 20f, config.margin.y, eased));
            phoneRoot.gameObject.SetActive(slide > 0.001f);
        }

        // ------------------------------------------------------------------ build

        void Build()
        {
            font = UiFont.Create(style.fontNames, style.fontBaseSize, out ownsFont);
            var canvasGo = new GameObject("Phone Canvas", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = style.sortingOrder + 5;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = style.referenceResolution;
            scaler.matchWidthOrHeight = style.matchWidthOrHeight;

            // "[Tab] 手机" hint, bottom-right, visible when closed.
            hintText = UiBuild.CreateText("Hint", canvasGo.transform, font, config.smallFontSize, config.hintColor, TextAnchor.LowerRight, style);
            UiBuild.Place(hintText.rectTransform, new Vector2(1f, 0f), new Vector2(-config.margin.x, 16f), new Vector2(700f, 40f));

            phoneRoot = UiBuild.CreateImage("Phone", canvasGo.transform, config.frameColor).rectTransform;
            UiBuild.Place(phoneRoot, new Vector2(1f, 0f), new Vector2(-config.margin.x, config.margin.y), config.size);
            var screen = UiBuild.CreateImage("Screen", phoneRoot, config.screenColor).rectTransform;
            UiBuild.Stretch(screen);
            screen.offsetMin = new Vector2(14f, 14f);
            screen.offsetMax = new Vector2(-14f, -14f);
            float w = config.size.x - 28f, h = config.size.y - 28f;

            var header = UiBuild.CreateImage("Header", screen, config.headerColor).rectTransform;
            UiBuild.Place(header, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(w, 96f));
            statusText = UiBuild.CreateText("Status", header, font, config.smallFontSize, Color.white, TextAnchor.UpperLeft, null);
            UiBuild.Place(statusText.rectTransform, new Vector2(0f, 1f), new Vector2(16f, -6f), new Vector2(w - 32f, 30f));
            titleText = UiBuild.CreateText("Title", header, font, config.titleFontSize, Color.white, TextAnchor.LowerLeft, null);
            UiBuild.Place(titleText.rectTransform, new Vector2(0f, 0f), new Vector2(16f, 8f), new Vector2(w - 32f, 50f));

            float tabH = 64f;
            bodyText = UiBuild.CreateText("Body", screen, font, config.bodyFontSize, config.textColor, TextAnchor.UpperLeft, null);
            bodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
            bodyText.verticalOverflow = VerticalWrapMode.Truncate;
            bodyText.lineSpacing = 1.05f;
            UiBuild.Place(bodyText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(w - 32f, h - 110f - tabH - 50f));

            // Map: image + labels + player marker.
            mapRoot = UiBuild.CreateRect("Map", screen);
            float mapSide = Mathf.Min(w - 16f, h - 110f - tabH - 60f);
            UiBuild.Place(mapRoot, new Vector2(0.5f, 1f), new Vector2(0f, -104f), new Vector2(mapSide, mapSide));
            mapImage = mapRoot.gameObject.AddComponent<RawImage>();
            mapImage.texture = config.mapTexture;
            mapImage.raycastTarget = false;
            if (config.mapTexture == null) mapImage.color = config.tabBackColor;
            if (session.Campus != null)
                foreach (var place in session.Campus.Places)
                {
                    if (place == null) continue;
                    var label = UiBuild.CreateText($"Label_{place.PlaceId}", mapRoot, font, config.smallFontSize, config.textColor, TextAnchor.MiddleCenter, null);
                    var outline = label.gameObject.AddComponent<Outline>();
                    outline.effectColor = new Color(1f, 1f, 1f, 0.85f);
                    UiBuild.Place(label.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(160f, 24f));
                    placeLabels.Add(label);
                    labelPlaces.Add(place);
                }
            playerMarker = UiBuild.CreateImage("You", mapRoot, config.warnColor).rectTransform;
            UiBuild.Place(playerMarker, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * config.playerMarkerSize);
            var nose = UiBuild.CreateImage("Nose", playerMarker, Color.white).rectTransform;
            UiBuild.Place(nose, new Vector2(1f, 1f), Vector2.zero, Vector2.one * config.playerMarkerSize * 0.4f);

            // Album: a 16:9 photo and its caption.
            albumRoot = UiBuild.CreateRect("Album", screen);
            float photoW = w - 32f, photoH = photoW * 9f / 16f;
            UiBuild.Place(albumRoot, new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(photoW, photoH + 120f));
            albumImage = UiBuild.CreateRect("Photo", albumRoot).gameObject.AddComponent<RawImage>();
            UiBuild.Place(albumImage.rectTransform, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(photoW, photoH));
            albumImage.raycastTarget = false;
            albumCaption = UiBuild.CreateText("Caption", albumRoot, font, config.bodyFontSize, config.textColor, TextAnchor.UpperLeft, null);
            albumCaption.horizontalOverflow = HorizontalWrapMode.Wrap;
            UiBuild.Place(albumCaption.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -photoH - 10f), new Vector2(photoW, 110f));
            albumRoot.gameObject.SetActive(false);

            // Tabs.
            var tabs = UiBuild.CreateRect("Tabs", screen);
            UiBuild.Place(tabs, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(w, tabH));
            tabTexts = new Text[AppCount];
            tabBacks = new Image[AppCount];
            for (int i = 0; i < AppCount; i++)
            {
                tabBacks[i] = UiBuild.CreateImage($"Tab_{i}", tabs, config.tabBackColor);
                UiBuild.Place(tabBacks[i].rectTransform, new Vector2(0f, 0f), new Vector2(i * w / AppCount, 0f), new Vector2(w / AppCount - 2f, tabH));
                tabTexts[i] = UiBuild.CreateText("Label", tabBacks[i].rectTransform, font, config.bodyFontSize, config.textColor, TextAnchor.MiddleCenter, null);
                UiBuild.Stretch(tabTexts[i].rectTransform);
                tabTexts[i].resizeTextForBestFit = true;
                tabTexts[i].resizeTextMinSize = config.smallFontSize - 6;
                tabTexts[i].resizeTextMaxSize = config.bodyFontSize;
            }
            var keys = UiBuild.CreateText("Keys", screen, font, config.smallFontSize - 4, config.mutedColor, TextAnchor.LowerCenter, null);
            UiBuild.Place(keys.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, tabH + 6f), new Vector2(w, 28f));
            keysText = keys;

            built = true;
            slide = 0f;
            ApplySlide();
        }

        Text keysText;

        // ------------------------------------------------------------------ album app

        RectTransform albumRoot;
        RawImage albumImage;
        Text albumCaption;
        Texture2D albumTexture;
        int albumIndex, albumShownIndex = -1, albumShownCount = -1;

        /// <summary>Newest photo first; ↑↓ browse.</summary>
        void RefreshAlbum()
        {
            int n = album != null ? album.Photos.Count : 0;
            titleText.text = Loc.Get("phone.album.title", n);
            bodyText.text = "";
            if (n == 0)
            {
                albumImage.enabled = false;
                albumCaption.text = Loc.Get(album != null ? "phone.album.empty" : "phone.album.none");
                return;
            }
            albumIndex = Mathf.Clamp(albumIndex, 0, n - 1);
            var photo = album.Photos[n - 1 - albumIndex];
            if (albumShownIndex != albumIndex || albumShownCount != n)
            {
                if (albumTexture != null) Destroy(albumTexture);
                albumTexture = album.Load(photo);
                albumShownIndex = albumIndex;
                albumShownCount = n;
            }
            albumImage.texture = albumTexture;
            albumImage.enabled = albumTexture != null;
            albumCaption.text = Loc.Get("phone.album.row", albumIndex + 1, n, album.Caption(photo));
        }

        /// <summary>Test hook: the album app's current photo texture.</summary>
        public Texture AlbumTexture => albumTexture;

        // ------------------------------------------------------------------ quests app

        /// <summary>Quests shown in the app: active first, then offered, then completed.</summary>
        readonly List<CampusRx.Quests.QuestProgress> questRows = new List<CampusRx.Quests.QuestProgress>();

        int QuestCount(CampusRx.Quests.QuestStatus status)
        {
            if (quests == null) return 0;
            int n = 0;
            foreach (var q in quests.All) if (q.status == status) n++;
            return n;
        }

        void CollectQuestRows()
        {
            questRows.Clear();
            if (quests == null) return;
            foreach (var status in new[] { CampusRx.Quests.QuestStatus.Active, CampusRx.Quests.QuestStatus.Offered, CampusRx.Quests.QuestStatus.Completed })
                foreach (bool main in new[] { true, false }) // 主线 first
                    foreach (var q in quests.All)
                        if (q.status == status && (quests.Definition(q.id)?.mainStory ?? false) == main) questRows.Add(q);
            questIndex = questRows.Count == 0 ? 0 : Mathf.Clamp(questIndex, 0, questRows.Count - 1);
        }

        void HandleQuestInput(bool up, bool down, bool submit)
        {
            CollectQuestRows();
            int n = questRows.Count;
            if (n == 0) return;
            if (up) { questIndex = (questIndex + n - 1) % n; Refresh(); }
            if (down) { questIndex = (questIndex + 1) % n; Refresh(); }
            if (submit && questRows[questIndex].status == CampusRx.Quests.QuestStatus.Offered)
                quests.Accept(questRows[questIndex].id); // Changed → Refresh
        }

        string AchievementsTitle()
        {
            int total = achievements != null && achievements.Config != null ? achievements.Config.achievements.Length : 0;
            return Loc.Get("phone.achievements.title", achievements != null ? achievements.UnlockedCount : 0, total);
        }

        string AchievementsText()
        {
            if (achievements == null || achievements.Config == null) return Loc.Get("phone.achievements.none");
            sb.Clear();
            foreach (var a in achievements.Config.achievements)
            {
                if (a == null) continue;
                bool done = achievements.IsUnlocked(a.id);
                if (!done && a.secret) { sb.Append("☆ ").Append(Loc.Get("phone.achievements.secret")).Append('\n'); continue; }
                sb.Append(done ? "★ " : "☆ ").Append(Loc.Get(a.titleKey)).Append("  ·  ").Append(Loc.Get(a.descriptionKey));
                if (!done && a.count > 1) sb.Append("  (").Append(achievements.Progress(a)).Append('/').Append(a.count).Append(')');
                sb.Append('\n');
            }
            return sb.ToString();
        }

        string CollectionText()
        {
            if (collectibles == null || collectibles.Config == null) return Loc.Get("phone.collection.none");
            sb.Clear();
            foreach (var set in collectibles.Config.sets)
            {
                if (set == null) continue;
                sb.Append(Loc.Get("phone.collection.set", Loc.Get("collect.set." + set.id), collectibles.Count(set.id), set.entries.Length)).Append('\n');
                int col = 0;
                foreach (var e in set.entries)
                {
                    if (e == null) continue;
                    bool has = collectibles.Has(set.id, e.id);
                    sb.Append(col == 0 ? "   " : "   ").Append(has ? "● " + Loc.Get($"collect.{set.id}.{e.id}") : "○ ???");
                    if (++col == 4) { sb.Append('\n'); col = 0; }
                }
                if (col != 0) sb.Append('\n');
            }
            sb.Append(Loc.Get("phone.collection.hint"));
            return sb.ToString();
        }

        string QuestsText()
        {
            CollectQuestRows();
            sb.Clear();
            if (questRows.Count == 0)
                return Loc.Get("phone.quests.none");
            for (int i = 0; i < questRows.Count; i++)
            {
                var q = questRows[i];
                var def = quests.Definition(q.id);
                if (def == null) continue;
                bool sel = i == questIndex;
                string state = Loc.Get("phone.quests.status." + q.status.ToString().ToLowerInvariant());
                sb.Append(sel ? "▶ " : "   ");
                if (def.mainStory) sb.Append(Loc.Get("phone.quests.main_prefix"));
                sb.Append(Loc.Get(def.titleKey)).Append("  [").Append(state).Append("]\n");
                if (!sel) continue;
                sb.Append("   ").Append(Loc.Get(def.descriptionKey)).Append('\n');
                var step = quests.CurrentStep(q);
                if (q.status == CampusRx.Quests.QuestStatus.Active && step != null)
                {
                    sb.Append("   ").Append(Loc.Get("phone.quests.objective", Loc.Get(step.objectiveKey)));
                    if (step.kind != CampusRx.Quests.QuestStepKind.InteractAtPlace && step.count > 1)
                        sb.Append(" (").Append(q.count).Append('/').Append(step.count).Append(')');
                    sb.Append('\n');
                }
                sb.Append("   ").Append(Loc.Get("phone.quests.reward", CampusRx.Quests.QuestService.RewardText(def.reward))).Append('\n');
                if (q.status == CampusRx.Quests.QuestStatus.Offered)
                    sb.Append("   ").Append(Loc.Get("phone.quests.accept_hint")).Append('\n');
            }
            return sb.ToString();
        }

#if UNITY_EDITOR
        public void SetBigMap(CampusRx.UI.MapView map) => bigMap = map;

        public void Configure(GameSession owner, PhoneService service, PhoneConfig settings, HudStyle hudStyle, SaveService save, InputActionAsset actions)
        {
            session = owner; phone = service; config = settings; style = hudStyle; saveService = save; inputActions = actions;
        }

        public void SetQuestService(CampusRx.Quests.QuestService service) => quests = service;

        public void SetCollectibles(CampusRx.Exploration.CollectibleService service) => collectibles = service;
#endif
    }
}
