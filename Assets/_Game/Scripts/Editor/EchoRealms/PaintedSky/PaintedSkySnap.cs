using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Shirel.EchoRealms.PaintedSky
{
    /// Edit-mode look-dev renders of a candidate (no Play needed): the prefab opened in its preview scene, the profile's
    /// ambient trilight + fog applied for the render and restored, 960x540 per view. Captures are named scratch_* (debug).
    public static class PaintedSkySnap
    {
        public static string Snaps(string version, string folder, string prefix = "scratch_", string only = null, float solvedT = -1, string extra = null)
        {
            Directory.CreateDirectory(folder);
            var root = PrefabUtility.LoadPrefabContents(PaintedSkyBuilder.Folder(version) + "/Studio_Room.prefab");
            var prof = AssetDatabase.LoadAssetAtPath<EchoRealmProfile>(PaintedSkyBuilder.Profile);
            var so = new SerializedObject(prof);
            var mode = RenderSettings.ambientMode; var sky = RenderSettings.ambientSkyColor; var eq = RenderSettings.ambientEquatorColor; var gr = RenderSettings.ambientGroundColor;
            bool fog = RenderSettings.fog; var fm = RenderSettings.fogMode; var fc = RenderSettings.fogColor; float fd = RenderSettings.fogDensity;
            var log = new System.Text.StringBuilder();
            var go = new GameObject("snap cam");
            try
            {
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = so.FindProperty("ambientSky").colorValue;
                RenderSettings.ambientEquatorColor = so.FindProperty("ambientEquator").colorValue;
                RenderSettings.ambientGroundColor = so.FindProperty("ambientGround").colorValue;
                RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = so.FindProperty("fogColor").colorValue; RenderSettings.fogDensity = so.FindProperty("fogDensity").floatValue;
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, root.scene);
                var cam = go.AddComponent<Camera>();
                cam.scene = root.scene; cam.fieldOfView = 66; cam.nearClipPlane = .1f; cam.farClipPlane = 400;
                cam.clearFlags = CameraClearFlags.Skybox;
                var sb = go.AddComponent<Skybox>(); sb.material = (Material)so.FindProperty("cameraSky").objectReferenceValue;
                if (solvedT >= 0)
                {
                    foreach (var r in root.GetComponentsInChildren<Renderer>(true).Where(r => r.name.StartsWith("Beam") || r.name.StartsWith("Heart beam") || r.name.StartsWith("Temple outline"))) r.enabled = true;
                    var rig = root.transform.Find("Hidden bridge rig"); if (rig) { rig.gameObject.SetActive(true); rig.localPosition = Vector3.zero; }
                    var sh = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Temple seal shutter"); if (sh) sh.localPosition += Vector3.down * 3.15f;
                }
                var views = PaintedSkyViews.Views.ToList();
                if (extra != null)
                    foreach (var e in extra.Split(';'))
                    {
                        var q = e.Split(':'); var a = q[1].Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); var b = q[2].Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                        views.Add((q[0], new Vector3(a[0], a[1], a[2]), new Vector3(b[0], b[1], b[2])));
                    }
                foreach (var v in views)
                {
                    if (only != null && !only.Split(',').Contains(v.name)) continue;
                    go.transform.SetPositionAndRotation(root.transform.TransformPoint(v.eye), Quaternion.LookRotation(v.target - v.eye));
                    var rt = new RenderTexture(960, 540, 24) { hideFlags = HideFlags.DontSave };
                    cam.targetTexture = rt; cam.Render();
                    var act = RenderTexture.active; RenderTexture.active = rt;
                    var tex = new Texture2D(960, 540, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0); tex.Apply(); RenderTexture.active = act;
                    File.WriteAllBytes(Path.Combine(folder, prefix + v.name + ".png"), tex.EncodeToPNG());
                    Object.DestroyImmediate(tex); cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt);
                    log.Append(v.name + " ");
                }
            }
            finally
            {
                RenderSettings.ambientMode = mode; RenderSettings.ambientSkyColor = sky; RenderSettings.ambientEquatorColor = eq; RenderSettings.ambientGroundColor = gr;
                RenderSettings.fog = fog; RenderSettings.fogMode = fm; RenderSettings.fogColor = fc; RenderSettings.fogDensity = fd;
                PrefabUtility.UnloadPrefabContents(root);
            }
            return "snaps: " + log;
        }
    }
}
