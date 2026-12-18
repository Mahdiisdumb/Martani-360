PhotonVR Networking & PCM Diagnostic Logging Helpers
====================================================

Files included:
1. NetLogs.cs
   - Static helper with:
     * NetLogs.RoomJoined(roomName, peerId, playerCount, isHost)
     * NetLogs.RoomCreateFailed(roomName, reason)
     * NetLogs.PlayerNetworkStatus(peerId, isNetworked, isLocal, objectName)
     * NetLogs.PcmSendStatus(peerId, rawSamples, pcmBytes, transportReady)

2. PlayerNetworkLogger.cs
   - Example call wrapper for PhotonVRPlayer.cs / PlayerSpawner.cs.

3. PcmSendLogger.cs
   - Example call wrapper for CustomVoiceRecorder.cs / PeerRoomTransport.cs.

How to use:
1. Drag the .cs files into your Unity project under PhotonVR/Networking/Diagnostics/.
2. Call NetLogs.RoomJoined(...) when room creation/join completes in PhotonVRManager.cs.
3. Call NetLogs.PlayerNetworkStatus(...) when a player rig spawns or binds to a peer ID.
4. Call NetLogs.PcmSendStatus(...) in CustomVoiceRecorder.cs right before sending PCM bytes over PeerRoomTransport.cs.
5. Check the Unity Console for [ROOM], [PLAYER], and [PCM] logs.
