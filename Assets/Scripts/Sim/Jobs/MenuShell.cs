// Shared numbers for the phone menu and the room list.
// No Unity types. The title screen and the tests both call this.
using System.Globalization;

namespace StreetEmpire.Sim.Jobs
{
    public struct MenuBox
    {
        public float X, Y, W, H;
        public float Right => X + W;
        public float Bottom => Y + H;

        public bool Holds(MenuBox inner)
        {
            return inner.W >= 0f && inner.H >= 0f
                && inner.X >= X - 0.5f && inner.Y >= Y - 0.5f
                && inner.Right <= Right + 0.5f && inner.Bottom <= Bottom + 0.5f;
        }
    }

    public struct MenuPurse
    {
        public bool Known;
        public string Role;
        public int Rank;
        public int Xp;
        public int Cash;
        public string Goal0;
        public string Goal1;
        public string Goal2;
    }

    public struct MenuRoom
    {
        public string Id;
        public string Name;
        public int Players;
        public int Capacity;
        public string Region;
        public int PingMs;
        public bool HasPlayers;
        public bool HasPing;
    }

    public static class MenuShell
    {
        public const string EmptyRooms = "No rooms yet, create one";
        public const string NoPurse = "No saved shift yet";
        public const string NoGoals = "No shift picked yet";
        public const int TabHome = 0;
        public const int TabShifts = 1;
        public const int TabOnline = 2;

        public struct Place
        {
            public MenuBox Safe, Bar, Player, Goals, Play, Alt, Watch, List, Quick, Create, Nav, NavHome, NavShifts, NavOnline;
            public bool Tall;
        }

        public static Place Layout(float x, float y, float w, float h, int page)
        {
            var place = new Place();
            place.Safe = new MenuBox { X = x, Y = y, W = w, H = h };
            place.Tall = h >= w;
            float gap = h * 0.012f;
            if (gap < 8f) gap = 8f;
            float pad = w * 0.04f;
            if (pad < 12f) pad = 12f;
            float navH = place.Tall ? Clamp(h * 0.075f, 72f, 128f) : Clamp(h * 0.11f, 64f, 112f);
            float playH = place.Tall ? Clamp(h * 0.085f, 88f, 150f) : Clamp(h * 0.14f, 72f, 112f);
            float altH = playH * 0.72f;
            float innerX = x + pad;
            float innerW = w - pad * 2f;
            if (innerW < 40f) innerW = 40f;
            place.Nav = new MenuBox { X = innerX, Y = y + h - navH - gap, W = innerW, H = navH };
            float col = innerW / 3f;
            place.NavHome = new MenuBox { X = innerX, Y = place.Nav.Y, W = col - 6f, H = navH };
            place.NavShifts = new MenuBox { X = innerX + col, Y = place.Nav.Y, W = col - 6f, H = navH };
            place.NavOnline = new MenuBox { X = innerX + col * 2f, Y = place.Nav.Y, W = col - 6f, H = navH };
            float barH = Clamp(h * 0.05f, 44f, 84f);
            place.Bar = new MenuBox { X = innerX, Y = y + gap, W = innerW, H = barH };

            if (page == TabOnline)
                return Portal(place, gap, playH, innerX, innerW);

            float playW = place.Tall ? innerW : innerW * 0.34f;
            float playX = place.Tall ? innerX : innerX + (innerW - playW) * 0.5f;
            place.Play = new MenuBox { X = playX, Y = place.Nav.Y - gap - playH, W = playW, H = playH };
            place.Alt = new MenuBox { X = playX, Y = place.Play.Y - gap - altH, W = playW, H = altH };
            float watchH = altH * 0.7f;
            place.Watch = new MenuBox { X = playX, Y = place.Alt.Y - gap - watchH, W = playW, H = watchH };

            float top = place.Bar.Bottom + gap;
            float room = place.Watch.Y - gap - top;
            if (room < 80f) room = 80f;
            if (place.Tall)
            {
                float playerH = Clamp(room * 0.34f, 100f, 240f);
                float goalsH = Clamp(room * 0.28f, 88f, 200f);
                float used = playerH + goalsH + gap;
                if (used > room)
                {
                    float scale = room / used;
                    playerH *= scale;
                    goalsH *= scale;
                }
                place.Player = new MenuBox { X = innerX, Y = top, W = innerW, H = playerH };
                place.Goals = new MenuBox { X = innerX, Y = place.Player.Bottom + gap, W = innerW, H = goalsH };
            }
            else
            {
                float cardH = Clamp(room * 0.9f, 100f, 260f);
                place.Player = new MenuBox { X = innerX, Y = top, W = innerW * 0.30f, H = cardH };
                place.Goals = new MenuBox { X = innerX + innerW * 0.70f, Y = top, W = innerW * 0.30f, H = cardH };
            }
            return place;
        }

        static Place Portal(Place place, float gap, float playH, float innerX, float innerW)
        {
            float btnW = place.Tall ? (innerW - gap) / 2f : innerW * 0.26f;
            float btnY = place.Nav.Y - gap - playH;
            if (place.Tall)
            {
                place.Quick = new MenuBox { X = innerX, Y = btnY, W = btnW, H = playH };
                place.Create = new MenuBox { X = innerX + btnW + gap, Y = btnY, W = btnW, H = playH };
            }
            else
            {
                place.Quick = new MenuBox { X = innerX + innerW - btnW, Y = place.Bar.Bottom + gap, W = btnW, H = playH };
                place.Create = new MenuBox { X = place.Quick.X, Y = place.Quick.Bottom + gap, W = btnW, H = playH };
            }
            float cardH = place.Tall ? Clamp(place.Safe.H * 0.11f, 108f, 180f) : Clamp(place.Safe.H * 0.22f, 96f, 160f);
            place.Player = new MenuBox { X = innerX, Y = place.Bar.Bottom + gap, W = place.Tall ? innerW : innerW * 0.32f, H = cardH };
            float listTop = place.Player.Bottom + gap;
            float listBottom = place.Tall ? place.Quick.Y - gap : place.Nav.Y - gap;
            float listX = place.Tall ? innerX : place.Player.Right + gap;
            float listRight = place.Tall ? innerX + innerW : place.Quick.X - gap;
            float listW = listRight - listX;
            if (listW < 40f) listW = 40f;
            float listH = listBottom - listTop;
            if (listH < 72f) listH = 72f;
            place.List = new MenuBox { X = listX, Y = listTop, W = listW, H = listH };
            place.Play = place.Quick;
            place.Alt = place.Create;
            return place;
        }

        public static string CashText(MenuPurse purse) => purse.Known ? "$" + purse.Cash.ToString(CultureInfo.InvariantCulture) : "";

        public static string RankText(MenuPurse purse) => purse.Known ? "Rank " + purse.Rank.ToString(CultureInfo.InvariantCulture) : "";

        public static string XpText(MenuPurse purse) => purse.Known ? purse.Xp.ToString(CultureInfo.InvariantCulture) + " XP" : "";

        public static string RoleText(MenuPurse purse)
        {
            if (purse.Known && !string.IsNullOrEmpty(purse.Role)) return purse.Role;
            return NoPurse;
        }

        public static bool HasGoals(MenuPurse purse)
        {
            return !string.IsNullOrEmpty(purse.Goal0) || !string.IsNullOrEmpty(purse.Goal1) || !string.IsNullOrEmpty(purse.Goal2);
        }

        public static string GoalText(string label, int count, int need)
        {
            if (string.IsNullOrEmpty(label)) return "";
            if (need < 1) need = 1;
            if (count < 0) count = 0;
            if (count > need) count = need;
            return label + "  " + count.ToString(CultureInfo.InvariantCulture) + "/" + need.ToString(CultureInfo.InvariantCulture);
        }

        public static string RoomText(MenuRoom room)
        {
            string name = string.IsNullOrWhiteSpace(room.Name) ? "Room" : room.Name.Trim();
            string line = name;
            if (room.HasPlayers && room.Capacity > 0)
            {
                int players = room.Players < 0 ? 0 : room.Players;
                line += "  " + players.ToString(CultureInfo.InvariantCulture) + "/" + room.Capacity.ToString(CultureInfo.InvariantCulture);
            }
            if (!string.IsNullOrWhiteSpace(room.Region)) line += "  " + room.Region.Trim();
            if (room.HasPing && room.PingMs >= 0) line += "  " + room.PingMs.ToString(CultureInfo.InvariantCulture) + " ms";
            return line;
        }

        static float Clamp(float v, float lo, float hi)
        {
            if (v < lo) return lo;
            if (v > hi) return hi;
            return v;
        }
    }
}
