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
    // does; NominalThermalState is the one that means not warm at all, and ThermalSeverity puts both on
    // one scale for the screen's indicator (ThermalOverlay). Android also gives the battery's
    // temperature; iOS lets apps read no temperature at all.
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
        // Nominal, fair, serious and critical are already 0 to 3.
        public static int ThermalSeverity => Mathf.Clamp(CardboardXR_ThermalState(), 0, 3);
        public static float BatteryCelsius => float.NaN;

        [DllImport("__Internal")] static extern int CardboardXR_ThermalState();
        [DllImport("__Internal")] static extern int CardboardXR_ScreenMaximumFramesPerSecond();
#elif UNITY_ANDROID && !UNITY_EDITOR
        // PowerManager.THERMAL_STATUS_NONE to THERMAL_STATUS_SHUTDOWN, 0 to 6.
        static readonly string[] k_ThermalNames = { "none", "light", "moderate", "severe", "critical", "emergency", "shutdown" };

        static bool s_Initialized;
        static AndroidJavaObject s_Activity;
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

        // None 0; light 1 (Android says the user doesn't notice it yet); moderate 2; severe and above
        // 3, where Android throttles. 0 when it can't be read.
        public static int ThermalSeverity
        {
            get
            {
                Initialize();
                if (s_PowerManager == null)
                    return 0;
                try
                {
                    return Mathf.Clamp(s_PowerManager.Call<int>("getCurrentThermalStatus"), 0, 3);
                }
                catch (AndroidJavaException)
                {
                    return 0;
                }
            }
        }

        // From the sticky ACTION_BATTERY_CHANGED broadcast, in tenths of a degree, as [Perf] reads it.
        // NaN when it can't be read.
        public static float BatteryCelsius
        {
            get
            {
                Initialize();
                if (s_Activity == null)
                    return float.NaN;
                try
                {
                    using var filter = new AndroidJavaObject("android.content.IntentFilter", "android.intent.action.BATTERY_CHANGED");
                    using var intent = s_Activity.Call<AndroidJavaObject>("registerReceiver", null, filter);
                    if (intent == null)
                        return float.NaN;
                    var tenths = intent.Call<int>("getIntExtra", "temperature", int.MinValue);
                    return tenths == int.MinValue ? float.NaN : tenths / 10f;
                }
                catch (AndroidJavaException)
                {
                    return float.NaN;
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
                s_Activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                s_PowerManager = s_Activity.Call<AndroidJavaObject>("getSystemService", "power");
                s_ScreenMaximum = ReadScreenMaximum(s_Activity);
            }
            catch (AndroidJavaException e)
            {
                s_PowerManager?.Dispose();
                s_PowerManager = null;
                s_Activity?.Dispose();
                s_Activity = null;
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
        public static int ThermalSeverity => 0;
        public static float BatteryCelsius => float.NaN;
#endif
    }
}
