using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Shirel.EchoRealms.Grotto
{
    /// Post-build pass on a built Grotto candidate (run after every Studio `build`, before `validate`). Idempotent.
    /// 1. Light isolation: every room renderer draws on Light Layer 4 only (the Lobby sun and neighbour RoomLights are on
    ///    Default and cannot light the cave); the hull's shadow-only twins stay on Default so the sun cannot reach players
    ///    inside. Room renderers cast no shadows (no shadowed light reaches them).
    /// 2. Crystal lights: no shadows, mask Default + Layer 4 (players are lit too), range clamped so the whole light sphere
    ///    stays inside the footprint (no leak past it).
    /// 3. Resonance reserves A/B/C for B7b: empty markers on the ground at the reserved pads, no mechanism.
    public static partial class CrystalGrottoBuilder
    {
        public static string Folder(string version) => $"Assets/_Game/Rooms/StudioDrafts/CrystalGrotto/{version}";

        public static string PostBuild(string version)
        {
            string prefabPath = Folder(version) + "/Studio_Room.prefab";
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            var log = new StringBuilder($"post-build {version}: ");
            try
            {
                // B7b: resonance puzzle, stele, reward hook and player fill first, so the passes below cover them too.
                log.Append(BuildResonance(root));
                int room = 0, twins = 0;
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.name.StartsWith("Hull shadow"))
                    {
                        r.renderingLayerMask = 1; r.shadowCastingMode = ShadowCastingMode.ShadowsOnly; twins++;
                        continue;
                    }
                    r.renderingLayerMask = RoomLayer;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    room++;
                }
                log.Append($"{room} renderers on Light Layer 4, {twins} shadow-only sun blockers; ");

                var lights = root.GetComponentsInChildren<Light>(true);
                var clamps = new StringBuilder();
                foreach (var l in lights)
                {
                    l.shadows = LightShadows.None;
                    l.renderingLayerMask = (int)(1u | RoomLayer);
                    var p = root.transform.InverseTransformPoint(l.transform.position);
                    float limit = new[] { p.x + 27.5f, 27.5f - p.x, p.z + 32.5f, 32.5f - p.z, p.y + 3f, 22.3f - p.y }.Min() - .1f;
                    if (l.range > limit) { clamps.Append($" {l.name} {l.range:0.##}->{limit:0.##}"); l.range = limit; }
                }
                log.Append($"{lights.Length} lights (shadows off, mask Default+L4); clamped:{(clamps.Length == 0 ? " none" : clamps.ToString())}; ");

                var reserves = root.transform.Find("Resonance reserves");
                if (reserves) Object.DestroyImmediate(reserves.gameObject);
                reserves = new GameObject("Resonance reserves").transform;
                reserves.SetParent(root.transform, false);
                var terrain = root.GetComponentsInChildren<MeshCollider>(true).Where(c => c.transform.GetComponentsInParent<Transform>(true).Any(t => t.name == "BakedTerrain")
                    && !c.transform.GetComponentsInParent<Transform>(true).Any(t => t.name == "Fitted geometry")).ToArray();
                foreach (var (id, at) in new[] { ("A", ReserveA), ("B", ReserveB), ("C", ReserveC) })
                {
                    var origin = root.transform.TransformPoint(new Vector3(at.x, 30, at.y));
                    float y = float.NaN;
                    foreach (var c in terrain)
                        if (c.Raycast(new Ray(origin, Vector3.down), out var hit, 60) && (float.IsNaN(y) || hit.point.y > y)) y = hit.point.y;
                    var marker = new GameObject($"Resonance reserve {id}").transform;
                    marker.SetParent(reserves, false);
                    marker.localPosition = new Vector3(at.x, float.IsNaN(y) ? 0 : root.transform.InverseTransformPoint(new Vector3(0, y, 0)).y, at.y);
                    log.Append($"reserve {id} at {marker.localPosition.x:0.##},{marker.localPosition.y:0.##},{marker.localPosition.z:0.##}; ");
                }

                var echo = root.GetComponentInChildren<EchoRealmRoom>(true);
                if (echo)
                {
                    var so = new SerializedObject(echo);
                    log.Append($"EchoRealmRoom ownsRoomLights={echo.OwnsRoomLights} cameraVolume={so.FindProperty("cameraVolume").boundsValue}");
                }
                else log.Append("EchoRealmRoom MISSING");
                AssetDatabase.SaveAssets();
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            return log.ToString();
        }
    }
}
