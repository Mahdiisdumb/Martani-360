using UnityEngine;
using System.Collections;
using Photon.VR;

namespace taging
{
    public class TagManager : MonoBehaviour
    {
        public static TagManager Instance;

        private string currentTaggerActorId = "";
        private bool canTag = true;
        private bool isActive = true;
        private const string tagableLayerName = "Tagable";

        private Coroutine colorMaintainLoop;
        private bool isLocalPlayerTagger = false;

        public ColorScript colorScript;

        private void Awake()
        {
            if (Instance == null) Instance = this;
            else Destroy(gameObject);

            if (colorScript == null)
                colorScript = FindObjectOfType<ColorScript>();
        }

        private void OnEnable()
        {
            isActive = true;
            RelayGameEvents.OnRpcReceived += HandleRpc;
        }

        private void Start()
        {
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

            if (colorScript != null)
            {
                colorScript.Red = 1f;
                colorScript.Green = 1f;
                colorScript.Blue = 1f;
                Debug.Log("TagManager disabled — player color reset to white.");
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
                if (colorScript != null)
                {
                    if (isLocalPlayerTagger)
                    {
                        colorScript.Red = 9f;
                        colorScript.Green = 0f;
                        colorScript.Blue = 0f;
                    }
                    else
                    {
                        colorScript.Red = 0f;
                        colorScript.Green = 9f;
                        colorScript.Blue = 0f;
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
