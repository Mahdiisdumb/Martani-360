
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using Photon.VR;
using Photon.VR.Player;

public class PhotonVRDisconnector : MonoBehaviour
{
    [Header("Scene Settings")]
    [Tooltip("Leave blank to skip scene change")]
    [SerializeField] private string nextSceneName = "";

    private bool isDisconnecting;

    private void OnTriggerEnter(Collider other)
    {
        if (isDisconnecting || !other.CompareTag("HandTag"))
            return;

        isDisconnecting = true;

        Debug.Log("[NET] HANDMARK CONTACT - Starting safe disconnection...");

        StartCoroutine(DisconnectAndTransition());
    }

    private IEnumerator DisconnectAndTransition()
    {
        PhotonVRManager manager = PhotonVRManager.Manager;

        if (manager != null)
        {
            // Prevent the manager from automatically joining another room.
            manager.JoinRoomOnConnect = false;
            manager.AutoRejoinOnHostLeft = false;

            // Stop local player synchronization.
            PhotonVRPlayer player = manager.LocalPlayer;

            if (player != null)
            {
                player.enabled = false;
                Debug.Log("[NET] Local player synchronization disabled.");
            }

            // Clear VR rig references.
            manager.Head = null;
            manager.LeftHand = null;
            manager.RightHand = null;

            Debug.Log("[NET] VR rig references cleared.");

            // Stop room connection and dispose of transport.
            manager.Disconnect();

            Debug.Log("[NET] Relay disconnected safely.");
        }
        else
        {
            Debug.LogWarning("[NET] PhotonVRManager was not found.");
        }

        // Allow Unity to process the disconnection.
        yield return null;

        // Load the destination scene.
        if (!string.IsNullOrEmpty(nextSceneName))
        {
            Debug.Log("[NET] Loading scene: " + nextSceneName);

            AsyncOperation operation = SceneManager.LoadSceneAsync(nextSceneName);

            if (operation == null)
            {
                Debug.LogError("[NET] Failed to start scene loading.");
                yield break;
            }

            yield return operation;
        }
    }
}
