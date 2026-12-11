using System;
using System.Collections.Generic;
using UnityEngine;
using Photon.VR.Networking;

namespace Photon.VR
{
    [Serializable]
    public class RelayRpcPayload
    {
        public string targetKey;
        public string method;
        public string arg0;
        public float x;
        public float y;
        public float z;
        public float dx;
        public float dy;
        public float dz;
        public string actorId;
    }

    public static class RelayGameEvents
    {
        public static event Action<string, string, RelayRpcPayload> OnRpcReceived;

        public static string LocalActorId
        {
            get
            {
                var mgr = PhotonVRManager.Manager;
                if (mgr != null && mgr.Transport != null && !string.IsNullOrEmpty(mgr.Transport.LocalId))
                    return mgr.Transport.LocalId;
                return SystemInfo.deviceUniqueIdentifier;
            }
        }

        public static bool IsRelayHost
        {
            get
            {
                var mgr = PhotonVRManager.Manager;
                return mgr != null && mgr.IsHost;
            }
        }

        public static bool IsInRelayRoom
        {
            get
            {
                var mgr = PhotonVRManager.Manager;
                return mgr != null && mgr.IsInRoom && mgr.Transport != null && mgr.Transport.IsConnected;
            }
        }

        public static void SendRpc(string targetKey, string method, string arg0 = "", Vector3 pos = default, Vector3 dir = default)
        {
            var payload = new RelayRpcPayload
            {
                targetKey = targetKey,
                method = method,
                arg0 = arg0,
                x = pos.x,
                y = pos.y,
                z = pos.z,
                dx = dir.x,
                dy = dir.y,
                dz = dir.z,
                actorId = LocalActorId
            };

            OnRpcReceived?.Invoke(method, LocalActorId, payload);

            var mgr = PhotonVRManager.Manager;
            if (mgr != null && mgr.Transport != null && mgr.Transport.IsConnected)
            {
                mgr.Transport.Send(new PeerRoomTransport.Packet
                {
                    type = "rpc",
                    id = mgr.Transport.LocalId,
                    cosmetics = JsonUtility.ToJson(payload)
                });
            }
        }

        public static void DispatchIncomingRpc(PeerRoomTransport.Packet packet)
        {
            if (packet == null || string.IsNullOrEmpty(packet.cosmetics)) return;
            RelayRpcPayload payload = JsonUtility.FromJson<RelayRpcPayload>(packet.cosmetics);
            if (payload == null) return;
            if (string.IsNullOrEmpty(payload.actorId)) payload.actorId = packet.id;
            OnRpcReceived?.Invoke(payload.method, payload.actorId, payload);
        }
    }
}
