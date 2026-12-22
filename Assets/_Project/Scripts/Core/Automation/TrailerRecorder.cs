#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CampusRx.Core;
using UnityEngine;

namespace CampusRx.Automation
{
    /// <summary>
    /// Editor-only promo footage (EditorBridge "trailer"): flies the game camera along scripted shots of the campus
    /// (aerial, gate, cherry grove, cat, swans, library, classroom, canteen, 军训, night…) with a fixed capture frame
    /// rate and writes every frame as JPG into Recordings/frames/&lt;nn_shot&gt;/. Overlay UI is not in the frames (the
    /// camera renders into a texture). Tools/claude/frames_to_mp4.swift turns the folders into MP4s.
    /// </summary>
    public sealed class TrailerRecorder : MonoBehaviour
    {
        public static bool Running { get; private set; }
        public static string Only; // comma-separated shot names, or null for all
        /// <summary>One frame per shot (its middle) into Recordings/stills, for checking the look quickly.</summary>
        public static bool StillsOnly;

        const int Fps = 30, Width = 1920, Height = 1080, PreRollFrames = 40;
        string outDir;
        GameSession session;
        Camera cam;
        RenderTexture rt;
        Texture2D readback;

        sealed class Shot
        {
            public string name;
            public float seconds;
            public Func<bool> setup;                         // false = skip (anchor missing)
            public Func<float, (Vector3 pos, Vector3 look)> path; // t 0..1
            public Action<int> onFrame;
            public bool guides;                              // show the nav line / pink beam in this shot
        }

        public static void Begin(string folder)
        {
            Application.runInBackground = true; // the editor is usually unfocused while this records
            var go = new GameObject("_TrailerRecorder");
            var r = go.AddComponent<TrailerRecorder>();
            r.outDir = folder;
            Running = true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Running = false; }

        IEnumerator Start()
        {
            yield return new WaitForSecondsRealtime(2f);
            session = FindAnyObjectByType<GameSession>();
            var select = FindAnyObjectByType<CampusRx.UI.CharacterSelectView>();
            if (select != null && select.IsOpen) select.Confirm();
            yield return new WaitForSecondsRealtime(1f);
            // Promo shots show the Chinese signs; the player's own language choice is restored in Stop().
            previousLanguage = Loc.CurrentLanguage;
            Loc.SetLanguage("zh-Hans");
            cam = Camera.main;
            if (session == null || cam == null) { Debug.LogError("[Trailer] no session or camera"); Stop(); yield break; }
            foreach (var b in cam.GetComponents<Behaviour>())
                if (b.GetType().Name == "CinemachineBrain") b.enabled = false;
            cam.fieldOfView = 55f;
            cam.farClipPlane = 1500f;
            HideGuides();
            // Clearer air for promo shots: the gameplay haze washes out the aerials.
            RenderSettings.fogDensity *= 0.12f;
            PromoGrade();
            rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            readback = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            cam.targetTexture = rt;
            Time.captureFramerate = Fps;

            var shots = BuildShots();
            var only = string.IsNullOrEmpty(Only) ? null : new HashSet<string>(Only.Split(','));
            int index = 0;
            foreach (var shot in shots)
            {
                index++;
                if (only != null && !only.Contains(shot.name)) continue;
                session.ModifyStats(energy: 100f, mood: 100f, notify: false);
                bool ok;
                try { ok = shot.setup == null || shot.setup(); }
                catch (Exception e) { Debug.LogWarning($"[Trailer] {shot.name} setup failed: {e.Message}"); ok = false; }
                if (!ok) { Debug.LogWarning($"[Trailer] skipped {shot.name}"); continue; }
                if (shot.guides) ShowGuides(); else HideGuides();
                string dir = StillsOnly ? Path.Combine(Path.GetDirectoryName(outDir), "stills") : Path.Combine(outDir, $"{index:00}_{shot.name}");
                if (!StillsOnly && Directory.Exists(dir)) Directory.Delete(dir, true);
                Directory.CreateDirectory(dir);
                int frames = Mathf.RoundToInt(shot.seconds * Fps);
                int firstFrame = StillsOnly ? frames / 2 - 12 : -PreRollFrames;
                for (int f = firstFrame; f < frames; f++)
                {
                    if (StillsOnly && f > frames / 2) break;
                    float t = frames > 1 ? Mathf.Clamp01((float)f / (frames - 1)) : 0f;
                    (Vector3 pos, Vector3 look) p;
                    try { p = shot.path(Ease(t)); shot.onFrame?.Invoke(f); }
                    catch (Exception e) { Debug.LogWarning($"[Trailer] {shot.name} frame {f}: {e.Message}"); break; }
                    cam.transform.SetPositionAndRotation(p.pos, Quaternion.LookRotation(p.look - p.pos));
                    yield return new WaitForEndOfFrame();
                    if (f < 0 || (StillsOnly && f != frames / 2)) continue;
                    var prev = RenderTexture.active;
                    RenderTexture.active = rt;
                    readback.ReadPixels(new Rect(0, 0, Width, Height), 0, 0, false);
                    RenderTexture.active = prev;
                    File.WriteAllBytes(Path.Combine(dir, StillsOnly ? $"{index:00}_{shot.name}.jpg" : $"f_{f:0000}.jpg"), readback.EncodeToJPG(92));
                }
                if (walker != null) walker.AutoMove = null;
                Debug.Log($"[Trailer] shot {shot.name}: {frames} frames");
            }
            Debug.Log("[Trailer] DONE");
            Stop();
        }

        /// <summary>Smooth start and stop for camera moves.</summary>
        static float Ease(float t) => t * t * (3f - 2f * t);

        string previousLanguage;

        void Stop()
        {
            if (!string.IsNullOrEmpty(previousLanguage)) Loc.SetLanguage(previousLanguage);
            Time.captureFramerate = 0;
            if (cam != null) cam.targetTexture = null;
            Running = false;
            // Let EditorBridge end the session (it finishes its play timer on the stop file).
            try { File.WriteAllText("Temp/EditorBridge/stop", "trailer done"); }
            catch (IOException) { UnityEditor.EditorApplication.isPlaying = false; }
        }

        void OnDestroy()
        {
            if (rt != null) rt.Release();
            Running = false;
        }

        /// <summary>Punchier promo look on a runtime copy of the global volume (the asset is untouched).</summary>
        static void PromoGrade()
        {
            var volume = FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsSortMode.None).FirstOrDefault(v => v.isGlobal);
            if (volume == null) return;
            var profile = volume.profile; // instantiates a copy in play mode
            if (profile.TryGet<UnityEngine.Rendering.Universal.ColorAdjustments>(out var color))
            {
                color.saturation.Override(color.saturation.value + 16f);
                color.contrast.Override(color.contrast.value + 12f);
                color.postExposure.Override(color.postExposure.value + 0.1f);
            }
            if (profile.TryGet<UnityEngine.Rendering.Universal.WhiteBalance>(out var wb)) wb.temperature.Override(wb.temperature.value + 8f);
            if (profile.TryGet<UnityEngine.Rendering.Universal.Bloom>(out var bloom)) bloom.intensity.Override(bloom.intensity.value * 1.4f + 0.05f);
            if (profile.TryGet<UnityEngine.Rendering.Universal.Vignette>(out var vig)) vig.intensity.Override(Mathf.Max(vig.intensity.value, 0.22f));
        }

        void HideGuides() => SetGuides(false);
        void ShowGuides() => SetGuides(true);

        static void SetGuides(bool on)
        {
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (r.sharedMaterial != null && r.sharedMaterial.name.StartsWith("M_Nav")) r.enabled = on;
            var guide = FindAnyObjectByType<CampusRx.UI.NavigationGuide>(FindObjectsInactive.Include);
            if (guide != null) guide.enabled = on;
        }

        // ------------------------------------------------------------------ walking shots

        CampusRx.Player.PlayerController walker;
        Vector3 walkTarget, walkDir;

        /// <summary>
        /// The player walks from <paramref name="from"/> toward <paramref name="to"/> (stopping 1.5 m short), the camera
        /// trailing behind and above so the destination reads over the shoulder.
        /// </summary>
        Shot Walk(string name, float seconds, Func<(Vector3 from, Vector3 to)?> anchors, int day, int hour, int minute, bool guides = false,
                  float back = 5f, float height = 2.4f, float side = 1.2f)
        {
            return new Shot
            {
                name = name, seconds = seconds, guides = guides,
                setup = () =>
                {
                    var a = anchors();
                    if (a == null) return false;
                    SetTime(day, hour, minute);
                    walker = session.Player != null ? session.Player.GetComponent<CampusRx.Player.PlayerController>() : null;
                    if (walker == null) return false;
                    walkTarget = a.Value.to;
                    walkDir = walkTarget - a.Value.from; walkDir.y = 0f; walkDir.Normalize();
                    PlacePlayer(a.Value.from, a.Value.to);
                    return true;
                },
                onFrame = f =>
                {
                    var d = walkTarget - session.Player.position; d.y = 0f;
                    walker.AutoMove = d.magnitude > 1.5f ? d.normalized : (Vector3?)null;
                },
                path = t =>
                {
                    var p = session.Player.position;
                    var right = Vector3.Cross(Vector3.up, walkDir);
                    var pos = p - walkDir * back + right * side + Vector3.up * height;
                    return (pos, p + walkDir * 8f + Vector3.up * 1.4f);
                },
            };
        }

        /// <summary>A point <paramref name="distance"/> m out from a place's door (away from the building).</summary>
        static Vector3 OutFrom(CampusPlace place, float distance, float turn = 0f) =>
            Approach(place.Entrance, Quaternion.Euler(0f, turn, 0f) * (place.Entrance - place.transform.position), distance);

        /// <summary>
        /// A start point about <paramref name="distance"/> m from <paramref name="target"/> with dry, level ground, a clear
        /// walk to it and room behind for the camera; tries directions fanning out from <paramref name="preferred"/>.
        /// </summary>
        static Vector3 Approach(Vector3 target, Vector3 preferred, float distance)
        {
            preferred.y = 0f;
            if (preferred.sqrMagnitude < 0.01f) preferred = Vector3.forward;
            preferred.Normalize();
            for (int k = 0; k < 24; k++)
            {
                float angle = (k + 1) / 2 * 15f * (k % 2 == 0 ? 1f : -1f);
                var dir = Quaternion.Euler(0f, angle, 0f) * preferred;
                foreach (float scale in new[] { 1f, 0.7f })
                {
                    var from = target + dir * distance * scale;
                    if (!Physics.Raycast(new Vector3(from.x, target.y + 30f, from.z), Vector3.down, out var hit, 60f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (Mathf.Abs(hit.point.y - target.y) > 1.2f || hit.collider.name.Contains("Water")) continue;
                    from = hit.point;
                    var eye = Vector3.up * 0.8f;
                    if (Physics.Linecast(from + eye, target + eye + dir * 1.5f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    var camPos = from + dir * 5f + Vector3.up * 2.6f;
                    if (Physics.Linecast(from + Vector3.up * 1.5f, camPos, ~0, QueryTriggerInteraction.Ignore)) continue;
                    return from + Vector3.up * 0.05f;
                }
            }
            return Ground(target + preferred * distance) + Vector3.up * 0.05f;
        }

        // ------------------------------------------------------------------ anchors

        static Vector3 Ground(Vector3 p)
        {
            if (Physics.Raycast(new Vector3(p.x, 200f, p.z), Vector3.down, out var hit, 400f)) return new Vector3(p.x, hit.point.y, p.z);
            return new Vector3(p.x, 0f, p.z);
        }

        static CampusPlace Place(string id) => FindObjectsByType<CampusPlace>(FindObjectsSortMode.None).FirstOrDefault(p => p.PlaceId == id);

        static Transform Spot(string id) => FindObjectsByType<CampusRx.Exploration.DiscoverySpot>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(s => s.EntryId == id)?.transform;

        void SetTime(int day, int hour, int minute)
        {
            session.Clock.SetTime(new GameTime(day, hour * 60 + minute));
            session.ModifyStats(energy: 100f, mood: 100f, notify: false);
        }

        void PlacePlayer(Vector3 pos, Vector3 face)
        {
            ShowPlayer(true);
            var d = face - pos; d.y = 0f;
            session.TeleportPlayer(Ground(pos) + Vector3.up * 0.05f, d.sqrMagnitude > 0.01f ? Quaternion.LookRotation(d).eulerAngles.y : 0f);
        }

        /// <summary>Hide the player's character for shots without it (it stays where it is).</summary>
        void PlayerAway() => ShowPlayer(false);

        // Renderers the player's rig shows normally (the capsule placeholder and unused outfit slots stay hidden).
        List<Renderer> playerVisible;

        void ShowPlayer(bool on)
        {
            if (session.Player == null) return;
            if (playerVisible == null)
            {
                playerVisible = new List<Renderer>();
                foreach (var r in session.Player.GetComponentsInChildren<Renderer>(true)) if (r.enabled) playerVisible.Add(r);
            }
            foreach (var r in playerVisible) if (r != null) r.enabled = on;
        }

        static Vector3 Orbit(Vector3 c, float deg, float radius, float height) =>
            c + new Vector3(Mathf.Sin(deg * Mathf.Deg2Rad), 0f, Mathf.Cos(deg * Mathf.Deg2Rad)) * radius + Vector3.up * height;

        // ------------------------------------------------------------------ shots

        List<Shot> BuildShots()
        {
            var shots = new List<Shot>();
            var places = FindObjectsByType<CampusPlace>(FindObjectsSortMode.None);
            Vector3 centre = places.Length > 0 ? places.Aggregate(Vector3.zero, (a, p) => a + p.transform.position) / places.Length : Vector3.zero;
            centre.y = 0f;
            var cherry = FindAnyObjectByType<CampusRx.Events.CherrySeason>();
            Vector3 grove = Vector3.zero;
            var cherrySpots = Resources.FindObjectsOfTypeAll<CampusRx.Events.CherryPhotoSpot>().Where(s => s.gameObject.scene.IsValid()).ToArray();
            if (cherrySpots.Length > 0) grove = Ground(cherrySpots.Aggregate(Vector3.zero, (a, s) => a + s.transform.position) / cherrySpots.Length);

            // 1. Opening aerial over the whole campus.
            shots.Add(new Shot
            {
                name = "aerial_open", seconds = 8f,
                setup = () => { PlayerAway(); SetTime(2, 16, 40); return true; },
                path = t => (Orbit(centre, 205f + 40f * t, 190f - 20f * t, 70f - 12f * t), centre + Vector3.up * 6f),
            });

            // 2. The south gate with the school name, pushing in from outside.
            var nameOut = GameObject.Find("SchoolName_Out");
            shots.Add(new Shot
            {
                name = "gate", seconds = 6f,
                setup = () => { if (nameOut == null) return false; SetTime(2, 7, 50); return true; },
                path = t =>
                {
                    var g = nameOut.transform.parent;
                    var from = g.position - g.forward * 20f + g.right * 4f + Vector3.up * 2.2f;
                    var to = g.position - g.forward * 8f + g.right * 1.5f + Vector3.up * 1.8f;
                    return (Vector3.Lerp(from, to, t), g.position + g.forward * 8f + Vector3.up * 4f);
                },
            });

            // 3–4. 樱花季: walk through the blooming grove, then crane up.
            shots.Add(new Shot
            {
                name = "cherry_walk", seconds = 8f,
                setup = () =>
                {
                    if (cherry == null || grove == Vector3.zero) return false;
                    cherry.ForceSeason = true;
                    SetTime(5, 15, 50); // Saturday: visitors, warm light
                    PlacePlayer(grove + new Vector3(-3f, 0f, -3f), grove + new Vector3(-20f, 0f, -20f));
                    return true;
                },
                path = t =>
                {
                    var from = grove + new Vector3(-22f, 1.7f, -19f);
                    var to = grove + new Vector3(-7f, 1.5f, -6f);
                    var pos = Vector3.Lerp(from, to, t);
                    return (Ground(pos) + Vector3.up * 1.6f, grove + Vector3.up * 2.2f + new Vector3(4f, 0f, 2f));
                },
            });
            shots.Add(new Shot
            {
                name = "cherry_crane", seconds = 6f,
                setup = () => cherry != null && grove != Vector3.zero,
                path = t => (grove + Vector3.Lerp(new Vector3(-9f, 2.5f, -13f), new Vector3(-30f, 24f, -34f), t), grove + Vector3.up * (2f + 2f * t)),
                onFrame = f => { if (f == 0) cherry.ForceSeason = true; },
            });

            // 5. 撸猫.
            CampusRx.Wildlife.CampusCat cat = null;
            Vector3 catSpot = Vector3.zero, catSide = Vector3.right;
            shots.Add(new Shot
            {
                name = "cat", seconds = 7f,
                setup = () =>
                {
                    if (cherry != null) cherry.ForceSeason = null;
                    SetTime(5, 15, 0);
                    var cats = FindObjectsByType<CampusRx.Wildlife.CampusCat>(FindObjectsSortMode.None);
                    if (cats.Length == 0) return false;
                    cat = cats.OrderBy(c => (c.transform.position - centre).sqrMagnitude).First();
                    var cp = cat.transform.position;
                    var toCentre = centre - cp; toCentre.y = 0f;
                    var dir = toCentre.sqrMagnitude > 1f ? toCentre.normalized : Vector3.forward;
                    PlacePlayer(cp + dir * 1.0f, cp);
                    catSpot = cp;
                    catSide = Vector3.Cross(Vector3.up, dir).normalized;
                    return true;
                },
                onFrame = f => { if (f == 15 || f == 110) cat.Interact(session); },
                path = t =>
                {
                    var mid = catSpot + (session.Player.position - catSpot) * 0.5f;
                    var pos = mid + catSide * Mathf.Lerp(3.4f, 2.4f, t) + Vector3.up * Mathf.Lerp(1.5f, 1.1f, t);
                    return (pos, mid + Vector3.up * 0.4f);
                },
            });

            // 6. 黑天鹅 on 明镜湖: follow the family's lead swan.
            Transform swan = null;
            shots.Add(new Shot
            {
                name = "swans", seconds = 8f,
                setup = () =>
                {
                    PlayerAway();
                    SetTime(5, 16, 40);
                    var watch = FindAnyObjectByType<CampusRx.Wildlife.SwanWatch>();
                    swan = watch != null ? watch.transform : null;
                    return swan != null;
                },
                path = t =>
                {
                    var s = swan.position;
                    var pos = s + Quaternion.Euler(0f, 30f + 40f * t, 0f) * new Vector3(0f, 0f, -7.5f) + Vector3.up * 1.4f;
                    return (pos, s + Vector3.up * 0.3f);
                },
            });

            // 7. Library across the lake (golden hour), 8. from the lakeside pergola.
            var library = Place("library");
            shots.Add(new Shot
            {
                name = "library", seconds = 7f,
                setup = () => { if (library == null) return false; SetTime(5, 17, 20); return true; },
                path = t =>
                {
                    var l = library.transform;
                    var pos = l.position + l.forward * 70f + l.right * Mathf.Lerp(-30f, 30f, t) + Vector3.up * 3f;
                    return (pos, l.position + Vector3.up * 10f);
                },
            });
            var pergola = Spot("lake_pergola");
            shots.Add(new Shot
            {
                name = "lake_reflection", seconds = 6f,
                setup = () => pergola != null && library != null,
                path = t =>
                {
                    var p = pergola.position;
                    var to = library.transform.position - p; to.y = 0f;
                    var side = Vector3.Cross(Vector3.up, to.normalized);
                    return (p + side * Mathf.Lerp(-6f, 6f, t) + Vector3.up * 1.8f, library.transform.position + Vector3.up * 6f);
                },
            });

            // 9. Classroom during a lesson (facing the teacher and blackboards), 10. canteen windows, lab.
            var teacher = GameObject.Find("Teacher_Pharma");
            shots.Add(new Shot
            {
                name = "classroom", seconds = 6f,
                setup = () => { if (teacher == null) return false; PlayerAway(); SetTime(7, 8, 20); return true; },
                path = t =>
                {
                    var tt = teacher.transform;
                    // High enough to clear the seated students' heads, so the front of the room reads.
                    var pos = tt.position + tt.forward * Mathf.Lerp(9f, 6.5f, t) + tt.right * Mathf.Lerp(3f, 1.5f, t) + Vector3.up * 2.7f;
                    return (pos, tt.position + Vector3.up * 1.2f - tt.right * 1.2f);
                },
            });
            var staff = GameObject.Find("Canteen_Staff_1") ?? GameObject.Find("Canteen_Staff_0");
            shots.Add(new Shot
            {
                name = "canteen", seconds = 6f,
                setup = () => { if (staff == null) return false; PlayerAway(); SetTime(7, 12, 5); return true; },
                path = t =>
                {
                    var st = staff.transform;
                    var pos = st.position + st.forward * Mathf.Lerp(9f, 6f, t) + st.right * Mathf.Lerp(-4f, 2f, t) + Vector3.up * 2.1f;
                    return (pos, st.position + Vector3.up * 1.6f);
                },
            });
            var labTeacher = GameObject.Find("Teacher_Lab");
            shots.Add(new Shot
            {
                name = "lab", seconds = 6f,
                setup = () => { if (labTeacher == null) return false; PlayerAway(); SetTime(8, 14, 20); return true; },
                path = t =>
                {
                    var lt = labTeacher.transform;
                    var pos = lt.position - lt.forward * 0.8f + lt.right * Mathf.Lerp(2.8f, 1.2f, t) + Vector3.up * 2.1f;
                    return (pos, lt.position + lt.forward * 6f + Vector3.up * 0.7f);
                },
            });

            // 11. 军训 on the sports ground, 12. the sports ground from above.
            var drill = FindAnyObjectByType<CampusRx.Events.DrillSpot>(FindObjectsInactive.Include);
            shots.Add(new Shot
            {
                name = "drill", seconds = 7f,
                setup = () =>
                {
                    if (drill == null) return false;
                    SetTime(1, 17, 15);
                    var d = drill.transform;
                    PlacePlayer(d.position, d.position + d.parent.forward * 5f);
                    return true;
                },
                path = t =>
                {
                    var d = drill.transform;
                    var f = d.parent != null ? d.parent.forward : Vector3.forward;
                    var r = Vector3.Cross(Vector3.up, f);
                    var pos = d.position + f * 9f + r * Mathf.Lerp(-7f, 7f, t) + Vector3.up * 1.7f;
                    return (pos, d.position - f * 1.5f + Vector3.up * 1f);
                },
            });
            var track = GameObject.Find("SportsGround/Track") ?? GameObject.Find("Track");
            shots.Add(new Shot
            {
                name = "sports_aerial", seconds = 6f,
                setup = () => { if (track == null) return false; PlayerAway(); SetTime(1, 17, 25); return true; },
                path = t =>
                {
                    var c = track.GetComponent<Renderer>().bounds.center;
                    return (Orbit(c, 120f + 40f * t, 95f, 38f), c);
                },
            });

            var dormPlace = Place("dorm_a");
            // Extra B-roll: 本草馆, stone arch bridge, teaching complex, club stage, dorm, supermarket.
            var museum = Place("museum");
            shots.Add(new Shot
            {
                name = "museum", seconds = 6f,
                setup = () => { if (museum == null) return false; PlayerAway(); SetTime(9, 16, 20); return true; },
                path = t =>
                {
                    var m = museum.transform;
                    var pos = m.position + m.forward * Mathf.Lerp(45f, 32f, t) + m.right * Mathf.Lerp(18f, 8f, t) + Vector3.up * 2.5f;
                    return (pos, m.position + Vector3.up * 6f);
                },
            });
            GameObject bridge = null;
            shots.Add(new Shot
            {
                name = "bridge", seconds = 6f,
                setup = () =>
                {
                    SetTime(9, 16, 50);
                    var all = FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(x => x.name.StartsWith("Bridge_") && x.Find("Body") != null)
                        .Select(x => x.gameObject).ToList();
                    bridge = all.OrderBy(b => b.transform.Find("Body").GetComponent<Renderer>().bounds.size.y > 1.2f ? 0 : 1)
                        .ThenBy(b => (b.transform.position - centre).sqrMagnitude).FirstOrDefault();
                    return bridge != null;
                },
                path = t =>
                {
                    var b = bridge.transform.Find("Body").GetComponent<Renderer>().bounds;
                    var along = b.size.x >= b.size.z ? Vector3.right : Vector3.forward;
                    var across = Vector3.Cross(Vector3.up, along);
                    float d = Mathf.Max(b.extents.x, b.extents.z) * 1.6f + 6f;
                    var pos = b.center + across * d + along * Mathf.Lerp(-6f, 6f, t) + Vector3.up * 0.8f;
                    return (pos, b.center + Vector3.down * 0.3f);
                },
            });
            var teaching = Place("teaching");
            shots.Add(new Shot
            {
                name = "teaching_aerial", seconds = 7f,
                setup = () => { if (teaching == null) return false; SetTime(9, 16, 35); return true; },
                path = t => (Orbit(teaching.transform.position, 300f + 45f * t, 85f, 32f - 8f * t), teaching.transform.position + Vector3.up * 8f),
            });
            var stage = FindAnyObjectByType<CampusRx.Interactions.ClubStage>();
            shots.Add(new Shot
            {
                name = "club_stage", seconds = 6f,
                setup = () => { if (stage == null) return false; SetTime(9, 19, 20); return true; },
                path = t =>
                {
                    var c = stage.transform.position;
                    var f = stage.transform.forward;
                    var r = Vector3.Cross(Vector3.up, f);
                    return (c + f * Mathf.Lerp(16f, 10f, t) + r * Mathf.Lerp(-5f, 5f, t) + Vector3.up * 2.5f, c + Vector3.up * 2f);
                },
            });
            shots.Add(new Shot
            {
                name = "dorm_exterior", seconds = 6f,
                setup = () => { if (dormPlace == null) return false; SetTime(9, 7, 40); return true; },
                path = t =>
                {
                    var e = dormPlace.Entrance;
                    var away = e - dormPlace.transform.position; away.y = 0f; away = away.normalized;
                    var side = Vector3.Cross(Vector3.up, away);
                    return (e + away * Mathf.Lerp(26f, 14f, t) + side * 6f + Vector3.up * Mathf.Lerp(6f, 2.5f, t), e + Vector3.up * 5f);
                },
            });
            var shop = FindAnyObjectByType<CampusRx.Shop.ShopCounter>();
            shots.Add(new Shot
            {
                name = "shop", seconds = 5f,
                setup = () => { if (shop == null) return false; SetTime(9, 16, 30); return true; },
                path = t =>
                {
                    var s = shop.transform;
                    return (s.position + s.forward * Mathf.Lerp(16f, 10f, t) + s.right * Mathf.Lerp(-4f, 3f, t) + Vector3.up * 3.5f, s.position + Vector3.up * 1.5f);
                },
            });

            // 13. Dorm room at night, 14. campus at night, 15. closing aerial at sunset.
            var room = GameObject.Find("DormRoom_309");
            shots.Add(new Shot
            {
                name = "dorm_room", seconds = 5f,
                setup = () => { if (room == null || room.transform.Find("WakePoint") == null) return false; SetTime(8, 21, 30); return true; },
                path = t =>
                {
                    var wake = room.transform.Find("WakePoint");
                    var fwd = room.transform.forward;
                    var eye = wake.position + fwd * Mathf.Lerp(1.9f, 1.3f, t) + Vector3.up * 1.55f;
                    return (eye, eye - fwd * 5f + Vector3.down * 0.25f);
                },
            });
            shots.Add(new Shot
            {
                name = "night", seconds = 8f,
                setup = () => { PlayerAway(); SetTime(8, 21, 0); return library != null; },
                path = t =>
                {
                    var l = library.transform;
                    var c = l.position;
                    return (Orbit(c, 150f + 35f * t, 120f, 28f), c + Vector3.up * 8f);
                },
            });
            shots.Add(new Shot
            {
                name = "aerial_end", seconds = 8f,
                setup = () => { SetTime(9, 18, 5); return true; },
                path = t => (Orbit(centre, 20f + 25f * t, 150f + 90f * t, 50f + 55f * t), centre + Vector3.up * 10f),
            });
            // Gameplay walks (replacing the screen-recorded clips) and the lab building from afar.
            var lab = Place("lab");
            shots.Add(new Shot
            {
                name = "lab_far", seconds = 6f,
                setup = () => { if (lab == null) return false; PlayerAway(); SetTime(5, 16, 50); return true; },
                path = t =>
                {
                    var o = lab.Entrance - lab.transform.position; o.y = 0f; o = o.sqrMagnitude > 0.01f ? o.normalized : lab.transform.forward;
                    var right = Vector3.Cross(Vector3.up, o);
                    var pos = Ground(lab.Entrance + o * 70f + right * Mathf.Lerp(-22f, 22f, t)) + Vector3.up * 7f;
                    return (pos, lab.transform.position + Vector3.up * 9f);
                },
            });
            var teach = Place("teaching");
            shots.Add(Walk("walk_class", 6f, () => teach == null ? null : (OutFrom(teach, 18f, 70f), teach.Entrance), 0, 7, 46, guides: true, back: 3.8f, height: 2f));
            var lib = Place("library");
            shots.Add(Walk("walk_library", 6f, () => lib == null ? null : (OutFrom(lib, 24f), lib.Entrance), 1, 9, 50));
            var c1 = Place("canteen_1");
            shots.Add(Walk("walk_canteen1", 5f, () => c1 == null ? null : (OutFrom(c1, 16f, -70f), c1.Entrance), 1, 11, 55, back: 3.8f, height: 2f));
            var c2 = Place("canteen_2");
            shots.Add(Walk("walk_canteen2", 5f, () => c2 == null ? null : (OutFrom(c2, 22f), c2.Entrance), 1, 17, 20, back: 6f, height: 3f));
            var parcel = GameObject.Find("ParcelShelf_Point") ?? GameObject.Find("ParcelShelf");
            shots.Add(Walk("walk_parcel", 5f, () =>
            {
                if (parcel == null) return null;
                var p = parcel.transform;
                var o = p.forward; o.y = 0f; o.Normalize();
                return (Ground(p.position + o * 14f) + Vector3.up * 0.05f, p.position);
            }, 2, 10, 30));
            var stand = GameObject.Find("SportsGround/Stand");
            shots.Add(Walk("walk_sports", 7f, () =>
            {
                if (track == null || stand == null) return null;
                var c = track.GetComponent<Renderer>().bounds.center;
                var s = stand.GetComponent<Renderer>().bounds.center;
                var d = s - c; d.y = 0f;
                return (Ground(c) + Vector3.up * 0.05f, Ground(c + d * 0.75f));
            }, 2, 16, 40, back: 6f, height: 2.6f, side: 2f));
            var herb = FindObjectsByType<CampusRx.Exploration.Collectible>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(c => c.SetId == "herbs").OrderBy(c => (c.transform.position - centre).sqrMagnitude).FirstOrDefault();
            shots.Add(Walk("walk_herbs", 5f, () =>
            {
                if (herb == null) return null;
                var h = herb.transform.position;
                return (Approach(h, h - centre, 9f), h);
            }, 3, 16, 30, back: 4f, height: 2f));

            return shots;
        }
    }
}
#endif
