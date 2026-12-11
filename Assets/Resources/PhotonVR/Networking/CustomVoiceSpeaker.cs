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
        private int writePosition;

        private void Awake()
        {
            audioSource = GetComponent<AudioSource>();
            ownerPlayer = GetComponentInParent<PhotonVRPlayer>();

            audioSource.loop = true;
            audioSource.playOnAwake = false;

            int totalSamples = Mathf.Max(SampleRate * BufferSeconds, SampleRate);
            streamClip = AudioClip.Create("CustomVoiceStream", totalSamples, 1, SampleRate, false);
            audioSource.clip = streamClip;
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
            streamClip.SetData(chunk, writePosition);

            if (firstPart < chunk.Length)
            {
                int remainder = chunk.Length - firstPart;
                float[] wrap = new float[remainder];
                Array.Copy(chunk, firstPart, wrap, 0, remainder);
                streamClip.SetData(wrap, 0);
            }

            writePosition = (writePosition + chunk.Length) % total;
        }
    }
}