// Fun audit 10: the scout car that rolls the street after the opening fight (MuggerOpening.Scout). Its own file:
// every component has to have a script file of its own name.
using UnityEngine;

namespace StreetEmpire.Game
{
    /// <summary>The scout car leaves the game once it is well away from the player, or after a minute and a half.</summary>
    public class ScoutDrive : MonoBehaviour
    {
        float t;
        void Update()
        {
            t += Time.deltaTime; var s = GameSession.Instance;
            bool far = s != null && s.player != null && (s.player.transform.position - transform.position).sqrMagnitude > 150f * 150f;
            var jc = GetComponent<JobCar>();
            // taken by the player: it is their car now (Carjack.Take), not the opening's to remove
            if (jc == null || !jc.enabled) { Destroy(this); return; }
            if (far || t > 90f) Destroy(gameObject);
        }
    }
}
