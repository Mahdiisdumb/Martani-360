
using System;
using System.IO;
using UnityEngine;

using AudioSynthesis;
using AudioSynthesis.Bank;
using AudioSynthesis.Midi;
using AudioSynthesis.Sequencer;
using AudioSynthesis.Synthesis;

public class UnityMidiSoundFontPlayer : MonoBehaviour
{
    private class ByteArrayResource : IResource
    {
        private readonly byte[] data;
        private readonly string fileName;

        public ByteArrayResource(byte[] data, string fileName)
        {
            this.data = data;
            this.fileName = fileName;
        }

        public bool ReadAllowed() => true;
        public bool WriteAllowed() => false;
        public bool DeleteAllowed() => false;

        public string GetName() => fileName;

        public Stream OpenResourceForRead()
        {
            return new MemoryStream(data, false);
        }

        public Stream OpenResourceForWrite()
        {
            throw new NotSupportedException();
        }

        public void DeleteResource()
        {
            throw new NotSupportedException();
        }
    }

    private Synthesizer synthesizer;
    private MidiFileSequencer sequencer;
    private AudioSource audioSource;
    private AudioClip streamClip;

    private float[] currentBuffer;
    private int bufferHead;

    private bool initialized;
    private bool midiLoaded;

    public void Initialize()
    {
        if (initialized)
            return;

        int sampleRate = Mathf.Clamp(
            AudioSettings.outputSampleRate,
            8000,
            96000
        );

        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.loop = true;

        synthesizer = new Synthesizer(
            sampleRate,
            2,
            1024,
            1
        );

        sequencer = new MidiFileSequencer(synthesizer);

        streamClip = AudioClip.Create(
            "Unity MIDI Stream",
            sampleRate,
            2,
            sampleRate,
            true,
            OnAudioRead
        );

        audioSource.clip = streamClip;

        initialized = true;
    }

    public bool LoadSoundFont(TextAsset soundFont)
    {
        Initialize();

        if (soundFont == null)
        {
            Debug.LogError("No SF2 SoundFont assigned.");
            return false;
        }

        try
        {
            Stop();

            ByteArrayResource resource = new ByteArrayResource(
                soundFont.bytes,
                soundFont.name + ".sf2"
            );

            PatchBank bank = new PatchBank(resource);

            synthesizer.LoadBank(bank);

            Debug.Log("Loaded SF2: " + soundFont.name);
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError("SF2 loading failed: " + ex);
            return false;
        }
    }

    public bool LoadMidi(TextAsset midiAsset)
    {
        Initialize();

        if (midiAsset == null)
        {
            Debug.LogError("No MIDI asset assigned.");
            return false;
        }

        try
        {
            Stop();

            ByteArrayResource resource = new ByteArrayResource(
                midiAsset.bytes,
                midiAsset.name + ".mid"
            );

            MidiFile midi = new MidiFile(resource);

            if (midi.Tracks == null || midi.Tracks.Length == 0)
            {
                Debug.LogError("MIDI contains no tracks.");
                return false;
            }

            sequencer.LoadMidi(midi);
            midiLoaded = true;

            Debug.Log("Loaded MIDI: " + midiAsset.name);
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError("MIDI loading failed: " + ex);
            midiLoaded = false;
            return false;
        }
    }

    public void Play()
    {
        Initialize();

        if (!midiLoaded)
        {
            Debug.LogError("No MIDI file loaded.");
            return;
        }

        sequencer.Play();
        audioSource.Play();
    }

    public void Stop()
    {
        if (!initialized)
            return;

        audioSource.Stop();

        sequencer.Stop();
        synthesizer.NoteOffAll(true);
        synthesizer.ResetPrograms();
        synthesizer.ResetSynthControls();

        currentBuffer = null;
        bufferHead = 0;
    }

    private void OnAudioRead(float[] data)
    {
        if (!initialized || !midiLoaded)
        {
            Array.Clear(data, 0, data.Length);
            return;
        }

        int count = 0;

        while (count < data.Length)
        {
            if (currentBuffer == null ||
                bufferHead >= currentBuffer.Length)
            {
                sequencer.FillMidiEventQueue();
                synthesizer.GetNext();

                currentBuffer = synthesizer.WorkingBuffer;
                bufferHead = 0;
            }

            int length = Mathf.Min(
                currentBuffer.Length - bufferHead,
                data.Length - count
            );

            Array.Copy(
                currentBuffer,
                bufferHead,
                data,
                count,
                length
            );

            bufferHead += length;
            count += length;
        }
    }

    private void OnDestroy()
    {
        Stop();

        if (streamClip != null)
            Destroy(streamClip);
    }
}
