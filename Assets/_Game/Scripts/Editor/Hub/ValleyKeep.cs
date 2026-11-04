// Keeps hand/Astra-built work alive across ValleyBuilder rebuilds.
// 1) Roots TEMPLE_Expedition / VILLAGE_Astra live at scene root, outside the generator's destroy scope (it only deletes VALLEY_Reclaimed + archive).
// 2) Existing objects that the generator re-places (pyramid B, portal group, gateway, pavilion) are snapshotted to Docs/Hub/keepers.json and re-applied at the end of Step2.
// 3) Generated vegetation/rocks inside the keep-clear bounds of those roots is removed after each build.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class ValleyKeep
{
    const string JsonPath = "Docs/Hub/keepers.json";
    static readonly string[] Roots = { "TEMPLE_Expedition", "VILLAGE_Astra" };
    static readonly string[] Tracked = { "temple_scene (1)", "HUB_KeepersCourt/Layout/Portal", "Gateway", "Pavilion_Quest" };

    [System.Serializable] class Entry { public string key; public Vector3 pos, euler, scale; public bool active; }
    [System.Serializable] class Data { public List<Entry> items = new List<Entry>(); }

    static Transform Find(string key)
    {
        if (key.Contains("/")) { var g = GameObject.Find(key); if (g) return g.transform; }
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include)) if (t.name == key) return t;
        return null;
    }

    [MenuItem("Tools/Reliquary/Valley/Snapshot Keepers")]
    public static string Snapshot()
    {
        var d = new Data();
        foreach (var k in Tracked)
        {
            var t = Find(k); if (!t) continue;
            d.items.Add(new Entry { key = k, pos = t.position, euler = t.eulerAngles, scale = t.localScale, active = t.gameObject.activeSelf });
        }
        File.WriteAllText(JsonPath, JsonUtility.ToJson(d, true));
        return "keepers snapshot: " + d.items.Count + " objects -> " + JsonPath;
    }

    public static string Apply()
    {
        // LIFE spans several neighbourhoods: keep each vignette clear separately, reversibly.
        LifeAstra.KeepClear();
        if (!File.Exists(JsonPath)) return "keepers: no snapshot; " + ValleyRiverFix.Apply() + "; " + PackageF.PreserveAfterRebuild();
        var d = JsonUtility.FromJson<Data>(File.ReadAllText(JsonPath)); int n = 0;
        foreach (var e in d.items)
        {
            var t = Find(e.key); if (!t || PropsAstra.Protected(t)) continue;
            t.position = e.pos; t.eulerAngles = e.euler; t.localScale = e.scale; t.gameObject.SetActive(e.active); n++;
        }
        Physics.SyncTransforms();
        // clear generated vegetation inside keep roots' footprints
        int removed = 0;
        var valley = GameObject.Find("VALLEY_Reclaimed");
        foreach (var rn in Roots)
        {
            var r = GameObject.Find(rn); if (!r || !valley) continue;
            Bounds b = new Bounds(); bool has = false;
            foreach (var rd in r.GetComponentsInChildren<Renderer>()) { if (!has) { b = rd.bounds; has = true; } else b.Encapsulate(rd.bounds); }
            if (!has) continue;
            b.Expand(new Vector3(5, 400, 5));
            foreach (var grp in new[] { "Vegetation", "CliffRocks", "Ruins" })
            {
                var g = valley.transform.Find(grp); if (!g) continue;
                var kill = new List<GameObject>();
                foreach (var c in g.GetComponentsInChildren<Transform>()) { if (c.parent == null || c == g) continue; if (c.GetComponent<LODGroup>() != null || (c.parent == g && c.childCount == 0)) if (b.Contains(c.position)) kill.Add(c.gameObject); }
                foreach (var k in kill) { Object.DestroyImmediate(k); removed++; }
            }
        }
        string wf = ValleyRiverFix.Fix();
        return "keepers applied " + n + " objects, cleared " + removed + " generated plants/rocks inside keep zones; " + wf + "; " + PackageF.PreserveAfterRebuild();
    }
}
