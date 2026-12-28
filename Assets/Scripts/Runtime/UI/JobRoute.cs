// Where the job is and the way there, for the radar (Minimap), the one place it is shown (Matthew, Dec 28: "just be on the
// map like it is and no other marker"). There was a floating yellow arrow with the distance, then a gold line on the road
// and a beam of light; none of them are drawn now. The goal is the shift's, the online point's or the mission's, and the
// way follows the street center lines (StreetRoute), worked out again as he moves.
using System.Collections.Generic;
using StreetEmpire.Boot;
using StreetEmpire.Game;
using UnityEngine;

namespace StreetEmpire.UI
{
    [DefaultExecutionOrder(-50)]
    public class JobRoute : MonoBehaviour
    {
        public MissionRunner job; public MuggerOpening opening;
        const float Every = 0.2f;

        public static bool HasGoal { get; private set; }
        public static Vector3 Goal { get; private set; }
        static readonly List<Vector3> way = new List<Vector3>();
        /// <summary>From him to the goal along the streets; empty when there is no goal.</summary>
        public static IReadOnlyList<Vector3> Way => way;
        float next; Vector3 planned;

        void OnDisable() { HasGoal = false; way.Clear(); }

        void LateUpdate()
        {
            var s = GameSession.Instance;
            bool shift = ShiftBoard.HasJob, online = !shift && OnlineArrival.Active && OnlineArrival.HasPoint;
            // a job only on offer has its giver on the radar already, and no way drawn to him
            bool mission = !shift && !online && job != null && (job.Stage == MissionRunner.State.GetBag || job.Stage == MissionRunner.State.ReturnBag)
                && (opening == null || opening.Stage == MuggerOpening.Beat.Done || opening.Stage == MuggerOpening.Beat.Waiting && opening.Step < 0);
            HasGoal = s != null && s.player != null && (shift || online || mission);
            if (!HasGoal) { way.Clear(); next = 0f; return; }
            Goal = shift ? ShiftBoard.Point : online ? OnlineArrival.Point : job.Target;
            var me = s.player.transform.position; next -= Time.deltaTime;
            if (next <= 0f || way.Count == 0 || Flat(Goal, planned) > 2f) { next = Every; planned = Goal; Plan(s, me, Goal); }
            else way[0] = me;
        }

        /// <summary>From him to the nearest street, along the streets, and off the last one to the goal.</summary>
        static void Plan(GameSession s, Vector3 me, Vector3 goal)
        {
            way.Clear(); way.Add(me);
            bool streets = s.streetX != null && s.streetX.Length > 0 && s.streetZ != null && s.streetZ.Length > 0;
            // across the road or down the same street, straight there
            if (!streets || Flat(me, goal) < 14f) { way.Add(goal); return; }
            Vector3 a = StreetRoute.OnStreet(s, me), b = StreetRoute.OnStreet(s, goal);
            if (Flat(me, a) > 4f) Add(a);
            foreach (var p in StreetRoute.Path(s, a, goal)) Add(p);
            if (Flat(b, goal) > 4f) Add(goal);
        }

        static void Add(Vector3 p) { if (Flat(way[way.Count - 1], p) >= 0.6f) way.Add(p); }
        static float Flat(Vector3 a, Vector3 b) { float x = a.x - b.x, z = a.z - b.z; return Mathf.Sqrt(x * x + z * z); }
    }
}
