using System;

namespace Slingtone
{
    /// <summary>
    /// Turns raw mouse input into game commands for the seat the mouse belongs to:
    ///   left click   -> bet / cancel / cash out / join the running round (decided by the websocket client)
    ///   right click  -> next play level (wraps around)
    ///   wheel up/down -> play level one step up / down (stops at the ends)
    /// A plain class on purpose: it needs no scene wiring, its owner just creates and disposes it.
    /// </summary>
    public sealed class MouseCommandHandler : IDisposable
    {
        private const int LeftButton = 0;
        private const int RightButton = 1;
        private const int VerticalWheel = 0;

        private readonly ManyMouseManager _mice;
        private readonly AviatorWebSocketClient _server;

        public MouseCommandHandler(ManyMouseManager mice, AviatorWebSocketClient server)
        {
            _mice = mice;
            _server = server;
            _mice.OnMouseButton.AddListener(OnButton);
            _mice.OnMouseScroll.AddListener(OnScroll);
        }

        public void Dispose()
        {
            if (_mice == null) return;
            _mice.OnMouseButton.RemoveListener(OnButton);
            _mice.OnMouseScroll.RemoveListener(OnScroll);
        }

        private void OnButton(int device, bool pressed, int button, Player player)
        {
            if (player == null || pressed) return; // act on release, like the original handler

            if (button == RightButton)
                StateManager.IncreasePlayLevel(player.DeviceLocation);
            else if (button == LeftButton)
                _server.Bet(player);
        }

        private void OnScroll(int device, int type, int item, int value)
        {
            if (item != VerticalWheel) return;

            Player player = StateManager.GetPlayerByDeviceId(device);
            int notches = MouseWheel.Notches(value);
            if (player == null || notches == 0) return;

            StateManager.StepPlayLevel(player, notches);
        }
    }
}
