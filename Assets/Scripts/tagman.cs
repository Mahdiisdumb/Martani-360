using UnityEngine;
using System.Collections;
using Photon.VR;
namespace taging
{
    public class TagManager : MonoBehaviour
    {
        public static TagManager Instance;
        public ColorScript.ColorScript colors;
        private string currentTaggerActorId = "";
        private bool canTag = true;
        private bool isActive = true;
        private const string tagableLayerName = "Tagable";

        private Coroutine colorMaintainLoop;
        private bool isLocalPlayerTagger = false;

        private void Awake()
        {
            if (Instance == null) Instance = this;
            else Destroy(gameObject);

            if (colors == null)
                colors = FindObjectOfType<ColorScript.ColorScript>();
        }

        private void OnEnable()
        {
            isActive = true;
            RelayGameEvents.OnRpcReceived += HandleRpc;
        }

        private Color colourBeforeTag = Color.white;

        private void Start()
        {
            if (PhotonVRManager.Manager != null) colourBeforeTag = PhotonVRManager.Manager.Colour;
            StartCoroutine(InitializeTaggerRoutine());
        }

        private IEnumerator InitializeTaggerRoutine()
        {
            yield return new WaitForSeconds(1f);

            if ((!RelayGameEvents.IsInRelayRoom || RelayGameEvents.IsRelayHost) && isActive)
            {
                string firstTaggerId = RelayGameEvents.LocalActorId;
                RelayGameEvents.SendRpc("TagSystem", "SetTagger", firstTaggerId);
                Debug.Log($"First player tagged on join — ActorId: {firstTaggerId}");
            }
        }

        private void OnDisable()
        {
            isActive = false;
            canTag = false;
            RelayGameEvents.OnRpcReceived -= HandleRpc;

            foreach (var player in FindObjectsOfType<TaggablePlayer>())
            {
                player.DisableTagging();
            }

            if (colorMaintainLoop != null) StopCoroutine(colorMaintainLoop);

            if (colors != null)
            {
                colors.Red = colourBeforeTag.r * 10f;
                colors.Green = colourBeforeTag.g * 10f;
                colors.Blue = colourBeforeTag.b * 10f;
                PhotonVRManager.SetColour(colourBeforeTag);
                Debug.Log("TagManager disabled — player color restored.");
            }
        }

        private void HandleRpc(string method, string senderId, RelayRpcPayload payload)
        {
            if (method == "SetTagger" && payload != null && payload.targetKey == "TagSystem")
            {
                SetTagger(payload.arg0);
            }
        }

        public void SetTagger(string actorId)
        {
            if (!isActive) return;

            currentTaggerActorId = actorId;
            string localId = RelayGameEvents.LocalActorId;

            foreach (var player in FindObjectsOfType<TaggablePlayer>())
            {
                bool isTagger = player.OwnerActorId == actorId;
                player.SetTagger(isTagger);

                if (player.IsLocalPlayer)
                {
                    isLocalPlayerTagger = isTagger;

                    if (colorMaintainLoop != null) StopCoroutine(colorMaintainLoop);
                    colorMaintainLoop = StartCoroutine(MaintainPlayerColorLoop());
                }
            }

            isLocalPlayerTagger = (!string.IsNullOrEmpty(localId) && localId == actorId);
            canTag = true;
        }

        private IEnumerator MaintainPlayerColorLoop()
        {
            while (isActive)
            {
                if (colors != null)
                {
                    if (isLocalPlayerTagger)
                    {
                        colors.Red = 9f;
                        colors.Green = 0f;
                        colors.Blue = 0f;
                    }
                    else
                    {
                        colors.Red = 0f;
                        colors.Green = 9f;
                        colors.Blue = 0f;
                    }
                }
                yield return new WaitForSeconds(1f);
            }
        }

        public void TryTag(GameObject target)
        {
            if (!isActive || !canTag || target.layer != LayerMask.NameToLayer(tagableLayerName)) return;

            TaggablePlayer targetPlayer = target.GetComponentInParent<TaggablePlayer>();
            if (targetPlayer == null || string.IsNullOrEmpty(targetPlayer.OwnerActorId) || targetPlayer.OwnerActorId == currentTaggerActorId)
                return;

            RelayGameEvents.SendRpc("TagSystem", "SetTagger", targetPlayer.OwnerActorId);
            StartCoroutine(TagCooldown());
        }

        private IEnumerator TagCooldown()
        {
            canTag = false;
            yield return new WaitForSeconds(5f);
            canTag = true;
        }
    }
}
