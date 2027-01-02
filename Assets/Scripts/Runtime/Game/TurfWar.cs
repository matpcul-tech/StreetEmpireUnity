// The turf loop in the town: runs the Turf sim (Assets/Scripts/Sim/Turf.cs) for the district's blocks and puts
// bodies on it where the player is. Guards stand in the middle of their block and come for you when you walk in;
// knock them all down and stay on the block for captureTime to take it. Your blocks pile up a stash you pocket
// by walking onto them, rivals raid them (a warning first), and USE on a block you hold buys the next thing it
// needs: a guard (100), bats for the guards (80), the build up (200).
// Turf is implied (Matthew, Nov 22): no ring on the ground and none at anyone's feet. A block is somebody's
// because their people stand on it; the crew colors are on the radar.
// Bodies only exist on the block the player is on. Everything else is the sim's counts.
using System.Collections.Generic;
using System.Linq;
using StreetEmpire.Boot;
using StreetEmpire.Player;
using StreetEmpire.Sim;
using StreetEmpire.Sim.Data;
using StreetEmpire.UI;
using UnityEngine;
using UnityEngine.UI;

namespace StreetEmpire.Game
{
    public class TurfWar : MonoBehaviour
    {
        public static TurfWar Instance { get; private set; }
        /// <summary>Keep the turf between launches (PlayerPrefs). Off in the Editor so tests and scene builds always start clean.</summary>
#if UNITY_EDITOR
        public static bool Persist = false;
#else
        public static bool Persist = true;
#endif
        /// <summary>Tests that check exact cash or the message line (the job, the scuffle) turn the turf loop off before the scene loads.</summary>
        public static bool AutoStart = true;
        public const string SaveKey = "turf.v1";

        [Header("Baked by GameBuilder")]
        public WorldFile world;
        public int[] blockIds = new int[0];
        public Vector3[] centers = new Vector3[0];         // Unity space, same order as blockIds
        public string[] crewIds = new string[0], crewNames = new string[0];
        public Color[] crewColors = new Color[0];
        public GameObject[] templates = new GameObject[0]; // inactive brawler bodies; the last one holds a bat
        // NPC v4: each rival crew's own bodies, three per crew in crewTemplateIds order (man, woman, man with a bat).
        // Blue Hand wears blue-rp-m-1 and blue-rp-f-1. Gold Line wears gold-rp-m-1 and gold-rp-f-1. Red Kings stay on the v4 bodies.
        public GameObject[] crewTemplates = new GameObject[0];
        public string[] crewTemplateIds = new string[0];
        // The player's guards when no crew is picked, or the crew is orange.
        // orange-rp-m-1, orange-rp-f-1, then orange-rp-m-1 again with a bat (GameBuilder).
        // Red, blue, and gold reuse that crew's own templates.
        public GameObject[] youTemplates = new GameObject[0];
        // Wave A: each rival crew's boss, in crewTemplateIds order. He stands guard on his crew's last block.
        public GameObject[] crewBossTemplates = new GameObject[0];
        // Wave 2: one more body for each rival crew, in crewTemplateIds order. It stands in for that crew's man
        // every third time a rival guard or raider without a bat is picked. Your own guards keep their crew set.
        public GameObject[] crewExtraTemplates = new GameObject[0];
        // Wave 3: one more body for each rival crew, in crewTemplateIds order.
        public GameObject[] crewWave3Templates = new GameObject[0];
        // Wave 4: fifth body for the new rival crews (greens, purples, teals), in crewTemplateIds order.
        public GameObject[] crewWave4Templates = new GameObject[0];
        // Extra guard bodies that are not in the wave slots above. Blue Hand and Gold Line keep their NPC v4 pair.
        public GameObject[] crewSpareTemplates = new GameObject[0];
        public string[] crewSpareIds = new string[0];
        // Wave 5: more bodies per crew, each tagged with its crew in crewWave5Ids.
        public GameObject[] crewWave5Templates = new GameObject[0];
        public string[] crewWave5Ids = new string[0];
        public float bossHp = 150f;
        public Text prompt;
        public GameHud hud; public Minimap radar; public MissionRunner job; public MuggerOpening opening; public ArmGuards arm;
        public long seed = 1;

        public TurfState State { get; private set; }
        /// <summary>The block whose ground the player stands on (inside its sidewalk), -1 for none.</summary>
        public int ZoneBlock { get; private set; } = -1;
        public int NearBlock { get; private set; } = -1;
        public int GuardBodies => bodies.Count(b => !b.raider && !b.friendly);
        public int RaiderBodies => bodies.Count(b => b.raider);
        public int FriendlyBodies => bodies.Count(b => b.friendly);

        class Body { public GameObject go; public Health hp; public int block, slot; public string crew; public bool raider, friendly, gone; }
        readonly List<Body> bodies = new();
        readonly Dictionary<string, ShuffleBag> bags = new();
        readonly Dictionary<string, List<GameObject>> pools = new();
        float syncT, saveT; int spawnSerial;

        void Awake()
        {
            Instance = this;
            if (arm != null) arm.enabled = false;   // its one purchase is part of the buy prompt here
            if (prompt) prompt.gameObject.SetActive(false);
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            var s = GameSession.Instance;
            State = Persist ? Load() : null;
            if (State == null) State = Turf.Create(world, blockIds, Turf.TownStarts(world, blockIds), seed, s != null ? s.cash : 150);
            else if (s != null) { s.cash = State.Crew(Turf.You).cash; s.rep = State.Crew(Turf.You).rep; }
            NameBlocks(); Paint();
        }

        /// <summary>A rival on each of the other three corners of the district (the first block is yours).</summary>
        Dictionary<string, int> RivalStarts()
        {
            var d = new Dictionary<string, int>();
            if (blockIds.Length < 4) return d;
            int g = world.grid; int minX = blockIds.Min(i => i % g), maxX = blockIds.Max(i => i % g), minZ = blockIds.Min(i => i / g), maxZ = blockIds.Max(i => i / g);
            int Id(int x, int z) => z * g + x;
            var corners = new[] { Id(maxX, maxZ), Id(maxX, minZ), Id(minX, maxZ), Id(minX, minZ) }.Where(i => i != blockIds[0] && blockIds.Contains(i)).ToArray();
            for (int i = 0; i < corners.Length && i < Turf.Rivals.Length; i++) d[Turf.Rivals[i]] = corners[i];
            return d;
        }

        /// <summary>Start the turf over (a new game).</summary>
        public void NewGame()
        {
            foreach (var b in bodies) if (b.go != null) Destroy(b.go);
            bodies.Clear();
            bags.Clear();
            pools.Clear();
            var s = GameSession.Instance;
            State = Turf.Create(world, blockIds, Turf.TownStarts(world, blockIds), seed, s != null ? s.cash : 150);
            PlayerPrefs.DeleteKey(SaveKey); NameBlocks(); Paint();
            if (JobBoard.Instance != null) JobBoard.Instance.NewGame();
            if (SideHustles.Instance != null) SideHustles.Instance.NewGame();
            if (StreetCalls.Instance != null) StreetCalls.Instance.NewGame();
            if (StreetDice.Instance != null) StreetDice.Instance.NewGame();
        }

        /// <summary>A block with a shop anyone can read from the street is called after it. The names were dealt from
        /// world.json's list by number, so a gas station paid out as "Night Club" (phone, build 1dc9528).</summary>
        public static string ShopName(string model)
        {
            if (string.IsNullOrEmpty(model)) return null;
            if (model.Contains("gas")) return "Gas Station";
            if (model.Contains("tire") || model.Contains("garage")) return "Tire Shop";
            if (model.Contains("pawn")) return "Pawn Shop";
            if (model.Contains("barber")) return "Barber Shop";
            if (model.Contains("laundromat")) return "Laundromat";
            if (model.Contains("liquor")) return "Liquor Store";
            if (model.Contains("takeout")) return "Takeout";
            if (model.Contains("bodega")) return "Bodega";
            return null;
        }

        void NameBlocks()
        {
            if (State == null) return;
            var seen = new Dictionary<int, string>();
            foreach (var m in FindObjectsByType<StreetEmpire.City.BuildingMarker>(FindObjectsSortMode.None))
            {
                string n = ShopName(m.model); if (n == null) continue;
                // the gas station and the tire shop are the biggest things on a block: they win over a corner store
                if (!seen.TryGetValue(m.blockId, out var had) || n == "Gas Station" || (n == "Tire Shop" && had != "Gas Station")) seen[m.blockId] = n;
            }
            foreach (var b in State.blocks) if (seen.TryGetValue(b.id, out var name)) b.hustle = name;
        }

        TurfState Load()
        {
            string j = PlayerPrefs.GetString(SaveKey, "");
            if (string.IsNullOrEmpty(j)) return null;
            try
            {
                var st = JsonUtility.FromJson<TurfState>(j);
                if (st == null || st.blocks == null || st.blocks.Count > blockIds.Length || st.over == "win") return null;
                // a save from the smaller town keeps its turf: the new land joins it
                if (st.blocks.Count < blockIds.Length && !Turf.Extend(world, st, blockIds)) return null;
                foreach (int id in blockIds) if (st.Block(id) == null) return null;
                if (st.Crew(Turf.You) == null) return null;
                st.events = new List<TurfEvent>();
                foreach (var b in st.blocks) if (string.IsNullOrEmpty(b.capBy)) b.capBy = null;   // JSON keeps no nulls
                Turf.EnsureCrews(st);
                return st;
            }
            catch (System.Exception) { return null; }
        }

        public void Save()
        {
            if (!Persist || State == null) return;
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(State)); PlayerPrefs.Save();
        }

        void OnApplicationPause(bool paused) { if (paused) Save(); }
        void OnApplicationQuit() => Save();

        public int IndexOf(int blockId) => System.Array.IndexOf(blockIds, blockId);
        public Vector3 Center(int blockId) { int i = IndexOf(blockId); return i >= 0 ? centers[i] : Vector3.zero; }
        public string CrewName(string id) { int i = System.Array.IndexOf(crewIds, id); return i >= 0 ? crewNames[i] : id; }
        public Color CrewColor(string id) { int i = System.Array.IndexOf(crewIds, id); return i >= 0 ? crewColors[i] : Color.gray; }

        static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

        void Update()
        {
            var s = GameSession.Instance; if (s == null || s.player == null || State == null || !AutoStart) return;
            float dt = Time.deltaTime;
            var p = s.player.transform.position;
            var user = s.player.GetComponent<VehicleUser>();
            bool inCar = user != null && user.Car != null;

            // where the player is: near which block (its lots and sidewalks: bodies show), and on which block's own
            // ground, inside the sidewalk (that is what holds or takes it; not from a car, and not while down, and
            // not by walking past on the sidewalk)
            float half = world.block / 2f + 4f, lot = world.block / 2f - 1f; int near = -1, zone = -1;
            for (int i = 0; i < centers.Length; i++)
            {
                float dx = Mathf.Abs(p.x - centers[i].x), dz = Mathf.Abs(p.z - centers[i].z);
                if (dx < half && dz < half) near = blockIds[i];
                if (!inCar && !s.IsDown && dx < lot && dz < lot) zone = blockIds[i];
            }
            NearBlock = near; ZoneBlock = zone;

            // the session holds the player's cash and rep; the sim reads and writes them through its crew
            var you = State.Crew(Turf.You);
            you.cash = s.cash; you.rep = s.rep;
            Turf.Step(State, world, new TurfPresence { zoneBlock = zone, nearBlock = s.IsDown ? -1 : near }, dt);
            Buy(s, p, inCar);
            s.cash = you.cash; s.rep = you.rep;

            bool changed = false;
            foreach (var e in State.events) changed |= Tell(s, e);
            State.events.Clear();
            if (changed) { Paint(); Save(); }
            if ((saveT += dt) > 20f) { saveT = 0; Save(); }

            if ((syncT -= dt) <= 0) { syncT = 0.25f; Sync(s, p); }
            if (hud != null)
            {
                hud.turfOwned = State.Owned(Turf.You); hud.turfTotal = State.blocks.Count;
                float pile = 0f; foreach (var b in State.blocks) if (b.owner == Turf.You) pile += b.stash;
                hud.turfStash = Mathf.FloorToInt(pile);
            }
        }

        /// <summary>One event from the sim as a line on screen. True when block ownership changed.</summary>
        bool Tell(GameSession s, TurfEvent e)
        {
            var b = e.block >= 0 ? State.Block(e.block) : null; string hustle = b != null ? b.hustle : "";
            bool crew = PlayingShift.IsCrew();
            void Line(string text, float seconds) { if (crew) s.Say(text, seconds); }
            switch (e.type)
            {
                case "stash": if (e.amount >= 10) Line($"Collected ${e.amount} from {hustle}.", 2.5f); return false;
                case "cleared": if (e.crew != Turf.You) Line($"{hustle} is clear. Stay on the block to take it.", 3f); return false;
                case "capture":
                    if (e.crew == Turf.You) { Line($"{hustle} is yours." + (e.amount > 0 ? $" +${e.amount} from the stash." : ""), 4f); if (crew && opening != null) opening.TookBlock(); }
                    else if (e.from == Turf.You) Line($"{CrewName(e.crew)} took {hustle} from you.", 4f);
                    else if (e.block == NearBlock) Line($"{CrewName(e.crew)} took {hustle}.", 3f);
                    return true;
                case "raid": Line($"{CrewName(e.crew)} are gathering to " + (Peace.On ? "take" : "hit") + $" {hustle}. {Mathf.RoundToInt(world.raidGather)}s out.", 4f); return false;
                case "raidGo": Line($"{CrewName(e.crew)} are " + (Peace.On ? "moving in on" : "hitting") + $" {hustle} now.", 3.5f); return false;
                case "raidBeaten": if (e.from == Turf.You) Line($"{hustle} held. {CrewName(e.crew)} are gone.", 3.5f); return false;
                case "recruit": Line($"A guard is on {hustle}. -${e.amount}", 2.5f); return false;
                case "arm": Line($"Guards on {hustle} got " + (Peace.On ? "radios and more nerve" : "bats and more health") + $". -${e.amount}", 3f); return false;
                case "build": Line($"{hustle} is built up. It earns double. -${e.amount}", 3f); return false;
                case "win": Line("The town is yours. Every block.", 8f); return false;
            }
            return false;
        }

        float bayT;
        /// <summary>How many times a garage has fixed and resprayed the player's car.</summary>
        public int GarageJobs { get; private set; }
        /// <summary>The buy prompt on a block you hold, and the count while you hold a block you are taking.</summary>
        void Buy(GameSession s, Vector3 p, bool inCar)
        {
            string text = "";
            var zb = ZoneBlock >= 0 ? State.Block(ZoneBlock) : null;
            if (zb != null && zb.owner != Turf.You)
            {
                bool raiders = zb.hasRaid && zb.raid.eta <= 0 && zb.raid.n > 0;
                if (zb.guards > 0) text = $"{zb.guards} guard{(zb.guards > 1 ? "s" : "")} still on {zb.hustle}" + (Peace.On ? ". Stand your ground" : "");
                else if (raiders) text = $"{CrewName(zb.raid.crew)} are " + (Peace.On ? "crowding" : "fighting over") + $" {zb.hustle}";
                else text = $"Holding {zb.hustle}   {Mathf.Max(0f, world.captureTime - zb.capT):0.0}s";
            }
            var nb = NearBlock >= 0 ? State.Block(NearBlock) : null;
            string buy = text.Length == 0 && !inCar && !s.IsDown ? Turf.NextBuy(nb) : null;
            if (buy != null)
            {
                bool nearUnc = job != null && job.Stage == MissionRunner.State.Offered && job.giver != null && Flat(p, job.giver.position) < job.talkRange;
                bool nearCar = false;
                var user = s.player.GetComponent<VehicleUser>();
                if (user != null) foreach (var c in FindObjectsByType<StreetEmpire.Vehicles.CarController>(FindObjectsSortMode.None)) if (!c.hasDriver && (c.transform.position - p).sqrMagnitude < user.enterRange * user.enterRange) { nearCar = true; break; }
                if (nearUnc || nearCar) buy = null;
            }
            // Crew keeps the block, the guards, and the dice. Other shifts do not see those lines.
            if (!PlayingShift.IsCrew()) { text = ""; buy = null; }
            else
            {
                var dice = StreetDice.Instance;
                if (dice != null && dice.Near) { buy = null; if (text.Length == 0) text = dice.Prompt; }
            }
            // the pawn shop's counter (fun audit 7, then web parity): at its door the prompt and the USE press sell
            // what this customer most needs: patching up, the bat, armor
            var fists = s.player.GetComponent<PlayerCombat>(); var body = s.playerHealth;
            string item = fists != null && body != null && fists.bat != null && fists.bat.range > 0f ? WeaponShop.Pick(body.hp, body.max, fists.Weapon, body.armor) : null;
            if (text.Length == 0 && !inCar && !s.IsDown && item != null && WeaponShop.Near(p)
                && !(job != null && job.Stage == MissionRunner.State.Offered && job.giver != null && Flat(p, job.giver.position) < job.talkRange))
            {
                buy = null; int price = WeaponShop.Cost(world, item);
                text = $"{(ArmGuards.Touch ? "USE" : "E")}  {WeaponShop.Label(item)} (${price})";
                if (PlayerControls.Instance != null && PlayerControls.Instance.UsePressed)
                {
                    if (s.cash < price) s.Say($"Need ${price}.", 2.5f);
                    else
                    {
                        s.cash -= price;
                        if (item == "patch") { body.Restore(); s.Say($"Patched up. -${price}", 3f); }
                        else if (item == "bat") { fists.Give("bat"); s.Say($"Bat in hand. It hits harder and reaches farther. -${price}", 3.5f); }
                        else { body.armor = WeaponShop.ArmorPoints; s.Say($"Armor on. It takes the hits first. -${price}", 3.5f); }
                    }
                }
            }
            // web parity: the garage. Pull a car up in front of the auto garage and hold still: it is fixed and
            // resprayed, and the heat on it is gone. No button: USE in a car is the door.
            var seat = s.player.GetComponent<VehicleUser>(); var ride = seat != null ? seat.Car : null;
            if (text.Length == 0 && ride != null && !s.IsDown && WeaponShop.AtBay(p) && (ride.hp < ride.stats.hp * 0.95f || s.heat > 0.5f))
            {
                if (s.cash < WeaponShop.GarageCost) { text = $"Garage: fix and respray is ${WeaponShop.GarageCost}"; bayT = 0f; }
                else if (Mathf.Abs(ride.Speed) > 1.5f) { text = $"Garage: stop here to fix and respray (${WeaponShop.GarageCost})"; bayT = 0f; }
                else
                {
                    bayT += Time.deltaTime; text = "Garage: hold still...";
                    if (bayT >= 1.2f)
                    {
                        bayT = 0f; s.cash -= WeaponShop.GarageCost; ride.hp = ride.stats.hp; s.heat = 0f; GarageJobs++;
                        s.Say($"Fixed and resprayed. The heat is off. -${WeaponShop.GarageCost}", 3.5f);
                    }
                }
            }
            else bayT = 0f;
            if (ChopScene.Active) text = "";   // USE belongs to the car in the shop: it must not buy a guard for the street above
            else if (buy != null)
            {
                int cost = Turf.Cost(world, buy);
                string what = buy == "recruit" ? "Hire a guard" : buy == "arm" ? Peace.On ? "Equip guards" : "Arm guards" : "Build up " + nb.hustle;
                text = $"{(ArmGuards.Touch ? "USE" : "E")}  {what} (${cost})";
                if (PlayerControls.Instance != null && PlayerControls.Instance.UsePressed)
                {
                    bool ok = buy == "recruit" ? Turf.Recruit(State, world, nb.id) : buy == "arm" ? Turf.Arm(State, world, nb.id) : Turf.Build(State, world, nb.id);
                    if (!ok) s.Say($"Need ${cost}.", 2.5f);
                }
            }
            if (prompt) { prompt.gameObject.SetActive(text.Length > 0); if (text.Length > 0) prompt.text = text; }
        }

        // ---- bodies ----

        void Sync(GameSession s, Vector3 p)
        {
            for (int i = bodies.Count - 1; i >= 0; i--) if (bodies[i].go == null || bodies[i].gone) bodies.RemoveAt(i);
            foreach (var b in State.blocks)
            {
                var c = Center(b.id);
                bool here = NearBlock == b.id;
                // Offline play culls past 60 m. A dedicated room keeps posts out to the staff radius
                // so 1 to 3 players still have guards on the nearby blocks.
                float keep = CityPopulation.HoldOpen ? CityPopulation.StaffRadius : 60f;
                bool far = Flat(p, c) > keep;
                var mine = bodies.Where(x => x.block == b.id).ToList();
                // a block that changed hands, or that the player has left behind: its bodies go
                foreach (var x in mine)
                    if (far || (!x.raider && x.crew != b.owner)) Dismiss(x, far);
                if (far) continue;

                var guards = mine.Where(x => !x.raider && !x.gone).ToList();
                int posted = 0;
                if (CityPopulation.HoldOpen)
                {
                    for (int i = 0; i < bodies.Count; i++)
                        if (bodies[i].go != null && !bodies[i].gone && !bodies[i].raider) posted++;
                }
                bool roomFull = CityPopulation.HoldOpen && posted >= CityPopulation.FullGuards;
                bool staff = here || (CityPopulation.HoldOpen && b.guards > 0 && !roomFull);
                if (staff && guards.Count < b.guards)
                {
                    int free = 0; while (free < Posts.Length - 1 && guards.Any(g => g.slot == free)) free++;   // the first post nobody stands at
                    SpawnGuard(b, c, free);
                }
                else if (guards.Count > b.guards) Dismiss(guards[guards.Count - 1], false);

                var raiders = mine.Where(x => x.raider && !x.gone).ToList();
                bool fight = b.owner == Turf.You && b.hasRaid && b.raid.eta <= 0 && here && !s.IsDown;
                int want = fight ? b.raid.n : 0;
                if (raiders.Count < want) SpawnRaider(b, c, raiders.Count);
                else if (raiders.Count > want) Dismiss(raiders[raiders.Count - 1], false);
            }
        }

        void Dismiss(Body x, bool quiet)
        {
            if (x.gone) return;
            x.gone = true;
            if (x.go == null) return;
            var br = x.go.GetComponent<Brawler>();
            if (quiet || br == null) Destroy(x.go); else br.leave = true;   // a brawler runs off, then removes himself
        }

        /// <summary>The boss of a rival crew, or null. He is on the block when it is the only one his crew has left.</summary>
        GameObject BossOn(TurfBlock b)
        {
            int k = System.Array.IndexOf(crewTemplateIds, b.owner);
            if (k < 0 || k >= crewBossTemplates.Length || crewBossTemplates[k] == null) return null;
            return State.Owned(b.owner) == 1 ? crewBossTemplates[k] : null;
        }

        /// <summary>The body a guard of this crew would wear. Your crew follows the team you picked.</summary>
        public GameObject TemplateFor(string crew, bool bat) => ChooseBody(crew, bat, null);

        /// <summary>Radar color for a block owner. Your blocks use the team you picked, the player orange when you have not picked one.</summary>
        public Color Tint(string owner) => owner == Turf.You ? Yours() : CrewColor(owner);

        Color Yours()
        {
            string chosen = PlayerCrew.WearId(PlayerCrew.Current());
            if (!string.IsNullOrEmpty(chosen) && crewIds != null && crewColors != null)
            {
                int i = System.Array.IndexOf(crewIds, chosen);
                if (i >= 0 && i < crewColors.Length) return crewColors[i];
            }
            return CrewColor(Turf.You);
        }

        public void ApplyCrewColors() => Paint();

        /// <summary>Deterministic per-block, per-slot template index. Guarantees distinct templates for slots on the
        /// same block (for slot &lt; poolSize) and spreads choices across adjacent blocks.</summary>
        public static int PickTemplateIndex(int poolSize, int blockId, int slot)
        {
            if (poolSize <= 1) return 0;
            int start = ((blockId * 5 + (blockId / 9) * 3) % poolSize + poolSize) % poolSize;
            return (start + Mathf.Abs(slot)) % poolSize;
        }

        GameObject Make(Vector3 at, Vector3 face, float hp, bool bat, string name, string crew, GameObject forced = null, int blockId = -1, int slot = 0)
        {
            if (Peace.On) bat = false;
            var pick = ChooseBody(crew, bat, forced, blockId, slot);
            if (pick == null) return null;
            face.y = 0;
            var go = Instantiate(pick, new Vector3(at.x, 0.3f, at.z), face.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(face) : Quaternion.identity);
            go.name = name;
            var h = go.GetComponent<Health>(); h.max = h.hp = hp;
            if (bat) CrewSpawnLook.AttachBat(go, BatSource(crew));
            CrewSpawnLook.Apply(go, ++spawnSerial);
            return go;
        }

        // A rival crew wears its own bodies. Your guards wear the crew you picked.
        // Orange, and a new game that has not picked a crew, keep the orange set. Locals pull across all 15 Locals bodies.
        GameObject ChooseBody(string crew, bool bat, GameObject forced, int blockId = -1, int slot = 0)
        {
            if (forced != null) return forced;
            var pool = PoolFor(crew);
            if (pool == null || pool.Count == 0) return BatSource(crew);
            int idx = BagFor(crew, pool.Count).Next();
            return pool[idx];
        }

        /// <summary>How many unique unarmed bodies this crew can wear.</summary>
        public int RosterCount(string crew)
        {
            var pool = PoolFor(crew);
            return pool != null ? pool.Count : 0;
        }

        /// <summary>The body this crew wears that goes by this name ("reds-m-3"), or its first one.</summary>
        public GameObject Wearing(string crew, string slug)
        {
            var pool = PoolFor(crew); if (pool == null || pool.Count == 0) return null;
            foreach (var g in pool) { var r = g != null ? g.GetComponentInChildren<SkinnedMeshRenderer>(true) : null; if (r != null && r.sharedMaterial != null && r.sharedMaterial.name.StartsWith(slug)) return g; }
            return pool[0];
        }

        List<GameObject> PoolFor(string crew)
        {
            string wear = WearKey(crew);
            if (pools.TryGetValue(wear, out var had) && had != null && had.Count > 0) return had;
            var pool = new List<GameObject>(8);
            int k = crewTemplateIds != null ? System.Array.IndexOf(crewTemplateIds, wear) : -1;
            if (k >= 0 && crewTemplates != null && crewTemplates.Length >= (k + 1) * 3)
            {
                AddUnique(pool, crewTemplates[k * 3]);
                AddUnique(pool, crewTemplates[k * 3 + 1]);
                if (crewExtraTemplates != null && k < crewExtraTemplates.Length) AddUnique(pool, crewExtraTemplates[k]);
                if (crewWave3Templates != null && k < crewWave3Templates.Length) AddUnique(pool, crewWave3Templates[k]);
                if (crewWave4Templates != null && k < crewWave4Templates.Length) AddUnique(pool, crewWave4Templates[k]);
                if (crewSpareTemplates != null && crewSpareIds != null)
                {
                    int n = System.Math.Min(crewSpareTemplates.Length, crewSpareIds.Length);
                    for (int i = 0; i < n; i++) if (crewSpareIds[i] == wear) AddUnique(pool, crewSpareTemplates[i]);
                }
                if (crewWave5Templates != null && crewWave5Ids != null)
                {
                    int n = System.Math.Min(crewWave5Templates.Length, crewWave5Ids.Length);
                    for (int i = 0; i < n; i++) if (crewWave5Ids[i] == wear) AddUnique(pool, crewWave5Templates[i]);
                }
            }
            else if ((crew == Turf.You || wear == Turf.You || wear == "orange") && youTemplates != null && youTemplates.Length > 0)
            {
                int n = youTemplates.Length;
                int last = n > 1 ? n - 1 : n;
                for (int i = 0; i < last; i++) AddUnique(pool, youTemplates[i]);
            }
            else if (templates != null && templates.Length > 0)
            {
                int last = templates.Length > 1 ? templates.Length - 1 : templates.Length;
                for (int i = 0; i < last; i++) AddUnique(pool, templates[i]);
            }
            if (pool.Count > 0) pools[wear] = pool;
            return pool;
        }

        ShuffleBag BagFor(string crew, int count)
        {
            string wear = WearKey(crew);
            if (bags.TryGetValue(wear, out var bag) && bag != null && bag.Count == count) return bag;
            uint bagSeed = (uint)(this.seed * 16777619L + wear.GetHashCode());
            if (bagSeed == 0) bagSeed = 1u;
            bag = new ShuffleBag(count, bagSeed);
            bags[wear] = bag;
            return bag;
        }

        string WearKey(string crew)
        {
            if (crew == Turf.You)
            {
                string chosen = PlayerCrew.WearId(PlayerCrew.Current());
                if (!string.IsNullOrEmpty(chosen)) return chosen;
                return "orange";
            }
            return string.IsNullOrEmpty(crew) ? Turf.Locals : crew;
        }

        GameObject BatSource(string crew)
        {
            string wear = WearKey(crew);
            int k = crewTemplateIds != null ? System.Array.IndexOf(crewTemplateIds, wear) : -1;
            if (k >= 0 && crewTemplates != null && crewTemplates.Length >= (k + 1) * 3) return crewTemplates[k * 3 + 2];
            if ((crew == Turf.You || wear == "orange") && youTemplates != null && youTemplates.Length > 0) return youTemplates[youTemplates.Length - 1];
            if (templates != null && templates.Length > 0) return templates[templates.Length - 1];
            return null;
        }

        static void AddUnique(List<GameObject> pool, GameObject body)
        {
            if (body == null) return;
            string id = LookId.Of(body);
            for (int i = 0; i < pool.Count; i++) if (LookId.Of(pool[i]) == id) return;
            pool.Add(body);
        }

        static readonly Vector3[] Posts = { new Vector3(2.6f, 0, 2f), new Vector3(-2.8f, 0, -1.6f), new Vector3(-2.8f, 0, 6f) };

        void SpawnGuard(TurfBlock b, Vector3 c, int slot)
        {
            // posts in the backyard, clear of what PropBuilder.Backyards puts there (the fence down the middle,
            // the two palms, the barrel and the air conditioner)
            var off = Posts[slot % Posts.Length];
            var dir = off.normalized;
            var post = c + off;
            bool friendly = b.owner == Turf.You, bat = b.armed;
            // the first man on a crew's last block is its boss: more to knock down, and no bat
            var boss = !friendly && slot == 0 ? BossOn(b) : null;
            var go = boss != null
                ? Make(post, dir, bossHp, false, $"{CrewName(b.owner)} boss ({b.hustle})", b.owner, boss, b.id, slot)
                : Make(post, dir, 60f + (b.armed ? world.upgradeHp : 0f), bat, $"{CrewName(b.owner)} guard ({b.hustle})", b.owner, null, b.id, slot);
            if (go == null) return;
            var body = new Body { go = go, hp = go.GetComponent<Health>(), block = b.id, slot = slot, crew = b.owner, friendly = friendly };
            var br = go.GetComponent<Brawler>();
            if (friendly)
            {
                // not a brawler: he never comes for the player
                if (br != null) DestroyImmediate(br);
                var g = go.AddComponent<TurfGuard>(); g.post = post; g.look = dir;
            }
            else if (br != null) { br.posted = true; br.post = post; br.bat = bat; br.style = slot % 2 == 0 ? Brawler.Style.Rush : Brawler.Style.Flank; }
            go.SetActive(true);
            body.hp.KnockedOut += _ => Down(body);
            bodies.Add(body);
        }

        void SpawnRaider(TurfBlock b, Vector3 c, int slot)
        {
            // they come in off the street on the side they set out from
            var from = Center(b.raid.from) - c; from.y = 0;
            var dir = from.sqrMagnitude > 1f ? from.normalized : Vector3.forward;
            var side = Vector3.Cross(Vector3.up, dir);
            var at = c + dir * (world.block / 2f + 1f) + side * ((slot - 1.5f) * 1.8f);
            var go = Make(at, -dir, 60f, slot == 3, $"{CrewName(b.raid.crew)} raider ({b.hustle})", b.raid.crew);
            if (go == null) return;
            var body = new Body { go = go, hp = go.GetComponent<Health>(), block = b.id, crew = b.raid.crew, raider = true };
            var br = go.GetComponent<Brawler>();
            if (br != null) { br.bat = slot == 3; br.style = slot % 2 == 0 ? Brawler.Style.Rush : Brawler.Style.Flank; }
            go.SetActive(true);
            body.hp.KnockedOut += _ => Down(body);
            bodies.Add(body);
        }

        /// <summary>A rival went down (a guard, a raider, or a man a job put on the street): crew id and the body.</summary>
        public event System.Action<string, GameObject> CrewDown;

        /// <summary>A rival for a job (JobBoard): a man who comes for the player, or a boss who holds a spot until
        /// the player is close. He is no part of the turf sim: nobody's guard count changes when he falls.</summary>
        public Health SpawnHostile(string crew, Vector3 at, bool boss, string name, bool posted, bool bat = false)
        {
            int k = System.Array.IndexOf(crewTemplateIds, crew);
            var forced = boss && k >= 0 && k < crewBossTemplates.Length ? crewBossTemplates[k] : null;
            var s = GameSession.Instance; var face = s != null && s.player != null ? s.player.transform.position - at : Vector3.forward;
            var go = Make(at, face, boss ? bossHp : 60f, bat && !boss, name, crew, forced);
            if (go == null) return null;
            var br = go.GetComponent<Brawler>();
            if (br != null) { br.posted = posted; br.post = at; br.bat = bat && !boss; br.style = Brawler.Style.Rush; }
            go.SetActive(true);
            var h = go.GetComponent<Health>();
            h.KnockedOut += _ => CrewDown?.Invoke(crew, go);
            return h;
        }

        /// <summary>The guard of yours who can run to trouble at a spot (callBackup in state.js): the nearest one standing
        /// within range, from a block that is right by the trouble (within near of its edge) or that keeps another guard.</summary>
        public TurfGuard BackupFor(Vector3 spot, float range, float near, out string hustle)
        {
            hustle = null; TurfGuard best = null; float bd = range * range;
            if (State == null) return null;
            foreach (var x in bodies)
            {
                if (!x.friendly || x.gone || x.go == null || x.hp == null || x.hp.Down) continue;
                var g = x.go.GetComponent<TurfGuard>(); if (g == null || !g.enabled) continue;
                var b = State.Block(x.block); int i = IndexOf(x.block); if (b == null || i < 0) continue;
                Vector3 c = centers[i]; float reach = world.block / 2f + near;
                bool ownCorner = Mathf.Abs(spot.x - c.x) < reach && Mathf.Abs(spot.z - c.z) < reach;
                if (!ownCorner && b.guards < 2) continue;
                float d = (x.go.transform.position - spot).sqrMagnitude;
                if (d < bd) { bd = d; best = g; hustle = b.hustle; }
            }
            return best;
        }

        void Down(Body x)
        {
            if (x.gone || State == null) return;
            x.gone = true;   // he is on the ground now; the sim hears about it once
            if (!x.friendly) CrewDown?.Invoke(x.crew, x.go);
            if (x.raider) Turf.RaiderDown(State, x.block);
            else if (x.friendly) { var b = State.Block(x.block); if (b != null && b.guards > 0) b.guards--; }
            else Turf.GuardDown(State, x.block);
        }

        // ---- what you see ----

        Color shownTint;
        bool shown;

        /// <summary>Block owners on the radar: a dot in the crew's color on each block.</summary>
        void Paint()
        {
            if (radar == null || State == null) return;
            radar.turfAt = centers;
            var mine = Yours();
            var colors = new Color[blockIds.Length];
            for (int i = 0; i < blockIds.Length; i++)
            {
                string owner = State.Block(blockIds[i]).owner;
                colors[i] = owner == Turf.You ? mine : CrewColor(owner);
            }
            radar.turfColor = colors;
            if (shown && shownTint == mine) return;
            shown = true;
            shownTint = mine;
            radar.UseTint(mine);
        }
    }
}
