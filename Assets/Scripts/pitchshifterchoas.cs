using UnityEngine;

public class pitchshifterchoas : MonoBehaviour
{
public AudioSource audioSource;
public float[] Ranges;
    void Update()
    {
        //I want this to go up and down not random
        audioSource.pitch = Mathf.PingPong(Time.time, Ranges[1] - Ranges[0]) + Ranges[0];//pingpong
    }
}
