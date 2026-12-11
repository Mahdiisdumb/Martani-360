using UnityEngine;
using Photon.VR;
using Photon.VR.Player;

namespace taging
{
    public class TaggablePlayer : MonoBehaviour
    {
        public Renderer bodyRenderer;
        public string overrideActorId = "";
        private bool isTagger = false;

        private PhotonVRPlayer vrPlayer;

        public string OwnerActorId
        {
            get
            {
                if (!string.IsNullOrEmpty(overrideActorId)) return overrideActorId;
                if (vrPlayer != null && !string.IsNullOrEmpty(vrPlayer.NetworkId)) return vrPlayer.NetworkId;
                return RelayGameEvents.LocalActorId;
            }
        }

        public bool IsLocalPlayer
        {
            get
            {
                if (vrPlayer != null) return vrPlayer.IsLocal;
                return OwnerActorId == RelayGameEvents.LocalActorId;
            }
        }

        private void Awake()
        {
            vrPlayer = GetComponentInParent<PhotonVRPlayer>();
        }

        public void SetTagger(bool value)
        {
            isTagger = value;
            UpdateVisuals();
        }

        public void DisableTagging()
        {
            isTagger = false;
            UpdateVisuals();
        }

        private void UpdateVisuals()
        {
            if (IsLocalPlayer) return;
            if (bodyRenderer != null)
                bodyRenderer.material.color = isTagger ? Color.red : Color.blue;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!IsLocalPlayer || !isTagger || TagManager.Instance == null) return;
            TagManager.Instance.TryTag(other.gameObject);
        }
    }
}
