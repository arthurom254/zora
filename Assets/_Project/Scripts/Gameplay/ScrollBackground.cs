using UnityEngine;
using UnityEngine.UI;

namespace Slingtone
{
    public class ScrollBackground : MonoBehaviour
    {
        [SerializeField] private RawImage rawImage;
        [SerializeField] private float speed = 0.2f;
        // TODO: Get speed from game_state

        void Update()
        {
            Rect uv = rawImage.uvRect;
            uv.x += speed * Time.deltaTime;
            rawImage.uvRect = uv;
        }
    }
}
