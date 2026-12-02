using System;
using System.Collections.Generic;
using Shirel.EchoRealms;
using Shirel.EchoRealms.Geometry;
using UnityEngine;

public enum RoomStudioKind
{
    Unspecified,
    Traditional,
    OutdoorIllusion,
    NaturalCavern,
    EnvironmentalBiome,
    Hybrid,
    CustomExperimental
}

[CreateAssetMenu(menuName = "Reliquary/Room Studio/Layer Set")]
public sealed class RoomStudioLayerSet : ScriptableObject
{
    public enum Capability
    {
        Ground, Paths, Water, Scatter, RockCliff, Ruins, AtmosphereHaze,
        SkyBackdrop, LightRig, AudioAmbience, HabitatMarkers, BoundaryReveal
    }

    [Serializable]
    public sealed class Layer
    {
        public Capability capability;
        [Tooltip("Replace previous entries for this capability. Empty replacement clears the layer.")]
        public bool replace;
        [Tooltip("Copy just this capability's terrain settings from the source bake plan.")]
        public EchoBakePlan bakeInput;
        [Tooltip("Optional authored geometry or room-local presentation prefab.")]
        public GameObject prefab;
        public Vector3 position, rotation;
        [Tooltip("Optional camera profile. Available on the Sky Backdrop layer.")]
        public EchoRealmProfile cameraProfile;
    }

    public Layer[] layers = Array.Empty<Layer>();

    internal static Layer[] Resolve(IEnumerable<RoomStudioLayerSet> sets)
    {
        var layers = new List<Layer>();
        foreach (var set in sets)
        {
            if (!set) throw new ArgumentException("A Studio layer set is missing.");
            foreach (var layer in set.layers)
            {
                if (layer.replace) layers.RemoveAll(prior => prior.capability == layer.capability);
                layers.Add(layer);
            }
        }
        return layers.ToArray();
    }
}
