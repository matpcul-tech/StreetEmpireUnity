// Shuffle bag: deal every entry once, then refill. The same index never comes out twice in a row
// when the bag holds more than one entry, and a short recent window keeps a face from bouncing back
// immediately after a refill.
namespace StreetEmpire.Sim
{
    public sealed class ShuffleBag
    {
        readonly int count;
        readonly int[] order;
        readonly int[] recent;
        readonly int recentCap;
        int cursor;
        int last = -1;
        int recentLen;
        uint rng;

        public ShuffleBag(int count, uint seed, int recentWindow = 2)
        {
            this.count = count < 1 ? 1 : count;
            order = new int[this.count];
            recentCap = recentWindow < 1 ? 1 : recentWindow;
            recent = new int[recentCap];
            rng = seed == 0 ? 1u : seed;
            Refill(-1);
        }

        public int Count => count;
        public int Last => last;

        public int Next()
        {
            if (count == 1)
            {
                last = 0;
                Remember(0);
                return 0;
            }
            if (cursor >= count) Refill(last);
            int pick = TakeAvoidingRecent();
            last = pick;
            Remember(pick);
            return pick;
        }

        int TakeAvoidingRecent()
        {
            int fallback = cursor;
            for (int i = cursor; i < count; i++)
            {
                if (!SeenRecently(order[i]))
                {
                    Swap(i, cursor);
                    return order[cursor++];
                }
            }
            return order[fallback < count ? cursor++ : 0];
        }

        void Refill(int avoidFirst)
        {
            for (int i = 0; i < count; i++) order[i] = i;
            for (int i = count - 1; i > 0; i--)
            {
                int j = (int)(NextUInt() % (uint)(i + 1));
                Swap(i, j);
            }
            if (count > 1 && avoidFirst >= 0 && order[0] == avoidFirst)
            {
                int swapWith = 1 + (int)(NextUInt() % (uint)(count - 1));
                Swap(0, swapWith);
            }
            if (count > 2)
            {
                for (int i = 0; i < count; i++)
                {
                    if (!SeenRecently(order[i]) && order[i] != avoidFirst)
                    {
                        Swap(0, i);
                        break;
                    }
                }
            }
            cursor = 0;
        }

        bool SeenRecently(int value)
        {
            if (value == last) return true;
            for (int i = 0; i < recentLen; i++) if (recent[i] == value) return true;
            return false;
        }

        void Remember(int value)
        {
            if (recentCap <= 0) return;
            if (recentLen < recentCap)
            {
                recent[recentLen++] = value;
                return;
            }
            for (int i = 1; i < recentCap; i++) recent[i - 1] = recent[i];
            recent[recentCap - 1] = value;
        }

        void Swap(int a, int b)
        {
            int t = order[a];
            order[a] = order[b];
            order[b] = t;
        }

        uint NextUInt()
        {
            rng ^= rng << 13;
            rng ^= rng >> 17;
            rng ^= rng << 5;
            if (rng == 0) rng = 1u;
            return rng;
        }
    }
}
