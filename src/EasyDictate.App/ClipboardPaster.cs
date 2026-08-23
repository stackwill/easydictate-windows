using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;

namespace EasyDictate.App;

public sealed class ClipboardPaster
{
    private const uint InputKeyboard = 1;
    private const ushort VkControl = 0x11;
    private const ushort VkV = 0x56;
    private const uint KeyUp = 0x0002;
    private const int RestoreWindow = 9;

    public void Copy(string text)
    {
        Exception? lastError = null;
        for (var attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                System.Windows.Clipboard.SetText(text, System.Windows.TextDataFormat.UnicodeText);
                return;
            }
            catch (System.Runtime.InteropServices.COMException exception)
            {
                lastError = exception;
                Thread.Sleep(80);
            }
        }
        throw new InvalidOperationException("Windows could not access the clipboard.", lastError);
    }

    public void PasteIntoActiveApplication()
    {
        Thread.Sleep(100);
        var inputs = new[]
        {
            Key(VkControl, false),
            Key(VkV, false),
            Key(VkV, true),
            Key(VkControl, true),
        };
        if (SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Input>()) != inputs.Length)
        {
            throw new InvalidOperationException(
                "The text was copied, but Windows could not insert it. Press Ctrl+V to paste it.",
                new Win32Exception(Marshal.GetLastWin32Error()));
        }
    }

    public IntPtr GetActiveWindow() => GetForegroundWindow();

    public bool IsApplicationWindow(IntPtr window)
    {
        if (window == IntPtr.Zero || !IsWindow(window))
        {
            return false;
        }

        _ = GetWindowThreadProcessId(window, out var processId);
        return processId == (uint)Environment.ProcessId;
    }

    public bool TryPasteIntoWindow(IntPtr window)
    {
        if (window == IntPtr.Zero || !IsWindow(window))
        {
            return false;
        }

        if (IsIconic(window))
        {
            _ = ShowWindowAsync(window, RestoreWindow);
        }

        if (GetForegroundWindow() != window)
        {
            if (!SetForegroundWindow(window))
            {
                return false;
            }

            for (var attempt = 0; attempt < 10 && GetForegroundWindow() != window; attempt++)
            {
                Thread.Sleep(50);
            }

            if (GetForegroundWindow() != window)
            {
                return false;
            }
        }

        PasteIntoActiveApplication();
        return true;
    }

    private static Input Key(ushort key, bool up) => new()
    {
        Type = InputKeyboard,
        Data = new InputUnion
        {
            Keyboard = new KeyboardInput { VirtualKey = key, Flags = up ? KeyUp : 0 },
        },
    };

    [StructLayout(LayoutKind.Sequential)]
    private struct Input
    {
        public uint Type;
        public InputUnion Data;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        // INPUT's native union is sized by MOUSEINPUT. Including it is essential on
        // 64-bit Windows: without this field Marshal.SizeOf<Input>() is 32 instead
        // of the required 40 bytes and SendInput rejects every keyboard event.
        [FieldOffset(0)] public MouseInput Mouse;
        [FieldOffset(0)] public KeyboardInput Keyboard;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInput
    {
        public int X;
        public int Y;
        public uint MouseData;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardInput
    {
        public ushort VirtualKey;
        public ushort ScanCode;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint numberOfInputs, Input[] inputs, int sizeOfInput);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindow(IntPtr window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(IntPtr window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindowAsync(IntPtr window, int command);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
}
