using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using TMPro;

public class SoundTestManager : MonoBehaviour
{
    public enum SoundType
    {
        Audio,
        MIDI,
        VGM
    }

    [Serializable]
    public class SoundEntry
    {
        public SoundType type;

        [Header("Audio")]
        public AudioClip audioClip;

        [Header("MIDI")]
        public TextAsset midiFile;

        [Header("VGM")]
        public TextAsset vgmFile;
    }

    [Header("Playlist")]
    public List<SoundEntry> sounds = new List<SoundEntry>();

    [Header("MIDI SoundFont")]
    public TextAsset soundFont;

    [Header("UI")]
    public TextMeshProUGUI label;
    public TextMeshProUGUI label2;

    [Header("MIDI Player")]
    public UnityMidiSoundFontPlayer midiPlayer;

    [DllImport("VGMPlayUnity", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr VGM_Create(uint sampleRate);

    [DllImport("VGMPlayUnity", CallingConvention = CallingConvention.Cdecl)]
    private static extern void VGM_Destroy(IntPtr handle);

    [DllImport("VGMPlayUnity", CallingConvention = CallingConvention.Cdecl)]
    private static extern int VGM_Load(IntPtr handle, byte[] data, uint size);

    [DllImport("VGMPlayUnity", CallingConvention = CallingConvention.Cdecl)]
    private static extern int VGM_Play(IntPtr handle);

    [DllImport("VGMPlayUnity", CallingConvention = CallingConvention.Cdecl)]
    private static extern int VGM_Stop(IntPtr handle);

    [DllImport("VGMPlayUnity", CallingConvention = CallingConvention.Cdecl)]
    private static extern uint VGM_Render(
        IntPtr handle,
        [Out] float[] output,
        uint frameCount
    );

    private List<string> labels = new List<string>();

    private AudioSource source;

    private IntPtr vgmHandle = IntPtr.Zero;
    private AudioClip vgmStreamClip;

    private readonly object vgmLock = new object();

    private bool vgmActive;
    private int index = 0;

    void Awake()
    {
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;

        if (midiPlayer == null)
            midiPlayer = GetComponent<UnityMidiSoundFontPlayer>();

        if (midiPlayer == null)
            midiPlayer = gameObject.AddComponent<UnityMidiSoundFontPlayer>();

        midiPlayer.Initialize();

        uint sampleRate = (uint)AudioSettings.outputSampleRate;

        vgmHandle = VGM_Create(sampleRate);

        if (vgmHandle == IntPtr.Zero)
            Debug.LogError("Failed to create VGM instance.");

        vgmStreamClip = AudioClip.Create(
            "VGM Stream",
            (int)sampleRate,
            2,
            (int)sampleRate,
            true,
            OnVGMRead
        );

        GenerateLabels();
        UpdateUI();
    }

    void GenerateLabels()
    {
        labels.Clear();

        for (int i = 0; i < sounds.Count; i++)
            labels.Add(ConvertToSoundTestLabel(i));
    }

    string ConvertToSoundTestLabel(int i)
    {
        if (i < 10)
            return "0" + i;

        if (i < 20)
            return i.ToString();

        int letterIndex = (i - 20) / 10;
        int number = (i - 20) % 10;

        char letter = (char)('A' + letterIndex);

        return letter.ToString() + number;
    }

    public void Next()
    {
        if (sounds.Count == 0)
            return;

        index = (index + 1) % sounds.Count;
        Play();
    }

    public void Prev()
    {
        if (sounds.Count == 0)
            return;

        index--;

        if (index < 0)
            index = sounds.Count - 1;

        Play();
    }

    public void Play()
    {
        if (sounds.Count == 0)
            return;

        Stop();

        SoundEntry entry = sounds[index];

        switch (entry.type)
        {
            case SoundType.Audio:
                {
                    if (entry.audioClip == null)
                    {
                        Debug.LogError("AudioClip missing at index " + index);
                        return;
                    }

                    source.clip = entry.audioClip;
                    source.loop = false;
                    source.Play();

                    Debug.Log("Playing Audio: " + entry.audioClip.name);
                    break;
                }

            case SoundType.MIDI:
                {
                    if (midiPlayer == null || soundFont == null)
                    {
                        Debug.LogError("MIDI player or SF2 SoundFont is missing.");
                        return;
                    }

                    if (entry.midiFile == null)
                    {
                        Debug.LogError("MIDI file missing at index " + index);
                        return;
                    }

                    if (!midiPlayer.LoadSoundFont(soundFont))
                        return;

                    if (!midiPlayer.LoadMidi(entry.midiFile))
                        return;

                    midiPlayer.Play();

                    Debug.Log("Playing MIDI: " + entry.midiFile.name);
                    break;
                }

            case SoundType.VGM:
                {
                    if (vgmHandle == IntPtr.Zero)
                    {
                        Debug.LogError("VGM instance is unavailable.");
                        return;
                    }

                    if (entry.vgmFile == null)
                    {
                        Debug.LogError("VGM TextAsset missing at index " + index);
                        return;
                    }

                    // Read raw binary bytes directly from the TextAsset.
                    byte[] data = entry.vgmFile.bytes;

                    if (data == null || data.Length == 0)
                    {
                        Debug.LogError("VGM file is empty: " + entry.vgmFile.name);
                        return;
                    }

                    lock (vgmLock)
                    {
                        int result = VGM_Load(
                            vgmHandle,
                            data,
                            (uint)data.Length
                        );

                        if (result != 0)
                        {
                            Debug.LogError("VGM_Load failed: " + result);
                            return;
                        }

                        result = VGM_Play(vgmHandle);

                        if (result != 0)
                        {
                            Debug.LogError("VGM_Play failed: " + result);
                            return;
                        }

                        vgmActive = true;
                    }

                    source.clip = vgmStreamClip;
                    source.loop = true;
                    source.Play();

                    Debug.Log("Playing VGM: " + entry.vgmFile.name);
                    break;
                }
        }

        UpdateUI();
    }

    private void OnVGMRead(float[] data)
    {
        lock (vgmLock)
        {
            if (!vgmActive || vgmHandle == IntPtr.Zero)
            {
                Array.Clear(data, 0, data.Length);
                return;
            }

            uint frames = (uint)(data.Length / 2);

            uint rendered = VGM_Render(
                vgmHandle,
                data,
                frames
            );

            if (rendered < frames)
            {
                int start = (int)(rendered * 2);
                Array.Clear(data, start, data.Length - start);
            }
        }
    }

    public void Stop()
    {
        if (source != null)
            source.Stop();

        if (midiPlayer != null)
            midiPlayer.Stop();

        lock (vgmLock)
        {
            vgmActive = false;

            if (vgmHandle != IntPtr.Zero)
                VGM_Stop(vgmHandle);
        }

        Debug.Log("Stopped");
    }

    public string GetCurrentLabel()
    {
        if (labels.Count == 0)
            return "--";

        return labels[index];
    }

    void UpdateUI()
    {
        if (label != null)
            label.text = GetCurrentLabel();

        if (label2 == null)
            return;

        if (sounds.Count == 0)
        {
            label2.text = "--";
            return;
        }

        SoundEntry entry = sounds[index];

        switch (entry.type)
        {
            case SoundType.Audio:
                label2.text = entry.audioClip != null
                    ? entry.audioClip.name
                    : "--";
                break;

            case SoundType.MIDI:
                label2.text = entry.midiFile != null
                    ? entry.midiFile.name
                    : "--";
                break;

            case SoundType.VGM:
                label2.text = entry.vgmFile != null
                    ? entry.vgmFile.name
                    : "--";
                break;
        }
    }

    void OnDestroy()
    {
        Stop();

        if (vgmHandle != IntPtr.Zero)
        {
            VGM_Destroy(vgmHandle);
            vgmHandle = IntPtr.Zero;
        }

        if (vgmStreamClip != null)
            Destroy(vgmStreamClip);
    }
}