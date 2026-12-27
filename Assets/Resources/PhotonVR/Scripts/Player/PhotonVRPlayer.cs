using System;
using System.Collections.Generic;
using UnityEngine;
using TMPro;
using Photon.VR.Networking;
using PhotonVR.Networking.Diagnostics;

namespace Photon.VR.Player
{
    public class PhotonVRPlayer : MonoBehaviour
    {
        [Serializable]
        private class CosmeticEntry
        {
            public string slot;
            public string item;
        }

        [Serializable]
        private class CosmeticList
        {
            public CosmeticEntry[] entries;
        }

        [Header("Objects")]
        public Transform Head;
        public Transform Body;
        public Transform LeftHand;
        public Transform RightHand;

        public List<SkinnedMeshRenderer> ColourObjects = new List<SkinnedMeshRenderer>();
        public List<CosmeticSlot> CosmeticSlots = new List<CosmeticSlot>();

        [Header("Realtime Sync")]
        public float RemotePoseLerpSpeed = 22f;

        [Header("Other")]
        public TextMeshPro NameText;
        public CustomVoiceSpeaker VoiceSpeaker;
        public bool HideLocalPlayer = true;

        public bool IsLocal => isLocal;
        public string NetworkId => networkId;

        private bool isLocal;
        private string networkId;

        public string playerName = "Player";
        public Color playerColour = Color.white;

        private Dictionary<string, string> playerCosmetics =
            new Dictionary<string, string>();

        private bool hasRemotePoseTarget;

        private Vector3 targetHeadPos;
        private Quaternion targetHeadRot = Quaternion.identity;

        private Vector3 targetLeftPos;
        private Quaternion targetLeftRot = Quaternion.identity;

        private Vector3 targetRightPos;
        private Quaternion targetRightRot = Quaternion.identity;

        private void Awake()
        {
            if (VoiceSpeaker == null)
                VoiceSpeaker = GetComponentInChildren<CustomVoiceSpeaker>(true);

            if (Head != null)
            {
                targetHeadPos = Head.position;
                targetHeadRot = Head.rotation;
            }

            if (LeftHand != null)
            {
                targetLeftPos = LeftHand.position;
                targetLeftRot = LeftHand.rotation;
            }

            if (RightHand != null)
            {
                targetRightPos = RightHand.position;
                targetRightRot = RightHand.rotation;
            }
        }

        private void Start()
        {
            var mgr = PhotonVRManager.Manager;

            string localId = (mgr != null && mgr.Transport != null)
                ? mgr.Transport.LocalId
                : null;

            if (!string.IsNullOrEmpty(localId) && networkId == localId)
                isLocal = true;

            if (isLocal && mgr != null)
            {
                mgr.LocalPlayer = this;

                if (HideLocalPlayer)
                {
                    if (Head != null) Head.gameObject.SetActive(false);
                    if (Body != null) Body.gameObject.SetActive(false);
                    if (LeftHand != null) LeftHand.gameObject.SetActive(false);
                    if (RightHand != null) RightHand.gameObject.SetActive(false);
                    if (NameText != null) NameText.gameObject.SetActive(false);
                }

                // mgr.Colour is the only source of truth for the saved colour.
                SetProfile(
                    PlayerPrefs.GetString("Username", "Player"),
                    mgr.Colour,
                    mgr.Cosmetics
                );
            }
            else if (!isLocal && VoiceSpeaker != null)
            {
                VoiceSpeaker.enabled = true;
            }

            DontDestroyOnLoad(gameObject);

            RefreshPlayerValues();

            NetLogs.PlayerNetworkStatus(
                networkId,
                !string.IsNullOrEmpty(networkId),
                isLocal,
                gameObject.name
            );
        }

        private void Update()
        {
            if (isLocal)
            {
                if (PhotonVRManager.Manager == null)
                    return;

                Transform rigHead = PhotonVRManager.Manager.Head;
                Transform rigLeft = PhotonVRManager.Manager.LeftHand;
                Transform rigRight = PhotonVRManager.Manager.RightHand;

                if (rigHead != null && Head != null)
                    Head.SetPositionAndRotation(rigHead.position, rigHead.rotation);

                if (rigLeft != null && LeftHand != null)
                    LeftHand.SetPositionAndRotation(rigLeft.position, rigLeft.rotation);

                if (rigRight != null && RightHand != null)
                    RightHand.SetPositionAndRotation(rigRight.position, rigRight.rotation);

                return;
            }

            if (!hasRemotePoseTarget)
                return;

            float t = RemotePoseLerpSpeed > 0f
                ? Mathf.Clamp01(Time.deltaTime * RemotePoseLerpSpeed)
                : 1f;

            SmoothTransform(Head, targetHeadPos, targetHeadRot, t);
            SmoothTransform(LeftHand, targetLeftPos, targetLeftRot, t);
            SmoothTransform(RightHand, targetRightPos, targetRightRot, t);
        }

        public void SetLocal(string id)
        {
            networkId = id;
            isLocal = true;
            hasRemotePoseTarget = false;

            if (PhotonVRManager.Manager != null)
                PhotonVRManager.Manager.LocalPlayer = this;
        }

        public void SetRemote(string id)
        {
            networkId = id;
            isLocal = false;
            gameObject.name = $"RemotePlayer_{id}";
        }

        public void SetProfile(
            string name,
            Color colour,
            Dictionary<string, string> cosmetics
        )
        {
            playerName = string.IsNullOrEmpty(name) ? "Player" : name;

            playerColour = colour;

            playerCosmetics = cosmetics == null
                ? new Dictionary<string, string>()
                : new Dictionary<string, string>(cosmetics);

            RefreshPlayerValues();

            var mgr = PhotonVRManager.Manager;

            if (isLocal && mgr != null &&
                mgr.Transport != null && mgr.Transport.IsConnected)
            {
                mgr.Transport.Send(BuildProfilePacket());
            }
        }

        public PeerRoomTransport.Packet BuildProfilePacket()
        {
            CosmeticList list = new CosmeticList();

            List<CosmeticEntry> entries = new List<CosmeticEntry>();

            foreach (KeyValuePair<string, string> item in playerCosmetics)
            {
                entries.Add(new CosmeticEntry
                {
                    slot = item.Key,
                    item = item.Value
                });
            }

            list.entries = entries.ToArray();

            PeerRoomTransport transport =
                PhotonVRManager.Manager != null
                    ? PhotonVRManager.Manager.Transport
                    : null;

            return new PeerRoomTransport.Packet
            {
                type = "profile",

                id = transport != null &&
                     !string.IsNullOrEmpty(transport.LocalId)
                    ? transport.LocalId
                    : networkId,

                name = playerName,
                colour = JsonUtility.ToJson(playerColour),
                cosmetics = JsonUtility.ToJson(list)
            };
        }

        public PeerRoomTransport.Packet BuildPosePacket()
        {
            Transform srcHead =
                (PhotonVRManager.Manager != null &&
                 PhotonVRManager.Manager.Head != null)
                    ? PhotonVRManager.Manager.Head
                    : Head;

            Transform srcLeft =
                (PhotonVRManager.Manager != null &&
                 PhotonVRManager.Manager.LeftHand != null)
                    ? PhotonVRManager.Manager.LeftHand
                    : LeftHand;

            Transform srcRight =
                (PhotonVRManager.Manager != null &&
                 PhotonVRManager.Manager.RightHand != null)
                    ? PhotonVRManager.Manager.RightHand
                    : RightHand;

            PeerRoomTransport transport =
                PhotonVRManager.Manager != null
                    ? PhotonVRManager.Manager.Transport
                    : null;

            return new PeerRoomTransport.Packet
            {
                type = "pose",

                id = transport != null &&
                     !string.IsNullOrEmpty(transport.LocalId)
                    ? transport.LocalId
                    : networkId,

                headPosition = ToArray(srcHead),
                headRotation = ToArrayRotation(srcHead),

                leftPosition = ToArray(srcLeft),
                leftRotation = ToArrayRotation(srcLeft),

                rightPosition = ToArray(srcRight),
                rightRotation = ToArrayRotation(srcRight)
            };
        }

        public void ApplyPacket(PeerRoomTransport.Packet packet)
        {
            if (packet == null)
                return;

            if (packet.type == "profile")
            {
                if (!string.IsNullOrEmpty(packet.name))
                    playerName = packet.name;

                if (!string.IsNullOrEmpty(packet.colour))
                    playerColour = JsonUtility.FromJson<Color>(packet.colour);

                if (!string.IsNullOrEmpty(packet.cosmetics))
                {
                    CosmeticList list =
                        JsonUtility.FromJson<CosmeticList>(packet.cosmetics);

                    playerCosmetics.Clear();

                    if (list != null && list.entries != null)
                    {
                        foreach (CosmeticEntry item in list.entries)
                        {
                            if (!string.IsNullOrEmpty(item.slot))
                                playerCosmetics[item.slot] = item.item;
                        }
                    }
                }

                RefreshPlayerValues();

                Debug.Log(
                    $"[PLAYER] Applied profile for '{networkId}' | " +
                    $"Name='{playerName}' | Cosmetics={playerCosmetics.Count}"
                );
            }
            else if (packet.type == "pose" && !isLocal)
            {
                bool firstPose = !hasRemotePoseTarget;

                if (TryReadPose(
                    packet.headPosition,
                    packet.headRotation,
                    out Vector3 hp,
                    out Quaternion hr))
                {
                    targetHeadPos = hp;
                    targetHeadRot = hr;
                    hasRemotePoseTarget = true;

                    if (firstPose && Head != null)
                        Head.SetPositionAndRotation(hp, hr);
                }

                if (TryReadPose(
                    packet.leftPosition,
                    packet.leftRotation,
                    out Vector3 lp,
                    out Quaternion lr))
                {
                    targetLeftPos = lp;
                    targetLeftRot = lr;

                    if (firstPose && LeftHand != null)
                        LeftHand.SetPositionAndRotation(lp, lr);
                }

                if (TryReadPose(
                    packet.rightPosition,
                    packet.rightRotation,
                    out Vector3 rp,
                    out Quaternion rr))
                {
                    targetRightPos = rp;
                    targetRightRot = rr;

                    if (firstPose && RightHand != null)
                        RightHand.SetPositionAndRotation(rp, rr);
                }
            }
        }

        public void ApplyAudioPacket(PeerRoomTransport.Packet packet)
        {
            if (packet == null || VoiceSpeaker == null)
                return;

            VoiceSpeaker.EnqueueBase64Pcm(
                packet.audioData,
                packet.sampleRate
            );
        }

        private void RefreshPlayerValues()
        {
            if (NameText != null)
                NameText.text = playerName;

            foreach (SkinnedMeshRenderer renderer in ColourObjects)
            {
                if (renderer != null && renderer.material != null)
                    renderer.material.color = playerColour;
            }

            foreach (CosmeticSlot slot in CosmeticSlots)
            {
                if (slot.Object == null)
                    continue;

                playerCosmetics.TryGetValue(
                    slot.SlotName,
                    out string selected
                );

                bool matchedAny = false;

                foreach (Transform item in slot.Object)
                {
                    bool match =
                        !string.IsNullOrEmpty(selected) &&
                        (
                            item.name == selected ||
                            item.name.StartsWith(selected + " ", StringComparison.Ordinal) ||
                            item.name.StartsWith(selected + "(", StringComparison.Ordinal)
                        );

                    if (match)
                        matchedAny = true;

                    item.gameObject.SetActive(match);
                }

                if (!matchedAny && !string.IsNullOrEmpty(selected))
                {
                    foreach (Transform item in slot.Object)
                    {
                        if (string.Equals(
                            item.name,
                            selected,
                            StringComparison.OrdinalIgnoreCase))
                        {
                            item.gameObject.SetActive(true);
                        }
                    }
                }
            }
        }

        private static bool TryReadPose(
            float[] position,
            float[] rotation,
            out Vector3 pos,
            out Quaternion rot
        )
        {
            pos = Vector3.zero;
            rot = Quaternion.identity;

            if (position == null || position.Length < 3 ||
                rotation == null || rotation.Length < 4)
                return false;

            pos = new Vector3(
                position[0],
                position[1],
                position[2]
            );

            Quaternion q = new Quaternion(
                rotation[0],
                rotation[1],
                rotation[2],
                rotation[3]
            );

            float magSqr =
                q.x * q.x +
                q.y * q.y +
                q.z * q.z +
                q.w * q.w;

            rot = magSqr > 1e-6f
                ? q.normalized
                : Quaternion.identity;

            return true;
        }

        private static void SmoothTransform(
            Transform target,
            Vector3 pos,
            Quaternion rot,
            float t
        )
        {
            if (target == null)
                return;

            target.SetPositionAndRotation(
                Vector3.Lerp(target.position, pos, t),
                Quaternion.Slerp(target.rotation, rot, t)
            );
        }

        private static float[] ToArray(Transform target)
        {
            return target == null
                ? new float[3]
                : new[]
                {
                    target.position.x,
                    target.position.y,
                    target.position.z
                };
        }

        private static float[] ToArrayRotation(Transform target)
        {
            return target == null
                ? new[] { 0f, 0f, 0f, 1f }
                : new[]
                {
                    target.rotation.x,
                    target.rotation.y,
                    target.rotation.z,
                    target.rotation.w
                };
        }

        [Serializable]
        public class CosmeticSlot
        {
            public string SlotName;
            public Transform Object;
        }
    }
}