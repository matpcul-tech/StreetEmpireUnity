// Driven cars use the same near and far meshes as the parked copies. PropInstancer switches parked cars to LOD1
// past 15 m; a taken car, a traffic car or a jacked car keeps that switch so a street of moving cars does not
// draw every body at full detail. Inside 15 m the close-up mesh stays, so the driving view is unchanged.
using StreetEmpire.City;
using UnityEngine;

namespace StreetEmpire.Vehicles
{
    public class CarLod : MonoBehaviour
    {
        public Mesh lod0, lod1;
        public float lod1Distance = 15f;
        MeshFilter filter;
        PropInstancer instancer;

        /// <summary>Put LOD switching on a driven car's Model object. Starts on the near mesh.</summary>
        public static CarLod Attach(GameObject model, Mesh lod0, Mesh lod1, float lod1Distance = 15f)
        {
            if (model == null || lod0 == null) return null;
            var lod = model.GetComponent<CarLod>() ?? model.AddComponent<CarLod>();
            lod.lod0 = lod0; lod.lod1 = lod1; lod.lod1Distance = lod1Distance;
            lod.filter = model.GetComponent<MeshFilter>();
            if (lod.filter != null) lod.filter.sharedMesh = lod0;
            return lod;
        }

        void Awake()
        {
            if (filter == null) filter = GetComponent<MeshFilter>();
        }

        void LateUpdate()
        {
            if (filter == null || lod0 == null) return;
            var cam = Camera.main; if (cam == null) return;
            if (instancer == null) instancer = FindFirstObjectByType<PropInstancer>();
            float scale = instancer != null ? instancer.distanceScale : 1f;
            var want = lod1 != null && Vector3.Distance(cam.transform.position, transform.position) > lod1Distance * scale ? lod1 : lod0;
            if (filter.sharedMesh != want) filter.sharedMesh = want;
        }
    }
}
