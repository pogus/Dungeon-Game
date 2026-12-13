using System.Collections.Generic;
using System.Linq;
using PurrNet;
using UnityEngine;

/// <summary>
/// Shared state of the hub puzzle: where each altar crystal is and whether each temple hatch is open.
/// The server decides; every machine applies the same values to its own scene objects, so the pedestals,
/// the temple awakening, the portal gate and the rope are the same for everyone.
/// </summary>
public partial class LevelSession
{
    // Per crystal: 0 = at its start spot, -(pedestal + 1) = on a pedestal, else the carrying player's id + 1.
    private readonly SyncList<long> crystalCodes = new SyncList<long>();
    // Bit per hatch (order: hierarchy path).
    private readonly SyncList<int> openHatches = new SyncList<int>();

    private CrystalPickup[] crystals;
    private CrystalSocket[] sockets;
    private TempleUpperAccess[] hatches;
    private long[] applied;
    private float nextCarrierCheck;

    private static string PathOf(Transform t) => t.parent ? PathOf(t.parent) + "/" + t.name : t.name;

    private static T[] Sorted<T>() where T : Component =>
        FindObjectsByType<T>(FindObjectsInactive.Include)
            .OrderBy(c => PathOf(c.transform), System.StringComparer.Ordinal).ToArray();

    private bool FindHubObjects()
    {
        if (crystals != null && crystals.Length > 0 && crystals[0]) return true;
        crystals = Sorted<CrystalPickup>();
        sockets = Sorted<CrystalSocket>().OrderBy(s => s.index).ToArray();
        hatches = Sorted<TempleUpperAccess>();
        applied = new long[crystals.Length];
        return crystals.Length > 0;
    }

    // ── Requests (any machine) ─────────────────────────────────────────────

    internal void RequestPickUp(CrystalPickup crystal)
    {
        if (FindHubObjects()) PickUpServerRpc(System.Array.IndexOf(crystals, crystal));
    }

    internal void RequestSocket(CrystalSocket socket, bool place)
    {
        if (FindHubObjects()) SocketServerRpc(socket.index, place);
    }

    internal void RequestHatch(TempleUpperAccess hatch)
    {
        if (FindHubObjects()) HatchServerRpc(System.Array.IndexOf(hatches, hatch));
    }

    internal bool HatchOpen(TempleUpperAccess hatch)
    {
        if (!FindHubObjects()) return false;
        int i = System.Array.IndexOf(hatches, hatch);
        return i >= 0 && openHatches.Contains(i);
    }

    // ── Server ─────────────────────────────────────────────────────────────

    private static PlayerController PlayerOf(PlayerID? id) => id == null ? null :
        FindObjectsByType<PlayerController>().FirstOrDefault(p => p.isSpawned && p.owner == id);

    private static long Code(PlayerController player) => (long)player.owner.Value.id.value + 1;

    // Same flat reach as DoorInteractor, with slack for the remote player's position lag.
    private static bool Near(PlayerController player, Vector3 point, float range)
    {
        Vector3 d = player.transform.position - point;
        return Mathf.Abs(d.y) <= 4f && new Vector2(d.x, d.z).magnitude <= range + 1.5f;
    }

    private void EnsureCrystalSlots()
    {
        while (crystalCodes.Count < crystals.Length) crystalCodes.Add(0);
    }

    [ServerRpc(requireOwnership: false)]
    private void PickUpServerRpc(int crystal, RPCInfo info = default)
    {
        var player = PlayerOf(info.sender);
        if (!player || !FindHubObjects() || crystal < 0 || crystal >= crystals.Length) return;
        EnsureCrystalSlots();
        long me = Code(player);
        if (crystalCodes[crystal] != 0 || crystalCodes.Contains(me)) return;
        if (!Near(player, crystals[crystal].InteractPoint, 2.2f)) return;
        crystalCodes[crystal] = me;
    }

    [ServerRpc(requireOwnership: false)]
    private void SocketServerRpc(int socket, bool place, RPCInfo info = default)
    {
        var player = PlayerOf(info.sender);
        if (!player || !FindHubObjects()) return;
        var target = sockets.FirstOrDefault(s => s.index == socket);
        if (!target || !Near(player, target.InteractPoint, 2.2f)) return;
        EnsureCrystalSlots();
        long me = Code(player), here = -(socket + 1);
        int carried = -1, placed = -1;
        for (int i = 0; i < crystalCodes.Count; i++)
        {
            if (crystalCodes[i] == me) carried = i;
            if (crystalCodes[i] == here) placed = i;
        }
        if (place && carried >= 0 && placed < 0) crystalCodes[carried] = here;
        else if (!place && placed >= 0 && carried < 0) crystalCodes[placed] = me;
    }

    [ServerRpc(requireOwnership: false)]
    private void HatchServerRpc(int hatch, RPCInfo info = default)
    {
        var player = PlayerOf(info.sender);
        if (!player || !FindHubObjects() || hatch < 0 || hatch >= hatches.Length) return;
        var access = hatches[hatch];
        bool reachable = access.Unlocked && (Near(player, access.InteractPoint, 3f) ||
            FindObjectsByType<TempleLowerAccess>().Any(l => l.access == access && Near(player, l.InteractPoint, 3f)));
        if (!reachable) return;
        if (!openHatches.Contains(hatch)) openHatches.Add(hatch);
        else if (!SomeoneOnRope(access)) openHatches.Remove(hatch);
    }

    private static bool SomeoneOnRope(TempleUpperAccess access)
    {
        foreach (var rope in ClimbableRope.Active)
        {
            if (rope.access != access) continue;
            foreach (var p in FindObjectsByType<PlayerController>())
            {
                Vector3 local = rope.Local(p.transform.position);
                if (local.y > rope.bottom.y + .6f && local.y < rope.top.y - .3f &&
                    new Vector2(local.x - rope.bottom.x, local.z - rope.bottom.z).magnitude < 1.2f) return true;
            }
        }
        return false;
    }

    // ── Every machine ──────────────────────────────────────────────────────

    private void Update()
    {
        if (!isSpawned || crystalCodes.Count == 0 || !FindHubObjects()) return;

        // A carrier who left the game drops the crystal back to its start spot.
        if (isServer && Time.unscaledTime >= nextCarrierCheck)
        {
            nextCarrierCheck = Time.unscaledTime + 1f;
            var here = new HashSet<long>(FindObjectsByType<PlayerController>()
                .Where(p => p.isSpawned && p.owner != null).Select(Code));
            for (int i = 0; i < crystalCodes.Count; i++)
                if (crystalCodes[i] > 0 && !here.Contains(crystalCodes[i])) crystalCodes[i] = 0;
        }

        int count = Mathf.Min(crystalCodes.Count, crystals.Length);
        // Pedestals that were left come first, so a pedestal is free before another crystal lands on it.
        for (int i = 0; i < count; i++)
            if (applied[i] < 0 && applied[i] != crystalCodes[i])
                sockets.FirstOrDefault(s => s.index == -applied[i] - 1)?.ApplyEmpty();
        for (int i = 0; i < count; i++)
        {
            long code = crystalCodes[i];
            if (code == applied[i]) continue;
            if (code < 0) sockets.FirstOrDefault(s => s.index == -code - 1)?.ApplyPlaced(crystals[i]);
            else if (code == 0) crystals[i].ApplyHome();
            else
            {
                var carrier = FindObjectsByType<PlayerController>().FirstOrDefault(p => p.isSpawned && p.owner != null && Code(p) == code);
                if (!carrier) continue; // not spawned here yet: try again next frame
                crystals[i].ApplyCarried(carrier.transform, carrier.isOwner, (int)code - 1);
            }
            applied[i] = code;
        }
    }
}
