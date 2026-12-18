using System;
using System.Collections.Generic;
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

    [Header("Audio Player")]
    public AudioSource source;

    [Header("MIDI Player")]
    public UnityMidiSoundFontPlayer midiPlayer;

    [Header("VGM Player")]
    public VGMTestPlayer vgmPlayer;

    private readonly List<string> labels = new List<string>();

    private int index;

    private void Awake()
    {
        if (source == null)
            source = GetComponent<AudioSource>();

        if (source == null)
            source = gameObject.AddComponent<AudioSource>();

        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.volume = 1f;
        source.mute = false;
        source.loop = false;

        if (midiPlayer == null)
            midiPlayer = GetComponent<UnityMidiSoundFontPlayer>();

        if (midiPlayer == null)
            midiPlayer = gameObject.AddComponent<UnityMidiSoundFontPlayer>();

        if (vgmPlayer == null)
            Debug.LogError("VGMTestPlayer reference is missing.");

        midiPlayer.Initialize();

        GenerateLabels();
        UpdateUI();
    }

    private void GenerateLabels()
    {
        labels.Clear();

        for (int i = 0; i < sounds.Count; i++)
            labels.Add(ConvertToSoundTestLabel(i));
    }

    private string ConvertToSoundTestLabel(int i)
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

        if (index < 0 || index >= sounds.Count)
            return;

        Stop();

        SoundEntry entry = sounds[index];

        if (entry == null)
        {
            Debug.LogError("Playlist entry is null.");
            return;
        }

        switch (entry.type)
        {
            case SoundType.Audio:
                {
                    PlayAudio(entry);
                    break;
                }

            case SoundType.MIDI:
                {
                    PlayMIDI(entry);
                    break;
                }

            case SoundType.VGM:
                {
                    PlayVGM(entry);
                    break;
                }
        }

        UpdateUI();
    }

    private void PlayAudio(SoundEntry entry)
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
    }

    private void PlayMIDI(SoundEntry entry)
    {
        if (midiPlayer == null || soundFont == null)
        {
            Debug.LogError("MIDI player or SoundFont missing.");
            return;
        }

        if (entry.midiFile == null)
        {
            Debug.LogError("MIDI file missing at index " + index);
            return;
        }

        if (!midiPlayer.LoadSoundFont(soundFont))
        {
            Debug.LogError("Failed to load SoundFont.");
            return;
        }

        if (!midiPlayer.LoadMidi(entry.midiFile))
        {
            Debug.LogError("Failed to load MIDI.");
            return;
        }

        midiPlayer.Play();

        Debug.Log("Playing MIDI: " + entry.midiFile.name);
    }

    private void PlayVGM(SoundEntry entry)
    {
        if (vgmPlayer == null)
        {
            Debug.LogError("VGMTestPlayer reference is missing.");
            return;
        }

        if (entry.vgmFile == null)
        {
            Debug.LogError("VGM TextAsset missing at index " + index);
            return;
        }

        vgmPlayer.vgmFile = entry.vgmFile;
        vgmPlayer.Play();

        Debug.Log("Playing VGM: " + entry.vgmFile.name);
    }

    public void Stop()
    {
        if (source != null)
        {
            source.Stop();
            source.clip = null;
            source.loop = false;
        }

        if (midiPlayer != null)
        {
            try
            {
                midiPlayer.Stop();
            }
            catch (Exception e)
            {
                Debug.LogWarning("MIDI Stop failed: " + e.Message);
            }
        }

        if (vgmPlayer != null)
            vgmPlayer.Stop();

        Debug.Log("Stopped.");
    }

    public string GetCurrentLabel()
    {
        if (labels.Count == 0)
            return "--";

        if (index < 0 || index >= labels.Count)
            return "--";

        return labels[index];
    }

    private void UpdateUI()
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

        if (entry == null)
        {
            label2.text = "--";
            return;
        }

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

    private void OnDestroy()
    {
        if (source != null)
            source.Stop();

        if (midiPlayer != null)
        {
            try
            {
                midiPlayer.Stop();
            }
            catch (Exception e)
            {
                Debug.LogWarning("MIDI cleanup failed: " + e.Message);
            }
        }
        //im pretty sure with the changes i made it should clean/unallocate data by itself
    }
}