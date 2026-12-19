using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using ColorScript;
public class SetColor : MonoBehaviour
{
    public float value;
    public bool isRed;
    public bool isGreen;
    public bool isBlue;
    public ColorScript.ColorScript colors;
    public void SetColorVal()
    {
        if (isRed)
        {
            colors.Red = value;
        }
        if (isGreen)
        {
            colors.Green = value;
        }
        if (isBlue)
        {
            colors.Blue = value;
        }
    }
}
//vibecode check passed