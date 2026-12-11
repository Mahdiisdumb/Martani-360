#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
namespace Photon.VR
{
    [CustomEditor(typeof(PhotonVRManager))]
    public class PhotonVRManagerGUI : Editor
    {
        public override void OnInspectorGUI()
        {
            base.OnInspectorGUI();
            PhotonVRManager manager = (PhotonVRManager)target;
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Peer room status", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("State", PhotonVRManager.GetConnectionState().ToString());
            EditorGUILayout.LabelField("Role", manager.IsHost ? "Host (this player is the server)" : manager.IsInRoom ? "Client" : "Not in a room");
            EditorGUILayout.LabelField("Room", string.IsNullOrEmpty(manager.CurrentRoom) ? "None" : manager.CurrentRoom);
            EditorGUILayout.LabelField("Players", manager.IsInRoom ? manager.PlayerCount.ToString() : "0");
            if (Application.isPlaying && !manager.IsInRoom && GUILayout.Button("Find / Create Room")) PhotonVRManager.JoinRandomRoom(manager.DefaultQueue, manager.DefaultRoomLimit);
            if (Application.isPlaying && manager.IsInRoom && GUILayout.Button("Leave Room")) manager.LeaveRoom();
        }
    }
}
#endif
