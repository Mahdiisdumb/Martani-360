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
    private float[] nativeBuffer = Array.Empty<float>();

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

#if !UNITY_WEBGL || UNITY_EDITOR
        CreateDriverClip();
#endif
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

#if UNITY_WEBGL && !UNITY_EDITOR
                int webSampleRate = VGMWebGLAudio.Init((int)sampleRate);
                if (webSampleRate > 0)
                    sampleRate = (uint)webSampleRate;
#endif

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

#if UNITY_WEBGL && !UNITY_EDITOR
                if (VGMWebGLAudio.Start(player, volume * gain) == 0)
                {
                    Debug.LogError("VGM Web Audio bridge could not start.");
                    playing = false;
                    initialized = false;
                    DestroyPlayer();
                    return;
                }
#endif
            }
            catch (Exception e)
            {
                Debug.LogError("VGM initialization failed. Check that the VGMPlayUnity native plugin was built for this platform and CPU architecture. " + e);
                DestroyPlayer();
                return;
            }
        }

#if !UNITY_WEBGL || UNITY_EDITOR
        audioSource.volume = volume;
        audioSource.clip = driverClip;
        audioSource.loop = true;
        audioSource.Play();
#endif

        Debug.Log("Playing VGM: " + vgmFile.name);
    }

    public void Stop()
    {
        audioSource?.Stop();

        lock (playerLock)
        {
            playing = false;
            initialized = false;

#if UNITY_WEBGL && !UNITY_EDITOR
            VGMWebGLAudio.Stop();
#endif

            if (player != IntPtr.Zero)
            {
                VGMNative.VGM_Stop(player);
                DestroyPlayer();
            }
        }

        if (audioSource != null)
            audioSource.clip = null;
    }

#if !UNITY_WEBGL || UNITY_EDITOR
    private void OnAudioFilterRead(float[] data, int channels)
    {
        if (channels <= 0)
        {
            Array.Clear(data, 0, data.Length);
            return;
        }

        lock (playerLock)
        {
            if (!initialized || !playing || player == IntPtr.Zero)
            {
                Array.Clear(data, 0, data.Length);
                return;
            }

            int frames = data.Length / channels;
            if (frames <= 0)
                return;

            // libvgm always renders stereo. Reuse a temporary stereo buffer
            // when Unity's output layout is mono or multichannel.
            float[] stereo = data;
            if (channels != 2)
            {
                int requiredSamples = frames * 2;
                if (nativeBuffer.Length < requiredSamples)
                    nativeBuffer = new float[requiredSamples];

                stereo = nativeBuffer;
            }

            uint rendered = VGMNative.VGM_Render(
                player,
                stereo,
                (uint)frames
            );

            int renderedFrames = Math.Min((int)rendered, frames);

            if (channels == 2)
            {
                int renderedSamples = renderedFrames * 2;

                for (int i = 0; i < renderedSamples; i++)
                    data[i] = Mathf.Clamp(data[i] * gain, -1f, 1f);

                if (renderedSamples < data.Length)
                    Array.Clear(data, renderedSamples, data.Length - renderedSamples);

                return;
            }

            int outputIndex = 0;
            for (int frame = 0; frame < frames; frame++)
            {
                float left = 0f;
                float right = 0f;

                if (frame < renderedFrames)
                {
                    left = stereo[frame * 2] * gain;
                    right = stereo[frame * 2 + 1] * gain;
                }

                if (channels == 1)
                {
                    data[outputIndex++] = Mathf.Clamp((left + right) * 0.5f, -1f, 1f);
                }
                else
                {
                    data[outputIndex++] = Mathf.Clamp(left, -1f, 1f);
                    data[outputIndex++] = Mathf.Clamp(right, -1f, 1f);

                    // Leave center, LFE, and surround channels silent.
                    for (int channel = 2; channel < channels; channel++)
                        data[outputIndex++] = 0f;
                }
            }
        }
    }

#endif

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
#if UNITY_WEBGL && !UNITY_EDITOR
            VGMWebGLAudio.Stop();
#endif
            DestroyPlayer();
        }

        if (driverClip != null)
        {
            Destroy(driverClip);
            driverClip = null;
        }
    }
}