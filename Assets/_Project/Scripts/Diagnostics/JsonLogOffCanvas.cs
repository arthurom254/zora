using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace Slingtone
{
    /// <summary>
    /// Attach this to any GameObject and assign ONLY the 'panel' field (your
    /// existing UI Panel / black box). Everything else it needs — CanvasGroup,
    /// a masked scroll viewport, and a TMP_Text to render into — is created
    /// automatically at runtime if not already assigned.
    ///
    /// '8' toggles the panel open/closed.
    /// 'K' seeds a fake log entry, for testing without a live websocket.
    /// </summary>
    public class JsonLogOffCanvas : MonoBehaviour
    {
        [Header("Required — assign this one")]
        [Tooltip("Your existing Panel. Everything else auto-builds under it.")]
        public RectTransform panel;

        [Header("Optional — leave empty to auto-create")]
        public CanvasGroup canvasGroup;
        public TMP_Text logText;
        public ScrollRect scrollRect;

        [Header("Toggle")]
        public KeyCode toggleKey = KeyCode.Alpha8;

        [Header("Panel Style")]
        public float panelWidth = 420f;
        public float slideDuration = 0.25f;
        [Range(0f, 1f)] public float openOpacity = 0.85f;
        public int fontSize = 18;
        public Color textColor = Color.white;
        public Color backgroundColor = new Color(0f, 0f, 0f, 1f);

        [Header("Log Formatting")]
        [TextArea] public string entrySeparator = "\n\n──────────────────────────────\n\n";
        public int maxCharacters = 200000;

        private bool isOpen = false;
        private Vector2 closedPos;
        private Vector2 openPos;
        private Coroutine animCoroutine;
        private readonly StringBuilder logBuilder = new StringBuilder();

        AviatorWebSocketClient aviatorWebSocketClient;

        void Awake()
        {
            if (panel == null)
            {
                Debug.LogError("[JsonLogOffCanvas] 'panel' is not assigned. Drag your Panel into the field.");
                enabled = false;
                return;
            }

            SetupPanelAnchors();
            EnsurePanelBackground();
            EnsureCanvasGroup();
            EnsureScrollViewAndText();

            closedPos = new Vector2(panelWidth, panel.anchoredPosition.y);
            openPos = new Vector2(0f, panel.anchoredPosition.y);
            panel.anchoredPosition = closedPos;

            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;

            Debug.Log($"[JsonLogOffCanvas] Awake OK. panel={panel.name}, logText={(logText != null)}, scrollRect={(scrollRect != null)}, enabled={enabled}, activeInHierarchy={gameObject.activeInHierarchy}");
        }

        void Start()
        {
            aviatorWebSocketClient = MonoSingleton<AviatorWebSocketClient>.instance;
            if (aviatorWebSocketClient != null && GameConfig.DebugMode)
            {
                aviatorWebSocketClient.JSONReceived += HandleWebSocketMessage;
            }
        }

        void OnDisable()
        {
            if (aviatorWebSocketClient != null && GameConfig.DebugMode)
            {
                aviatorWebSocketClient.JSONReceived -= HandleWebSocketMessage;
            }
        }

        private void HandleWebSocketMessage(string json)
        {
            AddLog(json);
        }

        void Update()
        {
            if (Input.GetKeyDown(toggleKey))
            {
                Debug.Log("[JsonLogOffCanvas] Toggle key pressed.");
                Toggle();
            }

            // Debug helper: press K to inject a fake log entry.
            if (Input.GetKeyDown(KeyCode.K))
            {
                Debug.Log("[JsonLogOffCanvas] K pressed.");
                SeedExample();
            }
        }

        public void SeedExample()
        {
            Debug.Log("[JsonLogOffCanvas] SeedExample running.");
            string sample = "{\"event\":\"player_join\",\"id\":42,\"data\":{\"name\":\"Alice\",\"score\":100,\"items\":[\"sword\",\"shield\"]},\"timestamp\":\"2026-09-24T12:00:00Z\"}";
            AddLog(sample);
        }

        // ------------------------------------------------------------------
        // Auto-setup
        // ------------------------------------------------------------------

        private void SetupPanelAnchors()
        {
            panel.anchorMin = new Vector2(1f, 0f);
            panel.anchorMax = new Vector2(1f, 1f);
            panel.pivot = new Vector2(1f, 0.5f);
            panel.sizeDelta = new Vector2(panelWidth, 0f);
        }

        private void EnsurePanelBackground()
        {
            Image bg = panel.GetComponent<Image>();
            if (bg == null)
            {
                bg = panel.gameObject.AddComponent<Image>();
                bg.color = backgroundColor;
            }
        }

        private void EnsureCanvasGroup()
        {
            if (canvasGroup == null)
            {
                canvasGroup = panel.GetComponent<CanvasGroup>();
                if (canvasGroup == null)
                    canvasGroup = panel.gameObject.AddComponent<CanvasGroup>();
            }
        }

        private void EnsureScrollViewAndText()
        {
            if (scrollRect != null && logText != null) return;

            // Viewport: clips the text to the panel's bounds, with padding.
            GameObject viewportGO = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(Mask));
            viewportGO.transform.SetParent(panel, false);
            RectTransform viewportRT = viewportGO.GetComponent<RectTransform>();
            viewportRT.anchorMin = Vector2.zero;
            viewportRT.anchorMax = Vector2.one;
            viewportRT.offsetMin = new Vector2(12f, 12f);
            viewportRT.offsetMax = new Vector2(-12f, -12f);

            Image viewportImage = viewportGO.GetComponent<Image>();
            viewportImage.color = new Color(1f, 1f, 1f, 0.001f); // needed for Mask, effectively invisible
            Mask mask = viewportGO.GetComponent<Mask>();
            mask.showMaskGraphic = false;

            // Text: doubles as the ScrollRect content. Grows vertically as logs arrive.
            GameObject textGO = new GameObject("LogText", typeof(RectTransform));
            textGO.transform.SetParent(viewportGO.transform, false);
            RectTransform textRT = textGO.GetComponent<RectTransform>();
            textRT.anchorMin = new Vector2(0f, 1f);
            textRT.anchorMax = new Vector2(1f, 1f);
            textRT.pivot = new Vector2(0.5f, 1f);
            textRT.anchoredPosition = Vector2.zero;

            logText = textGO.AddComponent<TextMeshProUGUI>();
            logText.fontSize = fontSize;
            logText.color = textColor;
            logText.alignment = TextAlignmentOptions.TopLeft;
            logText.enableWordWrapping = true;
            logText.richText = false; // JSON can contain '<', '>' — don't let TMP parse it as tags

            ContentSizeFitter fitter = textGO.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;

            scrollRect = panel.gameObject.AddComponent<ScrollRect>();
            scrollRect.viewport = viewportRT;
            scrollRect.content = textRT;
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.scrollSensitivity = 20f;
        }

        // ------------------------------------------------------------------
        // Open / close
        // ------------------------------------------------------------------

        public void Toggle()
        {
            isOpen = !isOpen;
            if (animCoroutine != null) StopCoroutine(animCoroutine);
            animCoroutine = StartCoroutine(AnimatePanel(isOpen));
        }

        public void Open()
        {
            if (isOpen) return;
            isOpen = true;
            if (animCoroutine != null) StopCoroutine(animCoroutine);
            animCoroutine = StartCoroutine(AnimatePanel(true));
        }

        public void Close()
        {
            if (!isOpen) return;
            isOpen = false;
            if (animCoroutine != null) StopCoroutine(animCoroutine);
            animCoroutine = StartCoroutine(AnimatePanel(false));
        }

        private IEnumerator AnimatePanel(bool open)
        {
            if (open)
            {
                canvasGroup.interactable = true;
                canvasGroup.blocksRaycasts = true;
            }

            Vector2 startPos = panel.anchoredPosition;
            Vector2 endPos = open ? openPos : closedPos;
            float startAlpha = canvasGroup.alpha;
            float endAlpha = open ? openOpacity : 0f;

            float t = 0f;
            while (t < slideDuration)
            {
                t += Time.unscaledDeltaTime;
                float lerp = Mathf.Clamp01(t / slideDuration);
                panel.anchoredPosition = Vector2.Lerp(startPos, endPos, lerp);
                canvasGroup.alpha = Mathf.Lerp(startAlpha, endAlpha, lerp);
                yield return null;
            }

            panel.anchoredPosition = endPos;
            canvasGroup.alpha = endAlpha;

            Vector3[] corners = new Vector3[4];
            panel.GetWorldCorners(corners);
            Debug.Log($"[JsonLogOffCanvas] Animation done. open={open}, anchoredPos={panel.anchoredPosition}, alpha={canvasGroup.alpha}, worldCorners=({corners[0]} to {corners[2]}), canvasParent={(panel.GetComponentInParent<Canvas>() != null ? panel.GetComponentInParent<Canvas>().name : "NONE FOUND")}, siblingIndex={panel.GetSiblingIndex()}, siblingCount={panel.parent.childCount}");

            if (!open)
            {
                canvasGroup.interactable = false;
                canvasGroup.blocksRaycasts = false;
            }
        }

        // ------------------------------------------------------------------
        // Log display
        // ------------------------------------------------------------------

        public void AddLog(string rawJson)
        {
            if (string.IsNullOrEmpty(rawJson))
            {
                Debug.LogWarning("[JsonLogOffCanvas] AddLog called with null/empty string.");
                return;
            }

            string formatted = TryPrettyPrint(rawJson);

            logBuilder.Append(formatted);
            logBuilder.Append(entrySeparator);

            if (maxCharacters > 0 && logBuilder.Length > maxCharacters)
            {
                int excess = logBuilder.Length - maxCharacters;
                logBuilder.Remove(0, excess);
            }

            logText.text = logBuilder.ToString();
            Debug.Log($"[JsonLogOffCanvas] logText updated, {logText.text.Length} chars total.");

            if (scrollRect != null)
            {
                Canvas.ForceUpdateCanvases();
                scrollRect.verticalNormalizedPosition = 0f;
            }
        }

        public void ClearLogs()
        {
            logBuilder.Clear();
            if (logText != null) logText.text = string.Empty;
        }

        private string TryPrettyPrint(string json)
        {
            try
            {
                return PrettyPrintJson(json);
            }
            catch
            {
                return json;
            }
        }

        private string PrettyPrintJson(string json)
        {
            var sb = new StringBuilder();
            int indent = 0;
            bool inQuotes = false;

            for (int i = 0; i < json.Length; i++)
            {
                char c = json[i];

                if (c == '"' && (i == 0 || json[i - 1] != '\\'))
                    inQuotes = !inQuotes;

                if (inQuotes)
                {
                    sb.Append(c);
                    continue;
                }

                switch (c)
                {
                    case '{':
                    case '[':
                        sb.Append(c).Append('\n');
                        indent++;
                        sb.Append(' ', indent * 2);
                        break;
                    case '}':
                    case ']':
                        sb.Append('\n');
                        indent--;
                        sb.Append(' ', indent * 2);
                        sb.Append(c);
                        break;
                    case ',':
                        sb.Append(c).Append('\n');
                        sb.Append(' ', indent * 2);
                        break;
                    case ':':
                        sb.Append(": ");
                        break;
                    default:
                        if (!char.IsWhiteSpace(c)) sb.Append(c);
                        break;
                }
            }

            return sb.ToString();
        }
    }
}
