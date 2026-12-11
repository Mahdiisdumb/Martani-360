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
        Debug.Log("HANDMARK CONTACT - Disconnecting from relay...");
        StartCoroutine(DisconnectAndTransition());
    }

    private IEnumerator DisconnectAndTransition()
    {
        PhotonVRManager manager = PhotonVRManager.Manager;

        if (manager != null)
        {
            PhotonVRPlayer player = manager.LocalPlayer;
            if (player != null)
            {
                player.enabled = false;
                Debug.Log("Local player synchronization disabled.");
            }

            manager.Head = null;
            manager.LeftHand = null;
            manager.RightHand = null;
            Debug.Log("VR rig references cleared.");

            manager.Disconnect();
            Debug.Log("Relay connection closed.");
        }
        else
        {
            Debug.LogWarning("PhotonVRManager was not found.");
        }

        yield return null;

        if (!string.IsNullOrEmpty(nextSceneName))
        {
            Debug.Log("Scene change: " + nextSceneName);
            SceneManager.LoadScene(nextSceneName);
        }
    }
}
