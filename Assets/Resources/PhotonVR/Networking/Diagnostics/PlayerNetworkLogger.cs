using UnityEngine;
using PhotonVR.Networking.Diagnostics;

namespace PhotonVR.Networking.Diagnostics
{
    /// <summary>
    /// Drop-in MonoBehaviour example for PhotonVRPlayer.cs or PlayerSpawner.cs.
    /// Call LogCurrentNetworkState() right after a player spawns or binds to a peer ID.
    /// </summary>
    public class PlayerNetworkLogger : MonoBehaviour
    {
        public void LogCurrentNetworkState(string peerId, bool isNetworked, bool isLocal)
        {
            NetLogs.PlayerNetworkStatus(peerId, isNetworked, isLocal, gameObject.name);
        }
    }
}
