using System.Collections.Generic;

/// <summary>
/// Keys the whole team holds on the CURRENT floor (Docs/Hub/RoomStories/VAULT_KEY.md).
/// Networked: server-authoritative, stored in <see cref="LevelSession"/> (a SyncList keyed by the floor's
/// GeneratedSerial), so a new floor / level starts with no keys. Offline (studio, editor tests): a local list that
/// <see cref="FloorManager.ClearFloor"/> empties. Keys are not consumed by doors.
/// </summary>
public static class TeamKeyring
{
    /// <summary>The key FloorManager locks dead-end vault doors with and the Keeper's Cache chest grants.</summary>
    public const string VaultKey = "reliquary-vault-key";

    private static readonly List<string> local = new List<string>();

    public static bool Has(string key)
    {
        if (string.IsNullOrEmpty(key)) return false;
        var session = LevelSession.Instance;
        if (session && session.IsNetworked) return session.HasTeamKey(key);
        return local.Contains(key);
    }

    /// <summary>Server (or standalone) only: give the team a key for this floor. Returns false on a client.</summary>
    public static bool GrantAuthoritative(string key)
    {
        if (string.IsNullOrEmpty(key)) return false;
        var session = LevelSession.Instance;
        if (session && session.IsNetworked) return session.ServerGrantTeamKey(key);
        if (!local.Contains(key)) local.Add(key);
        return true;
    }

    /// <summary>Offline floors: called when a floor is cleared or regenerated.</summary>
    internal static void ResetLocal() => local.Clear();

    /// <summary>Stable across machines and runs (string.GetHashCode is not).</summary>
    internal static uint Hash(string key)
    {
        uint h = 2166136261u;
        foreach (char c in key) { h ^= c; h *= 16777619u; }
        return h;
    }
}
