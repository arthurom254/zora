using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Events;

namespace Slingtone
{
    /// <summary>
    /// Bridges the native ManyMouse library (one raw-input stream per physical mouse) into Unity events and seats.
    /// Mouse N is bound to the seat whose DeviceLocation matches its device path, so a mouse keeps its seat across
    /// restarts and USB re-plugs.
    /// </summary>
    public class ManyMouseManager : MonoSingleton<ManyMouseManager>
    {
        [Serializable] public class MouseMoveEvent : UnityEvent<int, int, int, int> { }   // device, type, item, value
        [Serializable] public class MouseButtonEvent : UnityEvent<int, bool, int, Player> { } // device, pressed, button, seat
        [Serializable] public class MouseConnectEvent : UnityEvent<int, string> { }       // device, name
        [Serializable] public class MouseDisconnectEvent : UnityEvent<int, string> { }    // device, name

        public MouseMoveEvent OnMouseMove;
        public MouseButtonEvent OnMouseButton;
        public MouseMoveEvent OnMouseScroll;
        public MouseConnectEvent OnMouseConnect;
        public MouseDisconnectEvent OnMouseDisconnect;

        // ManyMouse event types
        private const int MM_EV_ABS = 0;
        private const int MM_EV_REL = 1;
        private const int MM_EV_BUTTON = 2;
        private const int MM_EV_SCROLL = 3;
        private const int MM_EV_DISCONNECT = 4;
        private const int MM_EV_CONNECT = 5;

        private const string DLL = "manymouse";

        [DllImport(DLL)] private static extern int ManyMouseDLL_Init();
        [DllImport(DLL)] private static extern void ManyMouseDLL_Quit();
        [DllImport(DLL)] private static extern int ManyMouseDLL_PollEvent(ref MM_Event ev);
        [DllImport(DLL)] private static extern IntPtr ManyMouseDLL_DeviceName(int device);
        [DllImport(DLL)] private static extern IntPtr ManyMouseDLL_DevicePath(int device);
        [DllImport(DLL)] private static extern IntPtr ManyMouseDLL_DeviceLocation(int device);

        [StructLayout(LayoutKind.Sequential)]
        private struct MM_Event
        {
            public int type;
            public int device;
            public int item;
            public int value;
        }

        private struct DeviceInfo
        {
            public string Name;
            public string Path;
        }

        // Looked up from the native side once per (re)connect, NOT per event: mice report up to 1000 moves a second.
        private readonly Dictionary<int, DeviceInfo> _devices = new Dictionary<int, DeviceInfo>();
        private bool _nativeReady;

        private void Start()
        {
            try
            {
                int deviceCount = ManyMouseDLL_Init();
                if (deviceCount < 0)
                {
                    Debug.LogError("[ManyMouse] Init failed.");
                    return;
                }

                _nativeReady = true;
                for (int i = 0; i < deviceCount; i++)
                    RegisterDevice(i);
            }
            catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException || e is BadImageFormatException)
            {
                // Typical causes: the DLL is still a Git LFS pointer (run "git lfs pull"), or this is not Windows x64.
                Debug.LogError($"[ManyMouse] Native library 'manymouse' could not be loaded: {e.Message}");
            }
        }

        private void Update()
        {
            if (!_nativeReady) return;

            var ev = new MM_Event();
            while (ManyMouseDLL_PollEvent(ref ev) != 0)
                Dispatch(ev);
        }

        private void Dispatch(MM_Event ev)
        {
            switch (ev.type)
            {
                case MM_EV_ABS:
                case MM_EV_REL:
                    OnMouseMove?.Invoke(ev.device, ev.type, ev.item, ev.value);
                    break;

                case MM_EV_BUTTON:
                    OnMouseButton?.Invoke(ev.device, ev.value != 0, ev.item, StateManager.GetPlayerByDeviceId(ev.device));
                    break;

                case MM_EV_SCROLL:
                    OnMouseScroll?.Invoke(ev.device, ev.type, ev.item, ev.value);
                    break;

                case MM_EV_CONNECT:
                {
                    DeviceInfo info = RegisterDevice(ev.device);
                    OnMouseConnect?.Invoke(ev.device, info.Name);
                    break;
                }

                case MM_EV_DISCONNECT:
                {
                    string name = NameOf(ev.device);
                    StateManager.DisconnectDevice(ev.device);
                    OnMouseDisconnect?.Invoke(ev.device, name);
                    break;
                }
            }
        }

        private DeviceInfo RegisterDevice(int device)
        {
            var info = new DeviceInfo
            {
                Name = Marshal.PtrToStringUTF8(ManyMouseDLL_DeviceName(device)) ?? $"Device {device}",
                Path = Marshal.PtrToStringUTF8(ManyMouseDLL_DevicePath(device))
            };

            _devices[device] = info;

            if (!string.IsNullOrWhiteSpace(info.Path))
                StateManager.ConnectDevice(device, info.Path, info.Name);
            else
                Debug.LogWarning($"[ManyMouse] Device {device} ({info.Name}) reported no path and cannot be bound to a seat.");

            return info;
        }

        private string NameOf(int device) =>
            _devices.TryGetValue(device, out DeviceInfo info) ? info.Name : $"Device {device}";

        private void OnApplicationQuit()
        {
            if (_nativeReady)
            {
                _nativeReady = false;
                ManyMouseDLL_Quit();
            }
        }
    }
}
