// Real house prefabs for the valley generator. Reads Docs/Hub/Village/prefab_manifest.json; ValleyBuilder.BuildBuildings calls
// RealBuilding() instead of building a placeholder cube house. If the manifest or a prefab is missing, the placeholder is used (fallback).
// Prefab convention: pivot at footprint centre at floor level, front facing local +Z, skirts below y=0.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static partial class ValleyBuilder
{
    [System.Serializable] class HEntry { public string prefab, type, look; public int front; public float w, d, bodyW, bodyD; }
    [System.Serializable] class HWrap { public List<HEntry> items; }
    static List<HEntry> houseManifest;
    public static bool UseRealHouses = true;
    static readonly Dictionary<string, int> houseCount = new Dictionary<string, int>();

    static void LoadHouseManifest()
    {
        houseManifest = new List<HEntry>(); houseCount.Clear();
        const string p = "Docs/Hub/Village/prefab_manifest.json";
        if (!File.Exists(p)) return;
        var txt = File.ReadAllText(p).Trim();
        if (txt.StartsWith("[")) txt = "{\"items\":" + txt + "}";
        var w = JsonUtility.FromJson<HWrap>(txt); if (w != null && w.items != null) houseManifest = w.items;
    }

    static HEntry PickHouse(string type, string avoidPrefab)
    {
        var l = houseManifest.FindAll(h => h.type == type); if (l.Count == 0) return null;
        // spread looks: prefer the least-used prefab of that type
        l.Sort((a, b) => { houseCount.TryGetValue(a.prefab, out int ca); houseCount.TryGetValue(b.prefab, out int cb); return ca != cb ? ca.CompareTo(cb) : string.CompareOrdinal(a.prefab, b.prefab); });
        int top = 1; houseCount.TryGetValue(l[0].prefab, out int c0);
        for (int i = 1; i < l.Count; i++) { houseCount.TryGetValue(l[i].prefab, out int ci); if (ci <= c0 + 1) top++; }
        return l[rng.Next(top)];
    }

    static string HouseTypeFor(string kind, float x, float z)
    {
        float wd = WaterDistSafe(x, z);
        bool nearTemple = Vector2.Distance(new Vector2(x, z), new Vector2(boxB.center.x, boxB.center.z)) < 70f || Vector2.Distance(new Vector2(x, z), new Vector2(boxA.center.x, boxA.center.z)) < 55f;
        switch (kind)
        {
            case "cottage": if (nearTemple && rng.NextDouble() < 0.7) return "stone"; if (wd < 16f && rng.NextDouble() < 0.6) return "stilt"; return "cottage";
            case "hut": if (wd < 14f && rng.NextDouble() < 0.5) return "stilt"; return rng.NextDouble() < 0.6 ? "herbalist" : "cottage";
            case "storehouse": return wd < 40f ? "stilt" : "cottage";
            case "workshop": return "workshop";
            case "treehouse": return "tree";
        }
        return null;
    }

    static float WaterDistSafe(float x, float z) { try { return WaterDist(x, z); } catch { return 99f; } }

    // returns true when a real building was created under b
    static bool RealBuilding(Transform b, string kind, float x, float z, float yaw, float w, float dp, float gmin, float gmax, int id)
    {
        if (!UseRealHouses) return false;
        if (houseManifest == null) LoadHouseManifest();
        if (houseManifest.Count == 0) return false;
        var type = HouseTypeFor(kind, x, z); if (type == null) return false;
        var h = PickHouse(type, null); if (h == null) return false;
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(h.prefab); if (pf == null) return false;
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(pf); inst.name = "House_" + id + "_" + System.IO.Path.GetFileNameWithoutExtension(h.prefab);
        inst.transform.SetParent(b, false);
        // fit: scale to the validated rect (body footprint), keep within 0.8..1.15; trees are not scaled by the rect
        float fw = h.bodyW > 0 ? h.bodyW : h.w, fd = h.bodyD > 0 ? h.bodyD : h.d;
        float s = type == "tree" ? 1f : Mathf.Clamp(Mathf.Min(w / fw, dp / fd), type == "stilt" ? 0.7f : 0.78f, 1.1f);
        inst.transform.localRotation = Quaternion.Euler(0, h.front < 0 ? 0 : 180, 0);   // placeholder doors face -Z; manifest 'front' is the prefab's door side sign
        inst.transform.localScale = Vector3.one * s;
        inst.transform.localPosition = Vector3.zero;
        houseCount.TryGetValue(h.prefab, out int c); houseCount[h.prefab] = c + 1;
        foreach (var r in inst.GetComponentsInChildren<Renderer>()) r.gameObject.isStatic = false;
        bldRects.Add(new[] { x, z, Mathf.Max(w, h.w * s), Mathf.Max(dp, h.d * s), yaw });
        return true;
    }
}
