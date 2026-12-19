using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Photon.VR;
using TMPro;
public class NameScript : MonoBehaviour
{
    public string NameVar;
    public TextMeshPro NameText;
    private void Update()
    {
        if (NameVar.Length > 20)
        {
            NameVar = NameVar.Substring(0, 20);//20 char limit
        }
        NameText.text = NameVar;
        PhotonVRManager.SetUsername(NameVar);
    }
}
//vibecode check passed