using UnityEngine;
using TMPro;
public class VersionData : MonoBehaviour
{
    public enum Version
    {
        PreAlpha,
        α,
        β,
        γ, //Release Cannidate Test
        Au // RELEASE
    }
    //arrray needs to be made
    [Header("Versions")] //Assets\Scripts\VersionData.cs(6,6): error CS0592: Attribute 'Header' is not valid on this declaration type. It is only valid on 'property, indexer, field' declarations.
    //somthing that needs to be like a selection
   //there!
    public Version VerID;
    public TMP_Text text;
    private string verint;
    void Awake()
    {
        verint = Application.version;
        //how to set text
        text.text = "Martani-360: " + verint + "(" + VerID.ToString() + ")";
    }
}