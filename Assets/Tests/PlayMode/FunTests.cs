// The fun audit (docs/fun-audit.md), item by item as each is built: a punch shoves and holds the scene, the job
// prompt says what the job is and what it pays.
using System.Collections;
using System.Linq;
using NUnit.Framework;
using StreetEmpire.Game;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    [PrebuildSetup(typeof(SceneSetup))]
    public class FunTests
    {
        [TearDown] public void Reset() { MuggerOpening.AutoStart = false; Time.timeScale = 1f; TurfWar.AutoStart = true; CombatFx.HitStopOn = true; }

        [Test]
        public void AClosePassPaysAndATouchDoesNot()
        {
            Assert.AreEqual(0, NearMiss.Worth(1.5f, true, 5f, 0), "too slow");
            Assert.AreEqual(0, NearMiss.Worth(0.6f, true, 15f, 0), "that was a hit");
            Assert.AreEqual(0, NearMiss.Worth(3.5f, true, 15f, 0), "too wide");
            Assert.Greater(NearMiss.Worth(1.6f, true, 15f, 0), 0, "a person, a meter off the door");
            Assert.Greater(NearMiss.Worth(-2.4f, false, 15f, 0), 0, "a car, either side");
            Assert.AreEqual(0, NearMiss.Worth(1.6f, false, 15f, 0), "two cars that close have touched");
            Assert.Greater(NearMiss.Worth(1.6f, true, 15f, 2), NearMiss.Worth(1.6f, true, 15f, 0), "a run of them pays more");
            Assert.LessOrEqual(NearMiss.Worth(1.6f, true, 40f, 30), 25, "capped");
        }

        [Test]
        public void TheCounterSellsWhatIsNeededAndArmorTakesTheHitsFirst()
        {
            Assert.AreEqual("patch", WeaponShop.Pick(40f, 100f, "fists", 0f), "hurt comes first");
            Assert.AreEqual("bat", WeaponShop.Pick(100f, 100f, "fists", 0f));
            Assert.AreEqual("armor", WeaponShop.Pick(100f, 100f, "bat", 20f));
            Assert.IsNull(WeaponShop.Pick(100f, 100f, "bat", 100f), "nothing left to sell");
            var go = new GameObject("armor test"); var h = go.AddComponent<Health>(); h.armor = 30f;
            h.Damage(20f, null); Assert.AreEqual(100f, h.hp, 0.01f); Assert.AreEqual(10f, h.armor, 0.01f);
            h.Damage(25f, null); Assert.AreEqual(85f, h.hp, 0.01f, "what the armor cannot take goes through"); Assert.AreEqual(0f, h.armor, 0.01f);
            Object.DestroyImmediate(go);
        }

        [Test]
        public void TheFrameGovernorGivesPictureForRate()
        {
            Assert.IsFalse(StreetEmpire.UI.GraphicsQuality.Governor, "off in the editor and in tests: tiers stay as built");
            Assert.AreEqual(1f, StreetEmpire.UI.GraphicsQuality.Next(1f, 52f, 0, false), 1e-4f, "Ultra holds full size on a healthy 52 fps window");
            Assert.AreEqual(1f, StreetEmpire.UI.GraphicsQuality.Next(1f, 50f, 0, false), 1e-4f, "Ultra holds full size at 50 fps");
            Assert.Less(StreetEmpire.UI.GraphicsQuality.Next(1f, 44f, 0, false), 1f, "a sagging rate draws a smaller frame");
            Assert.Less(StreetEmpire.UI.GraphicsQuality.Next(1f, 31f, 0, false), StreetEmpire.UI.GraphicsQuality.Next(1f, 44f, 0, false), "a bad sag steps twice as far");
            Assert.AreEqual(0.9f, StreetEmpire.UI.GraphicsQuality.Next(0.9f, 60f, 1, false), 1e-4f, "it waits for a run of good seconds");
            Assert.Greater(StreetEmpire.UI.GraphicsQuality.Next(0.9f, 58f, 3, false), 0.9f, "a 60 Hz phone that counts 58 has room");
            Assert.AreEqual(0.9f, StreetEmpire.UI.GraphicsQuality.Next(0.9f, 60f, 6, true), 1e-4f, "and not right after a step down");
            Assert.Greater(StreetEmpire.UI.GraphicsQuality.Next(0.9f, 60f, 6, false), 0.9f, "then gives the picture back");
            Assert.AreEqual(1f, StreetEmpire.UI.GraphicsQuality.Next(1f, 60f, 9, false), 1e-4f, "never past full size");
            Assert.AreEqual(StreetEmpire.UI.GraphicsQuality.Floor, StreetEmpire.UI.GraphicsQuality.Next(StreetEmpire.UI.GraphicsQuality.Floor, 20f, 0, false), 1e-4f, "never below the floor");
            Assert.AreEqual(0.95f, StreetEmpire.UI.GraphicsQuality.Next(0.95f, 52f, 5, false), 1e-4f, "between the two it holds");
            Assert.AreEqual(0f, StreetEmpire.UI.GraphicsQuality.CharMipBias(1f), 1e-4f, "full size does not sharpen past the map");
            Assert.AreEqual(-0.55f, StreetEmpire.UI.GraphicsQuality.CharMipBias(StreetEmpire.UI.GraphicsQuality.Floor), 1e-3f, "the floor gives faces about half a mip back, and no more");
            Assert.Greater(StreetEmpire.UI.GraphicsQuality.CharMipBias(0.85f), StreetEmpire.UI.GraphicsQuality.CharMipBias(0.68f), "a milder drop asks for less");
        }

        [UnityTest]
        public IEnumerator APunchShovesAndHoldsTheScene()
        {
            MuggerOpening.AutoStart = false; TurfWar.AutoStart = false; Time.timeScale = 1f;
            SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            Assert.IsNotNull(CombatFx.Instance, "combat fx");
            Assert.IsNotNull(Object.FindFirstObjectByType<NearMiss>(), "the session counts close passes");

            // the hold: the clock drops, then comes back to what it was
            CombatFx.HitStop(0.05f);
            Assert.Less(Time.timeScale, 0.2f, "the scene holds on a hit");
            float until = Time.realtimeSinceStartup + 2f;
            while (CombatFx.Stopped && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsFalse(CombatFx.Stopped, "and lets go"); Assert.AreEqual(1f, Time.timeScale, 1e-4f, "back at full speed");

            // the shove: a body with its brain switched off is carried back along the hit, a short way
            var body = Object.FindObjectsByType<NpcBody>(FindObjectsSortMode.None).FirstOrDefault(b => b.Controller != null && b.Controller.enabled && !b.InVehicleTumble);
            Assert.IsNotNull(body, "someone on foot");
            foreach (var mb in body.GetComponents<MonoBehaviour>()) if (!(mb is NpcBody)) mb.enabled = false;
            yield return null;
            var from = body.transform.position; var dir = body.transform.right;
            body.Shove(dir, 3.6f);
            for (float t = 0; t < 0.8f; t += Time.deltaTime) yield return null;
            var moved = body.transform.position - from; moved.y = 0f;
            float along = Vector3.Dot(moved, dir);
            Assert.That(along, Is.InRange(0.15f, 0.9f), "a fist carries them back a little, not across the street");

            // the bat: baked from weapons.json, sold at a pawn shop that stands in the town, and it changes the swing
            var gs = GameSession.Instance; var combat = gs.player.GetComponent<StreetEmpire.Player.PlayerCombat>();
            Assert.AreEqual("fists", combat.Weapon); Assert.IsNotNull(combat.bat); Assert.AreEqual(34f, combat.bat.damage, 0.01f, "the bat's numbers are baked in");
            Assert.IsNotNull(combat.batProp, "the bat is in the fist"); Assert.IsFalse(combat.batProp.activeSelf, "hidden until bought");
            Assert.Greater(WeaponShop.Doors().Count, 0, "a pawn shop stands in the town");
            Assert.IsTrue(WeaponShop.Near(WeaponShop.Doors()[0] + Vector3.right), "its door is a spot on the walk");
            Assert.Greater(WeaponShop.Bays().Count, 0, "a garage stands in the town, with a spot out front to pull up on");
            Assert.IsTrue(combat.Give("bat")); Assert.AreEqual("bat", combat.Weapon);
            Assert.AreEqual(3.4f, combat.range, 0.01f); Assert.AreEqual(34f, combat.damage, 0.01f); Assert.IsTrue(combat.batProp.activeSelf, "and shown once it is");
            yield return null; yield return null;
            var hud = Object.FindFirstObjectByType<StreetEmpire.UI.GameHud>();
            if (hud != null && hud.weapon != null) Assert.AreEqual("BAT", hud.weapon.text);

            // the prompt names the job and its pay
            var board = Object.FindFirstObjectByType<JobBoard>();
            if (board != null && board.Current != null)
            {
                string offer = JobBoard.Offer(board.Current);
                StringAssert.Contains(board.Current.title, offer); StringAssert.Contains("$" + board.Current.reward, offer);
            }
        }
    }
}
