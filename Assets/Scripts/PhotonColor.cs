using System;
using System.Collections;
using System.Collections.Generic;
using Photon.VR.Player;
using TMPro;
using UnityEngine;
public class PhotonColor : MonoBehaviour //control C control V BITCH
{
    public KeyboardController keyboard;
    public TMP_Text outputText;
    public const string ColorCode = "RandHexVal"; //local storage constant like in html
    private string lastColor = "";// local update variable so it checks if the user name is the same and if true then return
    private void Start()
    {
        lastColor = PlayerPrefs.GetString(ColorCode, "#FFFFFF");

        if (outputText != null)
            outputText.text = lastColor;
    }
    //load it duh
    private void Update()
    {
        if (keyboard == null || outputText == null)
            return;
        //meaning an empty username is BS
        string color = keyboard.typedString;
        if (string.IsNullOrEmpty(color))
            return; // keep showing the saved colour until something is typed
        outputText.text = color;
        //redundant ig? but i think i need this
        if (color == lastColor)
            return;//return
        string html = color.Length == 6 && !color.StartsWith("#") ? "#" + color : color; // allow "FF0000"
        if (!ColorUtility.TryParseHtmlString(html, out Color/*knew that fucking color vs Color thing was a problem*/ parsedColor))
            return;
        lastColor = color;
        PlayerPrefs.SetString(ColorCode, html);
        PlayerPrefs.SetString("Colour", JsonUtility.ToJson(parsedColor));
        PlayerPrefs.Save();
    }// someone from stack overflow HELPED =D
}