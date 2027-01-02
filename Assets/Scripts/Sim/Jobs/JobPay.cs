// Cash and XP for one finished piece of city work. No Unity types: EditMode tests call this directly.
// Sale is the street stall only. It never pays a player shift.
namespace StreetEmpire.Sim.Jobs
{
    public static class ShiftIds
    {
        public const int Crew = 0;
        public const int Investigator = 1;
        public const int Swat = 2;
        public const int BusDriver = 3;
        public const int Mechanic = 4;
        public const int Medic = 5;
        public const int CabDriver = 6;
        public const int Ems = 7;
        public const int Count = 8;
    }

    public static class JobVerb
    {
        public const int None = 0;
        public const int Arrest = 1;
        public const int Clue = 2;
        public const int Raid = 3;
        public const int BusFare = 4;
        public const int CabDrop = 5;
        public const int Revive = 6;
        public const int Repair = 7;
        public const int Sale = 8;
        public const int BusStop = 9;
        public const int CabTip = 10;
        public const int CabLong = 11;
        public const int BusFull = 12;
        public const int Visit = 13;
        /// <summary>The mechanic strips one part off a hot car at the chop shop.</summary>
        public const int Chop = 14;
        /// <summary>A crew player sells a jacked car to the chop shop.</summary>
        public const int ChopSale = 15;
        /// <summary>Patrol writes a ticket at a traffic stop.</summary>
        public const int Ticket = 16;
        /// <summary>Patrol is first on scene and secures it for the detectives.</summary>
        public const int Secure = 17;
        /// <summary>A rideshare (Ryde app) fare, driven in the player's own car on any shift.</summary>
        public const int Ryde = 18;
        /// <summary>EMS gets a stabilized patient to the clinic; pays by his condition on arrival.</summary>
        public const int Transport = 19;
        /// <summary>The bus driver puts a rider who started a fight off the bus.</summary>
        public const int BusTrouble = 20;
        /// <summary>The mechanic tows a broken-down car to the garage; pays by the distance.</summary>
        public const int Tow = 21;
        /// <summary>A repair done clean: the fault found and fixed without a mistake.</summary>
        public const int CleanFix = 22;
        /// <summary>A traffic stop where the driver was clean: a warning, the right call.</summary>
        public const int Warning = 23;
        /// <summary>Contraband found in a search at a traffic stop.</summary>
        public const int Seizure = 24;
        /// <summary>The detective names the right crew for a worked scene.</summary>
        public const int Solved = 25;
        /// <summary>SWAT gets a hostage out of a raided spot.</summary>
        public const int Rescue = 26;
        /// <summary>A crew member beats a rival crew's time in a street race.</summary>
        public const int RaceWin = 27;
        /// <summary>The mechanic boosted the car a buyer ordered and stripped it.</summary>
        public const int BoostOrder = 28;
    }

    public struct PayLine
    {
        public int Cash;
        public int Xp;
        public int Verb;
        public int Also;
        public int Third;
        public int Meter;
        public int Flags;

        public bool Paid => Verb != 0 && (Cash > 0 || Xp > 0);
    }

    public static class JobPay
    {
        public const int ArrestCash = 40;
        public const int ArrestXp = 25;
        public const int ClueCash = 15;
        public const int ClueXp = 10;
        public const int RaidCash = 80;
        public const int RaidXp = 40;
        public const int FareCash = 8;
        public const int FareXp = 6;
        public const int CabBase = 12;
        public const int CabPerTenMeters = 2;
        public const int CabTipCash = 10;
        public const int ReviveCash = 35;
        public const int ReviveXp = 20;
        public const int RepairCash = 30;
        public const int RepairXp = 15;
        public const int SaleCash = 5;
        public const int SaleXp = 2;
        public const int VisitCash = 5;
        public const int VisitXp = 4;
        public const int ChopCash = 25;
        public const int ChopXp = 12;
        public const int ChopSaleCash = 120;
        public const int ChopSaleXp = 20;
        public const int TicketCash = 20;
        public const int TicketXp = 10;
        public const int SecureCash = 20;
        public const int SecureXp = 12;
        public const int WarningCash = 10;
        public const int WarningXp = 6;
        public const int SeizureCash = 30;
        public const int SeizureXp = 15;
        public const int SolvedCash = 25;
        public const int SolvedXp = 15;
        public const int RescueCash = 30;
        public const int RescueXp = 20;
        public const int RaceWinCash = 60;
        public const int RaceWinXp = 20;
        public const int BoostOrderCash = 25;
        public const int BoostOrderXp = 12;
        // Ryde, the rideshare side gig: always well under a cab fare, so it never beats the real jobs
        public const int RydeBase = 6;
        public const int RydePerTenMeters = 1;
        public const int RydeMaxTenths = 30;
        public const int RydeTipEach = 2;
        public const int RydeMaxTips = 6;
        public const int RydeStreakCash = 30;
        public const int RydeStreak = 5;
        public const int FullBusCash = 10;
        public const int BusTroubleCash = 15;
        public const int CleanFixCash = 10;
        public const int CleanFixXp = 6;
        public const int BusTroubleXp = 10;
        public const int MaxMeterTenths = 40;
        public const int MaxFares = 6;

        public static bool RoleAllows(int role, int verb)
        {
            switch (verb)
            {
                case JobVerb.Arrest:
                case JobVerb.Clue:
                case JobVerb.Ticket:
                case JobVerb.Secure:
                case JobVerb.Warning:
                case JobVerb.Seizure:
                case JobVerb.Solved:
                    return role == ShiftIds.Investigator || role == ShiftIds.Swat;
                case JobVerb.Raid:
                case JobVerb.Rescue:
                    // the detective who named him goes in with the team
                    return role == ShiftIds.Swat || role == ShiftIds.Investigator;
                case JobVerb.BusFare:
                case JobVerb.BusStop:
                case JobVerb.BusFull:
                case JobVerb.BusTrouble:
                    return role == ShiftIds.BusDriver;
                case JobVerb.CabDrop:
                case JobVerb.CabTip:
                case JobVerb.CabLong:
                    return role == ShiftIds.CabDriver;
                case JobVerb.Tow:
                case JobVerb.CleanFix:
                case JobVerb.BoostOrder:
                    return role == ShiftIds.Mechanic;
                case JobVerb.Revive:
                case JobVerb.Transport:
                    return role == ShiftIds.Ems;
                case JobVerb.Repair:
                    return role == ShiftIds.Mechanic;
                case JobVerb.Visit:
                case JobVerb.RaceWin:
                case JobVerb.ChopSale:
                    return role == ShiftIds.Crew;
                case JobVerb.Ryde:
                    return true;
                case JobVerb.Chop:
                    return role == ShiftIds.Mechanic;
                default:
                    return false;
            }
        }

        public static PayLine For(int verb, int count)
        {
            if (count < 1) count = 1;
            switch (verb)
            {
                case JobVerb.Arrest: return Line(verb, ArrestCash, ArrestXp);
                case JobVerb.Clue: return Line(verb, ClueCash, ClueXp);
                case JobVerb.Raid: return Line(verb, RaidCash, RaidXp);
                case JobVerb.BusFare:
                    if (count > MaxFares) count = MaxFares;
                    var fare = Line(verb, FareCash * count, FareXp * count);
                    fare.Meter = count;
                    return fare;
                case JobVerb.BusStop: return Line(verb, 0, 2);
                case JobVerb.BusFull: return Line(verb, FullBusCash, 4);
                case JobVerb.Revive: return Line(verb, ReviveCash, ReviveXp);
                case JobVerb.Repair: return Line(verb, RepairCash, RepairXp);
                case JobVerb.Sale: return Line(verb, SaleCash, SaleXp);
                case JobVerb.Visit: return Line(verb, VisitCash, VisitXp);
                case JobVerb.Chop: return Line(verb, ChopCash, ChopXp);
                case JobVerb.ChopSale: return Line(verb, ChopSaleCash, ChopSaleXp);
                case JobVerb.Ticket: return Line(verb, TicketCash, TicketXp);
                case JobVerb.Secure: return Line(verb, SecureCash, SecureXp);
                case JobVerb.Warning: return Line(verb, WarningCash, WarningXp);
                case JobVerb.Seizure: return Line(verb, SeizureCash, SeizureXp);
                case JobVerb.Solved: return Line(verb, SolvedCash, SolvedXp);
                case JobVerb.Rescue: return Line(verb, RescueCash, RescueXp);
                case JobVerb.RaceWin: return Line(verb, RaceWinCash, RaceWinXp);
                case JobVerb.BoostOrder: return Line(verb, BoostOrderCash, BoostOrderXp);
                case JobVerb.BusTrouble: return Line(verb, BusTroubleCash, BusTroubleXp);
                case JobVerb.CleanFix: return Line(verb, CleanFixCash, CleanFixXp);
                default: return default;
            }
        }

        /// <summary>A Ryde fare: base plus the meter (one unit per 10 m, capped), tips from close passes on a rider in a
        /// hurry, half the cash on a quiet fare (it pays in turf), and the streak bonus on every fifth good ride.
        /// flags: bits 0..7 tips, bit 8 quiet, bit 9 streak.</summary>
        public static PayLine Ryde(int meterTenths, int tips, bool quiet, bool streak)
        {
            if (meterTenths < 0) meterTenths = 0;
            if (meterTenths > RydeMaxTenths) meterTenths = RydeMaxTenths;
            if (tips < 0) tips = 0;
            if (tips > RydeMaxTips) tips = RydeMaxTips;
            int cash = RydeBase + meterTenths * RydePerTenMeters + tips * RydeTipEach;
            if (quiet) cash /= 2;
            if (streak) cash += RydeStreakCash;
            var line = Line(JobVerb.Ryde, cash, 6 + (streak ? 10 : 0));
            line.Meter = meterTenths;
            line.Flags = tips | (quiet ? 256 : 0) | (streak ? 512 : 0);
            return line;
        }

        /// <summary>The clinic drop: a base plus most of his condition (0 to 100), so a fast careful run pays double a slow one.
        /// meter is the condition.</summary>
        public static PayLine Transport(int condition, bool hot = false, bool paramedic = false)
        {
            if (condition < 0) condition = 0;
            if (condition > 100) condition = 100;
            var line = Line(JobVerb.Transport, TransportBase + condition * 3 / 5, 15 + condition / 5);
            line.Meter = condition;
            if (paramedic) { line.Cash = line.Cash * (100 + EmsRank.ParamedicPercent) / 100; line.Flags |= 2; }
            if (hot) { line.Cash += HotBonus; line.Xp += 10; line.Flags |= 1; }
            return line;
        }

        public const int TransportBase = 20;
        public const int TowBase = 15;
        public const int TowPerTenMeters = 2;
        public const int TowMaxTenths = 30;

        /// <summary>A tow to the garage: a base plus the distance (one unit per 10 m, capped). meter is the units.</summary>
        public static PayLine Tow(int tenths)
        {
            if (tenths < 0) tenths = 0;
            if (tenths > TowMaxTenths) tenths = TowMaxTenths;
            var line = Line(JobVerb.Tow, TowBase + tenths * TowPerTenMeters, 10 + tenths / 2);
            line.Meter = tenths;
            return line;
        }
        /// <summary>Went in and treated before the scene was safe.</summary>
        public const int HotBonus = 25;

        /// <summary>Meter is tenths of ten meters (one unit per 10 m). Fast and no crashes adds the tip.</summary>
        public static PayLine Cab(int meterTenths, int crashes, bool fast, bool longFare)
        {
            if (meterTenths < 0) meterTenths = 0;
            if (meterTenths > MaxMeterTenths) meterTenths = MaxMeterTenths;
            if (crashes < 0) crashes = 0;
            if (crashes > 20) crashes = 20;
            var line = Line(JobVerb.CabDrop, CabBase + meterTenths * CabPerTenMeters, 12);
            line.Meter = meterTenths;
            int flags = crashes << 8;
            if (fast && crashes == 0)
            {
                line.Cash += CabTipCash;
                line.Also = JobVerb.CabTip;
                flags |= 1;
            }
            if (longFare)
            {
                line.Third = JobVerb.CabLong;
                flags |= 2;
            }
            line.Flags = flags;
            return line;
        }

        /// <summary>Rebuilds the same purse the client asked for. The server is the one that pays.</summary>
        public static PayLine FromRequest(int verb, int meter, int flags)
        {
            int crashes = (flags >> 8) & 255;
            bool fast = (flags & 1) != 0;
            bool longFare = (flags & 2) != 0;
            bool full = (flags & 4) != 0;
            if (verb == JobVerb.CabDrop) return Cab(meter, crashes, fast, longFare);
            if (verb == JobVerb.Tow) return Tow(meter);
            if (verb == JobVerb.Transport) return Transport(meter, (flags & 1) != 0, (flags & 2) != 0);
            if (verb == JobVerb.Ryde) return Ryde(meter, flags & 255, (flags & 256) != 0, (flags & 512) != 0);
            if (verb == JobVerb.BusFare)
            {
                int count = meter < 1 ? 1 : meter;
                var line = For(JobVerb.BusFare, count);
                line.Also = JobVerb.BusStop;
                line.Xp += 2;
                if (full)
                {
                    line.Third = JobVerb.BusFull;
                    line.Cash += FullBusCash;
                    line.Xp += 4;
                    line.Flags |= 4;
                }
                return line;
            }
            if (verb == JobVerb.BusStop)
            {
                var stop = For(JobVerb.BusStop, 1);
                if (full)
                {
                    stop.Third = JobVerb.BusFull;
                    stop.Cash += FullBusCash;
                    stop.Xp += 4;
                    stop.Flags |= 4;
                }
                return stop;
            }
            return For(verb, 1);
        }

        static PayLine Line(int verb, int cash, int xp) => new PayLine { Verb = verb, Cash = cash, Xp = xp };
    }
}
