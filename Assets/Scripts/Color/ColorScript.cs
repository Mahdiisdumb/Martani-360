using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Photon.VR;
namespace ColorScript
{
    public class ColorScript : MonoBehaviour
    {
        public float Red;
        public float Blue;
        public float Green;
        float TrueRed;
        float TrueBlue;
        float TrueGreen;
        void Update()
        {
            TrueRed = Red / 10f;
            TrueBlue = Blue / 10f;
            TrueGreen = Green / 10f;
            Color myColour = new Color(TrueRed, TrueGreen, TrueBlue);
            PhotonVRManager.SetColour(myColour);
        }
    }
}
//vibecode check passed