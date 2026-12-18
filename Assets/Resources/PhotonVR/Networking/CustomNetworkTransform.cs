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
        private bool started;
        private bool hasReceivedSnapshot;
        private Vector3 lastSentPos;
        private Vector3 lastSentScale;
        private Quaternion lastSentRot = Quaternion.identity;
        private float lastSendTime = -999f;
        private const float HeartbeatSeconds = 1f;

        // Key this object is currently registered under (set by PhotonVRManager.RegisterTransform).
        public string RegisteredKey { get; set; }
        public bool IsPlayerOwned => ownerPlayer != null;

        private void Awake()
        {
            ownerPlayer = GetComponentInParent<PhotonVRPlayer>();

            // A player's head and hands are already synced by the pose packets. Syncing them a second time here
            // makes remote avatars fight themselves (this component pulls them back towards their prefab position)
            // and floods the relay, so leave those transforms to PhotonVRPlayer.
            if (ownerPlayer != null &&
                (transform == ownerPlayer.Head || transform == ownerPlayer.LeftHand || transform == ownerPlayer.RightHand))
            {
                enabled = false;
                return;
            }

            if (string.IsNullOrEmpty(ObjectId))
                ObjectId = gameObject.name;

            targetPos = UseLocal ? transform.localPosition : transform.position;
            targetRot = UseLocal ? transform.localRotation : transform.rotation;
            targetScale = transform.localScale;
        }

        // Register in Start, not OnEnable: the owner's network id is assigned right after Instantiate, so in OnEnable
        // the key would be ":Name" for every player and snapshots would never find their target.
        private void Start()
        {
            started = true;
            PhotonVRManager.RegisterTransform(this);
        }

        private void OnEnable()
        {
            if (started) PhotonVRManager.RegisterTransform(this);
        }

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
                PhotonVRManager manager = PhotonVRManager.Manager;
                if (manager == null || !manager.IsInRoom) return false;
                if (manager.HasTransformAuthority(this)) return true;
                // If host hasn't assigned an owner yet and no remote snapshot has claimed it, allow host or unowned fallback
                return manager.IsHost && !manager.HasAnyTransformOwner(this);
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
                    if (ShouldSend()) SendSnapshot();
                }
            }
            else if (hasReceivedSnapshot)
            {
                float t = LerpSpeed > 0f ? Mathf.Clamp01(Time.deltaTime * LerpSpeed) : 1f;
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

        // Only send when something changed (plus a slow heartbeat so late joiners and missed packets self-heal).
        private bool ShouldSend()
        {
            if (Time.unscaledTime - lastSendTime >= HeartbeatSeconds) return true;
            Vector3 p = UseLocal ? transform.localPosition : transform.position;
            Quaternion r = UseLocal ? transform.localRotation : transform.rotation;
            if (SynchronizePosition && (p - lastSentPos).sqrMagnitude > 1e-6f) return true;
            if (SynchronizeRotation && Quaternion.Angle(r, lastSentRot) > 0.05f) return true;
            if (SynchronizeScale && (transform.localScale - lastSentScale).sqrMagnitude > 1e-6f) return true;
            return false;
        }

        private void SendSnapshot()
        {
            var manager = PhotonVRManager.Manager;
            if (manager == null || manager.Transport == null || !manager.Transport.IsConnected) return;
            lastSendTime = Time.unscaledTime;
            lastSentPos = UseLocal ? transform.localPosition : transform.position;
            lastSentRot = UseLocal ? transform.localRotation : transform.rotation;
            lastSentScale = transform.localScale;
            manager.Transport.Send(BuildSnapshotPacket());
        }

        public PeerRoomTransport.Packet BuildSnapshotPacket()
        {
            Vector3 p = UseLocal ? transform.localPosition : transform.position;
            Quaternion r = UseLocal ? transform.localRotation : transform.rotation;
            Vector3 s = transform.localScale;
            var transport = PhotonVRManager.Manager.Transport;

            return new PeerRoomTransport.Packet
            {
                type = "transform",
                id = transport.LocalId,
                objectId = FullNetworkKey,
                isLocalSpace = UseLocal,
                position = SynchronizePosition ? new[] { p.x, p.y, p.z } : null,
                rotation = SynchronizeRotation ? new[] { r.x, r.y, r.z, r.w } : null,
                scale = SynchronizeScale ? new[] { s.x, s.y, s.z } : null
            };
        }

        public void ApplySnapshot(PeerRoomTransport.Packet packet)
        {
            if (packet == null) return;
            var transport = PhotonVRManager.Manager != null ? PhotonVRManager.Manager.Transport : null;
            if (transport != null && !string.IsNullOrEmpty(transport.LocalId) && packet.id == transport.LocalId)
                return;
            if (IsOwnedLocally) return;

            if (packet.position != null && packet.position.Length >= 3)
                targetPos = new Vector3(packet.position[0], packet.position[1], packet.position[2]);

            if (packet.rotation != null && packet.rotation.Length >= 4)
            {
                Quaternion q = new Quaternion(packet.rotation[0], packet.rotation[1], packet.rotation[2], packet.rotation[3]);
                float magSqr = q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w;
                targetRot = magSqr > 1e-6f ? q.normalized : Quaternion.identity;
            }

            if (packet.scale != null && packet.scale.Length >= 3)
                targetScale = new Vector3(packet.scale[0], packet.scale[1], packet.scale[2]);

            if (!hasReceivedSnapshot)
            {
                hasReceivedSnapshot = true;
                if (SynchronizePosition)
                {
                    if (UseLocal) transform.localPosition = targetPos;
                    else transform.position = targetPos;
                }
                if (SynchronizeRotation)
                {
                    if (UseLocal) transform.localRotation = targetRot;
                    else transform.rotation = targetRot;
                }
                if (SynchronizeScale)
                {
                    transform.localScale = targetScale;
                }
            }
        }
    }
}
