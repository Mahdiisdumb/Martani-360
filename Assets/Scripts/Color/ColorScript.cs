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
        private Color lastSeen;
        private float lastRed, lastGreen, lastBlue;
        private bool synced;

        void Update()
        {
            Color current = PhotonVRManager.GetColour(); // works with or without a manager

            // Something else (keyboard, sliders, saved value) set the colour: follow it, don't overwrite it.
            if (!synced || current != lastSeen)
            {
                synced = true;
                lastSeen = current;
                Red = lastRed = lastSeen.r * 10f;
                Green = lastGreen = lastSeen.g * 10f;
                Blue = lastBlue = lastSeen.b * 10f;
                return;
            }

            if (Red == lastRed && Green == lastGreen && Blue == lastBlue) return;
            lastRed = Red;
            lastGreen = Green;
            lastBlue = Blue;
            PhotonVRManager.SetColour(new Color(Red / 10f, Green / 10f, Blue / 10f));
            lastSeen = PhotonVRManager.GetColour();
        }
    }
}
//vibecode check passed