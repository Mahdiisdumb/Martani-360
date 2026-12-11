using System;
using System.Collections.Generic;
using UnityEngine;
using TMPro;
using Photon.VR.Networking;

namespace Photon.VR.Player
{
    public class PhotonVRPlayer : MonoBehaviour
    {
        [Serializable] private class CosmeticEntry { public string slot; public string item; }
        [Serializable] private class CosmeticList { public CosmeticEntry[] entries; }

        [Header("Objects")]
        public Transform Head;
        public Transform Body;
        public Transform LeftHand;
        public Transform RightHand;
        public List<SkinnedMeshRenderer> ColourObjects = new List<SkinnedMeshRenderer>();
        public List<CosmeticSlot> CosmeticSlots = new List<CosmeticSlot>();

        [Header("Other")]
        public TextMeshPro NameText;
        public CustomVoiceSpeaker VoiceSpeaker;
        public bool HideLocalPlayer = true;

        public bool IsLocal => isLocal;
        public string NetworkId => networkId;

        private bool isLocal;
        private string networkId;
        private string playerName = "Player";
        private Color playerColour = Color.white;
        private Dictionary<string, string> playerCosmetics = new Dictionary<string, string>();

        private void Awake()
        {
            if (VoiceSpeaker == null)
                VoiceSpeaker = GetComponentInChildren<CustomVoiceSpeaker>(true);
        }

        private void Start()
        {
            isLocal = PhotonVRManager.Manager != null &&
                      PhotonVRManager.Manager.Transport != null &&
                      PhotonVRManager.Manager.Transport.LocalId == networkId;

            if (isLocal)
            {
                PhotonVRManager.Manager.LocalPlayer = this;
                if (HideLocalPlayer)
                {
                    if (Head != null) Head.gameObject.SetActive(false);
                    if (Body != null) Body.gameObject.SetActive(false);
                    if (LeftHand != null) LeftHand.gameObject.SetActive(false);
                    if (RightHand != null) RightHand.gameObject.SetActive(false);
                    if (NameText != null) NameText.gameObject.SetActive(false);
                }
                SetProfile(PlayerPrefs.GetString("Username", "Player"), PhotonVRManager.Manager.Colour, PhotonVRManager.Manager.Cosmetics);
            }

            DontDestroyOnLoad(gameObject);
            RefreshPlayerValues();
        }

        private void Update()
        {
            if (!isLocal || PhotonVRManager.Manager == null) return;
            Transform rigHead = PhotonVRManager.Manager.Head;
            Transform rigLeft = PhotonVRManager.Manager.LeftHand;
            Transform rigRight = PhotonVRManager.Manager.RightHand;
            if (rigHead != null && Head != null) Head.SetPositionAndRotation(rigHead.position, rigHead.rotation);
            if (rigLeft != null && LeftHand != null) LeftHand.SetPositionAndRotation(rigLeft.position, rigLeft.rotation);
            if (rigRight != null && RightHand != null) RightHand.SetPositionAndRotation(rigRight.position, rigRight.rotation);
        }

        public void SetRemote(string id)
        {
            networkId = id;
            isLocal = false;
        }

        public void SetProfile(string name, Color colour, Dictionary<string, string> cosmetics)
        {
            playerName = name;
            playerColour = colour;
            playerCosmetics = cosmetics == null ? new Dictionary<string, string>() : new Dictionary<string, string>(cosmetics);
            RefreshPlayerValues();
            if (PhotonVRManager.Manager != null && PhotonVRManager.Manager.Transport != null)
                PhotonVRManager.Manager.Transport.Send(BuildProfilePacket());
        }

        public PeerRoomTransport.Packet BuildProfilePacket()
        {
            CosmeticList list = new CosmeticList();
            List<CosmeticEntry> entries = new List<CosmeticEntry>();
            foreach (KeyValuePair<string, string> item in playerCosmetics)
                entries.Add(new CosmeticEntry { slot = item.Key, item = item.Value });
            list.entries = entries.ToArray();

            PeerRoomTransport transport = PhotonVRManager.Manager.Transport;
            return new PeerRoomTransport.Packet
            {
                type = "profile",
                id = transport.LocalId,
                name = playerName,
                colour = JsonUtility.ToJson(playerColour),
                cosmetics = JsonUtility.ToJson(list)
            };
        }

        public PeerRoomTransport.Packet BuildPosePacket()
        {
            PeerRoomTransport transport = PhotonVRManager.Manager.Transport;
            return new PeerRoomTransport.Packet
            {
                type = "pose",
                id = transport.LocalId,
                headPosition = ToArray(Head),
                headRotation = ToArrayRotation(Head),
                leftPosition = ToArray(LeftHand),
                leftRotation = ToArrayRotation(LeftHand),
                rightPosition = ToArray(RightHand),
                rightRotation = ToArrayRotation(RightHand)
            };
        }

        public void ApplyPacket(PeerRoomTransport.Packet packet)
        {
            if (packet.type == "profile")
            {
                playerName = packet.name;
                if (!string.IsNullOrEmpty(packet.colour)) playerColour = JsonUtility.FromJson<Color>(packet.colour);
                if (!string.IsNullOrEmpty(packet.cosmetics))
                {
                    CosmeticList list = JsonUtility.FromJson<CosmeticList>(packet.cosmetics);
                    playerCosmetics.Clear();
                    if (list != null && list.entries != null)
                        foreach (CosmeticEntry item in list.entries)
                            playerCosmetics[item.slot] = item.item;
                }
                RefreshPlayerValues();
            }
            else if (packet.type == "pose")
            {
                ApplyTransform(Head, packet.headPosition, packet.headRotation);
                ApplyTransform(LeftHand, packet.leftPosition, packet.leftRotation);
                ApplyTransform(RightHand, packet.rightPosition, packet.rightRotation);
            }
        }

        public void ApplyAudioPacket(PeerRoomTransport.Packet packet)
        {
            if (VoiceSpeaker != null)
                VoiceSpeaker.EnqueueBase64Pcm(packet.audioData, packet.sampleRate);
        }

        private void RefreshPlayerValues()
        {
            if (NameText != null) NameText.text = playerName;
            foreach (SkinnedMeshRenderer renderer in ColourObjects)
                if (renderer != null) renderer.material.color = playerColour;
            foreach (CosmeticSlot slot in CosmeticSlots)
            {
                if (slot.Object == null) continue;
                playerCosmetics.TryGetValue(slot.SlotName, out string selected);
                foreach (Transform item in slot.Object)
                    item.gameObject.SetActive(item.name == selected);
            }
        }

        private static float[] ToArray(Transform target) => target == null ? new float[3] : new[] { target.position.x, target.position.y, target.position.z };
        private static float[] ToArrayRotation(Transform target) => target == null ? new[] { 0f, 0f, 0f, 1f } : new[] { target.rotation.x, target.rotation.y, target.rotation.z, target.rotation.w };
        private static void ApplyTransform(Transform target, float[] position, float[] rotation)
        {
            if (target == null || position == null || position.Length < 3 || rotation == null || rotation.Length < 4) return;
            target.SetPositionAndRotation(new Vector3(position[0], position[1], position[2]), new Quaternion(rotation[0], rotation[1], rotation[2], rotation[3]));
        }

        [Serializable] public class CosmeticSlot { public string SlotName; public Transform Object; }
    }
}