// Fills the slug to sprite table from Art/UI/RolePortraits. The boot scene references the asset.
using StreetEmpire.Boot;
using StreetEmpire.Sim.Jobs;
using UnityEditor;
using UnityEngine;

namespace StreetEmpire.EditorTools
{
    public static class RolePortraitBuilder
    {
        public const string AssetPath = RolePortraitTable.Folder + "/RolePortraits.asset";

        public static RolePortraitTable Ensure()
        {
            var table = AssetDatabase.LoadAssetAtPath<RolePortraitTable>(AssetPath);
            if (table == null)
            {
                table = ScriptableObject.CreateInstance<RolePortraitTable>();
                AssetDatabase.CreateAsset(table, AssetPath);
            }
            var slugs = new string[RoleLineup.All.Length + RoleLineup.CrewWear.Length];
            for (int i = 0; i < RoleLineup.All.Length; i++) slugs[i] = RoleLineup.All[i];
            for (int i = 0; i < RoleLineup.CrewWear.Length; i++) slugs[RoleLineup.All.Length + i] = RoleLineup.CrewWear[i];
            var faces = new Sprite[slugs.Length];
            for (int i = 0; i < slugs.Length; i++)
                faces[i] = Load(RolePortraitTable.PathFor(slugs[i]));
            table.Bind(slugs, faces);
            EditorUtility.SetDirty(table);
            return table;
        }

        static Sprite Load(string path)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite != null) return sprite;
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
