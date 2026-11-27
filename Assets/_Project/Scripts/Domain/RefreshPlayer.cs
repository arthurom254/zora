using Newtonsoft.Json;

namespace Slingtone
{
    public partial class RefreshPlayer
    {
        [JsonProperty("player_id")]
        public string PlayerId { get; set; }

        [JsonProperty("accountBalance")]
        public float AccountBalance { get; set; }

    }
}
