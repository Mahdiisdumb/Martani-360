
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using Photon.VR;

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
            // Leave the room, then delete the manager. The next scene that has one starts fresh
            // and reads room, name and colour from PlayerPrefs.
            manager.Disconnect();
            Destroy(manager.gameObject);
            Debug.Log("[NET] Disconnected and removed PhotonVRManager.");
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

        isDisconnecting = false;
    }
}
