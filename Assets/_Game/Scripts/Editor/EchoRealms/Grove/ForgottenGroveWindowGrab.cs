using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Shirel.EchoRealms.Grove
{
    /// B5a evidence: captures an editor window's own back buffer from inside Unity (GUIView.GrabPixels, internal API
    /// reached by reflection), so the PNG holds only that window, never what the OS shows on top of it.
    public static class ForgottenGroveWindowGrab
    {
        public static string Grab(string windowTitle, string pngPath)
        {
            var window = Resources.FindObjectsOfTypeAll<EditorWindow>().FirstOrDefault(w => w.titleContent.text == windowTitle);
            if (!window) return "no window titled " + windowTitle;
            window.Repaint();
            var flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            var parent = typeof(EditorWindow).GetField("m_Parent", flags)?.GetValue(window);
            if (parent == null) return "window has no m_Parent";
            var repaint = parent.GetType().GetMethod("RepaintImmediately", flags, null, System.Type.EmptyTypes, null);
            var grab = parent.GetType().GetMethod("GrabPixels", flags, null, new[] { typeof(RenderTexture), typeof(Rect) }, null);
            if (grab == null) return "GrabPixels not found on " + parent.GetType().Name;

            float scale = EditorGUIUtility.pixelsPerPoint;
            var pos = window.position;
            int w = Mathf.RoundToInt(pos.width * scale), h = Mathf.RoundToInt(pos.height * scale);
            var rt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32) { hideFlags = HideFlags.DontSave };
            rt.Create();
            var prev = RenderTexture.active;
            try
            {
                repaint?.Invoke(parent, null);
                grab.Invoke(parent, new object[] { rt, new Rect(0, 0, w, h) });
                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                // The GUIView back buffer arrives upside down: flip rows so the PNG reads like the window.
                var px = tex.GetPixels32();
                var flipped = new Color32[px.Length];
                for (int y = 0; y < h; y++) System.Array.Copy(px, y * w, flipped, (h - 1 - y) * w, w);
                tex.SetPixels32(flipped);
                tex.Apply();
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(pngPath)));
                File.WriteAllBytes(pngPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                return $"grabbed {w}x{h} from {parent.GetType().Name} (repaint {(repaint != null)})";
            }
            finally
            {
                RenderTexture.active = prev;
                rt.Release();
                Object.DestroyImmediate(rt);
            }
        }
    }
}
