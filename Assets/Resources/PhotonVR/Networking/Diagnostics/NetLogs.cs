using UnityEngine;

namespace PhotonVR.Networking.Diagnostics
{
    /// <summary>
    /// Centralized logging helper for room joins, networked player status,
    /// and PCM audio capture/send diagnostics.
    /// </summary>
    public static class NetLogs
    {
        public static void RoomJoined(string roomName, string peerId, int playerCount, bool isHost)
        {
            Debug.Log($"[ROOM] Joined '{roomName}' | PeerId: '{peerId}' | Host: {isHost} | Players in room: {playerCount}");
        }

        public static void RoomCreateFailed(string roomName, string reason)
        {
            Debug.LogWarning($"[ROOM] Failed to create/join '{roomName}': {reason}");
        }

        public static void PlayerNetworkStatus(string peerId, bool isNetworked, bool isLocal, string objectName)
        {
            if (!isNetworked || string.IsNullOrEmpty(peerId))
            {
                Debug.LogWarning($"[PLAYER] NOT NETWORKED | Object: '{objectName}' | PeerId: '{peerId}' | Local: {isLocal}");
                return;
            }

            Debug.Log($"[PLAYER] Networked OK | Object: '{objectName}' | PeerId: '{peerId}' | Local: {isLocal}");
        }

        public static void PcmSendStatus(string peerId, int rawSamples, byte[] pcmBytes, bool transportReady)
        {
            if (!transportReady)
            {
                Debug.LogWarning($"[PCM] Skipped send for '{peerId}' — transport is NOT ready.");
                return;
            }

            if (pcmBytes == null || pcmBytes.Length == 0)
            {
                Debug.LogWarning($"[PCM] NO PCM AUDIO DATA generated/sent for '{peerId}' (rawSamples={rawSamples}).");
                return;
            }

            Debug.Log($"[PCM] Sent {pcmBytes.Length} bytes from '{peerId}' (rawSamples={rawSamples}).");
        }
    }
}
