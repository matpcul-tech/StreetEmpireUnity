// A driven car stops on a fence and a light post, and a person it meets is knocked aside instead of
// riding on the bumper. Run out in empty space so a loaded town does not get in the way.
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using StreetEmpire.City;
using StreetEmpire.Game;
using StreetEmpire.Sim.Data;
using StreetEmpire.Vehicles;
using UnityEngine;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    public class VehicleHitTests
    {
        const float Far = 5000f;
        GameObject root;
        GameSession touched;
        bool touchedWasEnabled, createdSession;

        [TearDown]
        public void TearDown()
        {
            if (touched != null && !createdSession) touched.enabled = touchedWasEnabled;
            touched = null; createdSession = false;
            if (root != null) Object.Destroy(root);
            root = null;
        }

        GameObject Root()
        {
            root = new GameObject("VehicleHit Test");
            return root;
        }

        CarController Car(Vector3 at)
        {
            var go = new GameObject("Test Car");
            go.transform.SetParent(root.transform, true);
            go.transform.position = at;
            var box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.7f, 0f);
            box.size = new Vector3(1.8f, 1.4f, 4.4f);
            var car = go.AddComponent<CarController>();
            car.stats = new VehicleData { id = "sedan", maxSpeed = 28f, accel = 16f, hp = 200f, wheelbase = 2.7f };
            car.hp = 200f;
            car.Place(at, 0f);
            car.hasDriver = true;
            car.scriptThrottle = 1f;
            car.scriptSteer = 0f;
            return car;
        }

        GameObject Prop(string kind, Vector3 at, Vector3 size, Vector3 center)
        {
            var go = new GameObject("Test " + kind);
            go.transform.SetParent(root.transform, true);
            go.transform.position = at;
            var box = go.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
            var mk = go.AddComponent<PropMarker>();
            mk.kind = kind;
            return go;
        }

        GameObject Person(Vector3 at)
        {
            var go = new GameObject("Test Person");
            go.transform.SetParent(root.transform, true);
            go.transform.position = at;
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.3f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            var hp = go.AddComponent<Health>();
            hp.max = 30f;
            hp.hp = 30f;
            go.AddComponent<NpcBody>();
            return go;
        }

        GameSession Session()
        {
            var s = GameSession.Instance;
            if (s != null)
            {
                touched = s; touchedWasEnabled = s.enabled; createdSession = false;
                s.enabled = false;
                return s;
            }
            var go = new GameObject("VehicleHit Session");
            go.transform.SetParent(root.transform, true);
            s = go.AddComponent<GameSession>();
            s.police = new PoliceFile
            {
                maxHeat = 100f,
                heatSources = new List<HeatSourceData>
                {
                    new HeatSourceData { id = "runOverPed", heat = 10f },
                    new HeatSourceData { id = "runOverOther", heat = 3f },
                },
            };
            s.enabled = false;
            touched = s; createdSession = true;
            return s;
        }

        [UnityTest]
        public IEnumerator CarStopsAtAThinFence()
        {
            Root();
            float z = Far + 14f;
            Prop("wood fence", new Vector3(Far, 0f, z), new Vector3(6f, 1.85f, 0.09f), new Vector3(0f, 0.925f, 0f));
            var car = Car(new Vector3(Far, 0f, Far));
            var box = car.GetComponent<BoxCollider>();
            Physics.SyncTransforms();
            for (int i = 0; i < 150; i++) yield return new WaitForFixedUpdate();
            float front = car.transform.position.z + box.center.z + box.size.z * 0.5f;
            Assert.Greater(car.transform.position.z, Far + 2f, "the car did drive");
            Assert.Less(front, z + 0.15f, "the nose stays on the near side of the fence");
            Assert.Less(car.hp, 200f, "the impact costs the body some hp");
        }

        [UnityTest]
        public IEnumerator CarStopsAtALightPost()
        {
            Root();
            float x = Far + 800f;
            float z = Far + 14f;
            Prop("streetlight", new Vector3(x, 0f, z), new Vector3(0.28f, 4f, 0.28f), new Vector3(0f, 2f, 0f));
            var car = Car(new Vector3(x, 0f, Far));
            var box = car.GetComponent<BoxCollider>();
            Physics.SyncTransforms();
            for (int i = 0; i < 150; i++) yield return new WaitForFixedUpdate();
            float front = car.transform.position.z + box.center.z + box.size.z * 0.5f;
            Assert.Greater(car.transform.position.z, Far + 2f, "the car did drive");
            Assert.Less(front, z + 0.2f, "the nose stays on the near side of the post");
            Assert.Less(car.hp, 200f, "hitting the post is an impact");
        }

        [UnityTest]
        public IEnumerator CarKnocksAPersonAsideInsteadOfPushingThem()
        {
            Root();
            var session = Session();
            float heat0 = session.heat;
            float x = Far + 1600f;
            var person = Person(new Vector3(x, 0f, Far + 9f));
            var health = person.GetComponent<Health>();
            var car = Car(new Vector3(x, 0f, Far));
            Physics.SyncTransforms();
            for (int i = 0; i < 160; i++) yield return new WaitForFixedUpdate();
            yield return null;
            Assert.IsTrue(health.Down, "a moving car knocks them down");
            Assert.Greater(car.transform.position.z, Far + 12f, "the car drives on through where they stood");
            Assert.Less(person.transform.position.z, car.transform.position.z - 1.5f, "they are not carried on the bumper");
            Assert.Greater(Mathf.Abs(person.transform.position.x - x), 0.6f, "they are thrown to the side");
            Assert.AreEqual(heat0 + 10f, session.heat, 0.01f, "runOverPed from police.json");
        }

        [UnityTest]
        public IEnumerator ABrawlerTakesTheHitWithoutHeat()
        {
            Root();
            var session = Session();
            float heat0 = session.heat;
            float x = Far + 2400f;
            var person = Person(new Vector3(x, 0f, Far + 9f));
            person.AddComponent<HitReaction>();
            var brawler = person.AddComponent<Brawler>();
            brawler.enabled = false;
            var car = Car(new Vector3(x, 0f, Far));
            Physics.SyncTransforms();
            for (int i = 0; i < 160; i++) yield return new WaitForFixedUpdate();
            yield return null;
            Assert.IsTrue(person.GetComponent<Health>().Down, "the hit still knocks a fighter down");
            Assert.Greater(car.transform.position.z, Far + 12f, "the car is not stopped by the body");
            Assert.AreEqual(heat0, session.heat, 0.01f, "a crew fight stays off the heat, same as a punch");
        }

        [UnityTest]
        public IEnumerator ADownedBodyStaysPutWhenACarPasses()
        {
            Root();
            Session();
            float x = Far + 3200f;
            var person = Person(new Vector3(x, 0.05f, Far + 9f));
            var body = person.GetComponent<NpcBody>();
            body.SetDown(true);
            Assert.IsFalse(person.GetComponent<CharacterController>().enabled, "the capsule is off while they are down");
            Vector3 at = person.transform.position;
            Car(new Vector3(x, 0f, Far));
            Physics.SyncTransforms();
            for (int i = 0; i < 160; i++) yield return new WaitForFixedUpdate();
            yield return null;
            Assert.IsTrue(body.IsDown, "they stay down");
            Assert.Less(Vector3.Distance(person.transform.position, at), 0.35f, "a passing car does not drag a body that is already down");
        }
    }
}
