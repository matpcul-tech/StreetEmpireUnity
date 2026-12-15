// The worn mesh stays the picked slug, including a second apply that stands in for respawn.
using NUnit.Framework;
using StreetEmpire.Boot;
using StreetEmpire.Game;
using UnityEngine;

namespace StreetEmpire.Tests
{
    public class RoleWearEditTests
    {
        [Test]
        public void ChosenSlugSwapsTheBodyAndRespawnKeepsIt()
        {
            LookChoice.Clear();
            var castGo = new GameObject("Role Cast");
            var cast = castGo.AddComponent<RoleCast>();
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var tpl = new GameObject("det template");
            var tplModel = new GameObject("Model");
            tplModel.transform.SetParent(tpl.transform, false);
            var tplRend = tplModel.AddComponent<SkinnedMeshRenderer>();
            var det = new Material(shader) { name = "det-m-1" };
            tplRend.sharedMaterial = det;
            tplModel.AddComponent<Animator>();
            cast.investigator = new[] { tpl };
            tpl.SetActive(false);

            var player = new GameObject("player");
            var oldModel = new GameObject("Model");
            oldModel.transform.SetParent(player.transform, false);
            var oldRend = oldModel.AddComponent<SkinnedMeshRenderer>();
            oldRend.sharedMaterial = new Material(shader) { name = "player" };
            var wear = player.AddComponent<RoleWear>();
            LookChoice.Set("det-m-1");
            try
            {
                Assert.IsTrue(wear.Apply(), "the detective body is on the cast");
                var worn = player.GetComponentInChildren<SkinnedMeshRenderer>();
                Assert.IsNotNull(worn);
                Assert.IsTrue(LookChoice.Same(worn.sharedMaterial.name, "det-m-1"));
                Assert.AreEqual("det-m-1", LookChoice.AfterRespawn());
                Assert.IsTrue(wear.Apply(), "respawn applies the same slug again");
                worn = player.GetComponentInChildren<SkinnedMeshRenderer>();
                Assert.IsTrue(LookChoice.Same(worn.sharedMaterial.name, "det-m-1"));
                Assert.IsNull(cast.BodyForSlug("not-a-slug"));
                var crewTpl = new GameObject("reds template");
                var crewModel = new GameObject("Model");
                crewModel.transform.SetParent(crewTpl.transform, false);
                var crewRend = crewModel.AddComponent<SkinnedMeshRenderer>();
                var red = new Material(shader) { name = "reds-m-3" };
                crewRend.sharedMaterial = red;
                crewModel.AddComponent<Animator>();
                cast.crew = new[] { crewTpl };
                crewTpl.SetActive(false);
                LookChoice.Set("reds-m-3");
                Assert.IsTrue(wear.Apply(), "a crew portrait wears that body, not the default mesh");
                worn = player.GetComponentInChildren<SkinnedMeshRenderer>();
                Assert.IsTrue(LookChoice.Same(worn.sharedMaterial.name, "reds-m-3"));
                Object.DestroyImmediate(red);
                Object.DestroyImmediate(crewTpl);
            }
            finally
            {
                LookChoice.Clear();
                Object.DestroyImmediate(player);
                Object.DestroyImmediate(tpl);
                Object.DestroyImmediate(castGo);
                Object.DestroyImmediate(det);
            }
        }
    }
}
