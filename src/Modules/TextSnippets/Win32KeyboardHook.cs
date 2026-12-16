using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Trayforge.Modules.TextSnippets;

/// <summary>
/// A low-level keyboard hook. When a listener sets <see cref="TypedCharacterEventArgs.Replacement"/>,
/// the typed character is swallowed and, after the hook returns, the trigger is deleted and the
/// snippet is typed in its place. Keys this hook injects are ignored so the snippet is not expanded again.
/// </summary>
public sealed partial class Win32KeyboardHook : IKeyboardHook
{
    private const int WhKeyboardLl = 13;
    private const int HcAction = 0;
    private const int WmKeyDown = 0x0100;
    private const int WmSysKeyDown = 0x0104;
    private const uint InputKeyboard = 1;
    private const uint KeyEventKeyUp = 0x0002;
    private const uint KeyEventUnicode = 0x0004;
    private const uint LlkhfExtended = 0x01;
    private const uint LlkhfLowerIlInjected = 0x02;
    private const uint LlkhfInjected = 0x10;
    private const uint VkBack = 0x08;
    private const uint VkTab = 0x09;
    private const uint VkReturn = 0x0D;
    private const uint VkShift = 0x10;
    private const uint VkControl = 0x11;
    private const uint VkMenu = 0x12;
    private const uint VkCapital = 0x14;
    private const uint VkLWin = 0x5B;
    private const uint VkRWin = 0x5C;
    private const uint VkNumlock = 0x90;
    private const uint VkScroll = 0x91;
    private const uint VkLShift = 0xA0;
    private const uint VkRShift = 0xA1;
    private const uint VkLControl = 0xA2;
    private const uint VkRControl = 0xA3;
    private const uint VkLMenu = 0xA4;
    private const uint VkRMenu = 0xA5;
    private const int KeysPerBatch = 16;

    private HookProc? _callback;
    private SynchronizationContext? _sync;
    private IntPtr _hook;
    private volatile bool _listening;
    private volatile bool _applying;

    public event EventHandler<TypedCharacterEventArgs>? CharacterTyped;

    public event EventHandler? BackspaceTyped;

    public event EventHandler? TypingInterrupted;

    public void Start()
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Snippet expansion listens for typed tokens only on Windows.");
        }

        StartNative();
    }

    public void StopListening()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        StopNative();
    }

    [SupportedOSPlatform("windows")]
    private void StartNative()
    {
        if (_hook != IntPtr.Zero)
        {
            throw new InvalidOperationException("The keyboard hook is already started.");
        }

        _callback = HookCallback;
        _sync = SynchronizationContext.Current;
        var error = 0;
        _hook = NativeMethods.SetWindowsHookEx(
            WhKeyboardLl,
            Marshal.GetFunctionPointerForDelegate(_callback),
            IntPtr.Zero,
            0);
        if (_hook == IntPtr.Zero)
        {
            error = Marshal.GetLastWin32Error();
            _callback = null;
            _sync = null;
        }

        if (_hook == IntPtr.Zero)
        {
            throw new InvalidOperationException(
                "Couldn't install the keyboard hook. Win32 error " + error + ".");
        }

        _listening = true;
    }

    [SupportedOSPlatform("windows")]
    private void StopNative()
    {
        var hook = _hook;
        if (hook == IntPtr.Zero)
        {
            return;
        }

        _listening = false;
        _hook = IntPtr.Zero;
        if (!NativeMethods.UnhookWindowsHookEx(hook))
        {
            Trace.TraceError(
                "Couldn't remove the keyboard hook. Win32 error " + Marshal.GetLastWin32Error() + ".");
        }

        _callback = null;
        _sync = null;
    }

    [SupportedOSPlatform("windows")]
    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode < 0 || !_listening || lParam == IntPtr.Zero)
        {
            return CallNext(nCode, wParam, lParam);
        }

        try
        {
            var message = unchecked((uint)wParam.ToInt64());
            if (nCode == HcAction && message is WmKeyDown or WmSysKeyDown)
            {
                var data = Marshal.PtrToStructure<KbdllHookStruct>(lParam);
                if (HandleKeyDown(data))
                {
                    return (IntPtr)1;
                }
            }
        }
#pragma warning disable CA1031 // A hook failure must not tear down the process that owns the keyboard.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Trace.TraceError("Keyboard hook failed: " + ex);
        }

        return CallNext(nCode, wParam, lParam);
    }

    [SupportedOSPlatform("windows")]
    private bool HandleKeyDown(KbdllHookStruct data)
    {
        if (_applying || (data.flags & (LlkhfInjected | LlkhfLowerIlInjected)) != 0)
        {
            return false;
        }

        var scan = data.scanCode;
        if ((data.flags & LlkhfExtended) != 0)
        {
            scan |= 0xE000;
        }

        var read = Interpret(data.vkCode, scan);
        if (read.Backspace)
        {
            Raise(BackspaceTyped);
            return false;
        }

        if (read.Interrupt)
        {
            Raise(TypingInterrupted);
            return false;
        }

        if (read.Ignore || read.Text is not { Length: > 0 })
        {
            return false;
        }

        var args = new TypedCharacterEventArgs(read.Text[0]);
        RaiseCharacter(args);
        if (args.Replacement is null)
        {
            return false;
        }

        QueueReplacement(args.Replacement);
        return true;
    }

    [SupportedOSPlatform("windows")]
    private static unsafe KeyRead Interpret(uint vk, uint scan)
    {
        var state = stackalloc byte[256];
        if (!NativeMethods.GetKeyboardState(state))
        {
            return new KeyRead { Interrupt = true };
        }

        if (IsModifier(vk))
        {
            return new KeyRead { Ignore = true };
        }

        var ctrl = IsDown(state, VkControl) || IsDown(state, VkLControl) || IsDown(state, VkRControl);
        var alt = IsDown(state, VkMenu) || IsDown(state, VkLMenu) || IsDown(state, VkRMenu);
        var win = IsDown(state, VkLWin) || IsDown(state, VkRWin);
        if (vk == VkBack && !ctrl && !alt && !win)
        {
            return new KeyRead { Backspace = true };
        }

        if (win || (ctrl && !alt) || (alt && !ctrl))
        {
            return new KeyRead { Interrupt = true };
        }

        var buffer = stackalloc char[8];
        var written = NativeMethods.ToUnicode(vk, scan, state, buffer, 8, 0);
        if (written < 0)
        {
            // A dead key. Leave it for the layout and keep the token in progress.
            return new KeyRead { Ignore = true };
        }

        if (written == 0)
        {
            return new KeyRead { Interrupt = true };
        }

        return new KeyRead { Text = new string(buffer, 0, written) };
    }

    private void QueueReplacement(SnippetReplacement replacement)
    {
        var sync = _sync;
        if (sync is null)
        {
            ThreadPool.QueueUserWorkItem(_ => ApplyReplacement(replacement));
            return;
        }

        try
        {
            sync.Post(_ => ApplyReplacement(replacement), null);
        }
        catch (InvalidOperationException ex)
        {
            Trace.TraceError("Snippet expansion failed: " + ex);
        }
    }

    private void ApplyReplacement(SnippetReplacement replacement)
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        ApplyReplacementNative(replacement);
    }

    [SupportedOSPlatform("windows")]
    private void ApplyReplacementNative(SnippetReplacement replacement)
    {
        _applying = true;
        try
        {
            var erase = replacement.CharactersAlreadyTyped;
            if (erase > 0)
            {
                SendBackspaces(erase);
            }

            if (replacement.InsertText.Length > 0)
            {
                SendText(replacement.InsertText);
            }
        }
#pragma warning disable CA1031 // The key was already swallowed. A failed replay must not tear down the dispatcher.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Trace.TraceError("Snippet expansion failed: " + ex);
        }
        finally
        {
            _applying = false;
        }
    }

    private void RaiseCharacter(TypedCharacterEventArgs args)
    {
        var handler = CharacterTyped;
        if (handler is null)
        {
            return;
        }

        try
        {
            handler(this, args);
        }
#pragma warning disable CA1031 // A listener failure must not swallow the key or break the hook chain.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Trace.TraceError("Snippet key handler failed: " + ex);
        }
    }

    private static void Raise(EventHandler? handler)
    {
        if (handler is null)
        {
            return;
        }

        try
        {
            handler(null, EventArgs.Empty);
        }
#pragma warning disable CA1031 // A listener failure must not break the hook chain.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Trace.TraceError("Snippet key handler failed: " + ex);
        }
    }

    [SupportedOSPlatform("windows")]
    private IntPtr CallNext(int nCode, IntPtr wParam, IntPtr lParam)
        => NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);

    private static bool IsModifier(uint vk)
        => vk is VkShift or VkLShift or VkRShift
            or VkControl or VkLControl or VkRControl
            or VkMenu or VkLMenu or VkRMenu
            or VkLWin or VkRWin
            or VkCapital or VkNumlock or VkScroll;

    private static unsafe bool IsDown(byte* state, uint vk) => (state[vk] & 0x80) != 0;

    [SupportedOSPlatform("windows")]
    private static unsafe void SendBackspaces(int count)
    {
        var inputs = stackalloc NativeMethods.INPUT[KeysPerBatch * 2];
        while (count > 0)
        {
            var batch = Math.Min(count, KeysPerBatch);
            for (var index = 0; index < batch; index++)
            {
                inputs[index * 2] = NativeMethods.Key((ushort)VkBack, keyUp: false);
                inputs[(index * 2) + 1] = NativeMethods.Key((ushort)VkBack, keyUp: true);
            }

            Send(inputs, batch * 2);
            count -= batch;
        }
    }

    [SupportedOSPlatform("windows")]
    private static unsafe void SendText(string text)
    {
        var index = 0;
        while (index < text.Length)
        {
            var character = text[index];
            if (character == '\r')
            {
                if (index + 1 < text.Length && text[index + 1] == '\n')
                {
                    index++;
                }

                SendVirtualKey(VkReturn);
                index++;
                continue;
            }

            if (character is '\n')
            {
                SendVirtualKey(VkReturn);
                index++;
                continue;
            }

            if (character == '\t')
            {
                SendVirtualKey(VkTab);
                index++;
                continue;
            }

            var start = index;
            index++;
            while (index < text.Length && text[index] is not ('\r' or '\n' or '\t'))
            {
                index++;
            }

            SendUnicode(text.AsSpan(start, index - start));
        }
    }

    [SupportedOSPlatform("windows")]
    private static unsafe void SendVirtualKey(uint virtualKey)
    {
        var inputs = stackalloc NativeMethods.INPUT[2];
        inputs[0] = NativeMethods.Key((ushort)virtualKey, keyUp: false);
        inputs[1] = NativeMethods.Key((ushort)virtualKey, keyUp: true);
        Send(inputs, 2);
    }

    [SupportedOSPlatform("windows")]
    private static unsafe void SendUnicode(ReadOnlySpan<char> text)
    {
        var inputs = stackalloc NativeMethods.INPUT[KeysPerBatch * 2];
        var offset = 0;
        while (offset < text.Length)
        {
            var batch = Math.Min(text.Length - offset, KeysPerBatch);
            for (var index = 0; index < batch; index++)
            {
                inputs[index * 2] = NativeMethods.Unicode(text[offset + index], keyUp: false);
                inputs[(index * 2) + 1] = NativeMethods.Unicode(text[offset + index], keyUp: true);
            }

            Send(inputs, batch * 2);
            offset += batch;
        }
    }

    [SupportedOSPlatform("windows")]
    private static unsafe void Send(NativeMethods.INPUT* inputs, int count)
    {
        var sent = NativeMethods.SendInput((uint)count, inputs, sizeof(NativeMethods.INPUT));
        if (sent != (uint)count)
        {
            throw new InvalidOperationException(
                "Couldn't replace the typed snippet token. Win32 error " + Marshal.GetLastWin32Error() + ".");
        }
    }

    private readonly struct KeyRead
    {
        public bool Backspace { get; init; }

        public bool Interrupt { get; init; }

        public bool Ignore { get; init; }

        public string? Text { get; init; }
    }

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct KbdllHookStruct
    {
        public uint vkCode;
        public uint scanCode;
        public uint flags;
        public uint time;
        public nuint dwExtraInfo;
    }

    [SupportedOSPlatform("windows")]
    private static unsafe partial class NativeMethods
    {
        internal static INPUT Key(ushort virtualKey, bool keyUp)
        {
            return new INPUT
            {
                type = InputKeyboard,
                U = new INPUTUNION
                {
                    ki = new KEYBDINPUT
                    {
                        wVk = virtualKey,
                        wScan = 0,
                        dwFlags = keyUp ? KeyEventKeyUp : 0,
                        time = 0,
                        dwExtraInfo = IntPtr.Zero
                    }
                }
            };
        }

        internal static INPUT Unicode(char character, bool keyUp)
        {
            return new INPUT
            {
                type = InputKeyboard,
                U = new INPUTUNION
                {
                    ki = new KEYBDINPUT
                    {
                        wVk = 0,
                        wScan = character,
                        dwFlags = KeyEventUnicode | (keyUp ? KeyEventKeyUp : 0),
                        time = 0,
                        dwExtraInfo = IntPtr.Zero
                    }
                }
            };
        }

        [LibraryImport("user32.dll", EntryPoint = "SetWindowsHookExW", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial IntPtr SetWindowsHookEx(int idHook, IntPtr lpfn, IntPtr hMod, uint dwThreadId);

        [LibraryImport("user32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool UnhookWindowsHookEx(IntPtr hhk);

        [LibraryImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [LibraryImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool GetKeyboardState(byte* lpKeyState);

        [LibraryImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial int ToUnicode(
            uint wVirtKey,
            uint wScanCode,
            byte* lpKeyState,
            char* pwszBuff,
            int cchBuff,
            uint wFlags);

        [LibraryImport("user32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial uint SendInput(uint cInputs, INPUT* pInputs, int cbSize);

        [StructLayout(LayoutKind.Sequential)]
        internal struct INPUT
        {
            public uint type;
            public INPUTUNION U;
        }

        [StructLayout(LayoutKind.Explicit)]
        internal struct INPUTUNION
        {
            [FieldOffset(0)]
            public MOUSEINPUT mi;

            [FieldOffset(0)]
            public KEYBDINPUT ki;

            [FieldOffset(0)]
            public HARDWAREINPUT hi;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct MOUSEINPUT
        {
            public int dx;
            public int dy;
            public uint mouseData;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct KEYBDINPUT
        {
            public ushort wVk;
            public ushort wScan;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct HARDWAREINPUT
        {
            public uint uMsg;
            public ushort wParamL;
            public ushort wParamH;
        }
    }
}
