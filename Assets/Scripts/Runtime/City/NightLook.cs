// Night look: what changes on screen once the sun is down, on top of DayCycle's lights. A second global post
// volume (GraphicsSetup.NightProfile: more bloom, deeper color, cool shadows) fades in with DayCycle.Night, and
// the road takes a sheen, so the lamp pools, storefront spills and headlights streak on the asphalt.
using UnityEngine;
using UnityEngine.Rendering;

namespace StreetEmpire.City
{
    public class NightLook : MonoBehaviour
    {
        public DayCycle cycle;
        public Volume night;
        /// <summary>The asphalt tile material (an asset): its smoothness goes up at night and back by day.</summary>
        public Material road;
        public const float NightSheen = 0.42f;
        /// <summary>Block pass: the puddle material (an asset, PropBuilder.WetMaterial), a mirror. By day it is dull and
        /// part clear, a damp patch with some sky in it. At night it turns smoother and shows a little of the sky. It used to
        /// reflect 2.4 to 2.8 times what reached it, and under a dawn sky that was a neon blue blob (phone, build ea9ddff).</summary>
        public Material wet;
        public const float DayWet = 0.5f, NightWet = 0.8f;
        public static readonly Color DayWetColor = new(0.55f, 0.58f, 0.62f, 0.72f), NightWetColor = new(0.8f, 0.82f, 0.86f, 0.75f);
        /// <summary>0 by day, 1 at full night.</summary>
        public float Level { get; private set; }
        /// <summary>The night volume's weight and whether it has a profile (the tests read these).</summary>
        public float Weight => night != null ? night.weight : 0f;
        public bool Ready => night != null && night.sharedProfile != null;
        float last = -1f, daySheen = -1f;

        // the road material is a shared asset: put its day value back (play mode in the editor and the tests)
        void OnDisable()
        {
            if (road != null && daySheen >= 0f) road.SetFloat("_Smoothness", daySheen);
            if (wet != null) { wet.SetFloat("_Smoothness", DayWet); wet.SetColor("_BaseColor", DayWetColor); }
            daySheen = -1f; last = -1f;
        }

        void LateUpdate()
        {
            Level = cycle != null ? Mathf.Clamp01(cycle.Night) : 0f;
            if (Mathf.Abs(Level - last) < 0.004f) return;
            last = Level;
            if (night != null) { night.weight = Level; night.enabled = Level > 0.001f; }
            if (road != null)
            {
                if (daySheen < 0f) daySheen = road.GetFloat("_Smoothness");
                road.SetFloat("_Smoothness", Mathf.Lerp(daySheen, NightSheen, Level));
            }
            if (wet != null) { wet.SetFloat("_Smoothness", Mathf.Lerp(DayWet, NightWet, Level)); wet.SetColor("_BaseColor", Color.Lerp(DayWetColor, NightWetColor, Level)); }
        }
    }
}
