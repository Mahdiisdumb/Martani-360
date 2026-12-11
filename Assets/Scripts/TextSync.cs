using UnityEngine;
using TMPro;
using Photon.VR;

public class NetworkedTextDisplay : MonoBehaviour
{
    [SerializeField] private TMP_Text tmpText3D;
    [SerializeField] private string syncKey = "TextDisplay_01";

    private string currentMessage;

    private void OnEnable()
    {
        RelayGameEvents.OnRpcReceived += HandleRpc;
    }

    private void OnDisable()
    {
        RelayGameEvents.OnRpcReceived -= HandleRpc;
    }

    public void SetText(string newText)
    {
        currentMessage = newText;
        if (tmpText3D != null)
            tmpText3D.text = newText;

        RelayGameEvents.SendRpc(syncKey, "SyncText", newText);
    }

    private void HandleRpc(string method, string senderId, RelayRpcPayload payload)
    {
        if (method != "SyncText" || payload == null) return;
        if (payload.targetKey != syncKey) return;
        if (senderId == RelayGameEvents.LocalActorId) return;

        currentMessage = payload.arg0;
        if (tmpText3D != null)
            tmpText3D.text = payload.arg0;
    }
}
