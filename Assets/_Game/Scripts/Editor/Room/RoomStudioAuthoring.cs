using Shirel.EchoRealms;
using UnityEditor;
using UnityEngine;

// Stored beside the room, so the authored choices survive reopening it in a different Studio job.
public sealed class RoomStudioAuthoring : ScriptableObject
{
    public RoomStudioKind kind;
    public RoomStudioLayerSet[] layerSets;
    public EchoRealmProfile profile;
    public bool echoValidation;

    internal static RoomStudioAuthoring Read(GameObject prefab)
    {
        if (!prefab) return null;
        return AssetDatabase.LoadAssetAtPath<RoomStudioAuthoring>(PathFor(AssetDatabase.GetAssetPath(prefab)));
    }

    internal static string PathFor(string prefab) =>
        System.IO.Path.ChangeExtension(prefab, ".authoring.asset").Replace('\\', '/');
}
