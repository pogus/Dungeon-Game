using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Reliquary/Room Surface Theme")]
public sealed class RoomSurfaceTheme : ScriptableObject
{
    public Material wall, floor, ceiling;
    [Tooltip("Double-sided leaf model. The floor places one pair per connected doorway.")]
    public Mesh connectedDoorLeaf;
    public Material connectedDoorBody, connectedDoorTrim;
    public Material connectedDoorLock;

    public static void ApplyBoundSurface(GameObject room, string path, int slot, Material material)
    {
        var target = string.IsNullOrEmpty(path) ? room.transform : room.transform.Find(path);
        if (!target || !target.TryGetComponent<Renderer>(out var renderer))
            throw new ArgumentException("Surface binding needs a renderer at '" + path + "'.");
        var materials = renderer.sharedMaterials;
        if (slot < 0 || slot >= materials.Length)
            throw new ArgumentException($"Surface binding '{path}' has no material slot {slot}.");
        materials[slot] = material;
        renderer.sharedMaterials = materials;
    }

    public void Apply(GameObject room)
    {
        Paint(room.transform.Find("Walls"), wall);
        Paint(room.transform.Find("Floor"), floor);
        Paint(room.transform.Find("Ceiling"), ceiling);
        var design = room.transform.Find("Studio Design");
        if (!design) return;
        foreach (Transform part in design)
        {
            var material = SurfaceFor(part.name);
            if (material) Paint(part, material);
        }
    }

    private Material SurfaceFor(string name)
    {
        if (name.StartsWith("Theme Wall", StringComparison.OrdinalIgnoreCase)) return wall;
        if (name.StartsWith("Theme Floor", StringComparison.OrdinalIgnoreCase)) return floor;
        if (name.StartsWith("Theme Ceiling", StringComparison.OrdinalIgnoreCase)) return ceiling;
        if (name.StartsWith("Temple perimeter panel", StringComparison.Ordinal) ||
            name.StartsWith("Lookout wall masonry", StringComparison.Ordinal)) return wall;
        string n = name.ToLowerInvariant();
        if (n.Contains("ceiling") || n == "shelter canopy") return ceiling;
        if (n.Contains("paving") || n.Contains("landing") || n.Contains("tread") ||
            n.Contains("stair 0") || n.Contains("return stair") || n.Contains("footing") && n.Contains("broken first") ||
            n.Contains("ravine bed") || n.Contains("gallery deck") || n.Contains("channel bed") ||
            n.Contains("maintenance crossing") || n.Contains("sandstone floor") ||
            n.EndsWith("retaining bank") || n.Contains("second footing") ||
            n.Contains("third footing") || n == "lookout base") return floor;
        if (n.Contains("wall") || n.Contains("partition") || n.Contains("enclosure") ||
            n.Contains("lintel") || n.Contains("screen") || n.Contains("jamb") ||
            n.StartsWith("divider ") || n.Contains("buttress") ||
            ((n.StartsWith("south ") || n.StartsWith("north ")) && n.EndsWith(" return"))) return wall;
        return null;
    }

    private static void Paint(Transform group, Material material)
    {
        if (!group || !material) return;
        foreach (var renderer in group.GetComponentsInChildren<MeshRenderer>(true))
            if (!renderer.name.StartsWith("DoorFrame_", StringComparison.Ordinal))
                renderer.sharedMaterial = material;
    }
}
