using UnityEngine;
using TMPro;

namespace Slingtone
{
    [System.Serializable]
    public class Jackpot
    {
        public string jackpotName = "jp1";

        public TextMeshProUGUI titleText;
        public TextMeshProUGUI amountText;
        public RectTransform effectTarget;

        public Color flashColor = new Color(1f, 0.85f, 0.2f);
        private Color _originalColor;
        private bool _colorCached;

        [HideInInspector] public double currentValue;

        public void Init()
        {
            if (amountText != null && !_colorCached)
            {
                _originalColor = amountText.color;
                _colorCached = true;
            }
            RefreshDisplay();
        }

        public void RefreshDisplay()
        {
            if (amountText != null)
                amountText.text = FormatAmount(currentValue);
        }

        public string FormatAmount(double value)
        {
            return value.ToString("N0");
        }

        public Color OriginalColor => _colorCached ? _originalColor : (amountText != null ? amountText.color : Color.white);
    }

    public class JackpotManager : MonoBehaviour
    {
        public static JackpotManager Instance { get; private set; }

        [Header("Jackpots")]
        public Jackpot jp1 = new Jackpot { jackpotName = "jp1" };
        public Jackpot jp2 = new Jackpot { jackpotName = "jp2" };
        public Jackpot jp3 = new Jackpot { jackpotName = "jp3" };
        public Jackpot jp4 = new Jackpot { jackpotName = "jp4" };

        public float punchDuration = 0.5f;
        public float punchScale = 1.25f;
        public float countUpDuration = 0.6f;
        public float flashDuration = 0.3f;

        private Jackpot[] _all;
        private AviatorWebSocketClient _websocketClient;

        private void Awake()
        {
            Instance = this;
            _all = new[] { jp1, jp2, jp3, jp4 };
            foreach (var jp in _all)
                jp.Init();
        }

        void Start()
        {

            _websocketClient = MonoSingleton<AviatorWebSocketClient>.instance;
            if (_websocketClient != null)
            {
                _websocketClient.JackpotConfigReceived += AddJackpot;

            }
        }

        private void SetJackpotByIndex(int index, double newValue)
        {
            switch (index)
            {
                case 1: SetJackpotValue(jp1, newValue); break;
                case 2: SetJackpotValue(jp2, newValue); break;
                case 3: SetJackpotValue(jp3, newValue); break;
                case 4: SetJackpotValue(jp4, newValue); break;
                default: Debug.LogWarning($"JackpotManager: invalid index {index}"); break;
            }
        }

        private void SetJackpotValue(Jackpot jp, double newValue)
        {
            if (jp == null) return;

            double oldValue = jp.currentValue;
            bool isIncrease = newValue >= oldValue;

            jp.currentValue = newValue;

            if (isIncrease)
            {
                PlayIncreaseEffect(jp, oldValue, newValue);
            }
            else
            {
                jp.RefreshDisplay();
            }
        }

        private void PlayIncreaseEffect(Jackpot jp, double from, double to)
        {
            if (jp.amountText != null)
            {
                LeanTween.value(jp.amountText.gameObject, (float)from, (float)to, countUpDuration)
                    .setEase(LeanTweenType.easeOutExpo)
                    .setOnUpdate((float val) =>
                    {
                        jp.amountText.text = jp.FormatAmount(val);
                    })
                    .setOnComplete(() =>
                    {
                        jp.amountText.text = jp.FormatAmount(to);
                    });
            }

            Transform target = jp.effectTarget != null ? jp.effectTarget : jp.amountText?.transform;
            if (target != null)
            {
                LeanTween.cancel(target.gameObject);
                Vector3 baseScale = Vector3.one;
                target.localScale = baseScale;

                LeanTween.scale(target.gameObject, baseScale * punchScale, punchDuration * 0.4f)
                    .setEase(LeanTweenType.easeOutBack)
                    .setOnComplete(() =>
                    {
                        LeanTween.scale(target.gameObject, baseScale, punchDuration * 0.6f)
                            .setEase(LeanTweenType.easeInOutSine);
                    });
            }

            if (jp.amountText != null)
            {
                Color original = jp.OriginalColor;
                LeanTween.value(jp.amountText.gameObject, 0f, 1f, flashDuration)
                    .setLoopPingPong(1)
                    .setOnUpdate((float t) =>
                    {
                        jp.amountText.color = Color.Lerp(original, jp.flashColor, t);
                    });
            }

            Debug.Log($"[Jackpot] {jp.jackpotName} increased: {jp.FormatAmount(from)} -> {jp.FormatAmount(to)}");
        }


        private void SetJackpotByKey(string key, double newValue)
        {
            Jackpot jp = GetJackpotByKey(key);
            if (jp == null)
            {
                Debug.LogWarning($"JackpotManager: invalid jackpot key '{key}'");
                return;
            }
            SetJackpotValue(jp, newValue);
        }

        public void AddJackpot(string key, string amount)
        {
            // Debug.Log("Jackpot" + key + amount);
            Jackpot jp = GetJackpotByKey(key);
            if (jp == null)
            {
                Debug.LogWarning($"JackpotManager: invalid jackpot key '{key}'");
                return;
            }

            if (!TryParseAmount(amount, out double parsedAmount))
            {
                Debug.LogWarning($"JackpotManager: could not parse amount '{amount}' for key '{key}'");
                return;
            }

            Debug.Log(" After perse Jackpot" + key + amount);
            SetJackpotValue(jp, parsedAmount);
        }

        private bool TryParseAmount(string raw, out double result)
        {
            result = 0;

            if (string.IsNullOrWhiteSpace(raw))
                return false;

            raw = raw.Trim();

            if (raw.StartsWith("KES.", System.StringComparison.OrdinalIgnoreCase))
                raw = raw.Substring(4);

            return double.TryParse(
                raw,
                System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture,
                out result);
        }

        private Jackpot GetJackpotByKey(string key)
        {
            switch (key?.ToLowerInvariant())
            {
                case "gold": return jp1;
                case "silver": return jp3;
                case "platinum": return jp2;
                case "bronze": return jp4;
                default: return null;
            }
        }

        void OnDestroy()
        {
            if (_websocketClient != null)
            {
                _websocketClient.JackpotConfigReceived -= AddJackpot;

            }
        }

    }
}
