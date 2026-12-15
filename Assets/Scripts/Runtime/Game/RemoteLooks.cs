// Other people in the room, wearing the body they picked. The seat list carries the slug code.
// Their walk is not replicated yet, so they stand on the curb where you can see the look.
using StreetEmpire.Boot;
using StreetEmpire.Sim.Jobs;
using UnityEngine;

namespace StreetEmpire.Game
{
    public class RemoteLooks : MonoBehaviour
    {
        GameObject[] shown = new GameObject[16];
        ulong[] ids = new ulong[16];

        void LateUpdate()
        {
            int n = ShiftSync.RemoteCount;
            if (n > shown.Length) n = shown.Length;
            var cast = RoleCast.Instance;
            var session = GameSession.Instance;
            Vector3 origin = session != null ? session.spawn : Vector3.zero;
            for (int i = 0; i < shown.Length; i++)
            {
                if (i >= n || !ShiftSync.HasLocal || ShiftSync.Remotes[i].Id == ShiftSync.LocalId || ShiftSync.Remotes[i].Code == 0)
                {
                    if (shown[i] != null) { Destroy(shown[i]); shown[i] = null; ids[i] = 0; }
                    continue;
                }
                var remote = ShiftSync.Remotes[i];
                if (shown[i] != null && ids[i] == remote.Id && shown[i].name == RoleLineup.FromCode(remote.Code))
                {
                    shown[i].transform.position = origin + new Vector3(3f + i * 1.6f, 0f, 8f);
                    continue;
                }
                if (shown[i] != null) Destroy(shown[i]);
                shown[i] = null;
                ids[i] = remote.Id;
                if (cast == null) continue;
                var slug = RoleLineup.FromCode(remote.Code);
                var tpl = cast.BodyForSlug(slug);
                if (tpl == null) continue;
                var go = Instantiate(tpl, origin + new Vector3(3f + i * 1.6f, 0f, 8f), Quaternion.identity, transform);
                go.name = slug;
                go.SetActive(true);
                var cc = go.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                var body = go.GetComponent<NpcBody>();
                if (body != null) body.enabled = false;
                var cop = go.GetComponent<Cop>();
                if (cop != null) cop.enabled = false;
                var ped = go.GetComponent<Ped>();
                if (ped != null) ped.enabled = false;
                shown[i] = go;
            }
        }

        void OnDestroy()
        {
            for (int i = 0; i < shown.Length; i++)
                if (shown[i] != null) Destroy(shown[i]);
        }
    }
}
