// Shift roster geometry. Tabs keep every role on screen. Cards for the open tab sit under them.
namespace StreetEmpire.Sim.Jobs
{
    public static class CastLayout
    {
        public static readonly string[] Tabs =
        {
            "Crew", "Investigator", "Bus Driver", "Cab Driver", "EMS", "Mechanic",
        };

        public static readonly string[] TabLabel =
        {
            "CREW", "INVESTIGATOR", "BUS", "CAB", "EMS", "MECHANIC",
        };

        public const float NameBand = 40f;
        public const float CardGap = 16f;

        public struct Frame
        {
            public MenuBox Back;
            public MenuBox Tabs;
            public float TabW;
            public float TabH;
            public float TabGap;
            public int TabRows;
            public int TabsPerRow;
            public MenuBox Cards;
            public bool EveryTabOnScreen;
            public bool RowFits;
        }

        /// <summary>Two rows of square cards when a role has several faces. One face stays one square card.</summary>
        public struct Grid
        {
            public int Columns;
            public int Rows;
            public float CardW;
            public float CardH;
            public float Photo;
            public float Gap;
            public bool Scrolls;
        }

        /// <summary>Cards across the top row. The crew tab has eight faces, four and four.</summary>
        public const int MaxColumns = 4;

        /// <summary>
        /// One card size for every tab. The size is the one that fits four cards across and two rows down in the card area,
        /// so a tab with one, two or seven faces draws the same card as the crew tab. Rows are centered by the screen.
        /// </summary>
        public static Grid Cards(MenuBox area, int count)
        {
            if (count < 1) count = 1;
            int rows = count > MaxColumns ? 2 : 1;
            int cols = count > MaxColumns ? MaxColumns : count;
            float gap = CardGap;
            float name = NameBand;
            float byW = (area.W - gap * (MaxColumns - 1)) / MaxColumns;
            float byH = (area.H - gap - name * 2f) / 2f;
            if (byW < 1f) byW = 1f;
            if (byH < 1f) byH = 1f;
            float photo = byW < byH ? byW : byH;
            float needW = cols * photo + (cols - 1) * gap;
            return new Grid
            {
                Columns = cols,
                Rows = rows,
                CardW = photo,
                CardH = photo + name,
                Photo = photo,
                Gap = gap,
                Scrolls = needW > area.W + 1f,
            };
        }

        /// <summary>How many cards sit on a row. The top row fills first.</summary>
        public static int RowCount(int count, int row)
        {
            if (count < 1) count = 1;
            if (count <= MaxColumns) return row == 0 ? count : 0;
            return row == 0 ? MaxColumns : count - MaxColumns;
        }

        public static int Widest(CastSlot[] slots)
        {
            int best = 1;
            if (slots == null) return best;
            for (int t = 0; t < Tabs.Length; t++)
            {
                int n = 0;
                for (int i = 0; i < slots.Length; i++)
                    if (slots[i].Group == Tabs[t]) n++;
                if (n > best) best = n;
            }
            return best;
        }

        public static Frame Place(float x, float y, float w, float h, int widest)
        {
            if (widest < 1) widest = 1;
            float pad = 18f;
            var back = new MenuBox { X = x + pad, Y = y + 10f, W = 240f, H = 72f };
            int n = Tabs.Length;
            float tabH = 64f;
            float gap = 10f;
            float innerW = w - pad * 2f;
            if (innerW < 80f) innerW = 80f;
            int rows = 1;
            int per = n;
            float tabW = (innerW - gap * (per - 1)) / per;
            if (tabW < 132f)
            {
                rows = 2;
                per = (n + 1) / 2;
                tabW = (innerW - gap * (per - 1)) / per;
            }
            float tabY = back.Bottom + 12f;
            float tabsH = rows * tabH + (rows - 1) * gap;
            float cardsY = tabY + tabsH + 12f;
            float cardsH = y + h - cardsY - 28f;
            if (cardsH < 180f) cardsH = 180f;
            float cardGap = 12f;
            float cardW = (innerW - cardGap * (widest - 1)) / widest;
            bool rowFits = cardW >= 156f;
            bool tabsOn = tabY + tabsH < y + h && cardsY + 160f <= y + h + 1f;
            return new Frame
            {
                Back = back,
                Tabs = new MenuBox { X = x + pad, Y = tabY, W = innerW, H = tabsH },
                TabW = tabW,
                TabH = tabH,
                TabGap = gap,
                TabRows = rows,
                TabsPerRow = per,
                Cards = new MenuBox { X = x + pad, Y = cardsY, W = innerW, H = cardsH },
                EveryTabOnScreen = tabsOn,
                RowFits = rowFits,
            };
        }
    }
}
