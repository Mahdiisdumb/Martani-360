using UnityEngine;
using UnityMidi;
public class playmidi : MonoBehaviour
{
    public UnityMidiSoundFontPlayer midiPlayer;
    public TextAsset midiFile;
    public TextAsset soundFont;
    public bool loop = true;
    public float restartInterval = 30f;
    private float restartTimer = 0f;
    void Awake()
    {
        midiPlayer.LoadSoundFont(soundFont);
        midiPlayer.LoadMidi(midiFile);
        midiPlayer.Play();
    }
    void Update() //it should work because its UPDATE
    {
        restartTimer += Time.deltaTime;
        if (restartTimer >= restartInterval && loop == true)
        {
            restartTimer = 0f;
            midiPlayer.Play(); // for some reason it just doesnt loop correctly.
        }
        else {
            Debug.Log("fuck you");
        }
    }
}