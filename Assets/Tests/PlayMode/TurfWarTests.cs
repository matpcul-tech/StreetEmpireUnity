// The turf loop in the town (TurfWar): your own guard on your block, the Locals' guards holding their posts on
// the next one, knocking them down, holding the ring, and the block changing hands on the HUD.
using System.Collections;
using System.Linq;
using NUnit.Framework;
using StreetEmpire.Boot;
using StreetEmpire.Game;
using StreetEmpire.Sim;
using StreetEmpire.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    [PrebuildSetup(typeof(SceneSetup))]
    public class TurfWarTests
    {
        [SetUp] public void ClearTeam() { PlayerCrew.Clear(); LookChoice.Clear(); OnlineArrival.Clear(); }
        [TearDown] public void Reset() { MuggerOpening.AutoStart = false; Time.timeScale = 1f; TurfWar.AutoStart = true; PlayerCrew.Clear(); LookChoice.Clear(); OnlineArrival.Clear(); }

        [UnityTest]
        public IEnumerator TakeTheBlockNextDoor()
        {
            MuggerOpening.AutoStart = false; TurfWar.AutoStart = true; Time.timeScale = 1f;
            SceneManager.LoadScene("Eastside");
            yield return null; yield return null; yield return null;
            var s = GameSession.Instance; var turf = TurfWar.Instance; var hud = Object.FindFirstObjectByType<GameHud>();
            Assert.IsNotNull(s, "session"); Assert.IsNotNull(turf, "turf"); Assert.IsNotNull(turf.State, "turf state");
            Assert.AreEqual(49, turf.State.blocks.Count); Assert.AreEqual(1, turf.State.Owned(Turf.You));
            Assert.AreEqual("reds", turf.State.Block(60).owner, "a rival on each far corner of the town");
            Assert.AreEqual("blues", turf.State.Block(6).owner); Assert.AreEqual("golds", turf.State.Block(54).owner);
            Assert.AreEqual(16, turf.templates.Length, "15 unarmed Locals bodies plus the bat template");
            var localMats = turf.templates.Take(15).Select(t => t.GetComponentInChildren<SkinnedMeshRenderer>(true).sharedMaterial.name).ToArray();
            CollectionAssert.AreEqual(new[] {
                "locals-m-1", "locals-f-1", "locals-m-2", "locals-m-3",
                "locals-f-2", "locals-f-3", "locals-f-4", "locals-f-5", "locals-f-6", "locals-f-7",
                "locals-m-4", "locals-m-5", "locals-m-6", "locals-m-7", "locals-m-8",
            }, localMats, "all 15 Locals turf defenders are wired");
            Assert.AreEqual(18, turf.crewTemplates.Length, "three bodies for each of the six rival crews");
            CollectionAssert.AreEqual(new[] { "reds", "blues", "golds", "greens", "purples", "teals" }, turf.crewTemplateIds);
            foreach (var k in Turf.Rivals)
                Assert.GreaterOrEqual(turf.State.Owned(k), 4, $"{k} starts with a multi-block neighborhood");
            Assert.Less(turf.State.Owned(Turf.Locals), turf.State.blocks.Count / 2, "grey Locals own well under half the map");
            Assert.IsTrue(turf.crewTemplates.All(x =>
            {
                string id = turf.crewTemplateIds[System.Array.IndexOf(turf.crewTemplates, x) / 3];
                string prefix = id == "blues" ? "blue-rp-" : id == "golds" ? "gold-rp-" : id == "greens" ? "green-" : id == "purples" ? "purple-" : id == "teals" ? "teal-" : id + "-";
                return x != null && x.GetComponent<Brawler>() != null && x.GetComponentInChildren<SkinnedMeshRenderer>(true).sharedMaterial.name.StartsWith(prefix);
            }), "each crew wears its own bodies");
            var streetCrew = turf.crewTemplates.Where(x => { var n = x.GetComponentInChildren<SkinnedMeshRenderer>(true).sharedMaterial.name; return n.StartsWith("blue-rp-") || n.StartsWith("gold-rp-"); }).Select(x => x.GetComponentInChildren<SkinnedMeshRenderer>(true).sharedMaterial).ToArray();
            CollectionAssert.AreEqual(new[] { "blue-rp-m-1", "blue-rp-f-1", "blue-rp-m-1", "gold-rp-m-1", "gold-rp-f-1", "gold-rp-m-1" }, streetCrew.Select(m => m.name).ToArray());
            Assert.IsTrue(streetCrew.All(m => m != null && m.shader.name == "StreetEmpire/Character" && m.GetTexture("_BaseMap") != null && m.GetTexture("_BumpMap") != null), "blue and gold crews use CharacterCloth with their own maps");
            Assert.AreEqual(15, turf.RosterCount("reds"), "Red Kings unarmed roster");
            Assert.AreEqual(15, turf.RosterCount("blues"), "Blue Hand unarmed roster");
            Assert.AreEqual(15, turf.RosterCount("golds"), "Gold Line unarmed roster");
            Assert.AreEqual(15, turf.RosterCount("greens"));
            Assert.AreEqual(15, turf.RosterCount("purples"));
            Assert.AreEqual(15, turf.RosterCount("teals"));
            Assert.AreEqual(15, turf.RosterCount(Turf.Locals), "Locals unarmed roster");
            foreach (var crew in Turf.Rivals.Concat(new[] { Turf.Locals }))
            {
                int n = turf.RosterCount(crew);
                string prev = null;
                var seen = new System.Collections.Generic.HashSet<string>();
                for (int i = 0; i < n * 8; i++)
                {
                    var body = turf.TemplateFor(crew, false);
                    Assert.IsNotNull(body, crew);
                    string slug = LookId.Of(body);
                    if (n > 1) Assert.AreNotEqual(prev, slug, crew + " repeated " + slug + " back to back");
                    seen.Add(slug);
                    prev = slug;
                }
                Assert.AreEqual(n, seen.Count, crew + " never used every roster body");
            }
            var c0 = turf.Center(0);
            s.player.Teleport(c0 + new Vector3(0, 0.3f, 12f), 180f);
            yield return null; yield return null;
            Assert.AreEqual(0, turf.NearBlock, "on your own block");
            StringAssert.Contains("Turf 1/49", hud.sub.text);

            // your guard is on your block, and he is not a brawler
            float t = 0; while (turf.FriendlyBodies < 1 && t < 3f) { t += Time.deltaTime; yield return null; }
            Assert.AreEqual(1, turf.FriendlyBodies, "your guard stands on your block");
            Assert.AreEqual(0, Brawler.All.Count, "your own guard never comes for you");
            Assert.AreEqual(16, turf.youTemplates.Length, "15 Orange bodies, then orange-rp-m-1 holds the bat");
            var orangeMats = turf.youTemplates.Select(t => t.GetComponentInChildren<SkinnedMeshRenderer>(true).sharedMaterial).ToArray();
            CollectionAssert.AreEqual(new[] { "orange-rp-m-1", "orange-rp-f-1", "orange-rp-m-3", "orange-m-2", "orange-m-4", "orange-m-5", "orange-m-6", "orange-m-7", "orange-m-8", "orange-f-2", "orange-f-3", "orange-f-4", "orange-f-5", "orange-f-6", "orange-f-7", "orange-rp-m-1" }, orangeMats.Select(m => m.name).ToArray());
            Assert.IsTrue(orangeMats.All(m => m != null && m.shader.name == "StreetEmpire/Character" && m.GetTexture("_BaseMap") != null && m.GetTexture("_BumpMap") != null), "orange crew uses CharacterCloth with its own maps");
            var mine = Object.FindObjectsByType<TurfGuard>(FindObjectsSortMode.None);
            Assert.IsTrue(mine.Length > 0 && mine.All(g => g.GetComponentInChildren<SkinnedMeshRenderer>(true).sharedMaterial.name.StartsWith("orange-")), "your guards wear the orange streetwear, not a dyed player mesh");

            // onto the Car Wash block, out on its sidewalk: the two Locals show up and hold their posts
            var c = turf.Center(1);
            s.player.Teleport(c + new Vector3(0, 0.3f, 21f), 180f);
            t = 0; while (turf.GuardBodies < 2 && t < 4f) { t += Time.deltaTime; yield return null; }
            Assert.AreEqual(1, turf.NearBlock);
            Assert.AreEqual(2, turf.GuardBodies, "two guards on the block");
            Assert.AreEqual(2, Brawler.All.Count(b => b.posted));
            var carWashMats = Brawler.All.Where(b => b.posted).Select(b => b.GetComponentInChildren<SkinnedMeshRenderer>(true).sharedMaterial.name).ToArray();
            Assert.AreEqual(2, carWashMats.Distinct().Count(), "the two Locals guards on the same block are distinct people");
            yield return new WaitForSeconds(0.5f);
            Assert.IsFalse(Brawler.All.Any(b => b.Alerted), "they hold their posts while you stay off the middle");
            Assert.AreEqual(Turf.Locals, turf.State.Block(1).owner);

            // knock them down, then hold the block (no ring: anywhere on its own ground, inside the sidewalk)
            foreach (var b in Brawler.All.ToArray()) b.GetComponent<Health>().Damage(999f, s.player.gameObject);
            yield return null; yield return null;
            Assert.AreEqual(0, turf.State.Block(1).guards, "both down");
            Assert.AreEqual(0, s.Stars, "no heat for fighting a crew");
            Assert.AreEqual(-1, turf.ZoneBlock, "the sidewalk does not count as holding the block");
            Assert.AreEqual(0f, turf.State.Block(1).capT, "nothing counts from the sidewalk");
            Assert.IsNull(GameObject.Find("Turf Ring 1"), "no ring on the ground");
            Assert.IsFalse(Brawler.All.Any(b => b.transform.Find("Crew Ring") != null), "no ring at anyone's feet");
            s.player.Teleport(new Vector3(c.x + 5.5f, 0.3f, c.z - 6.2f), 0f);   // 8.3 m off the middle: on the block, outside the old 7 m ring
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(1, turf.ZoneBlock, "standing on the block");
            Assert.Greater(turf.State.Block(1).capT, 0f, "the hold is counting");
            StringAssert.Contains("Holding Car Wash", turf.prompt.text);
            yield return new WaitForSeconds(turf.world.captureTime + 0.5f);
            Assert.AreEqual(Turf.You, turf.State.Block(1).owner, "the block is yours");
            StringAssert.Contains("Car Wash is yours", s.Message);
            yield return null;
            StringAssert.Contains("Turf 2/49", hud.sub.text);
            Assert.AreEqual(25, s.rep);

            // NPC v4: on the Red Kings' corner the guards are Red Kings, not the plain bodies
            var cr = turf.Center(60);
            s.player.Teleport(cr + new Vector3(0, 0.3f, 21f), 180f);
            t = 0; while (!Brawler.All.Any(b => b.posted && b.name.StartsWith("Red Kings")) && t < 4f) { t += Time.deltaTime; yield return null; }
            var redGuards = Brawler.All.Where(b => b.posted && b.name.StartsWith("Red Kings")).ToArray();
            Assert.Greater(redGuards.Length, 0, "Red Kings guards on their block");
            // wave A: it is their only block, so the first of them is the boss, and he takes more knocking down
            Assert.AreEqual(6, turf.crewBossTemplates.Length, "a boss for each of the six rival crews");
            var boss = redGuards.FirstOrDefault(b => b.name.StartsWith("Red Kings boss"));
            // (the sim has been running: if the Red Kings took a second block by now, he is not out)
            Assert.AreEqual(turf.State.Owned("reds") == 1, boss != null, "the Red Kings boss is out exactly when this is their last block");
            if (boss != null)
            {
                Assert.AreEqual("boss-redkings", boss.GetComponentInChildren<SkinnedMeshRenderer>().sharedMaterial.name);
                Assert.AreEqual(turf.bossHp, boss.GetComponent<Health>().max, 0.01f);
            }
            Assert.IsTrue(redGuards.Where(b => b != boss).All(b => b.GetComponentInChildren<SkinnedMeshRenderer>().sharedMaterial.name.StartsWith("reds-")), "the rest wear the Red Kings bodies");
        }
    }
}
