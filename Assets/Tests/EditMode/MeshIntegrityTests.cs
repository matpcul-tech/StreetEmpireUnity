// Window, glass and ambulance roof integrity. Buildings and vehicles both go through the
// Sovereign Assets mesh pass, so a torn clinic pane or a floating siren bar fails here.
using NUnit.Framework;
using StreetEmpire.EditorTools;
using UnityEditor;
using UnityEngine;

namespace StreetEmpire.Tests
{
    public class MeshIntegrityTests
    {
        static GameObject Load(string path)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(go, path);
            return go;
        }

        static void CheckGlass(GameObject model, bool vehicle, string label)
        {
            int glassSubs = 0;
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
            {
                var rend = mf.GetComponent<MeshRenderer>();
                if (mf.sharedMesh == null || rend == null) continue;
                var mats = rend.sharedMaterials;
                for (int s = 0; s < mf.sharedMesh.subMeshCount && s < mats.Length; s++)
                {
                    bool glass = MeshIntegrityFix.IsGlass(mats[s]) || mf.gameObject.name.ToLowerInvariant().Contains("glass");
                    if (!glass) continue;
                    glassSubs++;
                    float cover = MeshIntegrityFix.MinHullCover(mf.sharedMesh, s);
                    Assert.GreaterOrEqual(cover, 0.88f, label + " pane hull cover");
                    Assert.AreEqual(0, MeshIntegrityFix.ShardCount(mf.sharedMesh, s), label + " glass shards");
                    int tris = (int)mf.sharedMesh.GetIndexCount(s) / 3;
                    int inward = MeshIntegrityFix.InwardCount(mf.sharedMesh, s, vehicle);
                    Assert.LessOrEqual(inward, Mathf.Max(1, Mathf.CeilToInt(tris * 0.05f)), label + " inward glass");
                }
            }
            if (!vehicle) Assert.Greater(glassSubs, 0, label + " has window glass");
        }

        [Test]
        public void ClinicWindowsAreWholePanes()
        {
            var clinic = Load("Assets/Art/Models/Buildings/civic-clinic.glb");
            var copy = Object.Instantiate(clinic);
            MeshIntegrityFix.ApplyBuilding(copy);
            CheckGlass(copy, false, "civic-clinic");
            Object.DestroyImmediate(copy);
        }

        [Test]
        public void BuildingWindowsStayWholeAfterTheIntegrityPass()
        {
            foreach (var name in new[] { "house-01-bungalow", "apt-01-stucco", "store-barber", "civic-clinic", "civic-school" })
            {
                var src = Load("Assets/Art/Models/Buildings/" + name + ".glb");
                var copy = Object.Instantiate(src);
                MeshIntegrityFix.ApplyBuilding(copy);
                CheckGlass(copy, false, name);
                Object.DestroyImmediate(copy);
            }
        }

        [Test]
        public void AmbulanceGlassAndMarkingSurviveLod1()
        {
            var near = Load("Assets/Art/Models/Cars/V2/ambulance.glb");
            var far = Load("Assets/Art/Models/Cars/V2/LOD1/ambulance.glb");
            int NearTris(string part)
            {
                int n = 0;
                foreach (var mf in near.GetComponentsInChildren<MeshFilter>(true))
                {
                    var rend = mf.GetComponent<MeshRenderer>();
                    if (rend == null || mf.sharedMesh == null) continue;
                    var mats = rend.sharedMaterials;
                    for (int s = 0; s < mats.Length && s < mf.sharedMesh.subMeshCount; s++)
                        if (mats[s] != null && mats[s].name.ToLowerInvariant().Contains(part))
                            n += (int)mf.sharedMesh.GetIndexCount(s) / 3;
                }
                return n;
            }
            int FarTris(string part)
            {
                int n = 0;
                foreach (var mf in far.GetComponentsInChildren<MeshFilter>(true))
                {
                    var rend = mf.GetComponent<MeshRenderer>();
                    if (rend == null || mf.sharedMesh == null) continue;
                    var mats = rend.sharedMaterials;
                    for (int s = 0; s < mats.Length && s < mf.sharedMesh.subMeshCount; s++)
                        if (mats[s] != null && mats[s].name.ToLowerInvariant().Contains(part))
                            n += (int)mf.sharedMesh.GetIndexCount(s) / 3;
                }
                return n;
            }
            Assert.Greater(NearTris("glass"), 20, "ambulance near glass");
            Assert.Greater(NearTris("marking"), 20, "ambulance near red stripe");
            Assert.GreaterOrEqual(FarTris("glass"), NearTris("glass") * 0.9f, "LOD1 keeps near glass");
            Assert.GreaterOrEqual(FarTris("marking"), NearTris("marking") * 0.9f, "LOD1 keeps the red stripe");
            Assert.GreaterOrEqual(FarTris("light"), NearTris("light") * 0.9f, "LOD1 keeps lamps");
        }

        [Test]
        public void MeshIntegrityTreatsBuildingWindowsAndCarGlassAsPanes()
        {
            var lit = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default")) { name = "civic-clinic_windows_lit" };
            var glass = new Material(lit) { name = "v2-ambulance_glass" };
            var body = new Material(lit) { name = "v2-ambulance_paint" };
            Assert.IsTrue(MeshIntegrityFix.IsGlass(lit));
            Assert.IsTrue(MeshIntegrityFix.IsGlass(glass));
            Assert.IsFalse(MeshIntegrityFix.IsGlass(body));
            Object.DestroyImmediate(lit); Object.DestroyImmediate(glass); Object.DestroyImmediate(body);
        }
    }
}
