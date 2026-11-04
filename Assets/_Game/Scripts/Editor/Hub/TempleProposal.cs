// Reversible grey-box proposals for the Expedition Temple integration. Nothing here touches the real portal or Pyramid B:
// everything lives under TEMPLE_PROPOSALS (delete it to undo). Axis frame: origin = current portal centre (141, 368), d = along the
// portal axis toward Pyramid B (yaw 30.7), u = lateral (right of facing direction), y absolute.
using UnityEngine;
using UnityEditor;
using System.Collections.Generic;

public static class TempleProposal
{
    const float Yaw = 30.7f; static readonly Vector3 O = new Vector3(141f, 0f, 368f);
    static Vector3 Dir { get { float a = Yaw * Mathf.Deg2Rad; return new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)); } }
    static Vector3 Right { get { var d = Dir; return new Vector3(d.z, 0, -d.x); } }
    static Material Mat(string n, Color c, bool emis = false)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")); m.name = "TP_" + n; m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", 0.05f);
        if (emis) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * 2.2f); }
        return m;
    }
    // d0..d1 along the axis, u0..u1 lateral, y0..y1 vertical
    static GameObject Blk(Transform p, string n, float d0, float d1, float u0, float u1, float y0, float y1, Material m)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = n; g.transform.SetParent(p, false);
        float dc = (d0 + d1) / 2, uc = (u0 + u1) / 2; var pos = O + Dir * dc + Right * uc; pos.y = (y0 + y1) / 2;
        g.transform.position = pos; g.transform.rotation = Quaternion.Euler(0, Yaw, 0); g.transform.localScale = new Vector3(u1 - u0, y1 - y0, d1 - d0);
        g.GetComponent<MeshRenderer>().sharedMaterial = m; Object.DestroyImmediate(g.GetComponent<Collider>()); return g;
    }
    static void Ghost(Transform p, float dPortal, Material dark, Material cyan, Material gold)
    {
        // body 20.5 wide, 26 tall, 14 deep; ring on the front plane
        Blk(p, "PortalBody", dPortal - 7, dPortal + 7, -10.25f, 10.25f, 65.3f, 91.3f, dark);
        var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder); ring.name = "PortalRing"; ring.transform.SetParent(p, false);
        var pos = O + Dir * (dPortal - 7.2f); pos.y = 78f; ring.transform.position = pos; ring.transform.rotation = Quaternion.Euler(90, Yaw, 0); ring.transform.localScale = new Vector3(15f, 0.3f, 15f);
        ring.GetComponent<MeshRenderer>().sharedMaterial = cyan; Object.DestroyImmediate(ring.GetComponent<Collider>());
        var rim = GameObject.CreatePrimitive(PrimitiveType.Cylinder); rim.name = "PortalRim"; rim.transform.SetParent(p, false);
        rim.transform.position = pos + Dir * 0.1f; rim.transform.rotation = ring.transform.rotation; rim.transform.localScale = new Vector3(17f, 0.25f, 17f);
        rim.GetComponent<MeshRenderer>().sharedMaterial = gold; Object.DestroyImmediate(rim.GetComponent<Collider>());
    }
    static void Stair(Transform p, float d0, float d1, float uw, float y0, float y1, Material m, int steps)
    {
        for (int i = 0; i < steps; i++) { float a = d0 + (d1 - d0) * i / steps, b = d0 + (d1 - d0) * (i + 1) / steps; float top = y0 + (y1 - y0) * (i + 1) / steps; Blk(p, "Step" + i, a, b, -uw / 2, uw / 2, y0 - 2f, top, m); }
    }
    [MenuItem("Tools/Reliquary/Valley/Temple Proposals/Build")]
    public static string Build()
    {
        Remove();
        var root = new GameObject("TEMPLE_PROPOSALS").transform;
        var stone = Mat("Stone", new Color(.50f, .45f, .36f)); var stoneDk = Mat("StoneDark", new Color(.30f, .28f, .24f)); var stoneLt = Mat("StoneLight", new Color(.66f, .62f, .52f));
        var dark = Mat("PortalDark", new Color(.13f, .12f, .11f)); var cyan = Mat("Cyan", new Color(.1f, .85f, .85f), true); var gold = Mat("Gold", new Color(.78f, .6f, .2f));
        var moss = Mat("Moss", new Color(.22f, .38f, .16f));
        // ---- A: Pylon Gate. Portal pushed 9 m back to meet the stair foot, wing walls and returns tie it into the pyramid face
        var A = new GameObject("A_PylonGate").transform; A.SetParent(root, false);
        Ghost(A, 9f, dark, cyan, gold);
        Blk(A, "Foundation", -2f, 18f, -25f, 25f, 56f, 65.3f, stone);                                     // continuous plinth
        Stair(A, -16f, -2f, 14f, 62f, 65.3f, stoneLt, 14);                                                // single aligned stair
        foreach (int s in new[] { -1, 1 })
        {
            float a = s > 0 ? 11f : -23f, b = s > 0 ? 23f : -11f;
            Blk(A, "WingLow" + s, -2f, 20f, a, b, 56f, 78f, stone);                                        // stepped shoulders
            Blk(A, "WingMid" + s, 0f, 19f, s > 0 ? 11f : -20f, s > 0 ? 20f : -11f, 78f, 84f, stoneDk);
            Blk(A, "WingTop" + s, 2f, 17f, s > 0 ? 11f : -15f, s > 0 ? 15f : -11f, 84f, 88f, stone);
            Blk(A, "Return" + s, 18f, 34f, s > 0 ? 14f : -23f, s > 0 ? 23f : -14f, 56f, 82f, stone);       // returns into the pyramid terraces
            Blk(A, "Buttress" + s, -6f, 0f, s > 0 ? 23f : -27f, s > 0 ? 27f : -23f, 56f, 71f, stoneDk);
            Blk(A, "Plinth" + s, -3f, 4f, s > 0 ? 25f : -35f, s > 0 ? 35f : -25f, 56f, 64f, stone);        // side terraces for the statues
        }
        Blk(A, "Coping", 0f, 18f, -23f, 23f, 88f, 90f, stoneLt);
        Blk(A, "CentralBacking", 14f, 20f, -8f, 8f, 91.3f, 98f, stone);                                    // spine above the portal, climbs toward the summit
        Blk(A, "Lintel", 1f, 17f, -11f, 11f, 91.3f, 93f, stoneLt);
        // ---- C: Unsealed Heart. Portal 13 m back, inside a deep hooded recess
        var C = new GameObject("C_UnsealedHeart").transform; C.SetParent(root, false);
        Ghost(C, 13f, dark, cyan, gold);
        Blk(C, "Floor", -4f, 24f, -12f, 12f, 56f, 65.3f, stone);
        Stair(C, -16f, -4f, 12f, 62f, 65.3f, stoneLt, 13);
        foreach (int s in new[] { -1, 1 })
        {
            float a = s > 0 ? 12f : -22f, b = s > 0 ? 22f : -12f;
            Blk(C, "Wall" + s, -4f, 30f, a, b, 56f, 90f, stone);                                           // thick side masses
            Blk(C, "WallCap" + s, -2f, 28f, s > 0 ? 12f : -19f, s > 0 ? 19f : -12f, 90f, 94f, stoneDk);
            Blk(C, "Buttress" + s, 6f, 22f, s > 0 ? 22f : -30f, s > 0 ? 30f : -22f, 56f, 78f, stoneDk);
        }
        Blk(C, "Hood", -2f, 16f, -14f, 14f, 90f, 96f, stoneLt);
        Blk(C, "TerraceFront", -8f, -4f, -30f, 30f, 56f, 64f, stone);
        foreach (var t in root.GetComponentsInChildren<Transform>()) t.gameObject.layer = 0;
        A.gameObject.SetActive(false); C.gameObject.SetActive(false);
        return "TEMPLE_PROPOSALS built (A, C), both hidden";
    }
    [MenuItem("Tools/Reliquary/Valley/Temple Proposals/Remove")]
    public static void Remove() { var r = GameObject.Find("TEMPLE_PROPOSALS"); if (r) Object.DestroyImmediate(r); }
    // show one proposal (or none = "current"), hiding the real portal group and the freestanding gateway while a proposal is shown
    public static string Show(string which)
    {
        var root = GameObject.Find("TEMPLE_PROPOSALS"); if (root == null) return "no proposals";
        foreach (Transform c in root.transform) c.gameObject.SetActive(!string.IsNullOrEmpty(which) && c.name.StartsWith(which));
        bool prop = !string.IsNullOrEmpty(which);
        var portal = GameObject.Find("HUB_KeepersCourt").transform.Find("Layout/Portal"); if (portal) portal.gameObject.SetActive(!prop);
        var gate = GameObject.Find("VALLEY_Reclaimed").transform.Find("Landmarks/Gateway"); if (gate) gate.gameObject.SetActive(!prop);
        return prop ? "showing " + which : "current layout restored";
    }
}
