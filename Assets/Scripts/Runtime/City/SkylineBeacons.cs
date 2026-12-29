// The red lights on the skyline's three spires: each comes up and goes down slowly, not quite together, brighter at night.
using UnityEngine;

namespace StreetEmpire.City
{
    public class SkylineBeacons : MonoBehaviour
    {
        public Renderer[] lamps = new Renderer[0];
        const float Seconds = 2.4f;
        MaterialPropertyBlock block; static readonly int Glow = Shader.PropertyToID("_EmissionColor");

        /// <summary>How lit a lamp is, 0 to 1, at this moment.</summary>
        public static float Level(float time, int lamp) => Mathf.SmoothStep(0f, 1f, Mathf.Sin((time / Seconds + lamp * 0.13f) * Mathf.PI * 2f) * 1.6f + 0.2f);

        void Update()
        {
            block ??= new MaterialPropertyBlock(); float h = Game.GameClock.Hour, night = h < DayCycle.SunriseHour || h > DayCycle.SunsetHour ? 1f : 0.35f;
            for (int i = 0; i < lamps.Length; i++) if (lamps[i] != null) { block.SetColor(Glow, new Color(9f, 0.55f, 0.4f) * (0.08f + Level(Time.time, i)) * night); lamps[i].SetPropertyBlock(block); }
        }
    }
}
