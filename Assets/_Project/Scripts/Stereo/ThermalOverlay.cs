using System.Globalization;
using CardboardXR.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CardboardXR.Stereo
{
    // A small chip in the screen's bottom left corner with the phone's thermal state (DeviceState) and,
    // on Android, the battery's temperature, so heating shows while the app runs rather than only in
    // the [Thermal] log. Its dot goes from green to yellow, orange and red with the state's severity.
    // Drawn on the phone's screen like the settings button in the opposite corner (ViewerSetupController),
    // under that one's menus and pages, and never takes a tap. Only where DeviceState is supported.
    public class ThermalOverlay : MonoBehaviour
    {
        const float k_RefreshSeconds = 2f;
        // Reference pixels per dp, as ViewerSetupController lays out its corner button.
        const float k_DpOnScreen = 2.6f;
        const float k_MarginDp = 12f;
        static readonly Vector2 k_ChipDp = new(148f, 28f);

        static readonly Color[] k_SeverityColors =
        {
            new(0.49f, 0.84f, 0.55f), // none / nominal
            new(0.96f, 0.84f, 0.43f), // light / fair
            new(1f, 0.72f, 0.42f),    // moderate / serious
            M3Theme.Error,            // severe and above / critical
        };

        Image m_Dot;
        TMP_Text m_Label;
        float m_NextRefresh;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (!DeviceState.Supported)
                return;
            var holder = new GameObject("Thermal Overlay");
            DontDestroyOnLoad(holder);
            holder.AddComponent<ThermalOverlay>();
        }

        void Awake() => BuildUi();

        void Update()
        {
            if (Time.unscaledTime < m_NextRefresh)
                return;
            m_NextRefresh = Time.unscaledTime + k_RefreshSeconds;
            Refresh();
        }

        void Refresh()
        {
            var severity = Mathf.Clamp(DeviceState.ThermalSeverity, 0, k_SeverityColors.Length - 1);
            var celsius = DeviceState.BatteryCelsius;
            var state = DeviceState.ThermalState;
            m_Label.text = float.IsNaN(celsius)
                ? state
                : $"{state} · {celsius.ToString("F1", CultureInfo.InvariantCulture)} °C";
            m_Dot.color = k_SeverityColors[severity];
        }

        void BuildUi()
        {
            var canvasObject = new GameObject("Thermal Overlay UI", typeof(Canvas), typeof(CanvasScaler));
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // Below ViewerSetupController's UI (100), so its menus and full-screen pages cover the chip.
            canvas.sortingOrder = 99;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;

            var frame = new GameObject("Corner", typeof(RectTransform));
            frame.transform.SetParent(canvasObject.transform, false);
            var rect = (RectTransform)frame.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.sizeDelta = k_ChipDp;
            rect.localScale = Vector3.one * k_DpOnScreen;
            rect.anchoredPosition = new Vector2(k_MarginDp, k_MarginDp) * k_DpOnScreen;

            var surfaceColor = M3Theme.SurfaceContainer;
            surfaceColor.a = 0.8f;
            var chip = M3.Surface("Chip", rect, Vector2.zero, k_ChipDp, surfaceColor, M3Theme.k_ShapeSmall);
            var dotSize = 10f;
            m_Dot = M3.Surface("Dot", chip.rectTransform, new Vector2(-k_ChipDp.x / 2f + 14f, 0f), new Vector2(dotSize, dotSize),
                k_SeverityColors[0], dotSize / 2f);
            m_Label = M3.Text("Label", chip.rectTransform, "", M3Theme.Type.BodyMedium, new Vector2(10f, 0f),
                new Vector2(k_ChipDp.x - 36f, k_ChipDp.y), M3Theme.OnSurfaceVariant, TextAlignmentOptions.Left);
            m_Label.textWrappingMode = TextWrappingModes.NoWrap;
            Refresh();
        }
    }
}
