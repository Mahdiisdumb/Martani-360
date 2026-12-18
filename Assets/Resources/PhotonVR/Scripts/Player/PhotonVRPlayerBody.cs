using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PhotonVRPlayerBody : MonoBehaviour
{
    public Transform Head;
    public float Offset;

    private void Update()
    {
        if (Head == null) return;
        Quaternion raw = new Quaternion(0f, Head.rotation.y, 0f, Head.rotation.w);
        float magSqr = raw.x * raw.x + raw.y * raw.y + raw.z * raw.z + raw.w * raw.w;
        transform.rotation = magSqr > 1e-6f ? raw.normalized : Quaternion.identity;
        transform.position = new Vector3(Head.position.x, Head.position.y + Offset, Head.position.z);
    }
}
