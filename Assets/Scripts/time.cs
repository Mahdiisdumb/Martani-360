using UnityEngine;
using System.Collections;
using TMPro;
using System;
public class timedisplay : MonoBehaviour
{
    public TextMeshPro Text;
    void Update()
    {
        Text.text = "Time: " + System.DateTime.Now.ToString("hh:mm:ss tt");
    }
}