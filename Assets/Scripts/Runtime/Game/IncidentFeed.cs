// Where the city reports what happened: a knockout, a car taken, a crash. The board (Sim.Jobs.IncidentBoard) decides
// who gets called. Each client keeps its own board for now; the room does not share incidents yet.
using StreetEmpire.Sim.Jobs;
using UnityEngine;

namespace StreetEmpire.Game
{
    public static class IncidentFeed
    {
        public static readonly IncidentBoard Board = new IncidentBoard();
        static int seed = 1;

        public static Incident Report(int kind, Vector3 at, bool hurt)
        {
            seed = seed * 1103515245 + 12345;
            return Board.Report(kind, at.x, at.z, Time.time, hurt, seed & 0x7fffffff);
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
