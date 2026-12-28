// Screenshot set-ups for the headless WebGL capture (tools/capture_webgl.mjs --query=shot=...).
// Only acts when the page URL asks for it, so normal play is untouched:
//   shot=job     next to Unc with Bag Back started (brief, marker, timer)
//   shot=bag     Bag Back running, standing by the bag
//   shot=police  two stars, officers on the way
//   shot=car     in the sedan
//   shot=overview high view over the whole district
//   shot=cruiser two stars, standing still while a cruiser drives in
//   shot=peds    side view following a walking pedestrian (posture, feet, corners); logs each ped's lean
//   shot=legs    side view of the player: idle, then keys 2 walk, 3 sprint, 1 stand; logs the knee angles
//   shot=tour    fixed street views of the Eastside build-out, keys 1 to 8 pick the view (view=N in the URL
//                starts on one); logs the frame's draw call, batch and triangle counters where the player has them
//   shot=close   close ups of the playtest fixes, keys 1 to 9 and 0: 1 palm fronds, 2 barbershop wall, 3 bungalow
//                (white house, red roof), 4 apartment windows, 5 the hoodie, 6 Unc and the player, 7 the objective
//                marker from the game camera, 8 a yard with grass clumps, 9 a wood fence, 0 the windows at 21:00
//   shot=close2  v73 views, keys 1 to 6: 1 the HUD and the Unc prompt next to Unc (game camera), 2 the player on
//                the avenue (character fill against the road, game camera), 3 the Arm guards prompt on a held block,
//                4 street lamp pools from above at 21:00, 5 the avenue at eye height at 21:00, 6 the skyline edge
//   shot=v74     v74 report views, keys 1 to 9: 1 the avenue at 14:00, 2 the same at 19:00, 3 a street lamp and the
//                stucco apartment at 22:00, 4 the pawn shop front at 22:00, 5 the apartment close at 22:00, 6 a house
//                close by day, 7 palm fronds close by day, 8 the district edge, 9 a wood fence close by day
//   shot=v75     v75 report views, keys 1 to 9 and 0, all but 7 and 8 through the game camera with the player in
//                frame: 1 the avenue at 14:00, 2 the same at 19:00, 3 under a street lamp by the stucco apartment at
//                22:00, 4 the pawn shop front at 22:00, 5 the apartment close at 22:00, 6 the white house by day,
//                7 palm fronds close (free camera), 8 the district edge (free camera), 9 the avenue at 14:00 (for
//                the Ultra and High pair), 0 a signal crossing at 14:00 (poles on the corners), minus the liquor
//                store sign at 22:00, equals the mixed use apartment block by day
//   shot=v75p    signed storefronts already in the game, view=1 to 7 (liquor, laundromat, takeout, check cashing,
//                barber, auto garage, gas station). hour=14 or hour=22 from the URL freezes the clock.
//   shot=v75q    same seven fronts, camera stepped off poles, palms and lamps. hour= as above.
//   shot=v75r    same seven fronts, closer camera, HUD off, line-of-sight palms/poles/lamps/signals
//                hidden in shot mode only. hour= as above.
//   shot=v75t    v75t new content, free camera, HUD off, every building drawn. One of: model=NAME (a building:
//                its front, or view=wide for the block from up high), car=NAME (a parked car or bike of that kind),
//                ped=NAME (a character whose model name has NAME, followed), or view=downtown / view=town (high
//                views). hour= as above.
//   shot=fight   the opening scuffle with a hit landed on a mugger every 0.8 s, so the target ring, warning rings,
//                hit numbers, sparks, dust and shockwaves show on cue (game camera)
//   shot=mugger  the opening scuffle as a new game plays it (every other shot skips it)
//   gfx=high     (with any shot) start on the High graphics tier instead of Ultra
//   shot=intro-KIND  job intro, held on the last frame (name, pay, and the real target)
//   shot=outro-KIND  success payoff, held on the last frame
//   shot=fail-KIND   the short fail shot, held on the last frame
//   KIND: hook, collect, fetch, chop, deliver, take, own, tail, chase, race, beat, hit, defend, escape
//   shot=person-KIND the job of that kind running (intro skipped) with the player on the street a few meters out
//                from the person it sends you to, facing them, beam on them (game camera). KIND: collect, fetch,
//                deliver, chop, take (the block is handed over first), hit, beat
using System.Collections;
using StreetEmpire.Player;
using StreetEmpire.Vehicles;
using UnityEngine;

namespace StreetEmpire.Game
{
    public class ShotDirector : MonoBehaviour
    {
        IEnumerator Start()
        {
            string url = Application.absoluteURL ?? "";
            int i = url.IndexOf("shot=");
            if (i < 0) yield break;
            string shot = url.Substring(i + 5).Split('&')[0];
            var opening = FindFirstObjectByType<MuggerOpening>();
            if (opening != null && shot != "mugger" && shot != "fight") opening.Skip();
            // still shots keep the clock (and the sun) at the start hour, or at hour=N from the URL
            if (shot != "mugger" && shot != "fight")
            {
                GameClock.Frozen = true;
                int hq = url.IndexOf("hour="); if (hq >= 0 && float.TryParse(url.Substring(hq + 5).Split('&')[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float hh)) GameClock.FrozenHour = hh;
            }
            if (url.Contains("gfx=high"))
            {
                var gq = FindFirstObjectByType<StreetEmpire.UI.GraphicsQuality>();
                if (gq != null && StreetEmpire.UI.GraphicsQuality.Tier == StreetEmpire.UI.GraphicsQuality.Ultra) gq.Toggle();
            }
            yield return null;
            var s = GameSession.Instance; var job = FindFirstObjectByType<MissionRunner>();
            if (s == null) yield break;
            var p = s.player;
            if (JobCutscene.IsShotName(shot))
            {
                StartCoroutine(JobCutscene.ShotRoutine(shot, p));
                Debug.Log($"[ShotDirector] {shot}");
                yield break;
            }
            if (shot.StartsWith("person-"))
            {
                StartCoroutine(PersonShot(shot.Substring(7), p));
                Debug.Log($"[ShotDirector] {shot}");
                yield break;
            }
            switch (shot)
            {
                case "job":
                    p.Teleport(job.giver.position + job.giver.forward * 2.2f + job.giver.right * 0.8f, job.giver.eulerAngles.y + 180f);
                    yield return null; job.Begin();
                    break;
                case "bag":
                    job.Begin();
                    var to = job.Target; p.Teleport(to + new Vector3(0, 0.1f, -6f), 0f);
                    break;
                case "police":
                    s.AddHeat(45f);
                    break;
                case "cruiser":
                    s.AddHeat(45f);
                    break;
                case "overview":
                    var cam = Camera.main;
                    var brain = cam.GetComponent<Unity.Cinemachine.CinemachineBrain>(); if (brain) brain.enabled = false;
                    float cx = (s.spanX.x + s.spanX.y) / 2, cz = (s.spanZ.x + s.spanZ.y) / 2;
                    cam.transform.position = new Vector3(cx + 70f, 120f, cz - 150f);
                    cam.transform.LookAt(new Vector3(cx, 0, cz - 5f));
                    cam.farClipPlane = 800f;
                    break;
                case "peds":
                    StartCoroutine(FollowPed());
                    break;
                case "legs":
                    StartCoroutine(PlayerLegs(p));
                    break;
                case "tour":
                    StartCoroutine(Tour(url));
                    break;
                case "close":
                    StartCoroutine(Close(p, job));
                    break;
                case "close2":
                    StartCoroutine(Close2(p, job));
                    break;
                case "v74":
                    StartCoroutine(V74(p));
                    break;
                case "v75":
                    StartCoroutine(V75(p));
                    break;
                case "v75p":
                case "v75q":
                    StartCoroutine(V75q(url));
                    break;
                case "v75r":
                    StartCoroutine(V75r(url));
                    break;
                case "v75t":
                    StartCoroutine(V75t(url));
                    break;
                case "fight":
                    StartCoroutine(Fight(p));
                    break;
                case "car":
                    var car = FindFirstObjectByType<CarController>();
                    p.Teleport(car.transform.position - car.transform.right * 2.4f, car.transform.eulerAngles.y);
                    yield return null;
                    p.GetComponent<VehicleUser>().TryEnter();
                    break;
            }
            Debug.Log($"[ShotDirector] {shot}");
        }

        /// <summary>v75q: a front view of each signed store already in the game. view=1 liquor, 2 laundromat,
        /// 3 takeout, 4 check cashing, 5 barber, 6 auto garage, 7 gas station (store sign and price sign). The
        /// clock is FrozenHour from hour= in the URL. Free camera, no player in the way of the board. The
        /// camera steps sideways so a pole, palm or lamp is not on the line of sight.</summary>
        IEnumerator V75q(string url)
        {
            var cam = Camera.main;
            var brain = cam.GetComponent<Unity.Cinemachine.CinemachineBrain>(); if (brain) brain.enabled = false;
            Vector3 Block(int id) { foreach (var m in FindObjectsByType<StreetEmpire.City.BlockMarker>(FindObjectsSortMode.None)) if (m.blockId == id) return m.transform.position; return Vector3.zero; }
            var b10 = Block(10);
            var blockers = new System.Collections.Generic.List<Vector3>();
            foreach (var m in FindObjectsByType<StreetEmpire.City.PropMarker>(FindObjectsSortMode.None))
                if (m.model != null && (m.model.StartsWith("palm") || m.model.StartsWith("tree") || m.model.Contains("pole") || m.model.Contains("lamp") || m.model.Contains("signal"))) blockers.Add(m.transform.position);
            (Vector3 face, Vector3 n, Vector3 t, float h) Face(string model, float back)
            {
                (Vector3, Vector3, Vector3, float) best = (b10, Vector3.back, Vector3.right, 8f); float bestScore = float.MaxValue;
                foreach (var m in FindObjectsByType<StreetEmpire.City.BuildingMarker>(FindObjectsSortMode.None))
                {
                    if (m.model == null || !m.model.StartsWith(model)) continue;
                    var c = m.GetComponent<BoxCollider>(); var bb = c ? c.bounds : new Bounds(m.transform.position, Vector3.one * 10);
                    var o = bb.center - Block(m.blockId); o.y = 0;
                    var n = m.transform.forward; n.y = 0; n.Normalize(); if (Vector3.Dot(n, o) < 0) n = -n;
                    var face = bb.center + n * Mathf.Abs(Vector3.Dot(bb.extents, new Vector3(Mathf.Abs(n.x), 0, Mathf.Abs(n.z)))); face.y = bb.min.y;
                    var cam0 = face + n * back; float score = 0;
                    foreach (var q in blockers)
                    {
                        var qq = q; qq.y = face.y; var seg = face - cam0; float u = Mathf.Clamp01(Vector3.Dot(qq - cam0, seg) / seg.sqrMagnitude);
                        if ((cam0 + seg * u - qq).magnitude < 1.6f) score += 1f;
                    }
                    if (score < bestScore) { bestScore = score; best = (face, n, Vector3.Cross(Vector3.up, n), bb.size.y); }
                }
                return best;
            }
            var models = new[] { "store-liquor", "store-laundromat", "store-takeout", "store-check-cashing", "store-barber", "shop-auto-garage", "shop-gas-station" };
            var backs = new[] { 8f, 9f, 8f, 10f, 8f, 12f, 11f };
            int view = 0; int q = url.IndexOf("view="); if (q >= 0 && int.TryParse(url.Substring(q + 5).Split('&')[0], out int v0)) view = Mathf.Clamp(v0 - 1, 0, models.Length - 1);
            var f = Face(models[view], backs[view]);
            float lookY = view == 6 ? 2.4f : Mathf.Clamp(f.h * 0.62f, 2.2f, 4.6f);
            var at0 = f.face + Vector3.up * lookY;
            var pos0 = f.face + f.n * backs[view] + Vector3.up * (lookY * 0.55f + 1.1f);
            // gas: the price totem stands on -X, which is camera right (-t) after the import fold
            float bias = view == 6 ? -1.3f : 0f;
            float bestOff = bias, bestHits = 1e9f, bestBack = backs[view];
            for (int bi = 0; bi < 3; bi++)
            {
                float back = backs[view] + bi * 1.6f;
                var p0 = f.face + f.n * back + Vector3.up * (lookY * 0.55f + 1.1f);
                for (int i = -8; i <= 8; i++)
                {
                    float off = bias + i * 0.55f;
                    var pos = p0 + f.t * off;
                    var at = at0 + f.t * off * 0.45f;
                    int hits = 0;
                    foreach (var blk in blockers)
                    {
                        var qq = blk; qq.y = pos.y;
                        var seg = at - pos; float den = seg.sqrMagnitude; if (den < 1e-4f) continue;
                        float u = Mathf.Clamp01(Vector3.Dot(qq - pos, seg) / den);
                        if ((pos + seg * u - qq).magnitude < 1.35f) hits++;
                    }
                    if (hits < bestHits || (hits == bestHits && Mathf.Abs(off - bias) < Mathf.Abs(bestOff - bias) && back <= bestBack + 0.01f))
                    { bestHits = hits; bestOff = off; bestBack = back; pos0 = p0; }
                    if (hits == 0 && Mathf.Abs(off - bias) < 0.01f) break;
                }
                if (bestHits == 0f) break;
            }
            var posF = pos0 + f.t * bestOff;
            var atF = at0 + f.t * bestOff * 0.45f;
            cam.transform.position = posF; cam.transform.LookAt(atF);
            Debug.Log($"[ShotDirector] v75q view {view + 1} {models[view]} hour {StreetEmpire.Game.GameClock.FrozenHour} off {bestOff:0.00} back {bestBack:0.00} hits {bestHits}");
            while (true) yield return null;
        }

        /// <summary>v75r: same seven signed storefronts as v75q, but the frame must be clear of poles, palms,
        /// lamps and signals. The camera sits closer, a little higher, with a wider FOV so the whole front still
        /// fits, and it searches a side offset. In shot mode only, palms, poles, lamps and signals on the line
        /// of sight are not drawn (PropInstancer.shotHide), and the HUD canvas (joystick, radar, stats) is
        /// turned off. Neither change runs in normal play.</summary>
        static string Arg(string url, string key)
        {
            int q = url.IndexOf(key + "="); if (q < 0) return null;
            return System.Uri.UnescapeDataString(url.Substring(q + key.Length + 1).Split('&')[0]);
        }

        /// <summary>v75t: views of the new buildings, cars, bikes and characters for the build report.</summary>
        IEnumerator V75t(string url)
        {
            var hud = GameObject.Find("HUD");
            if (hud) hud.SetActive(false);
            StreetEmpire.City.BuildingCuller.On = false;
            var cam = Camera.main;
            var brain = cam.GetComponent<Unity.Cinemachine.CinemachineBrain>(); if (brain) brain.enabled = false;
            cam.fieldOfView = 60f; cam.farClipPlane = 900f;
            Vector3 Block(int id) { foreach (var m in FindObjectsByType<StreetEmpire.City.BlockMarker>(FindObjectsSortMode.None)) if (m.blockId == id) return m.transform.position; return Vector3.zero; }
            string model = Arg(url, "model"), car = Arg(url, "car"), ped = Arg(url, "ped"), view = Arg(url, "view") ?? "front";
            if (model != null)
            {
                StreetEmpire.City.BuildingMarker best = null;
                foreach (var m in FindObjectsByType<StreetEmpire.City.BuildingMarker>(FindObjectsSortMode.None))
                    if (m.model == model) { best = m; break; }
                if (best == null) { Debug.LogWarning($"[ShotDirector] v75t no building {model}"); yield break; }
                var c = best.GetComponent<BoxCollider>(); var bb = c ? c.bounds : new Bounds(best.transform.position, Vector3.one * 10);
                var n = best.transform.forward; n.y = 0; n.Normalize();
                var t = Vector3.Cross(Vector3.up, n);
                float size = Mathf.Max(bb.size.x, bb.size.z, bb.size.y * 0.9f);
                if (view == "wide")
                {
                    var bc = Block(best.blockId);
                    cam.transform.position = bc + n * 70f + t * 45f + Vector3.up * 55f;
                    cam.transform.LookAt(bc + Vector3.up * 6f);
                }
                else
                {
                    var front = bb.center + n * Mathf.Abs(Vector3.Dot(bb.extents, new Vector3(Mathf.Abs(n.x), 0, Mathf.Abs(n.z))));
                    float back = Mathf.Clamp(size * 1.15f + 4f, 12f, 70f);
                    cam.transform.position = front + n * back + t * back * 0.35f + Vector3.up * Mathf.Clamp(bb.size.y * 0.35f, 1.7f, 14f);
                    cam.transform.LookAt(new Vector3(bb.center.x, bb.min.y + bb.size.y * 0.45f, bb.center.z));
                }
                Debug.Log($"[ShotDirector] v75t building {model} block {best.blockId}.{best.index} size {bb.size}");
            }
            else if (car != null)
            {
                Transform best = null;
                foreach (var m in FindObjectsByType<StreetEmpire.City.PropMarker>(FindObjectsSortMode.None))
                    if (m.kind == "parked car" && m.model == car) { best = m.transform; break; }
                if (best == null) { Debug.LogWarning($"[ShotDirector] v75t no parked {car}"); yield break; }
                var rs = best.GetComponentsInChildren<Renderer>(); var bb = new Bounds(best.position, Vector3.one);
                if (rs.Length > 0) { bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds); }
                var dir = (best.forward * 0.8f + best.right * 0.9f).normalized;
                cam.transform.position = bb.center + dir * Mathf.Max(4.5f, bb.size.magnitude * 1.1f) + Vector3.up * 1.4f;
                cam.transform.LookAt(bb.center);
                Debug.Log($"[ShotDirector] v75t car {car} at {best.position}");
            }
            else if (ped != null)
            {
                // a crew body or boss: stand the player on a block that crew holds so its guards come out
                string crew = ped.StartsWith("boss-red") || ped.StartsWith("reds") ? "reds" : ped.StartsWith("boss-blue") || ped.StartsWith("blues") || ped.StartsWith("blue-rp") ? "blues" : ped.StartsWith("boss-gold") || ped.StartsWith("golds") || ped.StartsWith("gold-rp") ? "golds" : ped.StartsWith("green") ? "greens" : ped.StartsWith("purple") ? "purples" : ped.StartsWith("teal") ? "teals" : null;
                var turf = FindFirstObjectByType<TurfWar>();
                if (crew != null && turf != null && turf.State != null)
                    foreach (var tb in turf.State.blocks)
                        if (tb.owner != null && tb.owner.Contains(crew)) { var at = turf.Center(tb.id); GameSession.Instance.player.Teleport(at + new Vector3(0f, 0.3f, -23f), 0f); break; }
                Transform best = null;
                for (int tries = 0; tries < 40 && best == null; tries++)
                {
                    foreach (var r in FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None))
                    {
                        if (r.sharedMaterial == null || !r.sharedMaterial.name.StartsWith(ped) || r.transform.position.y < -10f || !r.enabled) continue;
                        var an = r.GetComponentInParent<Animator>(); best = an != null ? an.transform : r.transform.root; break;
                    }
                    if (best == null) yield return new WaitForSeconds(0.5f);
                }
                if (best == null) { Debug.LogWarning($"[ShotDirector] v75t no character {ped}"); yield break; }
                Debug.Log($"[ShotDirector] v75t character {ped}: {best.name}");
                while (best != null)
                {
                    var f = best.forward; f.y = 0; if (f.sqrMagnitude < 1e-4f) f = Vector3.forward; f.Normalize();
                    cam.transform.position = best.position + f * 2.8f + Vector3.Cross(Vector3.up, f) * 0.9f + Vector3.up * 1.5f;
                    cam.transform.LookAt(best.position + Vector3.up * 1.0f);
                    yield return null;
                }
            }
            else if (view == "downtown")
            {
                var bc = Block(40); var tc = Block(20);
                var dir = bc - tc; dir.y = 0; dir.Normalize();
                cam.transform.position = bc - dir * 120f + Vector3.Cross(Vector3.up, dir) * 30f + Vector3.up * 34f;
                cam.transform.LookAt(bc + Vector3.up * 14f);
            }
            else
            {
                var s = GameSession.Instance;
                float cx = (s.spanX.x + s.spanX.y) / 2, cz = (s.spanZ.x + s.spanZ.y) / 2;
                cam.transform.position = new Vector3(cx - 150f, 110f, cz - 170f);
                cam.transform.LookAt(new Vector3(cx, 0, cz));
            }
        }

        IEnumerator V75r(string url)
        {
            var hud = GameObject.Find("HUD");
            if (hud) hud.SetActive(false);
            var cam = Camera.main;
            var brain = cam.GetComponent<Unity.Cinemachine.CinemachineBrain>(); if (brain) brain.enabled = false;
            cam.fieldOfView = 70f;
            Vector3 Block(int id) { foreach (var m in FindObjectsByType<StreetEmpire.City.BlockMarker>(FindObjectsSortMode.None)) if (m.blockId == id) return m.transform.position; return Vector3.zero; }
            var b10 = Block(10);
            var blockers = new System.Collections.Generic.List<Vector3>();
            foreach (var m in FindObjectsByType<StreetEmpire.City.PropMarker>(FindObjectsSortMode.None))
                if (m.model != null && (m.model.StartsWith("palm") || m.model.StartsWith("tree") || m.model.Contains("pole") || m.model.Contains("lamp") || m.model.Contains("signal")))
                    blockers.Add(m.transform.position);
            (Vector3 face, Vector3 n, Vector3 t, float h) Face(string model)
            {
                (Vector3, Vector3, Vector3, float) best = (b10, Vector3.back, Vector3.right, 8f); float bestScore = float.MaxValue;
                foreach (var m in FindObjectsByType<StreetEmpire.City.BuildingMarker>(FindObjectsSortMode.None))
                {
                    if (m.model == null || !m.model.StartsWith(model)) continue;
                    var c = m.GetComponent<BoxCollider>(); var bb = c ? c.bounds : new Bounds(m.transform.position, Vector3.one * 10);
                    var o = bb.center - Block(m.blockId); o.y = 0;
                    var n = m.transform.forward; n.y = 0; n.Normalize(); if (Vector3.Dot(n, o) < 0) n = -n;
                    var face = bb.center + n * Mathf.Abs(Vector3.Dot(bb.extents, new Vector3(Mathf.Abs(n.x), 0, Mathf.Abs(n.z)))); face.y = bb.min.y;
                    float score = (bb.center - b10).magnitude * 0.001f;
                    if (score < bestScore) { bestScore = score; best = (face, n, Vector3.Cross(Vector3.up, n), bb.size.y); }
                }
                return best;
            }
            var models = new[] { "store-liquor", "store-laundromat", "store-takeout", "store-check-cashing", "store-barber", "shop-auto-garage", "shop-gas-station" };
            // closer than v75q, so the curb often sits beside or behind the camera
            var backs = new[] { 6.2f, 6.4f, 6.0f, 6.8f, 5.8f, 7.8f, 8.0f };
            int view = 0; int q = url.IndexOf("view="); if (q >= 0 && int.TryParse(url.Substring(q + 5).Split('&')[0], out int v0)) view = Mathf.Clamp(v0 - 1, 0, models.Length - 1);
            var f = Face(models[view]);
            float lookY = view == 6 ? 2.6f : Mathf.Clamp(f.h * 0.58f, 2.3f, 4.2f);
            var at0 = f.face + Vector3.up * lookY;
            float bias = view == 6 ? -1.2f : 0f;
            float bestOff = bias, bestHits = 1e9f, bestBack = backs[view];
            Vector3 pos0 = at0;
            for (int bi = -2; bi <= 3; bi++)
            {
                float back = Mathf.Max(4.8f, backs[view] + bi * 0.7f);
                var p0 = f.face + f.n * back + Vector3.up * (lookY * 0.42f + 1.6f);
                for (int i = -10; i <= 10; i++)
                {
                    float off = bias + i * 0.45f;
                    var pos = p0 + f.t * off;
                    var at = at0 + f.t * off * 0.25f;
                    int hits = 0;
                    foreach (var blk in blockers)
                    {
                        var qq = blk; qq.y = 0f;
                        var a = pos; a.y = 0f; var b = at; b.y = 0f;
                        var seg = b - a; float den = seg.sqrMagnitude; if (den < 1e-4f) continue;
                        float u = Mathf.Clamp01(Vector3.Dot(qq - a, seg) / den);
                        if ((a + seg * u - qq).magnitude < 1.8f) hits++;
                    }
                    bool better = hits < bestHits
                        || (hits == bestHits && Mathf.Abs(off - bias) < Mathf.Abs(bestOff - bias) && back <= bestBack + 0.01f);
                    if (better) { bestHits = hits; bestOff = off; bestBack = back; pos0 = p0; }
                }
            }
            var posF = pos0 + f.t * bestOff;
            var atF = at0 + f.t * bestOff * 0.25f;
            cam.transform.position = posF; cam.transform.LookAt(atF);
            var inst = FindFirstObjectByType<StreetEmpire.City.PropInstancer>();
            if (inst != null)
            {
                inst.shotHide = true;
                inst.shotHideA = posF;
                inst.shotHideB = atF;
                inst.shotHideRadius = 2.1f;
            }
            Debug.Log($"[ShotDirector] v75r view {view + 1} {models[view]} hour {StreetEmpire.Game.GameClock.FrozenHour} off {bestOff:0.00} back {bestBack:0.00} hits {bestHits} fov {cam.fieldOfView}");
            while (true) yield return null;
        }

        /// <summary>Views for the build-out shots, from the block markers: 1 an avenue at eye height, 2 a
        /// signal crossing, 3 into an open lot, 4 a block from above, 5 the backyards, 6 a stop sign crossing,
        /// 7 the whole district, 8 a curb with parked cars.</summary>
        IEnumerator Tour(string url)
        {
            var cam = Camera.main;
            var brain = cam.GetComponent<Unity.Cinemachine.CinemachineBrain>(); if (brain) brain.enabled = false;
            cam.farClipPlane = 800f;
            Vector3 B(int id) { foreach (var m in FindObjectsByType<StreetEmpire.City.BlockMarker>(FindObjectsSortMode.None)) if (m.blockId == id) return m.transform.position; return Vector3.zero; }
            var b10 = B(10); var b0 = B(0); var b20 = B(20); var b2 = B(2);
            var views = new (Vector3 pos, Vector3 at)[]
            {
                (b10 + new Vector3(28f, 1.7f, -24f), b10 + new Vector3(27f, 1.5f, 30f)),
                (b10 + new Vector3(-34f, 2.2f, 36f), b10 + new Vector3(-22f, 1.5f, 24f)),
                (b10 + new Vector3(0f, 1.8f, -27f), b10 + new Vector3(0f, 1.2f, -12f)),
                (b20 + new Vector3(-36f, 26f, -36f), b20 + new Vector3(0f, 0f, 0f)),
                (b0 + new Vector3(5.5f, 1.7f, -5.5f), b0 + new Vector3(-6f, 1.4f, 6f)),
                (b2 + new Vector3(32f, 1.8f, 12f), b2 + new Vector3(24f, 1.5f, 24f)),
                ((b0 + b20) / 2 + new Vector3(80f, 110f, -150f), (b0 + b20) / 2),
                (b20 + new Vector3(-26.5f, 1.6f, -16f), b20 + new Vector3(-24.5f, 1.0f, 12f)),
            };
            int view = 0; int q = url.IndexOf("view="); if (q >= 0 && int.TryParse(url.Substring(q + 5).Split('&')[0], out int v0)) view = Mathf.Clamp(v0 - 1, 0, views.Length - 1);
            var draws = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Draw Calls Count");
            var batches = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Batches Count");
            var setpass = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "SetPass Calls Count");
            var trisRec = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Triangles Count");
            float nextLog = 2f; int shown = -1;
            while (true)
            {
                var kb = UnityEngine.InputSystem.Keyboard.current;
                if (kb != null)
                {
                    var keys = new[] { kb.digit1Key, kb.digit2Key, kb.digit3Key, kb.digit4Key, kb.digit5Key, kb.digit6Key, kb.digit7Key, kb.digit8Key };
                    for (int i = 0; i < keys.Length; i++) if (keys[i].isPressed) view = i;
                }
                cam.transform.position = views[view].pos; cam.transform.LookAt(views[view].at);
                if (view != shown) { shown = view; nextLog = Time.time + 1.5f; }
                if (Time.time > nextLog)
                {
                    nextLog = Time.time + 3f;
                    Debug.Log($"[ShotDirector] tour view {view + 1} draws {draws.LastValue} batches {batches.LastValue} setpass {setpass.LastValue} tris {trisRec.LastValue} frame {Time.smoothDeltaTime * 1000f:0} ms (software renderer here, not a phone number)");
                    Debug.Log($"[ShotDirector] tour view {view + 1} drawn once (before shadow and depth passes): {Breakdown()}");
                }
                yield return null;
            }
        }

        IEnumerator Close(PlayerMotor p, MissionRunner job)
        {
            var cam = Camera.main;
            var brain = cam.GetComponent<Unity.Cinemachine.CinemachineBrain>();
            Vector3 Block(int id) { foreach (var m in FindObjectsByType<StreetEmpire.City.BlockMarker>(FindObjectsSortMode.None)) if (m.blockId == id) return m.transform.position; return Vector3.zero; }
            var b10 = Block(10);
            Transform Prop(string model, Vector3 near)
            {
                Transform best = null; float bd = float.MaxValue;
                foreach (var m in FindObjectsByType<StreetEmpire.City.PropMarker>(FindObjectsSortMode.None))
                    if (m.model == model) { float d = (m.transform.position - near).sqrMagnitude; if (d < bd) { bd = d; best = m.transform; } }
                return best;
            }
            (Vector3 pos, Vector3 at) Facade(string model, float back, float side, float h)
            {
                StreetEmpire.City.BuildingMarker best = null; float bd = float.MaxValue;
                foreach (var m in FindObjectsByType<StreetEmpire.City.BuildingMarker>(FindObjectsSortMode.None))
                    if (m.model != null && m.model.StartsWith(model)) { float d = (m.transform.position - b10).sqrMagnitude; if (d < bd) { bd = d; best = m; } }
                if (best == null) return (b10 + new Vector3(0, 30, -30), b10);
                var c = best.GetComponent<BoxCollider>(); var bb = c ? c.bounds : new Bounds(best.transform.position, Vector3.one * 10);
                var o = bb.center - Block(best.blockId); o.y = 0;
                var n = Mathf.Abs(o.x) > Mathf.Abs(o.z) ? new Vector3(Mathf.Sign(o.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(o.z));
                var t = Vector3.Cross(Vector3.up, n);
                float ext = Mathf.Abs(Vector3.Dot(bb.extents, n));
                var face = bb.center + n * ext; face.y = bb.min.y;
                return (face + n * back + t * side + Vector3.up * 1.7f, face + Vector3.up * h);
            }
            int view = 0; int shown = -1;
            while (true)
            {
                var kb = UnityEngine.InputSystem.Keyboard.current;
                if (kb != null)
                {
                    var keys = new[] { kb.digit1Key, kb.digit2Key, kb.digit3Key, kb.digit4Key, kb.digit5Key, kb.digit6Key, kb.digit7Key, kb.digit8Key, kb.digit9Key, kb.digit0Key };
                    for (int i = 0; i < keys.Length; i++) if (keys[i].isPressed) view = i;
                }
                if (view != shown)
                {
                    shown = view; GameClock.FrozenHour = view == 9 ? 21f : GameClock.StartHour;
                    bool game = view == 6;   // the marker is seen through the game camera
                    if (brain) brain.enabled = game;
                    var giver = job.giver;
                    if (view == 4 || view == 5 || view == 6)
                    {
                        if (view == 6) p.Teleport(giver.position + giver.forward * 18f + giver.right * 4f, giver.eulerAngles.y + 180f);
                        else if (view == 5) p.Teleport(giver.position + giver.forward * 0.9f, giver.eulerAngles.y + 180f);   // pushed out by his body
                        else p.Teleport(b10 + new Vector3(28f, 0.4f, -24f), 0f);
                    }
                    Debug.Log($"[ShotDirector] close view {(view + 1) % 10}");
                }
                (Vector3 pos, Vector3 at) v = (cam.transform.position, cam.transform.position + cam.transform.forward);
                switch (view)
                {
                    case 0: { var palm = Prop("palm-short", b10 + new Vector3(0, 0, -27f)); var a = palm ? palm.position : b10; v = (a + new Vector3(3.5f, 4.6f, -3.5f), a + new Vector3(0, 7.2f, 0)); break; }
                    case 1: v = Facade("store-barber", 6.5f, 1.5f, 2.6f); break;
                    case 2: v = Facade("house-02", 8f, 2f, 2.4f); break;   // v74: house-01 is not shipped
                    case 3: v = Facade("apt-02", 9f, 2.5f, 5f); break;
                    case 4: { var t = p.transform; v = (t.position + t.forward * 1.7f + t.right * 0.4f + Vector3.up * 1.35f, t.position + Vector3.up * 1.15f); break; }
                    case 5: { var g = job.giver; v = (g.position + g.forward * 0.6f + g.right * 3.2f + Vector3.up * 1.5f, g.position + g.forward * 0.6f + Vector3.up * 1.1f); break; }
                    case 6: break;
                    case 7: { var c = Prop("grass-clump", b10 + new Vector3(0, 0, -27f)); var a = c ? c.position : b10; v = (a + new Vector3(2.6f, 1.3f, -2.6f), a + new Vector3(0, 0.15f, 0)); break; }
                    case 8: { var f = Prop("wood-fence", b10 + new Vector3(0, 0, -27f)); var a = f ? f.position : b10; var fw = f ? f.forward : Vector3.forward; v = (a + fw * 2.6f + (f ? f.right : Vector3.right) * 0.8f + Vector3.up * 1.4f, a + Vector3.up * 0.9f); break; }
                    case 9: v = Facade("apt-02", 14f, 4f, 5f); break;
                }
                if (view != 6) { cam.transform.position = v.pos; cam.transform.LookAt(v.at); }
                yield return null;
            }
        }

        /// <summary>Lands a hit on the nearest standing mugger every 0.8 s (alternating light and heavy, never the
        /// knockout until the last), turning the player to face him, so every fight effect shows for the capture.</summary>
        IEnumerator Fight(PlayerMotor p)
        {
            float wait = 0; while (Brawler.All.Count == 0 && wait < 30f) { wait += Time.deltaTime; yield return null; }
            int n = 0;
            while (true)
            {
                yield return new WaitForSeconds(0.8f);
                Brawler best = null; float bd = float.MaxValue;
                foreach (var b in Brawler.All)
                {
                    if (b == null) continue; var h = b.GetComponent<Health>(); if (h == null || h.Down) continue;
                    float d = (b.transform.position - p.transform.position).sqrMagnitude; if (d < bd) { bd = d; best = b; }
                }
                if (best == null) continue;
                var to = best.transform.position - p.transform.position; to.y = 0;
                if (to.sqrMagnitude > 0.01f) p.transform.rotation = Quaternion.LookRotation(to);
                var hp = best.GetComponent<Health>();
                float dmg = n++ % 2 == 0 ? 9f : 16f; if (hp.hp - dmg <= 0 && Brawler.All.Count > 1 && n < 12) dmg = Mathf.Max(1f, hp.hp - 5f);
                hp.Damage(dmg, p.gameObject);
                Debug.Log($"[ShotDirector] fight hit {dmg} on {best.name} hp {hp.hp}");
            }
        }

        IEnumerator Close2(PlayerMotor p, MissionRunner job)
        {
            var cam = Camera.main;
            var brain = cam.GetComponent<Unity.Cinemachine.CinemachineBrain>();
            Vector3 Block(int id) { foreach (var m in FindObjectsByType<StreetEmpire.City.BlockMarker>(FindObjectsSortMode.None)) if (m.blockId == id) return m.transform.position; return Vector3.zero; }
            var b10 = Block(10); var b0 = Block(0); var b20 = Block(20);
            Transform Prop(string model, Vector3 near)
            {
                Transform best = null; float bd = float.MaxValue;
                foreach (var m in FindObjectsByType<StreetEmpire.City.PropMarker>(FindObjectsSortMode.None))
                    if (m.model == model) { float d = (m.transform.position - near).sqrMagnitude; if (d < bd) { bd = d; best = m.transform; } }
                return best;
            }
            var arm = FindFirstObjectByType<ArmGuards>();
            int view = 0; int shown = -1;
            while (true)
            {
                var kb = UnityEngine.InputSystem.Keyboard.current;
                if (kb != null)
                {
                    var keys = new[] { kb.digit1Key, kb.digit2Key, kb.digit3Key, kb.digit4Key, kb.digit5Key, kb.digit6Key };
                    for (int i = 0; i < keys.Length; i++) if (keys[i].isPressed) view = i;
                }
                if (view != shown)
                {
                    shown = view; GameClock.FrozenHour = view == 3 || view == 4 ? 21f : GameClock.StartHour;
                    bool game = view <= 2;
                    if (brain) brain.enabled = game;
                    var g = job.giver;
                    if (view == 0) p.Teleport(g.position + g.forward * 2.2f + g.right * 0.6f, g.eulerAngles.y + 180f);
                    else if (view == 1) p.Teleport(b10 + new Vector3(28f, 0.4f, -24f), 0f);
                    else if (view == 2 && arm != null && arm.ownedBlocks.Length > 0) p.Teleport(arm.ownedBlocks[0] + new Vector3(arm.blockHalf - 4f, 0.4f, 0f), -90f);
                    Debug.Log($"[ShotDirector] close2 view {view + 1}" + (arm != null ? $" arm prompt {arm.Showing}" : ""));
                }
                if (view >= 3)
                {
                    (Vector3 pos, Vector3 at) v;
                    if (view == 3) { var l = Prop("street-lamp-1", b10 + new Vector3(0, 0, -27f)); var a = l ? l.position : b10; v = (a + new Vector3(7f, 7f, -7f), a + new Vector3(0, 0.2f, 0)); }
                    else if (view == 4) v = (b10 + new Vector3(28f, 1.7f, -24f), b10 + new Vector3(27f, 1.5f, 30f));
                    else { var c = (b0 + b20) / 2; v = (c + new Vector3(60f, 38f, -110f), c + new Vector3(-40f, 0f, 120f)); cam.farClipPlane = 800f; }
                    cam.transform.position = v.pos; cam.transform.LookAt(v.at);
                }
                yield return null;
            }
        }

        IEnumerator V75(PlayerMotor p)
        {
            var cam = Camera.main;
            var brain = cam.GetComponent<Unity.Cinemachine.CinemachineBrain>();
            var rig = FindFirstObjectByType<StreetEmpire.Player.CameraRig>();
            Vector3 Block(int id) { foreach (var m in FindObjectsByType<StreetEmpire.City.BlockMarker>(FindObjectsSortMode.None)) if (m.blockId == id) return m.transform.position; return Vector3.zero; }
            var b10 = Block(10); var b0 = Block(0); var b20 = Block(20);
            Transform Prop(string model, Vector3 near)
            {
                Transform best = null; float bd = float.MaxValue;
                foreach (var m in FindObjectsByType<StreetEmpire.City.PropMarker>(FindObjectsSortMode.None))
                    if (m.model == model) { float d = (m.transform.position - near).sqrMagnitude; if (d < bd) { bd = d; best = m.transform; } }
                return best;
            }
            // the street front of one building of the model: its foot, outward normal, tangent and height. The front is
            // the holder's forward or back, whichever points away from its block; of every copy of the model, the one
            // with the fewest palms, poles and lamps between the camera spot (back m out) and the wall
            var blockers = new System.Collections.Generic.List<Vector3>();
            foreach (var m in FindObjectsByType<StreetEmpire.City.PropMarker>(FindObjectsSortMode.None))
                if ((m.model != null && (m.model.StartsWith("palm") || m.model.StartsWith("tree") || m.model.Contains("pole") || m.model.Contains("lamp") || m.model.Contains("signal"))) || m.kind == "tree" || m.kind == "streetlight" || m.kind == "traffic signal") blockers.Add(m.transform.position);
            // v75g: and any other tall thin thing with a renderer (trunks, poles and posts not tagged as props)
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                var bb = r.bounds; if (bb.size.y < 3f || Mathf.Max(bb.size.x, bb.size.z) > 1.2f) continue;
                var n = r.name.ToLowerInvariant(); if (n.Contains("palm") || n.Contains("tree") || n.Contains("trunk") || n.Contains("pole") || n.Contains("post") || n.Contains("lamp")) blockers.Add(new Vector3(bb.center.x, 0f, bb.center.z));
            }
            (Vector3 face, Vector3 n, Vector3 t, float h) Face(string model, float back = 9f)
            {
                (Vector3, Vector3, Vector3, float) best = (b10, Vector3.back, Vector3.right, 8f); float bestScore = float.MaxValue;
                foreach (var m in FindObjectsByType<StreetEmpire.City.BuildingMarker>(FindObjectsSortMode.None))
                {
                    if (m.model == null || !m.model.StartsWith(model)) continue;
                    var c = m.GetComponent<BoxCollider>(); var bb = c ? c.bounds : new Bounds(m.transform.position, Vector3.one * 10);
                    var o = bb.center - Block(m.blockId); o.y = 0;
                    var n = m.transform.forward; n.y = 0; n.Normalize(); if (Vector3.Dot(n, o) < 0) n = -n;
                    var face = bb.center + n * Mathf.Abs(Vector3.Dot(bb.extents, new Vector3(Mathf.Abs(n.x), 0, Mathf.Abs(n.z)))); face.y = bb.min.y;
                    var cam0 = face + n * back; float score = 0;
                    foreach (var q in blockers)
                    {
                        var qq = q; qq.y = face.y; var seg = face - cam0; float u = Mathf.Clamp01(Vector3.Dot(qq - cam0, seg) / seg.sqrMagnitude);
                        if ((cam0 + seg * u - qq).magnitude < 1.6f) score += 1f;
                    }
                    score += (bb.center - b10).magnitude * 0.002f;
                    if (score < bestScore) { bestScore = score; best = (face, n, Vector3.Cross(Vector3.up, n), bb.size.y); }
                }
                return best;
            }
            // v75: every street view is the game's own follow camera behind the player (no free debug camera), so
            // the player is in each one; the orbit is turned to look where the view needs. Only the palm close up (7)
            // and the high district edge view (8) are free cameras.
            // v75c (Matthew's second notes), on the numpad: 14 07:20 street, 15 09:36 skyline, 16 08:23 signal close,
            // 17 02:08 lamp pool (the shot 3 lamp), 18 05:55 street wide, 19 05:55 pawn shop sidewalk, 20 the EMPIRE
            // graffiti house, 21 a parked sedan close up. v75d (Matthew's v2 files): 22 the pawn shop by day, 23 the
            // apartment by day, 24 the white house at 22:00 (Numpad9, Numpad0, NumpadPeriod). v75e: 25 the white
            // house and its sedan at 19:24 (Matthew's phone dusk), 26 a pedestrian close up (NumpadMultiply, NumpadPlus)
            float[] hours = { 14f, 19f, 22f, 22f, 22f, 14f, 14f, 14f, 14f, 14f, 22f, 14f, 22f, 7.333f, 9.6f, 8.383f, 2.133f, 5.917f, 5.917f, 14f, 14f, 14f, 14f, 22f, 19.4f, 14f, 14f,
                14f, 22f, 14f, 22f, 14f, 22f, 14f,
                14f, 22f, 14f, 22f, 14f, 22f,
                14f, 22f, 14f, 22f, 14f, 22f, 14f, 22f, 14f, 22f, 14f };   // v75n: views 40 to 47 the white house front, left, back and right, by day and at 22:00   // v75i: views 34 to 39 the two story, barber and white house from about 75 m, by day and at 22:00   // v75h: views 27 to 32 Matthew's v3 files by day and at 22:00, 33 the white house front wall close
            int view = 0; int shown = -1;
            (Vector3 pos, Vector3 at) farV = (Vector3.zero, Vector3.forward);   // v75i: the far views
            var hidden = new System.Collections.Generic.List<Renderer>();   // v75n: neighbors hidden for the white house side and back views
            // v75c: draw calls per view, a second and a half after each switch
            var draws = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Draw Calls Count");
            var batches = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Batches Count");
            var setpass = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "SetPass Calls Count");
            float drawLog = float.MaxValue;
            void Game(Vector3 at, Vector3 look, float pitch, float radius)
            {
                look.y = 0; float yaw = Quaternion.LookRotation(look.normalized).eulerAngles.y;
                at.y = 0.4f; p.Teleport(at, yaw);
                if (brain) brain.enabled = true;
                if (rig) { rig.radius = radius; rig.orbit.Radius = radius; rig.orbit.HorizontalAxis.Value = Mathf.DeltaAngle(0f, yaw); rig.orbit.VerticalAxis.Value = pitch; }
            }
            StreetEmpire.Game.Ped hoodie = null;
            StreetEmpire.Game.Ped HoodiePed()
            {
                if (hoodie != null) return hoodie;
                float bd = float.MaxValue; StreetEmpire.Game.Ped any = null; float ad = float.MaxValue;
                foreach (var q in FindObjectsByType<StreetEmpire.Game.Ped>(FindObjectsSortMode.None))
                {
                    float d = (q.transform.position - b10).sqrMagnitude;
                    bool gray = false; foreach (var r in q.GetComponentsInChildren<SkinnedMeshRenderer>()) if (r.sharedMaterial && r.sharedMaterial.name.Contains("ped-m-1")) gray = true;
                    if (gray && d < bd) { bd = d; hoodie = q; }
                    if (d < ad) { ad = d; any = q; }
                }
                if (hoodie == null) { Debug.Log("[ShotDirector] no ped-m-1 found, the nearest pedestrian instead"); hoodie = any; }
                return hoodie;
            }
            Vector3 PoleOf(Transform signal) { var c = signal.Find("Pole collider"); return c ? c.position : signal.position; }
            while (true)
            {
                var kb = UnityEngine.InputSystem.Keyboard.current;
                if (kb != null)
                {
                    var keys = new[] { kb.digit1Key, kb.digit2Key, kb.digit3Key, kb.digit4Key, kb.digit5Key, kb.digit6Key, kb.digit7Key, kb.digit8Key, kb.digit9Key, kb.digit0Key, kb.minusKey, kb.equalsKey, kb.backspaceKey,
                        kb.numpad1Key, kb.numpad2Key, kb.numpad3Key, kb.numpad4Key, kb.numpad5Key, kb.numpad6Key, kb.numpad7Key, kb.numpad8Key, kb.numpad9Key, kb.numpad0Key, kb.numpadPeriodKey, kb.numpadMultiplyKey, kb.numpadPlusKey, kb.numpadMinusKey,
                        kb.leftBracketKey, kb.rightBracketKey, kb.semicolonKey, kb.quoteKey, kb.commaKey, kb.periodKey, kb.slashKey,
                        kb.backquoteKey, kb.insertKey, kb.homeKey, kb.pageUpKey, kb.deleteKey, kb.endKey,
                        kb.zKey, kb.xKey, kb.cKey, kb.vKey, kb.bKey, kb.nKey, kb.mKey, kb.kKey, kb.lKey, kb.oKey, kb.pKey };   // v75o: L O P wide and far   // v75n: Z X C V B N M K the white house on all four sides   // v75i: ` Insert Home PageUp Delete End   // v75h: [ ] ; ' , . /
                    for (int i = 0; i < keys.Length; i++) if (keys[i].isPressed) view = i;
                }
                bool free = view == 6 || view == 7 || view == 25 || view == 26 || view >= 34;   // v75e: 26, the pedestrian close up, is a free camera that follows them
                if (view != shown)
                {
                    shown = view; GameClock.FrozenHour = hours[view]; drawLog = Time.time + 1.5f;
                    // v75g: the pedestrian close ups (26, 27) show only the gray tee man: the other pedestrians are hidden
                    {
                        bool solo = view == 25 || view == 26; var keep = solo ? HoodiePed() : null;
                        foreach (var q in FindObjectsByType<StreetEmpire.Game.Ped>(FindObjectsSortMode.None))
                            foreach (var r in q.GetComponentsInChildren<Renderer>(true)) r.enabled = !solo || q == keep;
                    }
                    foreach (var r in hidden) if (r) r.enabled = true; hidden.Clear();
                    if (brain) brain.enabled = !free;
                    switch (view)
                    {
                        case 0: case 1: case 8: case 13: Game(b10 + new Vector3(28f, 0f, -20f), Vector3.forward, 8f, 5.2f); break;
                        // v75c: the 22:00 street wide (Backspace): the same street as 1 and 2, the camera higher and
                        // farther back so the run of lamp pools down the road is in frame
                        case 12: case 17: Game(b10 + new Vector3(28f, 0f, -24f), Vector3.forward, 14f, 8f); break;
                        // the skyline past the freeway wall by day: low pitch toward the horizon
                        case 14: Game(b10 + new Vector3(28f, 0f, -20f), Vector3.forward, 3f, 5.2f); break;
                        case 18: { var f = Face("store-pawn", 7f); Game(f.face + f.n * 4.6f + f.t * 1.5f, -f.n, 22f, 6f); break; }
                        case 19:
                        {
                            StreetEmpire.City.BuildingMarker g = null;
                            foreach (var m in FindObjectsByType<StreetEmpire.City.BuildingMarker>(FindObjectsSortMode.None)) if (m.graffiti == 3 && (g == null || (m.graffitiAt - b10).sqrMagnitude < (g.graffitiAt - b10).sqrMagnitude)) g = m;
                            if (g == null) foreach (var m in FindObjectsByType<StreetEmpire.City.BuildingMarker>(FindObjectsSortMode.None)) if (m.graffiti >= 0) { g = m; break; }
                            if (g != null) { var at = g.graffitiAt; at.y = 0; Game(at + g.graffitiNormal * 4.2f, -g.graffitiNormal, 6f, 5.5f); Debug.Log($"[ShotDirector] v75 view 20 graffiti {g.graffiti} on {g.model} at {g.graffitiAt}"); }
                            else Debug.Log("[ShotDirector] v75 view 20: no graffiti placed");
                            break;
                        }
                        case 25: case 26:
                        {
                            // v75f: the gray hoodie pedestrian (ped-m-1), front (26) and side (27); the player is
                            // put 6 m ahead and to the side, out of frame, and the free camera follows them
                            var pd = HoodiePed(); 
                            if (pd != null) { var fw = pd.transform.forward; fw.y = 0; fw.Normalize(); Game(pd.transform.position + fw * 6f + Vector3.Cross(Vector3.up, fw) * 3f, -fw, 4f, 2.4f); Debug.Log($"[ShotDirector] v75 view {view + 1} pedestrian {pd.name} at {pd.transform.position}"); }
                            if (brain) brain.enabled = false;   // Game() switches the follow camera back on
                            break;
                        }
                        case 20:
                        {
                            Transform car = null; float cd = float.MaxValue;
                            foreach (var m in FindObjectsByType<StreetEmpire.City.PropMarker>(FindObjectsSortMode.None))
                                if (m.kind == "parked car" && m.model == "sedan") { float d = (m.transform.position - b10).sqrMagnitude; if (d < cd) { cd = d; car = m.transform; } }
                            if (car != null) { var side = car.right; side.y = 0; side.Normalize(); Game(car.position + side * 3.2f + car.forward * 0.8f, -side, 12f, 4.6f); Debug.Log($"[ShotDirector] v75 view 21 sedan at {car.position}"); }
                            break;
                        }
                        case 2: case 16:
                        {
                            // v75b: the lamp on this apartment's own curb (in front of the wall, beside it), the player
                            // just inside it toward the middle of the wall, the game camera behind them over the street:
                            // lamp, pool, player and the apartment all in frame
                            var f = Face("apt-01", 12f); Vector3 lp = f.face + f.n * 7f + f.t * 6f; float bl = float.MaxValue;
                            foreach (var m in FindObjectsByType<StreetEmpire.City.PropMarker>(FindObjectsSortMode.None))
                            {
                                if (m.model != "street-lamp-1") continue;
                                var o = m.transform.position - f.face; float ahead = Vector3.Dot(o, f.n), side = Vector3.Dot(o, f.t);
                                // v75c: looser (v75b's 3 to 13 m out and 14 m along found none): any lamp in front of
                                // the wall out to the far curb and up to 30 m along it, the nearest along the wall wins
                                if (ahead < 0.5f || ahead > 18f || Mathf.Abs(side) > 30f) continue;
                                if (Mathf.Abs(side) < bl) { bl = Mathf.Abs(side); lp = m.transform.position; }
                            }
                            float sd = Mathf.Sign(Vector3.Dot(lp - f.face, f.t)); if (sd == 0) sd = 1;
                            var spot = lp - f.n * 1.4f - f.t * sd * 3f;
                            Debug.Log($"[ShotDirector] v75 view 3 lamp at {lp}, {bl:0.0} m along the wall");
                            var aim = Vector3.Lerp(f.face, new Vector3(lp.x, f.face.y, lp.z), bl > 8f ? 0.4f : 0f) + Vector3.up * 3f;
                            Game(spot, aim - spot, 16f, bl > 8f ? 8.5f : 7f); break;
                        }
                        case 3: case 21:
                        {
                            // v75e: slide along the front to the spot where no pole, lamp, palm or signal stands
                            // between the camera (about 9 m out) and the sign, then frame the shop from there
                            var f = Face("store-pawn", 7f); float bestS = 0.6f, bestClear = -1f;
                            for (float sl = -4f; sl <= 4.01f; sl += 0.5f)
                            {
                                var camAt = f.face + f.n * 9.2f + f.t * sl; var sign = f.face; float clear = 99f;
                                foreach (var q in blockers)
                                {
                                    var qq = q; qq.y = 0; var a = camAt; a.y = 0; var b = sign; b.y = 0; var seg = b - a;
                                    float u = Mathf.Clamp01(Vector3.Dot(qq - a, seg) / seg.sqrMagnitude);
                                    clear = Mathf.Min(clear, (a + seg * u - qq).magnitude);
                                }
                                clear -= Mathf.Abs(sl) * 0.05f;
                                if (clear > bestClear) { bestClear = clear; bestS = sl; }
                            }
                            Debug.Log($"[ShotDirector] v75 pawn view slide {bestS:0.0} m, clear {bestClear:0.0} m");
                            Game(f.face + f.n * 4.2f + f.t * bestS, -f.n, 6f, 5f); break;
                        }
                        // v75e: the whole apartment with its roof: from farther out, a lower and longer camera
                        case 4: case 22:
                        {
                            // v75g: the apartment by hand, straight across the street, 19 m out and 3.5 m to one side.
                            // There is no clear spot: a curb palm stands 3.5 m in front of the middle of the facade (the
                            // v75g grid search over every apartment found its only clear view at a corner, close and
                            // steep, with the signal mast in front). From here that trunk falls on the stair bay.
                            var f = Face("apt-01", 16f);
                            Game(f.face + f.n * (19f - 8.5f) - f.t * 3.5f, -f.n, 5f, 8.5f); break;
                        }
                        case 5: case 23: case 24: { var f = Face("house-01", 9f); Game(f.face + f.n * 4.5f + f.t * 1.2f, -f.n, 8f, 5f); break; }
                        // v75b: the liquor store sign at 22:00, and the mixed use block (the v74 black tower) by day
                        case 10: { var f = Face("store-liquor", 8f); Game(f.face + f.n * 6f - f.t * 2.5f, -f.n + f.t * 0.25f, 10f, 5.5f); break; }   // v75c: off the utility pole
                        // v75h: Matthew's v3 files ([ ] ; ' , .): the two story house, the mixed use apartment and the barbershop,
                        // whole front in frame, by day and at 22:00; / the white house's front wall left part up close
                        case 27: case 28: { var f = Face("house-02", 14f); Game(f.face + f.n * 6.5f, -f.n, 7f, 7.5f); break; }
                        case 29: case 30: { var f = Face("apt-mixed-use", 18f); Game(f.face + f.n * 9.5f, -f.n, 5f, 8.5f); break; }
                        case 31: case 32: { var f = Face("store-barber", 11f); Game(f.face + f.n * 4.5f, -f.n, 6f, 6.5f); break; }
                        // v75i: the same three from about 50 m (no LODs any more: the finished mesh at every distance)
                        // (free cameras 45 m out in front and 20 m up, over the buildings across the street, about 50 m away)
                        // v75n: the white house (house-01-bungalow, the same one as views 6 and 24) from its front, left, back
                        // and right, free cameras 7 m off each wall at 2.6 m, aimed at the wall's middle. For the left, back
                        // and right views the other buildings and props within 16 m are hidden (they stand in the way).
                        // v75n: the white house from its front, left, back and right (views 41 to 48), free cameras 7 m off each
                        // wall at 2.6 m, aimed at the wall's middle. v75o: which house comes from house=NAME in the URL
                        // (default house-01); anything standing between the camera and that wall is hidden for the shot.
                        // v75o: L and O a wide street view of that house among its neighbors (14:00, 22:00), P the same
                        // house from about 120 m (14:00)
                        case 40: case 41: case 42: case 43: case 44: case 45: case 46: case 47: case 48: case 49: case 50:
                        {
                            string hu = Application.absoluteURL ?? ""; int hq = hu.IndexOf("house="); string hn = hq >= 0 ? hu.Substring(hq + 6).Split('&')[0] : "house-01";
                            var f = Face(hn, 9f); StreetEmpire.City.BuildingMarker hm = null; float hd = float.MaxValue;
                            foreach (var m in FindObjectsByType<StreetEmpire.City.BuildingMarker>(FindObjectsSortMode.None))
                            {
                                if (m.model == null || !m.model.StartsWith(hn)) continue;
                                var c0 = m.GetComponent<BoxCollider>(); var b0b = c0 ? c0.bounds : new Bounds(m.transform.position, Vector3.one * 10);
                                float d = (new Vector3(b0b.center.x, 0, b0b.center.z) - new Vector3(f.face.x, 0, f.face.z)).sqrMagnitude; if (d < hd) { hd = d; hm = m; }
                            }
                            var hc = hm ? hm.GetComponent<BoxCollider>() : null; var bb = hc ? hc.bounds : new Bounds(f.face - f.n * 4f + Vector3.up * 2f, new Vector3(8f, 4f, 8f));
                            var mid = new Vector3(bb.center.x, bb.min.y + 1.9f, bb.center.z);
                            if (view >= 48)
                            {
                                if (view == 50) farV = (mid + f.n * 110f + f.t * 30f + Vector3.up * 40f, mid);
                                else farV = (mid + f.n * 24f + f.t * 14f + Vector3.up * 9f, mid - f.t * 10f);
                                cam.farClipPlane = 800f;
                                Debug.Log($"[ShotDirector] v75o {hn} wide/far view {view + 1} model {(hm ? hm.model : "none")} at {bb.center}");
                                break;
                            }
                            int side = (view - 40) / 2; var dir = side == 0 ? f.n : side == 1 ? -f.t : side == 2 ? -f.n : f.t;
                            float ext = Mathf.Abs(Vector3.Dot(bb.extents, new Vector3(Mathf.Abs(dir.x), 0, Mathf.Abs(dir.z))));
                            float wid = Mathf.Abs(Vector3.Dot(bb.extents, new Vector3(Mathf.Abs(dir.z), 0, Mathf.Abs(dir.x))));
                            var camPos = mid + dir * (ext + 7f) + Vector3.up * 0.7f;
                            farV = (camPos, mid);
                            var across = Vector3.Cross(Vector3.up, dir);
                            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                            {
                                if (!r.enabled || (hm != null && r.transform.IsChildOf(hm.transform))) continue;
                                var rb = r.bounds; if (rb.size.x > 30f || rb.size.z > 30f || rb.max.y < 0.5f) continue;   // ground, roads, curbs
                                bool block = false;
                                for (int gx = -2; gx <= 2 && !block; gx++) for (int gy = 0; gy <= 2 && !block; gy++)
                                {
                                    var tgt = bb.center + dir * ext + across * (wid * 0.95f * gx / 2f); tgt.y = bb.min.y + 0.4f + (bb.size.y - 0.6f) * gy / 2f;
                                    var ray = new Ray(camPos, tgt - camPos); float dist = (tgt - camPos).magnitude;
                                    if (rb.IntersectRay(ray, out float hit) && hit < dist - 0.4f) block = true;
                                }
                                if (block) { r.enabled = false; hidden.Add(r); }
                            }
                            Debug.Log($"[ShotDirector] v75o {hn} view {view + 1} side {side} model {(hm ? hm.model : "none")} at {bb.center}, size {bb.size}, hid {hidden.Count}");
                            break;
                        }
                        case 34: case 35: case 36: case 37: case 38: case 39:
                        {
                            var f = Face(view < 36 ? "house-02" : view < 38 ? "store-barber" : "house-01", 12f);
                            var mid = f.face - f.n * 3f + Vector3.up * (f.h * 0.45f);
                            farV = (f.face + f.n * 45f + Vector3.up * 20f, mid); break;
                        }
                        case 33: { var f = Face("house-01", 9f); Game(f.face + f.n * 2.2f + f.t * 2.4f, -f.n, 3f, 3.2f); break; }
                        case 11: { var f = Face("apt-mixed-use", 12f); Game(f.face + f.n * 8f + f.t * 2f, -f.n, 14f, 6.5f); break; }
                        case 9: case 15:
                        {
                            // the signal crossing at the south east corner of block 10: standing on the crosswalk
                            // looking at one corner, its pole on the sidewalk and its arm over the lanes
                            var x = b10 + new Vector3(29f, 0, -29f); Transform sig = null; float bd = float.MaxValue;
                            foreach (var m in FindObjectsByType<StreetEmpire.City.PropMarker>(FindObjectsSortMode.None))
                                if (m.kind == "traffic signal") { float d = (PoleOf(m.transform) - (b10 + new Vector3(21.75f, 0, -20.5f))).sqrMagnitude; if (d < bd) { bd = d; sig = m.transform; } }
                            var pole = sig ? PoleOf(sig) : x; pole.y = 0;
                            var from = x + (x - pole).normalized * 2f;
                            if (view == 15) { from = pole + (from - pole).normalized * 8f; Game(from, pole - from, 0f, 4f); }   // v75c: closer and level, the heads in the upper frame
                            else Game(from, pole - from, 10f, 6f);
                            Debug.Log($"[ShotDirector] v75 signal pole at {pole} (crossing {x})"); break;
                        }
                    }
                    var ll = FindFirstObjectByType<StreetEmpire.City.LampLights>(); int on = 0; if (ll) foreach (var l in ll.lights) if (l && l.enabled) on++;
                    var sun = RenderSettings.sun;
                    Debug.Log($"[ShotDirector] v75 view {view + 1} at {hours[view]}, lamp lights on {on}, sun {(sun && sun.enabled ? sun.intensity.ToString("0.00") : "off")}");
                }
                if (Time.time > drawLog) { drawLog = float.MaxValue; Debug.Log($"[ShotDirector] v75 view {view + 1} draws {draws.LastValue} batches {batches.LastValue} setpass {setpass.LastValue}"); }
                if (free)
                {
                    (Vector3 pos, Vector3 at) v;
                    if (view == 25 || view == 26)
                    {
                        var pd = HoodiePed();
                        var a = pd ? pd.transform.position : b10; var fw = pd ? pd.transform.forward : Vector3.forward; fw.y = 0; fw.Normalize();
                        var side = Vector3.Cross(Vector3.up, fw);
                        var off = view == 25 ? fw * 2.3f + side * 0.3f : side * 2.3f + fw * 0.2f;
                        v = (a + off + Vector3.up * 1.3f, a + Vector3.up * 1.05f);
                    }
                    else if (view >= 34) v = farV;
                    else if (view == 6) { var palm = Prop("palm-short", b10 + new Vector3(0, 0, -27f)); var a = palm ? palm.position : b10; v = (a + new Vector3(3.5f, 4.6f, -3.5f), a + new Vector3(0, 7.2f, 0)); }
                    else { var c = (b0 + b20) / 2; v = (c + new Vector3(60f, 38f, -110f), c + new Vector3(-40f, 0f, 120f)); cam.farClipPlane = 800f; }
                    cam.transform.position = v.pos; cam.transform.LookAt(v.at);
                }
                yield return null;
            }
        }

        IEnumerator V74(PlayerMotor p)
        {
            var cam = Camera.main;
            var brain = cam.GetComponent<Unity.Cinemachine.CinemachineBrain>(); if (brain) brain.enabled = false;
            Vector3 Block(int id) { foreach (var m in FindObjectsByType<StreetEmpire.City.BlockMarker>(FindObjectsSortMode.None)) if (m.blockId == id) return m.transform.position; return Vector3.zero; }
            var b10 = Block(10); var b0 = Block(0); var b20 = Block(20);
            Transform Prop(string model, Vector3 near)
            {
                Transform best = null; float bd = float.MaxValue;
                foreach (var m in FindObjectsByType<StreetEmpire.City.PropMarker>(FindObjectsSortMode.None))
                    if (m.model == model) { float d = (m.transform.position - near).sqrMagnitude; if (d < bd) { bd = d; best = m.transform; } }
                return best;
            }
            // the street front of one building of the model: its foot, outward normal, tangent and height. The front is
            // the holder's forward or back, whichever points away from its block; of every copy of the model, the one
            // with the fewest palms, poles and lamps between the camera spot (back m out) and the wall
            var blockers = new System.Collections.Generic.List<Vector3>();
            foreach (var m in FindObjectsByType<StreetEmpire.City.PropMarker>(FindObjectsSortMode.None))
                if (m.model != null && (m.model.StartsWith("palm") || m.model.StartsWith("tree") || m.model.Contains("pole") || m.model.Contains("lamp") || m.model.Contains("signal"))) blockers.Add(m.transform.position);
            (Vector3 face, Vector3 n, Vector3 t, float h) Face(string model, float back = 9f)
            {
                (Vector3, Vector3, Vector3, float) best = (b10, Vector3.back, Vector3.right, 8f); float bestScore = float.MaxValue;
                foreach (var m in FindObjectsByType<StreetEmpire.City.BuildingMarker>(FindObjectsSortMode.None))
                {
                    if (m.model == null || !m.model.StartsWith(model)) continue;
                    var c = m.GetComponent<BoxCollider>(); var bb = c ? c.bounds : new Bounds(m.transform.position, Vector3.one * 10);
                    var o = bb.center - Block(m.blockId); o.y = 0;
                    var n = m.transform.forward; n.y = 0; n.Normalize(); if (Vector3.Dot(n, o) < 0) n = -n;
                    var face = bb.center + n * Mathf.Abs(Vector3.Dot(bb.extents, new Vector3(Mathf.Abs(n.x), 0, Mathf.Abs(n.z)))); face.y = bb.min.y;
                    var cam0 = face + n * back; float score = 0;
                    foreach (var q in blockers)
                    {
                        var qq = q; qq.y = face.y; var seg = face - cam0; float u = Mathf.Clamp01(Vector3.Dot(qq - cam0, seg) / seg.sqrMagnitude);
                        if ((cam0 + seg * u - qq).magnitude < 1.6f) score += 1f;
                    }
                    score += (bb.center - b10).magnitude * 0.002f;
                    if (score < bestScore) { bestScore = score; best = (face, n, Vector3.Cross(Vector3.up, n), bb.size.y); }
                }
                return best;
            }
            float[] hours = { 14f, 19f, 22f, 22f, 22f, 14f, 14f, 14f, 14f };
            int view = 0; int shown = -1;
            p.Teleport(b10 + new Vector3(28f, 0.4f, -20f), 0f);
            while (true)
            {
                var kb = UnityEngine.InputSystem.Keyboard.current;
                if (kb != null)
                {
                    var keys = new[] { kb.digit1Key, kb.digit2Key, kb.digit3Key, kb.digit4Key, kb.digit5Key, kb.digit6Key, kb.digit7Key, kb.digit8Key, kb.digit9Key };
                    for (int i = 0; i < keys.Length; i++) if (keys[i].isPressed) view = i;
                }
                if (view != shown)
                {
                    shown = view; GameClock.FrozenHour = hours[view];
                    var ll = FindFirstObjectByType<StreetEmpire.City.LampLights>(); int on = 0; if (ll) foreach (var l in ll.lights) if (l && l.enabled) on++;
                    Debug.Log($"[ShotDirector] v74 view {view + 1} at {hours[view]}, lamp lights on {on}");
                }
                (Vector3 pos, Vector3 at) v;
                switch (view)
                {
                    case 0: case 1: v = (b10 + new Vector3(28f, 1.7f, -24f), b10 + new Vector3(27f, 1.5f, 30f)); break;
                    case 2:
                    {
                        var f = Face("apt-01", 12f); var lamp = Prop("street-lamp-1", f.face + f.n * 6f); var lp = lamp ? lamp.position : f.face + f.n * 6f;
                        var cpos = lp + f.n * 7f + f.t * 5f; cpos.y = 1.8f;
                        v = (cpos, Vector3.Lerp(lp, f.face, 0.5f) + Vector3.up * 3.2f); break;
                    }
                    case 3: { var f = Face("store-pawn", 7f); v = (f.face + f.n * 7f + f.t * 1.2f + Vector3.up * 1.7f, f.face + Vector3.up * 2.2f); break; }
                    case 4: { var f = Face("apt-01", 12f); v = (f.face + f.n * 12f + f.t * 2.5f + Vector3.up * 1.7f, f.face + Vector3.up * 4.5f); break; }
                    case 5: { var f = Face("house-02", 9f); v = (f.face + f.n * 9f + f.t * 2f + Vector3.up * 1.7f, f.face + Vector3.up * 2.8f); break; }
                    case 6: { var palm = Prop("palm-short", b10 + new Vector3(0, 0, -27f)); var a = palm ? palm.position : b10; v = (a + new Vector3(3.5f, 4.6f, -3.5f), a + new Vector3(0, 7.2f, 0)); break; }
                    case 7: { var c = (b0 + b20) / 2; v = (c + new Vector3(60f, 38f, -110f), c + new Vector3(-40f, 0f, 120f)); cam.farClipPlane = 800f; break; }
                    default: { var f = Prop("wood-fence", b10 + new Vector3(0, 0, -27f)); var a = f ? f.position : b10; var fw = f ? f.forward : Vector3.forward; v = (a + fw * 2.6f + (f ? f.right : Vector3.right) * 0.8f + Vector3.up * 1.4f, a + Vector3.up * 0.9f); break; }
                }
                cam.transform.position = v.pos; cam.transform.LookAt(v.at);
                yield return null;
            }
        }

        /// <summary>Triangles of what is drawn, once each, by kind: the counter above adds every pass (depth
        /// prepass for SSAO, each shadow cascade), so this shows where they come from.</summary>
        static string Breakdown()
        {
            long build = 0, chars = 0, other = 0;
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.isVisible || !r.enabled) continue;
                Mesh m = r is SkinnedMeshRenderer sk ? sk.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                if (m == null) continue;
                long t = 0; for (int i = 0; i < m.subMeshCount; i++) t += m.GetIndexCount(i) / 3;
                if (r is SkinnedMeshRenderer) chars += t;
                else if (r.GetComponentInParent<StreetEmpire.City.BuildingMarker>() != null) build += t;
                else other += t;
            }
            var pi = FindFirstObjectByType<StreetEmpire.City.PropInstancer>();
            return $"buildings {build} (incl. shadow proxies), characters {chars}, other renderers {other}, instanced props {(pi ? pi.LastTriangles : 0)} in {(pi ? pi.LastInstances : 0)} copies";
        }

        /// <summary>Upper body lean of a character from hips to neck, degrees, positive forward.</summary>
        public static float Lean(Animator a, Transform root)
        {
            if (a == null || !a.isHuman || a.GetBoneTransform(HumanBodyBones.Neck) == null) return 0;
            var v = Vector3.ProjectOnPlane(a.GetBoneTransform(HumanBodyBones.Neck).position - a.GetBoneTransform(HumanBodyBones.Hips).position, root.right);
            return Vector3.SignedAngle(Vector3.up, v, root.right);
        }

        /// <summary>Angle at the knee (upper leg, knee, ankle), degrees; 180 is straight.</summary>
        public static float Knee(Animator a, bool left)
        {
            if (a == null || !a.isHuman) return 0;
            var up = a.GetBoneTransform(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
            var kn = a.GetBoneTransform(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
            var ft = a.GetBoneTransform(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
            if (up == null || kn == null || ft == null) return 0;
            return Vector3.Angle(up.position - kn.position, ft.position - kn.position);
        }

        IEnumerator PlayerLegs(PlayerMotor motor)
        {
            var cam = Camera.main;
            var brain = cam.GetComponent<Unity.Cinemachine.CinemachineBrain>(); if (brain) brain.enabled = false;
            var anim = motor.animator;
            // the player starts in the street at the east edge of the block: film from further out in the street
            var side = Vector3.right;
            int phase = 1; float nextLog = 0;
            while (true)
            {
                var kb = UnityEngine.InputSystem.Keyboard.current;
                if (kb != null)
                {
                    if (kb.digit1Key.isPressed) phase = 1;
                    if (kb.digit2Key.isPressed) phase = 2;
                    if (kb.digit3Key.isPressed) phase = 3;
                }
                motor.scriptMove = phase == 1 ? Vector2.zero : phase == 2 ? new Vector2(0.2f, 0) : new Vector2(1f, 0);
                motor.scriptSprint = phase == 3;
                var tr = motor.transform;
                cam.transform.position = tr.position + side * 3.6f + Vector3.up * 1.0f;
                cam.transform.LookAt(tr.position + Vector3.up * 0.85f);
                if (Time.time > nextLog)
                {
                    nextLog = Time.time + 0.5f;
                    Debug.Log($"[ShotDirector] legs {(phase == 1 ? "idle" : phase == 2 ? "walk" : "sprint")} speed {motor.PlanarSpeed:0.0} knees {Knee(anim, true):0} {Knee(anim, false):0} lean {Lean(anim, motor.transform):0.0}");
                }
                yield return null;
            }
        }

        IEnumerator FollowPed()
        {
            var cam = Camera.main;
            var brain = cam.GetComponent<Unity.Cinemachine.CinemachineBrain>(); if (brain) brain.enabled = false;
            var peds = FindObjectsByType<Ped>(FindObjectsSortMode.InstanceID);
            if (peds.Length == 0) yield break;
            var ped = peds[0];
            float t = 0, nextLog = 1;
            while (t < 60f)
            {
                t += Time.deltaTime;
                var tr = ped.transform;
                // from the street side of the sidewalk (never from inside the building next to it)
                var d = tr.position - ped.blockCenter; d.y = 0;
                var outward = Mathf.Abs(d.x) > Mathf.Abs(d.z) ? new Vector3(Mathf.Sign(d.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(d.z));
                cam.transform.position = tr.position + outward * 3.8f + Vector3.up * 1.1f;
                cam.transform.LookAt(tr.position + Vector3.up * 0.9f);
                if (t > nextLog)
                {
                    nextLog += 1;
                    var b = ped.GetComponent<NpcBody>();
                    Debug.Log($"[ShotDirector] ped {ped.name} lean {b.Lean:0.0} speed {b.Speed:0.00} y {tr.position.y:0.00}");
                }
                yield return null;
            }
        }

        /// <summary>shot=person-KIND: the job started, its intro skipped, the player standing a few meters out on the
        /// street from the person the job sends them to, facing them, with the yellow beam on them.</summary>
        IEnumerator PersonShot(string kind, PlayerMotor p)
        {
            var board = JobBoard.Instance; var runner = MissionRunner.Instance;
            if (board == null || runner == null || p == null) yield break;
            int idx = -1;
            for (int i = 1; i < board.missions.Count; i++) if (board.missions[i].kind == kind) { idx = i; break; }
            if (idx < 0) yield break;
            board.SkipTo(idx);
            yield return null;
            var g = runner.giver;
            if (g != null) p.Teleport(g.position + g.forward * 2.1f, g.eulerAngles.y + 180f);
            yield return null;
            board.scriptTalk = true;
            yield return null; yield return null;
            JobCutscene.Release();
            if (kind == "take")
            {
                var turf = TurfWar.Instance;
                var b = turf != null && turf.State != null && board.BlockId >= 0 ? turf.State.Block(board.BlockId) : null;
                if (b != null) b.owner = StreetEmpire.Sim.Turf.You;
                for (int k = 0; k < 3; k++) yield return null;
            }
            Transform who = board.Person != null ? board.Person.transform
                : board.Hostiles.Count > 0 && board.Hostiles[0] != null ? board.Hostiles[0].transform : null;
            if (who == null) { Debug.Log($"[ShotDirector] person-{kind}: nobody to show"); yield break; }
            Vector3 face = board.Person != null ? board.Person.homeFace : JobBoard.NearestStreet(who.position) - who.position;
            face.y = 0f; if (face.sqrMagnitude < 0.01f) face = Vector3.forward; face.Normalize();
            // a posted crew man comes for the player inside 14 m: stand back from those
            float back = kind == "hit" || kind == "beat" ? 15f : 4.5f;
            var at = who.position + face * back; at.y = who.position.y + 0.1f;
            p.Teleport(at, Mathf.Atan2(-face.x, -face.z) * Mathf.Rad2Deg);
            yield return null; yield return null;
            // a fixed camera out on the street, a little to the side, so the person, the beam and the player all show
            var cam = Camera.main;
            if (cam != null)
            {
                var brain = cam.GetComponent<Unity.Cinemachine.CinemachineBrain>(); if (brain) brain.enabled = false;
                var side = Vector3.Cross(Vector3.up, face).normalized;
                float off = back + 4f;
                cam.transform.position = who.position + face * off + side * 3f + Vector3.up * 2.6f;
                cam.transform.LookAt(who.position + face * (back * 0.4f) + Vector3.up * 1.1f);
            }
            Debug.Log($"[ShotDirector] person-{kind}: {who.name} at {who.position}, on the road: {JobSpots.OnRoad(who.position)}");
        }
    }
}
