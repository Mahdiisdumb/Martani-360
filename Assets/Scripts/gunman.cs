using UnityEngine;
using Photon.VR;
using UnityEngine.SceneManagement;

public class GunManager : MonoBehaviour
{
    public GameObject gunPrefab;
    public int allowedSceneIndex = 3;
    public bool isLocalOwner = true;

    private void Start()
    {
        if (!isLocalOwner) return;

        if (SceneManager.GetActiveScene().buildIndex == allowedSceneIndex)
        {
            AttachGunToRightHand();
        }
        else
        {
            Debug.Log("GunManager disabled in this scene.");
            enabled = false;
        }
    }

    void AttachGunToRightHand()
    {
        Transform rightHand = PhotonVRManager.Manager?.RightHand;
        if (rightHand == null)
        {
            Debug.LogError("RightHand reference missing in PhotonVRManager.");
            return;
        }

        GameObject gunInstance = Instantiate(gunPrefab, rightHand);
        gunInstance.transform.localPosition = Vector3.zero;
        gunInstance.transform.localRotation = Quaternion.identity;

        var gunScript = gunInstance.GetComponent<GunScript>();
        if (gunScript != null)
            gunScript.SetOwnership(true);

        Debug.Log("Gun prefab attached to right hand.");
    }
}
