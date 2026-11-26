using UnityEngine;
using Photon.VR;

public class PhotonVRRigBinder : MonoBehaviour
{
    public GameObject vrmanager;
    public Transform Head;
    public Transform LeftHand;
    public Transform RightHand;

    private void Start()
    {
        Debug.Log("Rig Binder Started");

        if (PhotonVRManager.Manager == null)
        {
            Debug.LogError("PhotonVRManager.Manager IS NULL!");
            return;
        }

        Debug.Log("PhotonVRManager found!");

        Debug.Log($"Head: {Head}");
        Debug.Log($"LeftHand: {LeftHand}");
        Debug.Log($"RightHand: {RightHand}");

        PhotonVRManager.Manager.Head = Head;
        PhotonVRManager.Manager.LeftHand = LeftHand;
        PhotonVRManager.Manager.RightHand = RightHand;

        Debug.Log("Rig Binder assignments completed!");
    }
}