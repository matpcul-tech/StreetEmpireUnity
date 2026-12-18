// Where the city reports what happened: a knockout, a car taken, a crash. The board (Sim.Jobs.IncidentBoard) decides
// who gets called. Each client keeps its own board for now; the room does not share incidents yet.
using System;
using StreetEmpire.Sim.Jobs;
using UnityEngine;

namespace StreetEmpire.Game
{
    public static class IncidentFeed
    {
        public static readonly IncidentBoard Board = new IncidentBoard();
        static int seed = 1;

        /// <summary>Online, the room's clock, so every phone ages incidents the same.</summary>
        public static Func<float> Clock;
        public static float Now => Clock != null ? Clock() : Time.time;
        /// <summary>Online, the room hears every report, close and secure; its list comes back to every phone.</summary>
        public static Action<int, float, float, bool, int> Send;
        public static Action<int, float, float, int> SendClose;
        public static Action<int, float, float> SendSecure;
        public static Action<int, float, float> SendWork;

        public static Incident Report(int kind, Vector3 at, bool hurt)
        {
            seed = seed * 1103515245 + 12345;
            var inc = Board.Report(kind, at.x, at.z, Now, hurt, seed & 0x7fffffff);
            if (inc != null) Send?.Invoke(kind, inc.X, inc.Z, hurt, inc.Seed);
            return inc;
        }

        /// <summary>This role has done its part here, on this phone and in the room.</summary>
        public static void Close(Incident inc, int role)
        {
            if (inc == null) return;
            Board.Close(inc, role);
            // the board may hold the room's copy of the same incident by now
            var same = Board.Find(inc.Kind, inc.X, inc.Z);
            if (same != null && same != inc) Board.Close(same, role);
            SendClose?.Invoke(inc.Kind, inc.X, inc.Z, role);
        }

        /// <summary>The detective named the crew: SWAT on every phone gets the warrant.</summary>
        public static void Work(Incident inc)
        {
            if (inc == null) return;
            inc.Worked = true;
            var same = Board.Find(inc.Kind, inc.X, inc.Z);
            if (same != null) same.Worked = true;
            SendWork?.Invoke(inc.Kind, inc.X, inc.Z);
        }

        public static void Secure(Incident inc)
        {
            if (inc == null) return;
            inc.Secured = true;
            var same = Board.Find(inc.Kind, inc.X, inc.Z);
            if (same != null) same.Secured = true;
            SendSecure?.Invoke(inc.Kind, inc.X, inc.Z);
        }

        /// <summary>Someone went down. A car is a crash, anything else a fight.</summary>
        public static void Knockout(Health who, GameObject source)
        {
            if (who == null) return;
            bool car = source != null && (source.GetComponentInParent<StreetEmpire.Vehicles.CarController>() != null || source.GetComponentInParent<JobCar>() != null);
            Report(car ? IncidentKind.Crash : IncidentKind.Fight, who.transform.position, true);
        }

        public static void Reset() => Board.Clear();
    }
}
