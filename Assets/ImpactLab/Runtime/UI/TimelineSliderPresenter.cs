using System;
using ImpactLab.Replay;
using ImpactLab.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using SimulationMode = ImpactLab.Simulation.SimulationMode;

namespace ImpactLab.UI
{
    /// <summary>Runtime-owned unscaled replay transport shown above the Polygon17 controls row.</summary>
    [DisallowMultipleComponent]
    public sealed class TimelineSliderPresenter : MonoBehaviour
    {
        private const int UiLayer = 5;

        private ReplayController controller;
        private Slider slider;
        private TMP_Text currentTimeLabel;
        private TMP_Text durationLabel;
        private TMP_Text stateLabel;
        private TMP_Text playPauseLabel;
        private bool initialized;
        private bool dragging;

        public Slider Slider => slider;
        public TMP_Text CurrentTimeLabel => currentTimeLabel;
        public TMP_Text DurationLabel => durationLabel;
        public TMP_Text StateLabel => stateLabel;
        public bool IsDragging => dragging;

        internal bool Initialize(ReplayController replayController)
        {
            if (initialized)
            {
                return ReferenceEquals(
                    controller,
                    replayController);
            }

            controller = replayController;
            if (controller == null)
            {
                return false;
            }

            SetLayerRecursively(gameObject, UiLayer);
            BuildUi();
            initialized = true;
            return true;
        }

        private void Update()
        {
            if (!initialized || controller == null)
            {
                return;
            }

            double start =
                controller.RetainedStartTimeSeconds;
            double end = controller.LiveEndTimeSeconds;
            double duration = Math.Max(0d, end - start);
            double current = Math.Max(
                start,
                Math.Min(end, controller.CurrentTimeSeconds));
            float normalized = duration > 0d
                ? Mathf.Clamp01(
                    (float)((current - start) / duration))
                : 1f;
            if (!dragging)
            {
                slider.SetValueWithoutNotify(normalized);
            }

            currentTimeLabel.text =
                FormatTime(current - start);
            durationLabel.text =
                FormatTime(duration);
            stateLabel.text =
                FormatState(
                    controller.Mode,
                    controller.PlaybackSpeed,
                    controller.IsReturningToLive);
            playPauseLabel.text =
                controller.Mode == SimulationMode.Playback
                    ? "PAUSE"
                    : "PLAY";
        }

        internal void BeginDrag()
        {
            if (dragging || controller == null)
            {
                return;
            }

            dragging = controller.BeginScrubbing();
            if (dragging)
            {
                RequestSliderSeek(slider.value);
            }
        }

        internal void EndDrag()
        {
            if (!dragging || controller == null)
            {
                return;
            }

            RequestSliderSeek(slider.value);
            dragging = false;
            controller.EndScrubbing();
        }

        internal void SetNormalizedForTests(float normalized)
        {
            slider.value = Mathf.Clamp01(normalized);
            RequestSliderSeek(slider.value);
        }

        internal void BeginDragForTests()
        {
            BeginDrag();
        }

        internal void EndDragForTests()
        {
            EndDrag();
        }

        private void BuildUi()
        {
            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 300;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode =
                CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution =
                new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();

            GameObject panelObject = CreateUiObject(
                "Replay Timeline Panel",
                transform);
            RectTransform panel =
                panelObject.GetComponent<RectTransform>();
            panel.anchorMin = new Vector2(0.11f, 0f);
            panel.anchorMax = new Vector2(0.89f, 0f);
            panel.pivot = new Vector2(0.5f, 0f);
            panel.anchoredPosition =
                new Vector2(0f, 105f);
            panel.sizeDelta = new Vector2(0f, 132f);
            Image panelImage =
                panelObject.AddComponent<Image>();
            panelImage.color =
                new Color(0.025f, 0.035f, 0.05f, 0.93f);

            currentTimeLabel = CreateText(
                "Current Time",
                panel,
                new Vector2(18f, -15f),
                new Vector2(145f, 34f),
                TextAlignmentOptions.MidlineLeft,
                23f,
                "00:00.000");
            durationLabel = CreateText(
                "Duration",
                panel,
                new Vector2(-163f, -15f),
                new Vector2(145f, 34f),
                TextAlignmentOptions.MidlineRight,
                23f,
                "00:00.000",
                anchorRight: true);
            stateLabel = CreateText(
                "Replay State",
                panel,
                new Vector2(-320f, -15f),
                new Vector2(145f, 34f),
                TextAlignmentOptions.MidlineRight,
                19f,
                "LIVE | 1x",
                anchorRight: true);

            slider = CreateSlider(panel);
            slider.onValueChanged.AddListener(
                OnSliderValueChanged);
            var relay =
                slider.gameObject.AddComponent<
                    TimelineSliderDragRelay>();
            relay.Initialize(this);

            float buttonY = 14f;
            float buttonWidth = 92f;
            float gap = 7f;
            float x = 18f;
            CreateButton(panel, "START", x, buttonY, buttonWidth,
                controller.GoToStart);
            x += buttonWidth + gap;
            CreateButton(panel, "STEP -", x, buttonY, buttonWidth,
                controller.StepBackward);
            x += buttonWidth + gap;
            Button playPause = CreateButton(
                panel,
                "PLAY",
                x,
                buttonY,
                buttonWidth,
                TogglePlayPause);
            playPauseLabel =
                playPause.GetComponentInChildren<TMP_Text>();
            x += buttonWidth + gap;
            CreateButton(panel, "STEP +", x, buttonY, buttonWidth,
                controller.StepForward);
            x += buttonWidth + gap;
            CreateButton(panel, "END", x, buttonY, buttonWidth,
                controller.GoToEnd);
            x += buttonWidth + gap + 18f;
            CreateButton(panel, "0.25x", x, buttonY, 78f,
                () => controller.SetPlaybackSpeed(0.25d));
            x += 85f;
            CreateButton(panel, "0.5x", x, buttonY, 78f,
                () => controller.SetPlaybackSpeed(0.5d));
            x += 85f;
            CreateButton(panel, "1x", x, buttonY, 78f,
                () => controller.SetPlaybackSpeed(1d));
            x += 85f;
            CreateButton(panel, "2x", x, buttonY, 78f,
                () => controller.SetPlaybackSpeed(2d));
            CreateButton(
                panel,
                "RETURN TO LIVE",
                -18f,
                buttonY,
                178f,
                controller.ReturnToLive,
                anchorRight: true,
                accent: true);
        }

        private Slider CreateSlider(RectTransform parent)
        {
            GameObject sliderObject =
                CreateUiObject("Replay Time Slider", parent);
            RectTransform sliderRect =
                sliderObject.GetComponent<RectTransform>();
            sliderRect.anchorMin = new Vector2(0f, 1f);
            sliderRect.anchorMax = new Vector2(1f, 1f);
            sliderRect.pivot = new Vector2(0.5f, 1f);
            sliderRect.anchoredPosition =
                new Vector2(0f, -48f);
            sliderRect.sizeDelta =
                new Vector2(-360f, 26f);

            GameObject backgroundObject =
                CreateUiObject("Background", sliderRect);
            RectTransform background =
                backgroundObject.GetComponent<RectTransform>();
            SetStretch(background, 0f, 0f, 0f, 0f);
            Image backgroundImage =
                backgroundObject.AddComponent<Image>();
            backgroundImage.color =
                new Color(0.12f, 0.16f, 0.22f, 1f);

            GameObject fillAreaObject =
                CreateUiObject("Fill Area", sliderRect);
            RectTransform fillArea =
                fillAreaObject.GetComponent<RectTransform>();
            SetStretch(fillArea, 7f, 7f, 5f, 5f);
            GameObject fillObject =
                CreateUiObject("Fill", fillArea);
            RectTransform fill =
                fillObject.GetComponent<RectTransform>();
            SetStretch(fill, 0f, 0f, 0f, 0f);
            Image fillImage =
                fillObject.AddComponent<Image>();
            fillImage.color =
                new Color(0.18f, 0.72f, 1f, 1f);

            GameObject handleAreaObject =
                CreateUiObject("Handle Slide Area", sliderRect);
            RectTransform handleArea =
                handleAreaObject.GetComponent<RectTransform>();
            SetStretch(handleArea, 8f, 8f, 0f, 0f);
            GameObject handleObject =
                CreateUiObject("Handle", handleArea);
            RectTransform handle =
                handleObject.GetComponent<RectTransform>();
            handle.sizeDelta = new Vector2(22f, 34f);
            Image handleImage =
                handleObject.AddComponent<Image>();
            handleImage.color = Color.white;

            Slider created =
                sliderObject.AddComponent<Slider>();
            created.minValue = 0f;
            created.maxValue = 1f;
            created.wholeNumbers = false;
            created.direction =
                Slider.Direction.LeftToRight;
            created.fillRect = fill;
            created.handleRect = handle;
            created.targetGraphic = handleImage;
            created.navigation =
                new Navigation
                {
                    mode = Navigation.Mode.Automatic
                };
            return created;
        }

        private Button CreateButton(
            RectTransform parent,
            string label,
            float x,
            float y,
            float width,
            Func<bool> action,
            bool anchorRight = false,
            bool accent = false)
        {
            GameObject buttonObject =
                CreateUiObject(label, parent);
            RectTransform rect =
                buttonObject.GetComponent<RectTransform>();
            rect.anchorMin = anchorRight
                ? new Vector2(1f, 0f)
                : new Vector2(0f, 0f);
            rect.anchorMax = rect.anchorMin;
            rect.pivot = anchorRight
                ? new Vector2(1f, 0f)
                : new Vector2(0f, 0f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, 38f);
            Image image = buttonObject.AddComponent<Image>();
            image.color = accent
                ? new Color(0.08f, 0.55f, 0.78f, 1f)
                : new Color(0.13f, 0.19f, 0.27f, 1f);
            Button button = buttonObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(
                () => action?.Invoke());
            CreateCenteredButtonText(
                buttonObject.transform,
                label);
            return button;
        }

        private bool TogglePlayPause()
        {
            if (controller.Mode == SimulationMode.Playback)
            {
                return controller.Pause();
            }

            return controller.Play();
        }

        private void OnSliderValueChanged(float normalized)
        {
            if (dragging)
            {
                RequestSliderSeek(normalized);
            }
        }

        private void RequestSliderSeek(float normalized)
        {
            double start =
                controller.RetainedStartTimeSeconds;
            double end = controller.LiveEndTimeSeconds;
            controller.RequestSeek(
                start +
                ((end - start) *
                 Mathf.Clamp01(normalized)));
        }

        private static TMP_Text CreateText(
            string name,
            RectTransform parent,
            Vector2 anchoredPosition,
            Vector2 size,
            TextAlignmentOptions alignment,
            float fontSize,
            string initialText,
            bool anchorRight = false)
        {
            GameObject textObject =
                CreateUiObject(name, parent);
            RectTransform rect =
                textObject.GetComponent<RectTransform>();
            rect.anchorMin = anchorRight
                ? new Vector2(1f, 1f)
                : new Vector2(0f, 1f);
            rect.anchorMax = rect.anchorMin;
            rect.pivot = anchorRight
                ? new Vector2(1f, 1f)
                : new Vector2(0f, 1f);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;
            TMP_Text text =
                textObject.AddComponent<TextMeshProUGUI>();
            text.text = initialText;
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.color = new Color(0.88f, 0.94f, 1f, 1f);
            text.raycastTarget = false;
            return text;
        }

        private static void CreateCenteredButtonText(
            Transform parent,
            string label)
        {
            GameObject textObject =
                CreateUiObject("Label", parent);
            RectTransform rect =
                textObject.GetComponent<RectTransform>();
            SetStretch(rect, 4f, 4f, 2f, 2f);
            TMP_Text text =
                textObject.AddComponent<TextMeshProUGUI>();
            text.text = label;
            text.fontSize = 16f;
            text.alignment =
                TextAlignmentOptions.Center;
            text.color = Color.white;
            text.raycastTarget = false;
        }

        private static GameObject CreateUiObject(
            string name,
            Transform parent)
        {
            var value = new GameObject(
                name,
                typeof(RectTransform));
            value.layer = UiLayer;
            value.transform.SetParent(parent, false);
            return value;
        }

        private static void SetStretch(
            RectTransform rect,
            float left,
            float right,
            float bottom,
            float top)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }

        private static void SetLayerRecursively(
            GameObject root,
            int layer)
        {
            root.layer = layer;
            for (int index = 0;
                 index < root.transform.childCount;
                 index++)
            {
                SetLayerRecursively(
                    root.transform.GetChild(index).gameObject,
                    layer);
            }
        }

        private static string FormatState(
            SimulationMode mode,
            double speed,
            bool returning)
        {
            if (returning)
            {
                return "RETURNING | SYNC";
            }

            string label;
            switch (mode)
            {
                case SimulationMode.LiveRecording:
                    label = "LIVE";
                    break;
                case SimulationMode.Paused:
                    label = "PAUSED";
                    break;
                case SimulationMode.Playback:
                    label = "PLAYBACK";
                    break;
                case SimulationMode.Scrubbing:
                    label = "SCRUBBING";
                    break;
                default:
                    label = "UNKNOWN";
                    break;
            }

            return label + " | " +
                   speed.ToString("0.##") + "x";
        }

        private static string FormatTime(double seconds)
        {
            seconds = Math.Max(0d, seconds);
            int minutes = (int)Math.Floor(seconds / 60d);
            double remainder = seconds - (minutes * 60d);
            return minutes.ToString("00") + ":" +
                   remainder.ToString("00.000");
        }

        private sealed class TimelineSliderDragRelay :
            MonoBehaviour,
            IPointerDownHandler,
            IPointerUpHandler,
            IBeginDragHandler,
            IEndDragHandler
        {
            private TimelineSliderPresenter owner;

            internal void Initialize(
                TimelineSliderPresenter presenter)
            {
                owner = presenter;
            }

            public void OnPointerDown(
                PointerEventData eventData)
            {
                owner?.BeginDrag();
            }

            public void OnPointerUp(
                PointerEventData eventData)
            {
                owner?.EndDrag();
            }

            public void OnBeginDrag(
                PointerEventData eventData)
            {
                owner?.BeginDrag();
            }

            public void OnEndDrag(
                PointerEventData eventData)
            {
                owner?.EndDrag();
            }
        }
    }
}
