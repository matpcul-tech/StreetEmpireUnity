// Per-role rank, XP, and cash. JsonUtility shape stored in Cloud Save when the player chooses Online.
// Nothing here signs in or writes to the network. Offline play does not call Cloud Save.
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace StreetEmpire.Multiplayer
{
    [Serializable]
    public class RoleProgress
    {
        public CityRole Role;
        public int Rank = 1;
        public int Xp;
        public int Cash;
    }

    [Serializable]
    public class PlayerProfile
    {
        public string PlayerKey;
        public RoleProgress[] Roles;

        public static PlayerProfile Create(ulong clientId)
        {
            var values = (CityRole[])Enum.GetValues(typeof(CityRole));
            var roles = new RoleProgress[values.Length];
            for (int i = 0; i < values.Length; i++)
                roles[i] = new RoleProgress { Role = values[i], Rank = 1, Xp = 0, Cash = 0 };
            return new PlayerProfile
            {
                PlayerKey = clientId.ToString(CultureInfo.InvariantCulture),
                Roles = roles,
            };
        }

        public RoleProgress Find(CityRole role)
        {
            if (Roles != null)
            {
                for (int i = 0; i < Roles.Length; i++)
                    if (Roles[i] != null && Roles[i].Role == role) return Roles[i];
            }
            var grown = new List<RoleProgress>();
            if (Roles != null) grown.AddRange(Roles);
            var slot = new RoleProgress { Role = role, Rank = 1, Xp = 0, Cash = 0 };
            grown.Add(slot);
            Roles = grown.ToArray();
            return slot;
        }

        public string ToJson() => JsonUtility.ToJson(this);

        public static PlayerProfile FromJson(string json) => JsonUtility.FromJson<PlayerProfile>(json);
    }
}
