
using System;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class VGMTestPlayer : MonoBehaviour
{
    [Header("VGM File")]
    public TextAsset vgmFile;

    [Header("Playback")]
    [Range(0f, 1f)]
    public float volume = 1f;

    [Tooltip("Amplifies the native VGM audio samples.")]
    [Range(1f, 200f)]
    public float gain = 3f;

    public bool playOnStart = true;

    private IntPtr player = IntPtr.Zero;
    private readonly object playerLock = new object();

    private AudioSource audioSource;
    private AudioClip driverClip;

    private bool initialized;
    private bool playing;

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();

        audioSource.playOnAwake = false;
        audioSource.loop = true;
        audioSource.volume = volume;
        audioSource.spatialBlend = 0f;
        audioSource.mute = false;

        CreateDriverClip();
    }

    private void Start()
    {
        if (playOnStart)
            Play();
    }

    private void CreateDriverClip()
    {
        int sampleRate = AudioSettings.outputSampleRate;

        driverClip = AudioClip.Create(
            "VGM Audio Driver",
            sampleRate,
            2,
            sampleRate,
            false
        );

        float[] silence = new float[sampleRate * 2];
        driverClip.SetData(silence, 0);
    }

    public void Play()
    {
        Stop();

        if (vgmFile == null)
        {
            Debug.LogError("VGM TextAsset is missing.");
            return;
        }

        byte[] data = vgmFile.bytes;

        if (data == null || data.Length < 4)
        {
            Debug.LogError("VGM file is empty or invalid.");
            return;
        }

        if (data[0] != (byte)'V' ||
            data[1] != (byte)'g' ||
            data[2] != (byte)'m' ||
            data[3] != (byte)' ')
        {
            Debug.LogError("Invalid VGM header. Expected 'Vgm '.");
            return;
        }

        lock (playerLock)
        {
            try
            {
                uint sampleRate = (uint)AudioSettings.outputSampleRate;

                player = VGMNative.VGM_Create(sampleRate);

                if (player == IntPtr.Zero)
                {
                    Debug.LogError("VGM_Create failed.");
                    return;
                }

                VGMNative.Result result = VGMNative.VGM_Load(
                    player,
                    data,
                    (uint)data.Length
                );

                if (result != VGMNative.Result.OK)
                {
                    Debug.LogError("VGM_Load failed: " + result);
                    DestroyPlayer();
                    return;
                }

                result = VGMNative.VGM_Play(player);

                if (result != VGMNative.Result.OK)
                {
                    Debug.LogError("VGM_Play failed: " + result);
                    DestroyPlayer();
                    return;
                }

                initialized = true;
                playing = true;
            }
            catch (Exception e)
            {
                Debug.LogError("VGM initialization failed: " + e);
                DestroyPlayer();
                return;
            }
        }

        audioSource.volume = volume;
        audioSource.clip = driverClip;
        audioSource.loop = true;
        audioSource.Play();

        Debug.Log("Playing VGM: " + vgmFile.name);
    }

    public void Stop()
    {
        audioSource?.Stop();

        lock (playerLock)
        {
            playing = false;
            initialized = false;

            if (player != IntPtr.Zero)
            {
                VGMNative.VGM_Stop(player);
                DestroyPlayer();
            }
        }

        if (audioSource != null)
            audioSource.clip = null;
    }

    private void OnAudioFilterRead(float[] data, int channels)
    {
        lock (playerLock)
        {
            if (!initialized || !playing || player == IntPtr.Zero)
            {
                Array.Clear(data, 0, data.Length);
                return;
            }

            if (channels != 2)
            {
                Array.Clear(data, 0, data.Length);
                return;
            }

            uint frames = (uint)(data.Length / channels);

            uint rendered = VGMNative.VGM_Render(
                player,
                data,
                frames
            );

            int renderedSamples = (int)(rendered * channels);

            if (renderedSamples < data.Length)
            {
                Array.Clear(
                    data,
                    renderedSamples,
                    data.Length - renderedSamples
                );
            }

            // Apply gain to the rendered PCM samples.
            for (int i = 0; i < renderedSamples; i++)
            {
                data[i] *= gain;

                // Prevent clipping.
                data[i] = Mathf.Clamp(data[i], -1f, 1f);
            }
        }
    }

    private void DestroyPlayer()
    {
        if (player != IntPtr.Zero)
        {
            VGMNative.VGM_Destroy(player);
            player = IntPtr.Zero;
        }
    }

    private void OnDestroy()
    {
        audioSource?.Stop();

        lock (playerLock)
        {
            playing = false;
            initialized = false;
            DestroyPlayer();
        }

        if (driverClip != null)
        {
            Destroy(driverClip);
            driverClip = null;
        }
    }
}
