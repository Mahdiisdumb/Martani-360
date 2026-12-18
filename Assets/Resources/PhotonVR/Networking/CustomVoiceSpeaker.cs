using System;
using System.Collections.Generic;
using UnityEngine;
using Photon.VR.Player;

namespace Photon.VR.Networking
{
    [RequireComponent(typeof(AudioSource))]
    public class CustomVoiceSpeaker : MonoBehaviour
    {
        public int SampleRate = 16000;
        public int BufferSeconds = 2;

        private AudioSource audioSource;
        private AudioClip streamClip;
        private PhotonVRPlayer ownerPlayer;
        private readonly Queue<float> sampleQueue = new Queue<float>();
        private int streamSampleRate;
        private int writePosition;

        private void Awake()
        {
            audioSource = GetComponent<AudioSource>();
            ownerPlayer = GetComponentInParent<PhotonVRPlayer>();

            audioSource.loop = true;
            audioSource.playOnAwake = false;

            streamSampleRate = Mathf.Clamp(SampleRate, 8000, 48000);
            CreateStreamClip(streamSampleRate);
        }

        private void Start()
        {
            if (ownerPlayer != null && ownerPlayer.IsLocal)
            {
                // Do not play our own voice back through our local avatar speaker
                audioSource.Stop();
                enabled = false;
                return;
            }

            audioSource.Play();
        }

        public void EnqueueBase64Pcm(string base64Data, int incomingRate)
        {
            if (string.IsNullOrEmpty(base64Data)) return;
            if (incomingRate >= 8000 && incomingRate <= 48000 && incomingRate != streamSampleRate)
            {
                lock (sampleQueue) sampleQueue.Clear();
                streamSampleRate = incomingRate;
                CreateStreamClip(streamSampleRate);
                if (isActiveAndEnabled && audioSource != null) audioSource.Play();
            }

            byte[] pcmBytes;
            try
            {
                pcmBytes = Convert.FromBase64String(base64Data);
            }
            catch
            {
                return;
            }

            int count = pcmBytes.Length / 2;
            lock (sampleQueue)
            {
                for (int i = 0; i < count; i++)
                {
                    short sample16 = (short)(pcmBytes[i * 2] | (pcmBytes[i * 2 + 1] << 8));
                    sampleQueue.Enqueue(sample16 / 32768f);
                }
            }
        }

        private void Update()
        {
            if (streamClip == null) return;

            float[] chunk;
            lock (sampleQueue)
            {
                if (sampleQueue.Count == 0) return;
                int take = Mathf.Min(sampleQueue.Count, 2048);
                chunk = new float[take];
                for (int i = 0; i < take; i++)
                    chunk[i] = sampleQueue.Dequeue();
            }

            int total = streamClip.samples;
            int firstPart = Mathf.Min(chunk.Length, total - writePosition);
            if (firstPart == chunk.Length)
            {
                streamClip.SetData(chunk, writePosition);
            }
            else
            {
                float[] first = new float[firstPart];
                Array.Copy(chunk, first, firstPart);
                streamClip.SetData(first, writePosition);

                int remainder = chunk.Length - firstPart;
                float[] wrap = new float[remainder];
                Array.Copy(chunk, firstPart, wrap, 0, remainder);
                streamClip.SetData(wrap, 0);
            }

            writePosition = (writePosition + chunk.Length) % total;
        }

        private void CreateStreamClip(int sampleRate)
        {
            if (audioSource != null) audioSource.Stop();
            int seconds = Mathf.Max(1, BufferSeconds);
            streamClip = AudioClip.Create("CustomVoiceStream", sampleRate * seconds, 1, sampleRate, false);
            if (audioSource != null) audioSource.clip = streamClip;
            writePosition = 0;
        }
    }
}