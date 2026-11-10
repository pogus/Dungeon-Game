using UnityEngine;

/// <summary>
/// Marks where a crystal appears (P7). At Start it instantiates <see cref="prefab"/> (Crystal_Pickup) at this position.
/// Place these in the hub instead of dropping the prefab by hand if you want the crystal to be created at runtime.
/// The crystal prefab also works placed directly. The pivot is the ground point: put the spawn point on walkable ground.
/// </summary>
public sealed class CrystalSpawnPoint : MonoBehaviour
{
    public CrystalPickup prefab;
    public CrystalPickup Spawned { get; private set; }

    private void Start() { SpawnNow(); }

    public CrystalPickup SpawnNow()
    {
        if (Spawned != null || prefab == null) return Spawned;
        Spawned = Instantiate(prefab, transform.position, Quaternion.identity);
        Spawned.name = "Crystal (" + name + ")";
        return Spawned;
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.2f, 0.9f, 1f, 0.8f);
        Gizmos.DrawWireCube(transform.position + Vector3.up * 0.25f, new Vector3(0.5f, 0.5f, 0.5f));
        Gizmos.DrawLine(transform.position, transform.position + Vector3.up * 1.2f);
#if UNITY_EDITOR
        UnityEditor.Handles.Label(transform.position + Vector3.up * 1.4f, name);
#endif
    }
}
