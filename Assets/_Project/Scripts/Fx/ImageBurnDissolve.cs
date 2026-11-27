using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Slingtone
{
    [RequireComponent(typeof(RectTransform))]
    public class ImageBurnDissolve : MonoBehaviour
    {
        public Image sourceImage;
        [Range(2, 40)] public int gridColumns = 14;
        [Range(2, 40)] public int gridRows = 14;

        public float sweepDuration = 1.2f;
        public float fragmentDuration = 0.9f;

        public Color burnFlashColor = new Color(1f, 0.55f, 0.1f, 1f);
        public float burnFlashDuration = 0.15f;

        public Vector2 fallDirection = new Vector2(-1f, -1f);
        public float fallDistanceMin = 80f;
        public float fallDistanceMax = 200f;
        public float randomRotationRange = 180f;
        public float randomJitter = 15f;
        [Range(0f, 1f)] public float fragmentEndScale = 0f;

        private RectTransform _container;
        private readonly List<RawImage> _fragments = new List<RawImage>();
        private readonly List<RectTransform> _fragmentRects = new List<RectTransform>();
        private readonly List<Vector2> _fragmentOriginalPos = new List<Vector2>();
        private readonly List<float> _fragmentOrder = new List<float>(); // 0 = top-right, 1 = bottom-left
        private bool _built;
        private bool _burning;

        void Start()
        {
            BuildFragments();
        }

        void Update()
        {
        }

        void BuildFragments()
        {
            if (sourceImage == null || sourceImage.sprite == null)
            {
                Debug.LogWarning("ImageBurnDissolve: No source image/sprite assigned.");
                return;
            }

            Texture2D tex = sourceImage.sprite.texture;
            RectTransform sourceRect = sourceImage.rectTransform;

            GameObject containerGO = new GameObject("BurnFragments", typeof(RectTransform));
            _container = containerGO.GetComponent<RectTransform>();
            _container.SetParent(sourceRect.parent, false);
            _container.anchorMin = sourceRect.anchorMin;
            _container.anchorMax = sourceRect.anchorMax;
            _container.pivot = sourceRect.pivot;
            _container.anchoredPosition = sourceRect.anchoredPosition;
            _container.sizeDelta = sourceRect.sizeDelta;
            _container.localScale = sourceRect.localScale;
            _container.SetSiblingIndex(sourceRect.GetSiblingIndex());

            float width = sourceRect.rect.width;
            float height = sourceRect.rect.height;
            float cellW = width / gridColumns;
            float cellH = height / gridRows;

            Rect spriteUV = sourceImage.sprite.rect;
            float uvX = spriteUV.x / tex.width;
            float uvY = spriteUV.y / tex.height;
            float uvW = spriteUV.width / tex.width;
            float uvH = spriteUV.height / tex.height;

            int maxScore = (gridColumns - 1) + (gridRows - 1);

            for (int row = 0; row < gridRows; row++)
            {
                for (int col = 0; col < gridColumns; col++)
                {
                    GameObject fragGO = new GameObject($"frag_{col}_{row}", typeof(RectTransform), typeof(RawImage));
                    RectTransform rt = fragGO.GetComponent<RectTransform>();
                    rt.SetParent(_container, false);
                    rt.anchorMin = new Vector2(0f, 1f);
                    rt.anchorMax = new Vector2(0f, 1f);
                    rt.pivot = new Vector2(0.5f, 0.5f);
                    rt.sizeDelta = new Vector2(cellW, cellH);

                    float posX = col * cellW + cellW * 0.5f;
                    float posY = -(row * cellH + cellH * 0.5f);
                    rt.anchoredPosition = new Vector2(posX, posY);

                    RawImage ri = fragGO.GetComponent<RawImage>();
                    ri.texture = tex;
                    float u = uvX + (col / (float)gridColumns) * uvW;
                    float v = uvY + (1f - (row + 1) / (float)gridRows) * uvH;
                    float uw = uvW / gridColumns;
                    float vh = uvH / gridRows;
                    ri.uvRect = new Rect(u, v, uw, vh);
                    ri.color = Color.white;

                    _fragments.Add(ri);
                    _fragmentRects.Add(rt);
                    _fragmentOriginalPos.Add(rt.anchoredPosition);

                    int score = (gridColumns - 1 - col) + row;
                    _fragmentOrder.Add(maxScore == 0 ? 0f : score / (float)maxScore);
                }
            }

            sourceImage.color = new Color(1f, 1f, 1f, 0f);
            _built = true;
        }

        public void TriggerBurn()
        {
            if (!_built) BuildFragments();
            if (!_built) return;

            _burning = true;

            for (int i = 0; i < _fragmentRects.Count; i++)
            {
                RectTransform rt = _fragmentRects[i];
                RawImage ri = _fragments[i];
                float delay = _fragmentOrder[i] * sweepDuration;

                LeanTween.delayedCall(rt.gameObject, delay, () => IgniteFragment(rt, ri));
            }
        }

        void IgniteFragment(RectTransform rt, RawImage ri)
        {
            if (rt == null || ri == null) return;

            LeanTween.value(rt.gameObject, Color.white, burnFlashColor, burnFlashDuration)
                .setOnUpdate((Color c) => { if (ri != null) ri.color = c; })
                .setOnComplete(() =>
                {
                    if (rt == null || ri == null) return;

                    Vector2 dir = fallDirection.normalized;
                    float dist = Random.Range(fallDistanceMin, fallDistanceMax);
                    Vector2 jitter = new Vector2(
                        Random.Range(-randomJitter, randomJitter),
                        Random.Range(-randomJitter, randomJitter));
                    Vector2 target = rt.anchoredPosition + dir * dist + jitter;

                    LeanTween.move(rt, target, fragmentDuration).setEase(LeanTweenType.easeInQuad);
                    LeanTween.rotateZ(rt.gameObject, Random.Range(-randomRotationRange, randomRotationRange), fragmentDuration)
                        .setEase(LeanTweenType.easeInQuad);
                    LeanTween.scale(rt, Vector3.one * 0.6f, fragmentDuration).setEase(LeanTweenType.easeInQuad);

                    LeanTween.value(rt.gameObject, burnFlashColor, new Color(0.15f, 0.1f, 0.1f, 0f), fragmentDuration)
                        .setOnUpdate((Color c) => { if (ri != null) ri.color = c; })
                        .setEase(LeanTweenType.easeInQuad)
                        .setOnComplete(() =>
                        {
                            if (ri != null)
                            {
                                Color c = ri.color;
                                c.a = 0f;
                                ri.color = c;
                            }
                            if (rt != null) rt.gameObject.SetActive(false);
                        });
                });
        }

        public void ResetEffect()
        {
            _burning = false;
            LeanTween.cancelAll();

            for (int i = 0; i < _fragmentRects.Count; i++)
            {
                RectTransform rt = _fragmentRects[i];
                RawImage ri = _fragments[i];
                if (rt == null) continue;

                rt.gameObject.SetActive(true);
                rt.anchoredPosition = _fragmentOriginalPos[i];
                rt.localRotation = Quaternion.identity;
                rt.localScale = Vector3.one;
                if (ri != null) ri.color = Color.white;
            }
        }
    }
}
