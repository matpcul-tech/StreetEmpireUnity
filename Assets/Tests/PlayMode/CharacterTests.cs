// M5: the finished models in place of the tinted placeholders, the fight clips on the shared controller,
// center lines that stop at the crossings, and the painted sedan.
using System.Collections;
using System.Linq;
using NUnit.Framework;
using StreetEmpire.Game;
using StreetEmpire.Player;
using StreetEmpire.Vehicles;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    [PrebuildSetup(typeof(SceneSetup))]
    public class CharacterTests
    {
        static string MatOf(GameObject go) => go.GetComponentInChildren<SkinnedMeshRenderer>(true)?.sharedMaterial?.name ?? "";

        /// <summary>Standing height from the posed skeleton: head bone over the lowest foot bone, plus the crown
        /// above the head bone (skinned mesh bounds are padded per bone and read 10 cm or more over).</summary>
        static float Height(GameObject go)
        {
            var a = go.GetComponentInChildren<Animator>();
            float Y(HumanBodyBones b) { var t = a.GetBoneTransform(b); return t != null ? t.position.y : float.MaxValue; }
            float feet = Mathf.Min(Y(HumanBodyBones.LeftToes), Y(HumanBodyBones.RightToes), Y(HumanBodyBones.LeftFoot) - 0.08f, Y(HumanBodyBones.RightFoot) - 0.08f);
            return Y(HumanBodyBones.Head) + 0.2f - feet;
        }

        [UnityTest]
        public IEnumerator FinishedModelsAndFightClips()
        {
            StreetEmpire.Game.MuggerOpening.AutoStart = false; SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            var s = GameSession.Instance; Assert.IsNotNull(s);
            var player = Object.FindFirstObjectByType<PlayerMotor>().gameObject;
            var playerMesh = player.GetComponentInChildren<SkinnedMeshRenderer>().sharedMesh;

            var unc = GameObject.Find("Unc"); Assert.IsNotNull(unc, "Unc");
            StringAssert.StartsWith("unc", MatOf(unc), "Unc wears the Unc v2 model's own material");
            // the Meshy meshes are all named output_unwrapped, so compare the mesh assets, not names
            Assert.AreNotSame(playerMesh, unc.GetComponentInChildren<SkinnedMeshRenderer>().sharedMesh, "Unc is not the player model");

            var peds = Object.FindObjectsByType<Ped>(FindObjectsSortMode.None);
            Assert.AreEqual(4, peds.Length);
            Assert.AreEqual(4, peds.Select(p => MatOf(p.gameObject)).Distinct().Count(), "four different pedestrian models");
            CollectionAssert.AreEquivalent(new[] { "locals-m-3", "ped-f-1", "locals-m-1", "ped-f-2" }, peds.Select(p => MatOf(p.gameObject)).ToArray(), "the sidewalk pedestrians, without the grey bodies");

            var officers = s.copTemplates.Select(MatOf).ToArray();
            CollectionAssert.AreEquivalent(new[]
            {
                "cop-m-1", "cop-m-2",
                "swat-m-1", "swat-m-2", "swat-f-1",
                "det-m-1", "det-f-1",
                "cop-rp-m-1", "cop-rp-f-1",
            }, officers);
            Assert.IsNotNull(player.GetComponent<RoleWear>(), "role pick can swap the player body");
            var cast = Object.FindFirstObjectByType<RoleCast>();
            Assert.IsNotNull(cast, "shift bodies");
            CollectionAssert.AreEqual(new[] { "swat-m-1", "swat-m-2", "swat-f-1" }, cast.swat.Select(MatOf).ToArray());
            CollectionAssert.AreEqual(new[] { "det-m-1", "det-f-1" }, cast.investigator.Select(MatOf).ToArray());
            CollectionAssert.AreEqual(new[] { "bus-m-1", "bus-f-1" }, cast.busDriver.Select(MatOf).ToArray());
            var drivers = Object.FindFirstObjectByType<CityDrivers>();
            Assert.IsNotNull(drivers, "bus and cab drivers");
            CollectionAssert.AreEqual(new[] { "bus-m-1", "bus-f-1" }, drivers.bus.Select(MatOf).ToArray());
            CollectionAssert.AreEqual(new[] { "cab-m-1", "cab-f-1" }, drivers.cab.Select(MatOf).ToArray());
            var life = TownLife.Instance;
            Assert.IsNotNull(life, "town life");
            Assert.AreEqual(78, life.templates.Length);
            CollectionAssert.AreEqual(new[] { "ems-m-1", "mech-m-1", "vendor-m-1", "office-f-1", "elder-f-1", "ems-f-1", "const-m-1", "ped-m-6", "ped-f-6", "ped-m-7", "ped-f-7",
                "barber-m-1", "courier-m-1", "elder-m-1", "firefighter-m-1", "firefighter-f-1", "guard-m-1", "mech-f-1",
                "office-m-1", "ped-artist-f-1", "ped-biker-m-1", "ped-business-m-2", "ped-commuter-m-1", "ped-elder-f-1", "ped-jogger-f-1",
                "ped-jogger-m-1", "ped-man-casual-1", "ped-nightlife-f-1", "ped-nightlife-m-1", "ped-skater-f-1", "ped-skater-m-1",
                "ped-tourist-m-1", "ped-woman-casual-1", "ped-woman-office-1", "worker-barista-f-1", "worker-chef-m-1",
                "worker-construction-m-1", "worker-dock-m-1", "worker-nurse-f-1", "worker-paramedic-f-1",
                "ped-elder-m-2", "ped-delivery-f-1", "ped-elder-f-2", "ped-gym-m-1", "ped-hiphop-m-1", "ped-mechanic-m-2",
                "ped-punk-f-1", "ped-shopper-f-1", "ped-streetwear-m-1", "ped-student-f-1", "ped-student-m-1", "ped-suit-f-1",
                "ped-teen-f-1", "ped-teen-m-1", "worker-janitor-m-1", "worker-postal-m-1", "worker-security-f-1",
                "worker-vendor-f-1", "worker-waitress-f-1", "worker-warehouse-m-1" }, life.templates.Skip(18).Select(MatOf).ToArray());
            CollectionAssert.AreEqual(new[] { "ems-m-1", "ems-f-1" }, cast.ems.Select(MatOf).ToArray());
            CollectionAssert.AreEqual(new[] { "mech-m-1", "mech-f-1" }, cast.mechanic.Select(MatOf).ToArray());
            CollectionAssert.AreEqual(new[] { "boss-chopshop", "contact-bondsman", "contact-harbor" }, life.contacts.Select(MatOf).ToArray());
            foreach (var role in new[] { "Chop shop man", "Courier", "Buyer", "Dock hand", "Receiver" })
            {
                var contact = life.TemplateFor(JobLines.Look(role));
                Assert.IsNotNull(contact, role + " has its own body");
                Assert.IsNotNull(contact.GetComponent<NpcBody>(), role);
                Assert.IsNotNull(contact.GetComponent<Health>(), role);
            }
            Assert.IsNotNull(s.cruiserTemplate, "police cruiser template");
            Assert.IsNotNull(s.cruiserTemplate.GetComponent<PoliceCruiser>());
            Assert.IsNotNull(s.ambulanceTemplate, "EMS rig template");
            Assert.IsNotNull(s.ambulanceTemplate.GetComponent<StreetEmpire.Vehicles.CarController>(), "the rig drives");
            Assert.IsNotNull(s.towTemplate, "tow truck template");
            Assert.IsNotNull(s.towTemplate.GetComponent<StreetEmpire.Vehicles.CarController>(), "the tow truck drives");

            foreach (var go in new[] { unc, player }.Concat(peds.Select(p => p.gameObject)))
            {
                var a = go.GetComponentInChildren<Animator>();
                Assert.IsTrue(a.isHuman, $"{go.name} is Humanoid");
                var names = a.parameters.Select(p => p.name).ToArray();
                CollectionAssert.IsSubsetOf(new[] { "Speed", "Punch", "PunchKind", "Hit", "Down" }, names, $"{go.name} has the fight parameters");
                Assert.That(Height(go), Is.InRange(1.5f, 2.0f), $"{go.name} height");
            }

            // knock a pedestrian down: the Down state plays, and it gets back up
            var ped = peds[0]; var anim = ped.GetComponentInChildren<Animator>();
            ped.GetComponent<Health>().Damage(100, player);
            yield return new WaitForSeconds(0.6f);
            Assert.IsTrue(anim.GetBool("Down"), "Down set on knockout");
            Assert.IsTrue(anim.GetCurrentAnimatorStateInfo(0).IsName("Down") || anim.GetNextAnimatorStateInfo(0).IsName("Down"), "the knockdown clip plays");

            // a punch plays the jab or cross state
            var pa = player.GetComponentInChildren<Animator>();
            player.GetComponent<PlayerCombat>().scriptAttack = true;
            // looked for over a second, not at one instant: read once at 0.15 s it missed on a slow runner (PR 75, first run)
            bool punched = false;
            for (float t = 0f; t < 1f && !punched; t += Time.deltaTime)
            {
                var st = pa.GetCurrentAnimatorStateInfo(0); var nx = pa.GetNextAnimatorStateInfo(0);
                punched = st.IsName("Punch Jab") || st.IsName("Punch Cross") || nx.IsName("Punch Jab") || nx.IsName("Punch Cross");
                if (!punched) yield return null;
            }
            Assert.IsTrue(punched, "punch clip plays");

            var playerSkin = player.GetComponentInChildren<SkinnedMeshRenderer>();
            Assert.IsTrue(playerSkin.updateWhenOffscreen, "the player keeps offscreen skinning");
            var npcSkins = Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None)
                .Where(r => r.enabled && r.gameObject.activeInHierarchy && !r.transform.IsChildOf(player.transform)).ToArray();
            Assert.Greater(npcSkins.Length, 4, "NPCs in the scene");
            foreach (var r in npcSkins)
            {
                Assert.IsFalse(r.updateWhenOffscreen, $"{r.name} skips offscreen skinning");
                Assert.Greater(r.localBounds.size.y, 1.4f, $"{r.name} local bounds still cover a standing body");
            }
            // turn the camera through a full circle: padded bounds keep each nearby NPC on the posed body
            var cam = Camera.main; Assert.IsNotNull(cam, "main camera");
            var camRot = cam.transform.rotation;
            foreach (var mb in cam.GetComponents<MonoBehaviour>()) if (mb.GetType().Name == "CinemachineBrain") mb.enabled = false;
            var nearby = npcSkins.Where(r => Vector3.Distance(r.bounds.center, cam.transform.position) < 40f).Take(8).ToArray();
            Assert.Greater(nearby.Length, 0, "an NPC near the camera");
            for (int yaw = 0; yaw < 360; yaw += 90)
            {
                cam.transform.rotation = Quaternion.Euler(cam.transform.eulerAngles.x, yaw, 0f);
                yield return null; yield return null;
                foreach (var r in nearby)
                {
                    Assert.IsTrue(r.enabled && r.gameObject.activeInHierarchy, $"{r.name} still drawn after camera yaw {yaw}");
                    Assert.Greater(r.bounds.size.y, 1.2f, $"{r.name} world bounds hold after camera yaw {yaw}");
                    var npcAnim = r.GetComponentInParent<Animator>();
                    if (npcAnim != null && npcAnim.isHuman)
                    {
                        var head = npcAnim.GetBoneTransform(HumanBodyBones.Head);
                        var hips = npcAnim.GetBoneTransform(HumanBodyBones.Hips);
                        if (head != null) Assert.IsTrue(r.bounds.Contains(head.position) || Vector3.Distance(r.bounds.ClosestPoint(head.position), head.position) < 0.35f, $"{r.name} bounds cover the head at yaw {yaw}");
                        if (hips != null) Assert.IsTrue(r.bounds.Contains(hips.position) || Vector3.Distance(r.bounds.ClosestPoint(hips.position), hips.position) < 0.35f, $"{r.name} bounds cover the hips at yaw {yaw}");
                    }
                }
            }
            cam.transform.rotation = camRot;
            foreach (var mb in cam.GetComponents<MonoBehaviour>()) if (mb.GetType().Name == "CinemachineBrain") mb.enabled = true;
        }

        [UnityTest]
        public IEnumerator CenterLinesStopAtCrossingsAndSedanIsPainted()
        {
            StreetEmpire.Game.MuggerOpening.AutoStart = false; SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            var s = GameSession.Instance;
            // the center lines are part of the combined street mesh: no triangle of the line submesh reaches a crossing
            // v75c: the street mesh comes in chunks (block sides, yards, center lines by cell) so the lamps light it
            var streets = GameObject.Find("Streets Combined"); Assert.IsNotNull(streets, "combined street meshes");
            int boxes = 0, chunks = 0;
            foreach (var mf in streets.GetComponentsInChildren<MeshFilter>())
            {
                chunks++;
                var mesh = mf.sharedMesh; var mats = mf.GetComponent<MeshRenderer>().sharedMaterials;
                int sub = System.Array.FindIndex(mats, m => m != null && m.name.StartsWith("LaneYellow"));
                if (sub < 0) continue;
                var v = mesh.vertices; var tri = mesh.GetTriangles(sub); boxes += tri.Length / 36;
                for (int i = 0; i < tri.Length; i += 3)
                {
                    var b = new Bounds(v[tri[i]], Vector3.zero); b.Encapsulate(v[tri[i + 1]]); b.Encapsulate(v[tri[i + 2]]);
                    foreach (var x in s.streetX) foreach (var z in s.streetZ)
                    {
                        bool inside = Mathf.Abs(x - b.center.x) < b.extents.x + 3f && Mathf.Abs(z - b.center.z) < b.extents.z + 3f;
                        Assert.IsFalse(inside, $"a center line crosses the intersection at ({x:F0}, {z:F0})");
                    }
                }
            }
            Assert.Greater(boxes, 16, "center line boxes");
            Assert.Greater(chunks, 20, "street mesh split into chunks for the lamp pools");
            var tiles = GameObject.Find("Ground Tiles"); Assert.IsNotNull(tiles, "asphalt tiles");
            Assert.Greater(tiles.transform.childCount, 16, "asphalt drawn as tiles");
            // the Eastside models are in and no block repeats a building: houses are the three stucco models
            // (the clapboard and brick ones are out), told apart by model and stucco wash
            var bs = Object.FindObjectsByType<StreetEmpire.City.BuildingMarker>(FindObjectsSortMode.None);
            foreach (var g in bs.GroupBy(b => b.blockId))
                Assert.AreEqual(g.Count(), g.Select(b => b.model + "#" + b.wash).Distinct().Count(), $"block {g.Key} repeats a building: {string.Join(", ", g.Select(b => b.model + "#" + b.wash))}");
            // 25 block town: the clapboard and brick houses stand in Midtown (grid x + z over 4), never on the Eastside
            bool East(StreetEmpire.City.BuildingMarker b) => b.blockId % 9 + b.blockId / 9 <= 4;
            Assert.IsFalse(bs.Any(b => East(b) && (b.model is "house-wood-duplex" or "house-shotgun" or "house-boarded" or "house-rowhouse-pair")), "no clapboard or brick houses on the Eastside");
            Assert.IsTrue(bs.Any(b => !East(b) && b.model == "house-rowhouse-pair") && bs.Any(b => !East(b) && b.model == "apt-motel-style") && bs.Any(b => !East(b) && b.model == "store-bodega"), "the older models are back, in Midtown");
            Assert.GreaterOrEqual(bs.Select(b => b.model).Distinct().Count(), 15, "the stores, apartments and the three stucco houses are placed");
            // v75l: all seven house models of the rotation are placed; v75o: eight, house-03-duplex is back
            Assert.AreEqual(8, bs.Where(b => b.kind == "house" && East(b)).Select(b => b.model).Distinct().Count(), "eight house models on the Eastside");
            Assert.IsTrue(bs.Any(b => b.model == "store-barber") && bs.Any(b => b.model == "civic-church") && bs.Any(b => b.model == "apt-dingbat"));   // v75l: the dingbat has the motel's lot
            // v75t: the twenty wave A civic and wave B buildings are placed, each once, on landmark lots inside their blocks
            var wave = new[] { "civic-bank", "civic-church", "civic-clinic", "civic-police-station", "civic-school", "crew-bluehand-club", "crew-goldline-harbor", "crew-redkings-club", "dock-ice-house", "dock-pier-warehouse", "job-car-wash", "job-chop-shop", "job-loading-lot", "job-pool-hall", "tower-brutalist-concrete", "tower-copper-mansard", "tower-deco-setback", "tower-terracotta", "warehouse-cold-storage", "warehouse-sawtooth" };
            foreach (var wn in wave) Assert.AreEqual(1, bs.Count(x => x.model == wn), $"{wn} placed once");
            var blockAt = Object.FindObjectsByType<StreetEmpire.City.BlockMarker>(FindObjectsSortMode.None).ToDictionary(k => k.blockId, k => k.transform.position);
            foreach (var lm in bs.Where(x => wave.Contains(x.model)))
            {
                var lb = lm.GetComponent<BoxCollider>().bounds; var ctr = blockAt[lm.blockId];
                Assert.LessOrEqual(Mathf.Max(Mathf.Abs(lb.min.x - ctr.x), Mathf.Abs(lb.max.x - ctr.x), Mathf.Abs(lb.min.z - ctr.z), Mathf.Abs(lb.max.z - ctr.z)), 20.6f, $"{lm.model} stays inside block {lm.blockId}");
                foreach (var nbr in bs.Where(x => x != lm && x.blockId == lm.blockId))
                {
                    var nb = nbr.GetComponent<BoxCollider>().bounds; nb.Expand(new Vector3(-0.3f, 0f, -0.3f));
                    Assert.IsFalse(lb.Intersects(nb), $"{lm.model} overlaps {nbr.model} on block {lm.blockId}");
                }
            }
            foreach (var b in bs)
                // the neon signs hung on a building are unlit tubes with no metallic value at all; the walls are what is checked
                foreach (var m in b.GetComponentsInChildren<Renderer>().Where(r => !r.name.StartsWith("Neon ")).SelectMany(r => r.sharedMaterials))
                    Assert.AreEqual(0f, m.GetFloat("_Metallic"), 1e-4f, $"{b.model} is not metallic");
            // v75i (Matthew): no LODs or simplified meshes for the Sovereign Asset buildings, the finished file at every distance
            Assert.IsTrue(bs.All(b => b.GetComponent<LODGroup>() == null && b.transform.Find("Far") == null && b.transform.Find("Low") == null && b.transform.Find("Shadow") == null), "buildings draw their finished mesh at every distance");
            var label = GameObject.Find("BuildLabel"); Assert.IsNotNull(label, "build label on the HUD");
            StringAssert.StartsWith("v0.5", label.GetComponent<UnityEngine.UI.Text>().text);
            var sedan = Object.FindObjectsByType<CarController>(FindObjectsSortMode.None).First(c => c.name == "Sedan");
            Assert.IsTrue(sedan.GetComponentsInChildren<Renderer>().SelectMany(r => r.sharedMaterials).Any(m => m != null && m.name == "v2-sedan-clean_body"), "the sedan is the v2 clean sedan");
        }
    }
}
