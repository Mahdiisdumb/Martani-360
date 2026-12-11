using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Networking;
using Photon.VR.Player;
using Photon.VR.Saving;
using Photon.VR.Networking;

namespace Photon.VR
{
    public class PhotonVRManager : MonoBehaviour
    {
        public static PhotonVRManager Manager { get; private set; }

        [Header("Player rig")]
        public Transform Head;
        public Transform LeftHand;
        public Transform RightHand;
        public Color Colour = Color.white;
        public Dictionary<string, string> Cosmetics { get; private set; } = new Dictionary<string, string>();

        [Header("Relay")]
        public string RelayUrl = "https://YOUR-RAILWAY-APP.up.railway.app";
        public string DefaultQueue = "Default";
        public int DefaultRoomLimit = 16;
        public string GameVersion = "1";

        [Header("Startup")]
        public bool ConnectOnAwake = true;
        public bool JoinRoomOnConnect = true;
        public bool EnableVoiceChat = true;

        [NonSerialized] public PhotonVRPlayer LocalPlayer;
        public PeerRoomTransport Transport { get; private set; }
        public string CurrentRoom { get; private set; }
        public bool IsInRoom => Transport != null && Transport.IsConnected;
        public bool IsHost => Transport != null && Transport.IsHost;
        public int PlayerCount => Transport == null ? 0 : Transport.PlayerCount;

        private ConnectionState State = ConnectionState.Disconnected;
        private string roomId;
        private string roomCode;
        private string queueName;
        private int roomLimit;
        private float nextPoseSend;
        private readonly Dictionary<string, PhotonVRPlayer> remotePlayers = new Dictionary<string, PhotonVRPlayer>();
        private static readonly Dictionary<string, CustomNetworkTransform> trackedTransforms = new Dictionary<string, CustomNetworkTransform>();

        [Serializable] private class RoomInfo { public string id; public string code; public string queue; public string version; public int players; public int maxPlayers; }
        [Serializable] private class RoomList { public RoomInfo[] rooms; }

        public static void RegisterTransform(CustomNetworkTransform netTransform)
        {
            if (netTransform != null)
                trackedTransforms[netTransform.FullNetworkKey] = netTransform;
        }

        public static void UnregisterTransform(CustomNetworkTransform netTransform)
        {
            if (netTransform != null)
                trackedTransforms.Remove(netTransform.FullNetworkKey);
        }

        private void Start()
        {
            if (Manager != null && Manager != this)
            {
                Debug.LogError("Only one PhotonVRManager may exist.");
                Destroy(gameObject);
                return;
            }
            Manager = this;
            DontDestroyOnLoad(gameObject);

            if (!string.IsNullOrEmpty(PlayerPrefs.GetString("Colour")))
                Colour = JsonUtility.FromJson<Color>(PlayerPrefs.GetString("Colour"));
            if (!string.IsNullOrEmpty(PlayerPrefs.GetString("Cosmetics")))
                Cosmetics = PhotonVRValueSaver.GetDictionary("Cosmetics");

            if (EnableVoiceChat && CustomVoiceRecorder.Instance == null)
            {
                var voiceObj = new GameObject("CustomVoiceRecorder");
                voiceObj.AddComponent<CustomVoiceRecorder>();
            }

            if (ConnectOnAwake) Connect();
        }

        private void Update()
        {
            if (Transport == null) return;

            PeerRoomTransport.Received received;
            while (Transport.TryReceive(out received))
            {
                HandlePacket(received.packet, received.peerId);

                if (Transport.IsHost && received.packet != null &&
                    (received.packet.type == "pose" ||
                     received.packet.type == "profile" ||
                     received.packet.type == "transform" ||
                     received.packet.type == "audio" ||
                     received.packet.type == "peer_left"))
                {
                    Transport.Send(received.packet);
                }
            }

            if (Transport.IsConnected && LocalPlayer != null && Time.unscaledTime >= nextPoseSend)
            {
                nextPoseSend = Time.unscaledTime + 0.05f;
                Transport.Send(LocalPlayer.BuildPosePacket());
            }
        }

        public static bool Connect()
        {
            if (Manager == null) return false;
            Manager.State = ConnectionState.Connected;
            if (Manager.JoinRoomOnConnect) JoinRandomRoom(Manager.DefaultQueue, Manager.DefaultRoomLimit);
            return true;
        }

        public void Disconnect()
        {
            LeaveRoom();
            State = ConnectionState.Disconnected;
        }

        public static void SetUsername(string name)
        {
            if (Manager == null) return;
            PlayerPrefs.SetString("Username", name);
            if (Manager.LocalPlayer != null)
                Manager.LocalPlayer.SetProfile(name, Manager.Colour, Manager.Cosmetics);
        }

        public static void SetColour(Color colour)
        {
            if (Manager == null) return;
            Manager.Colour = colour;
            PlayerPrefs.SetString("Colour", JsonUtility.ToJson(colour));
            if (Manager.LocalPlayer != null)
                Manager.LocalPlayer.SetProfile(PlayerPrefs.GetString("Username", "Player"), colour, Manager.Cosmetics);
        }

        public static void SetCosmetics(Dictionary<string, string> cosmetics)
        {
            if (Manager == null || cosmetics == null) return;
            Manager.Cosmetics = new Dictionary<string, string>(cosmetics);
            PhotonVRValueSaver.SaveDictionary("Cosmetics", Manager.Cosmetics);
            if (Manager.LocalPlayer != null)
                Manager.LocalPlayer.SetProfile(PlayerPrefs.GetString("Username", "Player"), Manager.Colour, Manager.Cosmetics);
        }

        public static void SetCosmetic(string type, string cosmeticId)
        {
            if (Manager == null) return;
            Manager.Cosmetics[type] = cosmeticId;
            SetCosmetics(Manager.Cosmetics);
        }

        public static ConnectionState GetConnectionState() => Manager == null ? ConnectionState.Disconnected : Manager.State;

        public static void JoinRandomRoom(string queue, int maxPlayers)
        {
            if (Manager != null) Manager.StartCoroutine(Manager.FindRoom(queue, maxPlayers, null));
        }
        public static void JoinRandomRoom(string queue) => JoinRandomRoom(queue, Manager == null ? 16 : Manager.DefaultRoomLimit);
        public static void JoinPrivateRoom(string code, int maxPlayers)
        {
            if (Manager != null) Manager.StartCoroutine(Manager.FindRoom(Manager.DefaultQueue, maxPlayers, code));
        }
        public static void JoinPrivateRoom(string code) => JoinPrivateRoom(code, Manager == null ? 16 : Manager.DefaultRoomLimit);

        private IEnumerator FindRoom(string queue, int maxPlayers, string privateCode)
        {
            LeaveRoom();
            State = ConnectionState.JoiningRoom;
            queueName = string.IsNullOrEmpty(queue) ? DefaultQueue : queue;
            roomLimit = Mathf.Clamp(maxPlayers, 2, 64);

            string url = RelayUrl.TrimEnd('/') + "/rooms?queue=" + UnityWebRequest.EscapeURL(queueName) + "&version=" + UnityWebRequest.EscapeURL(GameVersion);
            if (!string.IsNullOrEmpty(privateCode)) url += "&code=" + UnityWebRequest.EscapeURL(privateCode);

            bool foundRoom = false;
            using (UnityWebRequest request = UnityWebRequest.Get(url))
            {
                request.timeout = 8;
                yield return request.SendWebRequest();
                if (request.result == UnityWebRequest.Result.Success)
                {
                    RoomList list = JsonUtility.FromJson<RoomList>(request.downloadHandler.text);
                    if (list != null && list.rooms != null)
                    {
                        foreach (RoomInfo room in list.rooms)
                        {
                            if (room.players >= room.maxPlayers) continue;
                            Transport = new PeerRoomTransport();
                            Task joinTask = Transport.JoinHost(RelayUrl, room.id);
                            while (!joinTask.IsCompleted && !Transport.HasFailed) yield return null;
                            if (joinTask.IsFaulted || Transport.HasFailed || !Transport.IsConnected)
                            {
                                Debug.LogWarning("Could not join room " + room.id + ": " + Transport.FailureReason);
                                Transport.Dispose();
                                Transport = null;
                                continue;
                            }
                            roomId = room.id;
                            roomCode = room.code;
                            CurrentRoom = room.code;
                            foundRoom = true;
                            State = ConnectionState.InRoom;
                            break;
                        }
                    }
                }
                else
                {
                    Debug.LogWarning("Room list unavailable: " + request.error);
                }
            }

            if (!foundRoom)
            {
                if (!StartOwnRoom(privateCode)) yield break;
                Task hostTask = Transport.StartHost(RelayUrl, roomId, queueName, GameVersion, roomCode, roomLimit, !string.IsNullOrEmpty(privateCode));
                while (!hostTask.IsCompleted && !Transport.HasFailed) yield return null;
                if (hostTask.IsFaulted || Transport.HasFailed || !Transport.IsConnected)
                {
                    Debug.LogError("Could not create hosted room: " + Transport.FailureReason);
                    LeaveRoom();
                    State = ConnectionState.Disconnected;
                    yield break;
                }
                State = ConnectionState.InRoom;
            }
        }

        private bool StartOwnRoom(string requestedCode)
        {
            Transport = new PeerRoomTransport();
            roomId = Guid.NewGuid().ToString("N");
            roomCode = string.IsNullOrEmpty(requestedCode) ? CreateRoomCode() : requestedCode;
            CurrentRoom = roomCode;
            return true;
        }

        private void HandlePacket(PeerRoomTransport.Packet packet, string peerId)
        {
            if (packet == null) return;

            if (packet.type == "host_left")
            {
                LeaveRoom();
                State = ConnectionState.Disconnected;
                return;
            }

            if (packet.type == "peer_left")
            {
                if (remotePlayers.TryGetValue(packet.id, out PhotonVRPlayer oldPlayer))
                {
                    if (oldPlayer != null) Destroy(oldPlayer.gameObject);
                    remotePlayers.Remove(packet.id);
                }
                return;
            }

            if (packet.type == "transform")
            {
                if (!string.IsNullOrEmpty(packet.objectId) && trackedTransforms.TryGetValue(packet.objectId, out CustomNetworkTransform netT))
                    netT.ApplySnapshot(packet);
                return;
            }

            if (packet.type != "pose" && packet.type != "profile" && packet.type != "audio") return;
            if (Transport != null && packet.id == Transport.LocalId) return;

            if (!remotePlayers.TryGetValue(packet.id, out PhotonVRPlayer player) || player == null)
            {
                GameObject prefab = Resources.Load<GameObject>("PhotonVR/Player");
                if (prefab == null)
                {
                    Debug.LogError("Missing Resources/PhotonVR/Player prefab.");
                    return;
                }
                GameObject instance = Instantiate(prefab);
                player = instance.GetComponent<PhotonVRPlayer>();
                player.SetRemote(packet.id);
                remotePlayers[packet.id] = player;
            }

            if (packet.type == "audio")
            {
                player.ApplyAudioPacket(packet);
            }
            else
            {
                player.ApplyPacket(packet);
            }
        }

        public void LeaveRoom()
        {
            if (Transport != null) Transport.Dispose();
            Transport = null;
            foreach (PhotonVRPlayer player in remotePlayers.Values)
                if (player != null) Destroy(player.gameObject);
            remotePlayers.Clear();
            CurrentRoom = null;
            roomId = null;
            roomCode = null;
            if (LocalPlayer != null)
            {
                Destroy(LocalPlayer.gameObject);
                LocalPlayer = null;
            }
            State = ConnectionState.Connected;
        }

        private string CreateRoomCode() => UnityEngine.Random.Range(10000, 99999).ToString();
        public static void SwitchScenes(int sceneIndex, int maxPlayers) { SceneManager.LoadScene(sceneIndex); JoinRandomRoom(sceneIndex.ToString(), maxPlayers); }
        public static void SwitchScenes(int sceneIndex) { SceneManager.LoadScene(sceneIndex); JoinRandomRoom(sceneIndex.ToString(), Manager.DefaultRoomLimit); }
        private void OnApplicationQuit() { if (Transport != null) Transport.Dispose(); }
        private void OnDestroy() { if (Manager == this) Manager = null; if (Transport != null) Transport.Dispose(); }
    }

    public enum ConnectionState { Disconnected, Connecting, Connected, JoiningRoom, InRoom }
}