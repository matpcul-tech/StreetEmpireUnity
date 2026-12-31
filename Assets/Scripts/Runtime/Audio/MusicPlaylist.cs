// Shuffled playlist (a shuffle bag) for the gameplay music. Every song plays once before any song
// plays again, and the first song of a new round is never the song that just finished, so nothing
// repeats back to back. Pure logic with no Unity types, so EditMode tests can drive it directly.
using System;
using System.Collections.Generic;

namespace StreetEmpire.Audio
{
    public sealed class MusicPlaylist
    {
        readonly string[] songs;
        readonly List<string> bag = new List<string>();
        readonly Random rng;

        public MusicPlaylist(string[] songs, int seed)
        {
            this.songs = songs ?? new string[0];
            rng = new Random(seed);
        }

        public MusicPlaylist(string[] songs) : this(songs, Environment.TickCount) { }

        /// <summary>The song that was handed out last, or null before the first one.</summary>
        public string Last { get; private set; }

        /// <summary>How many songs are left in the current round.</summary>
        public int RemainingInRound => bag.Count;

        /// <summary>How many full rounds have been dealt.</summary>
        public int RoundsStarted { get; private set; }

        public string Next()
        {
            if (songs.Length == 0) return "";
            if (bag.Count == 0) Refill();
            int pick = 0;
            if (bag[pick] == Last && bag.Count > 1)
            {
                // Only possible at the start of a new round: swap with a later song that is different.
                for (int i = 1; i < bag.Count; i++)
                {
                    if (bag[i] != Last) { var t = bag[0]; bag[0] = bag[i]; bag[i] = t; break; }
                }
                pick = 0;
            }
            string id = bag[pick];
            bag.RemoveAt(pick);
            Last = id;
            return id;
        }

        /// <summary>Record a song that started outside the playlist (the menu song), so the next pick is not the same song.</summary>
        public void NotePlayed(string id)
        {
            if (!string.IsNullOrEmpty(id)) Last = id;
        }

        void Refill()
        {
            bag.Clear();
            bag.AddRange(songs);
            for (int i = bag.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                var t = bag[i]; bag[i] = bag[j]; bag[j] = t;
            }
            RoundsStarted++;
        }
    }
}
