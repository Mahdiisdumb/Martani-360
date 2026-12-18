using System;
using UnityEngine;
using PhotonVR.Networking.Diagnostics;

namespace Photon.VR.Networking
{
    public class CustomVoiceRecorder : MonoBehaviour
    {
        public static CustomVoiceRecorder Instance { get; private set; }

        [Header("Microphone Settings")]
        public string MicrophoneDevice = "";
        public int SampleRate = 16000;
        public int RingBufferSeconds = 2;
        public float SendInterval = 0.04f;
        [Tooltip("Cap per packet so a frame hitch can't produce a huge audio packet that stalls the socket.")]
        public int MaxSamplesPerPacket = 8000;
        [Range(0f, 0.1f)] public float VoiceActivationThreshold = 0.005f;
        public bool TransmitEnabled = true;

        [Header("Diagnostics")]
        public bool LogSilentGateDrops = false;

        private AudioClip micClip;
        private string activeDevice;
        private int lastSamplePos;
        private float sendTimer;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                enabled = false;
                Destroy(this);
                return;
            }
            Instance = this;
            if (transform.parent != null) transform.SetParent(null, true); // DontDestroyOnLoad only works on root objects
            DontDestroyOnLoad(gameObject);
        }

        private void Start()
        {
            if (Instance == this && micClip == null)
            {
                StartRecording();
            }
        }

        private void OnEnable()
        {
            if (Instance == this && Instance != null)
            {
                StartRecording();
            }
        }

        private void OnDisable()
        {
            if (Instance == this) StopRecording();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                StopRecording();
                Instance = null;
            }
        }

        public void StartRecording()
        {
            StopRecording();

            if (Microphone.devices == null || Microphone.devices.Length == 0)
            {
                Debug.LogWarning("[PCM] No microphone detected by Unity Microphone.devices.");
                return;
            }

            activeDevice = string.IsNullOrEmpty(MicrophoneDevice) ? Microphone.devices[0] : MicrophoneDevice;
            int bufferSec = Mathf.Clamp(RingBufferSeconds, 1, 10);
            int rate = Mathf.Clamp(SampleRate, 8000, 48000);

            micClip = Microphone.Start(activeDevice, true, bufferSec, rate);
            lastSamplePos = 0;
            sendTimer = 0f;

            Debug.Log($"[PCM] Started mic '{activeDevice}' | RequestedRate={rate} | ClipFreq={(micClip != null ? micClip.frequency : 0)} | Channels={(micClip != null ? micClip.channels : 0)}");
        }

        public void StopRecording()
        {
            if (!string.IsNullOrEmpty(activeDevice) && Microphone.IsRecording(activeDevice))
            {
                Microphone.End(activeDevice);
            }
            micClip = null;
            lastSamplePos = 0;
        }

        private void Update()
        {
            if (!TransmitEnabled || micClip == null || string.IsNullOrEmpty(activeDevice)) return;
            if (!Microphone.IsRecording(activeDevice)) return;

            var mgr = PhotonVRManager.Manager;
            string peerId = (mgr != null && mgr.Transport != null) ? mgr.Transport.LocalId : "";
            bool transportReady = mgr != null && mgr.IsInRoom && mgr.Transport != null && mgr.Transport.IsConnected;

            sendTimer += Time.unscaledDeltaTime;
            if (sendTimer < SendInterval) return;
            sendTimer = 0f;

            if (!transportReady)
            {
                NetLogs.PcmSendStatus(peerId, 0, Array.Empty<byte>(), false);
                return;
            }

            int currentPos = Microphone.GetPosition(activeDevice);
            int totalSamples = micClip.samples;
            if (currentPos <= 0 || totalSamples <= 0) return;

            lastSamplePos = Mathf.Clamp(lastSamplePos, 0, totalSamples - 1);
            currentPos = Mathf.Clamp(currentPos, 0, totalSamples);
            if (currentPos == lastSamplePos) return;

            int count = currentPos > lastSamplePos
                ? currentPos - lastSamplePos
                : (totalSamples - lastSamplePos) + currentPos;

            if (count <= 0 || count > totalSamples) return;

            if (count > MaxSamplesPerPacket)
            {
                lastSamplePos = (currentPos - MaxSamplesPerPacket + totalSamples) % totalSamples;
                count = MaxSamplesPerPacket;
            }

            float[] samples = new float[count];
            try
            {
                if (currentPos > lastSamplePos)
                {
                    micClip.GetData(samples, lastSamplePos);
                }
                else
                {
                    int firstLength = totalSamples - lastSamplePos;
                    if (firstLength > 0)
                    {
                        float[] partA = new float[firstLength];
                        micClip.GetData(partA, lastSamplePos);
                        Array.Copy(partA, 0, samples, 0, firstLength);
                    }

                    if (currentPos > 0)
                    {
                        float[] partB = new float[currentPos];
                        micClip.GetData(partB, 0);
                        Array.Copy(partB, 0, samples, firstLength, currentPos);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[PCM] GetData skipped: " + ex.Message);
                lastSamplePos = currentPos;
                return;
            }

            lastSamplePos = currentPos;

            float peak = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float abs = Mathf.Abs(samples[i]);
                if (abs > peak) peak = abs;
            }

            if (peak < VoiceActivationThreshold)
            {
                if (LogSilentGateDrops)
                {
                    Debug.Log($"[PCM] Peak {peak:F4} below threshold {VoiceActivationThreshold:F4}; skipped send.");
                }
                return;
            }

            byte[] pcm = new byte[samples.Length * 2];
            for (int i = 0; i < samples.Length; i++)
            {
                short s = (short)(Mathf.Clamp(samples[i], -1f, 1f) * short.MaxValue);
                pcm[i * 2] = (byte)(s & 0xFF);
                pcm[i * 2 + 1] = (byte)((s >> 8) & 0xFF);
            }

            NetLogs.PcmSendStatus(peerId, samples.Length, pcm, true);

            mgr.Transport.Send(new PeerRoomTransport.Packet
            {
                type = "audio",
                id = peerId,
                sampleRate = micClip.frequency,
                audioData = Convert.ToBase64String(pcm)
            });
        }
    }
}