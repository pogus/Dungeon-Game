using UnityEngine;

/// <summary>
/// A room puzzle with several small controls whose values the server keeps in <see cref="LevelSession"/>
/// (RequestRoomControl / ServerSetRoomControl). Put it on any object inside the room prefab.
/// </summary>
public interface IRoomControlHost
{
    /// <summary>Server only: a player whose feet are at <paramref name="playerFeet"/> pressed control <paramref name="control"/>.
    /// The host checks reach itself.</summary>
    void ServerInteract(int room, int control, Vector3 playerFeet);
}
