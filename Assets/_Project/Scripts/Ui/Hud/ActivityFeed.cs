using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace Slingtone
{
    public class ActivityFeed : MonoBehaviour
    {
        private class FeedEntry
        {
            public GameObject root;
            public RectTransform rect;
            public CanvasGroup canvasGroup;
            public Image backgroundUnderlay;
            public Image background;
            public Image avatarFrame;
            public Image icon;
            public TMP_Text mainText;
            public TMP_Text playerText;
            public bool isWin;
            public Material shineInstance;
        }

        public RectTransform contentContainer;

        public float rowWidth = 250f;
        public float entryHeight = 50f;
        public float spacing = 6f;
        float lastServerOdd = 1.00f;
        public int maxEntries = 10;
        public int initialEntryCount = 6;
        AviatorWebSocketClient _aviatorWebSocketClient;

        public Sprite playIcon;
        public Sprite winIcon;
        public Sprite backgroundSprite;
        public Sprite backgroundUnderlaySprite;
        public Color backgroundUnderlayColor = Color.white;
        public float underlayPadding = 6f;
        public Sprite avatarFrameSprite;
        public Color backgroundColor = new Color(0.05f, 0.05f, 0.12f, 0.55f);
        public Color avatarFrameColor = Color.white;
        public Color playColor = new Color(0.75f, 0.55f, 1f);
        public Color winColor = new Color(0.4f, 1f, 0.5f);
        public Color playIconColor = new Color(0.65f, 0.4f, 1f);
        public Color winIconColor = new Color(0.4f, 1f, 0.5f);
        public Color playerNameColor = new Color(0.6f, 0.85f, 1f, 0.8f);
        public TMP_FontAsset font;
        public float mainFontSize = 16f;
        public float playerFontSize = 11f;

        public Material shineMaterial;
        public string shinePropertyName = "_ShinePosition";
        public Vector2 shineSweepRange = new Vector2(-1.5f, 1.5f);
        public float shineDuration = 0.6f;
    
        public bool shineOnIcon = false;

        public float moveDuration = 0.45f;
        public float spawnFadeDuration = 0.25f;
        public LeanTweenType moveEase = LeanTweenType.easeOutCubic;
        public float sequentialSpawnDuration = 1.5f;

        public string[] nameBases = { "Astronaut" };

        private readonly List<FeedEntry> entries = new List<FeedEntry>();
        private Coroutine spawnRoutine;
        private GameStatusEnum game_status;

        void Awake()
        {
            if (contentContainer == null)
                contentContainer = transform as RectTransform;
        }

        void Start()
        {
            _aviatorWebSocketClient = MonoSingleton<AviatorWebSocketClient>.instance;
            // BeginSequentialSpawn(initialEntryCount);
            if (_aviatorWebSocketClient != null)
            {
                _aviatorWebSocketClient.GameStateReceived += HandleGameStateReceived;
                _aviatorWebSocketClient.OddsReceived += OddsReceived;
                _aviatorWebSocketClient.ClearReceived += ClearReceived;
            }
        }

        void Update()
        {
        }

        void OnDisable()
        {
            if (_aviatorWebSocketClient != null)
            {
                _aviatorWebSocketClient.GameStateReceived -= HandleGameStateReceived;
                _aviatorWebSocketClient.OddsReceived -= OddsReceived;
                _aviatorWebSocketClient.ClearReceived -= ClearReceived;
            }

        }

        void ClearReceived(string gameIdClient)
        {
            ClearFeed();
        }


        private void OddsReceived(string odds)
        {

            if (Numeric.TryParse(odds, out float serverOdd))
            {
                lastServerOdd = serverOdd;
            }
        }

        private void HandleGameStateReceived(GameStatusEnum gamestatus)
        {
            game_status = gamestatus;
            switch (gamestatus)
            {
                case GameStatusEnum.Betting:
                    ClearFeed();
                    ResetFeed();
                    break;

                case GameStatusEnum.Running:
                    StartCoroutine(RandomWinCalls());
                    break;

                case GameStatusEnum.Crash:
                    break;

                case GameStatusEnum.Next:
                    break;
            }
        }

        public void GenerateEntry(bool animate)
        {
            if (contentContainer == null) return;

            FeedEntry entry = BuildRow();
            ApplyPlayVisual(entry, RandomPlayerName(), RandomAmount());
            entries.Add(entry);

            Vector2 pos = entry.rect.anchoredPosition;
            pos.y = -(entries.Count - 1) * (entryHeight + spacing);
            entry.rect.anchoredPosition = pos;

            entry.canvasGroup.alpha = 0f;
            entry.rect.localScale = Vector3.one * 0.85f;
            LeanTween.alphaCanvas(entry.canvasGroup, 1f, spawnFadeDuration);
            LeanTween.scale(entry.rect, Vector3.one, spawnFadeDuration).setEase(LeanTweenType.easeOutBack);

            TrimExcess();
            RepositionAll(animate);
        }

        private IEnumerator RandomWinCalls()
        {
            // yield return new WaitForSeconds(2);
            float endTime = Time.time + 26f;

            while (Time.time < endTime)
            {
                float delay = Random.Range(0.5f, 3f);
                yield return new WaitForSeconds(delay);
                if (Time.time >= endTime)
                    break;
                if(game_status == GameStatusEnum.Running)
                    WinRandomEntry();
            }
        }

        public void WinRandomEntry()
        {
            List<int> candidates = new List<int>();
            for (int i = 0; i < entries.Count; i++)
                if (!entries[i].isWin) candidates.Add(i);

            if (candidates.Count == 0) return;

            int pickedIndex = candidates[Random.Range(0, candidates.Count)];
            FeedEntry winner = entries[pickedIndex];

            ApplyWinVisual(winner);
            TriggerShine(winner);

            entries.RemoveAt(pickedIndex);
            entries.Insert(0, winner);

            LeanTween.cancel(winner.root);
            winner.rect.localScale = Vector3.one;
            LeanTween.scale(winner.rect, Vector3.one * 1.08f, 0.12f)
                .setEase(LeanTweenType.easeOutQuad)
                .setOnComplete(() =>
                {
                    LeanTween.scale(winner.rect, Vector3.one, 0.15f).setEase(LeanTweenType.easeInQuad);
                });

            RepositionAll(true);
        }

        public void ResetFeed()
        {
            ClearFeed();
            BeginSequentialSpawn(initialEntryCount);
        }

        private void BeginSequentialSpawn(int count)
        {
            if (spawnRoutine != null) StopCoroutine(spawnRoutine);
            spawnRoutine = StartCoroutine(SequentialSpawnCoroutine(count));
        }

        private IEnumerator SequentialSpawnCoroutine(int count)
        {
            if (count <= 0) yield break;

            float perEntryDelay = sequentialSpawnDuration / count;
            for (int i = 0; i < count; i++)
            {
                if(lastServerOdd < 1.4)
                {
                    yield return new WaitForSeconds(perEntryDelay);
                }
                GenerateEntry(true);
                if (i < count - 1)
                    yield return new WaitForSeconds(perEntryDelay);
            }

            spawnRoutine = null;
        }

        public void ClearFeed()
        {
            if (spawnRoutine != null)
            {
                StopCoroutine(spawnRoutine);
                spawnRoutine = null;
            }

            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i] == null || entries[i].root == null) continue;
                LeanTween.cancel(entries[i].root);
                Destroy(entries[i].root);
            }
            entries.Clear();
        }


        private FeedEntry BuildRow()
        {
            FeedEntry entry = new FeedEntry();

            GameObject root = new GameObject("FeedEntry", typeof(RectTransform));
            RectTransform rootRect = root.GetComponent<RectTransform>();
            rootRect.SetParent(contentContainer, false);
            rootRect.anchorMin = rootRect.anchorMax = new Vector2(0.5f, 1f);
            rootRect.pivot = new Vector2(0.5f, 1f);
            rootRect.sizeDelta = new Vector2(rowWidth, entryHeight);
            rootRect.anchoredPosition = Vector2.zero;

            CanvasGroup cg = root.AddComponent<CanvasGroup>();

            GameObject underlayGO = new GameObject("BackgroundUnderlay", typeof(RectTransform));
            RectTransform underlayRect = underlayGO.GetComponent<RectTransform>();
            underlayRect.SetParent(rootRect, false);
            underlayRect.anchorMin = underlayRect.anchorMax = new Vector2(0.5f, 0.5f);
            underlayRect.pivot = new Vector2(0.5f, 0.5f);
            underlayRect.sizeDelta = new Vector2(rowWidth + underlayPadding * 2f, entryHeight + underlayPadding * 2f);
            underlayRect.anchoredPosition = Vector2.zero;
            Image underlay = underlayGO.AddComponent<Image>();
            underlay.color = backgroundUnderlayColor;
            if (backgroundUnderlaySprite != null) underlay.sprite = backgroundUnderlaySprite;

            GameObject bgGO = new GameObject("Background", typeof(RectTransform));
            RectTransform bgRect = bgGO.GetComponent<RectTransform>();
            bgRect.SetParent(rootRect, false);
            bgRect.anchorMin = bgRect.anchorMax = new Vector2(0.5f, 0.5f);
            bgRect.pivot = new Vector2(0.5f, 0.5f);
            bgRect.sizeDelta = new Vector2(rowWidth, entryHeight);
            bgRect.anchoredPosition = Vector2.zero;
            Image bg = bgGO.AddComponent<Image>();
            bg.color = backgroundColor;
            if (backgroundSprite != null)
            {
                bg.sprite = backgroundSprite;
                bg.type = Image.Type.Sliced;
            }

            GameObject frameGO = new GameObject("AvatarFrame", typeof(RectTransform));
            RectTransform frameRect = frameGO.GetComponent<RectTransform>();
            frameRect.SetParent(rootRect, false);
            frameRect.anchorMin = frameRect.anchorMax = new Vector2(0f, 0.5f);
            frameRect.pivot = new Vector2(0f, 0.5f);
            frameRect.anchoredPosition = new Vector2(6f, 0f);
            frameRect.sizeDelta = new Vector2(32f, 32f);
            Image avatarFrame = frameGO.AddComponent<Image>();
            avatarFrame.preserveAspect = true;
            avatarFrame.color = avatarFrameColor;
            if (avatarFrameSprite != null) avatarFrame.sprite = avatarFrameSprite;

            GameObject iconGO = new GameObject("Icon", typeof(RectTransform));
            RectTransform iconRect = iconGO.GetComponent<RectTransform>();
            iconRect.SetParent(rootRect, false);
            iconRect.anchorMin = iconRect.anchorMax = new Vector2(0f, 0.5f);
            iconRect.pivot = new Vector2(0f, 0.5f);
            iconRect.anchoredPosition = new Vector2(8f, 0f);
            iconRect.sizeDelta = new Vector2(28f, 28f);
            Image icon = iconGO.AddComponent<Image>();
            icon.preserveAspect = true;

            GameObject mainGO = new GameObject("MainText", typeof(RectTransform));
            RectTransform mainRect = mainGO.GetComponent<RectTransform>();
            mainRect.SetParent(rootRect, false);
            mainRect.anchorMin = mainRect.anchorMax = new Vector2(0f, 1f);
            mainRect.pivot = new Vector2(0f, 1f);
            mainRect.sizeDelta = new Vector2(rowWidth - 52f, 22f);
            mainRect.anchoredPosition = new Vector2(44f, -6f);
            TMP_Text mainText = mainGO.AddComponent<TextMeshProUGUI>();
            mainText.fontSize = mainFontSize;
            mainText.fontStyle = FontStyles.Bold;
            mainText.alignment = TextAlignmentOptions.MidlineLeft;
            mainText.enableWordWrapping = false;
            mainText.overflowMode = TextOverflowModes.Truncate;

            GameObject playerGO = new GameObject("PlayerText", typeof(RectTransform));
            RectTransform playerRect = playerGO.GetComponent<RectTransform>();
            playerRect.SetParent(rootRect, false);
            playerRect.anchorMin = playerRect.anchorMax = new Vector2(0f, 0f);
            playerRect.pivot = new Vector2(0f, 0f);
            playerRect.sizeDelta = new Vector2(rowWidth - 52f, 16f);
            playerRect.anchoredPosition = new Vector2(44f, 6f);
            TMP_Text playerText = playerGO.AddComponent<TextMeshProUGUI>();
            playerText.fontSize = playerFontSize;
            playerText.alignment = TextAlignmentOptions.MidlineLeft;
            playerText.color = playerNameColor;
            playerText.enableWordWrapping = false;
            playerText.overflowMode = TextOverflowModes.Truncate;

            if (font != null)
            {
                mainText.font = font;
                playerText.font = font;
            }

            entry.root = root;
            entry.rect = rootRect;
            entry.canvasGroup = cg;
            entry.backgroundUnderlay = underlay;
            entry.background = bg;
            entry.avatarFrame = avatarFrame;
            entry.icon = icon;
            entry.mainText = mainText;
            entry.playerText = playerText;

            return entry;
        }


        private void ApplyPlayVisual(FeedEntry entry, string playerName, float amount)
        {
            entry.isWin = false;
            if (playIcon != null)
            {
                entry.icon.sprite = playIcon;
                entry.icon.color = playIconColor;
            }
            entry.mainText.text = $"Play  {amount:0.00}";
            entry.mainText.color = playColor;
            entry.playerText.text = playerName;
        }

        private void ApplyWinVisual(FeedEntry entry)
        {
            entry.isWin = true;
            if (winIcon != null)
            {
                entry.icon.sprite = winIcon;
                entry.icon.color = winIconColor;
            }

            string amountPart = entry.mainText.text.Contains(" ")
                ? entry.mainText.text.Substring(entry.mainText.text.LastIndexOf(' ') + 1)
                : entry.mainText.text;
            float winAmount = 0.00f;
            if (float.TryParse(amountPart, out float newAmountPart))
            {
                winAmount = newAmountPart * lastServerOdd;
            }
            entry.mainText.text = $"Win!  {winAmount:0.00}";
            entry.mainText.color = winColor;
        }

        private void TriggerShine(FeedEntry entry)
        {
            if (shineMaterial == null) return;

            Image target = shineOnIcon ? entry.icon : entry.background;
            Material matInstance = new Material(shineMaterial);
            entry.shineInstance = matInstance;
            target.material = matInstance;

            LeanTween.value(entry.root, shineSweepRange.x, shineSweepRange.y, shineDuration)
                .setOnUpdate((float v) =>
                {
                    if (matInstance != null && matInstance.HasProperty(shinePropertyName))
                        matInstance.SetFloat(shinePropertyName, v);
                })
                .setOnComplete(() =>
                {
                    if (target != null) target.material = null;
                    if (matInstance != null) Destroy(matInstance);
                });
        }


        private void TrimExcess()
        {
            while (entries.Count > maxEntries)
            {
                int lastIndex = entries.Count - 1;
                FeedEntry oldest = entries[lastIndex];
                entries.RemoveAt(lastIndex);
                if (oldest == null || oldest.root == null) continue;

                LeanTween.cancel(oldest.root);
                LeanTween.alphaCanvas(oldest.canvasGroup, 0f, spawnFadeDuration)
                    .setOnComplete(() => Destroy(oldest.root));
            }
        }

        private void RepositionAll(bool animate)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                FeedEntry entry = entries[i];
                if (entry == null || entry.rect == null) continue;

                float targetY = -i * (entryHeight + spacing);
                RectTransform rt = entry.rect;

                if (!animate)
                {
                    Vector2 p = rt.anchoredPosition;
                    p.y = targetY;
                    rt.anchoredPosition = p;
                    continue;
                }

                float startY = rt.anchoredPosition.y;
                LeanTween.value(rt.gameObject, startY, targetY, moveDuration)
                    .setEase(moveEase)
                    .setOnUpdate((float y) =>
                    {
                        Vector2 p = rt.anchoredPosition;
                        p.y = y;
                        rt.anchoredPosition = p;
                    });
            }
        }


        private string RandomPlayerName()
        {
            string baseName = nameBases[Random.Range(0, nameBases.Length)];
            int id = Random.Range(100, 999);
            int suffix = Random.Range(1, 6);
            return $"{baseName}-{id}#{suffix}";
        }

        private float RandomAmount()
        {
            float[] niceBases = { 10f, 20f, 50f, 100f, 200f };
            float[] decimals = { 0f, 0.00f};
            float b = niceBases[Random.Range(0, niceBases.Length)];
            float d = decimals[Random.Range(0, decimals.Length)];
            return b + d;
        }
    }
}
