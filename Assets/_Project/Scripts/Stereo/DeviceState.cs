using System.Runtime.InteropServices;
using UnityEngine;

namespace CardboardXR.Stereo
{
    // What the platform says about the device: its thermal state and the screen's maximum frame rate.
    // On iOS from Plugins/iOS/CardboardXRDeviceState.mm: Unity's iOS player lowers the frame rate by
    // itself when the thermal state gets serious, and tells scripts nothing; on the iPhone 15 Pro the
    // frame rate once fell from 120 to exactly 30 with the main thread idle, and only Unity's console
    // showed why. On Android from PowerManager.getCurrentThermalStatus (API 29, the app's minimum) and
    // the display's supported modes, through JNI. Elsewhere, and if Android's calls fail, it reports
    // nothing. Each platform keeps its own names for the states, so the logs read as its documentation
    // does; NominalThermalState is the one that means not warm at all.
    public static class DeviceState
    {
#if UNITY_IOS && !UNITY_EDITOR
        public static bool Supported => true;
        public const string NominalThermalState = "nominal";
        public static string ThermalState => CardboardXR_ThermalState() switch
        {
            0 => "nominal",
            1 => "fair",
            2 => "serious",
            3 => "critical",
            var other => other.ToString(),
        };
        public static int ScreenMaximumFramesPerSecond => CardboardXR_ScreenMaximumFramesPerSecond();

        [DllImport("__Internal")] static extern int CardboardXR_ThermalState();
        [DllImport("__Internal")] static extern int CardboardXR_ScreenMaximumFramesPerSecond();
#elif UNITY_ANDROID && !UNITY_EDITOR
        // PowerManager.THERMAL_STATUS_NONE to THERMAL_STATUS_SHUTDOWN, 0 to 6.
        static readonly string[] k_ThermalNames = { "none", "light", "moderate", "severe", "critical", "emergency", "shutdown" };

        static bool s_Initialized;
        static AndroidJavaObject s_PowerManager;
        static int s_ScreenMaximum;

        public static bool Supported
        {
            get
            {
                Initialize();
                return s_PowerManager != null;
            }
        }

        public const string NominalThermalState = "none";

        public static string ThermalState
        {
            get
            {
                Initialize();
                if (s_PowerManager == null)
                    return "";
                try
                {
                    var status = s_PowerManager.Call<int>("getCurrentThermalStatus");
                    return status >= 0 && status < k_ThermalNames.Length ? k_ThermalNames[status] : status.ToString();
                }
                catch (AndroidJavaException e)
                {
                    return $"unknown ({e.Message.Split('\n')[0]})";
                }
            }
        }

        // The fastest refresh rate among the display's modes. Modes don't change while the app runs, so
        // it's read once. While the camera runs Android holds the display lower than this (60 Hz on a
        // Pixel 9 Pro); [Frames] logs the rate it's actually at.
        public static int ScreenMaximumFramesPerSecond
        {
            get
            {
                Initialize();
                return s_ScreenMaximum;
            }
        }

        static void Initialize()
        {
            if (s_Initialized)
                return;
            s_Initialized = true;
            try
            {
                using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                s_PowerManager = activity.Call<AndroidJavaObject>("getSystemService", "power");
                s_ScreenMaximum = ReadScreenMaximum(activity);
            }
            catch (AndroidJavaException e)
            {
                s_PowerManager?.Dispose();
                s_PowerManager = null;
                Debug.LogWarning($"[Thermal] No thermal status from Android: {e.Message.Split('\n')[0]}");
            }
        }

        static int ReadScreenMaximum(AndroidJavaObject activity)
        {
            try
            {
                using var windowManager = activity.Call<AndroidJavaObject>("getWindowManager");
                using var display = windowManager.Call<AndroidJavaObject>("getDefaultDisplay");
                var fastest = 0f;
                foreach (var mode in display.Call<AndroidJavaObject[]>("getSupportedModes"))
                {
                    using (mode)
                        fastest = Mathf.Max(fastest, mode.Call<float>("getRefreshRate"));
                }
                return Mathf.RoundToInt(fastest);
            }
            catch (AndroidJavaException)
            {
                return 0;
            }
        }
#else
        public static bool Supported => false;
        public const string NominalThermalState = "";
        public static string ThermalState => "";
        public static int ScreenMaximumFramesPerSecond => 0;
#endif
    }
}
