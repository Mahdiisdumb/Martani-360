using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Photon.VR;
public class ChangeTypeCosmetic : MonoBehaviour
{
    [Header("Cosmetic Settings")]
    public string Type;
    public string Cosmetic;

    public void changeCosmetic()
    {
        {
            PhotonVRManager.SetCosmetic(Type, Cosmetic); //what you're supposed to do?
        }
    }
}
//Vibecodding check Passed