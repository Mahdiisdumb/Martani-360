using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Photon.VR;

public class ChangeCosmetic : MonoBehaviour
{
    public enum CosmeticType
    {
        Head,
        Body,
        RightHand,
        LeftHand,
        PlayerModel
    }

    [Header("Cosmetic Settings")]
    public CosmeticType type;
    public string cosmeticName;

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("HandTag"))
        {
            Debug.Log($"[Codex] Triggered cosmetic change: Type={type}, Name={cosmeticName}");
            DisableOtherCosmetics(type);
            PhotonVRManager.SetCosmetic(type.ToString(), cosmeticName);
            Debug.Log($"[Codex] Applied new cosmetic: {cosmeticName} to {type}");
        }
    }

    private void DisableOtherCosmetics(CosmeticType cosmeticType)
    {
        ChangeCosmetic[] allCosmetics = FindObjectsOfType<ChangeCosmetic>();

        foreach (ChangeCosmetic cosmetic in allCosmetics)
        {
            if (cosmetic != this && cosmetic.type == cosmeticType)
            {
                Debug.Log($"[Codex] Disabling cosmetic: {cosmetic.cosmeticName} of type {cosmeticType}");
                PhotonVRManager.SetCosmetic(cosmeticType.ToString(), "");
            }
        }
    }
}
