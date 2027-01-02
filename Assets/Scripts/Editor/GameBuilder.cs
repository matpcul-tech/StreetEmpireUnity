// M4: the session (cash, heat, police), Unc and his first job "Bag Back", a few pedestrians, the officer
// template the police dispatch copies, and the top-of-screen HUD. Numbers are baked from Assets/Data.
using System.Collections.Generic;
using System.Linq;
using StreetEmpire.Game;
using StreetEmpire.Player;
using StreetEmpire.Sim;
using StreetEmpire.Sim.Data;
using StreetEmpire.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace StreetEmpire.EditorTools
{
    public static class GameBuilder
    {
        public static void Build(GameData data, SimState s, GameObject player)
        {
            var w = data.World;
            var go = new GameObject("Game");
            var session = go.AddComponent<GameSession>();
            go.AddComponent<ShotDirector>();
            go.AddComponent<TrafficFlow>();
            go.AddComponent<CityDrivers>();
            go.AddComponent<RoleCast>();
            go.AddComponent<BlockLife>();
            if (player.GetComponent<RoleWear>() == null) player.AddComponent<RoleWear>();
            session.police = data.Police;
            session.cash = s.crews["player"].cash;
            session.spawn = player.transform.position; session.spawnYaw = player.transform.eulerAngles.y;
            int town = SceneBuilder.Town;
            float min = CityLayout.LineCoord(w, 0) - 30, max = CityLayout.LineCoord(w, town) + 30;
            session.streetX = Enumerable.Range(0, town + 1).Select(i => WorldSpace.FromSource(CityLayout.LineCoord(w, i), 0).x).ToArray();
            session.streetZ = Enumerable.Range(0, town + 1).Select(i => WorldSpace.FromSource(0, CityLayout.LineCoord(w, i)).z).ToArray();
            session.spanZ = new Vector2(min + 4, max - 4);
            session.spanX = new Vector2(WorldSpace.FromSource(max, 0).x + 4, WorldSpace.FromSource(min, 0).x - 4);

            session.player = player.GetComponent<PlayerMotor>();
            var ph = player.AddComponent<Health>(); ph.max = ph.hp = 100;
            session.playerHealth = ph;
            var combat = player.AddComponent<PlayerCombat>();
            // fun audit 7: the bat the pawn shop sells, in the fist already and hidden until it is bought
            combat.bat = data.Weapon("bat"); combat.batProp = HoldBat(player);
            if (combat.batProp) combat.batProp.SetActive(false);
            player.AddComponent<HitReaction>().animator = session.player.animator;

            // Unc: on the home block, 6 m in from the center, facing back toward the street (ensureContacts)
            var b0 = s.blocks[0]; var (cx, cz) = Simulation.BlockCenter(w, b0);
            var (ux, uz) = WorldSpace.FromSource(cx + 6, cz + 6);
            var unc = Character("Unc", new Vector3(ux, 0.3f, uz), WorldSpace.YawFromSource(Mathf.PI) * Mathf.Rad2Deg, Unc, true);
            // a wider capsule: the player stops about a meter off (talk range is 3 m), not in his chest
            var ucc = unc.GetComponent<CharacterController>(); ucc.radius = 0.55f;
            unc.AddComponent<UncIdle>();

            var job = new GameObject("Job: Bag Back");
            var runner = job.AddComponent<MissionRunner>();
            runner.mission = data.Jobs.missions.First(m => m.title == "Bag Back");
            runner.contact = data.Jobs.contacts.First(c => c.name == runner.mission.by);
            runner.giver = unc.transform;
            runner.marker = Marker(job.transform);
            runner.bag = Bag(job.transform);

            // Dee, Rook and Sal stand in the town too (the web game had them a district each; this is one district),
            // on the inner edge of the sidewalk of three blocks away from home and from the rivals' corners. They wear
            // bodies the game already has until they get their own.
            var board = job.AddComponent<JobBoard>();
            // street calls (the web build's corner events), numbers from jobs.json
            var calls = job.AddComponent<StreetCalls>();
            {
                var sc = data.Jobs.streetCalls;
                if (sc != null) { calls.first = sc.first; calls.cooldown = sc.cooldown; calls.offer = sc.offer; calls.fight = sc.fight; calls.cap = sc.cap; calls.minDist = sc.minDist; }
            }
            // street dice on the corners the player holds (the web build's dice scene)
            job.AddComponent<StreetDice>().template = SceneBuilder.DiceTemplate();
            var corners = job.AddComponent<CornerScenes>(); corners.cards = SceneBuilder.CardsTemplate(); corners.stoop = SceneBuilder.StoopTemplate();
            board.runner = runner; board.missions = data.Jobs.missions; board.contacts = data.Jobs.contacts;
            var stand = new Dictionary<string, (int block, Look look)> { { "Dee", (7, PedLooks[3]) }, { "Rook", (12, PedLooks[6]) }, { "Sal", (17, Fence) } };
            board.contactNodes = data.Jobs.contacts.Select(c =>
            {
                if (c.name == "Unc" || !stand.TryGetValue(c.name, out var at)) return unc.transform;
                int tid = SceneBuilder.TownBlocks[Mathf.Min(at.block, SceneBuilder.TownBlocks.Length - 1)];
                var blk = s.blocks.First(b => b.id == tid); var (kx, kz) = Simulation.BlockCenter(w, blk);
                var (px, pz) = WorldSpace.FromSource(kx, kz + w.block / 2 + 0.2f); var (ox, oz) = WorldSpace.FromSource(kx, kz);
                var out2 = new Vector3(px - ox, 0, pz - oz);
                var who = Character(c.name, new Vector3(px, 0.3f, pz), Quaternion.LookRotation(out2).eulerAngles.y, at.look, true);
                who.GetComponent<CharacterController>().radius = 0.55f; who.AddComponent<UncIdle>();
                return who.transform;
            }).ToArray();

            // The side money (SideHustles): stashes, races, taxi fares and courier runs from jobs.json. The web map is
            // nine blocks a side and this town is five, so only the stashes that fall in the town are placed, and a
            // race that runs outside it is moved whole blocks until it fits.
            var side = new GameObject("Side Hustles").AddComponent<SideHustles>();
            side.runner = runner; side.fare = data.Jobs.fare; side.courier = data.Jobs.courier; side.racePay = data.Jobs.racePay; side.stashPay = data.Jobs.stashPay;
            float tlo = CityLayout.LineCoord(w, 0), thi = CityLayout.LineCoord(w, SceneBuilder.Town);
            var inTown = data.Jobs.stashes.Where(q => q.x >= tlo && q.x <= thi && q.z >= tlo && q.z <= thi).ToList();
            side.stashAll = data.Jobs.stashes.Count > 0 ? Mathf.RoundToInt(data.Jobs.stashAll * (float)inTown.Count / data.Jobs.stashes.Count) : 0;
            side.stashes = inTown.Select(q => { var t = Bag(side.transform); var (qx, qz) = WorldSpace.FromSource(q.x, q.z); t.position = new Vector3(qx, 0.25f, qz); t.name = "Stash"; return t; }).ToArray();
            float Fit(IEnumerable<float> v)
            {
                float mx = v.Max(), mn = v.Min(), sh = mx > thi ? -Mathf.Ceil((mx - thi) / w.pitch) * w.pitch : 0f;
                if (mn + sh < tlo) sh += Mathf.Ceil((tlo - mn - sh) / w.pitch) * w.pitch;
                return sh;
            }
            side.races = data.Jobs.races.Select(r =>
            {
                var all = r.points.Prepend(r.start).ToList(); float sx = Fit(all.Select(q => q.x)), sz = Fit(all.Select(q => q.z));
                Vector3 U(Point q) { var (qx, qz) = WorldSpace.FromSource(q.x + sx, q.z + sz); return new Vector3(qx, 0, qz); }
                return new SideHustles.Race { name = r.name, start = U(r.start), points = r.points.Select(U).ToArray(), gold = r.gold, silver = r.silver, bronze = r.bronze };
            }).ToArray();
            side.raceStarts = side.races.Select(r => { var t = Marker(side.transform); t.position = r.start; t.name = "Race start: " + r.name; return t; }).ToArray();

            // a few people on the sidewalks around the start
            var (bx, bz) = WorldSpace.FromSource(cx, cz);
            float edge = w.block / 2 + 1f;
            // the loop runs down the middle of the 2 m sidewalk ring (block/2 to block/2 + 2), two each way round
            var bc = new Vector3(bx, 0, bz);
            Ped(new Vector3(bx - edge, 0.3f, bz + 10), Vector3.forward, PedLooks[0], bc, edge, -1);
            Ped(new Vector3(bx - edge, 0.3f, bz - 14), Vector3.forward, PedLooks[1], bc, edge, 1);
            Ped(new Vector3(bx - 8, 0.3f, bz + edge), Vector3.right, PedLooks[2], bc, edge, 1);
            Ped(new Vector3(bx + 6, 0.3f, bz - edge), Vector3.right, PedLooks[3], bc, edge, -1);

            // the officers the dispatch copies (inactive in the scene), one per cop model, taken in turn
            session.copTemplates = CopLooks.Select((look, i) =>
            {
                var cop = Character($"Officer Template {i + 1}", new Vector3(i * 3, -50, 0), 0, look, true);
                var ch = cop.AddComponent<Health>(); ch.max = ch.hp = 80;
                cop.AddComponent<HitReaction>();
                cop.AddComponent<Cop>();
                cop.SetActive(false);
                return cop;
            }).ToArray();
            var drivers = go.GetComponent<CityDrivers>();
            drivers.bus = BusLooks.Select((look, i) => ParkedBody($"Bus Driver Template {i + 1}", look, -80f - i * 3f)).ToArray();
            drivers.cab = CabLooks.Select((look, i) => ParkedBody($"Cab Driver Template {i + 1}", look, -90f - i * 3f)).ToArray();
            var cast = go.GetComponent<RoleCast>();
            cast.swat = SwatLooks.Select((look, i) => ParkedBody($"SWAT Body {i + 1}", look, -100f - i * 3f)).ToArray();
            cast.investigator = DetectiveLooks.Select((look, i) => ParkedBody($"Investigator Body {i + 1}", look, -110f - i * 3f)).ToArray();
            cast.busDriver = BusLooks.Select((look, i) => ParkedBody($"Bus Shift Body {i + 1}", look, -120f - i * 3f)).ToArray();
            cast.patrol = PatrolLooks.Select((look, i) => ParkedBody($"Patrol Body {i + 1}", look, -126f - i * 3f)).ToArray();
            cast.cabDriver = CabLooks.Select((look, i) => ParkedBody($"Cab Shift Body {i + 1}", look, -134f - i * 3f)).ToArray();
            // EMS bodies: the man, then the woman (extra civilians, Dec 21). The shift menu offers both.
            cast.ems = new[] { ParkedBody("EMS Body", PedLooks[18], -142f), ParkedBody("EMS Body 2", Ped("ems-f-1"), -164f) };
            cast.mechanic = new[] { ParkedBody("Mechanic Body", PedLooks[19], -146f), ParkedBody("Mechanic Body 2", Ped("mech-f-1"), -200f) };
            cast.crowd = new[]
            {
                ParkedBody("Vendor Body", PedLooks[20], -150f),
                ParkedBody("Office Body", PedLooks[21], -154f),
                ParkedBody("Elder Body", PedLooks[22], -158f),
            };
            cast.crew = CrewWearLooks.Select((look, i) => ParkedBody($"Crew Wear {i + 1}", look, -170f - i * 3f)).ToArray();
            session.cruiserTemplate = VehicleBuilder.BuildPoliceTemplate(data).gameObject;
            session.ambulanceTemplate = VehicleBuilder.BuildAmbulanceTemplate().gameObject;
            session.towTemplate = VehicleBuilder.BuildTowTemplate().gameObject;
            session.busTemplate = VehicleBuilder.BuildBusTemplate().gameObject;
            session.cabTemplate = VehicleBuilder.BuildCabTemplate().gameObject;

            // the opening scuffle (state.js openingScuffle): two plain mugger bodies and one with a bat, inactive
            var opening = go.AddComponent<MuggerOpening>(); opening.job = runner;
            GameObject Fighter(string name, Vector3 at, Look look, bool bat)
            {
                var m = Character(name, at, 0, look, true);
                var id = m.AddComponent<LookId>();
                id.slug = look.prefix;
                var h = m.AddComponent<Health>(); h.max = h.hp = 50;
                m.AddComponent<HitReaction>();
                m.AddComponent<Brawler>();
                if (bat) HoldBat(m);
                m.SetActive(false);
                return m;
            }
            // Locals: locals-m-1, locals-f-1, then locals-m-2 with the bat. The grey ped-m-1 and ped-m-2 are
            // gone from the sidewalks too.
            opening.templates = LocalsLooks.Select((look, i) =>
                Fighter($"Mugger Template {i + 1}", new Vector3(i * 3, -60, 0), look, i == 2)).ToArray();

            var hud = Hud(runner, opening);
            { var way = new GameObject("Job Route").AddComponent<JobRoute>(); way.job = runner; way.opening = opening; }
            var radar = Radar(hud.transform, unc.transform, runner);
            float lo = Mathf.Min(WorldSpace.FromSource(min, 0).x, WorldSpace.FromSource(max, 0).x) - 120f, size = max - min + 240f;
            radar.worldMin = new Vector2(lo, min - 120f); radar.worldSize = new Vector2(size, size);
            radar.streetX = session.streetX; radar.streetZ = session.streetZ; radar.spanX = session.spanX; radar.spanZ = session.spanZ;
            radar.blockSize = w.block;
            radar.blocks = s.blocks.Select(b => { var (bx2, bz2) = Simulation.BlockCenter(w, b); var (ux2, uz2) = WorldSpace.FromSource(bx2, bz2); return new Vector3(ux2, 0, uz2); }).ToArray();
            radar.yours = s.blocks.Select(b => b.owner == "player").ToArray();
            hud.turfOwned = s.blocks.Count(b => b.owner == "player"); hud.turfTotal = s.blocks.Count;
            Fights(hud.transform);
            var arm = new GameObject("Arm Guards").AddComponent<ArmGuards>();
            arm.ownedBlocks = s.blocks.Where(b => b.owner == "player").Select(b => { var (bx3, bz3) = Simulation.BlockCenter(w, b); var (ux3, uz3) = WorldSpace.FromSource(bx3, bz3); return new Vector3(ux3, 0, uz3); }).ToArray();
            arm.blockHalf = w.block / 2f + 2f; arm.job = runner;
            var pr = PlayerBuilder.Rect("Context Prompt", hud.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 250), new Vector2(700, 40));
            var pt = pr.gameObject.AddComponent<Text>(); pt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); pt.fontSize = 26; pt.fontStyle = FontStyle.Bold;
            pt.alignment = TextAnchor.MiddleCenter; pt.color = new Color32(0xff, 0xf1, 0xc4, 255); pt.raycastTarget = false;
            var ps = pt.gameObject.AddComponent<Shadow>(); ps.effectColor = new Color(0, 0, 0, 0.8f); ps.effectDistance = new Vector2(1.5f, -1.5f);
            arm.prompt = pt;

            // the turf loop (TurfWar): the town's blocks, their centers, the crews, and the bodies it copies for
            // guards and raiders (the mugger templates: two plain, one with a bat)
            var turf = go.AddComponent<TurfWar>();
            turf.world = w;
            turf.blockIds = SceneBuilder.TownBlocks.ToArray();
            turf.centers = turf.blockIds.Select(id => { var (tx, tz) = Simulation.BlockCenter(w, s.blocks[id]); var (ux4, uz4) = WorldSpace.FromSource(tx, tz); return new Vector3(ux4, 0, uz4); }).ToArray();
            turf.crewIds = data.Crews.crews.Select(c => c.id).ToArray();
            turf.crewNames = data.Crews.crews.Select(c => c.name).ToArray();
            turf.crewColors = data.Crews.crews.Select(c => GameDataLoader.ParseColor(c.color)).ToArray();
            // Locals turf defenders: all 15 Locals bodies unarmed, plus locals-m-2 with a bat at the end.
            turf.templates = LocalsTurfLooks.Select((look, i) =>
                Fighter($"Locals Template {i + 1}", new Vector3(i * 3, -60, -3), look, false))
                .Append(Fighter("Locals Bat Template", new Vector3(LocalsTurfLooks.Length * 3, -60, -3), LocalsLooks[2], true))
                .ToArray();
            // Rival crews' own bodies, three each (man, woman, man with a bat) across all six rival crews.
            turf.crewTemplateIds = CrewLooks.Select(c => c.crew).ToArray();
            turf.crewTemplates = CrewLooks.SelectMany((c, k) => new[] { c.man, c.woman, c.man }.Select((look, i) =>
                Fighter($"{c.crew} Template {i + 1}", new Vector3(i * 3, -60, 6 + k * 3), look, i == 2))).ToArray();
            turf.crewBossTemplates = BossLooks.Select((look, k) => Fighter($"{CrewLooks[k].crew} Boss Template", new Vector3(12, -60, 6 + k * 3), look, false)).ToArray();
            // Wave 2/4 extra body for each rival crew, in crewTemplateIds order
            turf.crewExtraTemplates = Wave2CrewLooks.Select((look, k) => Fighter($"{CrewLooks[k].crew} Wave 2 Template", new Vector3(15, -60, 6 + k * 3), look, false)).ToArray();
            // Wave 3/4 extra body for each rival crew, in crewTemplateIds order
            turf.crewWave3Templates = Wave3CrewLooks.Select((look, k) => Fighter($"{CrewLooks[k].crew} Wave 3 Template", new Vector3(18, -60, 6 + k * 3), look, false)).ToArray();
            // Wave 4 fifth body for the three new rival crews (null entries for crews without a fifth guard body)
            turf.crewWave4Templates = Wave4CrewLooks.Select((look, k) => look.prefix == null ? null : Fighter($"{CrewLooks[k].crew} Wave 4 Template", new Vector3(21, -60, 6 + k * 3), look, false)).ToArray();
            // NPC v4 Blue Hand and Gold Line bodies. Streetwear replaced them as the first man and woman,
            // but the files are still in the project and belong in those crews' guard pools.
            turf.crewSpareTemplates = SpareCrewLooks.Select((look, i) => Fighter($"Spare Crew Template {i + 1}", new Vector3(24, -60, 6 + i * 3), look, false)).ToArray();
            turf.crewSpareIds = SpareCrewIds;
            // Wave 5 bodies, each tagged with its crew in crewWave5Ids.
            turf.crewWave5Templates = Wave5CrewLooks.Select((look, i) => Fighter($"Wave 5 Crew Template {i + 1}", new Vector3(27 + (i % 12) * 3, -60, 6 + (i / 12) * 3), look, false)).ToArray();
            turf.crewWave5Ids = Wave5CrewIds;
            // the player's own guards: the two streetwear bodies, the orange hoodie body, the Wave 5 Orange bodies,
            // then the man again with the bat at the end.
            var orangeWave5 = Wave5CrewLooks.Where((look, i) => Wave5CrewIds[i] == "orange").ToArray();
            turf.youTemplates = new[] { OrangeLooks[0], OrangeLooks[1], OrangeHoodie }.Concat(orangeWave5).Concat(new[] { OrangeLooks[0] })
                .Select((look, i) => Fighter($"Orange Template {i + 1}", new Vector3(i * 3, -60, 18), look, i == 3 + orangeWave5.Length)).ToArray();
            turf.prompt = pt; turf.hud = hud; turf.radar = radar; turf.job = runner; turf.opening = opening; turf.arm = arm;
            hud.turfTotal = turf.blockIds.Length;

            // town life: activity spots at the tire shop and the gas station, and the people who use them
            TownLifeBuilder.Build(go);
        }

        /// <summary>Fight feedback (CombatFx): target and warning rings, hit numbers, sparks, dust, shockwaves.</summary>
        static void Fights(Transform canvas)
        {
            Material Fx(string name, bool additive)
            {
                string path = $"Assets/Art/Materials/{name}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); AssetDatabase.CreateAsset(m, path); }
                m.shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", additive ? 2f : 0f);
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
                m.SetFloat("_ZWrite", 0f); m.SetFloat("_Cull", 0f); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                m.SetColor("_BaseColor", Color.white); EditorUtility.SetDirty(m); return m;
            }
            var fx = new GameObject("Combat Fx").AddComponent<CombatFx>();
            // a soft dark patch under every car and person near the camera (GroundShades)
            new GameObject("Ground Shades").AddComponent<StreetEmpire.City.GroundShades>();
            fx.canvas = (RectTransform)canvas; fx.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            fx.ringMat = Fx("FxRing", false); fx.particleMat = Fx("FxParticle", false);
            // v75: the sparks and dust were plain squares; they use the fx-dust sprite (a soft puff with grit,
            // through Sovereign Asset) now
            var dustTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/Props/fx-dust__fx_dust_basecolor.png");
            if (dustTex == null) Debug.LogError("[GameBuilder] missing the fx-dust sprite");
            fx.particleMat.SetTexture("_BaseMap", dustTex); EditorUtility.SetDirty(fx.particleMat);
        }

        /// <summary>The bat (Models/Props/bat.glb, through Sovereign Asset) in the right fist, barrel forward in the bind pose.</summary>
        static GameObject HoldBat(GameObject who)
        {
            var anim = who.GetComponentInChildren<Animator>();
            var hand = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.RightHand) : null;
            var bat = PropBuilder.Loose("bat"); if (bat == null) return null;
            bat.name = "Bat";
            if (hand == null) { bat.transform.SetParent(who.transform, false); bat.transform.localPosition = new Vector3(0.3f, 1f, 0.2f); return bat; }
            // the knob sits just under the fist, the barrel points ahead and a little up
            var dir = (who.transform.forward + who.transform.up * 0.25f).normalized;
            bat.transform.SetPositionAndRotation(hand.position + who.transform.up * -0.02f - dir * 0.10f + who.transform.forward * 0.04f,
                Quaternion.FromToRotation(Vector3.up, dir));
            bat.transform.SetParent(hand, true);
            foreach (var r in bat.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            return bat;
        }

        static Minimap Radar(Transform canvas, Transform unc, MissionRunner job)
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            // a rim behind the round mask, then the turning map inside it
            var rim = PlayerBuilder.Rect("Radar", canvas, new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -24), new Vector2(300, 300)); rim.pivot = new Vector2(0, 1);
            var rimImg = rim.gameObject.AddComponent<Image>(); rimImg.color = new Color(0, 0, 0, 0.55f); rimImg.raycastTarget = false;
            var frame = PlayerBuilder.Rect("Radar Mask", rim, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(288, 288));
            var maskImg = frame.gameObject.AddComponent<Image>(); maskImg.raycastTarget = false;
            frame.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var map = PlayerBuilder.Rect("Map", frame, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(288, 288));
            var raw = map.gameObject.AddComponent<RawImage>(); raw.raycastTarget = false;
            var arrow = PlayerBuilder.Rect("Player Arrow", frame, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(26, 30)).gameObject.AddComponent<Image>();
            arrow.raycastTarget = false; arrow.gameObject.AddComponent<Outline>().effectColor = Color.black;
            Text Label(string name, string text, int fs, Color c)
            {
                var r = PlayerBuilder.Rect(name, frame, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40, 40));
                var t = r.gameObject.AddComponent<Text>(); t.font = font; t.fontSize = fs; t.fontStyle = FontStyle.Bold; t.alignment = TextAnchor.MiddleCenter;
                t.color = c; t.text = text; t.raycastTarget = false;
                var o = t.gameObject.AddComponent<Shadow>(); o.effectColor = new Color(0, 0, 0, 0.8f); o.effectDistance = new Vector2(1.5f, -1.5f);   // one underlay, no outline (the two together ghosted)
                return t;
            }
            var north = Label("North", "N", 28, Color.white);
            var letter = Label("Unc Letter", "U", 32, new Color32(0xff, 0xcc, 0x33, 255));
            var mm = rim.gameObject.AddComponent<Minimap>();
            mm.frame = frame; mm.map = map; mm.mapImage = raw; mm.arrow = arrow; mm.frameImage = maskImg; mm.rimImage = rimImg; mm.north = north; mm.uncLetter = letter;
            mm.unc = unc; mm.job = job;
            return mm;
        }

        static void Ped(Vector3 at, Vector3 along, Look look, Vector3 blockCenter, float half, int lap)
        {
            var p = Character("Pedestrian", at, Quaternion.LookRotation(along).eulerAngles.y, look, true);
            var h = p.AddComponent<Health>(); h.max = h.hp = 30;
            p.AddComponent<HitReaction>();
            var ped = p.AddComponent<Ped>(); ped.along = along;
            ped.blockCenter = blockCenter; ped.half = half; ped.lap = lap;
        }

        // NPC v3 (release meshy-npc-v3-2026-11-22, docs/sovereign-assets/npc-v3): the eight remade characters, same
        // names and folders as before.
        // M5: the finished Meshy characters already on the box, converted by tools/convert_character.sh (Mixamo
        // rigs, Humanoid on import, so they share Player.controller and its CC0 UAL clips). Heights are the
        // ones the roster files were made at.
        public readonly struct Look
        {
            public readonly string dir, prefix; public readonly float height;
            // meshName: the fbx and the normal, when the material name (prefix) is not the file name.
            // albedoPath: a derived color map. Null uses a graded file under Textures/Characters when one exists.
            public readonly string meshName, albedoPath;
            public Look(string dir, string prefix, float height, string meshName = null, string albedoPath = null)
            {
                this.dir = dir; this.prefix = prefix; this.height = height; this.meshName = meshName; this.albedoPath = albedoPath;
            }
            public string Mesh => string.IsNullOrEmpty(meshName) ? prefix : meshName;
            public string Fbx => $"Assets/Art/Models/Characters/{dir}/{Mesh}.fbx";
            public string Normal => $"Assets/Art/Models/Characters/{dir}/{Mesh}_normal.jpg";
            public string Albedo
            {
                get
                {
                    if (!string.IsNullOrEmpty(albedoPath)) return albedoPath;
                    string graded = $"Assets/Art/Textures/Characters/{prefix}_basecolor.jpg";
                    if (System.IO.File.Exists(graded)) return graded;
                    return $"Assets/Art/Models/Characters/{dir}/{Mesh}_basecolor.jpg";
                }
            }
        }
        /// <summary>Matte cloth. 0.3 on URP Lit was a vinyl highlight on cotton, hoodies, and denim.</summary>
        public const float ClothSmoothness = 0.08f, ClothSpec = 0.035f;
        public static readonly Look Unc = new("Unc", "unc", 1.80f);
        // The first two stay the original officers. The seven after them are the city roles release
        // (meshy-roles-city-2026-12-13): SWAT, detectives, and patrol cops. All of them are in the
        // officer pool. SWAT and detective bodies are also what a player wears for those shifts.
        // Patrol cops are the plain police bodies in that same pool.
        public static readonly Look[] SwatLooks =
        {
            new("Cops", "swat-m-1", 1.82f), new("Cops", "swat-m-2", 1.80f), new("Cops", "swat-f-1", 1.68f),
        };
        public static readonly Look[] DetectiveLooks =
        {
            new("Cops", "det-m-1", 1.80f), new("Cops", "det-f-1", 1.68f),
        };
        public static readonly Look[] PatrolLooks =
        {
            new("Cops", "cop-rp-m-1", 1.80f), new("Cops", "cop-rp-f-1", 1.68f),
        };
        public static readonly Look[] CopLooks =
        {
            new("Cops", "cop-m-1", 1.82f), new("Cops", "cop-m-2", 1.76f),
            SwatLooks[0], SwatLooks[1], SwatLooks[2],
            DetectiveLooks[0], DetectiveLooks[1],
            PatrolLooks[0], PatrolLooks[1],
        };
        public static readonly Look[] BusLooks =
        {
            new("Drivers", "bus-m-1", 1.80f), new("Drivers", "bus-f-1", 1.68f),
        };
        public static readonly Look[] CabLooks =
        {
            new("Drivers", "cab-m-1", 1.80f), new("Drivers", "cab-f-1", 1.68f),
        };
        /// <summary>Player body for a shift name (CityRole.ToString). Crew keeps the built player. Patrol cops are not a shift.</summary>
        public static Look[] LooksForRole(string role)
        {
            if (role == "Swat") return SwatLooks;
            if (role == "Investigator") return DetectiveLooks;
            if (role == "BusDriver") return BusLooks;
            if (role == "CabDriver") return CabLooks;
            if (role == "Ems") return new[] { PedLooks[18], Ped("ems-f-1") };
            if (role == "Mechanic") return new[] { PedLooks[19], Ped("mech-f-1") };
            return null;
        }

        public static bool TryLook(string slug, out Look look)
        {
            look = default;
            if (string.IsNullOrEmpty(slug)) return false;
            var all = AllCityLooks();
            for (int i = 0; i < all.Length; i++)
                if (all[i].prefix == slug) { look = all[i]; return true; }
            return false;
        }

        public static Look[] AllCityLooks()
        {
            var list = new System.Collections.Generic.List<Look>();
            list.AddRange(SwatLooks);
            list.AddRange(DetectiveLooks);
            list.AddRange(PatrolLooks);
            list.AddRange(BusLooks);
            list.AddRange(CabLooks);
            list.Add(PedLooks[18]);
            list.Add(PedLooks[19]);
            list.Add(PedLooks[20]);
            list.Add(PedLooks[21]);
            list.Add(PedLooks[22]);
            for (int i = 23; i < PedLooks.Length; i++) list.Add(PedLooks[i]);
            list.AddRange(CrewWearLooks);
            list.AddRange(JobContactLooks);
            list.Add(DefaultPlayer);
            list.Add(OrangeHoodie);
            return list.ToArray();
        }

        /// <summary>Bodies a crew shift can wear. Not the default player mesh.</summary>
        public static readonly Look[] CrewWearLooks =
        {
            new("Crews", "reds-m-3", 1.80f),
            new("Crews", "reds-f-2", 1.68f),
            new("Crews", "blue-rp-m-1", 1.80f),
            new("Crews", "blue-rp-f-1", 1.68f),
            new("Crews", "orange-rp-m-1", 1.80f),
            new("Crews", "orange-rp-f-1", 1.68f),
            new("Crews", "gold-rp-m-1", 1.80f),
            new("Crews", "gold-rp-f-1", 1.68f),
        };

        // The first four are NPC v3. The six after them are wave A (release meshy-chars-wave-a-2026-11-22,
        // docs/sovereign-assets/chars-wave-a). The last eight are Phase 2 streetwear pedestrians.
        // New ones go on the end. The first four are used by index, so they stay put.
        public static readonly Look[] PedLooks =
        {
            // Slots 0 and 2 were the grey ped-m-1 and ped-m-2. The clean Locals bodies walk there now.
            new("Crews", "locals-m-3", 1.80f), new("Peds", "ped-f-1", 1.66f), new("Crews", "locals-m-1", 1.80f), new("Peds", "ped-f-2", 1.70f),
            new("Peds", "ped-m-3", 1.72f), new("Peds", "ped-f-3", 1.62f), new("Peds", "ped-m-4", 1.80f), new("Peds", "ped-f-4", 1.60f), new("Peds", "ped-m-5", 1.74f), new("Peds", "ped-f-5", 1.68f),
            new("Peds", "ped-rp-m-1", 1.80f), new("Peds", "ped-rp-f-1", 1.68f), new("Peds", "ped-rp-m-2", 1.80f), new("Peds", "ped-rp-f-2", 1.68f),
            new("Peds", "ped-rp-m-3", 1.80f), new("Peds", "ped-rp-f-3", 1.68f), new("Peds", "ped-rp-m-4", 1.80f), new("Peds", "ped-rp-f-4", 1.68f),
            // City roles release: street crowd. New ones stay on the end. The first four are used by index.
            new("Peds", "ems-m-1", 1.80f), new("Peds", "mech-m-1", 1.78f), new("Peds", "vendor-m-1", 1.72f),
            new("Peds", "office-f-1", 1.68f), new("Peds", "elder-f-1", 1.60f),
            // Extra civilians (Dec 21, Meshy Ultra finished in Sovereign Assets): the woman paramedic, the hi-vis
            // construction worker, and four more street faces. They join the townie templates on the end.
            new("Peds", "ems-f-1", 1.68f), new("Peds", "const-m-1", 1.80f),
            new("Peds", "ped-m-6", 1.80f), new("Peds", "ped-f-6", 1.68f),
            new("Peds", "ped-m-7", 1.74f), new("Peds", "ped-f-7", 1.68f),
            // Wave 1 (Dec 28): city workers and one more elder. They join the townie templates on the end.
            new("Peds", "barber-m-1", 1.78f), new("Peds", "courier-m-1", 1.76f), new("Peds", "elder-m-1", 1.72f),
            new("Peds", "firefighter-m-1", 1.82f), new("Peds", "firefighter-f-1", 1.68f),
            new("Peds", "guard-m-1", 1.82f), new("Peds", "mech-f-1", 1.68f),
            // Wave 2 (Dec 28): street faces, one more office worker and elder, and the shop and clinic workers.
            // They join the townie templates on the end, after Wave 1.
            new("Peds", "office-m-1", 1.80f), new("Peds", "ped-artist-f-1", 1.68f), new("Peds", "ped-biker-m-1", 1.80f),
            new("Peds", "ped-business-m-2", 1.80f), new("Peds", "ped-commuter-m-1", 1.78f), new("Peds", "ped-elder-f-1", 1.60f),
            new("Peds", "ped-jogger-f-1", 1.68f), new("Peds", "ped-jogger-m-1", 1.80f), new("Peds", "ped-man-casual-1", 1.78f),
            new("Peds", "ped-nightlife-f-1", 1.68f), new("Peds", "ped-nightlife-m-1", 1.80f), new("Peds", "ped-skater-f-1", 1.66f),
            new("Peds", "ped-skater-m-1", 1.78f), new("Peds", "ped-tourist-m-1", 1.78f), new("Peds", "ped-woman-casual-1", 1.68f),
            new("Peds", "ped-woman-office-1", 1.68f), new("Peds", "worker-barista-f-1", 1.68f), new("Peds", "worker-chef-m-1", 1.80f),
            new("Peds", "worker-construction-m-1", 1.80f), new("Peds", "worker-dock-m-1", 1.82f), new("Peds", "worker-nurse-f-1", 1.68f),
            new("Peds", "worker-paramedic-f-1", 1.68f),
            // Wave 3 (Dec 28): more street faces, elders, teens and students, and the janitor, postal, security,
            // vendor, waitress and warehouse workers. They join the townie templates on the end, after Wave 2.
            new("Peds", "ped-elder-m-2", 1.72f), new("Peds", "ped-delivery-f-1", 1.68f), new("Peds", "ped-elder-f-2", 1.60f),
            new("Peds", "ped-gym-m-1", 1.80f), new("Peds", "ped-hiphop-m-1", 1.80f), new("Peds", "ped-mechanic-m-2", 1.78f),
            new("Peds", "ped-punk-f-1", 1.68f), new("Peds", "ped-shopper-f-1", 1.68f), new("Peds", "ped-streetwear-m-1", 1.80f),
            new("Peds", "ped-student-f-1", 1.68f), new("Peds", "ped-student-m-1", 1.78f), new("Peds", "ped-suit-f-1", 1.68f),
            new("Peds", "ped-teen-f-1", 1.62f), new("Peds", "ped-teen-m-1", 1.70f),
            new("Peds", "worker-janitor-m-1", 1.78f), new("Peds", "worker-postal-m-1", 1.78f), new("Peds", "worker-security-f-1", 1.68f),
            new("Peds", "worker-vendor-f-1", 1.68f), new("Peds", "worker-waitress-f-1", 1.68f), new("Peds", "worker-warehouse-m-1", 1.82f),
        };
        /// <summary>Where the Wave 1 bodies start in PedLooks.</summary>
        public const int Wave1Start = 29;

        /// <summary>A pedestrian look by slug.</summary>
        public static Look Ped(string slug)
        {
            foreach (var look in PedLooks)
                if (look.prefix == slug) return look;
            throw new System.ArgumentException("no pedestrian look " + slug);
        }
        // only the v3 pedestrians get the flank fix; on the wave A files the sides follow the arms far less (13 to 25
        // percent of flank vertices against 49 on ped-m-1)
        static readonly string[] ArmFixed = { "ped-m-1", "ped-f-1", "ped-m-2", "ped-f-2" };
        // Crew bosses in CrewLooks order (reds, blues, golds, greens, purples, teals), plus the fence.
        public static readonly Look[] BossLooks =
        {
            new("Named", "boss-redkings", 1.84f),
            new("Named", "boss-bluehand", 1.72f),
            new("Named", "boss-goldline", 1.78f),
            new("Crews", "green-m-3", 1.84f),
            new("Crews", "purple-m-3", 1.84f),
            new("Crews", "teal-m-3", 1.84f),
        };
        public static readonly Look Fence = new("Named", "contact-fence", 1.66f);
        // Wave 1 named contacts. JobPerson puts each one in the job role that fits them.
        public static readonly Look[] JobContactLooks =
        {
            new("Named", "boss-chopshop", 1.82f), new("Named", "contact-bondsman", 1.78f), new("Named", "contact-harbor", 1.80f),
        };
        /// <summary>The body a new game starts in (PlayerBuilder.PlayerFbx): the original main character.</summary>
        public static readonly Look DefaultPlayer = new("Player", "player", 1.80f);
        /// <summary>The orange hoodie body. It is an extra member of the player's Orange crew, not the player.</summary>
        public static readonly Look OrangeHoodie = new("Crews", "orange-rp-m-3", 1.80f);

        // Phase 2 Blue Hand and Gold Line streetwear. Two bespoke bodies each, under Crews, with their own
        // base color and normal next to the FBX (no derived dye). Files stand about 1.80 m. Women are brought
        // to 1.68 m in the game, same as the Orange crew.
        public static readonly Look[] BlueLooks =
        {
            new("Crews", "blue-rp-m-1", 1.80f),
            new("Crews", "blue-rp-f-1", 1.68f),
        };
        public static readonly Look[] GoldLooks =
        {
            new("Crews", "gold-rp-m-1", 1.80f),
            new("Crews", "gold-rp-f-1", 1.68f),
        };
        // Six rival crews: Red Kings, Blue Hand, Gold Line, plus Wave 4 Green Street, Purple Crown, and Teal Dock.
        public static readonly (string crew, Look man, Look woman)[] CrewLooks =
        {
            ("reds", new Look("Crews", "reds-m-3", 1.80f), new Look("Crews", "reds-f-2", 1.68f)),
            ("blues", BlueLooks[0], BlueLooks[1]),
            ("golds", GoldLooks[0], GoldLooks[1]),
            ("greens", new Look("Crews", "green-m-1", 1.80f), new Look("Crews", "green-f-1", 1.68f)),
            ("purples", new Look("Crews", "purple-m-1", 1.80f), new Look("Crews", "purple-f-1", 1.68f)),
            ("teals", new Look("Crews", "teal-m-1", 1.80f), new Look("Crews", "teal-f-1", 1.68f)),
        };
        // Extra guard body #1 per rival crew, in CrewLooks order.
        public static readonly Look[] Wave2CrewLooks =
        {
            new("Crews", "reds-m-4", 1.80f),
            new("Crews", "blues-m-4", 1.80f),
            new("Crews", "golds-f-3", 1.68f),
            new("Crews", "green-m-2", 1.80f),
            new("Crews", "purple-m-2", 1.80f),
            new("Crews", "teal-m-2", 1.80f),
        };
        // Extra guard body #2 per rival crew, in CrewLooks order.
        // The Wave 3 Red Kings woman was delivered as reds-f-2, a name the NPC v4 Red Kings woman already uses,
        // so she is saved as reds-f-3 and the NPC v4 body stays as it was.
        public static readonly Look[] Wave3CrewLooks =
        {
            new("Crews", "reds-f-3", 1.68f),
            new("Crews", "blues-f-3", 1.68f),
            new("Crews", "golds-m-4", 1.80f),
            new("Crews", "green-f-2", 1.68f),
            new("Crews", "purple-f-2", 1.68f),
            new("Crews", "teal-f-2", 1.68f),
        };
        // Fifth guard body for the Wave 4 crews (greens, purples, teals), in CrewLooks order.
        public static readonly Look[] Wave4CrewLooks =
        {
            default,
            default,
            default,
            new("Crews", "green-m-3", 1.80f),
            new("Crews", "purple-m-3", 1.80f),
            new("Crews", "teal-m-3", 1.80f),
        };
        // NPC v4 bodies that left the first man and woman slots when Blue Hand and Gold Line got streetwear.
        public static readonly Look[] SpareCrewLooks =
        {
            new("Crews", "blues-m-3", 1.80f),
            new("Crews", "blues-f-2", 1.68f),
            new("Crews", "golds-m-3", 1.80f),
            new("Crews", "golds-f-2", 1.68f),
        };
        public static readonly string[] SpareCrewIds = { "blues", "blues", "golds", "golds" };

        // Wave 5: new bodies that bring every crew to 15 distinct members (8 men and 7 women).
        public static readonly Look[] Wave5CrewLooks =
        {
            // reds: 11
            new("Crews", "reds-m-5", 1.80f), new("Crews", "reds-m-6", 1.80f), new("Crews", "reds-m-7", 1.80f),
            new("Crews", "reds-m-8", 1.80f), new("Crews", "reds-m-9", 1.80f), new("Crews", "reds-m-10", 1.80f),
            new("Crews", "reds-f-4", 1.68f), new("Crews", "reds-f-5", 1.68f), new("Crews", "reds-f-6", 1.68f),
            new("Crews", "reds-f-7", 1.68f), new("Crews", "reds-f-8", 1.68f),
            // blues: 9
            new("Crews", "blues-m-5", 1.80f), new("Crews", "blues-m-6", 1.80f), new("Crews", "blues-m-7", 1.80f),
            new("Crews", "blues-m-8", 1.80f), new("Crews", "blues-m-9", 1.80f), new("Crews", "blues-f-4", 1.68f),
            new("Crews", "blues-f-5", 1.68f), new("Crews", "blues-f-6", 1.68f), new("Crews", "blues-f-7", 1.68f),
            // golds: 9
            new("Crews", "golds-m-5", 1.80f), new("Crews", "golds-m-6", 1.80f), new("Crews", "golds-m-7", 1.80f),
            new("Crews", "golds-m-8", 1.80f), new("Crews", "golds-m-9", 1.80f), new("Crews", "golds-f-4", 1.68f),
            new("Crews", "golds-f-5", 1.68f), new("Crews", "golds-f-6", 1.68f), new("Crews", "golds-f-7", 1.68f),
            // greens: 10
            new("Crews", "green-m-4", 1.80f), new("Crews", "green-m-5", 1.80f), new("Crews", "green-m-6", 1.80f),
            new("Crews", "green-m-7", 1.80f), new("Crews", "green-m-8", 1.80f), new("Crews", "green-f-3", 1.68f),
            new("Crews", "green-f-4", 1.68f), new("Crews", "green-f-5", 1.68f), new("Crews", "green-f-6", 1.68f),
            new("Crews", "green-f-7", 1.68f),
            // purples: 10
            new("Crews", "purple-m-4", 1.80f), new("Crews", "purple-m-5", 1.80f), new("Crews", "purple-m-6", 1.80f),
            new("Crews", "purple-m-7", 1.80f), new("Crews", "purple-m-8", 1.80f), new("Crews", "purple-f-3", 1.68f),
            new("Crews", "purple-f-4", 1.68f), new("Crews", "purple-f-5", 1.68f), new("Crews", "purple-f-6", 1.68f),
            new("Crews", "purple-f-7", 1.68f),
            // teals: 10
            new("Crews", "teal-m-4", 1.80f), new("Crews", "teal-m-5", 1.80f), new("Crews", "teal-m-6", 1.80f),
            new("Crews", "teal-m-7", 1.80f), new("Crews", "teal-m-8", 1.80f), new("Crews", "teal-f-3", 1.68f),
            new("Crews", "teal-f-4", 1.68f), new("Crews", "teal-f-5", 1.68f), new("Crews", "teal-f-6", 1.68f),
            new("Crews", "teal-f-7", 1.68f),
            // orange: 12
            new("Crews", "orange-m-9", 1.80f), new("Crews", "orange-m-4", 1.80f), new("Crews", "orange-m-5", 1.80f),
            new("Crews", "orange-m-6", 1.80f), new("Crews", "orange-m-7", 1.80f), new("Crews", "orange-m-8", 1.80f),
            new("Crews", "orange-f-2", 1.68f), new("Crews", "orange-f-3", 1.68f), new("Crews", "orange-f-4", 1.68f),
            new("Crews", "orange-f-5", 1.68f), new("Crews", "orange-f-6", 1.68f), new("Crews", "orange-f-7", 1.68f),
        };
        public static readonly string[] Wave5CrewIds =
        {
            "reds", "reds", "reds", "reds", "reds", "reds", "reds", "reds", "reds", "reds",
            "reds", "blues", "blues", "blues", "blues", "blues", "blues", "blues", "blues", "blues",
            "golds", "golds", "golds", "golds", "golds", "golds", "golds", "golds", "golds", "greens",
            "greens", "greens", "greens", "greens", "greens", "greens", "greens", "greens", "greens", "purples",
            "purples", "purples", "purples", "purples", "purples", "purples", "purples", "purples", "purples", "teals",
            "teals", "teals", "teals", "teals", "teals", "teals", "teals", "teals", "teals", "orange",
            "orange", "orange", "orange", "orange", "orange", "orange", "orange", "orange", "orange", "orange",
            "orange",
        };
        /// <summary>Every unique guard body a crew can wear, male and female. Bat copies are not extra faces.</summary>
        public static Look[] GuardLooks(string crew)
        {
            switch (crew)
            {
                case "reds":
                    return new[] { CrewLooks[0].man, CrewLooks[0].woman, Wave2CrewLooks[0], Wave3CrewLooks[0], Wave5CrewLooks[0], Wave5CrewLooks[1], Wave5CrewLooks[2], Wave5CrewLooks[3], Wave5CrewLooks[4], Wave5CrewLooks[5], Wave5CrewLooks[6], Wave5CrewLooks[7], Wave5CrewLooks[8], Wave5CrewLooks[9], Wave5CrewLooks[10] };
                case "blues":
                    return new[] { CrewLooks[1].man, CrewLooks[1].woman, Wave2CrewLooks[1], Wave3CrewLooks[1], SpareCrewLooks[0], SpareCrewLooks[1], Wave5CrewLooks[11], Wave5CrewLooks[12], Wave5CrewLooks[13], Wave5CrewLooks[14], Wave5CrewLooks[15], Wave5CrewLooks[16], Wave5CrewLooks[17], Wave5CrewLooks[18], Wave5CrewLooks[19] };
                case "golds":
                    return new[] { CrewLooks[2].man, CrewLooks[2].woman, Wave2CrewLooks[2], Wave3CrewLooks[2], SpareCrewLooks[2], SpareCrewLooks[3], Wave5CrewLooks[20], Wave5CrewLooks[21], Wave5CrewLooks[22], Wave5CrewLooks[23], Wave5CrewLooks[24], Wave5CrewLooks[25], Wave5CrewLooks[26], Wave5CrewLooks[27], Wave5CrewLooks[28] };
                case "greens":
                    return new[] { CrewLooks[3].man, CrewLooks[3].woman, Wave2CrewLooks[3], Wave3CrewLooks[3], Wave4CrewLooks[3], Wave5CrewLooks[29], Wave5CrewLooks[30], Wave5CrewLooks[31], Wave5CrewLooks[32], Wave5CrewLooks[33], Wave5CrewLooks[34], Wave5CrewLooks[35], Wave5CrewLooks[36], Wave5CrewLooks[37], Wave5CrewLooks[38] };
                case "purples":
                    return new[] { CrewLooks[4].man, CrewLooks[4].woman, Wave2CrewLooks[4], Wave3CrewLooks[4], Wave4CrewLooks[4], Wave5CrewLooks[39], Wave5CrewLooks[40], Wave5CrewLooks[41], Wave5CrewLooks[42], Wave5CrewLooks[43], Wave5CrewLooks[44], Wave5CrewLooks[45], Wave5CrewLooks[46], Wave5CrewLooks[47], Wave5CrewLooks[48] };
                case "teals":
                    return new[] { CrewLooks[5].man, CrewLooks[5].woman, Wave2CrewLooks[5], Wave3CrewLooks[5], Wave4CrewLooks[5], Wave5CrewLooks[49], Wave5CrewLooks[50], Wave5CrewLooks[51], Wave5CrewLooks[52], Wave5CrewLooks[53], Wave5CrewLooks[54], Wave5CrewLooks[55], Wave5CrewLooks[56], Wave5CrewLooks[57], Wave5CrewLooks[58] };
                case "locals":
                    return LocalsTurfLooks;
                case "orange":
                    return new[] { OrangeLooks[0], OrangeLooks[1], OrangeHoodie, Wave5CrewLooks[59], Wave5CrewLooks[60], Wave5CrewLooks[61], Wave5CrewLooks[62], Wave5CrewLooks[63], Wave5CrewLooks[64], Wave5CrewLooks[65], Wave5CrewLooks[66], Wave5CrewLooks[67], Wave5CrewLooks[68], Wave5CrewLooks[69], Wave5CrewLooks[70] };
                default:
                    return new Look[0];
            }
        }
        // NPC v4: the four other bodies a player can pick. In the project, not yet selectable in the game.
        public static readonly Look[] PlayerLooks =
        {
            new("Player", "player-f-1", 1.68f), new("Player", "player-m-2", 1.78f), new("Player", "player-m-3", 1.80f), new("Player", "player-f-4", 1.66f),
        };
        // Locals (neutral turf): three bespoke bodies under Crews, converted through Sovereign Assets.
        // They replace the grey ped-m-2, ped-m-1, ped-m-1 as the opening muggers and the Locals turf
        // defenders. The last one holds the bat. Files stand about 1.90 m and are fitted to these heights.
        public static readonly Look[] LocalsLooks =
        {
            new("Crews", "locals-m-1", 1.80f),
            new("Crews", "locals-f-1", 1.68f),
            new("Crews", "locals-m-2", 1.80f),
        };
        // Full 15-body Locals turf defender pool: the original 3, Wave 1 locals-m-3, and all 11 Wave 4 Locals.
        public static readonly Look[] LocalsTurfLooks =
        {
            new("Crews", "locals-m-1", 1.80f),
            new("Crews", "locals-f-1", 1.68f),
            new("Crews", "locals-m-2", 1.80f),
            new("Crews", "locals-m-3", 1.80f),
            new("Crews", "locals-f-2", 1.68f),
            new("Crews", "locals-f-3", 1.68f),
            new("Crews", "locals-f-4", 1.68f),
            new("Crews", "locals-f-5", 1.68f),
            new("Crews", "locals-f-6", 1.68f),
            new("Crews", "locals-f-7", 1.68f),
            new("Crews", "locals-m-4", 1.80f),
            new("Crews", "locals-m-5", 1.80f),
            new("Crews", "locals-m-6", 1.80f),
            new("Crews", "locals-m-7", 1.80f),
            new("Crews", "locals-m-8", 1.80f),
        };
        // Phase 2 Orange streetwear. Two bespoke bodies under Crews, with their own base color and normal
        // next to the FBX (no derived dye). Both files stand about 1.80 m. She is brought to 1.68 m in the
        // game, same idea as the other crews. The dyed player meshes are not guards.
        public static readonly Look[] OrangeLooks =
        {
            new("Crews", "orange-rp-m-1", 1.80f),
            new("Crews", "orange-rp-f-1", 1.68f),
        };

        /// <summary>An inactive body kept under the map. Traffic and the role pick copy it.</summary>
        static GameObject ParkedBody(string name, Look look, float x)
        {
            var body = Character(name, new Vector3(x, -40f, 0f), 0f, look, true);
            var id = body.AddComponent<LookId>();
            id.slug = look.prefix;
            body.SetActive(false);
            return body;
        }

        public static GameObject Character(string name, Vector3 at, float yaw, Look look, bool body)
        {
            var root = new GameObject(name);
            root.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
            var cc = root.AddComponent<CharacterController>();
            // the controller rests its capsule one skin width above the ground: put the capsule bottom that far
            // above the root so the root (and the soles, below) sit on the sidewalk, not 6 cm over it
            cc.height = 1.8f; cc.radius = 0.3f; cc.skinWidth = 0.03f; cc.center = new Vector3(0, 0.9f + cc.skinWidth, 0); cc.stepOffset = 0.35f;
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(look.Fbx);
            if (fbx == null) { Debug.LogError($"[GameBuilder] missing {look.Fbx}, using the player model"); fbx = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerBuilder.PlayerFbx); }
            var model = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            model.name = "Model"; model.transform.SetParent(root.transform, false);
            var anim = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
            anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(PlayerBuilder.ControllerPath);
            anim.applyRootMotion = false; anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            var mat = LookMaterial(look);
            foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                r.sharedMaterial = mat;
                r.renderingLayerMask |= 2u;   // 2: the character fill light
                // keep offscreen skinning on until the height fit: ModelHeight reads renderer bounds, and those
                // bounds are the posed body only while the mesh is skinned every frame
                r.updateWhenOffscreen = true;
            }
            if (LegFix.Cut.ContainsKey(look.prefix)) foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>()) r.sharedMesh = LegFix.Apply(r, look.prefix);
            if (look.dir == "Peds" && System.Array.IndexOf(ArmFixed, look.prefix) >= 0) foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>()) r.sharedMesh = ArmFix(r, look.prefix);
            // NPC v3: every file comes at 1.80 m, so each one is brought to its own height here (the women
            // 1.66 and 1.70, the older men 1.72 and 1.76); before, only a file more than a tenth off was rescaled
            float h = ModelHeight(model);
            if (h > 0.1f && Mathf.Abs(h - look.height) > 0.01f * look.height) model.transform.localScale *= look.height / h;
            // NPCs skip the offscreen skinning pass after the height fit. Pad local bounds so a walk, punch or
            // knockdown still covers the posed body when the camera turns.
            foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                r.updateWhenOffscreen = false;
                var lb = r.localBounds; lb.Expand(1.6f); r.localBounds = lb;
            }
            // no shift by the bind pose mesh: Humanoid places the hips from the clip and the avatar's own leg
            // length, so the soles meet the root as they do for the player (a shift by the old bent-leg bind
            // pose sank the feet and bent the knees)
            if (body)
            {
                var nb = root.AddComponent<NpcBody>(); nb.animator = anim; nb.model = model.transform;
                nb.restLean = RestLean(anim, root.transform);
            }
            return root;
        }

        static readonly System.Collections.Generic.Dictionary<string, Mesh> armFixed = new();

        /// <summary>v75e (Matthew: the pedestrians' arms are fused to their shirts). The auto rig weighted the
        /// torso's flanks, from the armpit down, to the upper arm bones, so with the arms down at the sides the
        /// shirt's sides went with the arms and filled the gap between arm and body. On a copy of the mesh, the
        /// arm chain's weight on the flank (below the armpit by more than a fifth of the upper arm, and no farther
        /// out than the shoulder joint plus a quarter of it) moves to the spine bone at that height, faded in over
        /// half an upper arm so no crease shows. Arms and hands keep their weights. The FBX is not touched.</summary>
        static Mesh ArmFix(SkinnedMeshRenderer r, string key)
        {
            var src = r.sharedMesh; if (src == null) return src;
            if (armFixed.TryGetValue(key, out var done) && done != null) return done;
            var bones = r.bones; var bind = src.bindposes;
            int B(string n) { for (int i = 0; i < bones.Length; i++) if (bones[i] != null && bones[i].name.EndsWith(n)) return i; return -1; }
            Vector3 P(int i) => bind[i].inverse.GetColumn(3);
            int hips = B(":Hips"), head = B(":Head"), lA = B(":LeftArm"), lF = B(":LeftForeArm"), rA = B(":RightArm");
            var spineIds = new[] { hips, B(":Spine"), B(":Spine1"), B(":Spine2") }.Where(i => i >= 0).ToArray();
            if (hips < 0 || head < 0 || lA < 0 || lF < 0 || rA < 0 || spineIds.Length == 0) { Debug.LogWarning($"[GameBuilder] {key}: no Mixamo arm bones, arms left as they are"); return src; }
            var up = (P(head) - P(hips)).normalized; float L = (P(lF) - P(lA)).magnitude;
            float drop = 0.2f * L, fade = 0.47f * L, reach = 0.24f * L, edge = 0.2f * L;
            var mesh = Object.Instantiate(src); mesh.name = src.name + " (arms apart)";
            // The four v3 locals carry hang correctives. Keep those shapes on the separated mesh.
            if (src.blendShapeCount > 0 && mesh.blendShapeCount != src.blendShapeCount) CopyBlendShapes(src, mesh);
            var v = mesh.vertices; var per = mesh.GetBonesPerVertex().ToArray(); var all = mesh.GetAllBoneWeights().ToArray();
            var outW = new System.Collections.Generic.List<BoneWeight1>(all.Length + 64); var outN = new byte[per.Length];
            int moved = 0, k = 0;
            bool[] chainL = new bool[bones.Length], chainR = new bool[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] == null) continue; var n = bones[i].name;
                chainL[i] = n.Contains(":LeftArm") || n.Contains(":LeftForeArm") || n.Contains(":LeftHand");
                chainR[i] = n.Contains(":RightArm") || n.Contains(":RightForeArm") || n.Contains(":RightHand");
            }
            for (int vi = 0; vi < per.Length; vi++)
            {
                var ws = new System.Collections.Generic.List<BoneWeight1>();
                for (int j = 0; j < per[vi]; j++) ws.Add(all[k + j]);
                k += per[vi];
                foreach (var (a, chain) in new[] { (lA, chainL), (rA, chainR) })
                {
                    var A = P(a); var axis = P(hips) + Vector3.Project(A - P(hips), up);
                    var outDir = Vector3.ProjectOnPlane(A - axis, up).normalized; float aLat = Vector3.Dot(A - axis, outDir);
                    float dz = Vector3.Dot(v[vi] - A, up), lat = Vector3.Dot(v[vi] - axis, outDir);
                    if (lat <= 0f || dz > -drop || lat > aLat + reach) continue;
                    float f = Mathf.Clamp01((-dz - drop) / fade) * Mathf.Clamp01((aLat + reach - lat) / edge);
                    if (f <= 0f) continue;
                    float take = 0f;
                    for (int j = 0; j < ws.Count; j++) if (chain[ws[j].boneIndex]) { var w = ws[j]; take += w.weight * f; w.weight *= 1f - f; ws[j] = w; }
                    if (take <= 0f) continue;
                    float h = Vector3.Dot(v[vi] - P(hips), up); int sp = spineIds.OrderBy(i => Mathf.Abs(Vector3.Dot(P(i) - P(hips), up) - h)).First();
                    int at = ws.FindIndex(w => w.boneIndex == sp);
                    if (at >= 0) { var w = ws[at]; w.weight += take; ws[at] = w; } else ws.Add(new BoneWeight1 { boneIndex = sp, weight = take });
                    moved++;
                }
                ws = ws.Where(w => w.weight > 1e-4f).OrderByDescending(w => w.weight).Take(4).ToList();
                float sum = ws.Sum(w => w.weight); if (sum <= 0f) sum = 1f;
                for (int j = 0; j < ws.Count; j++) { var w = ws[j]; w.weight /= sum; ws[j] = w; }
                outN[vi] = (byte)ws.Count; outW.AddRange(ws);
            }
            using (var na = new Unity.Collections.NativeArray<byte>(outN, Unity.Collections.Allocator.Temp))
            using (var nw = new Unity.Collections.NativeArray<BoneWeight1>(outW.ToArray(), Unity.Collections.Allocator.Temp))
                mesh.SetBoneWeights(na, nw);
            System.IO.Directory.CreateDirectory("Assets/Art/Meshes/Characters");
            string path = $"Assets/Art/Meshes/Characters/{key}-arms-apart.asset";
            AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(mesh, path);
            Debug.Log($"[GameBuilder] {key}: {moved} flank vertices moved off the arm bones onto the spine (upper arm {L:0.000} mesh units)");
            armFixed[key] = mesh; return mesh;
        }

        static void CopyBlendShapes(Mesh src, Mesh dst)
        {
            dst.ClearBlendShapes();
            var dv = new Vector3[src.vertexCount];
            var dn = new Vector3[src.vertexCount];
            var dt = new Vector3[src.vertexCount];
            for (int s = 0; s < src.blendShapeCount; s++)
            {
                string name = src.GetBlendShapeName(s);
                int frames = src.GetBlendShapeFrameCount(s);
                for (int f = 0; f < frames; f++)
                {
                    src.GetBlendShapeFrameVertices(s, f, dv, dn, dt);
                    dst.AddBlendShapeFrame(name, src.GetBlendShapeFrameWeight(s, f), dv, dn, dt);
                }
            }
        }

        public static float ModelBottom(GameObject model)
        {
            var rs = model.GetComponentsInChildren<SkinnedMeshRenderer>();
            if (rs.Length == 0) return model.transform.position.y;
            var b = rs[0].bounds; foreach (var r in rs.Skip(1)) b.Encapsulate(r.bounds);
            return b.min.y;
        }

        /// <summary>Forward lean of the rest pose, hips to neck, in degrees (positive leans forward).</summary>
        public static float RestLean(Animator anim, Transform root)
        {
            if (anim == null || !anim.isHuman) return 0;
            var hips = anim.GetBoneTransform(HumanBodyBones.Hips); var neck = anim.GetBoneTransform(HumanBodyBones.Neck);
            if (hips == null || neck == null) return 0;
            var v = Vector3.ProjectOnPlane(neck.position - hips.position, root.right);
            return Vector3.SignedAngle(Vector3.up, v, root.right);
        }

        public static float ModelHeight(GameObject model)
        {
            var rs = model.GetComponentsInChildren<SkinnedMeshRenderer>();
            if (rs.Length == 0) return 0;
            var b = rs[0].bounds; foreach (var r in rs.Skip(1)) b.Encapsulate(r.bounds);
            return b.size.y;
        }

        public static Shader CharacterShader()
        {
            var s = Shader.Find("StreetEmpire/Character");
            if (s == null) { Debug.LogError("[GameBuilder] StreetEmpire/Character is missing, characters stay on URP Lit"); s = Shader.Find("Universal Render Pipeline/Lit"); }
            return s;
        }

        static Material LookMaterial(Look look)
        {
            string dir = "Assets/Art/Materials/Characters"; System.IO.Directory.CreateDirectory(dir);
            string p = $"{dir}/{look.prefix}.mat";
            var shader = CharacterShader();
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, p); }
            m.shader = shader;
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(look.Albedo));
            m.SetColor("_BaseColor", Color.white);
            var n = AssetDatabase.LoadAssetAtPath<Texture2D>(look.Normal);
            m.SetTexture("_BumpMap", n);
            m.SetFloat("_BumpScale", 1f);
            m.SetFloat("_Smoothness", ClothSmoothness);
            m.SetFloat("_SpecWeight", ClothSpec);
            // Skinned meshes do not GPU-instance. Instancing on the material keeps them out of the SRP batcher.
            m.enableInstancing = false;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>The yellow marker at a job's target and at each race start. It was a flat yellow cylinder 2.2 m
        /// across at one strength from foot to top, and read as a yellow box standing in the street (phone, build
        /// 3d083a5). Now a beam of light: an open tube 1.5 m across, bright at the ground and gone by the top, added
        /// to the picture so it never darkens what is behind it.</summary>
        static Transform Marker(Transform parent)
        {
            const string dir = "Assets/Art/Generated";
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets/Art", "Generated");
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{dir}/marker-tube.asset");
            if (mesh == null)
            {
                // the built in cylinder's size (1 across, 2 tall, middle at the origin) without its caps
                const int Sides = 20; var v = new Vector3[(Sides + 1) * 2]; var uv = new Vector2[v.Length]; var tri = new int[Sides * 6];
                for (int k = 0; k <= Sides; k++)
                {
                    float a = k / (float)Sides * Mathf.PI * 2f; var o = new Vector3(Mathf.Cos(a) * 0.5f, 0f, Mathf.Sin(a) * 0.5f);
                    v[k * 2] = o + Vector3.down; v[k * 2 + 1] = o + Vector3.up; uv[k * 2] = new Vector2(k / (float)Sides, 0f); uv[k * 2 + 1] = new Vector2(k / (float)Sides, 1f);
                }
                for (int k = 0; k < Sides; k++) { int a = k * 2, t = k * 6; tri[t] = a; tri[t + 1] = a + 1; tri[t + 2] = a + 2; tri[t + 3] = a + 2; tri[t + 4] = a + 1; tri[t + 5] = a + 3; }
                mesh = new Mesh { name = "marker-tube", vertices = v, uv = uv, triangles = tri }; mesh.RecalculateNormals(); mesh.RecalculateBounds();
                AssetDatabase.CreateAsset(mesh, $"{dir}/marker-tube.asset");
            }
            var fade = AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/marker-fade.asset");
            if (fade == null)
            {
                const int H = 64; fade = new Texture2D(4, H, TextureFormat.RGBA32, false) { name = "marker-fade", wrapMode = TextureWrapMode.Clamp };
                var px = new Color[4 * H];
                for (int y = 0; y < H; y++) { float t = (y + 0.5f) / H, a = Mathf.Pow(1f - t, 1.7f); for (int x = 0; x < 4; x++) px[y * 4 + x] = new Color(1f, 1f, 1f, a); }
                fade.SetPixels(px); fade.Apply(false, false); AssetDatabase.CreateAsset(fade, $"{dir}/marker-fade.asset");
            }
            var m = new GameObject("Marker", typeof(MeshFilter), typeof(MeshRenderer)); m.GetComponent<MeshFilter>().sharedMesh = mesh;
            m.transform.SetParent(parent); m.transform.localScale = new Vector3(1.5f, 3.5f, 1.5f);
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/Marker.mat");
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(mat, "Assets/Art/Materials/Marker.mat"); }
            mat.SetFloat("_Surface", 1); mat.SetFloat("_Blend", 2);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat("_ZWrite", 0); mat.SetFloat("_Cull", 0f); mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            mat.SetTexture("_BaseMap", fade); mat.SetColor("_BaseColor", new Color(1f, 0.82f, 0.2f, 0.42f));
            EditorUtility.SetDirty(mat);
            var r = m.GetComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            // the tube's pivot is its middle; a child keeps the base on the ground
            var holder = new GameObject("Marker").transform; holder.SetParent(parent);
            m.transform.SetParent(holder); m.transform.localPosition = new Vector3(0, 3.5f, 0);
            return holder;
        }

        static Transform Bag(Transform parent)
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube); b.name = "Bag";
            Object.DestroyImmediate(b.GetComponent<Collider>());
            b.transform.SetParent(parent); b.transform.localScale = new Vector3(0.55f, 0.32f, 0.36f);
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/Bag.mat");
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, "Assets/Art/Materials/Bag.mat"); }
            mat.SetColor("_BaseColor", new Color(0.32f, 0.2f, 0.12f)); EditorUtility.SetDirty(mat);
            b.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return b.transform;
        }

        static GameHud Hud(MissionRunner runner, MuggerOpening opening)
        {
            var canvas = GameObject.Find("HUD");
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var hud = canvas.AddComponent<GameHud>(); hud.mission = runner; hud.opening = opening;

            Text T(string name, Vector2 anchor, Vector2 pos, Vector2 size, int fs, TextAnchor align)
            {
                var r = PlayerBuilder.Rect(name, canvas.transform, anchor, anchor, pos, size); r.pivot = anchor;
                var t = r.gameObject.AddComponent<Text>(); t.font = font; t.fontSize = fs; t.alignment = align; t.color = Color.white; t.raycastTarget = false;
                // v73: a tight 1 px underlay (the 1.5 px gray copy still read as a ghost against a bright sky)
                var o = t.gameObject.AddComponent<Shadow>(); o.effectColor = new Color(0, 0, 0, 0.6f); o.effectDistance = new Vector2(1f, -1f);
                return t;
            }
            // the web #hud column, top right, at 1.5x its 1280 px sizes (the canvas is 1920 wide)
            var right = Vector2.one;
            // v73: a soft dark backing behind the column so FISTS, the money and Rep read on a bright sky without
            // relying on the shadow (made first, so it draws behind the text)
            var back = PlayerBuilder.Rect("HUD Backing", canvas.transform, right, right, new Vector2(-14, -6), new Vector2(440, 226)); back.pivot = right;
            var backImg = back.gameObject.AddComponent<Image>(); backImg.color = new Color(6 / 255f, 5 / 255f, 4 / 255f, 0.92f);   // v75b: UI blends in linear, so 0.74 still read pale gray by day backImg.raycastTarget = false;
            hud.clock = T("Clock", right, new Vector2(-30, -14), new Vector2(300, 40), 33, TextAnchor.UpperRight); hud.clock.color = new Color32(0xee, 0xee, 0xee, 255);
            hud.weapon = T("Weapon", right, new Vector2(-30, -52), new Vector2(300, 30), 22, TextAnchor.UpperRight); hud.weapon.color = new Color32(0xdd, 0xdd, 0xdd, 255);
            hud.cash = T("Cash", right, new Vector2(-30, -78), new Vector2(400, 52), 45, TextAnchor.UpperRight); hud.cash.color = new Color32(0xf4, 0xe6, 0xc4, 255);
            hud.heatLabel = T("Heat", right, new Vector2(-30 - 5 * 24 - 8, -136), new Vector2(120, 28), 20, TextAnchor.UpperRight);
            hud.heatLabel.text = "HEAT";
            hud.stars = new Image[5];
            for (int i = 0; i < 5; i++)
            {
                var r = PlayerBuilder.Rect($"Heat Bar {i + 1}", canvas.transform, right, right, new Vector2(-30 - (4 - i) * 24, -132), new Vector2(28, 30));
                r.pivot = right;
                var img = r.gameObject.AddComponent<Image>(); img.raycastTarget = false; img.sprite = HudArt.Bar(false);
                hud.stars[i] = img;
            }
            var hp = PlayerBuilder.Rect("Health", canvas.transform, right, right, new Vector2(-30, -172), new Vector2(225, 15)); hp.pivot = right;
            var hpBack = hp.gameObject.AddComponent<Image>(); hpBack.color = new Color32(0x33, 0, 0, 255); hpBack.raycastTarget = false;
            hp.gameObject.AddComponent<Outline>().effectColor = Color.black;
            var fill = PlayerBuilder.Rect("Fill", hp, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); fill.pivot = Vector2.zero;
            hud.hpFill = fill.gameObject.AddComponent<Image>(); hud.hpFill.color = new Color32(0xee, 0x33, 0x33, 255); hud.hpFill.raycastTarget = false;
            hud.sub = T("Rep and Turf", right, new Vector2(-30, -194), new Vector2(400, 30), 21, TextAnchor.UpperRight); hud.sub.color = new Color32(0xcc, 0xcc, 0xcc, 255);

            // under the radar: the job line, then the shift list under it, then the onboarding box.
            // The job line wraps inside its own box so it cannot cover the list on a tall phone.
            hud.objective = T("Objective", new Vector2(0, 1), new Vector2(GameHud.ObjectiveX, GameHud.ObjectiveY), new Vector2(GameHud.ObjectiveW, GameHud.ObjectiveH), 26, TextAnchor.UpperLeft);
            hud.objective.horizontalOverflow = HorizontalWrapMode.Wrap;
            hud.objective.verticalOverflow = VerticalWrapMode.Truncate;
            Object.DestroyImmediate(hud.objective.GetComponent<Shadow>());
            var ol = hud.objective.gameObject.AddComponent<Outline>(); ol.effectColor = new Color(0, 0, 0, 0.85f); ol.effectDistance = new Vector2(2f, -2f);
            hud.daily = T("Daily Shift", new Vector2(0, 1), new Vector2(GameHud.ObjectiveX, GameHud.DailyY), new Vector2(GameHud.ObjectiveW, GameHud.DailyH), 22, TextAnchor.UpperLeft);
            hud.daily.color = new Color(1f, 0.95f, 0.82f);
            hud.daily.horizontalOverflow = HorizontalWrapMode.Wrap;
            hud.daily.verticalOverflow = VerticalWrapMode.Overflow;
            var box = PlayerBuilder.Rect("Onboarding", canvas.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(GameHud.ObjectiveX - 2f, GameHud.OnboardingY), new Vector2(560, 50)); box.pivot = new Vector2(0, 1);
            var bg = box.gameObject.AddComponent<Image>(); bg.color = new Color(10 / 255f, 8 / 255f, 6 / 255f, 0.62f); bg.raycastTarget = false;
            var edge = PlayerBuilder.Rect("Edge", box, Vector2.zero, new Vector2(0, 1), Vector2.zero, new Vector2(5, 0)); edge.pivot = Vector2.zero;
            var ei = edge.gameObject.AddComponent<Image>(); ei.color = new Color32(0xff, 0xcc, 0x33, 255); ei.raycastTarget = false;
            var tr = PlayerBuilder.Rect("Text", box, Vector2.zero, Vector2.one, new Vector2(10, 0), new Vector2(-24, 0));
            hud.onboarding = tr.gameObject.AddComponent<Text>(); hud.onboarding.font = font; hud.onboarding.fontSize = 23; hud.onboarding.supportRichText = true;
            hud.onboarding.alignment = TextAnchor.MiddleLeft; hud.onboarding.color = Color.white; hud.onboarding.raycastTarget = false;
            hud.onboardingBox = box.gameObject; box.gameObject.SetActive(false);

            // the message strip across the top (job briefs, the scuffle lines, BUSTED), bold #fc6 on a dark band
            // v75: it ran under the top right panel in the fight shot. It now spans only the gap between the radar
            // (ends 324 px in) and the panel (454 px from the right edge) at any screen width, and the text
            // wraps and shrinks to fit instead of running under either.
            var band = PlayerBuilder.Rect("Message Band", canvas.transform, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, Vector2.zero);
            band.pivot = new Vector2(0.5f, 1); band.offsetMin = new Vector2(344, -12 - 64); band.offsetMax = new Vector2(-474, -12);
            var bandImg = band.gameObject.AddComponent<Image>(); bandImg.color = new Color(0, 0, 0, 0.6f); bandImg.raycastTarget = false;
            hud.messageBox = band.gameObject;
            hud.message = T("Message", new Vector2(0.5f, 1), Vector2.zero, Vector2.zero, 27, TextAnchor.MiddleCenter);
            var mr = hud.message.rectTransform; mr.SetParent(band, false); mr.anchorMin = Vector2.zero; mr.anchorMax = Vector2.one; mr.offsetMin = new Vector2(12, 2); mr.offsetMax = new Vector2(-12, -2);
            hud.message.horizontalOverflow = HorizontalWrapMode.Wrap; hud.message.resizeTextForBestFit = true; hud.message.resizeTextMinSize = 16; hud.message.resizeTextMaxSize = 27;
            hud.message.fontStyle = FontStyle.Bold;
            // the build label moves to the bottom right, out of the radar's way
            var ver = T("BuildLabel", new Vector2(1, 0), new Vector2(-24, 16), new Vector2(500, 30), 18, TextAnchor.LowerRight);
            ver.color = new Color(1, 1, 1, 0.55f); ver.text = BuildLabel.Fallback; ver.gameObject.AddComponent<BuildLabel>();
            return hud;
        }
    }
}
