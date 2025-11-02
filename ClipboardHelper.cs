using Notification.Wpf;
using System;
using System.Collections;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace notification_lab
{
    class ClipboardHelper
    {
        // windows API imports for clipboard
        [DllImport("user32.dll")]
        static extern bool OpenClipboard(IntPtr hWndNewOwner);

        [DllImport("user32.dll")]
        static extern bool CloseClipboard();

        [DllImport("user32.dll")]
        static extern IntPtr GetClipboardData(uint uFormat);

        [DllImport("kernel32.dll")]
        static extern IntPtr GlobalLock(IntPtr hMem);

        [DllImport("kernel32.dll")]
        static extern bool GlobalUnlock(IntPtr hMem);

        [DllImport("user32.dll")]
        static extern bool IsClipboardFormatAvailable(uint format);

        // windows API for window creation and message handling
        [DllImport("user32.dll")]
        static extern IntPtr CreateWindowEx(uint dwExStyle, string lpClassName, string lpWindowName,
            uint dwStyle, int x, int y, int nWidth, int nHeight, IntPtr hWndParent, IntPtr hMenu,
            IntPtr hInstance, IntPtr lpParam);

        [DllImport("user32.dll")]
        static extern bool DestroyWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        static extern IntPtr DefWindowProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        static extern bool GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

        [DllImport("user32.dll")]
        static extern bool TranslateMessage(ref MSG lpMsg);

        [DllImport("user32.dll")]
        static extern IntPtr DispatchMessage(ref MSG lpMsg);

        [DllImport("user32.dll")]
        static extern IntPtr AddClipboardFormatListener(IntPtr hwnd);

        [DllImport("user32.dll")]
        static extern bool RemoveClipboardFormatListener(IntPtr hwnd);

        [DllImport("kernel32.dll")]
        static extern IntPtr GetModuleHandle(string lpModuleName);

        [DllImport("user32.dll")]
        static extern ushort RegisterClass(ref WNDCLASS lpWndClass);

        // low-level keyboard hook APIs
        [DllImport("user32.dll")]
        static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll")]
        static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll")]
        static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        static extern short GetAsyncKeyState(int vKey);

        [DllImport("user32.dll")]
        private static extern bool EmptyClipboard();

        [DllImport("user32.dll")]
        private static extern IntPtr SetClipboardData(uint uFormat, IntPtr hMem);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GlobalAlloc(uint uFlags, UIntPtr dwBytes);

        // constants
        const uint CF_TEXT = 1;
        const uint CF_UNICODETEXT = 13;
        const uint WM_CLIPBOARDUPDATE = 0x031D;
        const uint WM_DESTROY = 0x0002;
        const int WH_KEYBOARD_LL = 13;
        const int WM_KEYDOWN = 0x0100;
        const int VK_CONTROL = 0x11;
        const int VK_C = 0x43;
        const int VK_V = 0x56;
        private const uint GMEM_MOVEABLE = 0x0002;

        // delegates
        delegate IntPtr WndProcDelegate(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam);
        delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        struct MSG
        {
            public IntPtr hwnd;
            public uint message;
            public IntPtr wParam;
            public IntPtr lParam;
            public uint time;
            public POINT pt;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct POINT
        {
            public int x;
            public int y;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct WNDCLASS
        {
            public uint style;
            public WndProcDelegate lpfnWndProc;
            public int cbClsExtra;
            public int cbWndExtra;
            public IntPtr hInstance;
            public IntPtr hIcon;
            public IntPtr hCursor;
            public IntPtr hbrBackground;
            public string lpszMenuName;
            public string lpszClassName;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct KBDLLHOOKSTRUCT
        {
            public uint vkCode;
            public uint scanCode;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        private static IntPtr hwnd;
        private static IntPtr hookId = IntPtr.Zero;
        private static WndProcDelegate wndProcDelegate;
        private static LowLevelKeyboardProc keyboardProc = HookCallback;


        // clipboard stack
        private static ArrayList clipboardStack = new ArrayList();
        private static int maxStackSize = 10; // Limit stack size


        private static NotificationManager notify;
        public ClipboardHelper(NotificationManager notify) {
            ClipboardHelper.notify = notify;
        }

        public void run()
        {
            // set up Ctrl+C handler
            Console.CancelKeyPress += (sender, e) => {
                e.Cancel = true;
                Console.WriteLine("\nCurrent clipboard content:");
                string content = GetClipboardText();
                if (!string.IsNullOrEmpty(content))
                {
                    Console.WriteLine($"Clipboard contains: {content}");
                }
                else
                {
                    Console.WriteLine("Clipboard is empty or contains non-text data");
                }

                // Cleanup and exit
                if (hookId != IntPtr.Zero)
                    UnhookWindowsHookEx(hookId);
                if (hwnd != IntPtr.Zero)
                {
                    RemoveClipboardFormatListener(hwnd);
                    DestroyWindow(hwnd);
                }
                Environment.Exit(0);
            };

            // create invisible window for message handling
            CreateInvisibleWindow();

            // register for clipboard notifications
            AddClipboardFormatListener(hwnd);

            // install low-level keyboard hook
            hookId = SetWindowsHookEx(WH_KEYBOARD_LL, keyboardProc,
                GetModuleHandle(null), 0);

            if (hookId == IntPtr.Zero)
            {
                Console.WriteLine("failed to install keyboard hook. Try running as administrator.");
                return;
            }

            // message loop
            MSG msg;
            while (GetMessage(out msg, IntPtr.Zero, 0, 0))
            {
                TranslateMessage(ref msg);
                DispatchMessage(ref msg);
            }
        }

        static IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && wParam == (IntPtr)WM_KEYDOWN)
            {
                KBDLLHOOKSTRUCT hookStruct = (KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(KBDLLHOOKSTRUCT));

                // check if ctrl is pressed
                bool ctrlPressed = (GetAsyncKeyState(VK_CONTROL) & 0x8000) != 0;

                if (ctrlPressed)
                {
                    if (hookStruct.vkCode == VK_C)
                    {
                        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] Ctrl+C detected - Copy operation");
                        ThreadPool.QueueUserWorkItem(_ => {
                            Thread.Sleep(50);
                            string content = GetClipboardText();
                            if (!string.IsNullOrEmpty(content))
                            {
                                PushToStack(content);
                                Console.WriteLine($"Copied: {content}");
                                Console.WriteLine($"Stack size: {clipboardStack.Count}");
                                notify.Show(
                                    new NotificationContent
                                    {
                                        Title = "Copied",
                                        Message = CutMessage($"({clipboardStack.Count}) Copied: {content}"),
                                        Type = NotificationType.Information,
                                    },
                                    areaName: "DesktopArea",
                                    expirationTime: TimeSpan.FromSeconds(3)
                                    );
                            }
                            Console.WriteLine(new string('-', 50));
                        });
                    }
                    else if (hookStruct.vkCode == VK_V)
                    {
                        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] Ctrl+V detected - Paste operation");
                        // string content = GetClipboardText();

                        // pop from stack and set as clipboard content
                        // LIFO
                        // string content = PopFromStack();

                        // FIFO 
                        string content = PopFromQueue();

                        if (!string.IsNullOrEmpty(content))
                        {
                            // can remove this to restore original events
                            // SetClipboardText("Hello world");
                            SetClipboardText(content + " ");
                            Console.WriteLine($"Pasting: {content}");
                        }
                        else
                        {
                            Console.WriteLine("Pasting: (non-text content)");
                        }
                        // IMPORTANT: let the original paste behavior continue
                        // by calling the next hook in the chain
                    }
                }
            }

            // CRITICAL: always call next hook to maintain original behavior
            return CallNextHookEx(hookId, nCode, wParam, lParam);
        }

        static void CreateInvisibleWindow()
        {
            wndProcDelegate = WindowProc;

            WNDCLASS wc = new WNDCLASS
            {
                lpfnWndProc = wndProcDelegate,
                hInstance = GetModuleHandle(null),
                lpszClassName = "ClipboardMonitorClass"
            };

            RegisterClass(ref wc);

            hwnd = CreateWindowEx(0, "ClipboardMonitorClass", "ClipboardMonitor",
                0, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, GetModuleHandle(null), IntPtr.Zero);
        }

        static IntPtr WindowProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam)
        {
            switch (uMsg)
            {
                case WM_CLIPBOARDUPDATE:
                    OnClipboardChanged();
                    return IntPtr.Zero;

                case WM_DESTROY:
                    RemoveClipboardFormatListener(hWnd);
                    return IntPtr.Zero;

                default:
                    return DefWindowProc(hWnd, uMsg, wParam, lParam);
            }
        }

        static void OnClipboardChanged()
        {
            string content = GetClipboardText();
            if (!string.IsNullOrEmpty(content))
            {
                Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] CLIPBOARD CHANGED!");
                Console.WriteLine($"Content: {content}");
                Console.WriteLine(new string('=', 60));
            }
            else
            {
                Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] Clipboard changed (non-text content)");
                Console.WriteLine(new string('=', 60));
            }
        }

        static string GetClipboardText()
        {
            try
            {
                if (!OpenClipboard(IntPtr.Zero))
                    return null;

                string result = null;

                if (IsClipboardFormatAvailable(CF_UNICODETEXT))
                {
                    IntPtr hData = GetClipboardData(CF_UNICODETEXT);
                    if (hData != IntPtr.Zero)
                    {
                        IntPtr pData = GlobalLock(hData);
                        if (pData != IntPtr.Zero)
                        {
                            result = Marshal.PtrToStringUni(pData);
                            GlobalUnlock(hData);
                        }
                    }
                }
                else if (IsClipboardFormatAvailable(CF_TEXT))
                {
                    IntPtr hData = GetClipboardData(CF_TEXT);
                    if (hData != IntPtr.Zero)
                    {
                        IntPtr pData = GlobalLock(hData);
                        if (pData != IntPtr.Zero)
                        {
                            result = Marshal.PtrToStringUni(pData);
                            GlobalUnlock(hData);
                        }
                    }
                }

                CloseClipboard();
                return result;
            }
            catch
            {
                CloseClipboard();
                return null;
            }
        }

        private static void SetClipboardText(string text)
        {
            if (!OpenClipboard(IntPtr.Zero))
                return;

            try
            {
                EmptyClipboard();

                byte[] bytes = Encoding.Unicode.GetBytes(text + "\0"); // Add null terminator
                IntPtr handle = GlobalAlloc(GMEM_MOVEABLE, (UIntPtr)bytes.Length);
                if (handle == IntPtr.Zero)
                    return;

                IntPtr pointer = GlobalLock(handle);
                if (pointer == IntPtr.Zero)
                {
                    return;
                }

                try
                {
                    Marshal.Copy(bytes, 0, pointer, bytes.Length);
                }
                finally
                {
                    GlobalUnlock(handle);
                }

                SetClipboardData(CF_UNICODETEXT, handle);
            }
            finally
            {
                CloseClipboard();
            }
        }

        static void PushToStack(string content)
        {
            // avoid duplicate at the top of stack
            if (clipboardStack.Count > 0 && clipboardStack[clipboardStack.Count - 1].ToString() == content)
                return;

            clipboardStack.Add(content);

            // limit stack size
            if (clipboardStack.Count > maxStackSize)
            {
                clipboardStack.RemoveAt(0); // remove old item
                Console.WriteLine($"stack limit overflow, removed old item");
            }
        }

        // LIFO
        static string PopFromStack()
        {
            if (clipboardStack.Count > 0)
            {
                string content = clipboardStack[clipboardStack.Count - 1].ToString();
                clipboardStack.RemoveAt(clipboardStack.Count - 1);
                return content;
            }
            return null;
        }

        // FIFO
        static string PopFromQueue()
        {
            if (clipboardStack.Count > 0)
            {
                string content = clipboardStack[0].ToString();
                clipboardStack.RemoveAt(0);
                return content;
            }
            return null;
        }

        private static string CutMessage(string message, int maxLength = 60)
        {
            if (string.IsNullOrEmpty(message))
                return string.Empty;

            return message.Length > maxLength
                ? message.Substring(0, maxLength) + "..."
                : message;
        }
    }
}
