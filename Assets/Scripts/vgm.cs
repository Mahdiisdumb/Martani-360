using System;
using System.Runtime.InteropServices;

public static class VGMNative
{
#if (UNITY_IOS || UNITY_WEBGL) && !UNITY_EDITOR
    // iOS and WebGL static plugins are linked into the application executable.
    private const string DLL = "__Internal";
#else
    // Windows: VGMPlayUnity.dll
    // Android/Linux: libVGMPlayUnity.so
    // macOS: libVGMPlayUnity.dylib
    private const string DLL = "VGMPlayUnity";
#endif

    public enum Result
    {
        OK = 0,
        InvalidArgument = -1,
        Memory = -2,
        Loader = -3,
        InvalidFile = -4,
        NotLoaded = -5,
        NotPlaying = -6,
        Internal = -7
    }

    public const uint PLAYSTATE_PLAY = 0x01;
    public const uint PLAYSTATE_END = 0x02;
    public const uint PLAYSTATE_PAUSE = 0x04;
    public const uint PLAYSTATE_SEEK = 0x08;

    [DllImport(DLL, CallingConvention = CallingConvention.Cdecl, EntryPoint = "VGM_Create")]
    public static extern IntPtr VGM_Create(uint sampleRate);

    [DllImport(DLL, CallingConvention = CallingConvention.Cdecl, EntryPoint = "VGM_Destroy")]
    public static extern void VGM_Destroy(IntPtr handle);

    [DllImport(DLL, CallingConvention = CallingConvention.Cdecl, EntryPoint = "VGM_Load")]
    public static extern Result VGM_Load(IntPtr handle, byte[] data, uint size);

    [DllImport(DLL, CallingConvention = CallingConvention.Cdecl, EntryPoint = "VGM_Play")]
    public static extern Result VGM_Play(IntPtr handle);

    [DllImport(DLL, CallingConvention = CallingConvention.Cdecl, EntryPoint = "VGM_Stop")]
    public static extern Result VGM_Stop(IntPtr handle);

    [DllImport(DLL, CallingConvention = CallingConvention.Cdecl, EntryPoint = "VGM_Render")]
    public static extern uint VGM_Render(IntPtr handle, [Out] float[] output, uint frameCount);

    [DllImport(DLL, CallingConvention = CallingConvention.Cdecl, EntryPoint = "VGM_SeekSamples")]
    public static extern Result VGM_SeekSamples(IntPtr handle, uint samplePosition);

    [DllImport(DLL, CallingConvention = CallingConvention.Cdecl, EntryPoint = "VGM_GetState")]
    public static extern uint VGM_GetState(IntPtr handle);

    [DllImport(DLL, CallingConvention = CallingConvention.Cdecl, EntryPoint = "VGM_GetSampleRate")]
    public static extern uint VGM_GetSampleRate(IntPtr handle);

    [DllImport(DLL, CallingConvention = CallingConvention.Cdecl, EntryPoint = "VGM_GetPositionSamples")]
    public static extern uint VGM_GetPositionSamples(IntPtr handle);
}