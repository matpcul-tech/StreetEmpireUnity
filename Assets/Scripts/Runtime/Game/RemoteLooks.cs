// The other players in the room: the body each one picked, walking and driving where PlayerSync says he is.
using System.Collections.Generic;
using StreetEmpire.Boot;
using StreetEmpire.City;
using StreetEmpire.Player;
using StreetEmpire.Sim.Jobs;
using StreetEmpire.Vehicles;
using UnityEngine;

namespace StreetEmpire.Game
{
    public class RemoteLooks : MonoBehaviour
    {
        /// <summary>Past this a player is a dot on the map, not a body in the street.</summary>
        public const float DrawWithin = 130f;

        sealed class Shown
        {
            public GameObject body, car; public NpcBody npc; public Animator anim; public Health health; public OpenSeat seat;
            public int code, carCode; public Vector3 last; public float yaw, speed, blend; public bool seen;
        }

        readonly Dictionary<ulong, Shown> people = new Dictionary<ulong, Shown>();
        readonly List<PlayerPose> poses = new List<PlayerPose>(); readonly List<bool> fresh = new List<bool>(); readonly List<ulong> drop = new List<ulong>();
        PropInstancer props;
        static readonly int SpeedId = Animator.StringToHash("Speed"), GroundedId = Animator.StringToHash("Grounded");

        /// <summary>How many players are drawn now, and one of them (for tests).</summary>
        public int Drawn => people.Count;
        public Transform BodyOf(ulong id) => people.TryGetValue(id, out var s) && s.body != null ? s.body.transform : null;
        public Transform CarOf(ulong id) => people.TryGetValue(id, out var s) && s.car != null ? s.car.transform : null;

        void LateUpdate()
        {
            foreach (var s in people.Values) s.seen = false;
            var session = GameSession.Instance;
            if (ShiftSync.HasLocal && session != null && session.player != null)
            {
                var me = session.player.transform.position; PlayerSync.Read(Time.unscaledTime, poses, fresh);
                for (int i = 0; i < poses.Count; i++)
                {
                    var p = poses[i];
                    if (!fresh[i] || p.Id == ShiftSync.LocalId || (p.At - me).sqrMagnitude > DrawWithin * DrawWithin) continue;
                    Draw(p, CodeOf(p.Id));
                }
            }
            drop.Clear(); foreach (var pair in people) if (!pair.Value.seen) drop.Add(pair.Key);
            for (int i = 0; i < drop.Count; i++) { Remove(people[drop[i]]); people.Remove(drop[i]); }
        }

        static int CodeOf(ulong id)
        {
            for (int i = 0; i < ShiftSync.RemoteCount && i < ShiftSync.Remotes.Length; i++) if (ShiftSync.Remotes[i].Id == id) return ShiftSync.Remotes[i].Code;
            return 0;
        }

        void Draw(PlayerPose p, int code)
        {
            if (!people.TryGetValue(p.Id, out var s)) people[p.Id] = s = new Shown { last = p.At, yaw = p.Yaw, code = int.MinValue };
            s.seen = true;
            if (s.body == null || s.code != code)
            {
                if (s.body != null) { Destroy(s.body); s.body = null; }
                s.code = code; MakeBody(s, p, code);
            }
            if (s.carCode != p.Car) { if (s.car != null) Destroy(s.car); s.car = null; s.carCode = p.Car; s.seat = null; if (p.Car > 0) MakeCar(s, PlayerSync.CarName(p.Car)); }
            float dt = Mathf.Max(Time.unscaledDeltaTime, 0.001f); var step = p.At - s.last; step.y = 0f; s.last = p.At; s.yaw = p.Yaw;
            s.speed = Mathf.Lerp(s.speed, Mathf.Min(step.magnitude / dt, 60f), 1f - Mathf.Exp(-12f * dt));
            var turn = Quaternion.Euler(0f, p.Yaw, 0f);
            if (s.car != null) s.car.transform.SetPositionAndRotation(p.At, turn);
            if (s.body == null) return;
            string kind = PlayerSync.CarName(p.Car); bool bike = ParkedCars.IsBike(kind), open = kind == OpenSeat.Kind, visible = p.Car == 0 || s.car == null || bike || open;
            if (s.body.activeSelf != visible) s.body.SetActive(visible);
            if (!visible) return;
            if (s.health != null) s.health.hp = s.health.max;   // hits between players are not the room's yet
            if (s.anim != null) s.anim.SetBool(VehicleUser.RidingId, s.car != null);
            if (s.car != null && open) { s.seat ??= new OpenSeat(s.body.transform, s.anim); s.seat.Pose(s.car.transform, 0f); return; }
            if (s.car != null) { s.body.transform.SetPositionAndRotation(p.At + turn * new Vector3(0f, 0.3f, -0.14f), turn); return; }
            s.body.transform.SetPositionAndRotation(p.At, p.Down ? turn * Quaternion.Euler(-90f, 0f, 0f) : turn);
            if (s.anim == null) return;
            float rate = 1f, blend = s.npc != null ? s.npc.BlendFor(p.Down ? 0f : s.speed, out rate) : s.speed;
            s.blend = Mathf.MoveTowards(s.blend, blend, 12f * dt); s.anim.SetFloat(SpeedId, s.blend); s.anim.SetBool(GroundedId, true); s.anim.speed = rate;
        }

        void MakeBody(Shown s, PlayerPose p, int code)
        {
            var cast = RoleCast.Instance; if (cast == null) return;
            var tpl = code != 0 ? cast.BodyForSlug(RoleLineup.FromCode(code)) : null;
            // he has not said which body he wears: someone off the street, the same one every time
            if (tpl == null && cast.crowd != null && cast.crowd.Length > 0) tpl = cast.crowd[(int)(p.Id % (ulong)cast.crowd.Length)];
            if (tpl == null) return;
            var go = Instantiate(tpl, p.At, Quaternion.Euler(0f, p.Yaw, 0f), transform); go.name = "Player " + p.Id; go.SetActive(true);
            // nothing of his own moves him: no walking, no job, no fighting back
            var cc = go.GetComponent<CharacterController>(); if (cc != null) cc.enabled = false;
            foreach (var b in go.GetComponents<MonoBehaviour>()) if (b is NpcBody || b is Cop || b is Ped || b is Townie || b is TurfGuard || b is Brawler) b.enabled = false;
            s.body = go; s.npc = go.GetComponent<NpcBody>(); s.health = go.GetComponent<Health>(); s.anim = s.npc != null && s.npc.animator != null ? s.npc.animator : go.GetComponentInChildren<Animator>(); s.seat = null;
        }

        void MakeCar(Shown s, string kind)
        {
            if (props == null) props = FindFirstObjectByType<PropInstancer>();
            var b = Batch(kind) ?? Batch(PlayerSync.Cars[0]); if (b == null || b.lod0 == null) return;
            var go = new GameObject("Player car " + kind); go.transform.SetParent(transform, false);
            var model = new GameObject("Model"); model.transform.SetParent(go.transform, false); model.AddComponent<MeshFilter>().sharedMesh = b.lod0;
            var r = model.AddComponent<MeshRenderer>(); r.sharedMaterials = b.materials; r.renderingLayerMask = b.renderingLayers; CarLod.Attach(model, b.lod0, b.lod1, b.lod1Distance);
            var box = go.AddComponent<BoxCollider>(); box.center = b.lod0.bounds.center; box.size = b.lod0.bounds.size;
            s.car = go;
        }

        /// <summary>The drawn copy of a kind: "car-suv", or one of its colors, "car-suv-red". "car-sedan-clean" is not a sedan in the color clean.</summary>
        PropBatch Batch(string kind)
        {
            if (props == null || kind == null) return null;
            PropBatch color = null; string want = "car-" + kind;
            foreach (var b in props.batches)
            {
                if (b == null || b.name == null) continue;
                if (b.name == want) return b;
                if (color == null && b.name.StartsWith(want + "-") && System.Array.IndexOf(PlayerSync.Cars, b.name.Substring(4)) < 0) color = b;
            }
            return color;
        }

        static void Remove(Shown s) { if (s.body != null) Destroy(s.body); if (s.car != null) Destroy(s.car); }

        void OnDestroy() { foreach (var s in people.Values) Remove(s); people.Clear(); }
    }
}
