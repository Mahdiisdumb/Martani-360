using UnityEngine;
using UnityMidi;
public class playmidi : MonoBehaviour
{
    public UnityMidiSoundFontPlayer midiPlayer;
    public TextAsset midiFile;
    public TextAsset soundFont;
    public float restartInterval = 30f;
    private float restartTimer = 0f;
    void Awake()
    {
        midiPlayer.LoadSoundFont(soundFont);
        midiPlayer.LoadMidi(midiFile);
        midiPlayer.Play();
    }
    void Update()
    {
        restartTimer += Time.deltaTime;

        if (restartTimer >= restartInterval)
        {
            restartTimer = 0f;
            midiPlayer.Play();
        }
    }
}