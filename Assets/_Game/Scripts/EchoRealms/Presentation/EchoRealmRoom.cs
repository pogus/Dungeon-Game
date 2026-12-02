using System.Collections.Generic;
using UnityEngine;

namespace Shirel.EchoRealms
{
    [DisallowMultipleComponent]
    public sealed class EchoRealmRoom : MonoBehaviour
    {
        static readonly List<EchoRealmRoom> ActiveRooms = new();
        [SerializeField] EchoRealmProfile profile;
        [SerializeField] Bounds cameraVolume;
        [SerializeField] bool ownsRoomLights;

        public bool OwnsRoomLights => profile && ownsRoomLights;
        public EchoRealmProfile Profile => profile;

        void OnEnable() => ActiveRooms.Add(this);
        void OnDisable() => ActiveRooms.Remove(this);

        internal static EchoRealmRoom AtCamera(Vector3 eye)
        {
            foreach (var room in ActiveRooms)
                if (room.profile && room.cameraVolume.Contains(room.transform.InverseTransformPoint(eye)))
                    return room;
            return null;
        }
    }
}
