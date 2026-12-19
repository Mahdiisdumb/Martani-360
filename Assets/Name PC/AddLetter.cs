using System.Collections;
using System.Collections.Generic;
using UnityEngine;
public class AddLetter : MonoBehaviour
{
    public NameScript nameScript;
    public string Letter;
    public void LetterAdd()
    {
        nameScript.NameVar += Letter;
    }
}
//vibecode check passed