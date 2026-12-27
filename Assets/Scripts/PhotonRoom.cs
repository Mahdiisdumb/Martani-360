using TMPro;
using UnityEngine;

// Only saves to PlayerPrefs. PhotonVRManager reads it, whether it starts now or later.
// A "room name" is a queue: everyone who types the same name gets matched together.
public class PhotonRoom : MonoBehaviour
{
    public KeyboardController keyboard;
    public TMP_Text outputText;
    public const string RoomKey = "RoomName";
    private string lastRoom = "";

    private void Start()
    {
        if (outputText != null)
            outputText.text = PlayerPrefs.GetString(RoomKey, "");
    }

    private void Update()
    {
        if (keyboard == null || outputText == null)
            return;

        string room = keyboard.typedString;
        if (string.IsNullOrWhiteSpace(room) || room == lastRoom)
            return;

        lastRoom = room;
        outputText.text = room;
        PlayerPrefs.SetString(RoomKey, room.Trim().ToUpperInvariant());
        PlayerPrefs.Save();
    }
}
