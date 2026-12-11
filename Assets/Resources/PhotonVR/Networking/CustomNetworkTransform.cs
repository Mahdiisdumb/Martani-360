using System;
using UnityEngine;
using Photon.VR.Player;

namespace Photon.VR.Networking
{
    public class CustomNetworkTransform : MonoBehaviour
    {
        [Header("Sync Settings")]
        public string ObjectId;
        public bool SynchronizePosition = true;
        public bool SynchronizeRotation = true;
        public bool SynchronizeScale = false;
        public bool UseLocal = true;
        public float SendRateHz = 20f;
        public float LerpSpeed = 18f;

        private PhotonVRPlayer ownerPlayer;
        private Vector3 targetPos;
        private Quaternion targetRot;
        private Vector3 targetScale;
        private float sendTimer;

        private void Awake()
        {
            ownerPlayer = GetComponentInParent<PhotonVRPlayer>();
            if (string.IsNullOrEmpty(ObjectId))
                ObjectId = gameObject.name;

            targetPos = UseLocal ? transform.localPosition : transform.position;
            targetRot = UseLocal ? transform.localRotation : transform.rotation;
            targetScale = transform.localScale;
        }

        private void OnEnable() => PhotonVRManager.RegisterTransform(this);
        private void OnDisable() => PhotonVRManager.UnregisterTransform(this);

        public string FullNetworkKey
        {
            get
            {
                string ownerId = ownerPlayer != null ? ownerPlayer.NetworkId : "scene";
                return ownerId + ":" + ObjectId;
            }
        }

        public bool IsOwnedLocally
        {
            get
            {
                if (ownerPlayer != null) return ownerPlayer.IsLocal;
                return PhotonVRManager.Manager != null && PhotonVRManager.Manager.IsHost;
            }
        }

        private void Update()
        {
            var mgr = PhotonVRManager.Manager;
            if (mgr == null || !mgr.IsInRoom) return;

            if (IsOwnedLocally)
            {
                sendTimer += Time.unscaledDeltaTime;
                float interval = SendRateHz > 0f ? 1f / SendRateHz : 0.05f;
                if (sendTimer >= interval)
                {
                    sendTimer = 0f;
                    SendSnapshot();
                }
            }
            else
            {
                float t = Time.deltaTime * LerpSpeed;
                if (SynchronizePosition)
                {
                    if (UseLocal) transform.localPosition = Vector3.Lerp(transform.localPosition, targetPos, t);
                    else transform.position = Vector3.Lerp(transform.position, targetPos, t);
                }
                if (SynchronizeRotation)
                {
                    if (UseLocal) transform.localRotation = Quaternion.Slerp(transform.localRotation, targetRot, t);
                    else transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, t);
                }
                if (SynchronizeScale)
                {
                    transform.localScale = Vector3.Lerp(transform.localScale, targetScale, t);
                }
            }
        }

        private void SendSnapshot()
        {
            var transport = PhotonVRManager.Manager.Transport;
            if (transport == null || !transport.IsConnected) return;

            Vector3 p = UseLocal ? transform.localPosition : transform.position;
            Quaternion r = UseLocal ? transform.localRotation : transform.rotation;
            Vector3 s = transform.localScale;

            transport.Send(new PeerRoomTransport.Packet
            {
                type = "transform",
                id = transport.LocalId,
                objectId = FullNetworkKey,
                isLocalSpace = UseLocal,
                position = SynchronizePosition ? new[] { p.x, p.y, p.z } : null,
                rotation = SynchronizeRotation ? new[] { r.x, r.y, r.z, r.w } : null,
                scale = SynchronizeScale ? new[] { s.x, s.y, s.z } : null
            });
        }

        public void ApplySnapshot(PeerRoomTransport.Packet packet)
        {
            if (IsOwnedLocally) return;

            if (packet.position != null && packet.position.Length >= 3)
                targetPos = new Vector3(packet.position[0], packet.position[1], packet.position[2]);

            if (packet.rotation != null && packet.rotation.Length >= 4)
                targetRot = new Quaternion(packet.rotation[0], packet.rotation[1], packet.rotation[2], packet.rotation[3]);

            if (packet.scale != null && packet.scale.Length >= 3)
                targetScale = new Vector3(packet.scale[0], packet.scale[1], packet.scale[2]);
        }
    }
}