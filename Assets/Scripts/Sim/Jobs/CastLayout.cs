// Shift roster geometry. Tabs keep every role on screen. Cards for the open tab sit under them.
namespace StreetEmpire.Sim.Jobs
{
    public static class CastLayout
    {
        public static readonly string[] Tabs =
        {
            "Crew", "Investigator", "Bus Driver", "Cab Driver", "EMS", "Mechanic", "On the block",
        };

        public static readonly string[] TabLabel =
        {
            "CREW", "INVESTIGATOR", "BUS", "CAB", "EMS", "MECHANIC", "BLOCK",
        };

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
            float cardsH = y + h - cardsY - 16f;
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
