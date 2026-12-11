using UnityEngine;

namespace Photon.VR.Player
{
    public class PlayerSpawner : MonoBehaviour
    {
        [Tooltip("Resources path of the player prefab")]
        public string PrefabLocation = "PhotonVR/Player";
        private GameObject playerObject;
        private bool spawned;

        private void Awake() { DontDestroyOnLoad(gameObject); }

        private void Update()
        {
            if (playerObject == null) spawned = false;
            if (spawned || PhotonVRManager.Manager == null || !PhotonVRManager.Manager.IsInRoom) return;
            if (string.IsNullOrEmpty(PhotonVRManager.Manager.Transport.LocalId)) return;
            GameObject prefab = Resources.Load<GameObject>(PrefabLocation);
            if (prefab == null) { Debug.LogError("Player prefab not found at Resources/" + PrefabLocation + ".prefab"); spawned = true; return; }
            playerObject = Instantiate(prefab, Vector3.zero, Quaternion.identity);
            PhotonVRPlayer player = playerObject.GetComponent<PhotonVRPlayer>();
            if (player != null) player.SetRemote(PhotonVRManager.Manager.Transport.LocalId);
            spawned = true;
        }

        private void OnDestroy()
        {
            if (playerObject != null) Destroy(playerObject);
        }
    }
}
