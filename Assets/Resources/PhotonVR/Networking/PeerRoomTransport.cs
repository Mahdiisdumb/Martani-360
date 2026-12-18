using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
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
            public string ownerId;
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

        private sealed class RawIn { public string json; public string peerId; }
        // The receive loop runs on a thread-pool thread and only queues raw JSON; parsing happens on Unity's main thread.
        private readonly ConcurrentQueue<RawIn> incomingRaw = new ConcurrentQueue<RawIn>();
        private readonly Dictionary<string, int> rxCounts = new Dictionary<string, int>();
        private readonly Dictionary<string, int> txCounts = new Dictionary<string, int>();
        private readonly HashSet<string> peers = new HashSet<string>();
        private readonly object peersLock = new object();
        private readonly SemaphoreSlim sendLock = new SemaphoreSlim(1, 1);
        private ClientWebSocket socket;
        private CancellationTokenSource cancellation;
        private string localId;
        private volatile bool connected;
        private volatile bool host;
        private int serverPlayerCount = 1;
        private int pendingSends;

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
                var connectSocket = socket;
                var connectToken = cancellation.Token;
                await connectSocket.ConnectAsync(builder.Uri, connectToken).ConfigureAwait(false);
                // Thread-pool receive loop: keeps answering relay pings even when Unity's main thread is busy or unfocused.
                _ = Task.Run(() => ReceiveLoop(connectSocket, connectToken));

                DateTime deadline = DateTime.UtcNow.AddSeconds(10);
                while (!connected && !HasFailed && DateTime.UtcNow < deadline)
                    await Task.Delay(25, connectToken).ConfigureAwait(false);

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
                    var message = new MemoryStream();
                    WebSocketReceiveResult result;
                    do
                    {
                        result = await activeSocket.ReceiveAsync(new ArraySegment<byte>(buffer), token).ConfigureAwait(false);
                        if (result.MessageType == WebSocketMessageType.Close)
                            throw new WebSocketException("Relay closed the room connection.");
                        message.Write(buffer, 0, result.Count);
                        if (message.Length > 131072)
                            throw new WebSocketException("Incoming packet exceeded 128 KB.");
                    } while (!result.EndOfMessage);

                    string json = Encoding.UTF8.GetString(message.GetBuffer(), 0, (int)message.Length);
                    HandleControl(json);
                    incomingRaw.Enqueue(new RawIn { json = json, peerId = JsonString(json, "id") });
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
                    incomingRaw.Enqueue(new RawIn { json = "{\"type\":\"host_left\"}", peerId = "relay" });
                    Debug.LogWarning("[ROOM] Relay connection ended: " + ex.Message);
                }
            }
            finally
            {
                if (!token.IsCancellationRequested) connected = false;
            }
        }

        // Connection-state messages are handled here (background thread) with plain string lookups,
        // so JsonUtility is only ever used on the main thread.
        private void HandleControl(string json)
        {
            string type = JsonString(json, "type");
            if (type == "welcome") { localId = JsonString(json, "id"); connected = true; }
            else if (type == "peer_joined") { string id = JsonString(json, "id"); lock (peersLock) peers.Add(id); }
            else if (type == "peer_left") { string id = JsonString(json, "id"); if (id != null) lock (peersLock) peers.Remove(id); }
            else if (type == "room_count") serverPlayerCount = JsonInt(json, "players", serverPlayerCount);
            else if (type == "host_left") connected = false;
        }

        private static string JsonString(string json, string key)
        {
            string needle = "\"" + key + "\":\"";
            int i = json.IndexOf(needle, StringComparison.Ordinal);
            if (i < 0) return null;
            i += needle.Length;
            int j = json.IndexOf('"', i);
            return j < 0 ? null : json.Substring(i, j - i);
        }

        private static int JsonInt(string json, string key, int fallback)
        {
            string needle = "\"" + key + "\":";
            int i = json.IndexOf(needle, StringComparison.Ordinal);
            if (i < 0) return fallback;
            i += needle.Length;
            int j = i;
            while (j < json.Length && (char.IsDigit(json[j]) || json[j] == '-')) j++;
            return int.TryParse(json.Substring(i, j - i), out int v) ? v : fallback;
        }

        public async void Send(Packet packet)
        {
            var activeSocket = socket;
            var cts = cancellation;
            if (!connected || activeSocket == null || cts == null || cts.IsCancellationRequested || packet == null || activeSocket.State != WebSocketState.Open)
                return;

            // If the socket is backed up, drop stale high-rate packets instead of queueing them forever.
            bool droppable = packet.type == "pose" || packet.type == "transform" || packet.type == "audio";
            if (droppable && Volatile.Read(ref pendingSends) > 48) return;
            Interlocked.Increment(ref pendingSends);
            Count(txCounts, packet.type);

            CancellationToken token = cts.Token;
            byte[] bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(packet));
            try
            {
                await sendLock.WaitAsync(token).ConfigureAwait(false);
                try
                {
                    if (!connected || token.IsCancellationRequested || activeSocket.State != WebSocketState.Open) return;
                    await activeSocket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, token).ConfigureAwait(false);
                }
                finally
                {
                    sendLock.Release();
                }
            }
            catch (OperationCanceledException) { }
            catch (ObjectDisposedException) { }
            catch (Exception ex)
            {
                Debug.LogWarning("[ROOM] Could not send room packet: " + ex.Message);
            }
            finally
            {
                Interlocked.Decrement(ref pendingSends);
            }
        }

        public bool TryReceive(out Received received)
        {
            while (incomingRaw.TryDequeue(out RawIn raw))
            {
                Packet packet = null;
                try { packet = JsonUtility.FromJson<Packet>(raw.json); } catch { }
                if (packet == null) continue;
                Count(rxCounts, packet.type);
                received = new Received { packet = packet, peerId = raw.peerId };
                return true;
            }
            received = null;
            return false;
        }

        private static void Count(Dictionary<string, int> counts, string type)
        {
            type = type ?? "?";
            counts.TryGetValue(type, out int n);
            counts[type] = n + 1;
        }

        // Main thread only. Returns packet counts since the last call and resets them.
        public string TakeStats()
        {
            var sb = new StringBuilder("rx[");
            foreach (var kv in rxCounts) sb.Append(kv.Key).Append('=').Append(kv.Value).Append(' ');
            sb.Append("] tx[");
            foreach (var kv in txCounts) sb.Append(kv.Key).Append('=').Append(kv.Value).Append(' ');
            sb.Append(']');
            rxCounts.Clear();
            txCounts.Clear();
            return sb.ToString();
        }

        public void Stop()
        {
            connected = false;
            var cts = cancellation;
            var activeSocket = socket;
            cancellation = null;
            socket = null;
            try { cts?.Cancel(); } catch { }
            try { activeSocket?.Abort(); activeSocket?.Dispose(); } catch { }
            try { cts?.Dispose(); } catch { }
            host = false;
            localId = null;
            serverPlayerCount = 1;
            lock (peersLock) peers.Clear();
            while (incomingRaw.TryDequeue(out _)) { }
        }

        public void Dispose() => Stop();
    }
}
