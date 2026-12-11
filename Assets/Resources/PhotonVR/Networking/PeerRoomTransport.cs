using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Photon.VR.Networking
{
    // The player who creates a room remains its host. Relay only forwards packets.
    // Closing the host socket destroys the room and disconnects every client.
    public sealed class PeerRoomTransport : IDisposable
    {
        [Serializable]
        public class Packet
        {
            public string type;
            public string id;
            public string name;
            public string colour;
            public string cosmetics;
            public string roomId;
            public int players;
            public float[] headPosition;
            public float[] headRotation;
            public float[] leftPosition;
            public float[] leftRotation;
            public float[] rightPosition;
            public float[] rightRotation;

            // Generic CustomTransformView fields
            public string objectId;
            public float[] position;
            public float[] rotation;
            public float[] scale;
            public bool isLocalSpace;

            // Voice audio streaming fields
            public string audioData;
            public int sampleRate;
        }

        public sealed class Received
        {
            public Packet packet;
            public string peerId;
        }

        private readonly ConcurrentQueue<Received> incoming = new ConcurrentQueue<Received>();
        private readonly HashSet<string> peers = new HashSet<string>();
        private readonly object peersLock = new object();
        private readonly SemaphoreSlim sendLock = new SemaphoreSlim(1, 1);
        private ClientWebSocket socket;
        private CancellationTokenSource cancellation;
        private string localId;
        private volatile bool connected;
        private volatile bool host;
        private int serverPlayerCount = 1;

        public bool IsHost => host;
        public bool IsConnected => connected;
        public int PlayerCount
        {
            get
            {
                lock (peersLock)
                    return host ? peers.Count + 1 : Math.Max(1, serverPlayerCount);
            }
        }
        public string LocalId => localId;
        public bool HasFailed { get; private set; }
        public string FailureReason { get; private set; }

        public Task StartHost(string relayUrl, string roomId, string queue, string version, string code, int maxPlayers, bool isPrivate)
        {
            return Connect(relayUrl, "/game?role=host&roomId=" + Uri.EscapeDataString(roomId)
                + "&queue=" + Uri.EscapeDataString(queue) + "&version=" + Uri.EscapeDataString(version)
                + "&code=" + Uri.EscapeDataString(code ?? "") + "&private=" + (isPrivate ? "1" : "0") + "&maxPlayers=" + Mathf.Clamp(maxPlayers, 2, 64));
        }

        public Task JoinHost(string relayUrl, string roomId)
        {
            return Connect(relayUrl, "/game?role=client&roomId=" + Uri.EscapeDataString(roomId));
        }

        private async Task Connect(string baseUrl, string path)
        {
            Stop();
            HasFailed = false;
            FailureReason = null;
            host = path.Contains("role=host");
            cancellation = new CancellationTokenSource();
            socket = new ClientWebSocket();
            socket.Options.KeepAliveInterval = TimeSpan.FromSeconds(20);

            Uri baseUri = new Uri(baseUrl.TrimEnd('/') + "/");
            UriBuilder builder = new UriBuilder(baseUri);
            builder.Scheme = baseUri.Scheme == "https" ? "wss" : "ws";
            builder.Path = "game";
            builder.Query = path.Substring(path.IndexOf('?') + 1);

            try
            {
                await socket.ConnectAsync(builder.Uri, cancellation.Token);
                _ = ReceiveLoop(socket, cancellation.Token);

                DateTime deadline = DateTime.UtcNow.AddSeconds(10);
                while (!connected && !HasFailed && DateTime.UtcNow < deadline)
                    await Task.Delay(25, cancellation.Token);

                if (!connected)
                    throw new TimeoutException(HasFailed ? FailureReason : "Relay did not confirm the room connection.");
            }
            catch (Exception ex)
            {
                HasFailed = true;
                FailureReason = ex.Message;
                throw;
            }
        }

        private async Task ReceiveLoop(ClientWebSocket activeSocket, CancellationToken token)
        {
            byte[] buffer = new byte[16384];
            try
            {
                while (activeSocket.State == WebSocketState.Open && !token.IsCancellationRequested)
                {
                    var message = new List<byte>();
                    WebSocketReceiveResult result;
                    do
                    {
                        result = await activeSocket.ReceiveAsync(new ArraySegment<byte>(buffer), token);
                        if (result.MessageType == WebSocketMessageType.Close)
                            throw new WebSocketException("Relay closed the room connection.");
                        for (int i = 0; i < result.Count; i++) message.Add(buffer[i]);
                        if (message.Count > 131072)
                            throw new WebSocketException("Incoming packet exceeded 128 KB.");
                    } while (!result.EndOfMessage);

                    string json = Encoding.UTF8.GetString(message.ToArray());
                    Packet packet = JsonUtility.FromJson<Packet>(json);
                    if (packet == null) continue;

                    if (packet.type == "welcome")
                    {
                        localId = packet.id;
                        connected = true;
                    }
                    else if (packet.type == "peer_joined")
                    {
                        lock (peersLock) peers.Add(packet.id);
                    }
                    else if (packet.type == "peer_left")
                    {
                        lock (peersLock) peers.Remove(packet.id);
                    }
                    else if (packet.type == "room_count") serverPlayerCount = packet.players;
                    else if (packet.type == "host_left") connected = false;

                    incoming.Enqueue(new Received { packet = packet, peerId = packet.id });
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                if (!token.IsCancellationRequested)
                {
                    connected = false;
                    HasFailed = true;
                    FailureReason = ex.Message;
                    incoming.Enqueue(new Received { packet = new Packet { type = "host_left" }, peerId = "relay" });
                    Debug.LogWarning("Relay connection ended: " + ex.Message);
                }
            }
            finally
            {
                if (!token.IsCancellationRequested) connected = false;
            }
        }

        public async void Send(Packet packet)
        {
            if (!connected || socket == null || packet == null || socket.State != WebSocketState.Open) return;
            byte[] bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(packet));
            try
            {
                await sendLock.WaitAsync();
                try
                {
                    await socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, cancellation.Token);
                }
                finally
                {
                    sendLock.Release();
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("Could not send room packet: " + ex.Message);
            }
        }

        public bool TryReceive(out Received received) => incoming.TryDequeue(out received);

        public void Stop()
        {
            connected = false;
            try { cancellation?.Cancel(); } catch { }
            try { socket?.Abort(); socket?.Dispose(); } catch { }
            cancellation?.Dispose();
            cancellation = null;
            socket = null;
            host = false;
            localId = null;
            serverPlayerCount = 1;
            lock (peersLock) peers.Clear();
            while (incoming.TryDequeue(out _)) { }
        }

        public void Dispose() => Stop();
    }
}