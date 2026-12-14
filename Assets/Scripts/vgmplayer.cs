
using System.IO;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class VGMTestPlayer : MonoBehaviour
{
    public string vgmFilePath;

    private System.IntPtr player;
    private readonly object playerLock = new object();

    private void Start()
    {
        uint sampleRate = (uint)AudioSettings.outputSampleRate;

        player = VGMNative.VGM_Create(sampleRate);

        if (player == System.IntPtr.Zero)
        {
            Debug.LogError("Failed to create VGM player.");
            return;
        }

        byte[] fileData = File.ReadAllBytes(vgmFilePath);

        VGMNative.Result result = VGMNative.VGM_Load(
            player,
            fileData,
            (uint)fileData.Length
        );

        if (result != VGMNative.Result.OK)
        {
            Debug.LogError("VGM_Load failed: " + result);
            return;
        }

        result = VGMNative.VGM_Play(player);

        if (result != VGMNative.Result.OK)
        {
            Debug.LogError("VGM_Play failed: " + result);
            return;
        }

        Debug.Log("VGM playback started!");
    }

    private void OnAudioFilterRead(float[] data, int channels)
    {
        lock (playerLock)
        {
            if (player == System.IntPtr.Zero || channels != 2)
            {
                System.Array.Clear(data, 0, data.Length);
                return;
            }

            uint frames = (uint)(data.Length / 2);

            VGMNative.VGM_Render(player, data, frames);
        }
    }

    private void OnDestroy()
    {
        lock (playerLock)
        {
            if (player != System.IntPtr.Zero)
            {
                VGMNative.VGM_Destroy(player);
                player = System.IntPtr.Zero;
            }
        }
    }
}
