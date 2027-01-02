// Which on-screen lines a shift is allowed to see. Crew keeps the block, the guards, and the stash.
// Every other shift only sees its own work.
namespace StreetEmpire.Sim.Jobs
{
    public static class ShiftGate
    {
        public static bool CrewWorld(int role) => role == ShiftIds.Crew;

        /// <summary>The detective is out on his own warrant: the raid's lines are his too.</summary>
        public static bool OnWarrant;

        public static bool Allows(int role, string line)
        {
            if (string.IsNullOrEmpty(line)) return true;
            // a line of his own job always shows, whatever else it sounds like ("Reach the scene at" is EMS as well as a case)
            if (role == ShiftIds.Ems && IsEmsLine(line) || role == ShiftIds.Mechanic && IsMechLine(line) || role == ShiftIds.BusDriver && IsBusLine(line) || role == ShiftIds.CabDriver && IsCabLine(line)
                || role == ShiftIds.Investigator && (IsCaseLine(line) || OnWarrant && IsSwatLine(line)) || role == ShiftIds.Swat && (IsSwatLine(line) || IsCaseLine(line))) return true;
            if (IsCrewLine(line)) return role == ShiftIds.Crew;
            if (IsSwatLine(line)) return role == ShiftIds.Swat;
            if (IsCaseLine(line)) return role == ShiftIds.Investigator || role == ShiftIds.Swat;
            if (IsBusLine(line)) return role == ShiftIds.BusDriver;
            if (IsCabLine(line)) return role == ShiftIds.CabDriver;
            if (IsEmsLine(line)) return role == ShiftIds.Ems;
            if (IsMechLine(line)) return role == ShiftIds.Mechanic;
            return true;
        }

        public static bool IsCrewLine(string line)
        {
            return Has(line, "Hire a guard") || Has(line, "Arm guards") || Has(line, "Build up")
                || Has(line, "Shoot dice") || Has(line, "still down on point") || Has(line, "Get back to the game")
                || Has(line, "stash") || Has(line, "Talk to ") || Has(line, "Press Use to talk")
                || Has(line, "Holding ") || Has(line, "guard") || Has(line, "is yours") || Has(line, "from you")
                || Has(line, "Stay on the block") || Has(line, "are gathering") || Has(line, "are hitting ")
                || Has(line, "is built up") || Has(line, "got bats") || Has(line, "got radios") || Has(line, "are moving in on ") || Has(line, "The town is yours")
                || Has(line, "Ryde:") || Has(line, "Race: ") || Has(line, "wants a race") || Has(line, "chop shop pays") || Has(line, "Sold to the chop shop") || Has(line, "Check the block") || Has(line, "Press to check in") || Has(line, "Check in again");
        }

        public static bool IsSwatLine(string line) => Has(line, "Hold to raid") || Has(line, "Raid complete") || Has(line, "Raid the ") || Has(line, "Cuff them.") || Has(line, "Raid at ") || Has(line, "breaching charge") || Has(line, "Stack up at the door") || Has(line, "Charge set") || Has(line, "the hostage out");

        public static bool IsCaseLine(string line) =>
            Has(line, "Hold to cuff") || Has(line, "Call: suspect at") || Has(line, "Hold to collect a clue") || Has(line, "Cuffed.") || Has(line, "Clue collected")
            || Has(line, "Pull over") || Has(line, "Hold to write the ticket") || Has(line, "Patrol: ") || Has(line, "Tap your call") || Has(line, "Walk up to the driver") || Has(line, "Stay on him") || Has(line, "Respond to the call") || Has(line, "Hold to secure")
            || Has(line, "Hold to bag") || Has(line, "Hold to hear") || Has(line, "the scene") || Has(line, "Scene worked") || Has(line, "Detective: ") || Has(line, "case goes cold");

        public static bool IsBusLine(string line) =>
            Has(line, "Waiting at the stop") || Has(line, "Drive to the stop") || Has(line, "Get in your bus") || Has(line, "Your bus is") || Has(line, "Fares paid") || Has(line, "Bus: ") || Has(line, "off the bus") || Has(line, "fight at the door") || Has(line, "fight spilled over");

        public static bool IsCabLine(string line) =>
            Has(line, "Pick up the fare") || Has(line, "Get in your cab") || Has(line, "Your cab is") || Has(line, "Drop the fare") || Has(line, "Drop them at") || Has(line, "Catch the fare") || Has(line, "Cab: ") || Has(line, "Dispatch is slow") || Has(line, "Your rating") || Has(line, "Premium fare") || Has(line, "collect the fare") || Has(line, "Fare paid");

        public static bool IsEmsLine(string line) =>
            Has(line, "Hold to revive") || Has(line, "EMS: ") || Has(line, "Delivered to the clinic") || Has(line, "Lost him") || Has(line, "Reach the patient") || Has(line, "Reach the scene") || Has(line, "Scene is not safe") || Has(line, "Call: someone") || Has(line, "Waiting on the next call") || Has(line, "Revived.");

        public static bool IsMechLine(string line) =>
            Has(line, "Hold to repair") || Has(line, "Mechanic: ") || Has(line, "Chop shop: ") || Has(line, "Order in:") || Has(line, "Hold to hook it up") || Has(line, "Tow paid") || Has(line, "breakdown at") || Has(line, "Hold to strip") || Has(line, "Hold USE to strip") || Has(line, "roll it into the shop") || Has(line, "at the shop") || Has(line, "Strip the hot car") || Has(line, "Stripped") || Has(line, "Repairing") || Has(line, "Reach the wreck") || Has(line, "Repaired.") || Has(line, "Clean job");

        static bool Has(string line, string part) => line.IndexOf(part, System.StringComparison.Ordinal) >= 0;
    }
}
