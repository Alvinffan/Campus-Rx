using System.Collections;
using System.IO;
using System.Linq;
using CampusRx.Core;
using CampusRx.Interactions;
using CampusRx.MiniGames;
using CampusRx.MiniGames.Lab;
using CampusRx.MiniGames.Rhythm;
using CampusRx.NPC;
using UnityEngine;
using UnityEditor;
using UnityEngine.AI;

namespace CampusRx.Editor.Automation
{
    /// <summary>
    /// Plays through a school day in the Campus scene (editor Play Mode only): eat lunch, attend a class,
    /// sleep and save, and checks the numbers after each step. Started by EditorBridge "playtest".
    /// Uses Find* freely: test code, not gameplay. Runs as an editor-driven coroutine
    /// (editor scripts can't be attached to scene objects): yield null = next frame, yield a float = wait that many real seconds.
    /// </summary>
    internal sealed class PlaySmokeTest
    {
        GameSession session;
        int failures;
        readonly System.Collections.Generic.Stack<IEnumerator> stack = new System.Collections.Generic.Stack<IEnumerator>();
        double resumeAt;
        /// <summary>When set (EditorBridge "playtest 300 cherry,midterm"), only these sections run after the new game starts.</summary>
        internal static string[] OnlySections;

        public static void Start()
        {
            Application.runInBackground = true; // the editor is usually unfocused while an agent runs this
            var test = new PlaySmokeTest();
            test.stack.Push(test.Run());
            UnityEditor.EditorApplication.update += test.Step;
        }

        void Step()
        {
            if (!Application.isPlaying || stack.Count == 0)
            {
                UnityEditor.EditorApplication.update -= Step;
                return;
            }
            if (UnityEditor.EditorApplication.timeSinceStartup < resumeAt)
                return;
            var top = stack.Peek();
            bool more;
            try
            {
                more = top.MoveNext();
            }
            catch (System.Exception e)
            {
                failures++;
                Debug.LogError($"[Smoke] FAIL exception: {e}");
                stack.Clear();
                return;
            }
            if (!more)
            {
                stack.Pop();
                return;
            }
            switch (top.Current)
            {
                case IEnumerator nested:
                    stack.Push(nested);
                    break;
                case float seconds:
                    resumeAt = UnityEditor.EditorApplication.timeSinceStartup + seconds;
                    break;
            }
        }

        void Check(bool ok, string what)
        {
            if (ok)
                Debug.Log($"[Smoke] PASS {what}");
            else
            {
                failures++;
                Debug.LogError($"[Smoke] FAIL {what}");
            }
        }

        static int shot;

        /// <summary>Game view screenshot to Temp/EditorBridge/shot_N_label.png (for an agent to look at).</summary>
        static IEnumerator Screenshot(string label)
        {
            Directory.CreateDirectory("Temp/EditorBridge");
            string path = $"Temp/EditorBridge/shot_{++shot}_{label}.png";
            ScreenCapture.CaptureScreenshot(path);
            yield return 0.5f;
            Debug.Log($"[Smoke] screenshot {path}");
        }

        IEnumerator WaitWhileBusy()
        {
            double timeout = UnityEditor.EditorApplication.timeSinceStartup + 10.0;
            yield return null;
            while (session.IsBusy && UnityEditor.EditorApplication.timeSinceStartup < timeout)
                yield return null;
            Check(!session.IsBusy, "action finished within 10 s");
        }

        void StandAt(Component target)
        {
            var p = target.transform.position;
            session.TeleportPlayer(new Vector3(p.x, 0.05f, p.z) + target.transform.forward * 1f, 0f);
        }

        /// <summary>Like StandAt, but keeps the target's floor height (the dorm room is on the 3rd floor).</summary>
        void StandOnFloor(Component target)
        {
            var p = target.transform.position;
            session.TeleportPlayer(p + Vector3.up * 0.05f + target.transform.forward * 1f, 0f);
        }

        /// <summary>Walks the player up the dorm staircase (StairPath_* waypoints) with the CharacterController.</summary>
        IEnumerator WalkDormStairs()
        {
            var stairs = GameObject.Find("Dorm_Stairs");
            var player = GameObject.FindWithTag("Player");
            var cc = player != null ? player.GetComponent<CharacterController>() : null;
            Check(stairs != null && cc != null, "dorm staircase and player controller exist");
            if (stairs == null || cc == null) yield break;
            var points = Enumerable.Range(0, stairs.transform.childCount).Select(i => stairs.transform.GetChild(i))
                .Where(t => t.name.StartsWith("StairPath_")).OrderBy(t => int.Parse(t.name.Substring(10))).Select(t => t.position).ToList();
            session.TeleportPlayer(points[0], 0f);
            yield return 0.3f;
            for (int k = 1; k < points.Count; k++)
            {
                for (int step = 0; step < 400; step++)
                {
                    var to = points[k] - player.transform.position;
                    to.y = 0f;
                    if (to.magnitude < 0.15f) break;
                    cc.Move(to.normalized * Mathf.Min(0.06f, to.magnitude) + Vector3.down * 0.03f);
                    yield return null;
                }
            }
            yield return 0.3f;
            float y = player.transform.position.y, want = points[points.Count - 1].y;
            Check(Mathf.Abs(y - want) < 0.4f, $"walked up the dorm stairs to the 3rd floor (y {y:0.00}, want {want:0.00})");
            yield return Screenshot("dorm_stairs_top");
        }

        IEnumerator RunDormChores()
        {
            var chores = Object.FindAnyObjectByType<DormChores>(FindObjectsInactive.Include);
            Check(chores != null, "dorm chores exist");
            if (chores == null)
                yield break;
            var phone = Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>();
            int dormMsgs = phone != null ? phone.Thread(CampusRx.Phone.PhoneThreads.Dorm).Count : 0;
            chores.DebugStartRound();
            int pieces = chores.TrashLeft;
            Check(pieces >= 3, $"chores round puts trash on the floor ({pieces})");
            // Time passes to a reminder slot.
            session.Clock.JumpTo(session.Clock.Now.Next(21 * 60));
            yield return 0.2f;
            int after = phone != null ? phone.Thread(CampusRx.Phone.PhoneThreads.Dorm).Count : 0;
            Check(phone == null || after > dormMsgs, $"a roommate reminds you in the dorm chat ({dormMsgs} -> {after})");
            var piece = Object.FindObjectsByType<DormTrash>().FirstOrDefault();
            if (piece != null)
            {
                StandOnFloor(piece);
                yield return 0.8f;
                yield return Screenshot("dorm_trash");
            }
            int favor = session.Stats.favor;
            foreach (var t in Object.FindObjectsByType<DormTrash>())
                t.Interact(session);
            yield return 0.2f;
            Check(!chores.HasTrash && session.Stats.favor > favor, $"cleaning up raises favor ({favor} -> {session.Stats.favor})");
            Check(chores.NextRoundDay >= session.Clock.Now.Day + 2, $"next round in 2-3 days (day {chores.NextRoundDay})");
            // Skipping a round lowers favor.
            chores.DebugStartRound();
            favor = session.Stats.favor;
            chores.DebugDayChanged(session.Clock.Now.Day + 2);
            Check(!chores.HasTrash && session.Stats.favor < favor, $"skipping cleaning lowers favor ({favor} -> {session.Stats.favor})");
        }

        IEnumerator RunClubStage(string clubId, string shotLabel)
        {
            var stage = Object.FindObjectsByType<ClubStage>().FirstOrDefault(x => x.ClubId == clubId);
            Check(stage != null, $"club stage spot '{clubId}' exists");
            if (stage == null)
                yield break;
            session.Clock.SetTime(new GameTime(session.Clock.Now.Day, 19 * 60));
            if (session.Stats.energy < 40f)
                session.ModifyStats(energy: 60f);
            var stageRoot = stage.transform.parent;
            if (clubId == "band")
            {
                // Stand in the audience area and look at the stage.
                var p = stageRoot.position + stageRoot.forward * 9f;
                session.TeleportPlayer(new Vector3(p.x, 0.05f, p.z), Quaternion.LookRotation(-stageRoot.forward).eulerAngles.y);
                yield return 1.2f;
                yield return Screenshot("club_stage");
            }
            float mood = session.Stats.mood;
            int minutes = session.Clock.Now.MinuteOfDay;
            stage.Interact(session);
            RhythmController rc = null;
            for (float t = 0f; t < 5f && (rc == null || !rc.IsRunning); t += 0.1f)
            {
                rc = Object.FindAnyObjectByType<RhythmController>();
                yield return 0.1f;
            }
            Check(rc != null && rc.IsRunning, $"{clubId}: rhythm game running");
            Check(stage.IsJoined, $"{clubId}: joined the club");
            if (rc == null)
                yield break;
            yield return Screenshot(shotLabel + "_intro");
            rc.DebugAutoPlay = true;
            rc.DebugContinue();
            yield return clubId == "dub" ? 4.5f : 3.5f;
            Check(rc.PhaseName == "Playing" && rc.SongTime > 1f, $"{clubId}: song playing ({rc.PhaseName}, t={rc.SongTime:0.0}, {rc.NoteCount} notes)");
            yield return Screenshot(shotLabel + "_play");
            rc.DebugFinishPerfect();
            yield return 0.4f;
            yield return Screenshot(shotLabel + "_results");
            rc.DebugContinue();
            var clubRunner = Object.FindAnyObjectByType<MiniGameRunner>();
            for (float t = 0f; t < 8f && clubRunner != null && clubRunner.IsRunning; t += 0.1f)
                yield return 0.1f; // the runner unloads the scene, then calls back
            yield return 0.3f;
            Check(session.Stats.mood > mood || session.Stats.mood >= session.StatsConfig.maxMood - 0.01f, $"{clubId}: performing lifts mood ({mood:0} -> {session.Stats.mood:0})");
            Check(session.Clock.Now.MinuteOfDay > minutes, $"{clubId}: performing takes time ({minutes} -> {session.Clock.Now.MinuteOfDay})");
        }

        static IEnumerator PressKey(UnityEngine.InputSystem.Key key)
        {
            var kb = UnityEngine.InputSystem.Keyboard.current ?? UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState(key));
            yield return 0.15f;
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState());
            yield return 0.15f;
        }

        /// <summary>Stand ~1.3 m from <paramref name="target"/> on walkable ground, facing it. False if no such spot.</summary>
        bool StandFacing(Vector3 target, float distance = 1.3f) => StandFacing(target, distance, Vector3.forward);

        // Tries the preferred side first, then the others in 45 degree steps.
        bool StandFacing(Vector3 target, float distance, Vector3 preferred)
        {
            preferred.y = 0f;
            if (preferred.sqrMagnitude < 1e-4f) preferred = Vector3.forward;
            for (int k = 0; k < 8; k++)
            {
                var dir = Quaternion.Euler(0f, (k % 2 == 0 ? k / 2 : -(k + 1) / 2) * 45f, 0f) * preferred.normalized;
                var probe = target + dir * distance;
                if (!NavMesh.SamplePosition(new Vector3(probe.x, target.y, probe.z), out var hit, 0.6f, NavMesh.AllAreas))
                    continue;
                var look = target - hit.position; look.y = 0f;
                session.TeleportPlayer(hit.position + Vector3.up * 0.05f, Quaternion.LookRotation(look).eulerAngles.y);
                return true;
            }
            return false;
        }

        IEnumerator RunSettings()
        {
            var view = Object.FindAnyObjectByType<CampusRx.UI.SettingsView>();
            Check(view != null, "settings menu exists");
            if (view == null) yield break;
            // Snapshot the real options so the test leaves the player's settings alone.
            float master = GameSettings.MasterVolume, music = GameSettings.MusicVolume, fx = GameSettings.EffectsVolume, amb = GameSettings.AmbienceVolume, mouse = GameSettings.MouseSensitivity;
            bool invert = GameSettings.InvertY, full = GameSettings.Fullscreen, vsync = GameSettings.VSync, shadows = GameSettings.Shadows, hints = GameSettings.TutorialHints, navLine = GameSettings.NavigationLine;
            int cap = GameSettings.FrameCapIndex, dist = GameSettings.ViewDistanceIndex;
            string lang = Loc.CurrentLanguage;

            yield return PressKey(UnityEngine.InputSystem.Key.Escape);
            yield return 0.2f;
            var t0 = session.Clock.Now;
            Check(view.IsOpen && session.UiOpen, "Esc opens the settings menu");
            Check(Time.timeScale == 0f && session.Clock.Paused, $"the game pauses while it is open (timeScale {Time.timeScale})");
            yield return Screenshot("settings");
            view.Change(CampusRx.UI.SettingsView.RowIndex("Master"), -1);
            Check(Mathf.Abs(AudioListener.volume - (master - 0.1f)) < 0.02f || master < 0.05f, $"master volume follows the menu ({master:0.00} -> {AudioListener.volume:0.00})");
            for (int i = 0; i < 12; i++) view.Change(CampusRx.UI.SettingsView.RowIndex("Effects"), -1);
            Check(GameSettings.EffectsVolume == 0f, "sound effects can be turned off");
            view.Change(CampusRx.UI.SettingsView.RowIndex("Language"), 1);
            Check(Loc.CurrentLanguage != lang, $"language switches ({lang} -> {Loc.CurrentLanguage})");
            yield return Screenshot("settings_english");
            view.Change(CampusRx.UI.SettingsView.RowIndex("Language"), -1);
            Check(Loc.CurrentLanguage == lang, "language switches back");
            view.Change(CampusRx.UI.SettingsView.RowIndex("Shadows"), 1);
            Check(GameSettings.Shadows != shadows, "shadows toggle");
            yield return 1.5f;
            Check(session.Clock.Now == t0, $"no game time passes while paused ({t0} -> {session.Clock.Now})");
            yield return PressKey(UnityEngine.InputSystem.Key.Escape);
            yield return 0.2f;
            Check(!view.IsOpen && !session.UiOpen && Time.timeScale == 1f && !session.Clock.Paused, "Esc closes it and the game resumes");

            GameSettings.MasterVolume = master; GameSettings.MusicVolume = music; GameSettings.EffectsVolume = fx; GameSettings.AmbienceVolume = amb;
            GameSettings.MouseSensitivity = mouse; GameSettings.InvertY = invert; GameSettings.Fullscreen = full; GameSettings.VSync = vsync;
            GameSettings.Shadows = shadows; GameSettings.TutorialHints = hints; GameSettings.NavigationLine = navLine; GameSettings.FrameCapIndex = cap; GameSettings.ViewDistanceIndex = dist;
            GameSettings.Save();
            view.Apply();
        }

        IEnumerator RunWeather()
        {
            var weather = Object.FindAnyObjectByType<CampusRx.Weather.WeatherService>();
            var shop = Object.FindAnyObjectByType<CampusRx.Shop.ShopService>();
            var window = Object.FindAnyObjectByType<CampusRx.Shop.ShopCounter>();
            Check(weather != null && shop != null && window != null, "weather service exists");
            if (weather == null || shop == null || window == null) yield break;
            int rainyDays = 0;
            for (int d = 0; d < 30; d++) if (weather.ForecastFor(d, out _, out _)) rainyDays++;
            Check(rainyDays >= 3 && rainyDays <= 20 && !weather.ForecastFor(0, out _, out _) && !weather.ForecastFor(1, out _, out _),
                $"some days have showers, the first two are dry ({rainyDays}/30)");
            session.Clock.SetTime(new GameTime(0, 15 * 60));
            Vector3 outside = window.Position + window.transform.forward * 3f;
            if (NavMesh.SamplePosition(outside, out var hit, 3f, NavMesh.AllAreas)) outside = hit.position;
            session.TeleportPlayer(outside + Vector3.up * 0.05f, window.transform.eulerAngles.y + 180f);
            shop.DebugReset();
            weather.DebugForce(true);
            weather.DebugSnap();
            yield return 0.8f;
            var lighting = Object.FindAnyObjectByType<DayLighting>();
            Check(weather.IsRaining && !weather.Indoors && (lighting == null || lighting.Overcast > 0.3f), $"forced shower: raining outdoors, sky overcast ({lighting?.Overcast:0.00})");
            yield return Screenshot("rain");
            var wet = Object.FindAnyObjectByType<CampusRx.Weather.WetSurfaces>();
            Check(wet != null && wet.Wetness > 0f, $"the ground starts getting wet ({wet?.Wetness:0.00})");
            if (wet != null) { wet.DebugSetWetness(1f); yield return 0.2f; yield return Screenshot("rain_wet"); }
            float mood = session.Stats.mood;
            session.Clock.JumpTo(session.Clock.Now.AddMinutes(20));
            yield return 0.3f;
            Check(session.Stats.mood < mood, $"getting wet lowers mood ({mood:0.0} -> {session.Stats.mood:0.0})");
            session.ModifyStats(money: 50);
            var umbrellaItem = shop.Config.items.FirstOrDefault(i => i.id == CampusRx.Weather.WeatherService.UmbrellaId);
            Check(umbrellaItem != null && shop.Buy(umbrellaItem) == CampusRx.Shop.ShopService.BuyResult.Bought, "umbrella bought at the mart");
            yield return 0.4f;
            Check(weather.UmbrellaOpen, "umbrella opens over the player in the rain");
            yield return Screenshot("umbrella");
            mood = session.Stats.mood;
            session.Clock.JumpTo(session.Clock.Now.AddMinutes(20));
            yield return 0.3f;
            Check(session.Stats.mood >= mood - 0.01f, $"with an umbrella the rain doesn't hurt ({mood:0.0} -> {session.Stats.mood:0.0})");
            {
                var brollies = Object.FindObjectsByType<CampusRx.NPC.NpcUmbrella>();
                // Many NPCs are in class at 15:00; walk the clock to the 15:40 break when they're outside.
                session.Clock.JumpTo(session.Clock.Now.Next(15 * 60 + 42));
                for (float t = 0f; t < 8f && !brollies.Any(b => b.IsOpen); t += 0.5f) yield return 0.5f;
                Debug.Log("[Smoke] npc umbrellas: " + string.Join(", ", brollies.Select(b => $"{b.name} hidden {b.GetComponent<CampusRx.NPC.NpcAgent>().IsHidden} open {b.IsOpen}")));
                int open = brollies.Count(b => b.IsOpen);
                Check(brollies.Length > 0 && open > 0, $"NPCs open umbrellas outdoors in the rain ({open} open of {brollies.Length} carried)");
                var openOne = brollies.FirstOrDefault(b => b.IsOpen);
                if (openOne != null)
                {
                    var camGo = new GameObject("_UmbrellaShotCam");
                    var cam = camGo.AddComponent<Camera>();
                    cam.fieldOfView = 50f;
                    var t = openOne.transform;
                    CampusRx.Editor.Automation.SceneShots.Shoot(cam, t.position + t.forward * 4f + t.right * 1.5f + Vector3.up * 2.2f, t.position + Vector3.up * 1.3f, "npc_umbrella.png");
                    Object.Destroy(camGo);
                }
            }
            var dorm = session.Campus.Places.FirstOrDefault(p => p.PlaceId == "dorm_a");
            if (dorm != null)
            {
                session.TeleportPlayer(dorm.Inside + Vector3.up * 0.05f, 0f);
                yield return 0.6f;
                Check(weather.Indoors && !weather.UmbrellaOpen, "indoors: no umbrella, rain muffled");
            }
            weather.DebugForce(null);
            weather.DebugSnap();
            shop.DebugReset();
        }

        IEnumerator RunLibrary()
        {
            var desks = Object.FindObjectsByType<LibraryDesk>();
            var study = desks.FirstOrDefault(d => d.DeskMode == LibraryDesk.Mode.Study);
            var job = desks.FirstOrDefault(d => d.DeskMode == LibraryDesk.Mode.Job);
            var interactor = Object.FindAnyObjectByType<CampusRx.Player.PlayerInteractor>();
            Check(study != null && job != null, "library study and work-study boards exist");
            if (study == null || job == null || interactor == null) yield break;
            LibraryDesk.DebugReset();
            // The reading hall is reachable on foot from the plaza (up the steps, through the glass doors).
            var libPlace = session.Campus.Places.FirstOrDefault(p => p.PlaceId == "library");
            if (libPlace != null)
            {
                var navPath = new NavMeshPath();
                bool walk = NavMesh.SamplePosition(libPlace.Entrance, out var from, 6f, NavMesh.AllAreas)
                            && NavMesh.SamplePosition(study.Position, out var to, 2f, NavMesh.AllAreas)
                            && NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, navPath)
                            && navPath.status == NavMeshPathStatus.PathComplete;
                Check(walk, "walk from the library plaza into the reading hall");
            }
            // 本草馆 exhibits tell facts.
            var exhibits = Object.FindObjectsByType<MuseumExhibit>(FindObjectsSortMode.None);
            Check(exhibits.Length >= 4, $"museum exhibits ({exhibits.Length})");
            if (exhibits.Length > 0)
            {
                var museumPlace = session.Campus.Places.FirstOrDefault(p => p.PlaceId == "museum");
                bool inMuseum = StandFacing(exhibits[0].Position, 1.0f, exhibits[0].transform.forward);
                yield return 0.4f;
                Check(inMuseum && interactor.Current is MuseumExhibit, $"E prompt at a museum exhibit ({(interactor.Current != null ? interactor.Current.name : "none")})");
                yield return PressKey(UnityEngine.InputSystem.Key.E);
                yield return 0.3f;
                yield return Screenshot("museum_exhibit");
            }
            session.Clock.SetTime(new GameTime(0, 18 * 60 + 30));
            session.ModifyStats(energy: 100f);
            bool stood = StandFacing(study.Position, 1.0f, study.transform.forward);
            yield return 0.4f;
            Check(stood && interactor.Current == study, $"E prompt at the study board ({(interactor.Current != null ? interactor.Current.name : "none")})");
            yield return Screenshot("library_boards");
            var t0 = session.Clock.Now; float e0 = session.Stats.energy;
            yield return PressKey(UnityEngine.InputSystem.Key.E);
            yield return WaitWhileBusy();
            Check(session.Clock.Now - t0 >= 90 && session.Stats.energy < e0 && LibraryDesk.StudySessions == 1,
                $"self-study takes 90 min and tires you ({t0} -> {session.Clock.Now}, energy {e0:0} -> {session.Stats.energy:0}, sessions {LibraryDesk.StudySessions})");
            int credits = session.Stats.credits;
            study.Interact(session);
            yield return WaitWhileBusy();
            Check(session.Stats.credits == credits + 1, $"every 2nd study session gives a credit ({credits} -> {session.Stats.credits})");

            session.Clock.SetTime(new GameTime(0, 18 * 60 + 30));
            session.ModifyStats(energy: 100f);
            int money = session.Stats.money;
            job.Interact(session);
            // 整理书籍: play the cart (all right but one), then the shift passes behind the blackout.
            CampusRx.MiniGames.Shelving.ShelvingController shelving = null;
            for (float t = 0f; t < 5f && shelving == null; t += 0.1f)
            {
                yield return 0.1f;
                shelving = Object.FindAnyObjectByType<CampusRx.MiniGames.Shelving.ShelvingController>();
            }
            Check(shelving != null, "the work-study cart opens the shelving mini-game");
            if (shelving != null)
            {
                yield return 0.5f;
                yield return Screenshot("shelving_intro");
                int shelved = 0;
                for (float t = 0f; t < 20f && shelving != null && shelving.IsRunning; t += 0.1f)
                {
                    if (shelving.IsPlaying || shelved == 0)
                    {
                        int right = shelving.DebugCorrectShelf;
                        shelving.DebugShelve(shelved == 1 ? (right + 1) % 6 : right); // one mistake on purpose
                        shelved++;
                        if (shelved == 2) yield return Screenshot("shelving_wrong");
                    }
                    shelving.DebugSkipFeedback();
                    shelving.DebugContinue();
                    yield return 0.1f;
                }
                Check(shelving == null || !shelving.IsRunning, $"the cart is finished ({shelved} books)");
            }
            yield return WaitWhileBusy();
            Check(session.Stats.money > money && job.LastJobPay < 45 + 10, $"work-study pays by the score ({money} -> {session.Stats.money}, paid {job.LastJobPay})");
            money = session.Stats.money;
            session.Clock.SetTime(new GameTime(0, 18 * 60 + 30));
            job.Interact(session);
            yield return WaitWhileBusy();
            Check(session.Stats.money == money && !session.IsBusy, "only one work-study shift a day");
            session.Clock.SetTime(new GameTime(0, 23 * 60));
            job.Interact(session);
            yield return 0.2f;
            Check(!session.IsBusy, "the library is closed late at night");
        }

        IEnumerator RunShop()
        {
            var shop = Object.FindAnyObjectByType<CampusRx.Shop.ShopService>();
            var view = Object.FindAnyObjectByType<CampusRx.UI.ShopView>();
            var window = Object.FindAnyObjectByType<CampusRx.Shop.ShopCounter>();
            var rider = Object.FindAnyObjectByType<CampusRx.Player.BikeRider>();
            var interactor = Object.FindAnyObjectByType<CampusRx.Player.PlayerInteractor>();
            Check(shop != null && view != null && window != null && rider != null, "campus mart, its window and the bike rider exist");
            if (shop == null || view == null || window == null || rider == null || interactor == null) yield break;
            shop.DebugReset();
            bool clockPaused = session.Clock.Paused;
            session.Clock.Paused = true; // keep 12:05: the noon radio test comes later
            session.ModifyStats(money: 300);
            bool stood = StandFacing(window.Position, 1.0f, window.transform.forward);
            yield return 0.4f;
            Check(stood && interactor.Current == window, $"E prompt at the mart window ({(interactor.Current != null ? interactor.Current.name : "none")})");
            yield return PressKey(UnityEngine.InputSystem.Key.E);
            yield return 0.2f;
            Check(view.IsOpen && view.ShownCount >= 10, $"mart list opens ({view.ShownCount} goods)");
            yield return Screenshot("shop");
            int Row(string id) { for (int i = 0; i < view.ShownCount; i++) if (view.Shown[i].id == id) return i; return -1; }
            int money = session.Stats.money; float energy = session.Stats.energy;
            var r = view.Choose(Row("snack_coffee"));
            Check(r == CampusRx.Shop.ShopService.BuyResult.Bought && session.Stats.money < money, $"coffee bought ({r}, money {money} -> {session.Stats.money}, energy {energy:0} -> {session.Stats.energy:0})");
            r = view.Choose(Row("outfit_cap_black"));
            Check(r == CampusRx.Shop.ShopService.BuyResult.Locked, $"the black cap is locked until the thief quest ({r})");
            r = view.Choose(Row("bike"));
            Check(r == CampusRx.Shop.ShopService.BuyResult.Bought && shop.OwnsBike, $"bike bought ({r})");
            r = view.Choose(Row("bike"));
            Check(r == CampusRx.Shop.ShopService.BuyResult.AlreadyOwned, $"bike can't be bought twice ({r})");
            r = view.Choose(Row("outfit_cardigan"));
            Check(r == CampusRx.Shop.ShopService.BuyResult.Bought && CampusRx.Characters.OutfitUnlocks.Has("top_cardigan_wine"), $"cardigan bought and unlocked in the wardrobe ({r})");
            yield return Screenshot("shop_bought");
            yield return PressKey(UnityEngine.InputSystem.Key.Escape);
            yield return 0.3f;
            Check(!view.IsOpen && !session.InputLocked, "Esc leaves the mart");
            var probe = new SaveData();
            shop.SendMessage("OnSaving", probe, SendMessageOptions.DontRequireReceiver);
            Check(probe.flags.Contains("shop.bike") && probe.flags.Contains("shop.outfit_cardigan"), $"purchases saved ({string.Join(",", probe.flags)})");

            // Ride: B outdoors, hold W, compare with walking.
            // Stand in front of the counter, facing away from the shop (open ground towards the path).
            var shopRoot = GameObject.Find("CampusShop");
            Vector3 away = shopRoot != null ? window.Position - shopRoot.transform.position : window.transform.forward;
            away.y = 0f; away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward;
            Vector3 outside = window.Position + away * 3f;
            if (NavMesh.SamplePosition(outside, out var hit, 3f, NavMesh.AllAreas)) outside = hit.position;
            float rideYaw = Quaternion.LookRotation(away).eulerAngles.y;
            session.TeleportPlayer(outside + Vector3.up * 0.05f, rideYaw);
            var orbital = Object.FindAnyObjectByType<Unity.Cinemachine.CinemachineOrbitalFollow>();
            if (orbital != null) orbital.HorizontalAxis.Value = Mathf.Repeat(rideYaw + 180f, 360f) - 180f; // W moves along the camera's view
            yield return 0.3f;
            yield return PressKey(UnityEngine.InputSystem.Key.B);
            yield return 0.2f;
            Check(rider.Riding, "B gets on the bike outdoors");
            var kb = UnityEngine.InputSystem.Keyboard.current ?? UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();
            Vector3 p0 = session.Player.position;
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.W));
            yield return 0.8f;
            yield return Screenshot("bike");
            {
                // Side view of the rider (pedalling pose, frame, wheels).
                var camGo = new GameObject("_BikeShotCam");
                var cam = camGo.AddComponent<Camera>();
                cam.fieldOfView = 40f;
                var pl = session.Player;
                CampusRx.Editor.Automation.SceneShots.Shoot(cam, pl.position + pl.right * 3.2f + pl.forward * 0.6f + Vector3.up * 1.1f, pl.position + Vector3.up * 0.8f, "bike_side.png");
                Object.Destroy(camGo);
            }
            yield return 0.7f;
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState());
            yield return 0.3f;
            float rode = Vector3.Distance(p0, session.Player.position);
            var cfg = UnityEditor.AssetDatabase.LoadAssetAtPath<CampusRx.Player.PlayerConfig>(GreyboxKit.PlayerConfigPath);
            float walk = cfg != null ? cfg.walkSpeed * 1.5f : 3f;
            Check(rode > walk * 1.3f, $"riding is faster than walking ({rode:0.0} m in 1.5 s, walking ~{walk:0.0} m)");
            var dorm = session.Campus.Places.FirstOrDefault(p => p.PlaceId == "dorm_a");
            if (dorm != null)
            {
                session.TeleportPlayer(dorm.Inside + Vector3.up * 0.05f, 0f);
                yield return 0.6f;
                Check(!rider.Riding, "going indoors gets you off the bike");
                yield return PressKey(UnityEngine.InputSystem.Key.B);
                yield return 0.2f;
                Check(!rider.Riding, "no riding indoors");
            }
            shop.DebugReset();
            session.Clock.Paused = clockPaused;
        }

        IEnumerator RunCanteenQueue(CanteenCounter counter, CampusRx.UI.CanteenMenuView menuView)
        {
            var queue = counter.Queue;
            var interactor = Object.FindAnyObjectByType<CampusRx.Player.PlayerInteractor>();
            Check(queue != null, "一食堂 window has a queue");
            if (queue == null || interactor == null) yield break;
            session.Clock.SetTime(new GameTime(0, 12 * 60 + 5));
            bool paused = session.Clock.Paused;
            session.Clock.Paused = true; // the line runs in real time; keep the clock before the 12:10 radio slot
            yield return 0.5f;
            int people = queue.PeopleInLine;
            Check(people >= 3, $"lunch rush: students queue at the window ({people})");
            StandFacing(queue.Position, 2.5f, queue.transform.forward);
            yield return 0.3f;
            yield return Screenshot("canteen_queue");

            // Cutting in: forced to get caught.
            CanteenQueue.DebugCutRoll = 0f;
            int favor = session.Stats.favor, money = session.Stats.money;
            StandAt(counter);
            yield return 0.2f;
            counter.Interact(session);
            yield return 0.3f;
            CanteenQueue.DebugCutRoll = -1f;
            Check(!menuView.IsOpen && session.Stats.favor < favor && session.Stats.money == money, $"cutting in gets called out (favor {favor} -> {session.Stats.favor}, no menu)");

            // Join at the back and wait.
            bool stood = StandFacing(queue.Position, 1.0f, queue.transform.forward);
            yield return 0.4f;
            Check(stood && interactor.Current == queue, $"E prompt to join the line ({(interactor.Current != null ? interactor.Current.name : "none")})");
            yield return PressKey(UnityEngine.InputSystem.Key.E);
            yield return 0.2f;
            int ahead = queue.AheadOfPlayer;
            Check(queue.PlayerQueued && ahead >= 1, $"joined the line ({ahead} ahead)");
            var cfg = UnityEditor.AssetDatabase.LoadAssetAtPath<CanteenQueueConfig>("Assets/_Project/Data/Interactions/CanteenQueueConfig.asset");
            float limit = (ahead + 1) * (cfg != null ? cfg.serveSeconds : 3f) + 15f, waited = 0f;
            bool screenshotTaken = false;
            while (!menuView.IsOpen && waited < limit)
            {
                if (!screenshotTaken && waited > 2f) { screenshotTaken = true; yield return Screenshot("canteen_queue_waiting"); }
                yield return 0.25f;
                waited += 0.25f;
            }
            Check(menuView.IsOpen && !queue.PlayerQueued, $"reached the window and the menu opens (waited {waited:0.0}s for {ahead} people)");
            yield return Screenshot("canteen_queue_turn");
            menuView.Cancel();
            yield return 0.2f;
            Check(queue.PlayerServing && queue.PeopleInLine >= 0, "the window stays the player's while they stand there");

            // Leaving the line with Esc.
            session.TeleportPlayer(queue.transform.position + queue.transform.forward * 8f, 0f);
            yield return 0.3f;
            if (queue.PeopleInLine > 0)
            {
                StandFacing(queue.Position, 1.0f, queue.transform.forward);
                yield return 0.4f;
                if (interactor.Current == queue)
                {
                    yield return PressKey(UnityEngine.InputSystem.Key.E);
                    yield return 0.3f;
                    yield return PressKey(UnityEngine.InputSystem.Key.Escape);
                    yield return 0.3f;
                    var settingsView = Object.FindAnyObjectByType<CampusRx.UI.SettingsView>();
                    Check(!queue.PlayerQueued && !session.InputLocked && (settingsView == null || !settingsView.IsOpen), "Esc leaves the line (and doesn't open settings)");
                }
            }
            session.Clock.Paused = paused;
        }

        IEnumerator RunQuests()
        {
            var quests = Object.FindAnyObjectByType<CampusRx.Quests.QuestService>();
            var interactor = Object.FindAnyObjectByType<CampusRx.Player.PlayerInteractor>();
            var phone = Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>();
            Check(quests != null && interactor != null && phone != null, "quest service, interactor and phone exist");
            if (quests == null || interactor == null || phone == null)
                yield break;
            session.Clock.JumpTo(session.Clock.Now.Next(10 * 60 + 30));
            yield return 0.3f;
            foreach (var id in new[] { "meal", "book", "cats", "senior", "club", "thief", "run", "milktea", "notes", "english", "movie", "market", "birthday" })
            {
                if (id == "english" || id == "movie" || id == "market")
                {
                    // Newer quests: wait for their offer like a player would.
                    var waitDef = quests.Definition(id);
                    for (int k = 0; k < 6 && waitDef != null && quests.Get(id)?.status == CampusRx.Quests.QuestStatus.NotOffered; k++)
                    {
                        session.Clock.JumpTo(session.Clock.Now.Next(waitDef.offerAt.Minutes + 5));
                        yield return 0.3f;
                    }
                }
                if (id == "birthday")
                {
                    while (session.Clock.Now.Day < 4 || (session.Clock.Now.Day == 4 && session.Clock.Now.MinuteOfDay < 18 * 60 + 5)) // Friday evening
                    {
                        session.Clock.JumpTo(session.Clock.Now.Next(18 * 60 + 5));
                        yield return 0.3f;
                    }
                }
                if (id == "milktea")
                {
                    session.Clock.JumpTo(session.Clock.Now.Next(14 * 60 + 35)); // Wednesday
                    yield return 0.3f;
                }
                if (id == "notes")
                {
                    session.Clock.JumpTo(session.Clock.Now.Next(19 * 60 + 5));
                    yield return 0.3f;
                }
                if (id == "thief")
                {
                    session.Clock.JumpTo(session.Clock.Now.Next(13 * 60 + 5));
                    yield return 0.3f;
                }
                if (id == "run")
                {
                    session.Clock.JumpTo(session.Clock.Now.Next(17 * 60 + 5));
                    yield return 0.3f;
                }
                var p = quests.Get(id);
                var def = quests.Definition(id);
                Check(p != null && p.status == CampusRx.Quests.QuestStatus.Offered, $"quest {id}: offered ({p?.status})");
                if (p == null || def == null || p.status != CampusRx.Quests.QuestStatus.Offered)
                    continue;
                Check(phone.Thread(def.phoneThread).Any(m => m.textKey == def.offerTextKey), $"quest {id}: offer message in the {def.phoneThread} chat");
                int money = session.Stats.money, favor = session.Stats.favor;
                Check(quests.Accept(id), $"quest {id}: accepted");
                int guard = 0, lastStep = -1, cat = 0;
                var cats = Object.FindObjectsByType<CampusRx.Wildlife.CampusCat>();
                while (p.status == CampusRx.Quests.QuestStatus.Active && guard++ < 16)
                {
                    var step = quests.CurrentStep(p);
                    if (step.kind == CampusRx.Quests.QuestStepKind.InteractAtPlace)
                    {
                        bool marker = quests.TryGetSpotPosition(out var at);
                        Check(marker, $"quest {id} step {p.step + 1}: marker at {step.placeId}");
                        Check(session.NavigationTargetId == step.placeId, $"quest {id} step {p.step + 1}: phone map points to {step.placeId} ({session.NavigationTargetId})");
                        if (!marker) break;
                        bool stood = StandFacing(at);
                        Check(stood, $"quest {id} step {p.step + 1}: marker reachable on foot");
                        yield return 0.5f;
                        Check(interactor.Current is CampusRx.Quests.QuestSpot, $"quest {id} step {p.step + 1}: E prompt shows at the marker ({(interactor.Current != null ? interactor.Current.name : "none")})");
                        if (p.step != lastStep)
                        {
                            lastStep = p.step;
                            yield return Screenshot($"quest_{id}_{p.step + 1}");
                        }
                        yield return PressKey(UnityEngine.InputSystem.Key.E);
                    }
                    else if (step.eventId == "cat.pet")
                    {
                        while (cat < cats.Length && (cats[cat] == null || !cats[cat].IsAvailable(session))) cat++;
                        if (cat >= cats.Length) break;
                        bool stoodCat = StandFacing(cats[cat].transform.position, 1.0f);
                        cat++;
                        yield return 0.4f;
                        Debug.Log($"[Smoke] cat {cat}: stood {stoodCat}, prompt {(interactor.Current != null ? interactor.Current.name : "none")}, locked {session.InputLocked}");
                        if (interactor.Current is CampusRx.Wildlife.CampusCat)
                            yield return PressKey(UnityEngine.InputSystem.Key.E);
                    }
                    else if (step.eventId == "thief.photo")
                    {
                        var thief = Object.FindAnyObjectByType<CampusRx.Errands.DeliveryThief>();
                        Check(thief != null, "delivery thief exists");
                        if (thief == null) break;
                        for (float t = 0f; t < 3f && !thief.IsAvailable(session); t += 0.1f)
                            yield return 0.1f;
                        Check(thief.IsVisible, "thief: shows up near the rack during the photo step");
                        if (thief.TimesSpooked == 0)
                        {
                            // Walking up from the front spooks him.
                            StandFacing(thief.transform.position, 1.5f, thief.transform.forward);
                            yield return 0.6f;
                            Check(thief.TimesSpooked > 0 && thief.IsFleeing, $"thief: approaching from the front spooks him (spooked {thief.TimesSpooked})");
                        }
                        Debug.Log($"[Smoke] thief spooked {thief.TimesSpooked} times before the photo");
                        // He keeps walking: try a few times to get behind him while he is calm.
                        for (int attempt = 0; attempt < 4; attempt++)
                        {
                            for (float t = 0f; t < 20f && !thief.IsAvailable(session); t += 0.2f)
                                yield return 0.2f;
                            StandFacing(thief.transform.position, 1.2f, -thief.transform.forward);
                            yield return 0.25f;
                            if (interactor.Current is CampusRx.Errands.DeliveryThief) break;
                            Debug.Log($"[Smoke] thief photo attempt {attempt + 1}: prompt {(interactor.Current != null ? interactor.Current.name : "none")}, available {thief.IsAvailable(session)}");
                        }
                        Check(interactor.Current is CampusRx.Errands.DeliveryThief, $"thief: photo prompt from behind ({(interactor.Current != null ? interactor.Current.name : "none")})");
                        yield return Screenshot("quest_thief_photo");
                        if (interactor.Current is CampusRx.Errands.DeliveryThief)
                            yield return PressKey(UnityEngine.InputSystem.Key.E);
                        else
                            CampusRx.Quests.QuestEvents.Raise(step.eventId);
                    }
                    else
                    {
                        // Other world events (club show ...) are covered by their own tests; raise them here.
                        CampusRx.Quests.QuestEvents.Raise(step.eventId);
                    }
                    yield return 0.3f;
                }
                Check(p.status == CampusRx.Quests.QuestStatus.Completed, $"quest {id}: completed ({p.status}, step {p.step}, count {p.count})");
                Check(session.Stats.money - money >= def.reward.money && session.Stats.favor - favor == def.reward.favor, // achievements may add a bonus
                    $"quest {id}: reward paid (money {money} -> {session.Stats.money}, favor {favor} -> {session.Stats.favor})");
                Check(string.IsNullOrEmpty(def.thanksTextKey) || phone.Thread(def.phoneThread).Any(m => m.textKey == def.thanksTextKey), $"quest {id}: thank-you message");
            }
            Check(!quests.TryGetSpotPosition(out _) || (quests.Definition(quests.SpotQuestId)?.mainStory ?? false),
                $"no side-quest marker left once all side quests are done ({quests.SpotQuestId ?? "none"})");
        }

        IEnumerator RunWeeklyTest()
        {
            var test = Object.FindAnyObjectByType<CampusRx.Exams.WeeklyTest>();
            var seat = Object.FindObjectsByType<ClassroomSeat>().FirstOrDefault(x => x.PlaceId == "teaching");
            Check(test != null && seat != null, "weekly test service and a teaching seat exist");
            if (test == null || seat == null || test.Config == null) yield break;
            bool paused = session.Clock.Paused;
            var cfg = test.Config;
            var course = session.Schedule.sessions.FirstOrDefault(s => s != null && s.courseId == cfg.courseId && s.IsOn(cfg.weekday));
            Check(course != null, $"weekly test course {cfg.courseId} is on the timetable");
            if (course == null) yield break;
            int day = 7 + (int)cfg.weekday; // week 1
            session.Clock.SetTime(new GameTime(day, course.start.Minutes - 2));
            session.Clock.Paused = true;
            yield return 0.1f;
            test.DebugReset(2);
            session.ModifyStats(energy: 100f);
            Check(test.IsTest(course, day) && test.HintsNow == Mathf.Min(cfg.maxHints, 2 * cfg.hintsPerStudy),
                $"test day recognised, 2 study sessions -> {test.HintsNow} hints");
            int credits = session.Stats.credits;
            seat.Interact(session);
            CampusRx.MiniGames.ClassQuiz.QuizController quiz = null;
            for (float t = 0f; t < 6f && (quiz == null || quiz.Phase == CampusRx.MiniGames.ClassQuiz.QuizPhase.Idle); t += 0.1f)
            {
                quiz = Object.FindAnyObjectByType<CampusRx.MiniGames.ClassQuiz.QuizController>();
                yield return 0.1f;
            }
            Check(quiz != null && quiz.Phase == CampusRx.MiniGames.ClassQuiz.QuizPhase.Intro, "weekly test opens");
            if (quiz == null) { session.Clock.Paused = paused; yield break; }
            {
                int expect = test.IsMidterm(day) ? Object.FindAnyObjectByType<CampusRx.Events.MidtermWeek>().Config.examQuestions : cfg.questionCount;
                Check(quiz.QuestionCount == expect, $"weekly test has {expect} questions ({quiz.QuestionCount}{(test.IsMidterm(day) ? ", 期中考试" : "")})");
            }
            yield return Screenshot("exam_intro");
            yield return 0.5f;
            yield return PressKey(UnityEngine.InputSystem.Key.Space);
            int crossed = 0;
            for (int q = 0; q < quiz.QuestionCount; q++)
            {
                for (float t = 0f; t < 3f && quiz.Phase != CampusRx.MiniGames.ClassQuiz.QuizPhase.Question; t += 0.1f) yield return 0.1f;
                yield return 0.5f;
                if (quiz.DebugEliminatedSlot >= 0) crossed++;
                if (q == 0) yield return Screenshot("exam_question");
                var key = UnityEngine.InputSystem.Key.Digit1 + quiz.DebugCorrectSlot;
                yield return PressKey(key);
                yield return 0.5f;
                yield return PressKey(UnityEngine.InputSystem.Key.Space);
            }
            for (float t = 0f; t < 3f && quiz.Phase != CampusRx.MiniGames.ClassQuiz.QuizPhase.Summary; t += 0.1f) yield return 0.1f;
            yield return 0.5f;
            yield return PressKey(UnityEngine.InputSystem.Key.Space);
            yield return WaitWhileBusy();
            yield return 0.5f;
            Check(crossed == test.HintsNow, $"revision crosses out one option on {crossed} questions (expected {test.HintsNow})");
            Check(test.LastGrade == "A" && test.DoneThisWeek && session.Stats.credits >= credits + cfg.creditsA,
                $"all right -> grade A and credits ({test.LastGrade}, {credits} -> {session.Stats.credits})");
            Check(!test.IsTest(course, day), "only one weekly test a week");
            var ach = Object.FindAnyObjectByType<CampusRx.Achievements.AchievementService>();
            if (ach != null) Check(ach.IsUnlocked("exam_ace"), "an A unlocks the exam_ace achievement");

            // Next week: skip it.
            test.DebugReset(0);
            credits = session.Stats.credits;
            session.Clock.SetTime(new GameTime(day + 7, course.end.Minutes + 5));
            yield return 0.3f;
            Check(test.LastGrade == "-" && session.Stats.credits == credits + cfg.missedCredits,
                $"skipping the weekly test costs credits ({test.LastGrade}, {credits} -> {session.Stats.credits})");
            session.Clock.Paused = paused;
        }

        IEnumerator RunParcel()
        {
            var parcels = Object.FindAnyObjectByType<CampusRx.Errands.ParcelService>();
            var shelf = Object.FindAnyObjectByType<CampusRx.Errands.ParcelShelf>();
            var phone = Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>();
            var test = Object.FindAnyObjectByType<CampusRx.Exams.WeeklyTest>();
            var interactor = Object.FindAnyObjectByType<CampusRx.Player.PlayerInteractor>();
            Check(parcels != null && shelf != null && phone != null && interactor != null, "parcel service and the station shelf exist");
            if (parcels == null || shelf == null || phone == null || interactor == null) yield break;
            bool paused = session.Clock.Paused;
            session.Clock.SetTime(new GameTime(0, 16 * 60));
            session.Clock.Paused = true;
            yield return 0.1f;
            parcels.DebugReset();
            int bonus = test != null ? test.BonusHints : 0;
            parcels.DebugArrive("revision_book");
            Check(parcels.WaitingCount == 1 && phone.Thread(CampusRx.Phone.PhoneThreads.Errand).Any(m => m.textKey == "parcel.arrived"),
                "a parcel arrives with a pickup code in the errand chat");
            bool stood = StandFacing(shelf.Position, 1.0f, -shelf.transform.forward);
            yield return 0.5f;
            Check(stood && interactor.Current == shelf, $"E prompt at the parcel shelf ({(interactor.Current != null ? interactor.Current.name : "none")})");
            yield return Screenshot("parcel_station");
            yield return PressKey(UnityEngine.InputSystem.Key.E);
            yield return 0.3f;
            Check(parcels.WaitingCount == 0 && (test == null || test.BonusHints == bonus + 1),
                $"parcel collected; the revision book helps the next weekly test (hints {bonus} -> {test?.BonusHints})");
            parcels.DebugArrive("red_packet");
            session.Clock.SetTime(new GameTime(0, 22 * 60));
            yield return 0.1f;
            shelf.Interact(session);
            Check(parcels.WaitingCount == 1, "the station is closed at night");
            session.Clock.SetTime(new GameTime(0, 16 * 60));
            int money = session.Stats.money;
            shelf.Interact(session);
            Check(parcels.WaitingCount == 0 && session.Stats.money == money + 50, $"grandma's red envelope ({money} -> {session.Stats.money})");
            parcels.DebugReset();
            session.Clock.Paused = paused;
        }

        IEnumerator RunCurfew()
        {
            var curfew = Object.FindAnyObjectByType<DormCurfew>();
            var phone = Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>();
            var dorm = session.Campus.Places.FirstOrDefault(p => p.PlaceId == "dorm_a");
            Check(curfew != null && phone != null && dorm != null, "dorm curfew service exists");
            if (curfew == null || phone == null || dorm == null) yield break;
            bool paused = session.Clock.Paused;
            session.Clock.SetTime(new GameTime(0, 22 * 60 + 45));
            session.Clock.Paused = true;
            Vector3 away = dorm.Entrance - dorm.transform.position; away.y = 0f;
            Vector3 outside = dorm.Entrance + away.normalized * 6f;
            if (NavMesh.SamplePosition(outside, out var hit, 4f, NavMesh.AllAreas)) outside = hit.position;
            session.TeleportPlayer(outside + Vector3.up * 0.05f, 0f);
            curfew.DebugReset();
            yield return 0.8f;
            Check(phone.Thread(CampusRx.Phone.PhoneThreads.Dorm).Any(m => m.textKey == "curfew.reminder"), "still out at 22:45: a roommate reminds you of the curfew");
            session.Clock.SetTime(new GameTime(0, 23 * 60 + 20));
            yield return 0.6f;
            int late = curfew.LateCount; float mood = session.Stats.mood;
            session.TeleportPlayer(dorm.Inside + Vector3.up * 0.05f, 0f);
            yield return 0.8f;
            Check(curfew.LateCount == late + 1 && session.Stats.mood < mood, $"back after 23:00: the dorm auntie scolds you ({late} -> {curfew.LateCount}, mood {mood:0} -> {session.Stats.mood:0})");
            session.TeleportPlayer(outside + Vector3.up * 0.05f, 0f);
            yield return 0.6f;
            session.TeleportPlayer(dorm.Inside + Vector3.up * 0.05f, 0f);
            yield return 0.6f;
            Check(curfew.LateCount == late + 1, "only one late-return penalty a night");
            session.Clock.Paused = paused;
        }

        /// <summary>中药学基础 → 抓药: the teaching seats are wired, one slip is weighed (one herb off on purpose).</summary>
        IEnumerator RunDispensary()
        {
            var def = UnityEditor.AssetDatabase.LoadAssetAtPath<MiniGameDefinition>(CampusRx.Editor.MiniGames.DispensarySceneBuilder.DefinitionPath);
            var seat = Object.FindObjectsByType<ClassroomSeat>().FirstOrDefault(x => x.PlaceId == "teaching");
            var games = seat != null ? new UnityEditor.SerializedObject(seat).FindProperty("courseGames") : null;
            Check(def != null && games != null && games.arraySize > 0 &&
                  games.GetArrayElementAtIndex(0).FindPropertyRelative("courseId").stringValue == "tcm_basics" &&
                  games.GetArrayElementAtIndex(0).FindPropertyRelative("game").objectReferenceValue == def,
                "teaching seats run 抓药 for 中药学基础");
            var runner = Object.FindAnyObjectByType<MiniGameRunner>();
            if (runner == null || def == null)
                yield break;
            MiniGameResult result = null;
            bool started = runner.TryRun(def, new MiniGameRequest(def.id, "tcm_basics", "course.tcm_basics", 1, 11), r => result = r);
            Check(started, "dispensary game starts");
            if (!started)
                yield break;
            CampusRx.MiniGames.Dispensary.DispensaryController game = null;
            for (float t = 0f; t < 5f && (game == null || !game.IsRunning); t += 0.1f)
            {
                game = Object.FindAnyObjectByType<CampusRx.MiniGames.Dispensary.DispensaryController>();
                yield return 0.1f;
            }
            Check(game != null && game.IsRunning, "dispensary game running");
            if (game == null)
                yield break;
            yield return Screenshot("dispensary_intro");
            var items = game.Formula.items;
            // A drawer that is not on the slip first.
            var config = UnityEditor.AssetDatabase.LoadAssetAtPath<CampusRx.MiniGames.Dispensary.DispensaryConfig>(CampusRx.Editor.MiniGames.DispensarySceneBuilder.ConfigPath);
            var stray = config.herbs.First(h => items.All(it => it.herbId != h.id));
            game.DebugOpen(stray.id);
            yield return 0.2f;
            Check(game.IsRunning && !game.IsWeighing, $"a drawer not on the slip does not open the scale ({stray.id})");
            yield return Screenshot("dispensary_wrong");
            game.DebugSkipFeedback();
            yield return 0.1f;
            for (int i = 0; i < items.Length; i++)
            {
                game.DebugOpen(items[i].herbId);
                yield return 0.15f;
                if (i == 0) yield return Screenshot("dispensary_weigh");
                Check(game.IsWeighing, $"opening {items[i].herbId} starts weighing");
                game.DebugWeigh(i == items.Length - 1 ? items[i].grams + 5f : items[i].grams + 0.2f); // last one way off
                yield return 0.1f;
                game.DebugSkipFeedback();
                yield return 0.1f;
            }
            yield return Screenshot("dispensary_summary");
            int expected = (items.Length - 1) * 2;
            Check(game.Points == expected, $"dispensary scores perfect weighings 2 and a wrong one 0 ({game.Points}/{game.MaxPoints}, expected {expected})");
            int credits = session.Stats.credits;
            game.DebugContinue();
            for (float t = 0f; t < 5f && result == null; t += 0.1f)
                yield return 0.1f;
            Check(result != null && result.Completed && result.maxScore == items.Length * 2 && session.Stats.credits >= credits,
                $"dispensary reports its result ({result?.score}/{result?.maxScore}, credits {credits} -> {session.Stats.credits})");
        }

        IEnumerator RunVocab()
        {
            var def = UnityEditor.AssetDatabase.LoadAssetAtPath<MiniGameDefinition>(CampusRx.Editor.MiniGames.VocabSceneBuilder.DefinitionPath);
            var seat = Object.FindObjectsByType<ClassroomSeat>().FirstOrDefault(x => x.PlaceId == "teaching");
            var games = seat != null ? new UnityEditor.SerializedObject(seat).FindProperty("courseGames") : null;
            bool wired = false;
            if (games != null)
                for (int i = 0; i < games.arraySize; i++)
                    wired |= games.GetArrayElementAtIndex(i).FindPropertyRelative("courseId").stringValue == "english" &&
                             games.GetArrayElementAtIndex(i).FindPropertyRelative("game").objectReferenceValue == def;
            Check(def != null && wired, "teaching seats run the card match for 药学英语");
            var runner = Object.FindAnyObjectByType<MiniGameRunner>();
            if (runner == null || def == null) yield break;
            MiniGameResult result = null;
            bool started = runner.TryRun(def, new MiniGameRequest(def.id, "english", "course.english", 1, 7), r => result = r);
            Check(started, "card match starts");
            if (!started) yield break;
            CampusRx.MiniGames.Vocab.VocabController game = null;
            for (float t = 0f; t < 5f && (game == null || !game.IsRunning); t += 0.1f)
            {
                game = Object.FindAnyObjectByType<CampusRx.MiniGames.Vocab.VocabController>();
                yield return 0.1f;
            }
            Check(game != null && game.IsRunning && game.CardCount == 16, $"card match running with 16 cards ({game?.CardCount})");
            if (game == null || !game.IsRunning) yield break;
            yield return Screenshot("vocab_intro");
            // One miss first: card 0 and a card that is not its partner.
            int wrong = game.PartnerOf(0) == 1 ? 2 : 1;
            game.DebugFlip(0);
            game.DebugFlip(wrong);
            yield return 0.2f;
            Check(game.Mistakes == 1 && game.IsFaceUp(0) && !game.IsMatched(0), "a wrong pair shows and counts a miss");
            yield return Screenshot("vocab_miss");
            var done = new bool[game.CardCount];
            int shots = 0;
            for (int i = 0; i < game.CardCount; i++)
            {
                if (done[i]) continue;
                int j = game.PartnerOf(i);
                game.DebugFlip(i);
                game.DebugFlip(j);
                done[i] = done[j] = true;
                if (++shots == 4) { yield return 0.1f; yield return Screenshot("vocab_play"); }
            }
            yield return 0.2f;
            Check(game.PairsFound == 8 && game.Points == game.MaxPoints, $"finding every pair scores full ({game.Points}/{game.MaxPoints}, one free miss)");
            yield return Screenshot("vocab_summary");
            game.DebugContinue();
            for (float t = 0f; t < 5f && result == null; t += 0.1f)
                yield return 0.1f;
            Check(result != null && result.Completed && result.score == 16, $"card match reports its result ({result?.score}/{result?.maxScore})");
        }

        IEnumerator RunDrugSort()
        {
            var def = UnityEditor.AssetDatabase.LoadAssetAtPath<MiniGameDefinition>(CampusRx.Editor.MiniGames.DrugSortSceneBuilder.DefinitionPath);
            var seat = Object.FindObjectsByType<ClassroomSeat>().FirstOrDefault(x => x.PlaceId == "teaching");
            var games = seat != null ? new UnityEditor.SerializedObject(seat).FindProperty("courseGames") : null;
            bool wired = false;
            if (games != null)
                for (int i = 0; i < games.arraySize; i++)
                    wired |= games.GetArrayElementAtIndex(i).FindPropertyRelative("courseId").stringValue == "pharmacology" &&
                             games.GetArrayElementAtIndex(i).FindPropertyRelative("game").objectReferenceValue == def;
            Check(def != null && wired, "teaching seats run 药物归类 for 药理学");
            var runner = Object.FindAnyObjectByType<MiniGameRunner>();
            if (runner == null || def == null) yield break;
            MiniGameResult result = null;
            bool started = runner.TryRun(def, new MiniGameRequest(def.id, "pharmacology", "course.pharmacology", 1, 7), r => result = r);
            Check(started, "drug sort starts");
            if (!started) yield break;
            CampusRx.MiniGames.DrugSort.DrugSortController game = null;
            for (float t = 0f; t < 5f && (game == null || !game.IsRunning); t += 0.1f)
            {
                game = Object.FindAnyObjectByType<CampusRx.MiniGames.DrugSort.DrugSortController>();
                yield return 0.1f;
            }
            Check(game != null && game.IsRunning && game.CardCount == 12 && game.BinCount == 4, $"drug sort running with 12 cards in 4 bins ({game?.CardCount}, {game?.BinCount})");
            if (game == null || !game.IsRunning) yield break;
            yield return Screenshot("drugsort_intro");
            game.DebugStart();
            yield return 1.2f; // let the first card fall a little
            Check(game.IsFalling, "the first card is falling");
            yield return Screenshot($"drugsort_fall_{game.CurrentId}");
            int n = game.CardCount;
            for (int c = 0; c < n; c++)
            {
                if (c > 0) game.DebugContinue();
                yield return 0.05f;
                int pick = c == n - 1 ? (game.CorrectBin + 1) % game.BinCount : game.CorrectBin; // last one wrong
                game.DebugSort(pick, c == 1 ? 0.8f : 0.1f);                                     // 2nd one late
                yield return 0.05f;
                if (c == 0) yield return Screenshot("drugsort_feedback");
            }
            game.DebugContinue();
            yield return 0.2f;
            int expected = (n - 2) * 2 + 1;
            Check(game.Points == expected, $"drug sort: early right = 2, late right = 1, wrong = 0 ({game.Points}/{game.MaxPoints}, expected {expected})");
            yield return Screenshot("drugsort_summary");
            game.DebugContinue();
            for (float t = 0f; t < 5f && result == null; t += 0.1f)
                yield return 0.1f;
            Check(result != null && result.Completed && result.score == expected, $"drug sort reports its result ({result?.score}/{result?.maxScore})");
        }

        IEnumerator RunOrganic()
        {
            var def = UnityEditor.AssetDatabase.LoadAssetAtPath<MiniGameDefinition>(CampusRx.Editor.MiniGames.OrganicSceneBuilder.DefinitionPath);
            var seat = Object.FindObjectsByType<ClassroomSeat>().FirstOrDefault(x => x.PlaceId == "teaching");
            var games = seat != null ? new UnityEditor.SerializedObject(seat).FindProperty("courseGames") : null;
            bool wired = false;
            if (games != null)
                for (int i = 0; i < games.arraySize; i++)
                    wired |= games.GetArrayElementAtIndex(i).FindPropertyRelative("courseId").stringValue == "organic_chem" &&
                             games.GetArrayElementAtIndex(i).FindPropertyRelative("game").objectReferenceValue == def;
            Check(def != null && wired, "teaching seats run 结构式识别 for 有机化学");
            var runner = Object.FindAnyObjectByType<MiniGameRunner>();
            if (runner == null || def == null) yield break;
            MiniGameResult result = null;
            bool started = runner.TryRun(def, new MiniGameRequest(def.id, "organic_chem", "course.organic_chem", 1, 5), r => result = r);
            Check(started, "structure game starts");
            if (!started) yield break;
            CampusRx.MiniGames.Organic.OrganicController game = null;
            for (float t = 0f; t < 5f && (game == null || !game.IsRunning); t += 0.1f)
            {
                game = Object.FindAnyObjectByType<CampusRx.MiniGames.Organic.OrganicController>();
                yield return 0.1f;
            }
            Check(game != null && game.IsRunning && game.QuestionCount == 8, $"structure game running with 8 questions ({game?.QuestionCount})");
            if (game == null || !game.IsRunning) yield break;
            yield return Screenshot("organic_intro");
            int n = game.QuestionCount;
            for (int q = 0; q < n; q++)
            {
                if (q == 0) game.DebugStart(); else game.DebugContinue();
                yield return 0.1f;
                Check(q > 0 || game.DrawnBonds > 0, $"the first structure is drawn ({game.CurrentId}, {game.DrawnBonds} bonds)");
                if (q < 3) yield return Screenshot($"organic_q{q}_{game.CurrentId}");
                int pick = q == n - 1 ? (game.CorrectOption + 1) % 4 : game.CorrectOption; // last one wrong
                game.DebugAnswer(pick, q == 1 ? 6f : 1f);                                  // 2nd one slow
                yield return 0.1f;
                if (q == 0) yield return Screenshot("organic_feedback");
            }
            game.DebugContinue();
            yield return 0.2f;
            int expected = (n - 2) * 2 + 1;
            Check(game.Points == expected, $"fast right = 2, slow right = 1, wrong = 0 ({game.Points}/{game.MaxPoints}, expected {expected})");
            yield return Screenshot("organic_summary");
            game.DebugContinue();
            for (float t = 0f; t < 5f && result == null; t += 0.1f)
                yield return 0.1f;
            Check(result != null && result.Completed && result.score == expected, $"structure game reports its result ({result?.score}/{result?.maxScore})");
        }

        IEnumerator RunLabGame(string course = "pharmaceutics_lab", string expectId = null, string shotPrefix = "lab")
        {
            var labDef = UnityEditor.AssetDatabase.LoadAssetAtPath<MiniGameDefinition>(CampusRx.Editor.MiniGames.LabSceneBuilder.DefinitionPath);
            var labSeat = Object.FindObjectsByType<ClassroomSeat>().FirstOrDefault(x => x.PlaceId == "lab");
            Check(labSeat != null && labDef != null &&
                  new UnityEditor.SerializedObject(labSeat).FindProperty("classQuiz").objectReferenceValue == labDef,
                "lab benches run the lab experiment");
            var runner = Object.FindAnyObjectByType<MiniGameRunner>();
            if (runner == null || labDef == null)
                yield break;
            MiniGameResult result = null;
            int credits = session.Stats.credits;
            bool started = runner.TryRun(labDef, new MiniGameRequest(labDef.id, course, "course." + course, 1, 7), r => result = r);
            Check(started, "lab game starts");
            if (!started)
                yield break;
            LabController lab = null;
            for (float t = 0f; t < 5f && (lab == null || !lab.IsRunning); t += 0.1f)
            {
                lab = Object.FindAnyObjectByType<LabController>();
                yield return 0.1f;
            }
            Check(lab != null && lab.IsRunning, "lab game running");
            if (lab == null)
                yield break;
            if (expectId != null)
                Check(lab.Experiment.id == expectId, $"{course} runs the {expectId} experiment ({lab.Experiment.id})");
            yield return Screenshot(shotPrefix + "_intro");
            lab.DebugContinue();
            yield return 0.2f;
            int steps = lab.Experiment.steps.Length;
            for (int i = 0; i < steps; i++)
            {
                var step = lab.Experiment.steps[i];
                if (i < 2)
                    yield return Screenshot(shotPrefix + "_step" + i);
                if (step.kind == LabStepKind.Measure)
                    lab.DebugMeasure(step.target);
                else
                    lab.DebugChoose(step.correctIndex);
                yield return 0.2f;
                if (i == 1)
                    yield return Screenshot(shotPrefix + "_feedback");
                lab.DebugContinue();
                yield return 0.2f;
            }
            yield return Screenshot(shotPrefix + "_summary");
            lab.DebugContinue();
            for (float t = 0f; t < 5f && result == null; t += 0.1f)
                yield return 0.1f;
            Check(result != null && result.Completed && result.score == result.maxScore,
                $"lab game perfect run scores full ({result?.score}/{result?.maxScore})");
            Check(session.Stats.credits > credits, $"lab game gives credits ({credits} -> {session.Stats.credits})");
        }

        IEnumerator RunStoryAndExploration()
        {
            var col = Object.FindAnyObjectByType<CampusRx.Exploration.CollectibleService>();
            var qs = Object.FindAnyObjectByType<CampusRx.Quests.QuestService>();
            Check(col != null && qs != null, "collectible service and quest service exist");
            if (col == null || qs == null) yield break;
            var pickups = Object.FindObjectsByType<CampusRx.Exploration.Collectible>(FindObjectsSortMode.None);
            var spots = Object.FindObjectsByType<CampusRx.Exploration.DiscoverySpot>(FindObjectsSortMode.None);
            int pages = pickups.Count(p => p.SetId == "pages"), herbs = pickups.Count(p => p.SetId == "herbs");
            Check(pages == col.Total("pages") && herbs == col.Total("herbs") && spots.Length == col.Total("spots"),
                $"all collectibles placed (pages {pages}/{col.Total("pages")}, herbs {herbs}/{col.Total("herbs")}, spots {spots.Length}/{col.Total("spots")})");
            var unreachable = pickups.Where(p => !NavMesh.SamplePosition(p.transform.position, out _, 1.6f, NavMesh.AllAreas)).Select(p => p.name).ToList();
            Check(unreachable.Count == 0, $"every pickup stands on walkable ground ({(unreachable.Count == 0 ? "ok" : string.Join(", ", unreachable))})");
            col.DebugReset();

            // Main story chapter 1 (offered on day 0): chat, class, museum tour.
            var m1 = qs.Get("main_1");
            Check(m1 != null && m1.status != CampusRx.Quests.QuestStatus.NotOffered, $"主线 chapter 1 is offered on the first morning ({m1?.status})");
            if (m1 != null && m1.status == CampusRx.Quests.QuestStatus.Active)
            {
                if (m1.step == 0) CampusRx.Quests.QuestEvents.Raise("roommate.chat");
                if (m1.step == 1) CampusRx.Quests.QuestEvents.Raise("class.attend");
                yield return 0.1f;
                Check(m1.step == 2, $"chapter 1 goes on to the museum tour (step {m1.step})");
                Check(qs.SpotQuestId == "main_1" || qs.MainSpotQuestId == "main_1",
                    $"the main story always has a marker (regular: {qs.SpotQuestId ?? "none"}, main: {qs.MainSpotQuestId ?? "none"})");
                qs.UseSpot("main_1");
                yield return 0.1f;
                Check(qs.MainSpotQuestId == null, "the main-story marker goes once the step is done");
            }
            Check(m1 != null && m1.status == CampusRx.Quests.QuestStatus.Completed, $"chapter 1 completed ({m1?.status})");

            // A page in the world: stand next to it and press E.
            var page = pickups.FirstOrDefault(p => p.SetId == "pages");
            if (page != null && StandFacing(page.transform.position, 1.2f))
            {
                yield return 0.4f;
                yield return Screenshot("collect_page");
                yield return PressKey(UnityEngine.InputSystem.Key.E);
                yield return 0.2f;
                Check(col.Count("pages") == 1 && page.Found, $"E picks up a recipe page ({col.Count("pages")})");
            }
            else Check(false, "could not stand next to a recipe page");

            // Chapter 2 on day 1: pages found before it count; finding 4 completes it.
            var m2 = qs.Get("main_2");
            session.Clock.SetTime(new GameTime(Mathf.Max(1, session.Clock.Now.Day), 9 * 60 + 5));
            yield return 0.2f;
            Check(m2 != null && m2.status == CampusRx.Quests.QuestStatus.Active, $"chapter 2 is offered and auto-accepted on day 1 ({m2?.status})");
            foreach (var p in pickups.Where(p => p.SetId == "pages" && !p.Found).Take(3)) col.Collect("pages", p.EntryId);
            yield return 0.1f;
            Check(m2 != null && m2.status == CampusRx.Quests.QuestStatus.Completed, $"4 pages complete chapter 2 ({m2?.status}, pages {col.Count("pages")})");

            // A herb and a hidden view.
            var herb = pickups.FirstOrDefault(p => p.SetId == "herbs");
            if (herb != null && StandFacing(herb.transform.position, 1.2f))
            {
                yield return 0.3f;
                yield return Screenshot("collect_herb");
                herb.Interact(session);
                Check(col.Count("herbs") == 1, "a herb specimen is collected");
            }
            var spot = spots.FirstOrDefault();
            if (spot != null)
            {
                session.TeleportPlayer(spot.transform.position + Vector3.up * 0.1f, 0f);
                yield return 1.0f;
                Check(col.Count("spots") >= 1, $"walking to a hidden view discovers it ({spot.EntryId})");
            }
            var pv = Object.FindAnyObjectByType<CampusRx.Phone.PhoneView>();
            if (pv != null)
            {
                pv.ShowApp(5);
                yield return 0.3f;
                yield return Screenshot("phone_collection");
                pv.ShowApp(3);
                yield return 0.3f;
                yield return Screenshot("phone_quests_main");
                pv.SetOpen(false);
                yield return 0.2f;
            }
            var probe = new SaveData();
            col.SendMessage("OnSaving", probe, SendMessageOptions.DontRequireReceiver);
            Check(probe.flags.Count(f => f.StartsWith("collect.")) == col.Count("pages") + col.Count("herbs") + col.Count("spots"), "finds are saved");
        }

        IEnumerator RunReputation()
        {
            var rep = Object.FindAnyObjectByType<CampusRx.Social.ReputationService>();
            Check(rep != null && rep.Config != null && rep.Config.groups.Length >= 5, "reputation service with 5 campus circles exists");
            if (rep == null || rep.Config == null) yield break;
            rep.DebugReset();
            int s0 = rep.Value("scholars"), d0 = rep.Value("dorm"), st0 = rep.Value("staff");
            CampusRx.Quests.QuestEvents.Raise("library.study");
            Check(rep.Value("scholars") == s0 + 3, $"studying raises 学霸圈 ({s0} -> {rep.Value("scholars")})");
            for (int i = 0; i < 6; i++) CampusRx.Quests.QuestEvents.Raise("roommate.chat");
            Check(rep.Value("dorm") == d0 + 3, $"roommate chats are capped per day ({d0} -> {rep.Value("dorm")})");
            CampusRx.Quests.QuestEvents.Raise("class.skip");
            Check(rep.Value("staff") == st0 - 6, $"skipping class annoys 老师们 ({st0} -> {rep.Value("staff")})");
            int money = session.Stats.money;
            rep.Add("artists", rep.Config.friendlyAt);
            Check(rep.IsFriendly("artists") && session.Stats.money >= money + rep.Config.friendlyGiftMoney, $"becoming friendly brings a gift (plus any achievement reward) (money {money} -> {session.Stats.money})");
            rep.Add("scholars", rep.Config.friendlyAt);
            var wt = Object.FindAnyObjectByType<CampusRx.Exams.WeeklyTest>();
            Check(wt != null, "weekly test exists for the 学霸圈 perk");
            var probe = new SaveData();
            rep.SendMessage("OnSaving", probe, SendMessageOptions.DontRequireReceiver);
            Check(probe.flags.Contains("rep.artists=100") && probe.flags.Contains("repfriend.artists"), $"reputation is saved ({string.Join(",", probe.flags.Where(f => f.StartsWith("rep")))})");
            // Students belong to circles; a friendly circle's student is warmer.
            var talks = Object.FindObjectsByType<CampusRx.NPC.NpcTalk>(FindObjectsSortMode.None);
            var spawner = Object.FindAnyObjectByType<CampusRx.NPC.NpcSpawner>();
            int withCircle = talks.Count(t => !string.IsNullOrEmpty(t.CircleId));
            int dormMates = talks.Count(t => t.CircleId == "dorm");
            Check(talks.Length > 0 && withCircle == talks.Length && dormMates >= 4, $"every student has a circle ({withCircle}/{talks.Length}, {dormMates} in 宿舍楼)");
            var student = talks.Where(t => t.CircleId == "athletes" && t.IsAvailable(session)).FirstOrDefault() ?? talks.FirstOrDefault(t => t.CircleId == "athletes");
            if (student != null)
            {
                session.TeleportPlayer(student.transform.position + student.transform.forward * 1.6f + Vector3.up * 0.1f, student.transform.eulerAngles.y + 180f);
                yield return 0.3f;
                rep.Add("athletes", rep.Config.friendlyAt);
                session.ModifyStats(mood: -30f);
                float mood0 = session.Stats.mood;
                int ath = rep.Value("athletes");
                student.Interact(session);
                yield return 0.2f;
                var talkCfg = UnityEditor.AssetDatabase.LoadAssetAtPath<CampusRx.NPC.NpcTalkConfig>("Assets/_Project/Data/NPC/NpcTalkConfig.asset");
                float want = (talkCfg != null ? talkCfg.moodPerTalk : 0f) + rep.Config.npcFriendlyMood;
                Check(session.Stats.mood >= mood0 + want - 0.01f, $"chatting with a friendly circle's student lifts mood more ({mood0:0.0} -> {session.Stats.mood:0.0}, want +{want})");
                yield return Screenshot("npc_circle_chat");
                session.ModifyStats(mood: 30f);
            }
            var pv = Object.FindAnyObjectByType<CampusRx.Phone.PhoneView>();
            if (pv != null)
            {
                pv.ShowApp(6);
                yield return 0.3f;
                yield return Screenshot("phone_reputation");
                pv.SetOpen(false);
                yield return 0.2f;
            }
            rep.DebugReset();
        }

        IEnumerator RunDrone()
        {
            var pilot = Object.FindAnyObjectByType<CampusRx.Exploration.DronePilot>();
            var shopSvc = Object.FindAnyObjectByType<CampusRx.Shop.ShopService>();
            var collect = Object.FindAnyObjectByType<CampusRx.Exploration.CollectibleService>();
            var shopCfg = UnityEditor.AssetDatabase.LoadAssetAtPath<CampusRx.Shop.ShopConfig>("Assets/_Project/Data/Shop/ShopConfig.asset");
            Check(pilot != null && shopSvc != null && collect != null && shopCfg != null, "drone: pilot, shop and collectibles present");
            if (pilot == null || shopSvc == null || collect == null || shopCfg == null) yield break;
            var cfg = pilot.Config;
            session.Clock.SetTime(new GameTime(session.Clock.Now.Day + 1, 10 * 60));
            if (!session.Campus.TryGet("library", out var lib)) yield break;
            var outDir = lib.Entrance - lib.Inside; outDir.y = 0f; outDir = outDir.normalized;
            session.TeleportPlayer(lib.Entrance + outDir * 10f + Vector3.up * 0.1f, Quaternion.LookRotation(-outDir).eulerAngles.y);
            yield return 0.5f;
            if (!shopSvc.Owns(cfg.shopItemId))
                Check(!pilot.Launch() && !pilot.Flying, "no drone before buying one");
            var item = System.Array.Find(shopCfg.items, i => i != null && i.id == cfg.shopItemId);
            session.ModifyStats(money: 400);
            var bought = shopSvc.Buy(item);
            Check(bought == CampusRx.Shop.ShopService.BuyResult.Bought || bought == CampusRx.Shop.ShopService.BuyResult.AlreadyOwned, $"the drone is on sale at the campus shop ({bought})");
            pilot.DebugSetBattery(1f);
            Check(pilot.Launch() && pilot.Flying && session.UiOpen, "G launches the drone outdoors and the player stands still");
            yield return 2.5f; // camera blend
            yield return Screenshot("drone_launch");

            // Climb high, back off from the library and aim the camera at it.
            var target = pilot.TargetPosition("library");
            Check(target.HasValue, "the library is a photo target");
            if (!target.HasValue) { pilot.Land(null); yield break; }
            for (int k = 0; k < 90; k++) pilot.Steer(Vector2.zero, Vector2.zero, 1f, 0.1f);
            for (int k = 0; k < 40; k++) pilot.Steer(new Vector2(0f, -1f), Vector2.zero, 0.3f, 0.1f); // fly backwards (away from the library)
            void Aim()
            {
                var to = target.Value - pilot.Drone.position;
                float wantYaw = Quaternion.LookRotation(new Vector3(to.x, 0f, to.z)).eulerAngles.y;
                float wantPitch = Mathf.Atan2(-to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
                pilot.Steer(Vector2.zero, new Vector2(Mathf.DeltaAngle(pilot.Yaw, wantYaw), pilot.Pitch - wantPitch), 0f, 0.001f);
            }
            Aim();
            yield return 0.4f;
            Aim();
            float height = pilot.Drone.position.y - target.Value.y;
            Check(height >= cfg.photoMinHeight && pilot.FramedTarget == "library", $"the library is framed from {height:0} m up ({pilot.FramedTarget})");
            yield return Screenshot("drone_library");
            int before = collect.Count(cfg.photoSetId);
            Check(pilot.TakePhoto() && collect.Count(cfg.photoSetId) == before + 1 && collect.Has(cfg.photoSetId, "library"), "F photographs the library into the aerial set");
            Check(!pilot.TakePhoto(), "the same landmark only counts once");

            // Range limit.
            for (int k = 0; k < 600; k++) pilot.Steer(new Vector2(0f, 1f), Vector2.zero, 0f, 0.1f);
            var off = pilot.Drone.position - session.Player.position; off.y = 0f;
            Check(off.magnitude <= cfg.maxRange + 0.5f, $"the drone stays within range ({off.magnitude:0} m <= {cfg.maxRange:0})");
            yield return 0.2f;
            yield return Screenshot("drone_high");

            // Empty battery brings it back; a flat battery cannot take off.
            pilot.DebugSetBattery(0.001f);
            yield return 0.3f;
            Check(!pilot.Flying && !session.UiOpen, "an empty battery lands the drone");
            Check(!pilot.Launch(), "a flat drone has to recharge first");
            pilot.DebugSetBattery(1f);
            yield return 1.5f;
        }

        IEnumerator RunMilitaryTraining()
        {
            var training = Object.FindAnyObjectByType<CampusRx.Events.MilitaryTraining>();
            var spot = Resources.FindObjectsOfTypeAll<CampusRx.Events.DrillSpot>().FirstOrDefault(x => x.gameObject.scene.IsValid());
            var phoneSvc = Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>();
            var runner = Object.FindAnyObjectByType<MiniGameRunner>();
            var achievements = Object.FindAnyObjectByType<CampusRx.Achievements.AchievementService>();
            Check(training != null && spot != null && phoneSvc != null && runner != null, "military training: service, drill spot, phone and runner present");
            if (training == null || spot == null || phoneSvc == null || runner == null) yield break;
            CampusRx.Phone.PhoneMessage Last(string thread)
            {
                var t = phoneSvc.Thread(thread);
                return t.Count > 0 ? t[t.Count - 1] : null;
            }
            var c = training.Config;
            int d0 = c.firstDay;
            // The playtest has long passed the first week: go back to it (the clock can move both ways).
            training.DebugReset();
            session.Clock.SetTime(new GameTime(d0, c.announceAt.Minutes + 5));
            yield return 0.3f;
            Check(Last(CampusRx.Phone.PhoneThreads.Counselor)?.textKey == "drill.announce", "the counselor announces 军训 on the first morning");
            session.Clock.SetTime(new GameTime(d0, c.remindAt.Minutes + 2));
            yield return 0.3f;
            Check(Last(CampusRx.Phone.PhoneThreads.Class)?.textKey == "drill.remind", "the class monitor reminds about the drill");
            Check(!spot.gameObject.activeInHierarchy, "the formation is not there before the drill");

            session.Clock.SetTime(new GameTime(d0, c.start.Minutes + 5));
            if (session.Stats.energy < 50f) session.ModifyStats(energy: 60f);
            yield return 0.4f;
            Check(training.IsOn && spot.gameObject.activeInHierarchy && spot.IsAvailable(session), "at drill time the formation stands on the sports ground");
            var fwd = spot.transform.forward; fwd.y = 0f; fwd.Normalize();
            session.TeleportPlayer(spot.Position + Vector3.up * 0.1f, Quaternion.LookRotation(fwd).eulerAngles.y);
            yield return 1.2f;
            {
                var camGo = new GameObject("_DrillShotCam");
                var cam = camGo.AddComponent<Camera>();
                cam.fieldOfView = 50f;
                UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).renderPostProcessing = true;
                var right = Vector3.Cross(Vector3.up, fwd);
                CampusRx.Editor.Automation.SceneShots.Shoot(cam, spot.Position + fwd * 9f + right * 5f + Vector3.up * 3f,
                    spot.Position - fwd * 1.2f + Vector3.up * 0.9f, "drill_formation.png");
                Object.Destroy(camGo);
            }

            // A normal drill: real timing on a few steps, one wrong foot, then finish.
            var t0 = session.Clock.Now;
            spot.Interact(session);
            CampusRx.MiniGames.March.MarchController game = null;
            for (float t = 0f; t < 5f && (game == null || !game.IsRunning); t += 0.1f)
            {
                game = Object.FindAnyObjectByType<CampusRx.MiniGames.March.MarchController>();
                yield return 0.1f;
            }
            Check(game != null && game.IsRunning && !game.IsReview && game.NoteCount >= 20, $"the march game starts ({game?.NoteCount} steps)");
            if (game == null || !game.IsRunning) yield break;
            yield return Screenshot("drill_intro");
            game.DebugContinue();
            int hits = 0;
            for (float t = 0f; t < 12f && hits < 4; t += Time.unscaledDeltaTime)
            {
                if (game.DebugNextNote(out float due, out var step) && due <= 0.01f)
                {
                    game.DebugPress(step);
                    hits++;
                }
                yield return null;
            }
            Check(game.Points >= 4 && game.Misses == 0, $"stepping on the beat scores ({game.Points} points from {hits} steps, {game.Misses} missed)");
            yield return Screenshot("drill_play");
            int missesBefore = -1, missesAfter = -2;
            for (float t = 0f; t < 6f; t += Time.unscaledDeltaTime)
            {
                if (game.DebugNextNote(out float due, out var step) && due <= 0.01f && due > -0.1f && step != CampusRx.MiniGames.March.MarchController.Step.Salute)
                {
                    missesBefore = game.Misses;
                    game.DebugPress(step == CampusRx.MiniGames.March.MarchController.Step.Left ? CampusRx.MiniGames.March.MarchController.Step.Right : CampusRx.MiniGames.March.MarchController.Step.Left);
                    missesAfter = game.Misses;
                    break;
                }
                yield return null;
            }
            Check(missesAfter == missesBefore + 1, $"the wrong foot counts as out of step ({missesBefore} → {missesAfter})");
            game.DebugFinish(true);
            yield return 0.2f;
            Check(game.InSummary, "the drill ends with a summary");
            yield return Screenshot("drill_summary");
            game.DebugContinue();
            for (float t = 0f; t < 8f && runner.IsRunning; t += 0.1f) yield return 0.1f;
            yield return 0.3f;
            Check(training.DrilledToday && training.Attended == 1 && session.Clock.Now - t0 >= c.minutes, $"the drill counts and time passes ({t0} → {session.Clock.Now})");
            spot.Interact(session);
            yield return 0.3f;
            Check(!runner.IsRunning, "one drill per day");

            // Skipping day 2: the class chat notices.
            session.Clock.SetTime(new GameTime(d0 + 1, c.end.Minutes + 5));
            yield return 0.3f;
            Check(training.Skipped == 1 && Last(CampusRx.Phone.PhoneThreads.Class)?.textKey == "drill.skipped", "a skipped drill is noticed");

            // The review parade on the last day.
            int last = training.LastDrillDay;
            session.Clock.SetTime(new GameTime(last, c.start.Minutes + 5));
            if (session.Stats.energy < 50f) session.ModifyStats(energy: 60f);
            yield return 0.4f;
            Check(spot.IsAvailable(session) && spot.PromptKey == "drill.join_review", "the last day is the review parade");
            int money = session.Stats.money;
            spot.Interact(session);
            game = null;
            for (float t = 0f; t < 5f && (game == null || !game.IsRunning); t += 0.1f)
            {
                game = Object.FindAnyObjectByType<CampusRx.MiniGames.March.MarchController>();
                yield return 0.1f;
            }
            Check(game != null && game.IsRunning && game.IsReview, "the review parade runs the march in review mode");
            if (game == null || !game.IsRunning) yield break;
            game.DebugAutoPlay = true;
            game.DebugContinue();
            yield return 3f;
            Check(game.Misses == 0 && game.Points > 0, $"auto-marching scores ({game.Points})");
            yield return Screenshot("drill_review");
            game.DebugFinish(true);
            yield return 0.2f;
            game.DebugContinue();
            for (float t = 0f; t < 8f && runner.IsRunning; t += 0.1f) yield return 0.1f;
            yield return 0.3f;
            Check(training.ReviewGrade == 1 && session.Stats.money >= money + c.reviewMoney[0], $"a perfect parade earns 优秀学员 (grade {training.ReviewGrade}, ¥{money} → ¥{session.Stats.money})");
            Check(CampusRx.Characters.OutfitUnlocks.Has("top_camo") && CampusRx.Characters.OutfitUnlocks.Has("hat_camo"), "the camo uniform is unlocked in the wardrobe");
            Check(Last(CampusRx.Phone.PhoneThreads.Counselor)?.textKey == "drill.review_message", "the counselor sends the training result");
            Check(achievements == null || achievements.IsUnlocked("drill_honor"), "achievement 军训标兵 unlocked");
            session.Clock.SetTime(new GameTime(last + 1, c.start.Minutes + 5));
            yield return 0.3f;
            Check(!training.IsOn && !spot.gameObject.activeInHierarchy, "no drill after the training week");
        }

        IEnumerator RunMidterm()
        {
            var mt = Object.FindAnyObjectByType<CampusRx.Events.MidtermWeek>();
            var desk = Object.FindObjectsByType<LibraryDesk>().FirstOrDefault(d => d.DeskMode == LibraryDesk.Mode.Study);
            var night = Resources.FindObjectsOfTypeAll<CampusRx.Events.AllNighterDesk>().FirstOrDefault(x => x.gameObject.scene.IsValid());
            var phoneSvc = Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>();
            Check(mt != null && desk != null && night != null && phoneSvc != null, "midterm week: service, library desk, all-nighter desk present");
            if (mt == null || desk == null || night == null || phoneSvc == null) yield break;
            CampusRx.Phone.PhoneMessage Last(string thread)
            {
                var t = phoneSvc.Thread(thread);
                return t.Count > 0 ? t[t.Count - 1] : null;
            }
            var c = mt.Config;
            int monday = (mt.MidtermWeekNumber - 1) * 7;
            mt.DebugReset();
            session.Clock.SetTime(new GameTime(monday, c.announceAt.Minutes + 5));
            yield return 0.3f;
            Check(Last(CampusRx.Phone.PhoneThreads.Counselor)?.textKey == "midterm.announce", "the counselor announces 期中周");

            // Late morning: the reading hall is full (forced unlucky roll), and you can't retry at once.
            session.ModifyStats(energy: 100f);
            mt.DebugRandom = () => 0.99f;
            session.Clock.SetTime(new GameTime(monday + 1, c.seatsFullFrom.Minutes + 15));
            yield return 0.2f;
            int studied = LibraryDesk.StudySessions;
            desk.Interact(session);
            yield return 0.4f;
            Check(mt.SeatsMissed == 1 && !session.IsBusy && LibraryDesk.StudySessions == studied, "期中周 late morning: no seat in the library");
            desk.Interact(session);
            yield return 0.2f;
            Check(mt.SeatsMissed == 1 && !session.IsBusy, "no second look for a seat straight away");
            // Early the next day a seat is always free, and it stays yours.
            session.Clock.SetTime(new GameTime(monday + 2, c.seatsFreeUntil.Minutes - 15));
            session.ModifyStats(energy: 100f); // the day-long jump drained it
            yield return 0.2f;
            desk.Interact(session);
            for (float t = 0f; t < 10f && !session.IsBusy; t += 0.1f) yield return 0.1f;
            for (float t = 0f; t < 15f && session.IsBusy; t += 0.1f) yield return 0.1f;
            Check(mt.SeatsFound == 1 && mt.HasSeatToday && LibraryDesk.StudySessions == studied + 1, $"early in the morning you get a seat and study (found {mt.SeatsFound}, today {mt.HasSeatToday}, studied {LibraryDesk.StudySessions - studied}, at {session.Clock.Now}, energy {session.Stats.energy:0})");
            // Outside 期中周 the library is as usual.
            session.Clock.SetTime(new GameTime(monday + 8, c.seatsFullFrom.Minutes + 15));
            yield return 0.2f;
            Check(mt.TryTakeSeat(session), "after 期中周 there are seats again");
            mt.DebugRandom = null;

            // 通宵复习 at your own desk.
            session.Clock.SetTime(new GameTime(monday + 2, 23 * 60));
            session.ModifyStats(energy: 100f);
            night.DebugReset();
            yield return 0.3f;
            Check(night.IsAvailable(session), "the all-nighter desk is offered late at night");
            float energy = session.Stats.energy;
            int nights = night.Nights;
            night.Interact(session);
            for (float t = 0f; t < 10f && !session.IsBusy; t += 0.1f) yield return 0.1f;
            for (float t = 0f; t < 15f && session.IsBusy; t += 0.1f) yield return 0.1f;
            var now = session.Clock.Now;
            Check(night.Nights == nights + 1 && now.Day == monday + 3 && now.MinuteOfDay == c.allNighterEndsAt.Minutes && session.Stats.energy < energy,
                $"an all-nighter lasts till dawn and costs energy ({now}, energy {energy:0} → {session.Stats.energy:0})");
            Check(Last(CampusRx.Phone.PhoneThreads.Dorm)?.textKey == "midterm.allnighter_roommate", "a roommate grumbles about the lamp");
            session.Clock.SetTime(new GameTime(monday + 3, 60));
            yield return 0.2f;
            night.Interact(session);
            yield return 0.3f;
            Check(night.Nights == nights + 1 && !session.IsBusy, "one all-nighter per night");
            session.Clock.SetTime(new GameTime(monday + 3, 15 * 60));
            yield return 0.2f;
            Check(!night.IsAvailable(session), "no all-nighter in the afternoon");
        }

        IEnumerator RunOnly(string name)
        {
            switch (name)
            {
                case "cherry": return RunCherrySeason();
                case "nav": return RunNavBeacon();
                case "album": return RunAlbum();
                case "intro": return RunIntro();
                case "keys": return RunKeys();
                case "family": return RunFamily();
                case "clinic": return RunClinic();
                case "fees": return RunFees();
                case "firsthour": return RunFirstHour();
                case "sports": return RunSportsMeet();
                case "homebreak": return RunHomeBreak();
                case "recruit": return RunClubRecruit();
                case "career": return RunCareer();
                case "topics": return RunTopics();
                case "sunrun": return RunSunRun();
                case "banners": return RunBanners();
                case "cet": return RunCet();
                case "nighttalk": return RunNightTalk();
                case "courserush": return RunCourseRush();
                case "fitness": return RunFitness();
                case "outage": return RunOutage();
                case "inspect": return RunInspection();
                case "kittens": return RunKittens();
                case "catwalk": return RunCatWalk();
                case "outfits": return RunOutfits();
                case "tasting": return RunTasting();
                case "parcel": return RunParcel();
                case "confession": return RunConfession();
                case "snow": return RunSnow();
                case "newgame": return RunNewGame();
                case "midterm": return RunMidterm();
                case "drill": return RunMilitaryTraining();
                case "drone": return RunDrone();
                case "graduation": return RunGraduation();
                case "gala": return RunArtGala();
                case "final": return RunFinalExam();
                case "weekend": return RunWeekend();
                case "letter": return RunWeeklyLetter();
                case "reputation": return RunReputation();
                case "story": return RunStoryAndExploration();
                default: return null;
            }
        }

        const string SaveBackupPath = "Temp/EditorBridge/save_backup.json";
        const string SaveBackupTarget = "Temp/EditorBridge/save_backup_target.txt";

        /// <summary>Copy the save back after the "newgame" section (called when the editor returns to edit mode).</summary>
        public static void RestoreSaveBackup()
        {
            if (!File.Exists(SaveBackupTarget)) return;
            string target = File.ReadAllText(SaveBackupTarget).Trim();
            if (File.Exists(SaveBackupPath)) File.Copy(SaveBackupPath, target, true);
            else if (File.Exists(target)) File.Delete(target); // there was no save before the test
            File.Delete(SaveBackupTarget);
            if (File.Exists(SaveBackupPath)) File.Delete(SaveBackupPath);
            Debug.Log($"[Smoke] save restored after the new-game test ({target})");
        }

        /// <summary>新游戏 over a save: delete it, reload the campus, prologue, character choice; the real save is backed up and restored.</summary>
        IEnumerator RunNewGame()
        {
            var save = Object.FindAnyObjectByType<CampusRx.Core.SaveService>();
            var title = Object.FindAnyObjectByType<CampusRx.UI.TitleScreen>();
            Check(save != null && title != null, "save service and title screen present");
            if (save == null || title == null) yield break;
            Directory.CreateDirectory("Temp/EditorBridge");
            if (!File.Exists(SaveBackupTarget))
            {
                if (File.Exists(save.SavePath)) File.Copy(save.SavePath, SaveBackupPath, true);
                File.WriteAllText(SaveBackupTarget, save.SavePath);
            }
            save.Save();
            Check(save.HasSave, "there is a save before the new game");
            var oldSession = session;
            title.ConfirmNewGame();
            float w = 0f;
            while ((session == oldSession || session == null) && w < 30f)
            {
                session = Object.FindAnyObjectByType<GameSession>();
                w += 0.2f;
                yield return 0.2f;
            }
            Check(session != null && session != oldSession, "the campus scene reloaded");
            if (session == null) yield break;
            yield return 1f;
            var newTitle = Object.FindAnyObjectByType<CampusRx.UI.TitleScreen>();
            var newSave = Object.FindAnyObjectByType<CampusRx.Core.SaveService>();
            var prologue = Object.FindAnyObjectByType<CampusRx.Story.PrologueView>();
            Check(newTitle != null && newTitle.ProloguePlaying && prologue != null && prologue.IsPlaying, "the new game starts with the prologue");
            Check(newSave != null && !newSave.HasSave, "the old save was deleted");
            Check(session.Clock.Now.Day == 0, $"the clock starts on day 0 ({session.Clock.Now})");
            yield return 2f;
            prologue.Skip();
            w = 0f;
            var select = Object.FindAnyObjectByType<CampusRx.UI.CharacterSelectView>();
            while ((select == null || !select.IsOpen) && w < 15f) { w += 0.2f; yield return 0.2f; }
            Check(select != null && select.IsOpen, "after the prologue the character choice opens");
            yield return 1.5f;
            yield return Screenshot("newgame_select");
            if (select != null && select.IsOpen) select.Confirm();
            yield return 0.5f;
            Check(!session.UiOpen, "after choosing, the player can move");
            var cam = Camera.main;
            yield return 1.5f;
            if (cam != null && session.Player != null)
            {
                float behind = Vector3.Dot(session.Player.forward, (session.Player.position - cam.transform.position).normalized);
                Check(behind > 0.5f, $"the camera swings back behind the player (dot {behind:0.00})");
            }
            yield return Screenshot("newgame_wake_view");
        }

        /// <summary>
        /// 开局节奏: a fresh new game, then the first game hours at speed, logging every phone message, toast, broadcast
        /// line and tutorial step with its game time to Temp/EditorBridge/firsthour.txt (plus a screenshot every 20 min).
        /// </summary>
        IEnumerator RunFirstHour()
        {
            var ng = RunNewGame();
            while (ng.MoveNext()) yield return ng.Current;
            if (session == null) yield break;
            var log = new System.Text.StringBuilder();
            var phone = Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>();
            var tut = Object.FindAnyObjectByType<CampusRx.Tutorial.TutorialGuide>();
            var bc = Object.FindAnyObjectByType<CampusRx.UI.CampusBroadcast>();
            string T() => session.Clock.Now.Hour.ToString("00") + ":" + session.Clock.Now.Minute.ToString("00");
            System.Action<CampusRx.Phone.PhoneMessage> onPost = m => log.AppendLine($"{T()} PHONE [{m.threadId}] {Loc.Get(m.senderKey)}: {Loc.Get(m.textKey, m.args).Replace("\n", " / ")}{(m.AwaitingReply ? "  (reply)" : "")}");
            System.Action<string> onToast = t => log.AppendLine($"{T()} TOAST {t}");
            if (phone != null) phone.Posted += onPost;
            session.ToastRequested += onToast;
            // What is already there at wake-up.
            if (phone != null)
                foreach (var th in CampusRx.Phone.PhoneThreads.All)
                    foreach (var m in phone.Thread(th)) log.AppendLine($"(start) PHONE [{th}] {Loc.Get(m.senderKey)}: {Loc.Get(m.textKey, m.args)}");
            log.AppendLine($"{T()} wake-up; tutorial {(tut != null ? tut.Current.ToString() : "-")}; unread {(phone != null ? phone.TotalUnread : 0)}");
            var lastStep = tut != null ? tut.Current : default;
            string lastLine = null;
            session.Clock.SpeedMultiplier = 20f;
            int endMinute = 23 * 60, shot = 0, nextShot = session.Clock.Now.MinuteOfDay;
            float guard = 0f;
            while (session.Clock.Now.Day == 0 && session.Clock.Now.MinuteOfDay < endMinute && guard < 400f)
            {
                if (tut != null && tut.Current != lastStep) { lastStep = tut.Current; log.AppendLine($"{T()} TUTORIAL → {lastStep}"); }
                string line = bc != null ? bc.CurrentLine : null;
                if (line != null && line != lastLine) log.AppendLine($"{T()} BROADCAST {line}");
                lastLine = line;
                if (session.Clock.Now.MinuteOfDay >= nextShot)
                {
                    nextShot += 90;
                    yield return Screenshot("firsthour_" + (shot++).ToString("00"));
                }
                guard += 0.25f;
                yield return 0.25f;
            }
            session.Clock.SpeedMultiplier = 1f;
            if (phone != null) phone.Posted -= onPost;
            session.ToastRequested -= onToast;
            File.WriteAllText("Temp/EditorBridge/firsthour.txt", log.ToString());
            Debug.Log("[Smoke] first hour log:\n" + log);
        }

        IEnumerator RunSportsMeet()
        {
            var meet = Object.FindAnyObjectByType<CampusRx.Events.SportsMeet>();
            var view = Object.FindAnyObjectByType<CampusRx.Events.SprintRaceView>();
            var phone = Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>();
            var spots = Resources.FindObjectsOfTypeAll<CampusRx.Events.SportsMeetSpot>().Where(x => x.gameObject.scene.IsValid()).ToArray();
            Check(meet != null && view != null && phone != null && spots.Length == 2, $"sports meet service, race view and 2 spots present ({spots.Length})");
            if (meet == null || view == null || phone == null || spots.Length < 2) yield break;
            Check(meet.ThisSemester, "the first (autumn) semester has a sports meet");
            int day = meet.MeetDay;
            // Monday announcement with the sign-up question.
            session.Clock.SetTime(new GameTime(day - 5, meet.Config.announceAt.Minutes + 2));
            yield return 0.4f;
            var ct = phone.Thread(CampusRx.Phone.PhoneThreads.Class);
            CampusRx.Phone.PhoneMessage ask = null;
            for (int i = ct.Count - 1; i >= 0 && ask == null; i--) if (ct[i].textKey == "sports.announce") ask = ct[i];
            Check(ask != null && ask.AwaitingReply, "the monitor asks who runs the 100 m");
            if (ask != null) phone.Reply(ask, 0);
            yield return 0.2f;
            Check(meet.Registered, "replying 我来跑 signs you up");
            // Meet day, check-in time.
            session.Clock.SetTime(new GameTime(day, meet.Config.raceFrom.Minutes + 10));
            yield return 0.5f;
            var props = GameObject.Find("SportsMeet_Props");
            Check(meet.IsOn && meet.RaceOpen && props != null && props.activeInHierarchy, "on meet day the ground is dressed and check-in is open");
            var start = spots.First(x => x.PromptKey == "sports.prompt_race");
            var point = start.transform.Find("Point");
            session.TeleportPlayer(point.position, Quaternion.LookRotation(start.transform.position - point.position).eulerAngles.y);
            yield return 1.5f;
            yield return Screenshot("sports_start");
            int money = session.Stats.money;
            start.Interact(session);
            yield return 0.2f;
            Check(view.IsOpen, "checking in opens the 100 m race");
            view.DebugAutoRun(8f);
            yield return 6.5f;
            yield return Screenshot("sports_race");
            float w = 0f;
            while (view.IsOpen && w < 40f) { w += 0.25f; yield return 0.25f; }
            Check(!view.IsOpen && meet.RacedThisMeet && meet.LastRank >= 1 && meet.LastRank <= 8,
                $"the race finishes: place {meet.LastRank} in {meet.LastTime:0.00} s (money {money} → {session.Stats.money})");
            Check(meet.LastTime > 9f && meet.LastTime < 20f, $"the time is believable ({1f / Mathf.Max(0.001f, Time.smoothDeltaTime):0} fps)");
            // Cheer from the stand.
            var stand = spots.First(x => x.PromptKey == "sports.prompt_cheer");
            var sp = stand.transform.Find("Point");
            session.TeleportPlayer(sp.position, Quaternion.LookRotation(stand.transform.position - sp.position).eulerAngles.y + 180f);
            yield return 1.5f;
            yield return Screenshot("sports_stand");
            float mood = session.Stats.mood;
            stand.Interact(session);
            w = 0f;
            while (session.IsBusy || w < 1f) { w += 0.25f; yield return 0.25f; if (w > 15f) break; }
            Check(meet.CheeredToday && session.Stats.mood > mood, $"cheering from the stand lifts the mood ({mood:0} → {session.Stats.mood:0})");
        }

        IEnumerator RunHomeBreak()
        {
            var home = Object.FindAnyObjectByType<CampusRx.Events.HomeBreak>();
            var exam = Object.FindAnyObjectByType<CampusRx.Exams.FinalExamService>();
            var phone = Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>();
            Check(home != null && home.View != null && exam != null && phone != null, "home break service, view, final exam and phone present");
            if (home == null || home.View == null || exam == null || phone == null) yield break;
            int sem = exam.Semester;
            yield return 0.3f;
            Check(!home.IsRunning, "no break while the first semester is on");
            for (int pass = 0; pass < 2; pass++)
            {
                // The semester's report card has just come in (as Grade() would do).
                exam.DebugSetSemester(sem + 1 + pass);
                yield return 0.3f;
                var t0 = session.Clock.Now;
                session.Clock.SetTime(t0.AddMinutes(100));
                float w = 0f;
                while (!home.IsRunning && w < 5f) { w += 0.25f; yield return 0.25f; }
                bool winter = pass == 0;
                Check(home.IsRunning && home.IsWinter == winter, $"the {(winter ? "winter" : "summer")} break starts after the report card");
                if (!home.IsRunning) break;
                Check(session.IsBusy && session.Clock.Paused, "the clock is paused while home");
                int money = session.Stats.money;
                var dorm = phone.Thread(CampusRx.Phone.PhoneThreads.Dorm);
                int dormBefore = dorm.Count;
                int cards = home.CardCount, shown = 0;
                while (home.IsRunning && shown < 20)
                {
                    yield return 0.5f;
                    if (shown < 3 || home.CardIndex >= cards) yield return Screenshot($"home_{(winter ? "w" : "s")}{shown}");
                    int n = home.View.OptionCount;
                    home.View.DebugChoose(n > 1 ? shown % n : 0);
                    yield return 0.5f;
                    if (shown == 2) yield return Screenshot($"home_{(winter ? "w" : "s")}{shown}_result");
                    home.View.DebugContinue();
                    shown++;
                }
                yield return 0.5f;
                Check(!home.IsRunning && !session.IsBusy && !session.Clock.Paused && !home.View.IsShowing, $"the break ends after {shown} pages ({cards} cards + summary)");
                Check(session.Clock.Now.TotalMinutes > t0.TotalMinutes + 100, "back on campus later on");
                Check(money != session.Stats.money, $"the break changes your money ({money} → {session.Stats.money})");
                Check(dorm.Count > dormBefore, "the roommates post in the dorm chat when back");
            }
            exam.DebugSetSemester(sem);
            yield return 0.3f;
            Check(!home.IsRunning, "no break when the semester goes back");
        }

        IEnumerator RunClubRecruit()
        {
            var fair = Object.FindAnyObjectByType<CampusRx.Events.ClubRecruit>();
            var phone = Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>();
            var booths = Resources.FindObjectsOfTypeAll<CampusRx.Events.RecruitBooth>().Where(x => x.gameObject.scene.IsValid()).ToArray();
            Check(fair != null && phone != null && booths.Length == 8, $"club fair service and 8 booths present ({booths.Length})");
            if (fair == null || phone == null || booths.Length < 8) yield break;
            Check(fair.ThisSemester, "the first (autumn) semester has a club fair");
            int day = fair.FairDay;
            session.Clock.SetTime(new GameTime(day - 1, fair.Config.announceAt.Minutes + 3));
            yield return 0.4f;
            var ct = phone.Thread(CampusRx.Phone.PhoneThreads.Class);
            Check(ct.Any(m => m.textKey == "recruit.announce"), "the monitor announces the fair the evening before");
            session.Clock.SetTime(new GameTime(day, fair.Config.start.Minutes + 60));
            yield return 0.5f;
            var props = GameObject.Find("ClubRecruit_Props");
            Check(fair.IsOn && props != null && props.activeInHierarchy, "on fair day the booths are up");
            var photo = booths.First(b => b.ClubId == "photo");
            var point = photo.transform.Find("Point");
            var fairRoot = GameObject.Find("ClubRecruit").transform;
            session.TeleportPlayer(fairRoot.position - fairRoot.right * 10f, Quaternion.LookRotation(fairRoot.right).eulerAngles.y);
            yield return 1.5f;
            yield return Screenshot("recruit_booth");
            session.TeleportPlayer(point.position, Quaternion.LookRotation(photo.transform.position - point.position).eulerAngles.y);
            yield return 0.5f;
            Check(photo.PromptKey == "club.photo.prompt_learn", "the photo booth offers its pitch first");
            photo.Interact(session);
            yield return 0.3f;
            Check(fair.HasFlyer("photo") && photo.PromptKey == "club.photo.prompt_join", "the first E gives the pitch and a flyer, then offers joining");
            yield return Screenshot("recruit_pitch");
            photo.Interact(session);
            yield return 0.3f;
            Check(fair.IsJoined("photo"), "the second E joins the photography society");
            var band = booths.First(b => b.ClubId == "band");
            band.Interact(session); band.Interact(session);
            Check(CampusRx.Interactions.ClubStage.IsClubJoined("band"), "joining the music club at its booth joins the club stage");
            foreach (var b in booths) if (!fair.HasFlyer(b.ClubId) && !fair.IsJoined(b.ClubId)) b.Interact(session);
            Check(fair.FlyerCount == 8, $"all 8 flyers collected ({fair.FlyerCount})");
            var club = phone.Thread(CampusRx.Phone.PhoneThreads.Club);
            Check(club.Count >= 2, $"club presidents welcome you in the 社团 chat ({club.Count})");
            // Next Tuesday: the photo walk invite and the activity.
            int tue = day + 1; while (tue % 7 != (int)Weekday.Tuesday) tue++;
            session.Clock.SetTime(new GameTime(tue, fair.Config.inviteAt.Minutes + 5));
            yield return 0.4f;
            CampusRx.Phone.PhoneMessage inv = null;
            for (int i = club.Count - 1; i >= 0 && inv == null; i--) if (club[i].textKey.StartsWith("club.photo.act.")) inv = club[i];
            Check(inv != null && inv.AwaitingReply, "the photo society invites you on Tuesday evening");
            if (inv != null) phone.Reply(inv, 0);
            Check(fair.DebugGoing("photo"), "replying 去 signs you up");
            session.Stats.mood = Mathf.Min(session.Stats.mood, 60f);   // earlier sections may have filled it to the cap
            float mood = session.Stats.mood;
            session.Clock.SetTime(new GameTime(tue, fair.Config.activityAt.Minutes + 1));
            float w = 0f;
            while (!fair.ActivityRunning && w < 3f) { w += 0.1f; yield return 0.1f; }
            Check(fair.ActivityRunning, "the activity starts at the set time");
            while (fair.ActivityRunning && w < 10f) { w += 0.25f; yield return 0.25f; }
            Check(!session.IsBusy && session.Stats.mood > mood && session.Clock.Now.MinuteOfDay >= fair.Config.activityAt.Minutes + fair.Config.activityMinutes,
                $"the activity takes the evening and lifts the mood ({mood:0} → {session.Stats.mood:0}, {session.Clock.Now})");
        }

        IEnumerator RunCareer()
        {
            var career = Object.FindAnyObjectByType<CampusRx.Exams.CareerPath>();
            var home = Object.FindAnyObjectByType<CampusRx.Events.HomeBreak>();
            var exam = Object.FindAnyObjectByType<CampusRx.Exams.FinalExamService>();
            var phone = Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>();
            Check(career != null && home != null && exam != null && phone != null && career.View != null, "career path, home break, final exam and phone present");
            if (career == null || home == null || exam == null || phone == null || career.View == null) yield break;
            int sem0 = exam.Semester;
            // 大三上: the counselor asks on a Monday.
            home.DebugSkipTo(7);
            exam.DebugSetSemester(5);
            session.Clock.SetTime(new GameTime(7, 9 * 60 + 40));
            yield return 0.4f;
            var co = phone.Thread(CampusRx.Phone.PhoneThreads.Counselor);
            CampusRx.Phone.PhoneMessage ask = null;
            for (int i = co.Count - 1; i >= 0 && ask == null; i--) if (co[i].textKey == "career.ask") ask = co[i];
            Check(ask != null && ask.AwaitingReply, "in 大三上 the counselor asks 考研 or 找工作");
            if (ask != null) phone.Reply(ask, 0);
            Check(career.Current == CampusRx.Exams.CareerPath.Path.Kaoyan, "replying 考研 picks the grad-school path");
            // 大四上: 初试 on the Sunday before finals week.
            career.DebugSetStudied(18);
            exam.DebugSetSemester(7);
            session.Clock.SetTime(new GameTime(20, 8 * 60 + 5));
            yield return RunCards(career.View, () => career.IsRunning, "career_exam");
            Check(career.ExamScore > 0, $"the entrance exam is scored ({career.ExamScore}/500, {career.Studied} sessions)");
            exam.DebugSetSemester(8);
            yield return 0.5f;
            bool failed = co.Any(m => m.textKey == "career.result.fail");
            Check(!string.IsNullOrEmpty(career.Destination) || failed, $"the result arrives in 大四下 ({career.Destination}{(failed ? "fail" : "")})");

            // 找工作: internship in the summer after 大三, interview in 大四上, then an offer.
            career.DebugReset();
            career.DebugChoose(CampusRx.Exams.CareerPath.Path.Job);
            exam.DebugSetSemester(7);
            home.DebugBegin(7);
            yield return RunCards(home.View, () => home.IsRunning, "career_intern", shotAt: 1);
            Check(career.Interned, "the summer after 大三 is a pharma internship");
            session.Clock.SetTime(new GameTime(9, 14 * 60 + 5));
            yield return RunCards(career.View, () => career.IsRunning, "career_interview");
            Check(career.InterviewScore >= 0, $"the 秋招 interview is scored ({career.InterviewScore}/100)");
            session.Clock.SetTime(new GameTime(11, 10 * 60 + 5));
            yield return 0.5f;
            Check(!string.IsNullOrEmpty(career.Destination) && co.Any(m => m.textKey.StartsWith("career.offer.")), $"an offer arrives ({career.Destination})");
            exam.DebugSetSemester(sem0);
            home.DebugSkipTo(sem0);
        }

        IEnumerator RunCards(CampusRx.Events.HomeBreakView view, System.Func<bool> running, string shot, int shotAt = 0)
        {
            float w = 0f;
            while (!running() && w < 4f) { w += 0.1f; yield return 0.1f; }
            Check(running(), $"{shot}: the cards open");
            int n = 0;
            while (running() && n < 12)
            {
                yield return 0.4f;
                if (n == shotAt) yield return Screenshot(shot);
                view.DebugChoose(n % Mathf.Max(1, view.OptionCount));
                yield return 0.4f;
                view.DebugContinue();
                n++;
            }
            yield return 0.3f;
            Check(!running(), $"{shot}: the cards close after {n} pages");
        }

        IEnumerator RunTopics()
        {
            var topics = Object.FindAnyObjectByType<CampusRx.NPC.NpcTopics>();
            Check(topics != null && CampusRx.NPC.NpcTopics.Instance == topics, "NPC topics service present");
            if (topics == null) yield break;
            yield return 0.3f;
            var seen = new System.Collections.Generic.HashSet<string>();
            int got = 0, bad = 0;
            for (int i = 0; i < 400; i++)
            {
                var k = topics.Pick();
                if (k == null) continue;
                got++;
                if (!CampusRx.Core.Loc.Has(k)) bad++;
                seen.Add(k.Substring(0, k.LastIndexOf('.')));
            }
            Check(got > 100 && bad == 0, $"topic lines picked ({got}/400, {bad} missing keys)");
            Check(seen.Contains("npc.topic.gossip") && seen.Contains("npc.topic.freshman"), $"topics fit the moment: {string.Join(", ", seen)}");
            var npc = Object.FindObjectsByType<CampusRx.NPC.NpcTalk>(FindObjectsSortMode.None).FirstOrDefault(n => n.IsAvailable(session));
            if (npc != null)
            {
                session.TeleportPlayer(npc.transform.position + npc.transform.forward * 1.4f, Quaternion.LookRotation(-npc.transform.forward).eulerAngles.y);
                yield return 0.5f;
                npc.Interact(session);
                yield return 0.6f;
                yield return Screenshot("npc_topic");
            }
        }

        IEnumerator RunSunRun()
        {
            var run = Object.FindAnyObjectByType<CampusRx.Events.SunRun>();
            var phone = Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>();
            var player = Object.FindAnyObjectByType<CampusRx.Player.PlayerController>();
            Check(run != null && phone != null && player != null, "sunrun: tracker present");
            if (run == null || phone == null || player == null) yield break;
            var exam = Object.FindAnyObjectByType<CampusRx.Exams.FinalExamService>();
            int day = exam != null ? (exam.SemesterStartWeek - 1) * 7 + (int)run.Config.announceDay : (int)run.Config.announceDay;
            session.Clock.SetTime(new GameTime(day, run.Config.announceAt.Minutes + 5));
            yield return 0.4f;
            Check(phone.Thread(CampusRx.Phone.PhoneThreads.Class).Any(m => m.textKey == "sunrun.announce"), "sunrun: the monitor announces the requirement");

            // Find a straight, open stretch of outdoor ground (NavMesh and colliders both clear).
            Vector3 origin = session.Player.position, dir = Vector3.forward;
            bool found = false;
            foreach (var place in session.Campus.Places)
            {
                if (place == null || found) continue;
                var o = place.Entrance + (place.Entrance - place.transform.position).normalized * 6f;
                if (!NavMesh.SamplePosition(o, out var nh, 3f, NavMesh.AllAreas)) continue;
                for (int k = 0; k < 8 && !found; k++)
                {
                    var d = Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward;
                    if (NavMesh.Raycast(nh.position, nh.position + d * 25f, out _, NavMesh.AllAreas)) continue;
                    if (Physics.SphereCast(nh.position + Vector3.up * 0.6f, 0.4f, d, out _, 25f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (place.ContainsPoint(nh.position, 0.5f)) continue;
                    origin = nh.position; dir = d; found = true;
                }
            }
            Check(found, $"sunrun: found open ground to run on ({origin})");
            IEnumerator Run(float seconds)
            {
                session.TeleportPlayer(origin + Vector3.up * 0.05f, Quaternion.LookRotation(dir).eulerAngles.y);
                yield return 0.5f;
                player.AutoMove = dir;
                player.AutoSprint = true;
                for (float t = 0f; t < seconds; t += 0.25f)
                {
                    yield return 0.25f;
                }
                player.AutoSprint = false;
                player.AutoMove = null;
                yield return 0.3f;
            }

            session.Clock.SetTime(new GameTime(day, run.Config.eveningFrom.Minutes + 20));
            float before = run.Km;
            yield return Run(3f);
            Check(run.Km > before + 0.005f, $"sunrun: running outdoors in the evening counts ({before:0.000} -> {run.Km:0.000} km)");
            session.Clock.SetTime(new GameTime(day, 13 * 60));
            before = run.Km;
            yield return Run(2f);
            Check(Mathf.Abs(run.Km - before) < 0.0001f, "sunrun: running at noon doesn't count");

            run.DebugAdd(run.Config.targetKm);
            Check(run.Km >= run.Config.targetKm, "sunrun: reaching the target");
            CampusRx.Quests.QuestEvents.Raise("exam.final.b"); // the report card settles it
            yield return 0.3f;
            Check(phone.Thread(CampusRx.Phone.PhoneThreads.Class).Any(m => m.textKey == "sunrun.pass"), "sunrun: the report card counts a full semester as passed");
            Check(run.Km < 0.01f, "sunrun: the distance resets for the new semester");
            session.ModifyStats(credits: 5, notify: false);
            int credits = session.Stats.credits;
            CampusRx.Quests.QuestEvents.Raise("exam.final.c");
            yield return 0.3f;
            Check(phone.Thread(CampusRx.Phone.PhoneThreads.Counselor).Any(m => m.textKey == "sunrun.fail") && session.Stats.credits < credits,
                $"sunrun: an empty semester costs credits ({credits:0} -> {session.Stats.credits:0})");
        }

        IEnumerator RunBanners()
        {
            var banners = Object.FindAnyObjectByType<CampusRx.Events.CampusBanners>();
            var exam = Object.FindAnyObjectByType<CampusRx.Exams.FinalExamService>();
            Check(banners != null && exam != null, "banners: calendar switch present");
            if (banners == null || exam == null) yield break;
            int start = exam.SemesterStartWeek;
            int Day(int week, int weekday) => (start + week - 2) * 7 + weekday;
            exam.DebugSetSemester(1);
            session.Clock.SetTime(new GameTime(Day(1, 2), 10 * 60));
            banners.Refresh();
            Check(banners.IsShown("gate", CampusRx.Events.BannerWhen.FreshersWeek) && banners.IsShown("canteen_2", CampusRx.Events.BannerWhen.FreshersWeek),
                $"banners: freshers' week has welcome banners ({banners.ActiveCount} up)");
            session.Clock.SetTime(new GameTime(Day(2, 2), 10 * 60));
            banners.Refresh();
            Check(banners.ActiveCount == 0, $"banners: an ordinary week has none ({banners.ActiveCount} up)");
            session.Clock.SetTime(new GameTime(Day(exam.Config.semesterWeeks, 1), 10 * 60));
            banners.Refresh();
            Check(banners.IsShown("library", CampusRx.Events.BannerWhen.FinalWeek), "banners: the final week has the exam-integrity banner");
            yield return 0.5f;
            var sign = GameObject.Find("Banner_exam_library")?.GetComponentInChildren<TextMesh>();
            Check(sign != null && sign.text.Length > 3, $"banners: the slogan is lettered ({sign?.text})");
            session.Clock.SetTime(new GameTime(Day(1, 2), 10 * 60));
            banners.Refresh();
        }

        IEnumerator RunCet()
        {
            var cet = Object.FindAnyObjectByType<CampusRx.Exams.CetExam>();
            var home = Object.FindAnyObjectByType<CampusRx.Events.HomeBreak>();
            var career = Object.FindAnyObjectByType<CampusRx.Exams.CareerPath>();
            var exam = Object.FindAnyObjectByType<CampusRx.Exams.FinalExamService>();
            var phone = Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>();
            Check(cet != null && exam != null && phone != null && cet.View != null, "cet: service, final exam, phone and card view present");
            if (cet == null || exam == null || phone == null || cet.View == null) yield break;
            if (home != null) home.DebugSuspended = true;
            if (career != null) career.DebugSuspended = true;
            int sem0 = exam.Semester, start = exam.SemesterStartWeek;
            int Day(int week, CampusRx.Core.Weekday d) => (start + week - 2) * 7 + (int)d;
            var cfg = cet.Config;
            cet.DebugReset();
            exam.DebugSetSemester(2);
            session.ModifyStats(money: 200, notify: false);
            session.Clock.SetTime(new GameTime(Day(cfg.registerWeek, cfg.registerDay), cfg.registerAt.Minutes + 5));
            yield return 0.4f;
            var cls = phone.Thread(CampusRx.Phone.PhoneThreads.Class);
            var ask = cls.LastOrDefault(m => m.textKey == "cet.register");
            Check(ask != null && ask.AwaitingReply, "cet: in 大一下 the monitor opens CET-4 sign-up");
            int money = session.Stats.money;
            if (ask != null) phone.Reply(ask, 0);
            Check(cet.Registered && session.Stats.money == money - cfg.fee, $"cet: signing up costs the fee (¥{money} -> ¥{session.Stats.money})");
            cet.DebugSetPrep(cfg.englishTarget, cfg.studyTarget);
            session.Clock.SetTime(new GameTime(Day(cfg.examWeek, cfg.examDay) - 1, cfg.eveAt.Minutes + 5));
            yield return 0.4f;
            Check(phone.Thread(CampusRx.Phone.PhoneThreads.Dorm).Any(m => m.textKey == "cet.eve"), "cet: a roommate reminds you the evening before");
            session.Clock.SetTime(new GameTime(Day(cfg.examWeek, cfg.examDay), cfg.examAt.Minutes + 5));
            yield return RunCards(cet.View, () => cet.IsRunning, "cet_exam");
            Check(cet.LastScore >= cfg.passLine && cet.Passed == 4, $"cet: scored on the spot, and well prepared CET-4 passes ({cet.LastScore}/710)");
            Check(session.Clock.Now.MinuteOfDay >= cfg.examAt.Minutes + cfg.durationMinutes - 1, $"cet: the exam takes the morning (now {session.Clock.Now.MinuteOfDay / 60}:{session.Clock.Now.MinuteOfDay % 60:00})");
            Check(phone.Thread(CampusRx.Phone.PhoneThreads.Family).Any(m => m.textKey == "cet.mum.pass4"), "cet: Mum hears about it");
            // Next semester: sign-up is for CET-6.
            exam.DebugSetSemester(3);
            session.Clock.SetTime(new GameTime(Day(cfg.registerWeek, cfg.registerDay), cfg.registerAt.Minutes + 5));
            yield return 0.4f;
            Check(cls.Any(m => m.textKey == "cet.register" && m.AwaitingReply), "cet: the next sign-up is for CET-6");
            cet.DebugReset();
            exam.DebugSetSemester(sem0);
            if (home != null) home.DebugSuspended = false;
            if (career != null) career.DebugSuspended = false;
        }

        IEnumerator RunNightTalk()
        {
            var talk = Object.FindAnyObjectByType<CampusRx.Events.DormNightTalk>();
            var room = GameObject.Find("DormRoom_309");
            var bed = room != null ? room.GetComponentsInChildren<CampusRx.Interactions.Bed>().FirstOrDefault() : null;
            Check(talk != null && bed != null && talk.View != null, "night talk: service and the 309 bed present");
            if (talk == null || bed == null) yield break;
            talk.DebugSuspended = false;
            talk.DebugChance = 1f;
            int day0 = session.Clock.Now.Day + 3;
            session.Clock.SetTime(new GameTime(day0, 23 * 60));
            session.TeleportPlayer(bed.transform.position + Vector3.up * 0.1f, 0f);
            yield return 0.4f;
            float mood = session.Stats.mood;
            bed.Interact(session);
            yield return 0.3f;
            Check(talk.IsRunning && session.Clock.Now.Day == day0, "night talk: going to bed at 23:00 starts a late-night chat first");
            yield return Screenshot("night_talk");
            talk.View.DebugChoose(0);
            yield return 0.4f;
            talk.View.DebugContinue();
            for (float t = 0f; t < 8f && session.Clock.Now.Day == day0; t += 0.2f) yield return 0.2f;
            Check(!talk.IsRunning && session.Clock.Now.Day == day0 + 1, $"night talk: then you sleep through to the morning (day {session.Clock.Now.Day})");
            // The next night is too soon for another one.
            session.Clock.SetTime(new GameTime(day0 + 1, 23 * 60));
            yield return 0.3f;
            bed.Interact(session);
            yield return 0.3f;
            Check(!talk.IsRunning, "night talk: not two nights in a row");
            for (float t = 0f; t < 8f && session.Clock.Now.Day == day0 + 1; t += 0.2f) yield return 0.2f;
            talk.DebugChance = -1f;
        }

        IEnumerator RunCourseRush()
        {
            var rush = Object.FindAnyObjectByType<CampusRx.Events.CourseRush>();
            var exam = Object.FindAnyObjectByType<CampusRx.Exams.FinalExamService>();
            var phone = Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>();
            Check(rush != null && exam != null && phone != null && rush.View != null, "course rush: service, final exam, phone and card view present");
            if (rush == null || exam == null || phone == null || rush.View == null) yield break;
            int sem0 = exam.Semester;
            rush.DebugReset();
            exam.DebugSetSemester(1);
            session.Clock.SetTime(new GameTime(rush.RushDay, 20 * 60 + 30));
            yield return 1.2f;
            Check(!rush.IsRunning, "course rush: no rush in semester 1 (courses are assigned)");
            exam.DebugSetSemester(2);
            int day = rush.RushDay;
            if (day < session.Clock.Now.Day) { Check(true, "course rush: rush day already past, skipped"); exam.DebugSetSemester(sem0); yield break; }
            session.Clock.SetTime(new GameTime(day, 19 * 60 + 5));
            yield return 1.2f;
            Check(!rush.IsRunning && phone.Thread(CampusRx.Phone.PhoneThreads.Class).Any(m => m.textKey == "rush.remind"), "course rush: the monitor posts the 8 pm reminder in the class chat");
            session.Clock.SetTime(new GameTime(day, 20 * 60 + 5));
            for (float t = 0f; t < 3f && !rush.IsRunning; t += 0.2f) yield return 0.2f;
            Check(rush.IsRunning && rush.View.OptionCount == 3, "course rush: at 20:00 the one-card rush opens with 3 options");
            yield return Screenshot("course_rush");
            rush.View.DebugChoose(0);
            yield return 0.4f;
            Check(!string.IsNullOrEmpty(rush.LastCourse), $"course rush: instant result ({(rush.LastGood ? "good" : "bad")}: {rush.LastCourse})");
            yield return Screenshot("course_rush_result");
            rush.View.DebugContinue();
            yield return 0.4f;
            Check(!rush.IsRunning && !rush.View.IsShowing, "course rush: the card closes");
            yield return 1.2f;
            Check(!rush.IsRunning, "course rush: only once per semester");
            exam.DebugSetSemester(sem0);
        }

        IEnumerator RunTasting()
        {
            var o = Object.FindAnyObjectByType<CampusRx.Events.CanteenTasting>();
            var phone = Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>();
            var canteen = session.Campus.Places.FirstOrDefault(p => p.PlaceId == "canteen_2");
            Check(o != null && phone != null && canteen != null && o.View != null, "tasting: service, phone, canteen 2 and card view present");
            if (o == null || phone == null || canteen == null || o.View == null) yield break;
            o.DebugReset();
            o.DebugSuspended = false;
            int day = o.NextTastingDay(session.Clock.Now.Day + 1);
            session.TeleportPlayer(canteen.Entrance + (canteen.Entrance - canteen.Inside).normalized * 12f + Vector3.up * 0.05f, 0f);
            session.Clock.SetTime(new GameTime(day, 10 * 60 + 35));
            yield return 1.5f;
            Check(!o.IsRunning && phone.Thread(CampusRx.Phone.PhoneThreads.Class).Any(m => m.textKey == "tasting.rumour"), "tasting: 10:30 rumour in the class chat; no card before lunch");
            session.Clock.SetTime(new GameTime(day, 11 * 60 + 40));
            yield return 1.2f;
            Check(!o.IsRunning, "tasting: no card while outside the canteen");
            session.TeleportPlayer(canteen.Inside + Vector3.up * 0.05f, 0f);
            for (float t = 0f; t < 3f && !o.IsRunning; t += 0.2f) yield return 0.2f;
            Check(o.IsRunning && o.View.OptionCount == 3, "tasting: walking into canteen 2 at lunch opens the one card with 3 options");
            yield return Screenshot("tasting");
            o.View.DebugChoose(0);
            yield return 0.4f;
            Check(!string.IsNullOrEmpty(o.LastResultKey), $"tasting: instant result ({o.LastResultKey})");
            yield return Screenshot("tasting_result");
            o.View.DebugContinue();
            yield return 0.4f;
            Check(!o.IsRunning && !o.View.IsShowing, "tasting: the card closes");
            yield return 1.2f;
            Check(!o.IsRunning, "tasting: only once that day");
        }

        IEnumerator RunOutage()
        {
            var o = Object.FindAnyObjectByType<CampusRx.Events.DormOutage>();
            { var other = Object.FindAnyObjectByType<CampusRx.Events.DormInspection>(); if (other != null) other.DebugSuspended = true; }
            var phone = Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>();
            var dorm = session.Campus.Places.FirstOrDefault(p => p.PlaceId == "dorm_a");
            Check(o != null && phone != null && dorm != null && o.View != null, "outage: service, phone, dorm and card view present");
            if (o == null || phone == null || dorm == null || o.View == null) yield break;
            o.DebugReset();
            o.DebugSuspended = false;
            int day = o.NextOutageDay(session.Clock.Now.Day + 1);
            session.TeleportPlayer(dorm.Entrance + (dorm.Entrance - dorm.Inside).normalized * 12f + Vector3.up * 0.05f, 0f);
            session.Clock.SetTime(new GameTime(day, 21 * 60 + 5));
            yield return 1.5f;
            Check(!o.IsRunning && phone.Thread(CampusRx.Phone.PhoneThreads.Dorm).Any(m => m.textKey == "outage.chat"), "outage: 21:00 the dorm chat says the Wi-Fi is down; no card while outside");
            session.TeleportPlayer(dorm.Inside + Vector3.up * 0.05f, 0f);
            for (float t = 0f; t < 3f && !o.IsRunning; t += 0.2f) yield return 0.2f;
            Check(o.IsRunning && o.View.OptionCount == 4, "outage: walking into the dorm opens the one card with 4 options");
            yield return Screenshot("outage");
            o.View.DebugChoose(1);
            yield return 0.4f;
            Check(!string.IsNullOrEmpty(o.LastResultKey), $"outage: instant result ({o.LastResultKey})");
            yield return Screenshot("outage_result");
            o.View.DebugContinue();
            yield return 0.4f;
            Check(!o.IsRunning && !o.View.IsShowing, "outage: the card closes");
            yield return 1.2f;
            Check(!o.IsRunning, "outage: only once that night");
            session.Clock.SetTime(new GameTime(day + 1, 21 * 60 + 10));
            yield return 1.2f;
            Check(!o.IsRunning, "outage: not on the next night");
        }

        /// <summary>
        /// Campus cats the way a player meets them: walk up and pet (the cat must not run), then sprint at another
        /// (it runs a few metres once), chase it at a sprint (it has settled and stays) and pet it; a shy cat that
        /// bolts on the first try must let you pet it on the second.
        /// </summary>
        IEnumerator RunCatWalk()
        {
            var player = Object.FindAnyObjectByType<CampusRx.Player.PlayerController>();
            var interactor = Object.FindAnyObjectByType<CampusRx.Player.PlayerInteractor>();
            var cats = Object.FindObjectsByType<CampusRx.Wildlife.CampusCat>().Where(c => c.GetComponent<NavMeshAgent>() is { isOnNavMesh: true }).ToArray();
            Check(player != null && interactor != null && cats.Length >= 2, $"catwalk: player, interactor and 2+ cats ({cats.Length})");
            if (player == null || interactor == null || cats.Length < 2) yield break;
            // Names suit the coat (no white 大橘) and don't repeat.
            var wild = Resources.FindObjectsOfTypeAll<CampusRx.Wildlife.WildlifeConfig>().FirstOrDefault();
            var wrong = new System.Collections.Generic.List<string>();
            foreach (var c in cats)
            {
                int n = int.Parse(c.NameKey.Substring(c.NameKey.Length - 2));
                string need = wild != null && wild.catNameCoats != null && n - 1 < wild.catNameCoats.Length ? wild.catNameCoats[n - 1] : "";
                string coat = string.Join("/", c.GetComponentsInChildren<Renderer>().Select(r => r.sharedMaterial != null ? r.sharedMaterial.name : "").Distinct());
                if (!string.IsNullOrEmpty(need) && !coat.Contains(need)) wrong.Add($"{c.name} {Loc.Get(c.NameKey)} ({coat})");
            }
            Check(wrong.Count == 0, $"catwalk: every cat's name suits its coat ({string.Join(", ", wrong)})");
            Check(cats.Select(c => c.NameKey).Distinct().Count() == cats.Length, $"catwalk: no two cats share a name ({string.Join(" ", cats.Select(c => Loc.Get(c.NameKey)))})");
            session.Clock.SetTime(new GameTime(session.Clock.Now.Day, 10 * 60));

            // A start point `dist` m from the cat with a clear, walkable straight line to it.
            bool StartNear(CampusRx.Wildlife.CampusCat cat, float dist, out Vector3 start)
            {
                var c = cat.transform.position;
                for (int k = 0; k < 16; k++)
                {
                    var d = Quaternion.Euler(0f, k * 22.5f, 0f) * Vector3.forward;
                    if (!NavMesh.SamplePosition(c + d * dist, out var hit, 1f, NavMesh.AllAreas)) continue;
                    if (NavMesh.Raycast(hit.position, c, out _, NavMesh.AllAreas)) continue;
                    var dir = c - hit.position; dir.y = 0f;
                    if (Physics.SphereCast(hit.position + Vector3.up * 0.8f, 0.3f, dir.normalized, out _, Mathf.Max(0.1f, dir.magnitude - 0.8f), ~0, QueryTriggerInteraction.Ignore)) continue;
                    start = hit.position; return true;
                }
                start = default; return false;
            }
            // Move towards the cat (re-aimed every step) until within `near` m or out of time; tracks whether it ran.
            bool fledDuring = false;
            IEnumerator Approach(CampusRx.Wildlife.CampusCat cat, bool sprint, float near, float seconds)
            {
                fledDuring = false;
                player.AutoSprint = sprint;
                for (float t = 0f; t < seconds; t += 0.1f)
                {
                    var to = cat.transform.position - player.transform.position; to.y = 0f;
                    if (to.magnitude < near) break;
                    player.AutoMove = to.normalized;
                    yield return 0.1f;
                    fledDuring |= cat.IsFleeing;
                }
                player.AutoMove = null;
                player.AutoSprint = false;
                // Face the cat for the E prompt.
                var look = cat.transform.position - player.transform.position; look.y = 0f;
                if (look.sqrMagnitude > 0.01f) player.transform.rotation = Quaternion.LookRotation(look);
                yield return 0.3f;
            }
            float Dist(CampusRx.Wildlife.CampusCat cat) { var d = cat.transform.position - player.transform.position; d.y = 0f; return d.magnitude; }

            // 1) Walk up and pet.
            var a = cats[0];
            bool okA = StartNear(a, 7f, out var startA);
            Check(okA, $"catwalk: open approach to cat A ({a.name})");
            if (okA)
            {
                session.TeleportPlayer(startA + Vector3.up * 0.05f, Quaternion.LookRotation(a.transform.position - startA).eulerAngles.y);
                yield return 0.6f;
                yield return Approach(a, false, 1.1f, 14f);
                Check(!fledDuring && Dist(a) < 1.6f, $"catwalk: walking up, the cat stays (fled {fledDuring}, {Dist(a):0.0} m)");
                Check(interactor.Current == a, $"catwalk: E prompt on the cat ({(interactor.Current != null ? interactor.Current.name : "none")})");
                session.ModifyStats(mood: 50f - session.Stats.mood);
                float m0 = session.Stats.mood;
                void LogToast(string t) => Debug.Log($"[Smoke] catwalk toast: {t}");
                session.ToastRequested += LogToast;
                for (int tries = 0; tries < 2 && session.Stats.mood <= m0; tries++)
                {
                    if (interactor.Current != a) yield return Approach(a, false, 1.1f, 8f);
                    Debug.Log($"[Smoke] catwalk try {tries}: prompt {(interactor.Current != null ? interactor.Current.name : "none")}, fleeing {a.IsFleeing}, dist {Dist(a):0.0}, locked {session.InputLocked}, ui {session.UiOpen}");
                    yield return PressKey(UnityEngine.InputSystem.Key.E);
                    yield return 0.5f;
                }
                session.ToastRequested -= LogToast;
                Check(session.Stats.mood > m0, $"catwalk: petting by walking up works within 2 tries (mood {m0:0} -> {session.Stats.mood:0})");
                yield return 1.5f;
                // The camera swings round so the player doesn't hide the cat.
                var camT = Camera.main != null ? Camera.main.transform : null;
                if (camT != null)
                {
                    var line = a.transform.position - player.transform.position; line.y = 0f;
                    var fwd = camT.forward; fwd.y = 0f;
                    float dot = Mathf.Abs(Vector3.Dot(fwd.normalized, line.normalized));
                    Check(dot < 0.6f, $"catwalk: camera looks at the pair from the side (|cos| {dot:0.00})");
                }
                yield return Screenshot("catwalk_pet");
            }

            // 2) Sprint at a cat: it runs once, then settles; chase it at a sprint and pet it.
            var b = cats.Skip(1).OrderBy(c => (c.transform.position - a.transform.position).sqrMagnitude > 900f ? 0 : 1).First();
            bool okB = StartNear(b, 9f, out var startB);
            Check(okB, $"catwalk: open approach to cat B ({b.name})");
            if (okB)
            {
                session.TeleportPlayer(startB + Vector3.up * 0.05f, Quaternion.LookRotation(b.transform.position - startB).eulerAngles.y);
                yield return 0.6f;
                yield return Approach(b, true, 1.1f, 3f);
                bool ran = fledDuring || b.IsFleeing;
                Check(ran, "catwalk: sprinting straight at a cat startles it");
                for (float t = 0f; t < 6f && b.IsFleeing; t += 0.2f) yield return 0.2f;
                Check(!b.IsFleeing && b.IsCalm, $"catwalk: after a short run the cat settles (fleeing {b.IsFleeing}, calm {b.IsCalm})");
                yield return Approach(b, true, 1.1f, 10f);
                Check(!fledDuring && Dist(b) < 1.8f, $"catwalk: chasing at a sprint, the settled cat stays put (fled {fledDuring}, {Dist(b):0.0} m)");
                session.ModifyStats(mood: 50f - session.Stats.mood);
                float m1 = session.Stats.mood;
                for (int tries = 0; tries < 3 && session.Stats.mood <= m1; tries++)
                {
                    if (interactor.Current != b) yield return Approach(b, false, 1.1f, 8f);
                    Check(interactor.Current == b || tries > 0, $"catwalk: E prompt on the chased cat ({(interactor.Current != null ? interactor.Current.name : "none")})");
                    yield return PressKey(UnityEngine.InputSystem.Key.E);
                    yield return 0.5f;
                }
                Check(session.Stats.mood > m1, $"catwalk: the chased cat can be petted (mood {m1:0} -> {session.Stats.mood:0})");
            }
        }

        /// <summary>Shop sets: buy 小黄龙 / 背带裤, the wardrobe's set row then dresses them (and the centre parting is in the hair row).</summary>
        IEnumerator RunOutfits()
        {
            var shop = Object.FindAnyObjectByType<CampusRx.Shop.ShopService>();
            var wardrobe = Object.FindAnyObjectByType<CampusRx.Characters.Wardrobe>();
            var view = Object.FindAnyObjectByType<CampusRx.Characters.WardrobeView>();
            var rig = GameObject.FindWithTag("Player")?.GetComponent<CampusRx.Characters.CharacterRig>();
            Check(shop != null && wardrobe != null && view != null && rig != null, "outfits: shop, wardrobe and player rig present");
            if (shop == null || wardrobe == null || view == null || rig == null) yield break;
            shop.DebugReset();
            session.Clock.SetTime(new GameTime(session.Clock.Now.Day, 12 * 60));
            session.ModifyStats(money: 500);
            var catalog = rig.Catalog;
            var dragonSet = System.Array.Find(catalog.sets, x => x.id == "dragon");
            var overallsSet = System.Array.Find(catalog.sets, x => x.id == "overalls");
            Check(dragonSet != null && overallsSet != null && !dragonSet.IsAvailable(catalog) && !overallsSet.IsAvailable(catalog), "outfits: both sets exist and are locked before buying");
            foreach (var (itemId, set, pieces) in new[] {
                ("outfit_dragon_set", "dragon", new[] { "top_dragon_onesie", "bottom_dragon", "hat_dragon_hood", "shoes_dragon" }),
                ("outfit_overalls_set", "overalls", new[] { "top_shirt_white", "bottom_overalls_grey", "hand_basketball", "hair_middle_part" }) })
            {
                var item = shop.Config.items.FirstOrDefault(i => i.id == itemId);
                Check(item != null && shop.Buy(item) == CampusRx.Shop.ShopService.BuyResult.Bought, $"outfits: {itemId} bought");
                Check(pieces.All(CampusRx.Characters.OutfitUnlocks.Has), $"outfits: {itemId} unlocks all {pieces.Length} pieces");
                var wp = wardrobe.Position;
                session.TeleportPlayer(new Vector3(wp.x, wp.y + 0.05f, wp.z), 0f);
                yield return 0.3f;
                wardrobe.Interact(session);
                view.SelectRow(0);
                var want = System.Array.Find(catalog.sets, x => x.id == set);
                for (int k = 0; k < 20 && !want.Matches(rig.Appearance); k++) view.Step(1);
                Check(want.Matches(rig.Appearance), $"outfits: the set row dresses the {set} set (top {rig.Appearance.top})");
                if (set == "overalls")
                {
                    view.SelectRow(1);
                    for (int k = 0; k < 30 && rig.Appearance.hair != "hair_middle_part"; k++) view.Step(1);
                    Check(rig.Appearance.hair == "hair_middle_part", $"outfits: centre parting in the hair row ({rig.Appearance.hair})");
                }
                yield return 0.4f;
                yield return Screenshot("outfit_" + set);
                view.Close(false);
                yield return 0.2f;
            }
        }

        IEnumerator RunKittens()
        {
            var k = Object.FindAnyObjectByType<CampusRx.Events.CampusKittens>();
            var exam = Object.FindAnyObjectByType<CampusRx.Exams.FinalExamService>();
            var phone = Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>();
            var box = Object.FindAnyObjectByType<CampusRx.Events.KittenBox>(FindObjectsInactive.Include);
            Check(k != null && exam != null && phone != null && box != null && k.View != null, "kittens: service, box, phone and card view present");
            if (k == null || exam == null || phone == null || box == null || k.View == null) yield break;
            int sem0 = exam.Semester;
            k.DebugReset();
            exam.DebugSetSemester(3);
            int first = k.FirstDay;
            if (first < session.Clock.Now.Day) { Check(true, "kittens: kitten week already past, skipped"); exam.DebugSetSemester(sem0); yield break; }
            session.Clock.SetTime(new GameTime(first, 12 * 60 + 1));
            yield return 1.2f;
            Check(!k.IsOn && !k.Props.activeSelf, "kittens: no box in an autumn semester");
            exam.DebugSetSemester(4);
            session.Clock.SetTime(new GameTime(first, 12 * 60 + 5));
            yield return 1.2f;
            Check(k.IsOn && k.Props.activeSelf && phone.Thread(CampusRx.Phone.PhoneThreads.Dorm).Any(m => m.textKey == "kitten.chat"), "kittens: in the spring week the box is out and the dorm chat spots it");
            session.TeleportPlayer(box.Position + Vector3.up * 0.05f, 0f);
            yield return 0.6f;
            yield return Screenshot("kittens_box");
            Check(box.IsAvailable(session), "kittens: E at the box is available");
            box.Interact(session);
            yield return 0.4f;
            Check(k.IsRunning && k.View.OptionCount == 3, "kittens: the one card opens with 3 options");
            yield return Screenshot("kittens");
            k.View.DebugChoose(0);
            yield return 0.4f;
            Check(k.LastResult == "kitten.name.result", $"kittens: naming result ({k.LastResult})");
            yield return Screenshot("kittens_result");
            k.View.DebugContinue();
            yield return 0.4f;
            Check(!k.IsRunning && !box.IsAvailable(session), "kittens: card closed, once a day");
            session.Clock.SetTime(new GameTime(first + 8, 9 * 60));
            yield return 1.2f;
            Check(!k.IsOn && !k.Props.activeSelf && phone.Thread(CampusRx.Phone.PhoneThreads.Club).Any(m => m.textKey == "kitten.adopted"), "kittens: after the week the box is gone and the cat club says they were adopted");
            exam.DebugSetSemester(sem0);
        }

        IEnumerator RunInspection()
        {
            var o = Object.FindAnyObjectByType<CampusRx.Events.DormInspection>();
            { var other = Object.FindAnyObjectByType<CampusRx.Events.DormOutage>(); if (other != null) other.DebugSuspended = true; }
            var phone = Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>();
            var dorm = session.Campus.Places.FirstOrDefault(p => p.PlaceId == "dorm_a");
            Check(o != null && phone != null && dorm != null && o.View != null, "inspect: service, phone, dorm and card view present");
            if (o == null || phone == null || dorm == null || o.View == null) yield break;
            o.DebugReset();
            o.DebugSuspended = false;
            int day = o.NextInspectionDay(session.Clock.Now.Day + 1);
            session.TeleportPlayer(dorm.Entrance + (dorm.Entrance - dorm.Inside).normalized * 12f + Vector3.up * 0.05f, 0f);
            session.Clock.SetTime(new GameTime(day, 20 * 60 + 5));
            yield return 1.5f;
            Check(!o.IsRunning && phone.Thread(CampusRx.Phone.PhoneThreads.Dorm).Any(m => m.textKey == "inspect.chat"), "inspect: 20:00 the dorm chat warns about the room check; no card while outside");
            session.TeleportPlayer(dorm.Inside + Vector3.up * 0.05f, 0f);
            for (float t = 0f; t < 3f && !o.IsRunning; t += 0.2f) yield return 0.2f;
            Check(o.IsRunning && o.View.OptionCount == 4, "inspect: walking into the dorm opens the one card with 4 options");
            yield return Screenshot("inspect");
            o.View.DebugChoose(1);
            yield return 0.4f;
            Check(!string.IsNullOrEmpty(o.LastResultKey), $"inspect: instant result ({o.LastResultKey})");
            yield return Screenshot("inspect_result");
            o.View.DebugContinue();
            yield return 0.4f;
            Check(!o.IsRunning && !o.View.IsShowing, "inspect: the card closes");
            yield return 1.2f;
            Check(!o.IsRunning, "inspect: only once that night");
            session.Clock.SetTime(new GameTime(day + 1, 20 * 60 + 10));
            yield return 1.2f;
            Check(!o.IsRunning, "inspect: not on the next night");
        }

        IEnumerator RunFitness()
        {
            var rush = Object.FindAnyObjectByType<CampusRx.Events.FitnessTest>();
            var exam = Object.FindAnyObjectByType<CampusRx.Exams.FinalExamService>();
            var phone = Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>();
            Check(rush != null && exam != null && phone != null && rush.View != null, "fitness: service, final exam, phone and card view present");
            if (rush == null || exam == null || phone == null || rush.View == null) yield break;
            int sem0 = exam.Semester;
            rush.DebugReset();
            exam.DebugSetSemester(2);
            session.Clock.SetTime(new GameTime(rush.TestDay, 15 * 60 + 30));
            yield return 1.2f;
            Check(!rush.IsRunning, "fitness: no test in a spring semester");
            exam.DebugSetSemester(3);
            int day = rush.TestDay;
            if (day < session.Clock.Now.Day) { Check(true, "fitness: rush day already past, skipped"); exam.DebugSetSemester(sem0); yield break; }
            session.Clock.SetTime(new GameTime(day, 12 * 60 + 5));
            yield return 1.2f;
            Check(!rush.IsRunning && phone.Thread(CampusRx.Phone.PhoneThreads.Class).Any(m => m.textKey == "fit.remind"), "fitness: the monitor posts the noon reminder in the class chat");
            session.Clock.SetTime(new GameTime(day, 15 * 60 + 5));
            for (float t = 0f; t < 3f && !rush.IsRunning; t += 0.2f) yield return 0.2f;
            Check(rush.IsRunning && rush.View.OptionCount == 3, "fitness: at 15:00 the one-card test opens with 3 options");
            yield return Screenshot("fitness");
            rush.View.DebugChoose(0);
            yield return 0.4f;
            Check(!string.IsNullOrEmpty(rush.LastGrade), $"fitness: instant result ({(rush.LastGood ? "good" : "bad")}: {rush.LastGrade})");
            yield return Screenshot("fitness_result");
            rush.View.DebugContinue();
            yield return 0.4f;
            Check(!rush.IsRunning && !rush.View.IsShowing, "fitness: the card closes");
            yield return 1.2f;
            Check(!rush.IsRunning, "fitness: only once per semester");
            exam.DebugSetSemester(sem0);
        }

        IEnumerator RunConfession()
        {
            var conf = Object.FindAnyObjectByType<CampusRx.Events.DormConfession>();
            var spot = Resources.FindObjectsOfTypeAll<CampusRx.Events.ConfessionSpot>().FirstOrDefault(x => x.gameObject.scene.IsValid());
            var phone = Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>();
            Check(conf != null && spot != null && conf.Props != null, "confession: service, props and cheer spot present");
            if (conf == null || spot == null || phone == null) yield break;
            conf.DebugForce = true;
            int day = session.Clock.Now.Day + 1;
            session.Clock.SetTime(new GameTime(day, 18 * 60));
            conf.Refresh();
            Check(!conf.Props.activeSelf, "confession: nothing there before 21:00");
            session.Clock.SetTime(new GameTime(day, 21 * 60 + 20));
            conf.Refresh();
            yield return 0.3f;
            Check(conf.IsOn && conf.Props.activeSelf, "confession: the candle heart and the crowd appear in the evening");
            Check(phone.Thread(CampusRx.Phone.PhoneThreads.Dorm).Any(m => m.textKey == "confess.dorm"), "confession: a roommate shouts about it in the dorm chat");
            session.TeleportPlayer(spot.Position + Vector3.up * 0.1f, Quaternion.LookRotation(spot.transform.position - spot.Position).eulerAngles.y);
            yield return 1.0f;
            yield return Screenshot("confession");
            Check(spot.IsAvailable(session), "confession: you can cheer");
            float mood = session.Stats.mood;
            spot.Interact(session);
            yield return 0.3f;
            Check(!string.IsNullOrEmpty(conf.LastOutcome) && conf.CheeredTonight && !spot.IsAvailable(session), $"confession: cheering gets an ending ({conf.LastOutcome}), once per evening");
            session.Clock.SetTime(new GameTime(day, 23 * 60));
            conf.Refresh();
            Check(!conf.Props.activeSelf, "confession: cleared away by 23:00");
            conf.DebugForce = false;
        }

        IEnumerator RunSnow()
        {
            var snow = Object.FindAnyObjectByType<CampusRx.Weather.SnowDay>();
            var spot = Resources.FindObjectsOfTypeAll<CampusRx.Weather.SnowFightSpot>().FirstOrDefault(x => x.gameObject.scene.IsValid());
            var weather = Object.FindAnyObjectByType<CampusRx.Weather.WeatherService>();
            var exams = Object.FindAnyObjectByType<CampusRx.Exams.FinalExamService>();
            var phone = Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>();
            Check(snow != null && spot != null && snow.Props != null && weather != null && exams != null, "snow: service, props and snowball-fight spot present");
            if (snow == null || spot == null || weather == null || exams == null || phone == null) yield break;
            // Calendar: exactly one snow day in an autumn semester, none in a spring one.
            int start = (exams.SemesterStartWeek - 1) * 7, len = exams.Config.semesterWeeks * 7;
            int sem0 = exams.Semester;
            exams.DebugSetSemester(1);
            int autumn = Enumerable.Range(start, len).Count(d => snow.IsSnowDay(d));
            exams.DebugSetSemester(2);
            int spring = Enumerable.Range(start, len).Count(d => snow.IsSnowDay(d));
            exams.DebugSetSemester(1);
            int snowDay = Enumerable.Range(start, len).FirstOrDefault(d => snow.IsSnowDay(d));
            Check(autumn == 1 && spring == 0 && !weather.ForecastFor(snowDay, out _, out _), $"snow: one snow day per autumn semester (day {snowDay}), none in spring, no rain that day");
            exams.DebugSetSemester(sem0);

            int day = session.Clock.Now.Day + 1;
            session.Clock.SetTime(new GameTime(day, 6 * 60 + 30));
            snow.DebugForce = true;
            snow.Refresh();
            yield return 0.3f;
            Check(snow.IsToday && snow.Covered && snow.Props.activeSelf, "snow: the campus is white and snowmen stand by the doors");
            session.Clock.SetTime(new GameTime(day, 7 * 60 + 30));
            snow.Refresh();
            Check(phone.Thread(CampusRx.Phone.PhoneThreads.Dorm).Any(m => m.textKey == "snow.dorm"), "snow: a roommate shouts about it in the dorm chat");
            var lib = snow.Props.transform.Find("Snowman_library") ?? snow.Props.transform.Cast<Transform>().FirstOrDefault(t => t.name.StartsWith("Snowman_"));
            if (lib != null)
            {
                var from = lib.position + lib.forward * 4.5f;
                session.TeleportPlayer(from, Quaternion.LookRotation(lib.position - from).eulerAngles.y);
                // The fall fades in over fadeSeconds of game time; a slow editor (long frames, clamped deltaTime) needs longer.
                float waited = 0f;
                while (!snow.IsFalling && waited < 10f) { waited += 0.5f; yield return 0.5f; }
                Check(snow.IsFalling, $"snow: flakes are falling in the morning (after {waited:0.0} s)");
                yield return Screenshot("snow_snowman");
            }
            session.TeleportPlayer(spot.Position + Vector3.up * 0.1f, Quaternion.LookRotation(spot.transform.position - spot.Position).eulerAngles.y);
            yield return 1.5f;
            yield return Screenshot("snow_fight");
            Check(spot.IsAvailable(session), "snow: snowball fight offered by the dorm");
            spot.Interact(session);
            yield return 0.4f;
            var view = snow.View;
            Check(snow.IsRunning && view.OptionCount == 3, "snow: the snowball-fight card opens with 3 choices");
            yield return Screenshot("snow_card");
            view.DebugChoose(1);
            yield return 0.3f;
            view.DebugContinue();
            yield return 0.4f;
            Check(!snow.IsRunning && snow.PlayedToday && snow.SnowmanBuiltToday && !spot.IsAvailable(session), "snow: one fight a day; 'build a snowman' leaves yours by the dorm");
            var mine = snow.Props.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Snowman_Mine");
            Check(mine != null && mine.gameObject.activeInHierarchy, "snow: your snowman is standing there");
            snow.DebugForce = false;
            session.Clock.SetTime(new GameTime(day + 1, 9 * 60));
            snow.Refresh();
            yield return 0.3f;
            Check(!snow.Covered && !snow.Props.activeSelf, "snow: melted by the next day");
        }

        IEnumerator RunClinic()
        {
            var sick = Object.FindAnyObjectByType<CampusRx.Health.SicknessService>();
            var desk = Object.FindAnyObjectByType<CampusRx.Health.ClinicDesk>();
            var view = Object.FindAnyObjectByType<CampusRx.Health.ClinicBillView>();
            var session = Object.FindAnyObjectByType<CampusRx.Core.GameSession>();
            Check(sick != null && desk != null && view != null && session != null, "sickness service, clinic desk and bill view present");
            if (sick == null || desk == null || view == null || session == null) yield break;
            yield return 1f;
            sick.Catch("cold", "health.cause.rain");
            yield return 0.3f;
            var pc = session.Player.GetComponent<CampusRx.Player.PlayerController>();
            Check(sick.IsIll && pc != null && pc.SprintBlocked, "catching a cold blocks sprinting");
            Check(CampusRx.Health.SicknessService.CurrentNameKey == "health.illness.cold", "the HUD knows you have a cold");
            // walk up to the registration window
            var point = desk.transform.Find("Point");
            session.TeleportPlayer(point.position + desk.transform.forward * 1.2f, desk.transform.eulerAngles.y + 180f);
            yield return 1.5f;
            yield return Screenshot("clinic_entrance");
            int money = session.Stats.money;
            desk.Interact(session);
            float t = 0f;
            while (!view.IsOpen && t < 15f) { t += 0.2f; yield return 0.2f; }
            Check(view.IsOpen, "after the visit the clinic bill opens");
            yield return 0.5f;
            yield return Screenshot("clinic_bill");
            var bill = desk.LastBill;
            Check(bill != null && bill.total > 50f && bill.personal < 15 && bill.personal >= 1, $"bill: total {bill?.total:0.00}, insurance {bill?.insurance:0.00}, subsidy {bill?.subsidy:0.00}, you pay {bill?.personal}");
            Check(bill != null && Mathf.Abs(bill.total - bill.insurance - bill.subsidy - bill.personal) < 0.011f, "the receipt adds up");
            Check(bill != null && session.Stats.money == money - bill.personal, $"only the personal share is charged (money {money} → {session.Stats.money})");
            Check(!sick.IsIll && !pc.SprintBlocked, "the doctor cures you and you can sprint again");
            view.Close();
            yield return 0.3f;
            Check(!view.IsOpen && !session.UiOpen, "the bill closes");

            // 病假条: the note arrives in the counselor chat → forward → approved leave excuses a roll call.
            var leave = Object.FindAnyObjectByType<CampusRx.Health.SickLeave>();
            var phoneSvc = Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>();
            var rollCall = Object.FindAnyObjectByType<RollCallService>();
            Check(leave != null && phoneSvc != null && rollCall != null, "sick leave, phone and roll call present");
            if (leave != null && phoneSvc != null && rollCall != null && bill != null)
            {
                var ct = phoneSvc.Thread(CampusRx.Phone.PhoneThreads.Counselor);
                CampusRx.Phone.PhoneMessage noteMsg = null;
                for (int i = ct.Count - 1; i >= 0 && noteMsg == null; i--) if (ct[i].textKey == "leave.note") noteMsg = ct[i];
                Check(bill.leaveDays >= 1 && noteMsg != null && noteMsg.textKey == "leave.note" && noteMsg.AwaitingReply && leave.NoteWaiting,
                    $"the doctor's sick note ({bill.leaveDays} day) arrives in the counselor chat");
                Check(!leave.Covers(session.Clock.Now.Day), "the leave is not approved before forwarding");
                var pvLeave = Object.FindAnyObjectByType<CampusRx.Phone.PhoneView>();
                if (pvLeave != null) { pvLeave.OpenThread(CampusRx.Phone.PhoneThreads.Counselor); yield return 0.5f; yield return Screenshot("leave_note_phone"); }
                phoneSvc.Reply(noteMsg, 0);
                yield return 0.3f;
                if (pvLeave != null) { pvLeave.OpenThread(CampusRx.Phone.PhoneThreads.Counselor); yield return 0.5f; yield return Screenshot("leave_approved_phone"); pvLeave.SetOpen(false); yield return 0.3f; }
                Check(leave.Approved && leave.Covers(session.Clock.Now.Day), "forwarding gets the leave approved");
                session.Clock.SetTime(new GameTime(session.Clock.Now.Day, 8 * 60 + 15));
                yield return 0.2f;
                int credits = session.Stats.credits, used = leave.UsedCount;
                if (session.Schedule.TryGetCurrent(session.Clock.Now, out var cls) && !rollCall.HasActiveRollCall)
                {
                    rollCall.Trigger(cls, session.Clock.Now);
                    yield return 0.2f;
                    var dt = phoneSvc.Thread(CampusRx.Phone.PhoneThreads.Dorm);
                    Check(!rollCall.HasActiveRollCall && leave.UsedCount == used + 1 && dt[dt.Count - 1].textKey == "leave.rollcall" && session.Stats.credits == credits,
                        $"on sick leave a roll call costs nothing ({Loc.Get(dt[dt.Count - 1].textKey, dt[dt.Count - 1].args)})");
                }
                else Check(false, "a class is on at 8:15 for the roll-call check");
            }
            desk.Interact(session);
            yield return 0.3f;
            Check(!view.IsOpen, "when you are well the nurse sends you away");
        }

        IEnumerator RunFamily()
        {
            var fam = Object.FindAnyObjectByType<CampusRx.Events.FamilyTransfers>();
            var phone = Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>();
            var session = Object.FindAnyObjectByType<CampusRx.Core.GameSession>();
            Check(fam != null && phone != null && session != null, "family transfers present");
            if (fam == null || phone == null || session == null) yield break;
            yield return 1f;
            int before = fam.PendingCount, money = session.Stats.money;
            fam.SendAllowance(session.Clock.Now.Day);
            yield return 0.3f;
            var thread = phone.Thread(CampusRx.Phone.PhoneThreads.Family);
            var msg = thread.Count > 0 ? thread[thread.Count - 1] : null;
            Check(msg != null && msg.AwaitingReply && fam.PendingCount == before + 1, $"Mum's allowance arrives as a transfer waiting for 收款 ({(msg != null ? Loc.Get(msg.textKey, msg.args) : "none")})");
            Check(session.Stats.money == money, "the money is not added before accepting");
            phone.Reply(msg, 0);
            yield return 0.3f;
            Check(session.Stats.money == money + 200 && fam.PendingCount == before, $"收款 adds the allowance (money {money} → {session.Stats.money})");
            fam.SendTreat(session.Clock.Now.Day);
            yield return 0.3f;
            var treat = thread[thread.Count - 1];
            Check(treat.AwaitingReply && Loc.Get(treat.textKey, treat.args).Contains("20"), $"payday treat message ({Loc.Get(treat.textKey, treat.args)})");
            phone.Reply(treat, 0);
            yield return 0.2f;
            Check(session.Stats.money == money + 220, "收款 adds the treat");
        }

        IEnumerator RunFees()
        {
            var fees = Object.FindAnyObjectByType<CampusRx.Events.FeeCollections>();
            var phone = Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>();
            var session = Object.FindAnyObjectByType<CampusRx.Core.GameSession>();
            Check(fees != null && phone != null && session != null, "fee collections present");
            if (fees == null || phone == null || session == null) yield break;
            yield return 1f;
            session.ModifyStats(money: 300);
            int money = session.Stats.money;
            CampusRx.Phone.PhoneMessage Last(string t) { var l = phone.Thread(t); return l.Count > 0 ? l[l.Count - 1] : null; }

            // materials: ask → defer → pay
            fees.AskMaterial();
            yield return 0.3f;
            var ask = Last(CampusRx.Phone.PhoneThreads.Class);
            Check(ask != null && ask.AwaitingReply && fees.MaterialOwed, $"the monitor collects the materials fee ({(ask != null ? Loc.Get(ask.textKey, ask.args) : "none")})");
            string payLabel = ask != null ? Loc.Get(ask.replies[0].labelKey, ask.replies[0].args) : "";
            Check(payLabel.Contains("45"), $"the pay reply shows the amount ({payLabel})");
            phone.Reply(ask, 1);
            yield return 0.3f;
            Check(fees.MaterialOwed && session.Stats.money == money, "「手头紧」 defers without paying");
            fees.AskMaterial();
            yield return 0.3f;
            var pvFees = Object.FindAnyObjectByType<CampusRx.Phone.PhoneView>();
            if (pvFees != null) { pvFees.SetOpen(true); pvFees.OpenThread(CampusRx.Phone.PhoneThreads.Class); yield return 0.5f; yield return Screenshot("fees_class_phone"); pvFees.SetOpen(false); yield return 0.3f; }
            phone.Reply(Last(CampusRx.Phone.PhoneThreads.Class), 0);
            yield return 0.3f;
            Check(!fees.MaterialOwed && session.Stats.money == money - 45, $"paying the monitor charges ¥45 (money {money} → {session.Stats.money})");
            money = session.Stats.money;

            // electricity: ask → ignore → power cut → pay restores
            var lights = Object.FindObjectsByType<Light>(FindObjectsInactive.Include).Where(l => l.name == "Room_Light" && l.enabled).ToArray();
            fees.AskPower();
            yield return 0.3f;
            var power = Last(CampusRx.Phone.PhoneThreads.Dorm);
            Check(power != null && power.AwaitingReply && fees.PowerOwed, $"the roommate asks for the electricity share ({(power != null ? Loc.Get(power.textKey, power.args) : "none")})");
            float mood = session.Stats.mood;
            // Night, standing in 309 by your own desk, looking into the room.
            var myDesk = Resources.FindObjectsOfTypeAll<CampusRx.Events.AllNighterDesk>().FirstOrDefault(x => x.gameObject.scene.IsValid());
            var roomLights = myDesk != null ? CampusRx.Editor.Campus.FeeSetup.RoomLights(myDesk.transform) : new Light[0];
            if (myDesk != null && roomLights.Length > 0)
            {
                session.Clock.SetTime(new GameTime(session.Clock.Now.Day, 21 * 60 + 30));
                var mid = roomLights.Aggregate(Vector3.zero, (a, l) => a + l.transform.position) / roomLights.Length;
                var look = mid - myDesk.transform.position; look.y = 0f;
                // stand a step back from the far light, facing along the room
                var far = roomLights.OrderByDescending(l => Vector3.Distance(l.transform.position, myDesk.transform.position)).First().transform.position;
                var stand = new Vector3(far.x, myDesk.transform.position.y, far.z);
                var dir = (mid - stand); dir.y = 0f; if (dir.sqrMagnitude < 0.01f) dir = look;
                session.TeleportPlayer(stand, Quaternion.LookRotation(dir.normalized).eulerAngles.y);
                yield return 1.2f;
                yield return Screenshot("fees_room_lit");
            }
            fees.CutPower();
            yield return 0.5f;
            if (myDesk != null && roomLights.Length > 0) yield return Screenshot("fees_room_dark");
            int dark = Object.FindObjectsByType<Light>(FindObjectsInactive.Include).Count(l => l.name == "Room_Light" && !l.enabled);
            Check(fees.PowerCut && dark >= 2 && session.Stats.mood < mood, $"ignored too long, the room goes dark ({dark} lights off, mood {mood:0} → {session.Stats.mood:0})");
            if (pvFees != null) { pvFees.SetOpen(true); pvFees.OpenThread(CampusRx.Phone.PhoneThreads.Dorm); yield return 0.5f; yield return Screenshot("fees_dorm_phone"); pvFees.SetOpen(false); yield return 0.3f; }
            phone.Reply(Last(CampusRx.Phone.PhoneThreads.Dorm), 0);
            yield return 0.3f;
            int stillDark = Object.FindObjectsByType<Light>(FindObjectsInactive.Include).Count(l => l.name == "Room_Light" && !l.enabled);
            Check(!fees.PowerOwed && !fees.PowerCut && stillDark == 0 && session.Stats.money == money - 20, $"paying ¥20 brings the power back (money {money} → {session.Stats.money})");

            // short of money: the roommate covers you
            session.ModifyStats(money: -session.Stats.money);
            fees.AskPower();
            yield return 0.3f;
            phone.Reply(Last(CampusRx.Phone.PhoneThreads.Dorm), 0);
            yield return 0.3f;
            var covered = Last(CampusRx.Phone.PhoneThreads.Dorm);
            Check(fees.PowerOwed && !fees.PowerCut && covered != null && covered.textKey == "fees.power.covered", "with no money the roommate covers you");
            session.ModifyStats(money: 200);
        }

        IEnumerator RunKeys()
        {
            string prompt = Loc.Get("hud.prompt", "x");
            Check(prompt.Contains("[E]"), $"key hints show the keyboard key ({prompt})");
            InputGlyphs.SetGamepad(true);
            string padPrompt = Loc.Get("hud.prompt", "x"), padHint = Loc.Get("phone.hint");
            Check(padPrompt.Contains("[Y]") && !padHint.Contains("Tab"), $"with a gamepad the hints show its buttons ({padPrompt} / {padHint})");
            InputGlyphs.SetGamepad(false);
            var asset = Object.FindAnyObjectByType<CampusRx.Core.InputDeviceWatcher>() != null
                ? AssetDatabase.LoadAssetAtPath<UnityEngine.InputSystem.InputActionAsset>("Assets/InputSystem_Actions.inputactions") : null;
            var interact = asset != null ? asset.FindAction("Player/Interact") : null;
            KeyBindings.Set("interact", "<Keyboard>/f");
            yield return 0.2f;
            bool rebound = interact != null && interact.bindings.Any(b => b.effectivePath == "<Keyboard>/f");
            Check(rebound && Loc.Get("hud.prompt", "x").Contains("[F]"), "rebinding 互动 to F changes the action and the hint");
            KeyBindings.Set("jump", "<Keyboard>/f");
            Check(KeyBindings.Path("interact") == "<Keyboard>/space" && KeyBindings.Path("jump") == "<Keyboard>/f", "a key already in use is swapped");
            KeyBindings.ResetAll();
            yield return 0.2f;
            Check(KeyBindings.Path("interact") == "<Keyboard>/e" && interact != null && interact.bindings.Any(b => b.effectivePath == "<Keyboard>/e"), "恢复默认 restores E");

            var settingsView = Object.FindAnyObjectByType<CampusRx.UI.SettingsView>();
            var keysView = Object.FindAnyObjectByType<CampusRx.UI.KeyBindingsView>();
            Check(settingsView != null && keysView != null, "settings and key-binding page present");
            if (settingsView == null || keysView == null) yield break;
            settingsView.SetOpen(true);
            yield return 0.2f;
            keysView.Open();
            yield return 0.3f;
            Check(keysView.IsOpen && settingsView.IsOpen, "按键设置 opens over the settings menu");
            yield return Screenshot("keys_page");
            keysView.Close();
            yield return 0.2f;
            Check(settingsView.IsOpen, "closing the key page goes back to settings");
            settingsView.SetOpen(false);
        }

        IEnumerator RunIntro()
        {
            var title = Object.FindAnyObjectByType<CampusRx.UI.TitleScreen>();
            var prologue = Object.FindAnyObjectByType<CampusRx.Story.PrologueView>();
            Check(title != null && prologue != null, "title screen and prologue present");
            if (title == null || prologue == null) yield break;
            bool clockPaused = session.Clock.Paused;
            title.Open();
            yield return 1.6f;
            Check(title.IsMenuOpen && session.UiOpen && session.Clock.Paused, "the title screen holds the game (input locked, clock paused)");
            yield return Screenshot("title");
            title.Continue();
            yield return 1.2f;
            Check(!title.Blocking && !session.UiOpen && session.Clock.Paused == clockPaused, "继续游戏 hands the game back");

            title.PlayPrologue();
            float[] look = { 0f, 5f, 4f, 7.5f, 6.0f, 4.6f };
            for (int k = 1; k <= 5; k++)
            {
                float t = 0f;
                while ((prologue.Panel < k || prologue.Panel == k && prologue.PanelTime < look[k]) && t < 40f) { t += 0.05f; yield return 0.05f; }
                Check(prologue.Panel == k, $"prologue panel {k} plays");
                yield return Screenshot("prologue_" + k);
            }
            float w = 0f;
            while (title.Blocking && w < 20f) { w += 0.2f; yield return 0.2f; }
            Check(!title.Blocking && !session.UiOpen, "the prologue hands over to the campus at the white fade");
            yield return 0.8f;
            yield return Screenshot("prologue_wake");
            w = 0f;
            while (prologue.IsPlaying && w < 10f) { w += 0.2f; yield return 0.2f; }
            Check(!prologue.IsPlaying, "the prologue cleans up after the wake fade");

            title.PlayPrologue();
            yield return 3f;
            prologue.Skip();
            w = 0f;
            while (prologue.IsPlaying && w < 10f) { w += 0.2f; yield return 0.2f; }
            Check(!prologue.IsPlaying && !session.UiOpen && session.Clock.Paused == clockPaused, "skipping ends the prologue and gives the game back");
        }

        IEnumerator RunAlbum()
        {
            var album = Object.FindAnyObjectByType<CampusRx.Album.AlbumService>();
            var phoneView = Object.FindAnyObjectByType<CampusRx.Phone.PhoneView>();
            Check(album != null && phoneView != null, "四年相册: album service and phone present");
            if (album == null || phoneView == null) yield break;
            session.SetBusy(false);
            int before = album.Photos.Count;
            bool had = album.Has("swan");
            CampusRx.Quests.QuestEvents.Raise("swan.feed");
            float t = 0f;
            while (t < 6f && album.Photos.Count == before) { t += 0.2f; yield return 0.2f; }
            if (!had)
            {
                Check(album.Photos.Count == before + 1, $"feeding the swans takes an album photo ({album.Photos.Count - before})");
                if (album.Photos.Count > before)
                {
                    var p = album.Photos[album.Photos.Count - 1];
                    Check(p.id == "swan" && System.IO.File.Exists(album.PathOf(p)), "the photo is saved as a jpg");
                }
            }
            int n = album.Photos.Count;
            CampusRx.Quests.QuestEvents.Raise("swan.feed");
            yield return 2.5f;
            Check(album.Photos.Count == n, "a once-only moment is photographed once");
            phoneView.ShowApp(7);
            yield return 0.3f;
            Check(n == 0 || phoneView.AlbumTexture != null, "the phone album shows the newest photo");
            if (n > 0) yield return Screenshot("phone_album");
            phoneView.SetOpen(false);
        }

        IEnumerator RunNavBeacon()
        {
            var map = Object.FindAnyObjectByType<CampusRx.UI.MapView>();
            var beacon = Object.FindAnyObjectByType<CampusRx.UI.NavigationBeacon>();
            Check(map != null && beacon != null, "map view and navigation beacon present");
            if (map == null || beacon == null) yield break;
            session.ModifyStats(energy: 100f);
            map.SetOpen(true);
            yield return 0.2f;
            Check(map.Places.Count >= 8, $"the map lists the campus places ({map.Places.Count})");
            Check(map.Select("library"), "pick the library on the map");
            map.NavigateToSelection();
            yield return 0.8f;
            Check(beacon.BeamShown, "a pink beam marks the destination");
            if (session.Campus != null && session.Campus.TryGet("library", out var dorm))
            {
                var d = beacon.BeamPosition - dorm.Entrance; d.y = 0f;
                Check(d.magnitude < 3f, $"the beam stands at the library entrance ({d.magnitude:0.0} m)");
                var cam = Camera.main;
                if (cam != null)
                {
                    // Stand ~18 m away with a clear view of the entrance, the camera looking at it.
                    var away = session.Player.position - dorm.Entrance; away.y = 0f; away = away.normalized;
                    for (int k = 0; k < 16; k++)
                    {
                        var dir = Quaternion.Euler(0f, k * 22.5f, 0f) * away;
                        var from = dorm.Entrance + dir * 18f + Vector3.up * 1.6f;
                        if (!Physics.Linecast(from, dorm.Entrance + Vector3.up * 1.6f, ~0, QueryTriggerInteraction.Ignore)
                            && Physics.Raycast(from, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore)) { away = dir; break; }
                    }
                    float yaw = Quaternion.LookRotation(-away).eulerAngles.y;
                    session.TeleportPlayer(dorm.Entrance + away * 18f + Vector3.up * 0.2f, yaw);
                    var orbital = Object.FindAnyObjectByType<Unity.Cinemachine.CinemachineOrbitalFollow>();
                    if (orbital != null) orbital.HorizontalAxis.Value = Mathf.Repeat(yaw + 180f, 360f) - 180f;
                    yield return 1f;
                }
                yield return Screenshot("nav_beam");
            }
            session.ManualNavigationPlaceId = null;
            session.ManualNavigationPoint = null;
            yield return 0.5f;
            var guide = Object.FindAnyObjectByType<CampusRx.UI.NavigationGuide>();
            Check(guide != null && !guide.TargetIsManual, "clearing navigation drops the map destination (the guide falls back to class / errands)");

            // Inside the building of the next class, a small beam marks a free seat.
            var schedule = session.Schedule;
            if (schedule != null && schedule.TryGetNext(session.Clock.Now, out var next, out var startsAt)
                && session.Campus != null && session.Campus.TryGet(next.placeId, out var classPlace))
            {
                session.Clock.SetTime(startsAt.AddMinutes(-10));
                session.ModifyStats(energy: 100f);
                session.TeleportPlayer(classPlace.Inside + Vector3.up * 0.1f, 0f);
                yield return 1f;
                Check(beacon.SeatBeamShown, $"inside {next.placeId} before class, a beam marks a seat");
                if (beacon.SeatBeamShown) yield return Screenshot("nav_seat_beam");
            }
        }

        IEnumerator RunCherrySeason()
        {
            var cs = Object.FindAnyObjectByType<CampusRx.Events.CherrySeason>();
            var collect = Object.FindAnyObjectByType<CampusRx.Exploration.CollectibleService>();
            var exam = Object.FindAnyObjectByType<CampusRx.Exams.FinalExamService>();
            var spots = Resources.FindObjectsOfTypeAll<CampusRx.Events.CherryPhotoSpot>().Where(x => x.gameObject.scene.IsValid()).ToArray();
            var phoneSvc = Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>();
            Check(cs != null && collect != null && exam != null && phoneSvc != null && spots.Length == 4,
                $"樱花季: service and 4 photo spots present ({spots.Length})");
            if (cs == null || collect == null || exam == null || phoneSvc == null || spots.Length == 0) yield break;
            var c = cs.Config;
            Check(cs.CrownCount > 0, $"the cherry crowns are wired ({cs.CrownCount})");
            int first = exam.SemesterStartWeek + c.fromWeekOfSemester - 1;
            Check(cs.IsSeasonWeek(first) == cs.IsSpringSemester && !cs.IsSeasonWeek(first + c.weeks),
                $"bloom weeks follow the spring semester (semester {exam.Semester}, spring {cs.IsSpringSemester})");

            cs.DebugReset();
            cs.ForceSeason = false;
            yield return 0.2f;
            Check(!cs.BloomShown && cs.CurrentCrownMaterial != null && !cs.CurrentCrownMaterial.name.Contains("Blossom") && cs.VisitorsShown == 0,
                $"out of season the cherries wear leaves ({cs.CurrentCrownMaterial?.name})");
            Check(spots.All(sp => !sp.isActiveAndEnabled), "no photo spots out of season");

            cs.ForceSeason = true;
            int day = session.Clock.Now.Day + 1;
            while ((CampusRx.Core.Weekday)(day % 7) != CampusRx.Core.Weekday.Wednesday) day++;
            session.Clock.SetTime(new GameTime(day, c.announceAt.Minutes + 5));
            session.ModifyStats(energy: 100f);
            yield return 0.3f;
            var cls = phoneSvc.Thread(CampusRx.Phone.PhoneThreads.Class);
            Check(cls.Count > 0 && cls[cls.Count - 1].textKey == "cherry.announce", "the monitor announces the blossoms");
            Check(cs.BloomShown && cs.CurrentCrownMaterial != null && cs.CurrentCrownMaterial.name.Contains("Blossom"),
                $"in season the cherries bloom ({cs.CurrentCrownMaterial?.name})");
            Check(cs.VisitorsShown == Mathf.Min(c.weekdayVisitors, 99) && spots.All(sp => sp.isActiveAndEnabled),
                $"weekday: a few visitors, photo spots out ({cs.VisitorsShown})");
            session.Clock.SetTime(new GameTime(day + 3, 11 * 60)); // Saturday
            yield return 0.2f;
            Check(cs.VisitorsShown > c.weekdayVisitors, $"weekend: a crowd of visitors ({cs.VisitorsShown})");

            // Stroll under the blossoms, then a photo at each spot.
            var frame = spots.FirstOrDefault(sp => sp.EntryId == "frame") ?? spots[0];
            session.TeleportPlayer(frame.Position + frame.transform.forward * -2.5f + Vector3.up * 0.1f, frame.transform.eulerAngles.y);
            yield return 0.6f;
            Check(cs.StrollDay == session.Clock.Now.Day, "a stroll in the grove lifts the mood (once a day)");
            yield return Screenshot("cherry_season");
            string set = c.photoSetId;
            foreach (var sp in spots)
            {
                session.TeleportPlayer(sp.Position + Vector3.up * 0.1f, sp.transform.eulerAngles.y);
                yield return 0.3f;
                if (!collect.Has(set, sp.EntryId)) sp.Interact(session);
                yield return 0.1f;
            }
            Check(collect.Count(set) == collect.Total(set) && collect.Total(set) == 4, $"all cherry photos taken ({collect.Count(set)}/{collect.Total(set)})");
            session.Clock.SetTime(new GameTime(day + 3, 21 * 60));
            yield return 0.2f;
            Check(!cs.IsPhotoLight && cs.VisitorsShown == 0, "visitors leave in the evening, too dark for photos");
            cs.ForceSeason = null;
            yield return 0.1f;
        }

        IEnumerator RunGraduation()
        {
            var grad = Object.FindAnyObjectByType<CampusRx.Exams.GraduationService>();
            var exam = Object.FindAnyObjectByType<CampusRx.Exams.FinalExamService>();
            var desk = Object.FindAnyObjectByType<CampusRx.Exams.FinalExamDesk>();
            var view = Object.FindAnyObjectByType<CampusRx.Exams.GraduationView>();
            var phoneSvc = Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>();
            Check(grad != null && exam != null && desk != null && view != null && phoneSvc != null, "graduation: service, ceremony view and defence desk present");
            if (grad == null || exam == null || desk == null || view == null || phoneSvc == null) yield break;
            CampusRx.Phone.PhoneMessage Last(string thread)
            {
                var t = phoneSvc.Thread(thread);
                return t.Count > 0 ? t[t.Count - 1] : null;
            }
            // Jump to the thesis semester: it began last week, its exam day is two weeks out.
            grad.DebugReset();
            exam.DebugScheduleFromNow(2);
            exam.DebugSetSemester(grad.Config.semestersToGraduate);
            yield return 0.3f;
            Check(grad.IsThesisSemester && !exam.IsOpen, "the thesis semester replaces the final exam");
            var offer = Last(CampusRx.Phone.PhoneThreads.Curator);
            Check(offer != null && offer.textKey == "thesis.offer" && offer.AwaitingReply, "the supervisor sends a thesis topic");
            string first = grad.TopicText;
            Debug.Log("[Smoke] thesis topic: " + first);
            if (offer != null && offer.AwaitingReply) phoneSvc.Reply(offer, 1); // another one
            yield return 0.1f;
            var second = Last(CampusRx.Phone.PhoneThreads.Curator);
            Check(second != null && second.textKey == "thesis.reroll_offer" && grad.TopicText != first, $"换一个 draws a new topic ({grad.TopicText})");
            if (second != null && second.AwaitingReply) phoneSvc.Reply(second, 0); // keep it
            yield return 0.1f;
            Check(grad.TopicAccepted && Last(CampusRx.Phone.PhoneThreads.Curator)?.textKey == "thesis.accepted", "keeping the topic settles it");
            for (int k = 0; k < grad.Config.writingTarget + 2; k++) CampusRx.Quests.QuestEvents.Raise("library.study");
            Check(grad.Written == grad.Config.writingTarget, $"library study writes the thesis ({grad.Written}/{grad.Config.writingTarget})");

            // Defence day at the lectern.
            int day = grad.DefenceDay;
            session.Clock.SetTime(new GameTime(day, exam.Config.examStart.Minutes - 10));
            yield return 0.3f;
            Check(desk.IsAvailable(session) && desk.PromptKey == "thesis.prompt_defence", "the lectern holds the defence");
            session.TeleportPlayer(desk.Position + Vector3.up * 0.1f, 0f);
            yield return 0.4f;
            desk.Interact(session);
            CampusRx.MiniGames.Defense.DefenseController game = null;
            for (float t = 0f; t < 6f && (game == null || !game.IsRunning); t += 0.1f)
            {
                game = Object.FindAnyObjectByType<CampusRx.MiniGames.Defense.DefenseController>();
                yield return 0.1f;
            }
            Check(game != null && game.IsRunning && game.QuestionCount == 5, $"the defence: 5 questions ({game?.QuestionCount})");
            if (game == null || !game.IsRunning) yield break;
            yield return Screenshot("defense_intro");
            for (int q = 0; q < game.QuestionCount; q++)
            {
                game.DebugContinue(); // intro → question, or feedback → next question
                yield return 0.05f;
                if (q == 0) yield return Screenshot("defense_question");
                game.DebugAnswer(game.BestOption);
                yield return 0.05f;
                if (q == 0) yield return Screenshot("defense_feedback");
            }
            game.DebugContinue();
            yield return 0.2f;
            Check(game.Points == game.MaxPoints, $"best answers score full marks ({game.Points}/{game.MaxPoints})");
            yield return Screenshot("defense_summary");
            game.DebugContinue();
            for (float t = 0f; t < 6f && desk.Running; t += 0.1f) yield return 0.1f;
            yield return 0.3f;
            Check(grad.ThesisGrade == "thesis.grade.0" && grad.CeremonyDay == day + grad.Config.ceremonyAfterDays
                  && Last(CampusRx.Phone.PhoneThreads.Curator)?.textKey == "thesis.passed", $"an excellent thesis, ceremony scheduled ({grad.ThesisGrade}, day {grad.CeremonyDay})");

            // The ceremony.
            session.Clock.SetTime(new GameTime(grad.CeremonyDay, grad.Config.ceremonyAt.Minutes + 5));
            for (float t = 0f; t < 4f && !view.IsShowing; t += 0.1f) yield return 0.1f;
            Check(view.IsShowing && session.IsBusy, "the graduation ceremony rolls");
            yield return 4f;
            yield return Screenshot("graduation_roll");
            view.DebugFinish();
            yield return 0.3f;
            Check(grad.Graduated && !session.IsBusy && Last(CampusRx.Phone.PhoneThreads.Family)?.textKey == "grad.mum", "graduated: free mode, Mum writes");
            session.Clock.SetTime(new GameTime(exam.ExamDayIndex + 14, exam.Config.examStart.Minutes));
            yield return 0.3f;
            Check(!exam.IsOpen && !desk.IsAvailable(session), "no more exams after graduating");
        }

        IEnumerator RunArtGala()
        {
            var gala = Object.FindAnyObjectByType<CampusRx.Events.ArtGala>();
            var exam = Object.FindAnyObjectByType<CampusRx.Exams.FinalExamService>();
            var stage = Object.FindObjectsByType<ClubStage>().FirstOrDefault(x => x.ClubId == "band");
            var phoneSvc = Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>();
            var seat = Resources.FindObjectsOfTypeAll<CampusRx.Events.ArtGalaSeat>().FirstOrDefault(x => x.gameObject.scene.IsValid());
            Check(gala != null && exam != null && stage != null && seat != null, "arts gala: service, stage and audience spot present");
            if (gala == null || exam == null || stage == null || seat == null || phoneSvc == null) yield break;
            if (gala.GalaDay <= session.Clock.Now.Day) exam.DebugScheduleFromNow(exam.Config.semesterWeeks);
            var c = gala.Config;
            int day = gala.GalaDay;
            Check(day > session.Clock.Now.Day && (CampusRx.Core.Weekday)(day % 7) == c.day, $"the gala is ahead on a {c.day} (day {day})");
            session.Clock.SetTime(new GameTime(day - (int)c.day + (int)c.announceDay, c.announceAt.Minutes + 5));
            yield return 0.3f;
            var cls = phoneSvc.Thread(CampusRx.Phone.PhoneThreads.Class);
            Check(cls.Any(m => m.textKey == "gala.announce"), "the class monitor announces the gala");
            Check(!seat.gameObject.activeInHierarchy, "the gala dressing is hidden before the night");
            session.Clock.SetTime(new GameTime(day, c.start.Minutes + 10));
            if (session.Stats.energy < 40f) session.ModifyStats(energy: 60f);
            yield return 0.4f;
            Check(gala.IsOn && seat.gameObject.activeInHierarchy && seat.IsAvailable(session), "on gala night the stage is dressed and the audience spot opens");
            var stageRoot = stage.transform.parent;
            var p = stageRoot.position + stageRoot.forward * 13f;
            session.TeleportPlayer(new Vector3(p.x, 0.05f, p.z), Quaternion.LookRotation(-stageRoot.forward).eulerAngles.y);
            yield return 1.2f;
            {
                var camGo = new GameObject("_GalaShotCam");
                var cam = camGo.AddComponent<Camera>();
                cam.fieldOfView = 55f;
                UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).renderPostProcessing = true;
                CampusRx.Editor.Automation.SceneShots.Shoot(cam, stageRoot.position + stageRoot.forward * 15f + stageRoot.right * 3f + Vector3.up * 3.2f,
                    stageRoot.position + Vector3.up * 2.2f, "gala_stage_night.png");
                Object.Destroy(camGo);
            }

            int money = session.Stats.money;
            stage.Interact(session);
            RhythmController rc = null;
            for (float t = 0f; t < 5f && (rc == null || !rc.IsRunning); t += 0.1f)
            {
                rc = Object.FindAnyObjectByType<RhythmController>();
                yield return 0.1f;
            }
            Check(rc != null && rc.IsRunning, "gala: the band takes the stage");
            if (rc == null) yield break;
            rc.DebugAutoPlay = true;
            rc.DebugContinue();
            yield return 2f;
            rc.DebugFinishPerfect();
            yield return 0.4f;
            rc.DebugContinue();
            var runner = Object.FindAnyObjectByType<MiniGameRunner>();
            for (float t = 0f; t < 8f && runner != null && runner.IsRunning; t += 0.1f) yield return 0.1f;
            yield return 0.3f;
            Check(gala.Performances == 1 && gala.LastPrizeKey == "gala.prize.0", $"a perfect show wins first prize ({gala.LastPrizeKey})");
            Check(session.Stats.money >= money + c.prizeMoney[0], $"first prize pays ¥{c.prizeMoney[0]} (¥{money} → ¥{session.Stats.money})");
            stage.Interact(session);
            yield return 0.3f;
            Check(runner == null || !runner.IsRunning, "one gala performance per night");

            // Watch the rest of the show from the audience.
            session.Clock.SetTime(new GameTime(day, c.start.Minutes + 15));
            float mood = session.Stats.mood;
            session.ModifyStats(mood: -20f);
            mood = session.Stats.mood;
            yield return 0.3f;
            seat.Interact(session);
            for (float t = 0f; t < 6f && !seat.WatchedTonight(session); t += 0.1f) yield return 0.1f;
            yield return 1.5f;
            Check(seat.WatchedTonight(session) && session.Stats.mood > mood, $"watching the gala lifts mood ({mood:0} → {session.Stats.mood:0})");
            session.Clock.SetTime(new GameTime(day + 1, 9 * 60));
            yield return 0.3f;
            Check(!seat.gameObject.activeInHierarchy, "the dressing is cleared the next morning");
        }

        IEnumerator RunFinalExam()
        {
            var exam = Object.FindAnyObjectByType<CampusRx.Exams.FinalExamService>();
            var desk = Object.FindAnyObjectByType<CampusRx.Exams.FinalExamDesk>();
            var phoneSvc = Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>();
            var def = UnityEditor.AssetDatabase.LoadAssetAtPath<MiniGameDefinition>(CampusRx.Editor.MiniGames.FinalExamSceneBuilder.DefinitionPath);
            Check(exam != null && desk != null && def != null && phoneSvc != null, "final exam: service, lectern desk and game present");
            if (exam == null || desk == null || def == null || phoneSvc == null) yield break;
            CampusRx.Phone.PhoneMessage Last(string thread)
            {
                var t = phoneSvc.Thread(thread);
                return t.Count > 0 ? t[t.Count - 1] : null;
            }
            exam.DebugScheduleFromNow(1);
            for (int k = 0; k < exam.Config.studyTarget; k++) CampusRx.Quests.QuestEvents.Raise("library.study"); // revised all semester
            int semester = exam.Semester, examDay = exam.ExamDayIndex;
            Check((CampusRx.Core.Weekday)(examDay % 7) == exam.Config.examDay && examDay > session.Clock.Now.Day, $"the exam is on a {exam.Config.examDay} ahead (day {examDay})");
            // Monday of exam week: the counselor announces it.
            session.Clock.SetTime(new GameTime(examDay - (int)exam.Config.examDay, exam.Config.announceAt.Minutes + 5));
            yield return 0.3f;
            Check(Last(CampusRx.Phone.PhoneThreads.Counselor)?.textKey == "final.announce", "the counselor announces the final exam");
            // The night before: a roommate offers a cheat sheet; take it.
            session.Clock.SetTime(new GameTime(examDay - 1, exam.Config.cheatOfferAt.Minutes + 5));
            yield return 0.3f;
            var offer = phoneSvc.Thread(CampusRx.Phone.PhoneThreads.Dorm).LastOrDefault(m => m.textKey == "final.cheat_offer");
            Check(offer != null && offer.textKey == "final.cheat_offer" && offer.AwaitingReply, "a roommate offers a cheat sheet the night before");
            if (offer != null && offer.AwaitingReply) phoneSvc.Reply(offer, 0);
            Check(exam.HasCheatSheet, "taking it puts the cheat sheet in your pocket");
            // Oversleep: the doors close → one retake a week later.
            session.Clock.SetTime(new GameTime(examDay, exam.Config.examStart.Minutes + exam.Config.lateMinutes + 10));
            yield return 0.3f;
            Check(exam.IsRetake && exam.ExamDayIndex == examDay + exam.Config.retakeAfterDays && Last(CampusRx.Phone.PhoneThreads.Counselor)?.textKey == "final.missed",
                "missing the exam schedules a retake a week later");
            // Retake day: the lectern opens; sit it.
            session.Clock.SetTime(new GameTime(exam.ExamDayIndex, exam.Config.examStart.Minutes - 10));
            yield return 0.3f;
            Check(exam.IsOpen && desk.IsAvailable(session), "the exam desk is open before the start");
            session.TeleportPlayer(desk.Position + Vector3.up * 0.1f, 0f);
            yield return 0.5f;
            yield return Screenshot("final_desk");
            int moneyBefore = session.Stats.money;
            desk.Interact(session);
            CampusRx.MiniGames.FinalExam.FinalExamController game = null;
            for (float t = 0f; t < 6f && (game == null || !game.IsRunning); t += 0.1f)
            {
                game = Object.FindAnyObjectByType<CampusRx.MiniGames.FinalExam.FinalExamController>();
                yield return 0.1f;
            }
            Check(game != null && game.IsRunning && game.QuestionCount == 20 && game.PeeksLeft == 3, $"the final exam paper: 20 questions, 3 peeks ({game?.QuestionCount}, {game?.PeeksLeft})");
            if (game == null || !game.IsRunning) yield break;
            yield return Screenshot("final_intro");
            game.DebugStart();
            yield return 0.1f;
            game.DebugPeek(false);
            yield return 0.1f;
            Check(game.PeeksLeft == 2 && !game.Caught, "a lucky peek shows the answer");
            yield return Screenshot("final_peek");
            for (int q = 0; q < game.QuestionCount; q++)
            {
                if (q > 0) game.DebugContinue(); // to the next question before reading its answer
                game.DebugAnswer(game.CorrectOption);
                yield return 0.03f;
                if (q == 1) yield return Screenshot("final_question");
            }
            game.DebugContinue();
            yield return 0.2f;
            Check(game.Points == game.QuestionCount, $"every answer right ({game.Points}/{game.QuestionCount})");
            yield return Screenshot("final_summary");
            game.DebugContinue();
            for (float t = 0f; t < 6f && desk.Running; t += 0.1f) yield return 0.1f;
            yield return 0.3f;
            Check(exam.Semester == semester + 1 && exam.LastGrade == "A", $"report card: grade A, next semester ({exam.LastGrade}, {exam.LastTotal}, semester {exam.Semester})");
            Check(session.Stats.money >= moneyBefore + exam.Config.scholarship, $"an A brings the scholarship (¥{moneyBefore} → ¥{session.Stats.money})");
            var report = Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>().Thread(CampusRx.Phone.PhoneThreads.Counselor).LastOrDefault(m => m.textKey == "final.report"); // 阳光长跑 may post right after it
            Check(report != null, "the report card arrives from the counselor");
            if (report != null) Debug.Log("[Smoke] report card: " + Loc.Get(report.textKey, report.args).Replace('\n', ' '));
            Check(!exam.HasCheatSheet && session.Clock.Now >= new GameTime(examDay + exam.Config.retakeAfterDays, exam.Config.examStart.Minutes + exam.Config.durationMinutes - 1),
                "the cheat sheet is gone and the clock moved past the exam");
            yield return Screenshot("final_report");

            // A peek that gets caught: the paper is taken away.
            var runner = Object.FindAnyObjectByType<MiniGameRunner>();
            MiniGameResult caughtResult = null;
            if (runner != null && runner.TryRun(def, new MiniGameRequest(def.id, "", "final.title", 1, 3) { mode = "final", hints = 1 }, r => caughtResult = r))
            {
                game = null;
                for (float t = 0f; t < 6f && (game == null || !game.IsRunning); t += 0.1f)
                {
                    game = Object.FindAnyObjectByType<CampusRx.MiniGames.FinalExam.FinalExamController>();
                    yield return 0.1f;
                }
                if (game != null)
                {
                    game.DebugPeek(true);
                    yield return 0.2f;
                    yield return Screenshot("final_caught");
                    game.DebugContinue();
                }
                for (float t = 0f; t < 5f && caughtResult == null; t += 0.1f) yield return 0.1f;
            }
            Check(caughtResult != null && caughtResult.tag == "caught" && caughtResult.score == 0, "a caught peek ends the exam with 0, tagged caught");
        }

        IEnumerator RunWeeklyLetter()
        {
            var letter = Object.FindAnyObjectByType<CampusRx.Events.WeeklyLetter>();
            var phoneSvc = Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>();
            Check(letter != null && phoneSvc != null, "weekly letter: service present");
            if (letter == null || phoneSvc == null) yield break;
            Check(letter.Letters >= 1, $"Mum wrote at least once over the past weeks ({letter.Letters})");
            // Short of money on Sunday evening → a letter with pocket money.
            int day = session.Clock.Now.Day + 1;
            while ((CampusRx.Core.Weekday)(day % 7) != CampusRx.Core.Weekday.Sunday) day++;
            // Let anything due earlier that evening settle first (FamilyTransfers' 19:30 transfer / auto-deposit), then be broke.
            session.Clock.SetTime(new GameTime(day, 20 * 60 + 25));
            yield return 0.4f;
            session.ModifyStats(money: 10 - session.Stats.money, notify: false);
            int before = letter.Letters, threadBefore = phoneSvc.Thread(CampusRx.Phone.PhoneThreads.Family).Count;
            session.Clock.SetTime(new GameTime(day, 20 * 60 + 35));
            yield return 0.4f;
            var thread = phoneSvc.Thread(CampusRx.Phone.PhoneThreads.Family);
            Check(letter.Letters == before + 1 && thread.Skip(threadBefore).Any(m => m.textKey == "letter.mum.text"), "Mum writes on Sunday evening");
            Check(session.Stats.money >= 10 + 100, $"Mum sends pocket money when you are short (¥{session.Stats.money})");
            var lastLetter = thread.Skip(threadBefore).FirstOrDefault(x => x.textKey == "letter.mum.text"); // a catch-up letter may follow
            if (lastLetter != null)
            {
                var m = lastLetter;
                string text = Loc.Get(m.textKey, m.args);
                Debug.Log("[Smoke] letter: " + text.Replace('\n', ' '));
                Check(text.Contains("¥"), "the letter mentions the pocket money");
            }
        }

        IEnumerator RunWeekend()
        {
            var service = Object.FindAnyObjectByType<CampusRx.Events.WeekendEvents>();
            var spots = Object.FindObjectsByType<CampusRx.Events.WeekendEventSpot>(FindObjectsSortMode.None);
            Check(service != null && spots.Length == 2, $"weekend events: service and 2 spots ({spots.Length})");
            if (service == null || spots.Length == 0) yield break;
            int GoTo(CampusRx.Core.Weekday wd, int minute)
            {
                int day = session.Clock.Now.Day + 1;
                while ((CampusRx.Core.Weekday)(day % 7) != wd) day++;
                session.Clock.SetTime(new GameTime(day, minute));
                return day;
            }
            // Friday evening: the class chat announces the weekend.
            int before = service.Announcements;
            GoTo(CampusRx.Core.Weekday.Friday, 19 * 60 + 5);
            yield return 0.3f;
            Check(service.Announcements == before + 1, "the class chat announces the weekend on Friday evening");
            foreach (var spot in spots)
            {
                bool market = spot.EventId == "market";
                GoTo(market ? CampusRx.Core.Weekday.Saturday : CampusRx.Core.Weekday.Sunday, market ? 10 * 60 : 19 * 60 + 30);
                if (session.Stats.money < 40) session.ModifyStats(money: 40);
                session.ModifyStats(mood: -20f);
                session.TeleportPlayer(spot.Position + Vector3.up * 0.1f, 0f);
                yield return 0.6f;
                Check(spot.IsAvailable(session), $"{spot.EventId}: on at its time");
                yield return Screenshot("weekend_" + spot.EventId);
                var t0 = session.Clock.Now; int money0 = session.Stats.money; float mood0 = session.Stats.mood;
                spot.DebugResetDay();
                spot.Interact(session);
                for (float t = 0f; t < 10f && !session.IsBusy; t += 0.1f) yield return 0.1f;
                for (float t = 0f; t < 15f && session.IsBusy; t += 0.1f) yield return 0.1f;
                Check(session.Clock.Now - t0 >= 30 && session.Stats.mood > mood0, $"{spot.EventId}: time passes and mood rises ({t0} -> {session.Clock.Now}, mood {mood0:0} -> {session.Stats.mood:0})");
                if (market) Check(spot.LastFind != null && session.Stats.money != money0, $"market: found {spot.LastFind?.id}, money {money0} -> {session.Stats.money}");
            }
            // Outside the time the spot is gone.
            GoTo(CampusRx.Core.Weekday.Tuesday, 10 * 60);
            yield return 0.3f;
            Check(spots.All(sp => !sp.IsAvailable(session)), "weekend spots are closed on a weekday");
        }

        IEnumerator Run()
        {
            shot = 0; // static survives between playtests (domain reload is off)
            yield return 1f;
            session = Object.FindAnyObjectByType<GameSession>();
            Check(session != null, "GameSession exists");
            if (session == null)
                yield break;
            var save = Object.FindAnyObjectByType<SaveService>();
            save?.DeleteSave();
            if (OnlySections != null)
            {
                var select = Object.FindAnyObjectByType<CampusRx.UI.CharacterSelectView>();
                if (select != null && select.IsOpen) { yield return PressKey(UnityEngine.InputSystem.Key.Enter); yield return 0.3f; }
                foreach (var name in OnlySections)
                {
                    IEnumerator section = RunOnly(name.Trim());
                    if (section == null) { Check(false, "unknown playtest section " + name); continue; }
                    yield return section;
                }
                save?.DeleteSave();
                Debug.Log(failures == 0 ? "[Smoke] PLAYTEST OK" : $"[Smoke] PLAYTEST: {failures} failure(s)");
                yield break;
            }

            // The full flow jumps semesters and times: no story cards waiting for Enter, no side-quest pacing.
            { var hb = Object.FindAnyObjectByType<CampusRx.Events.HomeBreak>(); if (hb != null) hb.DebugSuspended = true; }
            { var cp = Object.FindAnyObjectByType<CampusRx.Exams.CareerPath>(); if (cp != null) cp.DebugSuspended = true; }
            { var ce = Object.FindAnyObjectByType<CampusRx.Exams.CetExam>(); if (ce != null) ce.DebugSuspended = true; }
            { var nt = Object.FindAnyObjectByType<CampusRx.Events.DormNightTalk>(); if (nt != null) nt.DebugSuspended = true; }
            { var cr = Object.FindAnyObjectByType<CampusRx.Events.CourseRush>(); if (cr != null) cr.DebugSuspended = true; }
            { var ft = Object.FindAnyObjectByType<CampusRx.Events.FitnessTest>(); if (ft != null) ft.DebugSuspended = true; }
            { var dn = Object.FindAnyObjectByType<CampusRx.Events.DormOutage>(); if (dn != null) dn.DebugSuspended = true; }
            { var di = Object.FindAnyObjectByType<CampusRx.Events.DormInspection>(); if (di != null) di.DebugSuspended = true; }
            { var tc = Object.FindAnyObjectByType<CampusRx.Events.CanteenTasting>(); if (tc != null) tc.DebugSuspended = true; }
            { var qs = Object.FindAnyObjectByType<CampusRx.Quests.QuestService>(); if (qs != null) qs.DebugNoPacing = true; }

            // --- New game: 选择角色 (boy / girl). Play the girls' room checks, then go on as a boy. ---
            var profile = Object.FindAnyObjectByType<CampusRx.Characters.PlayerProfile>();
            var selectView = Object.FindAnyObjectByType<CampusRx.UI.CharacterSelectView>();
            Check(profile != null && selectView != null, "player profile and character select screen exist");
            if (profile != null && selectView != null)
            {
                if (selectView.IsOpen)
                {
                    Check(session.InputLocked, "character select locks player input");
                    yield return Screenshot("character_select_boy");
                    yield return PressKey(UnityEngine.InputSystem.Key.RightArrow);
                    Check(selectView.Selected == PlayerGender.Female, $"→ picks the girl ({selectView.Selected})");
                    yield return 0.3f;
                    yield return Screenshot("character_select_girl");
                    yield return PressKey(UnityEngine.InputSystem.Key.Enter);
                    yield return 0.2f;
                    Check(!selectView.IsOpen && session.Gender == PlayerGender.Female && !session.InputLocked, $"Enter confirms the girl ({session.Gender})");
                }
                else
                {
                    Debug.Log("[Smoke] a save was loaded: no character select screen; switching to the girl by hand");
                    profile.Choose(PlayerGender.Female);
                }
                yield return 0.3f;
                Check(Loc.Get("phone.sender.roommate2") == Loc.Get("phone.sender.roommate2#f"), $"girls' room: roommate names use the 'f' variant ({Loc.Get("phone.sender.roommate2")})");
                var mates = Object.FindObjectsByType<CampusRx.Interactions.Roommate>(FindObjectsSortMode.None);
                int girls = 0;
                foreach (var m in mates)
                {
                    var rig = m.GetComponentInChildren<CampusRx.Characters.CharacterRig>();
                    if (rig != null && rig.Catalog != null && CampusRx.Characters.OutfitCatalog.Fits(rig.Catalog.Find(rig.Appearance.hair), PlayerGender.Female)) girls++;
                }
                Check(mates.Length == 3 && girls == 3, $"girls' room: the three roommates are girls ({girls}/{mates.Length})");
                var spawner = Object.FindAnyObjectByType<NpcSpawner>();
                int residents = 0, sameGender = spawner != null ? spawner.CountPlayerDormResidents(PlayerGender.Female, out residents) : 0;
                Check(residents >= 4 && sameGender == residents, $"girls' building: every NPC living in the player's dorm is a girl ({sameGender}/{residents})");
                var girlRig = session.Player != null ? session.Player.GetComponentInChildren<CampusRx.Characters.CharacterRig>() : null;
                Check(girlRig != null && CampusRx.Characters.OutfitCatalog.Fits(girlRig.Catalog.Find(girlRig.Appearance.hair), PlayerGender.Female), "the player is dressed as a girl");
                if (mates.Length > 0)
                {
                    var r = mates[0].transform.position;
                    var camGo = new GameObject("_RoomShotCam");
                    var cam = camGo.AddComponent<Camera>();
                    cam.depth = 100f; cam.fieldOfView = 70f; cam.nearClipPlane = 0.05f;
                    camGo.transform.position = r + mates[0].transform.forward * 0.9f + mates[0].transform.right * 0.6f + Vector3.up * 1.5f;
                    camGo.transform.LookAt(r + Vector3.up * 0.8f);
                    yield return 0.3f;
                    yield return Screenshot("girls_room");
                    Object.Destroy(camGo);
                }
                // The rest of the playtest plays the boy (and checks the switch back).
                profile.Choose(PlayerGender.Male);
                yield return 0.2f;
                sameGender = spawner != null ? spawner.CountPlayerDormResidents(PlayerGender.Male, out residents) : 0;
                Check(session.Gender == PlayerGender.Male && Loc.Get("phone.sender.roommate2") != Loc.Get("phone.sender.roommate2#f") && sameGender == residents,
                    $"switching back to the boy restores names and the boys' building ({sameGender}/{residents})");
            }

            // --- Clock runs ---
            var t0 = session.Clock.Now;
            yield return 2.5f * session.Clock.Config.realSecondsPerGameMinute; // ≥ 2 game minutes at any clock speed
            Check(session.Clock.Now - t0 >= 2, $"clock advances ({t0} -> {session.Clock.Now})");
            yield return Screenshot("start");

            // --- Koi swim in the water (look down at one from the bank) ---
            CampusRx.Wildlife.KoiSchool biggest = null;
            foreach (var k in Object.FindObjectsByType<CampusRx.Wildlife.KoiSchool>(FindObjectsSortMode.None))
                if (biggest == null || k.transform.childCount > biggest.transform.childCount) biggest = k;
            Check(biggest != null && biggest.transform.childCount > 0, $"koi spawned ({(biggest != null ? biggest.transform.childCount : 0)} in the biggest school)");
            if (biggest != null && biggest.transform.childCount > 0)
            {
                var koi = biggest.transform.GetChild(0);
                var start = koi.position;
                var camGo = new GameObject("_KoiShotCam");
                var cam = camGo.AddComponent<Camera>();
                cam.depth = 100f; cam.fieldOfView = 50f;
                camGo.transform.position = koi.position + new Vector3(-2.5f, 3.2f, -2.5f);
                camGo.transform.LookAt(koi.position);
                yield return 0.4f;
                yield return Screenshot("koi");
                // Mirror reflections on the lake: look across the biggest water surface at the far bank.
                var mirror = Object.FindAnyObjectByType<CampusRx.Core.PlanarReflection>();
                var lake = mirror != null ? mirror.LargestWater : null;
                Check(lake != null, "the lakes have mirror reflections");
                if (lake != null)
                {
                    mirror.ViewOverride = cam;
                    // From the koi (always in water) pick the direction with the longest run of open water.
                    Vector3 bestDir = Vector3.forward; int bestRun = -1;
                    for (int d = 0; d < 12; d++)
                    {
                        var dir = Quaternion.Euler(0f, d * 30f, 0f) * Vector3.forward;
                        int run = 0;
                        for (float m = 4f; m <= 80f; m += 4f, run++)
                        {
                            var probe = new Vector3(start.x, 6f, start.z) + dir * m;
                            if (Physics.Raycast(probe, Vector3.down, out var hit, 20f) && hit.point.y > -0.3f) break; // land
                        }
                        if (run > bestRun) { bestRun = run; bestDir = dir; }
                    }
                    camGo.transform.position = new Vector3(start.x, 1.8f, start.z) - bestDir * 3f;
                    camGo.transform.rotation = Quaternion.LookRotation(bestDir + Vector3.down * 0.1f);
                    yield return 0.5f;
                    Check(mirror.Rendering && mirror.Texture != null, "the mirror camera renders while the lake is in view");
                    yield return Screenshot("lake_mirror");
                    var turned = camGo.transform.rotation;
                    camGo.transform.rotation = Quaternion.LookRotation(Vector3.up);
                    yield return 0.3f;
                    Check(!mirror.Rendering, "the mirror camera stops when no water is in view");
                    camGo.transform.rotation = turned;
                    mirror.ViewOverride = null;
                }
                camGo.transform.position = koi.position + new Vector3(-16f, 4f, -12f);
                camGo.transform.LookAt(koi.position);
                yield return 0.3f;
                yield return Screenshot("water_wide");
                Object.Destroy(camGo);
                Check((koi.position - start).sqrMagnitude > 0.01f, "koi move");
            }

            // --- Frame time over 3 s at the dorm with NPCs around (editor numbers: slower than a build) ---
            int frames = 0;
            double sampleStart = UnityEditor.EditorApplication.timeSinceStartup;
            int frameStart = Time.frameCount;
            yield return 3f;
            frames = Time.frameCount - frameStart;
            double seconds = UnityEditor.EditorApplication.timeSinceStartup - sampleStart;
            Debug.Log($"[Smoke] editor play-mode FPS (throttled when Unity is unfocused; check Stats in a focused Game view) ~{frames / seconds:0} ({frames} frames in {seconds:0.0} s), " +
                      $"memory {UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1024 * 1024)} MB allocated");
            using (var batches = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Batches Count"))
            using (var setPass = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "SetPass Calls Count"))
            using (var tris = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Triangles Count"))
            {
                yield return 0.5f;
                Debug.Log($"[Smoke] render stats at spawn: {batches.LastValue} batches, {setPass.LastValue} set-pass calls, {tris.LastValue / 1000}k triangles");
            }

            // --- NPCs ---
            var npcs = Object.FindObjectsByType<NpcAgent>();
            Check(npcs.Length > 0, $"NPCs spawned ({npcs.Length})");
            int onMesh = npcs.Count(n => n.GetComponent<NavMeshAgent>() is { isOnNavMesh: true } || n.IsHidden);
            Check(onMesh == npcs.Length, $"NPCs on NavMesh or inside a building ({onMesh}/{npcs.Length})");

            // --- Wildlife: swans on 镜湖, cats near paths ---
            var swanWatch = Object.FindObjectsByType<CampusRx.Wildlife.SwanWatch>();
            Check(swanWatch.Length > 0, $"swan families on the lake ({swanWatch.Length})");
            if (swanWatch.Length > 0)
            {
                var swan = swanWatch[0].transform.position;
                var eye = swan + new Vector3(4f, 0f, -4f);
                session.TeleportPlayer(new Vector3(eye.x, 0.05f, eye.z), Quaternion.LookRotation(swan - eye).eulerAngles.y);
                yield return 1f;
                yield return Screenshot("swans");
            }
            var flock = Object.FindAnyObjectByType<CampusRx.Wildlife.SwanFlock>();
            var walkEnd = flock != null ? flock.ForceShoreWalk() : null;
            Check(walkEnd.HasValue, "swan family can walk on the lakeside path");
            if (walkEnd.HasValue)
            {
                yield return 4f;
                var swan = swanWatch[0].transform.position;
                var eye = swan + (walkEnd.Value - swan).normalized * 4f;
                // First of 8 spots 5 m around the swans with a clear view and nothing to stand inside.
                for (int d = 0; d < 8; d++)
                {
                    var cand = swan + Quaternion.Euler(0f, d * 45f, 0f) * Vector3.forward * 5f;
                    if (!Physics.Linecast(cand + Vector3.up * 1.6f, swan + Vector3.up * 0.4f) && !Physics.CheckSphere(cand + Vector3.up * 1f, 0.6f)
                        && Physics.Raycast(cand + Vector3.up * 3f, Vector3.down, out var floorHit, 5f) && floorHit.point.y > -0.2f)
                    { eye = cand; break; }
                }
                session.TeleportPlayer(new Vector3(eye.x, 0.05f, eye.z), Quaternion.LookRotation(swan - eye).eulerAngles.y);
                yield return 1f;
                yield return Screenshot("swans_walking");
                // Feed them: swan feed from the shop, two honks, mood up.
                var shopSvc = Object.FindAnyObjectByType<CampusRx.Shop.ShopService>();
                var audio = Object.FindAnyObjectByType<CampusRx.Audio.CampusAudio>();
                var feedItem = shopSvc != null ? shopSvc.Config.items.FirstOrDefault(i => i.id == "swan_feed") : null;
                Check(feedItem != null, "the shop sells swan feed");
                if (feedItem != null)
                {
                    var clockWas = session.Clock.Now;
                    session.Clock.SetTime(new GameTime(clockWas.Day, 15 * 60));
                    var bought = shopSvc.Buy(feedItem);
                    Check(bought == CampusRx.Shop.ShopService.BuyResult.Bought && shopSvc.Count("swan_feed") == 1, $"swan feed bought ({bought}, {shopSvc.Count("swan_feed")})");
                    Check(swanWatch[0].PromptKey == "interact.feed_swans", $"with feed the prompt is 喂天鹅 ({swanWatch[0].PromptKey})");
                    float mood0 = session.Stats.mood;
                    int calls = audio != null ? audio.AnimalCallsPlayed : 0;
                    session.ModifyStats(mood: -20f);
                    mood0 = session.Stats.mood;
                    swanWatch[0].Interact(session);
                    yield return 0.3f;
                    Check(shopSvc.Count("swan_feed") == 0 && session.Stats.mood > mood0 && (audio == null || audio.AnimalCallsPlayed == calls + 1),
                        $"feeding uses the feed, lifts the mood and the swans honk (feed {shopSvc.Count("swan_feed")}, mood {mood0:0} -> {session.Stats.mood:0}, calls {(audio != null ? audio.AnimalCallsPlayed : -1)})");
                    yield return Screenshot("swans_fed");
                }
            }
            var cats = Object.FindObjectsByType<CampusRx.Wildlife.CampusCat>();
            Check(cats.Length > 0, $"cats spawned ({cats.Length})");
            int catsOnMesh = cats.Count(c => c.GetComponent<NavMeshAgent>() is { isOnNavMesh: true });
            Check(catsOnMesh == cats.Length, $"cats on NavMesh ({catsOnMesh}/{cats.Length})");
            if (cats.Length > 0)
            {
                var cat = cats[0];
                var catPos = cat.transform.position;
                var stand = catPos + cat.transform.forward * 1.2f;
                session.TeleportPlayer(new Vector3(stand.x, 0.05f, stand.z), Quaternion.LookRotation(catPos - stand).eulerAngles.y);
                yield return 0.5f;
                float moodBefore = session.Stats.mood;
                cat.Interact(session);
                yield return 0.5f;
                Check(session.Stats.mood >= moodBefore, $"petting a cat never lowers mood ({moodBefore:0} -> {session.Stats.mood:0})");
                yield return Screenshot("cat");
            }

            // --- Roommates: three in the dorm, chatting raises favor once a day ---
            var roommates = Object.FindObjectsByType<Roommate>();
            Check(roommates.Length == 3, $"three roommates in the dorm ({roommates.Length})");
            if (roommates.Length > 0)
            {
                int favorBefore = session.Stats.favor;
                yield return WalkDormStairs();
                StandOnFloor(roommates[0]);
                roommates[0].Interact(session);
                roommates[0].Interact(session);
                Check(session.Stats.favor > favorBefore && session.Stats.favor <= favorBefore + 5, $"chatting with a roommate raises favor once ({favorBefore} -> {session.Stats.favor})");
                var room = roommates[0].transform.parent;
                var lookFrom = Object.FindAnyObjectByType<Bed>().transform.position;
                session.TeleportPlayer(new Vector3(lookFrom.x, lookFrom.y + 0.05f, lookFrom.z) - roommates[0].transform.parent.parent.forward * 0.6f, roommates[0].transform.parent.parent.eulerAngles.y + 180f);
                yield return 0.6f;
                yield return Screenshot("roommates");
            }

            // --- Wardrobe: open in the dorm, change the top live, cancel restores, confirm keeps ---
            var wardrobe = Object.FindAnyObjectByType<CampusRx.Characters.Wardrobe>();
            var wardrobeView = Object.FindAnyObjectByType<CampusRx.Characters.WardrobeView>();
            var playerRig = GameObject.FindWithTag("Player")?.GetComponent<CampusRx.Characters.CharacterRig>();
            Check(wardrobe != null && wardrobeView != null && playerRig != null, "wardrobe, wardrobe view and player rig exist");
            if (wardrobe != null && wardrobeView != null && playerRig != null)
            {
                var wp = wardrobe.Position;
                session.TeleportPlayer(new Vector3(wp.x, wp.y + 0.05f, wp.z), 0f);
                yield return 0.3f;
                string topBefore = playerRig.Appearance.top;
                wardrobe.Interact(session);
                Check(wardrobeView.IsOpen && session.UiOpen, "wardrobe opens and locks input");
                wardrobeView.SelectRow(2);
                wardrobeView.Step(1);
                string tried = playerRig.Appearance.top;
                Check(tried != topBefore, $"changing the top previews on the player ({topBefore} -> {tried})");
                wardrobeView.Close(false);
                Check(playerRig.Appearance.top == topBefore && !session.UiOpen, "cancel restores the old look and unlocks input");
                wardrobe.Interact(session);
                wardrobeView.SelectRow(0);
                wardrobeView.Step(1);
                Check(playerRig.Appearance.top != topBefore || playerRig.Appearance.hand != "", $"the outfit-set row dresses a whole set (top {playerRig.Appearance.top})");
                wardrobeView.SelectRow(2);
                wardrobeView.Step(1);
                wardrobeView.SelectRow(5);
                wardrobeView.Step(1);
                yield return 0.4f;
                yield return Screenshot("wardrobe");
                // Real arrow-key presses must change clothes without moving the player or the camera.
                {
                    var kb = UnityEngine.InputSystem.Keyboard.current ?? UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();
                    var cam = Camera.main != null ? Camera.main.transform : null;
                    Vector3 p0 = session.Player.position, c0 = cam != null ? cam.position : Vector3.zero;
                    Quaternion r0 = session.Player.rotation;
                    foreach (var key in new[] { UnityEngine.InputSystem.Key.RightArrow, UnityEngine.InputSystem.Key.LeftArrow, UnityEngine.InputSystem.Key.DownArrow, UnityEngine.InputSystem.Key.UpArrow })
                    {
                        UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState(key));
                        yield return 0.4f;
                        UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState());
                        yield return 0.2f;
                    }
                    Vector3 p1 = session.Player.position, c1 = cam != null ? cam.position : Vector3.zero;
                    Debug.Log($"[Smoke] wardrobe arrows: player moved {(p1 - p0).magnitude:0.000} m, turned {Quaternion.Angle(r0, session.Player.rotation):0.0}°, camera moved {(c1 - c0).magnitude:0.000} m, still open {wardrobeView.IsOpen}");
                    Check((p1 - p0).magnitude < 0.05f && Quaternion.Angle(r0, session.Player.rotation) < 1f, "arrow keys in the wardrobe don't move the player");
                }
                string kept = playerRig.Appearance.top;
                wardrobeView.Close(true);
                var actionsAsset = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.InputSystem.InputActionAsset>("Assets/InputSystem_Actions.inputactions");
                Check(actionsAsset == null || actionsAsset.FindActionMap("Player").enabled, "player controls come back after the wardrobe closes");
                Check(playerRig.Appearance.top == kept && !string.IsNullOrEmpty(playerRig.Appearance.hat), $"confirm keeps the new look (top {playerRig.Appearance.top}, hat {playerRig.Appearance.hat})");
                var outfit = playerRig.GetComponent<CampusRx.Characters.PlayerOutfit>();
                var probe = new SaveData();
                if (outfit != null) outfit.SendMessage("OnSaving", probe, SendMessageOptions.DontRequireReceiver);
                Check(probe.hasPlayerLook && probe.playerLook != null && probe.playerLook.top == kept, "the outfit goes into the save");
            }

            // --- Phone: apps, roll call while skipping Monday 08:00 pharmacology ---
            var phoneService = Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>();
            var phoneView = Object.FindAnyObjectByType<CampusRx.Phone.PhoneView>();
            var rollCall = Object.FindAnyObjectByType<RollCallService>();
            Check(phoneService != null && phoneView != null && rollCall != null, "phone and roll call exist");
            if (phoneService != null && phoneView != null && rollCall != null)
            {
                Check(phoneService.TotalUnread >= 2, $"welcome messages waiting ({phoneService.TotalUnread})");
                phoneView.ShowApp(0);
                Check(session.UiOpen, "phone open locks player input");
                yield return 0.6f;
                yield return Screenshot("phone_timetable");
                phoneView.ShowApp(2);
                yield return 0.3f;
                yield return Screenshot("phone_map");

                StandOnFloor(Object.FindAnyObjectByType<Bed>());
                session.Clock.SetTime(new GameTime(0, 8 * 60 + 15));
                if (!rollCall.HasActiveRollCall && session.Schedule.TryGetCurrent(session.Clock.Now, out var cls))
                    rollCall.Trigger(cls, session.Clock.Now);
                Check(rollCall.HasActiveRollCall, "roll call starts while skipping class");
                phoneView.OpenThread(CampusRx.Phone.PhoneThreads.Dorm);
                yield return 0.4f;
                yield return Screenshot("phone_rollcall");

                // Choose 马上赶过去, then arrive at the teaching building.
                var question = phoneService.Thread(CampusRx.Phone.PhoneThreads.Dorm).LastOrDefault(m => m.AwaitingReply);
                Check(question != null, "roll call question has replies");
                if (question != null)
                {
                    int rush = System.Array.FindIndex(question.replies, r => r.labelKey == "rollcall.reply_rush");
                    phoneService.Reply(question, rush);
                    phoneView.SetOpen(false);
                    Check(!session.UiOpen, "closing the phone unlocks input");
                    float moodBefore = session.Stats.mood;
                    if (session.Campus.TryGet("teaching", out var teachingPlace))
                        session.TeleportPlayer(teachingPlace.Inside, 0f);
                    yield return 0.3f;
                    session.Clock.SetTime(session.Clock.Now.AddMinutes(1));
                    Check(!rollCall.HasActiveRollCall && session.Stats.mood > moodBefore, $"rushing to class in time resolves the roll call (mood {moodBefore:0} -> {session.Stats.mood:0})");
                }

                // Again, but give up: counselor message.
                StandOnFloor(Object.FindAnyObjectByType<Bed>());
                int counselorBefore = phoneService.Thread(CampusRx.Phone.PhoneThreads.Counselor).Count;
                if (session.Schedule.TryGetCurrent(session.Clock.Now, out var cls2))
                    rollCall.Trigger(cls2, session.Clock.Now);
                var q2 = phoneService.Thread(CampusRx.Phone.PhoneThreads.Dorm).LastOrDefault(m => m.AwaitingReply);
                if (q2 != null)
                    phoneService.Reply(q2, System.Array.FindIndex(q2.replies, r => r.labelKey == "rollcall.reply_giveup"));
                Check(!rollCall.HasActiveRollCall && phoneService.Thread(CampusRx.Phone.PhoneThreads.Counselor).Count > counselorBefore,
                    "giving up marks you absent (counselor message)");
            }

            // --- 送外卖: order -> rack -> dorm ---
            var delivery = Object.FindAnyObjectByType<CampusRx.Errands.DeliveryService>();
            Check(delivery != null, "delivery service exists");
            if (delivery != null)
            {
                session.Clock.SetTime(new GameTime(0, 11 * 60 + 5));
                if (delivery.Current == CampusRx.Errands.DeliveryService.State.None)
                    delivery.PostOrder(session.Clock.Now);
                Check(delivery.Current == CampusRx.Errands.DeliveryService.State.Waiting, "delivery order posted");
                var rack = Object.FindAnyObjectByType<CampusRx.Errands.DeliveryRack>();
                StandAt(rack);
                rack.Interact(session);
                Check(delivery.Current == CampusRx.Errands.DeliveryService.State.Carrying && session.NavigationTargetId == delivery.TargetPlaceId, "picked up, map shows target");
                yield return 0.3f;
                yield return Screenshot("delivery_pickup");
                int money = session.Stats.money;
                var drop = Object.FindObjectsByType<CampusRx.Errands.DeliveryDropPoint>().FirstOrDefault(d => d.IsAvailable(session));
                Check(drop != null, "target dorm has a drop point");
                if (drop != null)
                {
                    StandAt(drop);
                    drop.Interact(session);
                    Check(delivery.Current == CampusRx.Errands.DeliveryService.State.None && session.Stats.money > money, $"delivered, paid ({money} -> {session.Stats.money})");
                }
            }

            // --- Lunch at canteen_1 (Monday 12:00) ---
            session.Clock.SetTime(new GameTime(0, 12 * 60));
            var counters = Object.FindObjectsByType<CanteenCounter>();
            var counter = counters.FirstOrDefault(c => c.CanteenId == "canteen_1") ?? counters.FirstOrDefault();
            var menuView = Object.FindAnyObjectByType<CampusRx.UI.CanteenMenuView>();
            Check(counter != null && menuView != null, "canteen counter and menu exist");
            CanteenQueue.DebugSuspended = true; // menu tests first, with no line in the way
            yield return 0.1f;
            if (counter != null && menuView != null)
            {
                StandAt(counter);
                var before = session.Stats.Clone();
                var tBefore = session.Clock.Now;
                counter.Interact(session);
                yield return 0.3f;
                Check(menuView.IsOpen && menuView.ShownCount >= 4, $"一食堂 lunch menu opens ({menuView.ShownCount} dishes)");
                yield return Screenshot("canteen_menu");
                yield return PressKey(UnityEngine.InputSystem.Key.DownArrow);
                yield return PressKey(UnityEngine.InputSystem.Key.Enter);
                yield return 0.2f;
                Check(!menuView.IsOpen, "Enter orders the dish");
                yield return WaitWhileBusy();
                yield return Screenshot("after_lunch");
                Check(session.Stats.money < before.money, $"lunch costs money ({before.money} -> {session.Stats.money})");
                Check(session.Stats.energy > before.energy, $"lunch restores energy ({before.energy:0} -> {session.Stats.energy:0})");
                Check(session.Clock.Now - tBefore >= 30 && session.Clock.Now - tBefore <= 32, $"lunch takes 30 min (+ ordering time) ({tBefore} -> {session.Clock.Now})");
            }
            var counter2 = counters.FirstOrDefault(c => c.CanteenId == "canteen_2");
            Check(counter2 != null, "二食堂 counter exists");
            if (counter2 != null && menuView != null)
            {
                int money0 = session.Stats.money;
                counter2.Interact(session);
                yield return 0.3f;
                int plain = menuView.ShownCount;
                Check(menuView.IsOpen && plain >= 4, $"二食堂 menu opens ({plain} dishes)");
                yield return PressKey(UnityEngine.InputSystem.Key.Escape);
                yield return 0.3f;
                var settingsView = Object.FindAnyObjectByType<CampusRx.UI.SettingsView>();
                Check(!menuView.IsOpen && session.Stats.money == money0 && (settingsView == null || !settingsView.IsOpen), "Esc leaves the menu without paying (and doesn't open settings)");
                CanteenCounter.DebugSetMeals("canteen_2", 5);
                counter2.Interact(session);
                yield return 0.3f;
                Check(menuView.ShownCount == plain + 1, $"secret dish after 5 meals ({plain} -> {menuView.ShownCount})");
                yield return Screenshot("canteen2_secret_menu");
                menuView.Cancel();
                CanteenCounter.DebugSetMeals("canteen_2", 0);
                yield return 0.2f;
            }
            CanteenQueue.DebugSuspended = false;
            if (counter != null && menuView != null)
                yield return RunCanteenQueue(counter, menuView);
            yield return RunShop();

            // --- Afternoon class in 博学楼 (Monday 14:00 中药学基础, arrive 13:55) ---
            // The quiz waits for keyboard answers, so the core class flow is tested with it switched off.
            var balanceAsset = UnityEditor.AssetDatabase.LoadAssetAtPath<InteractionBalance>("Assets/_Project/Data/Interactions/InteractionBalance.asset");
            bool quizWas = balanceAsset != null && balanceAsset.classQuizEnabled;
            if (balanceAsset != null)
                balanceAsset.classQuizEnabled = false;
            session.Clock.SetTime(new GameTime(0, 13 * 60 + 55));
            var seat = Object.FindObjectsByType<ClassroomSeat>()
                .FirstOrDefault(s => s.transform.root.name == "Campus" && s.GetComponentInParent<CampusPlace>()?.PlaceId == "teaching");
            Check(seat != null, "teaching building seat exists");
            if (seat != null)
            {
                StandAt(seat);
                int credits = session.Stats.credits;
                yield return Screenshot("classroom_prompt");
                seat.Interact(session);
                yield return WaitWhileBusy();
                yield return Screenshot("after_class");
                Check(session.Stats.credits > credits, $"class gives credits ({credits} -> {session.Stats.credits})");
                Check(session.Clock.Now == new GameTime(0, 15 * 60 + 40), $"class ends 15:40 ({session.Clock.Now})");
                int again = session.Stats.credits;
                seat.Interact(session);
                yield return WaitWhileBusy();
                Check(session.Stats.credits == again, "same class can't be attended twice");
            }

            if (balanceAsset != null)
                balanceAsset.classQuizEnabled = quizWas;

            // --- Lab experiment mini-game (lab benches run it every lab class) ---
            yield return RunLabGame();
            yield return RunLabGame("pharmacology_lab", "gavage", "gavage");
            yield return RunDispensary();
            yield return RunVocab();
            yield return RunOrganic();
            yield return RunDrugSort();

            // --- Club stage: music club (rhythm game) and dubbing club ---
            yield return RunClubStage("band", "club_band");
            yield return RunClubStage("dub", "club_dub");

            // --- Sound ---
            var campusAudio = Object.FindAnyObjectByType<CampusRx.Audio.CampusAudio>();
            Check(campusAudio != null, "campus audio exists");
            if (campusAudio != null)
            {
                Check(campusAudio.StepsPlayed > 0, $"footsteps played while walking ({campusAudio.StepsPlayed})");
                Check(campusAudio.BirdsPlayed > 0, $"birds sing during the day ({campusAudio.BirdsPlayed})");
                Check(campusAudio.BellsRung > 0, $"class bell rang ({campusAudio.BellsRung})");
                Check(campusAudio.CanteenSources >= 1, $"canteen murmur sources placed ({campusAudio.CanteenSources})");
            }

            // --- Campus radio (校园广播) ---
            var radio = Object.FindAnyObjectByType<CampusRx.UI.CampusBroadcast>();
            Check(radio != null, "campus radio exists");
            if (radio != null)
            {
                int aired = radio.Broadcasts;
                session.Clock.SetTime(new GameTime(session.Clock.Now.Day, 12 * 60 + 9));
                for (float t = 0f; t < 6f && radio.Broadcasts == aired; t += 0.2f)
                    yield return 0.2f;
                Check(radio.Broadcasts > aired && radio.IsOnAir, $"noon broadcast starts at 12:10 ({radio.CurrentLine})");
                yield return Screenshot("radio");
                yield return 5f;
                Check(radio.IsOnAir && !string.IsNullOrEmpty(radio.CurrentLine), $"broadcast moves to the next line ({radio.CurrentLine})");
            }

            // --- Tutorial (新手引导) ---
            var guide = Object.FindAnyObjectByType<CampusRx.Tutorial.TutorialGuide>();
            Check(guide != null, "tutorial guide exists");
            if (guide != null)
            {
                Debug.Log($"[PlaySmokeTest] tutorial step after the morning: {guide.Current}");
                guide.DebugSetStep(CampusRx.Tutorial.TutorialGuide.Step.Phone);
                session.SetUiOpen(true);
                session.SetUiOpen(false);
                Check(guide.Current == CampusRx.Tutorial.TutorialGuide.Step.Interact, $"opening a UI finishes the phone step ({guide.Current})");
                yield return 1.4f;
                yield return Screenshot("tutorial_hint");
                guide.DebugSetStep(CampusRx.Tutorial.TutorialGuide.Step.Class);
                CampusRx.Quests.QuestEvents.Raise("class.attend");
                Check(guide.Current == CampusRx.Tutorial.TutorialGuide.Step.Done, $"attending class finishes the class step ({guide.Current})");
            }

            // --- Rain and the umbrella ---
            yield return RunWeather();

            // --- Library: self-study and the work-study job (evening, day 0) ---
            yield return RunLibrary();

            // --- Parcel station (校园驿站) next to the mart ---
            yield return RunParcel();

            // --- Dorm curfew (门禁) ---
            yield return RunCurfew();

            // --- Settings menu (Esc) ---
            yield return RunSettings();

            // --- Dorm chores (值日) ---
            yield return RunDormChores();

            // --- Sleep in dorm A at 22:00 ---
            session.Clock.SetTime(new GameTime(0, 22 * 60));
            var bed = Object.FindAnyObjectByType<Bed>();
            Check(bed != null, "bed exists");
            if (bed != null)
            {
                StandOnFloor(bed);
                bed.Interact(session);
                yield return WaitWhileBusy();
                Check(session.Clock.Now == new GameTime(1, 7 * 60), $"wake up Tuesday 07:00 ({session.Clock.Now})");
                Check(session.Stats.energy >= session.StatsConfig.maxEnergy - 0.01f, $"energy full after sleep ({session.Stats.energy:0})");
                Check(save != null && save.HasSave && File.ReadAllText(save.SavePath).Length > 0, "save file written");
                if (save != null && save.TryLoad(out var data))
                {
                    Check(data.time == session.Clock.Now, $"save holds wake time ({data.time})");
                    Check(data.phoneMessages != null && data.phoneMessages.Count > 0, $"save holds phone chats ({data.phoneMessages?.Count ?? 0})");
                }
            }

            // --- Navigation guide line (Tuesday 07:45, organic chemistry at 08:00 in the teaching building) ---
            {
                var nav = Object.FindAnyObjectByType<CampusRx.UI.NavigationGuide>();
                Check(nav != null, "navigation guide exists");
                if (nav != null)
                {
                    bool navWas = GameSettings.NavigationLine;
                    GameSettings.NavigationLine = true;
                    session.Clock.JumpTo(session.Clock.Now.Next(7 * 60 + 45));
                    var dormPlace = session.Campus.Places.FirstOrDefault(p => p.PlaceId == "dorm_a");
                    if (dormPlace != null) session.TeleportPlayer(dormPlace.Entrance + Vector3.up * 0.05f, 0f);
                    yield return 0.6f;
                    nav.Rebuild();
                    yield return 0.1f;
                    Check(nav.TargetPlaceId == "teaching" && nav.LineVisible && nav.PointCount > 5,
                        $"guide line leads to the 8:00 class ({nav.TargetPlaceId}, visible {nav.LineVisible}, {nav.PointCount} points)");
                    yield return Screenshot("navigation");
                    var navLine = nav.GetComponentInChildren<LineRenderer>();
                    if (navLine != null && navLine.positionCount > 12)
                    {
                        var camGo = new GameObject("_NavShotCam");
                        var navCam = camGo.AddComponent<Camera>();
                        navCam.fieldOfView = 60f;
                        Vector3 p0 = navLine.GetPosition(Mathf.Min(6, navLine.positionCount - 1)), p8 = navLine.GetPosition(Mathf.Min(24, navLine.positionCount - 1));
                        Vector3 dir = p8 - p0; dir.y = 0f;
                        CampusRx.Editor.Automation.SceneShots.Shoot(navCam, p0 - dir.normalized * 6f + Vector3.up * 14f, (p0 + p8) * 0.5f, "navigation_line.png");
                        Object.Destroy(camGo);
                    }
                    GameSettings.NavigationLine = false;
                    nav.Rebuild();
                    yield return 0.1f;
                    Check(!nav.LineVisible, "guide line can be switched off");
                    GameSettings.NavigationLine = navWas;

                    // Big map: pick the library and go there (beats the class); then a free point; then cancel.
                    var bigMap = Object.FindAnyObjectByType<CampusRx.UI.MapView>();
                    Check(bigMap != null, "big campus map exists");
                    if (bigMap != null)
                    {
                        yield return PressKey(UnityEngine.InputSystem.Key.M);
                        yield return 0.3f;
                        Check(bigMap.IsOpen && session.UiOpen, "M opens the big map");
                        Check(bigMap.Select("library"), "the library is on the map list");
                        yield return 0.2f;
                        yield return Screenshot("big_map");
                        yield return PressKey(UnityEngine.InputSystem.Key.Enter);
                        yield return 0.3f;
                        Check(!bigMap.IsOpen && session.ManualNavigationPlaceId == "library", $"Enter navigates to the library ({session.ManualNavigationPlaceId})");
                        nav.Rebuild();
                        yield return 0.1f;
                        Check(nav.TargetPlaceId == "library" && nav.TargetIsManual && nav.LineVisible, $"guide line leads to the picked place ({nav.TargetPlaceId}, manual {nav.TargetIsManual})");
                        yield return Screenshot("big_map_navigation");
                        // Arrive: navigation clears itself.
                        var libPlace = session.Campus.Places.FirstOrDefault(p => p.PlaceId == "library");
                        if (libPlace != null) session.TeleportPlayer(libPlace.Entrance + Vector3.up * 0.05f, 0f);
                        yield return 0.3f;
                        nav.Rebuild();
                        Check(!session.HasManualNavigation, "navigation clears on arrival");
                        bigMap.SetOpen(true);
                        var point = libPlace != null ? libPlace.Entrance + new Vector3(30f, 0f, 30f) : Vector3.zero;
                        bigMap.SelectPoint(point);
                        bigMap.NavigateToSelection();
                        Check(session.ManualNavigationPoint.HasValue && !bigMap.IsOpen, "a free point on the map can be the destination");
                        bigMap.SetOpen(true);
                        yield return PressKey(UnityEngine.InputSystem.Key.X);
                        Check(!session.HasManualNavigation, "X cancels navigation");
                        yield return PressKey(UnityEngine.InputSystem.Key.Escape);
                        yield return 0.3f;
                        Check(!bigMap.IsOpen && !session.UiOpen, "Esc closes the big map");
                    }
                }
            }

            CampusRx.Core.Loc.CycleLanguage();
            yield return 0.3f;
            yield return Screenshot("english");
            CampusRx.Core.Loc.CycleLanguage();

            // --- NPCs survive the jumps ---
            yield return 1f;
            npcs = Object.FindObjectsByType<NpcAgent>();
            onMesh = npcs.Count(n => n.GetComponent<NavMeshAgent>() is { isOnNavMesh: true } || n.IsHidden);
            Check(onMesh == npcs.Length, $"NPCs still on NavMesh after time jumps ({onMesh}/{npcs.Length})");

            // --- Side quests, played like a player: accept, walk up to each marker, press E ---
            yield return RunQuests();

            // --- Achievements (counted from the events of everything above) ---
            {
                var ach = Object.FindAnyObjectByType<CampusRx.Achievements.AchievementService>();
                var pv = Object.FindAnyObjectByType<CampusRx.Phone.PhoneView>();
                Check(ach != null, "achievement service exists");
                if (ach != null)
                {
                    Check(ach.IsUnlocked("first_class") && ach.IsUnlocked("rider") && ach.IsUnlocked("helpful") && ach.IsUnlocked("detective"),
                        $"achievements unlocked by playing ({ach.UnlockedCount}: first_class {ach.IsUnlocked("first_class")}, rider {ach.IsUnlocked("rider")}, helpful {ach.IsUnlocked("helpful")}, detective {ach.IsUnlocked("detective")})");
                    var probe = new SaveData();
                    ach.SendMessage("OnSaving", probe, SendMessageOptions.DontRequireReceiver);
                    Check(probe.flags.Any(f => f.StartsWith("ach.class.attend=")), "achievement progress is saved");
                    if (pv != null)
                    {
                        pv.ShowApp(4);
                        yield return 0.3f;
                        yield return Screenshot("phone_achievements");
                        pv.SetOpen(false);
                        yield return 0.2f;
                    }
                }
            }

            // --- Weekly test (周测): revised twice, every answer right -> A; next week skipped -> missed ---
            yield return RunWeeklyTest();

            // --- Roommates go to bed at night (lying on their backs) ---
            if (roommates.Length > 0)
            {
                session.Clock.JumpTo(session.Clock.Now.Next(23 * 60 + 50));
                yield return 2.5f;
                var body = roommates[0].transform.Find("Body");
                Check(body != null && Vector3.Dot(body.up, Vector3.up) < 0.2f, $"roommate lies down at night ({(body != null ? body.eulerAngles.ToString() : "no body")})");
                if (body != null)
                {
                    // A temporary camera over the aisle looking at the sleeper.
                    var camGo = new GameObject("_NightShotCam");
                    var cam = camGo.AddComponent<Camera>();
                    cam.depth = 100f; cam.nearClipPlane = 0.05f; cam.fieldOfView = 100f;
                    // Looking down at the bed from just under the ceiling, a little towards the feet.
                    // Straight above the middle of the sleeper, head at the top of the frame, wide enough for the whole bed.
                    camGo.transform.position = body.position + Vector3.up * 0.9f - body.up * 0.15f;
                    camGo.transform.LookAt(body.position - body.up * 0.15f, body.up);
                    yield return 0.3f;
                    yield return Screenshot("roommates_night");
                    // Outdoors at night: a street lamp should glow against the dark sky.
                    var lampCols = GameObject.Find("Prop_Colliders");
                    Transform lamp = null;
                    if (lampCols != null)
                        for (int k = 0; k < lampCols.transform.childCount && lamp == null; k++)
                            if (lampCols.transform.GetChild(k).name == "Lamp") lamp = lampCols.transform.GetChild(k);
                    if (lamp != null)
                    {
                        cam.fieldOfView = 60f;
                        Vector3 basePos = new Vector3(lamp.position.x, 0f, lamp.position.z);
                        // Stand the player by the lamp so the lamp light pool (it follows the player) is on.
                        session.TeleportPlayer(basePos + new Vector3(1.5f, 0.1f, 1.5f), 0f);
                        yield return 1.0f;
                        camGo.transform.position = basePos + new Vector3(6f, 2.2f, 6f);
                        camGo.transform.LookAt(basePos + Vector3.up * 2.5f);
                        yield return 0.3f;
                        yield return Screenshot("lamp_night");
                        var nightWindows = Object.FindAnyObjectByType<CampusRx.Core.NightWindows>();
                        Check(nightWindows != null && nightWindows.RendererCount >= 1 && nightWindows.Shown, $"windows light up at night ({nightWindows?.RendererCount} buildings)");
                        camGo.transform.position = basePos + new Vector3(-25f, 14f, -25f);
                        camGo.transform.LookAt(basePos + Vector3.up * 6f);
                        yield return 0.3f;
                        yield return Screenshot("campus_night");
                        var dormNight = session.Campus.Places.FirstOrDefault(p => p.PlaceId == "dorm_a");
                        if (dormNight != null)
                        {
                            // Facing the dorm entrance from 30 m out.
                            var door = dormNight.Entrance;
                            var outDir = door - dormNight.Inside; outDir.y = 0f;
                            outDir = outDir.sqrMagnitude > 0.01f ? outDir.normalized : Vector3.forward;
                            camGo.transform.position = door + outDir * 30f + Vector3.up * 6f;
                            camGo.transform.LookAt(door + Vector3.up * 8f);
                            yield return 0.3f;
                            yield return Screenshot("dorm_night");
                        }
                        var libNight = session.Campus.Places.FirstOrDefault(p => p.PlaceId == "library");
                        if (libNight != null)
                        {
                            var door = libNight.Entrance;
                            var outDir = door - libNight.Inside; outDir.y = 0f;
                            outDir = outDir.sqrMagnitude > 0.01f ? outDir.normalized : Vector3.forward;
                            camGo.transform.position = door + outDir * 45f + Vector3.up * 8f;
                            camGo.transform.LookAt(door + Vector3.up * 10f);
                            yield return 0.3f;
                            Check(nightWindows != null && nightWindows.GlowLevel > 0.3f, $"the library glass glows at night ({nightWindows?.GlowLevel:0.00})");
                            yield return Screenshot("library_night");
                        }
                        // Outside the wall: residential towers with lit windows, distant skyline in the sky.
                        var around = GameObject.Find("Surroundings");
                        var aroundLit = around != null ? around.transform.Find("NightWindows")?.GetComponent<Renderer>() : null;
                        var towersR = around != null ? around.transform.Find("Towers_A")?.GetComponent<Renderer>() : null;
                        Check(aroundLit != null && aroundLit.enabled && towersR != null, "towers outside the campus light their windows at night");
                        if (towersR != null)
                        {
                            var tc = towersR.bounds.ClosestPoint(basePos);
                            var fromDir = basePos - tc; fromDir.y = 0f; fromDir = fromDir.normalized;
                            camGo.transform.position = tc + fromDir * 140f + Vector3.up * 20f;
                            camGo.transform.LookAt(tc + Vector3.up * 30f);
                            yield return 0.3f;
                            yield return Screenshot("towers_night");
                        }
                    }
                    Object.Destroy(camGo);
                }
            }

            // --- Free exploration + main story 「百草笺」 ---
            yield return RunStoryAndExploration();
            yield return RunReputation();
            yield return RunWeekend();
            yield return RunWeeklyLetter();
            yield return RunFinalExam();
            yield return RunArtGala();
            yield return RunGraduation();
            yield return RunDrone();
            yield return RunMilitaryTraining();
            yield return RunMidterm();
            yield return RunCherrySeason();
            yield return RunNavBeacon();
            yield return RunAlbum();

            save?.DeleteSave(); // leave no test save behind for the next real play session
            Debug.Log(failures == 0 ? "[Smoke] PLAYTEST OK" : $"[Smoke] PLAYTEST: {failures} failure(s)");
        }
    }
}
