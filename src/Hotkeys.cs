using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace XClip
{
    // UI-thread owner. The normal shortcut works without a keyboard hook.
    internal sealed class Hotkeys : IDisposable
    {
        internal const int WinVMessage = 0x8000 + 0x58;
        private const int FirstId = 0x5810, SecondId = 0x5811, NoRepeat = 0x4000;
        private readonly IntPtr hwnd;
        private int registeredId, modifiers, virtualKey;
        private WinVListener listener;
        private bool disposed;

        internal Hotkeys(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) throw new ArgumentException("hwnd");
            this.hwnd = hwnd;
        }

        internal bool Active { get { return registeredId != 0; } }
        internal bool WinV { get { return listener != null && listener.Active; } }

        internal bool Register(int modifiers, int virtualKey)
        {
            if (disposed || modifiers <= 0 || (modifiers & ~15) != 0 ||
                virtualKey < 1 || virtualKey > 254) return false;
            if (Active && this.modifiers == modifiers && this.virtualKey == virtualKey) return true;

            // Keep the previous binding live until Windows accepts its replacement.
            int nextId = registeredId == FirstId ? SecondId : FirstId;
            if (!RegisterHotKey(hwnd, nextId, modifiers | NoRepeat, virtualKey)) return false;
            if (Active && !UnregisterHotKey(hwnd, registeredId))
            {
                UnregisterHotKey(hwnd, nextId);
                return false;
            }
            registeredId = nextId;
            this.modifiers = modifiers;
            this.virtualKey = virtualKey;
            return true;
        }

        internal bool SetWinV(bool enable)
        {
            if (disposed) return false;
            if (enable && WinV) return true;
            if (listener != null)
            {
                listener.Stop();
                listener = null;
            }
            if (!enable) return true;
            var candidate = new WinVListener(hwnd);
            if (!candidate.Start())
            {
                candidate.Stop();
                return false;
            }
            listener = candidate;
            return true;
        }

        public void Dispose()
        {
            if (disposed) return;
            SetWinV(false);
            if (Active) UnregisterHotKey(hwnd, registeredId);
            registeredId = 0;
            disposed = true;
        }

        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr window, int id, int modifiers, int key);
        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr window, int id);

        // Only constructed when the user explicitly opts into Win+V. All callback
        // state concerns a single V press. Other input passes straight through.
        internal sealed class WinVListener
        {
            private const int WH_KEYBOARD_LL = 13, VK_V = 0x56, VK_LWIN = 0x5B, VK_RWIN = 0x5C;
            private const int VK_CONTROL = 0x11, VK_SHIFT = 0x10, VK_MENU = 0x12;
            private const int LLKHF_INJECTED = 0x10, LLKHF_UP = 0x80;
            private const uint QS_ALLINPUT = 0x04FF, MWMO_INPUTAVAILABLE = 4, PM_REMOVE = 1;
            private readonly IntPtr target;
            private readonly EventWaitHandle pressed;
            private readonly Thread thread;
            private readonly ManualResetEvent ready = new ManualResetEvent(false);
            private readonly ManualResetEvent stop = new ManualResetEvent(false);
            private readonly HookProc callback;
            private readonly Input[] mask = { Input.Mask(false), Input.Mask(true) };
            private readonly int inputSize = Marshal.SizeOf(typeof(Input));
            private volatile bool running, stopping;
            private bool consumeV;

            internal WinVListener(IntPtr hwnd,EventWaitHandle signal=null)
            {
                target = hwnd;
                pressed = signal;
                callback = OnKey;
                thread = new Thread(Pump) { IsBackground = true, Name = "XClip Win+V" };
            }

            internal bool Active { get { return running && !stopping; } }
            internal WaitHandle Finished { get { return stop; } }

            internal bool Start()
            {
                thread.Start();
                return ready.WaitOne(2000) && Active;
            }

            internal void Stop()
            {
                stopping = true;
                stop.Set();
                if (thread.Join(1500))
                {
                    ready.Dispose();
                    stop.Dispose();
                }
            }

            private void Pump()
            {
                IntPtr hook = IntPtr.Zero;
                try
                {
                    IntPtr[] handles = { stop.SafeWaitHandle.DangerousGetHandle() };
                    hook = SetWindowsHookExW(WH_KEYBOARD_LL, callback, GetModuleHandleW(null), 0);
                    running = hook != IntPtr.Zero;
                    ready.Set();
                    // Wait for shutdown or messages without polling while idle.
                    while (Active && MsgWaitForMultipleObjectsEx(1, handles, uint.MaxValue,
                        QS_ALLINPUT, MWMO_INPUTAVAILABLE) == 1)
                    {
                        Message msg;
                        while (!stopping && PeekMessageW(out msg, IntPtr.Zero, 0, 0, PM_REMOVE))
                        {
                            if (msg.message == 0x0012) return; // WM_QUIT
                            DispatchMessageW(ref msg);
                        }
                    }
                }
                finally
                {
                    running = false;
                    if (hook != IntPtr.Zero) UnhookWindowsHookEx(hook);
                    GC.KeepAlive(callback);
                    stop.Set();
                    ready.Set();
                }
            }

            private static bool Held(int vk) { return GetAsyncKeyState(vk) < 0; }
            private bool Signal(){
                if(pressed==null)return PostMessageW(target, WinVMessage, IntPtr.Zero, IntPtr.Zero);
                try{return pressed.Set();}catch(ObjectDisposedException){return false;}
            }

            private IntPtr OnKey(int code, IntPtr message, IntPtr data)
            {
                if (code == 0 && !stopping && Marshal.ReadInt32(data) == VK_V)
                {
                    // KBDLLHOOKSTRUCT.flags follows vkCode and scanCode.
                    int flags = Marshal.ReadInt32(data, 8);
                    if ((flags & LLKHF_INJECTED) == 0)
                    {
                        bool up = (flags & LLKHF_UP) != 0;
                        if (consumeV)
                        {
                            if (up) consumeV = false;
                            return new IntPtr(1); // matching key-up or auto-repeat
                        }
                        if (!up && (Held(VK_LWIN) || Held(VK_RWIN)) &&
                            !Held(VK_CONTROL) && !Held(VK_SHIFT) && !Held(VK_MENU) &&
                            Signal())
                        {
                            consumeV = true;
                            // An unassigned key masks a lone Windows-key release
                            // so the shell does not also toggle the Start menu.
                            SendInput(2, mask, inputSize);
                            return new IntPtr(1);
                        }
                    }
                }
                return CallNextHookEx(IntPtr.Zero, code, message, data);
            }

            [StructLayout(LayoutKind.Sequential)]
            private struct Message
            {
                public IntPtr hwnd;
                public uint message;
                public IntPtr wParam, lParam;
                public uint time;
                public int x, y;
                public uint reserved;
            }

            // INPUT includes a union as large as MOUSEINPUT on both x86 and x64.
            [StructLayout(LayoutKind.Sequential)]
            private struct Input
            {
                public uint type;
                public Keyboard keyboard;
                public uint padding1, padding2;
                public static Input Mask(bool up)
                {
                    return new Input { type = 1, keyboard = new Keyboard { vk = 0xE8, flags = up ? 2u : 0u } };
                }
            }

            [StructLayout(LayoutKind.Sequential)]
            private struct Keyboard
            {
                public ushort vk, scan;
                public uint flags, time;
                public IntPtr extra;
            }

            private delegate IntPtr HookProc(int code, IntPtr message, IntPtr data);
            [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
            private static extern IntPtr GetModuleHandleW(string name);
            [DllImport("user32.dll", ExactSpelling = true)]
            private static extern IntPtr SetWindowsHookExW(int type, HookProc callback, IntPtr module, uint thread);
            [DllImport("user32.dll")]
            private static extern bool UnhookWindowsHookEx(IntPtr hook);
            [DllImport("user32.dll")]
            private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);
            [DllImport("user32.dll")]
            private static extern short GetAsyncKeyState(int key);
            [DllImport("user32.dll", ExactSpelling = true)]
            private static extern bool PostMessageW(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
            [DllImport("user32.dll")]
            private static extern uint SendInput(uint count, [In] Input[] inputs, int size);
            [DllImport("user32.dll")]
            private static extern uint MsgWaitForMultipleObjectsEx(uint count, IntPtr[] handles, uint timeout, uint mask, uint flags);
            [DllImport("user32.dll", ExactSpelling = true)]
            private static extern bool PeekMessageW(out Message message, IntPtr window, uint first, uint last, uint remove);
            [DllImport("user32.dll", ExactSpelling = true)]
            private static extern IntPtr DispatchMessageW(ref Message message);
        }
    }
}
