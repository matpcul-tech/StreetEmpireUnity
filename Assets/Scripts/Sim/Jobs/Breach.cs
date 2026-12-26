// A SWAT raid starts at the door now: stack up, hold to set the breaching charge, stand back for the fuse, and the
// door goes. Every other raid there is a hostage inside, on a clock: get to them and hold to lead them out before the
// crew drags them off the back. The raid is done when the crew is cuffed and the hostage is out or gone.
namespace StreetEmpire.Sim.Jobs
{
    public static class BreachState
    {
        public const int Stack = 0, Fuse = 1, In = 2;
    }

    public static class HostageState
    {
        public const int None = 0, Held = 1, Rescued = 2, Lost = 3;
    }

    public sealed class Breach
    {
        public const float ChargeSeconds = 1.5f;
        public const float FuseSeconds = 2f;
        public const float HostageSeconds = 45f;
        public const float LeadSeconds = 1f;
        public const float DoorMeters = 2.5f;
        /// <summary>Closer than this to the door when it blows and the blast knocks you back.</summary>
        public const float BlastMeters = 2f;

        public const int Blown = 1, Freed = 2, Taken = 3;

        public int State;
        public int Hostage;
        public float Charge;
        public float Fuse;
        public float Clock;
        public float Lead;
        public int Event { get; private set; }

        /// <summary>Every other raid has a hostage inside.</summary>
        public Breach(int raid) { Hostage = raid % 2 == 1 ? HostageState.Held : HostageState.None; }

        public bool Done(int suspectsLeft) => State == BreachState.In && suspectsLeft == 0 && Hostage != HostageState.Held;

        public void Tick(float dt, bool atDoor, bool holding, bool besideHostage)
        {
            Event = -1;
            if (State == BreachState.Stack)
            {
                if (!atDoor || !holding) { Charge = 0f; return; }
                Charge += dt;
                if (Charge >= ChargeSeconds) { State = BreachState.Fuse; Fuse = 0f; }
                return;
            }
            if (State == BreachState.Fuse)
            {
                Fuse += dt;
                if (Fuse >= FuseSeconds) { State = BreachState.In; Event = Blown; }
                return;
            }
            if (Hostage != HostageState.Held) return;
            Clock += dt;
            if (besideHostage && holding)
            {
                Lead += dt;
                if (Lead >= LeadSeconds) { Hostage = HostageState.Rescued; Event = Freed; return; }
            }
            else Lead = 0f;
            if (Clock >= HostageSeconds) { Hostage = HostageState.Lost; Event = Taken; }
        }

        public int FuseLeft => (int)System.Math.Ceiling(FuseSeconds - Fuse);
        public int HostageLeft => (int)System.Math.Ceiling(HostageSeconds - Clock);
    }
}
