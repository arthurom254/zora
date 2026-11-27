using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Slingtone
{
    public class HistoryPanelController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private RectTransform panelContainer;
        [SerializeField] private HorizontalLayoutGroup layoutGroup;
        [SerializeField] private GameObject historyButtonPrefab;

        [Header("List Settings")]
        [SerializeField] private int maxHistoryItems = 10;

        [Header("Animation Settings")]
        [SerializeField] private float moveDuration = 0.30f;
        [SerializeField] private float scaleDuration = 0.30f;
        [SerializeField] private LeanTweenType moveEase = LeanTweenType.easeOutQuad;
        [SerializeField] private LeanTweenType scaleEase = LeanTweenType.easeOutBack;

        [Header("Value -> Color Thresholds")]
        [SerializeField] private Color colorLow = Color.gray;
        [SerializeField] private Color colorGreen = new Color(0.15f, 0.75f, 0.20f);
        [SerializeField] private Color colorBlue = new Color(0.15f, 0.45f, 0.95f);
        [SerializeField] private Color colorPurple = new Color(0.60f, 0.10f, 0.85f);
        [SerializeField] private Color colorRed = Color.red;
        Multiplier _multiplierNum;
        private readonly List<RectTransform> historyButtons = new List<RectTransform>();

        AviatorWebSocketClient _aviatorWebSocketClient;

        private void Update()
        {
            CheckNumberKeyInput();
        }

        void Start()
        {
            _aviatorWebSocketClient = MonoSingleton<AviatorWebSocketClient>.instance;
            _multiplierNum = MonoSingleton<Multiplier>.instance;
            if (_aviatorWebSocketClient != null)
            {
                _aviatorWebSocketClient.HistoryReceived += HistoryReceived;
                _aviatorWebSocketClient.GameStateReceived += GameStateReceived;
                _multiplierNum.NewHistoryOdd += AddHistoryEntry;
            }
        }
        private void CheckNumberKeyInput()
        {
            for (int i = 0; i <= 2; i++)
            {
                KeyCode key = KeyCode.Alpha0 + i;
                if (Input.GetKeyDown(key))
                {
                    int pressedNumber = (i == 0) ? 10 : i;
                    float randomValue = Random.Range(pressedNumber, 20f);
                    AddHistoryEntry(randomValue);
                    break;
                }
            }
        }


        public void AddHistoryEntry(float value)
        {
            if (value < 1) return;
            Canvas.ForceUpdateCanvases();

            Dictionary<RectTransform, Vector2> oldPositions = new Dictionary<RectTransform, Vector2>();
            foreach (RectTransform rt in historyButtons)
            {
                if (rt != null)
                    oldPositions[rt] = rt.anchoredPosition;
            }

            GameObject newButtonObj = Instantiate(historyButtonPrefab, panelContainer);
            RectTransform newButtonRect = newButtonObj.GetComponent<RectTransform>();
            newButtonObj.transform.SetAsFirstSibling();

            SetButtonVisuals(newButtonObj, value);

            historyButtons.Insert(0, newButtonRect);

            while (historyButtons.Count > maxHistoryItems)
            {
                int lastIndex = historyButtons.Count - 1;
                RectTransform oldest = historyButtons[lastIndex];
                historyButtons.RemoveAt(lastIndex);
                if (oldest != null)
                    Destroy(oldest.gameObject);
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(panelContainer);

            Dictionary<RectTransform, Vector2> newPositions = new Dictionary<RectTransform, Vector2>();
            foreach (RectTransform rt in historyButtons)
            {
                if (rt != null)
                    newPositions[rt] = rt.anchoredPosition;
            }

            if (layoutGroup != null)
                layoutGroup.enabled = false;

            int tweensRemaining = 0;

            foreach (RectTransform rt in historyButtons)
            {
                if (rt == null || rt == newButtonRect) continue;
                if (!oldPositions.TryGetValue(rt, out Vector2 oldPos)) continue;
                if (!newPositions.TryGetValue(rt, out Vector2 newPos)) continue;

                rt.anchoredPosition = oldPos;

                tweensRemaining++;
                LeanTween.move(rt, newPos, moveDuration)
                    .setEase(moveEase)
                    .setOnComplete(() =>
                    {
                        tweensRemaining--;
                        if (tweensRemaining <= 0 && layoutGroup != null)
                            layoutGroup.enabled = true;
                    });
            }

            newButtonRect.localScale = Vector3.zero;
            tweensRemaining++;
            LeanTween.scale(newButtonRect, Vector3.one, scaleDuration)
                .setEase(scaleEase)
                .setOnComplete(() =>
                {
                    tweensRemaining--;
                    if (tweensRemaining <= 0 && layoutGroup != null)
                        layoutGroup.enabled = true;
                });

            if (tweensRemaining <= 0 && layoutGroup != null)
                layoutGroup.enabled = true;
        }

        private void SetButtonVisuals(GameObject buttonObj, float value)
        {
            Image background = buttonObj.GetComponent<Image>();
            if (background != null)
                background.color = GetColorForValue(value);

            TMP_Text label = buttonObj.GetComponentInChildren<TMP_Text>();
            if (label != null)
                label.text = value.ToString("0.00") + "x";
        }

        private Color GetColorForValue(float value)
        {
            if (value < 2f) return colorPurple;
            if (value < 5f) return colorGreen;
            if (value < 8f) return colorBlue;
            // if (value < 13f) return ;
            return colorRed;
        }


        private void HistoryReceived(List<float> values)
        {
            if (historyButtons.Count > 0) return;

            foreach (RectTransform rt in historyButtons)
            {
                if (rt != null) Destroy(rt.gameObject);
            }
            historyButtons.Clear();

            List<float> valuesToShow = new List<float>(values);
            while (valuesToShow.Count < maxHistoryItems)
            {
                valuesToShow.Add(1f);
            }

            if (valuesToShow.Count > maxHistoryItems)
            {
                valuesToShow.RemoveRange(maxHistoryItems, valuesToShow.Count - maxHistoryItems);
            }

            foreach (float value in valuesToShow)
            {
                GameObject buttonObj = Instantiate(historyButtonPrefab, panelContainer);
                RectTransform buttonRect = buttonObj.GetComponent<RectTransform>();
                SetButtonVisuals(buttonObj, value);
                historyButtons.Add(buttonRect);
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(panelContainer);
        }

        private void GameStateReceived(GameStatusEnum gameStatusEnum)
        {
            // switch (gameStatusEnum)
            // {
            //     case GameStatusEnum.Crash:
            //         AddHistoryEntry(float.TryParse(GameConfig.CurrentMultiplier, out float number) ? number : 0f);
            //         break;

            // }
        }

        void OnDestroy()
        {
            if (_aviatorWebSocketClient != null)
            {
                _aviatorWebSocketClient.HistoryReceived -= HistoryReceived;
                _aviatorWebSocketClient.GameStateReceived -= GameStateReceived;
                _multiplierNum.NewHistoryOdd -= AddHistoryEntry;
            }
        }


    }
}
