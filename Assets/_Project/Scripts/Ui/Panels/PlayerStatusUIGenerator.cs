using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Slingtone
{
    /// <summary>
    /// Creates one <see cref="PlayerPanelView"/> per seat and routes game state changes to them. It also holds the shared
    /// look (fonts, colours, materials) that the inspector configures. It contains no animation logic: every panel
    /// animates itself from the Player data it is refreshed with.
    /// </summary>
    public class PlayerStatusUIGenerator : MonoSingleton<PlayerStatusUIGenerator>
    {
        [Header("Layout Settings")]
        public GameObject horizontalLayoutParent;
        public float spacingBetweenElements = 1f;

        [Header("Prefabs and Resources")]
        public GameObject playerStatusBoxPrefab;

        [Header("Font Settings")]
        public TMP_FontAsset numberFont;
        public TMP_FontAsset statusFont;
        public TMP_FontAsset labelsFont;
        public TMP_FontAsset valuesFont;

        [Header("Animation Settings")]
        public float backgroundAnimationDuration = 0.5f;
        public AnimationCurve animationCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

        [Header("Materials")]
        [Tooltip("Applied to each box's Background image. Should be an additive/soft-glow shader.")]
        public Material glowMaterial;
        [Tooltip("Applied to the header background while a player is BETTING.")]
        public Material betMaterial;
        [Tooltip("Applied to the header background when a player WINs.")]
        public Material winMaterial;
        [Tooltip("Applied to the header background when a player LOSEs.")]
        public Material loseMaterial;

        [Header("Disabled Overlay")]
        public Color disabledOverlayColor = new Color(0f, 0f, 0f, 0.65f);
        public Sprite disabledOverlaySprite;
        public Material disabledOverlayMaterial;
        public string disabledLabel = "DISABLED";
        public float disabledFadeDuration = 0.25f;

        [Header("Insufficient Balance Overlay")]
        public string insufficientLabel = "INSUFFICIENT BAL";
        public Color insufficientOverlayColor = new Color(0.6f, 0.05f, 0.05f, 0.85f);
        public Sprite insufficientOverlaySprite;
        public Material insufficientOverlayMaterial;
        public float insufficientShowDuration = 1.6f;
        public float insufficientFadeDuration = 0.25f;

        [Header("Balance Count Animation")]
        public float balanceTweenDuration = 0.6f;
        public LeanTweenType balanceTweenEase = LeanTweenType.easeOutCubic; // kept so existing scene data stays valid
        public Color balanceIncreaseColor = new Color(0.3f, 1f, 0.45f, 1f);
        public Color balanceDecreaseColor = new Color(1f, 0.4f, 0.4f, 1f);

        [Header("Responsive Settings")]
        public int maxPlayers = 8;
        [Tooltip("No longer used. Panel width is now min(max width, window width / count). Kept so existing scene data stays valid.")]
        public float minElementWidth = 180f;
        public float maxElementWidth = 320f;
        public float elementHeight = 160f;
        public float singleChildMaxWidth = 320f;

        [Header("Live bet chip")]
        [Tooltip("Colours, sprites, fonts and texts of the 'join live bet' chip. Empty = Resources/LiveBetPromptStyle, then built-in defaults.")]
        public LiveBetPromptStyle liveBetStyle;

        public Sprite backgroundImageSprite;
        public Sprite numberBackgroundImageSprite;

        /// <summary>The panel GameObjects, in creation order. Other components (e.g. the win chips) attach to these.</summary>
        public List<GameObject> playerStatusBoxes = new List<GameObject>();

        private readonly Dictionary<int, PlayerPanelView> _views = new Dictionary<int, PlayerPanelView>();

        // Layout state
        private RectTransform _canvasRect;
        private float _lastCanvasWidth = -1f;
        private int _lastCount = -1;
        private bool _layoutDirty = true;
        private bool _updatingLayout;

        // ---- Lifecycle --------------------------------------------------------------------------

        private void Awake()
        {
            SetupCanvasScaler();
            if (horizontalLayoutParent == null) horizontalLayoutParent = gameObject;
            SetupHorizontalLayout();
        }

        private void Start()
        {
            foreach (Player player in StateManager.Players)
                if (player.DeviceConnected)
                    EnsurePanel(player);
        }

        private void OnEnable()
        {
            StateManager.OnPlayerChanged += OnPlayerChanged;
            StateManager.OnPlayerCashStatusChanged += OnCashStatusChanged;
            StateManager.OnPlayerEnabled += OnPlayerEnabled;
            StateManager.OnShowInsufficient += OnShowInsufficient;
            StateManager.OnPlayLevelLimitReached += OnPlayLevelLimit;
            StateManager.OnUpdateAutoBet += OnAutoBetChanged;
            StateManager.OnLeftLongPressLoading += OnLongPressLoading;
        }

        private void OnDisable()
        {
            StateManager.OnPlayerChanged -= OnPlayerChanged;
            StateManager.OnPlayerCashStatusChanged -= OnCashStatusChanged;
            StateManager.OnPlayerEnabled -= OnPlayerEnabled;
            StateManager.OnShowInsufficient -= OnShowInsufficient;
            StateManager.OnPlayLevelLimitReached -= OnPlayLevelLimit;
            StateManager.OnUpdateAutoBet -= OnAutoBetChanged;
            StateManager.OnLeftLongPressLoading -= OnLongPressLoading;
        }

        private void Update()
        {
            // Only recompute when the window size or the number of panels actually changed.
            if (_canvasRect == null || horizontalLayoutParent == null) return;

            if (_layoutDirty
                || !Mathf.Approximately(_canvasRect.rect.width, _lastCanvasWidth)
                || CountLayoutChildren() != _lastCount)
            {
                UpdateLayoutSizing();
            }
        }

        // ---- Public API -------------------------------------------------------------------------

        public bool HasBoxForSlot(int slot) => _views.ContainsKey(slot);

        public PlayerPanelView GetView(int slot) => _views.TryGetValue(slot, out PlayerPanelView v) ? v : null;

        public void ShowTransactionAnimation(int slot, string type, float amount, string currency = "KES", float duration = 1f) =>
            GetView(slot)?.ShowTransaction(type, amount, currency, duration);

        public void ShowCashIn(int slot, float amount, string currency = "KES") => ShowTransactionAnimation(slot, "CASHIN", amount, currency, 2f);
        public void ShowCashOut(int slot, float amount, string currency = "KES") => ShowTransactionAnimation(slot, "CASHOUT", amount, currency, 2f);
        public void ShowBonus(int slot, float amount, string currency = "KES") => ShowTransactionAnimation(slot, "BONUS", amount, currency);
        public void ShowJackpot(int slot, float amount, string currency = "KES") => ShowTransactionAnimation(slot, "JACKPOT", amount, currency);
        public void ShowBet(int slot, float amount, string currency = "KES") => ShowTransactionAnimation(slot, "BET", amount, currency);
        public void ShowInsufficientBalance(int slot) => GetView(slot)?.ShowInsufficient();

        public void ClearAllBoxes()
        {
            foreach (GameObject box in playerStatusBoxes)
                if (box != null) Destroy(box);
            playerStatusBoxes.Clear();
            _views.Clear();
            _layoutDirty = true;
        }

        // ---- Shared look (read by PlayerPanelView) ----------------------------------------------

        public Color StatusColor(PlayerBetStatusEnum status)
        {
            switch (status)
            {
                case PlayerBetStatusEnum.WIN: return new Color32(34, 197, 94, 255);
                case PlayerBetStatusEnum.BETTING: return new Color32(234, 179, 8, 255);
                case PlayerBetStatusEnum.LOOSE: return new Color32(239, 68, 68, 255);
                default: return new Color32(92, 115, 221, 255);
            }
        }

        public Material StatusMaterial(PlayerBetStatusEnum status)
        {
            switch (status)
            {
                case PlayerBetStatusEnum.BETTING: return betMaterial;
                case PlayerBetStatusEnum.WIN: return winMaterial;
                case PlayerBetStatusEnum.LOOSE: return loseMaterial;
                default: return null;
            }
        }

        public Color TransactionColor(string type)
        {
            switch (type.ToUpperInvariant())
            {
                case "CASHIN": return new Color(0.2f, 0.8f, 0.3f, 1f);
                case "CASHOUT": return new Color(0.9f, 0.3f, 0.2f, 1f);
                case "BONUS": return new Color(1f, 0.8f, 0.2f, 1f);
                case "JACKPOT": return new Color(0.6f, 0.2f, 0.8f, 1f);
                default: return new Color(0.3f, 0.6f, 0.9f, 1f);
            }
        }

        public Material TransactionMaterial(string type)
        {
            switch (type.ToUpperInvariant())
            {
                case "BET": return betMaterial;
                case "WON": return winMaterial;
                case "LOSE":
                case "NO BALANCE": return loseMaterial;
                default: return null;
            }
        }

        // ---- Panel creation ---------------------------------------------------------------------

        private PlayerPanelView EnsurePanel(Player player)
        {
            if (_views.TryGetValue(player.slot, out PlayerPanelView existing)) return existing;

            if (playerStatusBoxes.Count >= maxPlayers)
            {
                Debug.LogWarning($"Maximum number of players ({maxPlayers}) reached. Not adding player {player.slot}");
                return null;
            }

            PlayerPanelView view = PlayerPanelBuilder.Build(this, player.slot, horizontalLayoutParent.transform, elementHeight);
            _views[player.slot] = view;
            playerStatusBoxes.Add(view.gameObject);

            view.Refresh(player);
            UpdateLayoutSizing();
            return view;
        }

        // ---- State events -----------------------------------------------------------------------

        private void OnPlayerEnabled(Player player) => EnsurePanel(player);

        private void OnPlayerChanged(int slot, Player player) => GetView(slot)?.Refresh(player);

        private void OnCashStatusChanged(Player player)
        {
            PlayerPanelView view = GetView(player.slot);
            if (view == null) return;

            switch (player.cashStatus)
            {
                case PlayerCashStatusEnum.BONUS: ShowBonus(player.slot, player.transaction); break;
                case PlayerCashStatusEnum.JACKPOT: ShowJackpot(player.slot, player.transaction); break;
                case PlayerCashStatusEnum.CASHIN: ShowCashIn(player.slot, player.transaction); break;
                case PlayerCashStatusEnum.CASHOUT: ShowCashOut(player.slot, player.transaction); break;
            }
        }

        private void OnShowInsufficient(Player player) => ShowInsufficientBalance(player.slot);

        private void OnPlayLevelLimit(Player player, int direction) => GetView(player.slot)?.ShowPlayLevelLimit();

        private void OnAutoBetChanged(Player player) => GetView(player.slot)?.Refresh(player);

        private void OnLongPressLoading(Player player, int state)
        {
            PlayerPanelView view = GetView(player.slot);
            if (view == null || player.autoenabled) return;

            // 1-2 yellow squares while the long press charges up, nothing at 0 or 3+
            view.SetAutoText(state > 0 && state < 3
                ? string.Concat(System.Linq.Enumerable.Repeat("<color=yellow>■</color>", state))
                : "");
        }

        // ---- Canvas / layout --------------------------------------------------------------------

        private void SetupCanvasScaler()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();

            if (canvas == null)
            {
                Debug.LogWarning("No Canvas found. Creating a new Canvas on this GameObject.");
                canvas = gameObject.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                gameObject.AddComponent<CanvasRenderer>();
                gameObject.AddComponent<GraphicRaycaster>();
            }

            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>() ?? canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            _canvasRect = canvas.GetComponent<RectTransform>();
        }

        private void SetupHorizontalLayout()
        {
            HorizontalLayoutGroup layout = horizontalLayoutParent.GetComponent<HorizontalLayoutGroup>()
                                           ?? horizontalLayoutParent.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = spacingBetweenElements;
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            layout.childForceExpandWidth = false;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.padding = new RectOffset(2, 2, 2, 2);

            if (horizontalLayoutParent.GetComponent<ContentSizeFitter>() == null)
                horizontalLayoutParent.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        private void OnRectTransformDimensionsChange() => _layoutDirty = true;

        private int CountLayoutChildren()
        {
            if (horizontalLayoutParent == null) return 0;

            int count = 0;
            foreach (Transform child in horizontalLayoutParent.transform)
                if (child.gameObject.activeSelf) count++;
            return count;
        }

        private void UpdateLayoutSizing()
        {
            if (_updatingLayout) return;
            if (horizontalLayoutParent == null || _canvasRect == null) return;

            _updatingLayout = true;
            try
            {
                int visible = 0;
                foreach (GameObject box in playerStatusBoxes)
                {
                    if (box == null) continue;
                    bool show = visible < maxPlayers;
                    if (box.activeSelf != show) box.SetActive(show);
                    if (show) visible++;
                }

                int count = Mathf.Clamp(CountLayoutChildren(), 1, maxPlayers);

                float available = _canvasRect.rect.width;
                var layout = horizontalLayoutParent.GetComponent<HorizontalLayoutGroup>();
                if (layout != null)
                {
                    available -= layout.padding.left + layout.padding.right;
                    available -= layout.spacing * (count - 1);
                }

                float cap = count == 1 ? singleChildMaxWidth : maxElementWidth;
                float width = Mathf.Max(0f, Mathf.Min(cap, available / count));

                foreach (GameObject box in playerStatusBoxes)
                {
                    if (box == null || !box.activeSelf) continue;
                    LayoutElement element = box.GetComponent<LayoutElement>() ?? box.AddComponent<LayoutElement>();
                    element.minWidth = 0f;
                    element.preferredWidth = width;
                    element.flexibleWidth = 0f;
                    element.preferredHeight = elementHeight;
                }

                _lastCanvasWidth = _canvasRect.rect.width;
                _lastCount = CountLayoutChildren();
                _layoutDirty = false;

                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)horizontalLayoutParent.transform);
            }
            finally
            {
                _updatingLayout = false;
            }
        }
    }
}