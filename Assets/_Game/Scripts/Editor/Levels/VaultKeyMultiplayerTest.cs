using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Reliquary.EditorTests
{
    /// <summary>Injects an unsaved Level03 pool copy into both local editors for the vault-key test.</summary>
    [InitializeOnLoad]
    public static class VaultKeyMultiplayerTest
    {
        private const int Level = 2;
        private const int Seed = 125377451;
        private const BindingFlags InstanceMembers = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly string Project = Path.GetDirectoryName(Application.dataPath);
        private static readonly bool Clone = Path.GetFileName(Project).EndsWith("_clone_0", StringComparison.Ordinal);
        private static readonly string MainProject = Clone ? Path.GetFullPath(Path.Combine(Project, "../Dungeon-Game")) : Project;
        private static bool Enabled => File.Exists(Path.Combine(MainProject, "Library/VaultKeyMp/enabled"));

        static VaultKeyMultiplayerTest() => SceneManager.sceneLoaded += SetTestCatalog;

        // An already-open clone can retain a stale copy of the editor preference.
        public static string SetCloneHostPort()
        {
            if (!Enabled || !Clone || EditorApplication.isPlaying)
                throw new InvalidOperationException("Set the fixture port in the stopped clone.");
            var path = Path.Combine(MainProject, "Library/VaultKeyMp/remote/host_port.txt");
            if (!ushort.TryParse(File.ReadAllText(path), NumberStyles.None, CultureInfo.InvariantCulture, out var port) || port == 0)
                throw new InvalidOperationException("The fixture host port is invalid.");
            EditorPrefs.SetInt("Reliquary.DevHostPort", port);
            return "Fixture UDP port " + port;
        }

        private static GeneratedRoomDoor Vault()
        {
            foreach (var door in Object.FindObjectsByType<GeneratedRoomDoor>(FindObjectsSortMode.None))
                if (door.RequiredKey == TeamKeyring.VaultKey) return door;
            throw new InvalidOperationException("No generated vault door.");
        }

        public static void FaceVault() => Face(Vault());

        public static void FaceChest()
        {
            var reward = Object.FindAnyObjectByType<VaultKeyReward>();
            if (!reward || !reward.Source) throw new InvalidOperationException("No generated key chest.");
            Face(reward.Source);
        }

        private static void Face(IInteractable target)
        {
            var player = LevelSession.LocalPlayer();
            if (!Enabled || !player) throw new InvalidOperationException("No local fixture player.");
            var position = player.transform.position;
            var direction = target.InteractPoint - position;
            direction.y = 0f;
            var yaw = Quaternion.LookRotation(direction).eulerAngles.y;
            player.TestTeleport(position, yaw);
            LevelSession.SnapCamera(yaw);
        }

        public static void WalkToVault()
        {
            var vault = Vault();
            Face(vault);
            double until = EditorApplication.timeSinceStartup + 3.0;
            EditorApplication.update += Walk;

            void Walk()
            {
                var interactor = Object.FindAnyObjectByType<DoorInteractor>();
                if (!EditorApplication.isPlaying || !vault || EditorApplication.timeSinceStartup >= until ||
                    interactor && (Object)interactor.Current == vault)
                {
                    EditorApplication.update -= Walk;
                    PlayerController.TestMoveOverride = null;
                    return;
                }
                PlayerController.TestMoveOverride = Vector2.up;
            }
        }

        public static void CaptureKeyFlight()
        {
            var reward = Object.FindAnyObjectByType<VaultKeyReward>();
            if (!Enabled || !reward || reward.VisualStage != 0)
                throw new InvalidOperationException("Arm the capture before collecting the fixture key.");
            float visibleSince = -1f;
            EditorApplication.update += Capture;

            void Capture()
            {
                if (EditorApplication.isPlaying && reward && reward.VisualStage == 0) return;
                bool flying = EditorApplication.isPlaying && reward && reward.VisualStage == 1;
                if (flying)
                {
                    if (visibleSince < 0f) visibleSince = Time.time;
                    // The reward spends 1.75 seconds rising and hovering before flying.
                    if (Time.time < visibleSince + 1.85f) return;
                }
                EditorApplication.update -= Capture;
                if (flying) DevCloneRemote.CaptureKeyFlight();
            }
        }

        /// <summary>Called in the main editor after the players have joined the UDP dev host.</summary>
        public static void StartFloor()
        {
            var session = LevelSession.Instance;
            if (!Enabled || !EditorApplication.isPlaying || Clone || !session || !session.isServer || !LevelSession.LocalPlayer() ||
                LevelFlow.Current.serial != 0 || SceneManager.GetSceneByName(LevelFlow.LevelSceneName).isLoaded)
                throw new InvalidOperationException("Enable the vault test and wait for the local player on a fresh Lobby_scene dev host.");

            // The weaver exposes the RPC wrapper as public. Use the wrapper and the normal additive scene loader.
            var rpc = typeof(LevelSession).GetMethod("BeginTravelObserversRpc", InstanceMembers);
            var load = typeof(LevelSession).GetMethod("ServerSceneWork", InstanceMembers);
            const LevelFlow.TravelKind kind = LevelFlow.TravelKind.EnterFromHub;
            rpc.Invoke(session, new object[] { 1, (int)kind, Level, Seed, 0 });
            session.StartCoroutine((IEnumerator)load.Invoke(session, new object[] { kind }));
        }

        private static void SetTestCatalog(Scene scene, LoadSceneMode mode)
        {
            if (!Enabled || scene.name != LevelFlow.LevelSceneName || !LevelDirector.Instance) return;

            var field = typeof(LevelDirector).GetField("catalog", InstanceMembers);
            var catalogCopy = Object.Instantiate((LevelCatalog)field.GetValue(LevelDirector.Instance));
            catalogCopy.hideFlags = HideFlags.DontSave;
            var poolCopy = VaultKeyTest.PoolCopy(Level + 1);
            using var serialized = new SerializedObject(catalogCopy);
            serialized.FindProperty("levels").GetArrayElementAtIndex(Level).objectReferenceValue = poolCopy;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            field.SetValue(LevelDirector.Instance, catalogCopy);
            Debug.Log("[VaultKeyMultiplayerTest] Using " + poolCopy.name);
        }
    }
}
