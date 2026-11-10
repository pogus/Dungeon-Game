#if UNITY_EDITOR
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// P7 deterministic edit-mode checks (no Play mode). Part A places the three crystals, B takes them back, C resets.
/// P6 only reacts to the altar while its editor preview runs, so A starts PreviewReverse (preview on, awakened=false);
/// the awakening then advances in real editor time between A and B.
/// </summary>
public static class CrystalP7Tests
{
    static int fillFires, emptyFires;
    static UnityEngine.Events.UnityAction onFill = () => fillFires++, onEmpty = () => emptyFires++;
    static readonly Vector3[] home = new Vector3[3];

    static CrystalPickup[] Crystals()
    {
        var r = GameObject.Find("P7_Crystals").transform; var a = new CrystalPickup[3];
        for (int i = 0; i < 3; i++) a[i] = r.Find("Crystal_" + (i + 1)).GetComponent<CrystalPickup>();
        return a;
    }
    static CrystalSocket[] Sockets()
    {
        var p = GameObject.Find("P1_Platform").transform; var a = new CrystalSocket[3];
        foreach (var s in p.GetComponentsInChildren<CrystalSocket>(true)) a[s.index] = s;
        return a;
    }
    static bool InRange(IInteractable it, Vector3 origin)
    {   // the DoorInteractor range test, horizontal + the 3 m height gate
        var to = it.InteractPoint - origin; if (Mathf.Abs(to.y) > 3f) return false; to.y = 0;
        return it.InteractRange >= 0f && to.magnitude <= it.InteractRange;
    }
    static void Check(StringBuilder sb, ref int fails, bool ok, string what) { sb.AppendLine((ok ? "PASS " : "FAIL ") + what); if (!ok) fails++; }

    public static string PartA()
    {
        var sb = new StringBuilder(); int f = 0;
        var cr = Crystals(); var so = Sockets(); var altar = so[0].altar;
        var p6 = Object.FindAnyObjectByType<TempleAwakeningP6>();
        for (int i = 0; i < 3; i++) home[i] = cr[i].transform.position;
        altar.EmptyAll(); for (int i = 0; i < 3; i++) { so[i].ClearOccupant(); cr[i].ResetToGround(home[i]); }
        p6.PreviewReverse();                       // editor preview on, awakened = false
        fillFires = emptyFires = 0;
        altar.OnAllFilled.AddListener(onFill); altar.OnNoLongerFilled.AddListener(onEmpty);
        Check(sb, ref f, !altar.AllFilled && CrystalPickup.LocalCarried == null, "start: altar empty, nothing carried");
        var player = new GameObject("P7_TestPlayer").transform;
        for (int i = 0; i < 3; i++)
        {
            // far away: nothing in range
            player.position = home[i] + new Vector3(40, 0, 0);
            Check(sb, ref f, !InRange(cr[i], player.position) && !InRange(so[i], player.position), $"crystal {i + 1}: far player (40 m) reaches nothing");
            // near: crystal in range, a full socket/empty socket without a carried crystal is not
            player.position = home[i] + new Vector3(1.5f, 0, 0);
            Check(sb, ref f, InRange(cr[i], player.position), $"crystal {i + 1}: pickup in range at 1.5 m");
            Check(sb, ref f, cr[i].PickUp(0) && cr[i].State == CrystalState.Carried && cr[i].CarriedBy == 0 && CrystalPickup.LocalCarried == cr[i], $"crystal {i + 1}: picked up");
            int other = (i + 1) % 3;
            Check(sb, ref f, !cr[other].PickUp(0) && cr[other].InteractRange < 0, $"crystal {i + 1}: second pickup refused while carrying (max 1)");
            Check(sb, ref f, cr[i].InteractRange < 0, "carried crystal is not interactable");
            // carried follows above the player (simulated: Follow() runs in play)
            cr[i].transform.position = player.position + Vector3.up * 2.4f;
            // walk to the socket
            Vector3 sp = so[i].transform.position; Vector3 near = sp + new Vector3(1.8f, 0, 0);
            Check(sb, ref f, InRange(so[i], near) && so[i].Prompt.Contains("Place"), $"socket {i + 1}: place prompt in range at 1.8 m");
            Check(sb, ref f, !InRange(so[i], sp + new Vector3(30, 0, 0)), $"socket {i + 1}: far player cannot place");
            Check(sb, ref f, !so[i].TryTake(), $"socket {i + 1}: cannot take from an empty socket");
            Check(sb, ref f, so[i].TryPlace(cr[i]), $"socket {i + 1}: placed");
            Check(sb, ref f, altar.diamonds[i].activeSelf && cr[i].State == CrystalState.Placed && cr[i].SocketIndex == i, $"socket {i + 1}: altar filled, state Placed idx {i}");
            Check(sb, ref f, (cr[i].transform.position - so[i].Centre).sqrMagnitude < 1e-6f, $"socket {i + 1}: crystal snapped to the socket centre {so[i].Centre}");
            Check(sb, ref f, CrystalPickup.LocalCarried == null && !so[i].TryPlace(cr[other]), $"socket {i + 1}: occupied socket refuses a second crystal");
            Check(sb, ref f, fillFires == (i == 2 ? 1 : 0), $"OnAllFilled fires {(i == 2 ? "once on the third" : "not yet")} (count {fillFires})");
        }
        Check(sb, ref f, altar.AllFilled && p6.Awakened, "all filled -> P6 Awaken() reached (Awakened=true)");
        Object.DestroyImmediate(player.gameObject);
        sb.AppendLine("PartA fails=" + f); return sb.ToString();
    }

    public static string PartB()
    {
        var sb = new StringBuilder(); int f = 0;
        var cr = Crystals(); var so = Sockets(); var altar = so[0].altar;
        var p6 = Object.FindAnyObjectByType<TempleAwakeningP6>();
        sb.AppendLine("P6 t=" + p6.T.ToString("F3") + " seconds=" + p6.Seconds.ToString("F2"));
        Check(sb, ref f, p6.T > 0.05f && p6.Awakened, "awakening advanced forward on its own (t>0.05)");
        Check(sb, ref f, !so[0].TryPlace(null) && so[0].InteractRange > 0 && so[0].Prompt.Contains("Take"), "filled socket offers 'Take' when nothing is carried");
        Check(sb, ref f, so[0].TryTake() && cr[0].State == CrystalState.Carried && CrystalPickup.LocalCarried == cr[0] && !altar.diamonds[0].activeSelf, "socket 1: crystal taken back, altar slot empty");
        Check(sb, ref f, emptyFires == 1 && !altar.AllFilled && !p6.Awakened, $"OnNoLongerFilled fired once (count {emptyFires}), P6 Awakened=false -> reversing");
        Check(sb, ref f, !so[1].TryTake(), "socket 2: cannot take while already carrying one (max 1)");
        Check(sb, ref f, so[0].TryPlace(cr[0]) && altar.AllFilled && fillFires == 2, $"re-place -> OnAllFilled again (count {fillFires})");
        Check(sb, ref f, so[0].TryTake() && so[0].IsEmpty, "take again");
        cr[0].ResetToGround(home[0]);
        Check(sb, ref f, so[1].TryTake() == true && so[1].IsEmpty && cr[1].IsCarried, "socket 2 take (now nothing carried)");
        cr[1].ResetToGround(home[1]);
        Check(sb, ref f, so[2].TryTake() && cr[2].IsCarried, "socket 3 take");
        cr[2].ResetToGround(home[2]);
        Check(sb, ref f, !altar.diamonds[0].activeSelf && !altar.diamonds[1].activeSelf && !altar.diamonds[2].activeSelf && !altar.AllFilled, "all sockets empty again");
        sb.AppendLine("PartB fails=" + f + " P6 t now " + p6.T.ToString("F3")); return sb.ToString();
    }

    public static string PartC()
    {
        var sb = new StringBuilder(); int f = 0;
        var cr = Crystals(); var so = Sockets(); var altar = so[0].altar;
        var p6 = Object.FindAnyObjectByType<TempleAwakeningP6>();
        sb.AppendLine("P6 t=" + p6.T.ToString("F3"));
        altar.OnAllFilled.RemoveListener(onFill); altar.OnNoLongerFilled.RemoveListener(onEmpty);
        p6.PreviewReset();                          // stop preview, t=0, awakened=false
        altar.EmptyAll();
        for (int i = 0; i < 3; i++) { so[i].ClearOccupant(); cr[i].ResetToGround(home[i]); }
        Check(sb, ref f, p6.T == 0f && !p6.Awakened && !altar.AllFilled && CrystalPickup.LocalCarried == null, "reset: P6 dormant t=0, altar empty, nothing carried");
        sb.AppendLine("PartC fails=" + f); return sb.ToString();
    }
}
#endif
