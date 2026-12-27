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
        private string RelayUrl = "https://codename360serverapi.up.railway.app/";
        public string DefaultQueue = "Default";
        public int DefaultRoomLimit = 20;
        public static string GameVersion = "1"; //actually server version but whatever

        [Header("Startup")]
        public bool ConnectOnAwake = true;
        public bool JoinRoomOnConnect = true;
        public bool EnableVoiceChat = true;
        [Tooltip("If the host leaves (or the relay drops), automatically look for / create a new room after a short delay.")]
        public bool AutoRejoinOnHostLeft = true;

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
        private string lastPrivateCode;
        private Coroutine rejoinRoutine;
        private Coroutine joinRoutine;
        private PeerRoomTransport pendingTransport; // still connecting, not yet the active room
        public string CurrentQueue => queueName;
        [Tooltip("How long the saved room name must stay unchanged before switching to it")]
        public float RoomSwitchDelay = 3f;
        private float nextPrefsCheck;
        private string appliedName;
        private string seenRoom;
        private float roomChangedAt;
        private bool roomPending;
        private bool connectRequested;
        [Tooltip("Logs packet counts sent/received every 5 seconds so you can see what is actually flowing.")]
        public bool LogNetworkStats = true;
        private float nextStatsLog;
        // Host only: latest profile of every peer, so late joiners can be told who is already in the room.
        private readonly Dictionary<string, PeerRoomTransport.Packet> profileCache = new Dictionary<string, PeerRoomTransport.Packet>();
        private readonly Dictionary<string, PhotonVRPlayer> remotePlayers = new Dictionary<string, PhotonVRPlayer>();
        private readonly Dictionary<string, string> transformOwners = new Dictionary<string, string>();
        private readonly Dictionary<string, List<string>> transformRegistrations = new Dictionary<string, List<string>>();
        private readonly Dictionary<string, PeerRoomTransport.Packet> transformSnapshots = new Dictionary<string, PeerRoomTransport.Packet>();
        private static readonly Dictionary<string, CustomNetworkTransform> trackedTransforms = new Dictionary<string, CustomNetworkTransform>();

        [Serializable] private class RoomInfo { public string id; public string code; public string queue; public string version; public int players; public int maxPlayers; }
        [Serializable] private class RoomList { public RoomInfo[] rooms; }

        public static void RegisterTransform(CustomNetworkTransform netTransform)
        {
            if (netTransform == null) return;
            string key = netTransform.FullNetworkKey;
            if (netTransform.RegisteredKey == key && trackedTransforms.TryGetValue(key, out CustomNetworkTransform existing) && existing == netTransform)
                return;

            UnregisterTransform(netTransform);
            if (trackedTransforms.TryGetValue(key, out CustomNetworkTransform dup) && dup != null && dup != netTransform)
                Debug.LogWarning("[NET] Duplicate ObjectId '" + key + "' on '" + netTransform.name + "' and '" + dup.name + "'. Give each networked object a unique ObjectId.");
            netTransform.RegisteredKey = key;
            trackedTransforms[key] = netTransform;
            // A snapshot may have arrived before this object existed; apply the latest one now.
            if (Manager != null && Manager.transformSnapshots.TryGetValue(key, out PeerRoomTransport.Packet cachedSnapshot))
                netTransform.ApplySnapshot(cachedSnapshot);
            if (Manager != null) Manager.RegisterTransformForRoom(netTransform);
        }

        public static void UnregisterTransform(CustomNetworkTransform netTransform)
        {
            if (netTransform == null || netTransform.RegisteredKey == null) return;
            string key = netTransform.RegisteredKey;
            if (trackedTransforms.TryGetValue(key, out CustomNetworkTransform current) && current == netTransform)
                trackedTransforms.Remove(key);
            netTransform.RegisteredKey = null;
            if (Manager != null) Manager.UnregisterTransformFromRoom(netTransform, key);
        }

        // Awake, not Start: other scripts (rig binder etc.) read Manager in their own Start.
        private void Awake()
        {
            if (Manager != null && Manager != this)
            {
                // A newly loaded scene brought its own manager: hand its rig to the persistent one.
                if (Head != null) Manager.Head = Head;
                if (LeftHand != null) Manager.LeftHand = LeftHand;
                if (RightHand != null) Manager.RightHand = RightHand;
                Debug.LogWarning("Only one PhotonVRManager may exist; destroying the duplicate.");
                Destroy(gameObject);
                return;
            }
            Manager = this;
            Application.runInBackground = true; // an unfocused window must keep pumping network traffic
            if (transform.parent != null) transform.SetParent(null, true); // DontDestroyOnLoad only works on root objects
            DontDestroyOnLoad(gameObject);

            Colour = GetColour(); // saved value, or the inspector value if nothing is saved
            appliedName = PlayerPrefs.GetString("Username", "Player");
            seenRoom = GetRoom();
            if (!string.IsNullOrEmpty(PlayerPrefs.GetString("Cosmetics")))
                Cosmetics = PhotonVRValueSaver.GetDictionary("Cosmetics");

            if (EnableVoiceChat && CustomVoiceRecorder.Instance == null)
            {
                var voiceObj = new GameObject("CustomVoiceRecorder");
                voiceObj.AddComponent<CustomVoiceRecorder>();
            }
        }

        private void Start()
        {
            if (Manager == this && ConnectOnAwake) Connect();
        }

        // These work before the manager exists, because PlayerPrefs is the source of truth.
        public static Color GetColour()
        {
            string json = PlayerPrefs.GetString("Colour", "");
            if (!string.IsNullOrEmpty(json)) return JsonUtility.FromJson<Color>(json);
            return Manager != null ? Manager.Colour : Color.white;
        }

        public static string GetRoom()
        {
            string room = PlayerPrefs.GetString("RoomName", "");
            if (!string.IsNullOrEmpty(room)) return room;
            return Manager != null ? Manager.DefaultQueue : "Default";
        }

        // Picks up anything the keyboard scripts saved while the game is running.
        private void ApplySavedPrefs()
        {
            if (Time.unscaledTime < nextPrefsCheck) return;
            nextPrefsCheck = Time.unscaledTime + 0.25f;

            SetColour(GetColour()); // does nothing if unchanged

            string savedName = PlayerPrefs.GetString("Username", "Player");
            if (savedName != appliedName)
            {
                appliedName = savedName;
                if (LocalPlayer != null) LocalPlayer.SetProfile(savedName, Colour, Cosmetics);
            }

            string room = GetRoom();
            if (room != seenRoom)
            {
                seenRoom = room;
                roomChangedAt = Time.unscaledTime;
                roomPending = true;
            }

            // Wait for typing to stop, so "ABC" doesn't join "A" and then "AB".
            if (!roomPending || Time.unscaledTime - roomChangedAt < RoomSwitchDelay) return;
            roomPending = false;
            bool alreadyThere = room == queueName && (IsInRoom || State == ConnectionState.JoiningRoom);
            if (connectRequested && JoinRoomOnConnect && !alreadyThere)
                JoinRandomRoom(room, DefaultRoomLimit);
        }

        private void Update()
        {
            ApplySavedPrefs();

            PeerRoomTransport transport = Transport;
            if (transport == null) return;

            PeerRoomTransport.Received received;

            while (transport.TryReceive(out received))
            {
                HandlePacket(received.packet, received.peerId);

                if (Transport != transport) return;

                if (transport.IsHost && received.packet != null &&
                    (received.packet.type == "pose" ||
                     received.packet.type == "profile" ||
                     received.packet.type == "audio" ||
                     received.packet.type == "rpc" ||
                     received.packet.type == "peer_left" ||
                     (received.packet.type == "transform" && CanRelayTransform(received.packet))))
                {
                    transport.Send(received.packet);
                }
            }

            // The socket can die without a host_left message ever arriving.
            if (!transport.IsConnected)
            {
                HandleRoomLost();
                return;
            }

            if (LocalPlayer != null &&
                Time.unscaledTime >= nextPoseSend)
            {
                nextPoseSend = Time.unscaledTime + 0.05f;
                transport.Send(LocalPlayer.BuildPosePacket());
            }

            if (LogNetworkStats && Time.unscaledTime >= nextStatsLog)
            {
                nextStatsLog = Time.unscaledTime + 5f;

                Debug.Log("[NET] " + transport.TakeStats() +
                    " | connected=" + transport.IsConnected +
                    " host=" + transport.IsHost +
                    " players=" + transport.PlayerCount +
                    " remotePlayers=" + remotePlayers.Count);
            }
        }

        public static bool Connect()
        {
            if (Manager == null) return false;
            Manager.connectRequested = true;
            Manager.State = ConnectionState.Connected;
            if (Manager.JoinRoomOnConnect) JoinRandomRoom(GetRoom(), Manager.DefaultRoomLimit);
            return true;
        }

        // Stays out of rooms until Connect() or one of the Join methods is called again.
        public void Disconnect() => LeaveRoom();

        public static void SetUsername(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return;
            PlayerPrefs.SetString("Username", name);
            if (Manager == null) return;
            Manager.appliedName = name;
            if (Manager.LocalPlayer != null)
                Manager.LocalPlayer.SetProfile(name, Manager.Colour, Manager.Cosmetics);
        }

        public static void SetColour(Color colour)
        {
            PlayerPrefs.SetString("Colour", JsonUtility.ToJson(colour)); // saved even before the manager exists
            if (Manager == null || Manager.Colour == colour) return; // don't flood the relay with identical profiles
            Manager.Colour = colour;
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
            if (Manager != null) Manager.StartJoin(queue, maxPlayers, null, 1);
        }
        public static void JoinRandomRoom(string queue) => JoinRandomRoom(queue, Manager == null ? 16 : Manager.DefaultRoomLimit);
        public static void JoinPrivateRoom(string code, int maxPlayers)
        {
            if (Manager != null) Manager.StartJoin(Manager.DefaultQueue, maxPlayers, code, 1);
        }
        public static void JoinPrivateRoom(string code) => JoinPrivateRoom(code, Manager == null ? 16 : Manager.DefaultRoomLimit);

        // Single entry point for joining: whatever was happening before is cancelled first,
        // so two join coroutines can never fight over the same Transport.
        private void StartJoin(string queue, int maxPlayers, string privateCode, int listAttempts)
        {
            CancelJoin();
            TearDownRoom();
            connectRequested = true;
            State = ConnectionState.JoiningRoom;
            joinRoutine = StartCoroutine(FindRoom(queue, maxPlayers, privateCode, listAttempts));
        }

        private void CancelJoin()
        {
            if (rejoinRoutine != null) { StopCoroutine(rejoinRoutine); rejoinRoutine = null; }
            if (joinRoutine != null) { StopCoroutine(joinRoutine); joinRoutine = null; }
            if (pendingTransport != null) { pendingTransport.Dispose(); pendingTransport = null; }
        }

        private IEnumerator FindRoom(string queue, int maxPlayers, string privateCode, int listAttempts)
        {
            int attempts = string.IsNullOrEmpty(privateCode) ? Mathf.Max(1, listAttempts) : 1;

            if (string.IsNullOrWhiteSpace(RelayUrl) || RelayUrl.Contains("YOUR-RAILWAY-APP"))
            {
                Debug.LogError("PhotonVRManager: RelayUrl is not set. Put your relay server URL on the PhotonVRManager component (it still has the placeholder value).");
                State = ConnectionState.Disconnected;
                yield break;
            }

            lastPrivateCode = privateCode;
            queueName = string.IsNullOrEmpty(queue) ? DefaultQueue : queue;
            roomLimit = Mathf.Clamp(maxPlayers, 2, 64);

            string url = RelayUrl.TrimEnd('/') + "/rooms?queue=" + UnityWebRequest.EscapeURL(queueName) + "&version=" + UnityWebRequest.EscapeURL(GameVersion);
            if (!string.IsNullOrEmpty(privateCode)) url += "&code=" + UnityWebRequest.EscapeURL(privateCode);

            bool foundRoom = false;
            for (int attempt = 0; attempt < attempts && !foundRoom; attempt++)
            {
                if (attempt > 0) yield return new WaitForSecondsRealtime(UnityEngine.Random.Range(0.5f, 1.2f));
                using (UnityWebRequest request = UnityWebRequest.Get(url))
                {
                    request.timeout = 8;
                    yield return request.SendWebRequest();
                    if (request.result == UnityWebRequest.Result.Success)
                    {
                        // JsonUtility cannot parse a bare top-level array, so wrap one if the relay sends it that way.
                        string json = request.downloadHandler.text;
                        if (!string.IsNullOrEmpty(json) && json.TrimStart().StartsWith("["))
                            json = "{\"rooms\":" + json + "}";
                        RoomList list = JsonUtility.FromJson<RoomList>(json);
                        if (list != null && list.rooms != null)
                        {
                            foreach (RoomInfo room in list.rooms)
                            {
                                if (room.players >= room.maxPlayers) continue;
                                // Never cross queues, even if the relay returns more than was asked for.
                                if (!string.IsNullOrEmpty(room.queue) && !string.Equals(room.queue, queueName, StringComparison.OrdinalIgnoreCase)) continue;
                                PeerRoomTransport candidate = new PeerRoomTransport();
                                pendingTransport = candidate;
                                Task joinTask = candidate.JoinHost(RelayUrl, room.id);
                                while (!joinTask.IsCompleted && !candidate.HasFailed) yield return null;
                                pendingTransport = null;
                                if (joinTask.IsFaulted || candidate.HasFailed || !candidate.IsConnected)
                                {
                                    Debug.LogWarning("Could not join room " + room.id + ": " + candidate.FailureReason);
                                    candidate.Dispose();
                                    continue;
                                }
                                Transport = candidate;
                                roomId = room.id;
                                roomCode = room.code;
                                CurrentRoom = room.code;
                                foundRoom = true;
                                State = ConnectionState.InRoom;
                                InitializeTransformOwnership();
                                Debug.Log("PhotonVR: joined room " + room.code + " (" + room.id + ")");
                                break;
                            }
                        }
                    }
                    else
                    {
                        Debug.LogWarning("Room list unavailable: " + request.error);
                    }
                }

            }

            if (!foundRoom)
            {
                PeerRoomTransport hosting = new PeerRoomTransport();
                pendingTransport = hosting;
                string newId = Guid.NewGuid().ToString("N");
                string newCode = string.IsNullOrEmpty(privateCode) ? CreateRoomCode() : privateCode;
                Task hostTask = hosting.StartHost(RelayUrl, newId, queueName, GameVersion, newCode, roomLimit, !string.IsNullOrEmpty(privateCode));
                while (!hostTask.IsCompleted && !hosting.HasFailed) yield return null;
                pendingTransport = null;
                if (hostTask.IsFaulted || hosting.HasFailed || !hosting.IsConnected)
                {
                    Debug.LogError("Could not create hosted room: " + hosting.FailureReason);
                    hosting.Dispose();
                    State = ConnectionState.Disconnected;
                    yield break;
                }
                Transport = hosting;
                roomId = newId;
                roomCode = newCode;
                CurrentRoom = newCode;
                State = ConnectionState.InRoom;
                InitializeTransformOwnership();
                Debug.Log("PhotonVR: hosting new room " + roomCode);
            }
        }

        private IEnumerator RejoinAfterDelay(float seconds)
        {
            // Jitter so every client doesn't hit the room list at the same instant and each host its own room.
            yield return new WaitForSecondsRealtime(seconds + UnityEngine.Random.Range(0f, 2.5f));
            rejoinRoutine = null;
            if (Transport == null && State != ConnectionState.JoiningRoom)
                StartJoin(queueName, roomLimit > 0 ? roomLimit : DefaultRoomLimit, lastPrivateCode, 3);
        }

        private void SendProfilesToNewPeer()
        {
            if (Transport == null || !Transport.IsConnected) return;
            if (LocalPlayer != null) Transport.Send(LocalPlayer.BuildProfilePacket());
            if (Transport.IsHost)
                foreach (PeerRoomTransport.Packet cached in profileCache.Values)
                    Transport.Send(cached);
        }

        public bool HasTransformAuthority(CustomNetworkTransform netTransform)
        {
            if (netTransform == null || !IsInRoom || Transport == null) return false;
            return transformOwners.TryGetValue(netTransform.FullNetworkKey, out string ownerId) && ownerId == Transport.LocalId;
        }

        public bool HasAnyTransformOwner(CustomNetworkTransform netTransform)
        {
            if (netTransform == null) return false;
            return transformOwners.ContainsKey(netTransform.FullNetworkKey);
        }

        private void RegisterTransformForRoom(CustomNetworkTransform netTransform)
        {
            if (!IsInRoom || netTransform == null || netTransform.IsPlayerOwned) return;
            string key = netTransform.FullNetworkKey;
            if (IsHost)
            {
                AddTransformRegistrant(key, Transport.LocalId);
                AssignTransformOwner(key, Transport.LocalId);
            }
            else
            {
                Transport.Send(new PeerRoomTransport.Packet
                {
                    type = "transform_register",
                    id = Transport.LocalId,
                    objectId = key
                });
            }
        }

        private void UnregisterTransformFromRoom(CustomNetworkTransform netTransform, string key)
        {
            if (!IsInRoom || netTransform == null || netTransform.IsPlayerOwned) return;
            if (IsHost)
            {
                HandleTransformUnregistration(new PeerRoomTransport.Packet { id = Transport.LocalId, objectId = key });
            }
            else
            {
                Transport.Send(new PeerRoomTransport.Packet
                {
                    type = "transform_unregister",
                    id = Transport.LocalId,
                    objectId = key
                });
            }
        }

        private void InitializeTransformOwnership()
        {
            transformOwners.Clear();
            transformRegistrations.Clear();
            transformSnapshots.Clear();

            foreach (CustomNetworkTransform netTransform in trackedTransforms.Values)
                RegisterTransformForRoom(netTransform);
        }

        private void HandleTransformRegistration(PeerRoomTransport.Packet packet)
        {
            if (string.IsNullOrEmpty(packet.id) || string.IsNullOrEmpty(packet.objectId)) return;
            AddTransformRegistrant(packet.objectId, packet.id);

            if (trackedTransforms.TryGetValue(packet.objectId, out CustomNetworkTransform localTransform) &&
                localTransform != null && !localTransform.IsPlayerOwned)
            {
                AssignTransformOwner(packet.objectId, Transport.LocalId);
            }
            else if (!transformOwners.ContainsKey(packet.objectId))
            {
                AssignTransformOwner(packet.objectId, packet.id);
            }
            else
            {
                SendTransformOwner(packet.objectId, transformOwners[packet.objectId]);
            }
        }

        private void HandleTransformUnregistration(PeerRoomTransport.Packet packet)
        {
            if (string.IsNullOrEmpty(packet.objectId) || string.IsNullOrEmpty(packet.id)) return;
            if (transformRegistrations.TryGetValue(packet.objectId, out List<string> registrants))
            {
                registrants.Remove(packet.id);
                if (registrants.Count == 0) transformRegistrations.Remove(packet.objectId);
            }

            if (!transformOwners.TryGetValue(packet.objectId, out string owner) || owner != packet.id) return;

            if (trackedTransforms.TryGetValue(packet.objectId, out CustomNetworkTransform localTransform) &&
                localTransform != null && !localTransform.IsPlayerOwned)
            {
                AssignTransformOwner(packet.objectId, Transport.LocalId);
                return;
            }

            if (transformRegistrations.TryGetValue(packet.objectId, out registrants) && registrants.Count > 0)
                AssignTransformOwner(packet.objectId, registrants[0]);
            else
                AssignTransformOwner(packet.objectId, null);
        }

        private void RemovePeerTransformRegistrations(string peerId)
        {
            List<string> releasedKeys = new List<string>();
            foreach (KeyValuePair<string, List<string>> item in transformRegistrations)
            {
                item.Value.Remove(peerId);
                if (transformOwners.TryGetValue(item.Key, out string owner) && owner == peerId)
                    releasedKeys.Add(item.Key);
            }

            foreach (string key in releasedKeys)
            {
                if (trackedTransforms.TryGetValue(key, out CustomNetworkTransform localTransform) &&
                    localTransform != null && !localTransform.IsPlayerOwned)
                {
                    AssignTransformOwner(key, Transport.LocalId);
                }
                else if (transformRegistrations.TryGetValue(key, out List<string> registrants) && registrants.Count > 0)
                {
                    AssignTransformOwner(key, registrants[0]);
                }
                else
                {
                    AssignTransformOwner(key, null);
                }
            }
        }

        private void AddTransformRegistrant(string key, string peerId)
        {
            if (!transformRegistrations.TryGetValue(key, out List<string> registrants))
            {
                registrants = new List<string>();
                transformRegistrations.Add(key, registrants);
            }
            if (!registrants.Contains(peerId)) registrants.Add(peerId);
        }

        private void AssignTransformOwner(string key, string ownerId)
        {
            if (string.IsNullOrEmpty(ownerId)) transformOwners.Remove(key);
            else transformOwners[key] = ownerId;
            SendTransformOwner(key, ownerId);
        }

        private void SendTransformOwner(string key, string ownerId)
        {
            Transport.Send(new PeerRoomTransport.Packet
            {
                type = "transform_owner",
                id = Transport.LocalId,
                objectId = key,
                ownerId = ownerId
            });
        }

        private bool CanRelayTransform(PeerRoomTransport.Packet packet)
        {
            if (packet == null || string.IsNullOrEmpty(packet.objectId) || string.IsNullOrEmpty(packet.id)) return false;
            string playerPrefix = packet.id + ":";
            if (packet.objectId.StartsWith(playerPrefix, StringComparison.Ordinal)) return true;
            return transformOwners.TryGetValue(packet.objectId, out string owner) && owner == packet.id;
        }

        private void SendTransformStateToNewPeer()
        {
            if (!IsHost || Transport == null || !Transport.IsConnected) return;
            foreach (KeyValuePair<string, string> owner in transformOwners)
            {
                SendTransformOwner(owner.Key, owner.Value);
                if (!transformSnapshots.ContainsKey(owner.Key) &&
                    trackedTransforms.TryGetValue(owner.Key, out CustomNetworkTransform netTransform) &&
                    netTransform != null && owner.Value == Transport.LocalId)
                    Transport.Send(netTransform.BuildSnapshotPacket());
            }

            foreach (PeerRoomTransport.Packet snapshot in transformSnapshots.Values)
                Transport.Send(snapshot);
        }

        private void HandlePacket(PeerRoomTransport.Packet packet, string peerId)
        {
            if (packet == null) return;

            if (packet.type == "host_left")
            {
                HandleRoomLost();
                return;
            }

            if (packet.type == "rpc")
            {
                if (Transport != null && packet.id != Transport.LocalId) RelayGameEvents.DispatchIncomingRpc(packet);
                return;
            }

            if (packet.type == "peer_joined")
            {
                SendProfilesToNewPeer();
                SendTransformStateToNewPeer();
                return;
            }

            if (packet.type == "transform_register")
            {
                if (IsHost) HandleTransformRegistration(packet);
                return;
            }

            if (packet.type == "transform_unregister")
            {
                if (IsHost) HandleTransformUnregistration(packet);
                return;
            }

            if (packet.type == "transform_owner")
            {
                if (string.IsNullOrEmpty(packet.ownerId)) transformOwners.Remove(packet.objectId);
                else transformOwners[packet.objectId] = packet.ownerId;
                return;
            }

            if (packet.type == "profile" && IsHost && !string.IsNullOrEmpty(packet.id))
                profileCache[packet.id] = packet;

            if (packet.type == "peer_left")
            {
                profileCache.Remove(packet.id);
                if (IsHost) RemovePeerTransformRegistrations(packet.id);
                if (remotePlayers.TryGetValue(packet.id, out PhotonVRPlayer oldPlayer))
                {
                    if (oldPlayer != null) Destroy(oldPlayer.gameObject);
                    remotePlayers.Remove(packet.id);
                }
                return;
            }

            if (packet.type == "transform")
            {
                if (Transport != null && !string.IsNullOrEmpty(Transport.LocalId) && packet.id == Transport.LocalId) return;
                if (!CanRelayTransform(packet)) return;
                transformSnapshots[packet.objectId] = packet;
                if (trackedTransforms.TryGetValue(packet.objectId, out CustomNetworkTransform netT))
                    netT.ApplySnapshot(packet);
                return;
            }

            if (packet.type != "pose" && packet.type != "profile" && packet.type != "audio") return;
            if (string.IsNullOrEmpty(packet.id)) return;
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
                DontDestroyOnLoad(instance); // now, so a scene load this frame can't delete it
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

        private void HandleRoomLost()
        {
            TearDownRoom();
            State = ConnectionState.Disconnected;
            if (AutoRejoinOnHostLeft && JoinRoomOnConnect && rejoinRoutine == null)
                rejoinRoutine = StartCoroutine(RejoinAfterDelay(2f));
        }

        public void LeaveRoom()
        {
            CancelJoin();
            TearDownRoom();
            State = ConnectionState.Disconnected;
        }

        private void TearDownRoom()
        {
            if (Transport != null) Transport.Dispose();
            Transport = null;
            foreach (PhotonVRPlayer player in remotePlayers.Values)
                if (player != null) Destroy(player.gameObject);
            remotePlayers.Clear();
            profileCache.Clear();
            transformOwners.Clear();
            transformRegistrations.Clear();
            transformSnapshots.Clear();
            CurrentRoom = null;
            roomId = null;
            roomCode = null;
            if (LocalPlayer != null)
            {
                Destroy(LocalPlayer.gameObject);
                LocalPlayer = null;
            }
        }

        private string CreateRoomCode() => UnityEngine.Random.Range(10000, 99999).ToString();
        public static void SwitchScenes(int sceneIndex, int maxPlayers) { SceneManager.LoadScene(sceneIndex); JoinRandomRoom(sceneIndex.ToString(), maxPlayers); }
        public static void SwitchScenes(int sceneIndex) { SceneManager.LoadScene(sceneIndex); JoinRandomRoom(sceneIndex.ToString(), Manager.DefaultRoomLimit); }
        private void OnApplicationQuit() { pendingTransport?.Dispose(); Transport?.Dispose(); }
        private void OnDestroy() { if (Manager == this) Manager = null; pendingTransport?.Dispose(); Transport?.Dispose(); }
    }

    public enum ConnectionState { Disconnected, Connecting, Connected, JoiningRoom, InRoom }
}