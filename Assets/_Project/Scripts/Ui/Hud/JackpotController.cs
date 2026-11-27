using System.Collections;
using TMPro;
using UnityEngine;

namespace Slingtone
{
    public class JackpotController : MonoBehaviour
    {
        AviatorWebSocketClient aviatorWebSocketClient;
        [SerializeField]
        GameObject jackpot_display_parent;

        [SerializeField]
        TextMeshProUGUI jackpot_title_tmp;
        [SerializeField]
        TextMeshProUGUI jackpot_body_tmp;

        Coroutine hideRoutine;

        void Start()
        {
            aviatorWebSocketClient = MonoSingleton<AviatorWebSocketClient>.instance;
            if (aviatorWebSocketClient != null)
            {
                aviatorWebSocketClient.JackpotReceived += JackpotReceived;
            }
            if (jackpot_display_parent != null)
            {
                jackpot_display_parent.SetActive(false);
            }
        }

        void OnDisable()
        {
            if (aviatorWebSocketClient != null)
            {
                aviatorWebSocketClient.JackpotReceived -= JackpotReceived;
            }
        }

        void JackpotReceived(string jackpotType, string jackpotValue, float duration, string message = null)
        {
            string jackpot_title = $"{jackpotType} Jackpot";
        
            if (jackpot_title_tmp != null)
            {
                jackpot_title_tmp.text = jackpot_title;
            }

            if (jackpot_body_tmp != null)
            {
                jackpot_body_tmp.text = message;
            }

            if (jackpot_display_parent == null) return;

            if (hideRoutine != null)
            {
                StopCoroutine(hideRoutine);
            }

            jackpot_display_parent.SetActive(true);
            hideRoutine = StartCoroutine(HideAfter(duration));
        }

        IEnumerator HideAfter(float seconds)
        {
            yield return new WaitForSeconds(seconds);
            jackpot_display_parent.SetActive(false);
            hideRoutine = null;
        }
    }
}
