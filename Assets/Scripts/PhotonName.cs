using System;
using System.Collections;
using System.Collections.Generic;
using Photon.VR.Player;
using TMPro;
using UnityEngine;
public class PhotonName : MonoBehaviour
{
    public KeyboardController keyboard;
    public TMP_Text outputText;
    private const string UsernameKey = "Username"; //local storage constant like in html
    private string lastUsername = "";// local update variable so it checks if the user name is the same and if true then return
    private void Start()
    {
        lastUsername = PlayerPrefs.GetString(UsernameKey, "Player");
        lastUsername = outputText.text;
    }
    //load it duh
    private void Update()
    {
        if (keyboard == null || outputText == null)
            return;
        //meaning an empty username is BS
        string username = keyboard.typedString;
        if (string.IsNullOrWhiteSpace(username))
            return; // an empty box must not wipe the saved name
        outputText.text = username;
        //redundant ig? but i think i need this
        if (username == lastUsername)
            return;//return
        lastUsername = username;//well no duh
        PlayerPrefs.SetString(UsernameKey, username);
        PlayerPrefs.Save();
    }// someone from stack overflow HELPED =D
}