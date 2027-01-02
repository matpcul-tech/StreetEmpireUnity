// LOOK CLOSER: for a few seconds the street goes dark and blue, and what matters at the scene lights up where it lies. The
// prints he left lead off the way he went. It ends by itself, so nobody plays the whole game in it.
using System.Collections.Generic;
using StreetEmpire.Sim.Jobs;
using UnityEngine;
using UnityEngine.Rendering;

namespace StreetEmpire.Game
{
    [DefaultExecutionOrder(8000)]   // after the camera has taken its place
    public class CaseVision : MonoBehaviour
    {
        public const float Seconds = 6f;
        static readonly Color Night = new Color(0.01f, 0.045f, 0.12f, 0.66f), Warm = new Color(1f, 0.56f, 0.1f), Cold = new Color(0.25f, 0.85f, 1f);

        public static CaseVision Instance { get; private set; }
        public static bool On => Instance != null;
        /// <summary>How many things are lit.</summary>
        public int Lit => marks.Count;

        CrimeScene scene; float age; Material halo, trail, dark, hot, step; Transform pane; Camera cam; Texture2D soft; readonly List<Object> made = new();
        readonly List<(Transform at, Transform glow, int item, float size)> marks = new(); readonly List<GameObject> worn = new(); readonly List<Transform> steps = new();

        /// <summary>Look at this scene. Again while it runs starts it over.</summary>
        public static void Look(CrimeScene at)
        {
            if (at == null) return;
            if (Instance != null) { if (Instance.scene == at) { Instance.age = Mathf.Min(Instance.age, 0.4f); return; } DestroyImmediate(Instance.gameObject); }
            var v = new GameObject("Detective Vision").AddComponent<CaseVision>(); Instance = v; v.scene = at; v.Build();
        }

        void Build()
        {
            var fx = CombatFx.Instance; cam = Camera.main; if (fx == null || fx.particleMat == null) return;
            Material Make(string name, Texture tex, Color c, int queue) { var m = new Material(fx.particleMat) { name = name, renderQueue = queue }; made.Add(m); m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", c); return m; }
            // the street goes dark behind one sheet of blue right in front of the lens, and the lights are drawn after it. It is the same on
            // every phone and every quality setting; nothing of the town's own look is touched.
            dark = Make("Vision dark", Texture2D.whiteTexture, Night, 3050); pane = Flat(dark, 1f); pane.name = "Vision dark";
            const int n = 64; soft = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; made.Add(soft); var px = new Color[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { float d = new Vector2(x - 31.5f, y - 31.5f).magnitude / 31.5f, ring = Mathf.Exp(-Mathf.Pow((d - 0.8f) / 0.06f, 2f)) * 0.8f; px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(Mathf.Pow(Mathf.Clamp01(1f - d), 2f) * 0.75f + ring)); }
            soft.SetPixels(px); soft.Apply();
            halo = Make("Clue light", soft, Warm, 3100); trail = Make("Clue light, people", soft, Cold, 3100); hot = Make("Clue", Texture2D.whiteTexture, new Color(1f, 0.8f, 0.42f, 0.62f), 3110); step = Make("Trail", Texture2D.whiteTexture, new Color(0.45f, 0.92f, 1f, 0.9f), 3110);

            for (int i = 0; i < scene.Items.Length && i < scene.Work.Done.Length; i++)
            {
                var at = scene.Items[i]; if (at == null || scene.Work.Done[i]) continue; bool person = scene.Setup.Items[i].Type == SceneItemType.Witness;
                marks.Add((at, Flat(person ? trail : halo, person ? 1.5f : 1.2f), i, person ? 1.5f : 1.2f));
                if (!person) foreach (var r in at.GetComponentsInChildren<MeshRenderer>()) Light(r, hot);
            }
            Trail();
        }

        /// <summary>His own prints, off the way he ran. Only when the scene has a clean print to follow.</summary>
        void Trail()
        {
            int from = System.Array.FindIndex(scene.Setup.Items, i => i.Tag == ClueTag.Shoes); if (from < 0 || from >= scene.Items.Length || scene.Items[from] == null) return;
            var a = scene.Items[from].position; var way = a - scene.Center; way.y = 0f; way = way.sqrMagnitude > 0.01f ? way.normalized : Vector3.forward; var side = new Vector3(way.z, 0f, -way.x); string print = CrimeScene.Print(scene.Setup.Night[scene.Setup.Culprit, Fact.Shoes]);
            for (int k = 1; k <= 9; k++)
            {
                var at = CrimeScene.Ground(a + way * (k * 0.8f) + side * (k % 2 == 0 ? 0.13f : -0.13f)); var t = PropModel.Tool(print, transform, Vector3.zero); if (t == null) return;
                t.SetPositionAndRotation(at, Quaternion.LookRotation(way)); t.localScale = Vector3.one * 1.2f; foreach (var r in t.GetComponentsInChildren<MeshRenderer>()) Light(r, step); t.gameObject.SetActive(false); steps.Add(t);
            }
        }

        /// <summary>The thing once more, drawn over the dark in light.</summary>
        void Light(MeshRenderer r, Material m)
        {
            var mesh = r.GetComponent<MeshFilter>(); if (mesh == null || mesh.sharedMesh == null) return;
            var go = new GameObject("Lit"); go.transform.SetParent(r.transform, false); go.AddComponent<MeshFilter>().sharedMesh = mesh.sharedMesh; var l = go.AddComponent<MeshRenderer>(); l.sharedMaterial = m; l.shadowCastingMode = ShadowCastingMode.Off; worn.Add(go);
        }

        Transform Flat(Material m, float size)
        {
            var go = new GameObject("Clue light"); go.transform.SetParent(transform, false); var mesh = new Mesh { vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f) }, uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right }, colors = new[] { Color.white, Color.white, Color.white, Color.white }, triangles = new[] { 0, 1, 2, 0, 2, 3 } }; mesh.RecalculateNormals(); mesh.RecalculateBounds(); made.Add(mesh);
            go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; return go.transform;
        }

        void LateUpdate()
        {
            age += Time.deltaTime;
            if (age >= Seconds || scene == null || JobStage.Active) { Destroy(gameObject); return; }
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Min(age / 0.35f, (Seconds - age) / 0.6f));
            if (pane != null && cam != null)
            {
                float near = cam.nearClipPlane + 0.06f; var c = Night; c.a *= k; dark.SetColor("_BaseColor", c); var t = cam.transform;
                pane.SetPositionAndRotation(t.position + t.forward * near, t.rotation * Quaternion.Euler(-90f, 0f, 0f)); pane.localScale = Vector3.one * (near * 9f);
            }
            foreach (var (at, glow, item, size) in marks)
            {
                bool left = at != null && !scene.Work.Done[item]; glow.gameObject.SetActive(left); if (!left) continue;
                glow.position = CrimeScene.Ground(at.position) + Vector3.up * 0.03f; glow.localScale = Vector3.one * (size * k * (1f + 0.12f * Mathf.Sin(age * 5f + item)));
            }
            for (int i = 0; i < steps.Count; i++) if (!steps[i].gameObject.activeSelf && age > 0.5f + i * 0.16f) steps[i].gameObject.SetActive(true);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            foreach (var o in worn) if (o != null) Destroy(o);
            foreach (var o in made) if (o != null) Destroy(o);
        }
    }
}
