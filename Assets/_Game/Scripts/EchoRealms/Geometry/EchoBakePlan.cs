using System;
using UnityEngine;

namespace Shirel.EchoRealms.Geometry
{
    [CreateAssetMenu(menuName = "Shirel/Echo Realms/Bake Plan")]
    public sealed class EchoBakePlan : ScriptableObject
    {
        public int seed = 1201;
        public Vector2 size = new(80, 80);
        [Min(.1f)] public float sampleSpacing = .5f;
        [Min(2)] public int quadsPerTile = 40;
        [Tooltip("Readable heightmap. Red maps from elevation.x to elevation.y in room-local metres.")]
        public Texture2D heightSource;
        public Vector2 elevation = new(0, 5);
        [Tooltip("Optional readable mask. Red is scatter probability in room-local normalized XZ.")]
        public Texture2D scatterMask;
        public Material groundMaterial, pathMaterial, bankMaterial;
        public EchoPath[] paths = Array.Empty<EchoPath>();
        public EchoWater[] waters = Array.Empty<EchoWater>();
        public EchoScatterRule[] scatter = Array.Empty<EchoScatterRule>();
        public EchoFittedPiece[] fitted = Array.Empty<EchoFittedPiece>();
        [Tooltip("Authored scatter keep-outs in room-local XZ. Include fitted foundations and entry clearances.")]
        public Rect[] keepOuts = Array.Empty<Rect>();
    }

    [Serializable]
    public sealed class EchoPath
    {
        [Tooltip("Room-local knots of the piecewise linear grade spline. Y specifies the target grade.")]
        public Vector3[] knots;
        [Min(.5f)] public float halfWidth = 2;
        [Min(.5f)] public float gradeBlend = 4;
        [Min(0)] public float noScatterMargin = 1;
        [Range(1, 55)] public float maxSlope = 25;
        [Tooltip("Room-local XYZ is the socket centre and floor. Forward points along the collar.")]
        public EchoSocketCollar[] collars;
    }

    [Serializable]
    public struct EchoSocketCollar
    {
        public Vector3 floor;
        public float yaw;
        public Vector2 halfSize;
        [Min(.5f)] public float blend;
    }

    [Serializable]
    public sealed class EchoWater
    {
        [Tooltip("WaterSplineData in a persistent prefab. Coordinates, widths and levels are in room-local metres.")]
        public WaterSplineData spline;
        public Material material;
        [Min(.05f)] public float depth = .25f;
        [Min(.5f)] public float bankBlend = 1.5f;
        [Min(.5f)] public float endBlend = 2;
        [Min(0)] public float noScatterMargin = 1;
    }

    [Serializable]
    public sealed class EchoScatterRule
    {
        public string id;
        [Min(0)] public float instancesPerSquareMetre = .08f;
        public Vector2 scale = new(.8f, 1.2f);
        public Vector2 elevation = new(-100, 100);
        [Range(0, 90)] public float maxSlope = 25;
        [Range(0, 1)] public float minimumMask = .2f;
        [Min(0)] public float clearance = .1f;
        [Min(0)] public float maxFootError = .025f;
        public EchoScatterVariant[] variants;
    }

    [Serializable]
    public sealed class EchoScatterVariant
    {
        public GameObject prefab;
        [Tooltip("Prefab-local primary ground contact and other points on the support plane.")]
        public Vector3 baseAnchor;
        public Vector3[] feet;
        [Tooltip("Horizontal radius from base anchor enclosing all LODs and solid parts.")]
        [Min(.01f)] public float radius = .5f;
    }

    [Serializable]
    public sealed class EchoFittedPiece
    {
        public GameObject prefab;
        public Vector3 position;
        public Vector3 euler;
    }
}
