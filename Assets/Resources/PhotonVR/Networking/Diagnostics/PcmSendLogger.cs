using UnityEngine;
using PhotonVR.Networking.Diagnostics;

namespace PhotonVR.Networking.Diagnostics
{
    /// <summary>
    /// Drop-in MonoBehaviour example for CustomVoiceRecorder.cs.
    /// Call TrySendPcmChunk() right after encoding microphone samples to PCM bytes
    /// and before handing them to PeerRoomTransport.cs.
    /// </summary>
    public class PcmSendLogger : MonoBehaviour
    {
        public void TrySendPcmChunk(string peerId, int rawSampleCount, byte[] pcmBytes, bool isTransportReady)
        {
            NetLogs.PcmSendStatus(peerId, rawSampleCount, pcmBytes, isTransportReady);

            if (!isTransportReady || pcmBytes == null || pcmBytes.Length == 0)
            {
                return;
            }

            // Pass pcmBytes to your PeerRoomTransport send method here
        }
    }
}
