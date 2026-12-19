using UnityEngine;

public class SoundTestSelection : MonoBehaviour
{
    public SoundTestManager manager;
    [Header("Cooldown")]
    public float inputCooldown = 0.3f;
    private float lastInputTime = 0f;
    //no more controllers
    /*[Header("Tags")]
    public string leftHandTag = "LeftHand";
    public string rightHandTag = "RightHand";

    [Header("Layers (optional)")]
    public LayerMask leftLayer;
    public LayerMask rightLayer;
    */

    public void Next()
    {
        if (Time.time - lastInputTime < inputCooldown)
            return;
        else
        {
            manager.Next();
            lastInputTime = Time.time;
            return;
        }
    }
    public void Previous()
    {
        if (Time.time - lastInputTime < inputCooldown)
            return;
        else
        {
            manager.Prev();
            lastInputTime = Time.time;
            return;
        }
    }
    public void stop()
    {
        if (Time.time - lastInputTime < inputCooldown)
            return;
        else
        {
            manager.Stop();
            lastInputTime = Time.time;
            return;
        }
    }
    public void Play()
    {
        if (Time.time - lastInputTime < inputCooldown)
            return;
        else
        {
            manager.Play();
            lastInputTime = Time.time;
            return;
        }
    }
}