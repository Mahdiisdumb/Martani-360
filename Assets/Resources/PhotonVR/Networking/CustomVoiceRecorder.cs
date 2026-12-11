using System;
using UnityEngine;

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
        [Range(0f, 0.1f)] public float VoiceActivationThreshold = 0.005f;
        public bool TransmitEnabled = true;

        private AudioClip micClip;
        private string activeDevice;
        private int lastSamplePos;
        private float sendTimer;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void OnEnable() => StartRecording();
        private void OnDisable() => StopRecording();

        public void StartRecording()
        {
            StopRecording();

            if (Microphone.devices == null || Microphone.devices.Length == 0)
            {
                Debug.LogWarning("CustomVoiceRecorder: No microphone detected.");
                return;
            }

            activeDevice = string.IsNullOrEmpty(MicrophoneDevice) ? Microphone.devices[0] : MicrophoneDevice;
            int bufferSec = Mathf.Clamp(RingBufferSeconds, 1, 10);
            int rate = Mathf.Clamp(SampleRate, 8000, 48000);

            micClip = Microphone.Start(activeDevice, true, bufferSec, rate);
            lastSamplePos = 0;
            sendTimer = 0f;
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
            if (mgr == null || !mgr.IsInRoom || mgr.Transport == null || !mgr.Transport.IsConnected) return;

            sendTimer += Time.unscaledDeltaTime;
            if (sendTimer < SendInterval) return;
            sendTimer = 0f;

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
                Debug.LogWarning("CustomVoiceRecorder GetData skipped: " + ex.Message);
                lastSamplePos = currentPos;
                return;
            }

            lastSamplePos = currentPos;

            // Noise gate check
            float peak = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float abs = Mathf.Abs(samples[i]);
                if (abs > peak) peak = abs;
            }
            if (peak < VoiceActivationThreshold) return;

            byte[] pcm = new byte[samples.Length * 2];
            for (int i = 0; i < samples.Length; i++)
            {
                short s = (short)(Mathf.Clamp(samples[i], -1f, 1f) * short.MaxValue);
                pcm[i * 2] = (byte)(s & 0xFF);
                pcm[i * 2 + 1] = (byte)((s >> 8) & 0xFF);
            }

            mgr.Transport.Send(new PeerRoomTransport.Packet
            {
                type = "audio",
                id = mgr.Transport.LocalId,
                sampleRate = micClip.frequency,
                audioData = Convert.ToBase64String(pcm)
            });
        }
    }
}