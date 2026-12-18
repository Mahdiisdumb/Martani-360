using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

using TMPro;

namespace Photon.VR.Player
{
    public class PhotonVRPlayerName : MonoBehaviour
    {
        [Tooltip("How high the text should be above the players head")]
        public float Offset = 0.17f;
        public Transform Head;

        private void Update()
        {
            if (Head == null) return;
            transform.position = Head.position + new Vector3(0, Offset, 0);

            if (PhotonVRManager.Manager == null || PhotonVRManager.Manager.Head == null) return;
            Vector3 direction = PhotonVRManager.Manager.Head.position - transform.position;
            if (direction.sqrMagnitude < 0.0001f) return;
            Quaternion quaternion = new Quaternion(0, Quaternion.LookRotation(direction).y, 0, Quaternion.LookRotation(direction).w);
            transform.rotation = Quaternion.Slerp(transform.rotation, quaternion, 10 * Time.deltaTime);
        }
    }

}