using UnityEngine;
using PhotonVR.Networking.Diagnostics;

namespace Photon.VR.Player
{
    public class PlayerSpawner : MonoBehaviour
    {
        [Tooltip("Resources path of the player prefab")]
        public string PrefabLocation = "PhotonVR/Player";
        private GameObject playerObject;
        private bool spawned;

        private static PlayerSpawner instance;

        private void Awake()
        {
            // Reloading a scene must not add a second spawner (and a second local player).
            if (instance != null && instance != this)
            {
                enabled = false;
                Destroy(this);
                return;
            }
            instance = this;
            if (transform.parent != null) transform.SetParent(null, true); // DontDestroyOnLoad only works on root objects
            DontDestroyOnLoad(gameObject);
        }

        private void Update()
        {
            if (playerObject == null)
                spawned = false;

            if (spawned || PhotonVRManager.Manager == null || !PhotonVRManager.Manager.IsInRoom)
                return;

            var transport = PhotonVRManager.Manager.Transport;
            if (transport == null || string.IsNullOrEmpty(transport.LocalId))
                return;

            GameObject prefab = Resources.Load<GameObject>(PrefabLocation);
            if (prefab == null)
            {
                Debug.LogError("[PLAYER] Player prefab not found at Resources/" + PrefabLocation + ".prefab");
                spawned = true;
                return;
            }

            string localId = transport.LocalId;
            playerObject = Instantiate(prefab, Vector3.zero, Quaternion.identity);
            playerObject.name = $"LocalPlayer_{localId}";

            PhotonVRPlayer player = playerObject.GetComponent<PhotonVRPlayer>();
            if (player != null)
            {
                player.SetLocal(localId);
                PhotonVRManager.Manager.LocalPlayer = player;
            }

            NetLogs.PlayerNetworkStatus(localId, player != null, true, playerObject.name);
            spawned = true;
        }

        public void LogCurrentNetworkState(string peerId, bool isNetworked, bool isLocal)
        {
            NetLogs.PlayerNetworkStatus(peerId, isNetworked, isLocal, gameObject.name);
        }

        private void OnDestroy()
        {
            if (playerObject != null)
                Destroy(playerObject);
        }
    }
}
