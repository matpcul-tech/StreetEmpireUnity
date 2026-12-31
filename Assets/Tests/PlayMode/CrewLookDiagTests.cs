using System.Collections;
using System.Linq;
using System.Text;
using NUnit.Framework;
using StreetEmpire.Boot;
using StreetEmpire.Game;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    [PrebuildSetup(typeof(SceneSetup))]
    public class CrewLookDiagTests
    {
        [UnityTest]
        public IEnumerator LogCrewRendererState()
        {
            MuggerOpening.AutoStart = false; TurfWar.AutoStart = true; Time.timeScale = 1f;
            SceneManager.LoadScene("Eastside");
            for (int i = 0; i < 8; i++) yield return null;
            var sb = new StringBuilder();
            var player = GameSession.Instance != null ? GameSession.Instance.player : null;
            if (player != null) Dump(sb, "PLAYER", player.gameObject);
            var turf = TurfWar.Instance;
            if (turf != null)
            {
                foreach (var t in turf.crewTemplates ?? new GameObject[0]) Dump(sb, "crewTemplate", t);
                foreach (var t in turf.crewWave5Templates ?? new GameObject[0]) Dump(sb, "wave5Template", t);
                foreach (var t in turf.templates ?? new GameObject[0]) Dump(sb, "localsTemplate", t);
            }
            foreach (var b in Brawler.All) Dump(sb, "live", b.gameObject);
            Debug.Log("[CrewLookDiag]\n" + sb);
            Assert.Pass();
        }

        static void Dump(StringBuilder sb, string tag, GameObject go)
        {
            if (go == null) { sb.AppendLine(tag + " null"); return; }
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var m = r.sharedMaterial;
                var block = new MaterialPropertyBlock();
                r.GetPropertyBlock(block);
                Color bc = block.HasColor("_BaseColor") ? block.GetColor("_BaseColor") : new Color(-1, -1, -1);
                sb.Append(tag).Append(' ').Append(go.name).Append(" active=").Append(go.activeInHierarchy)
                  .Append(" rend=").Append(r.GetType().Name).Append('/').Append(r.name)
                  .Append(" enabled=").Append(r.enabled)
                  .Append(" layers=").Append(r.renderingLayerMask)
                  .Append(" probes=").Append(r.lightProbeUsage)
                  .Append(" recvShadow=").Append(r.receiveShadows)
                  .Append(" mat=").Append(m ? m.name : "null")
                  .Append(" shader=").Append(m && m.shader ? m.shader.name : "null")
                  .Append(" base=").Append(m && m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") ? m.GetTexture("_BaseMap").name : "none")
                  .Append(" baseColor=").Append(m && m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor").ToString() : "na")
                  .Append(" mpb=").Append(r.HasPropertyBlock())
                  .Append(" mpbBase=").Append(bc)
                  .Append(" scale=").Append(r.transform.lossyScale)
                  .AppendLine();
                if (r is SkinnedMeshRenderer s && s.sharedMesh)
                {
                    var mesh = s.sharedMesh;
                    var n = mesh.normals;
                    sb.Append("    mesh ").Append(mesh.name).Append(" verts=").Append(mesh.vertexCount)
                      .Append(" normals=").Append(n.Length).Append(" tangents=").Append(mesh.tangents.Length)
                      .Append(" colors=").Append(mesh.colors.Length).Append(" sub=").Append(mesh.subMeshCount).AppendLine();
                }
            }
        }
    }
}
