using UnityEngine;

namespace Shirel.EchoRealms
{
    [CreateAssetMenu(menuName = "Reliquary/Echo Realm Profile")]
    public sealed class EchoRealmProfile : ScriptableObject
    {
        public const int CurrentSchema = 1;
        [SerializeField] int schemaVersion = CurrentSchema;
        [SerializeField] Material cameraSky;
        public int SchemaVersion => schemaVersion;
        public Material CameraSky => cameraSky;
    }
}
