using UnityEngine;

public static class DesktopSettings
{
    static int windowWidth=1280, windowHeight=720;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
    static extern bool SetWindowText(System.IntPtr hwnd,string text);
#endif
    public static void ToggleFullscreen()
    {
        if(Screen.fullScreen) Screen.SetResolution(windowWidth,windowHeight,FullScreenMode.Windowed);
        else
        {
            windowWidth=Screen.width;
            windowHeight=Screen.height;
            Screen.SetResolution(Display.main.systemWidth,Display.main.systemHeight,FullScreenMode.FullScreenWindow);
        }
    }
    public const string Tagline = "Kape ko, Kape mo, Kape Nating Lahat!";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void OnStartup()
    {
        // The 60 Hz laptop uses VSync. Cap the player if VSync is turned off.
        Application.targetFrameRate = 60;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        using(var process=System.Diagnostics.Process.GetCurrentProcess())
            SetWindowText(process.MainWindowHandle,Application.productName+" — "+Tagline);
#endif
        Debug.Log($"{Application.productName} — {Tagline} | {Screen.width}x{Screen.height}, " +
                  $"{SystemInfo.graphicsDeviceType}, VSync {QualitySettings.vSyncCount}");
    }
}
