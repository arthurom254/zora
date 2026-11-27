using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Networking;

namespace Slingtone
{
    public class ImageLoader : MonoBehaviour
    {
        public RawImage rawImage;
        AviatorWebSocketClient aviatorWebSocketClient;
        string imageUrl = "https://api.softspin.co.ke/assets/2.png";

        void Start()
        {
            aviatorWebSocketClient = MonoSingleton<AviatorWebSocketClient>.instance;
            if(aviatorWebSocketClient != null)
            {
                // aviatorWebSocketClient.PlayersRefreshed += PlayerRefreshed;
                StartCoroutine(DownloadImage(imageUrl));
            }
        }

        IEnumerator DownloadImage(string MediaUrl)
        {
            UnityWebRequest request = UnityWebRequestTexture.GetTexture(MediaUrl);
            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.Log(request.error);
            }
            else
            {
                rawImage.texture = ((DownloadHandlerTexture)request.downloadHandler).texture;
            }
        }

        void OnDisable()
        {
            // aviatorWebSocketClient.PlayersRefreshed -= PlayerRefreshed;
        }


        void PlayerRefreshed(){}
    }
}
