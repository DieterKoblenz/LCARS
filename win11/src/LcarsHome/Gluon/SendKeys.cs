using System.Runtime.InteropServices;

namespace LcarsHome.Gluon;

/// <summary>
/// The part of WinForms SendKeys that the original keyboard and notes panel use: plain text,
/// {KEY} names, {+} style escapes and the ^ (Ctrl), + (Shift) and % (Alt) modifiers with an
/// optional (group). Keys go through SendInput, so text boxes get real KeyDown/KeyUp events,
/// as they did in the original.
/// </summary>
public static class SendKeys
{
    private static readonly Dictionary<string, ushort> Named = new(StringComparer.OrdinalIgnoreCase)
    {
        ["BACKSPACE"] = 0x08, ["BS"] = 0x08, ["BKSP"] = 0x08,
        ["TAB"] = 0x09, ["ENTER"] = 0x0D, ["ESC"] = 0x1B, ["ESCAPE"] = 0x1B,
        ["DELETE"] = 0x2E, ["DEL"] = 0x2E, ["INSERT"] = 0x2D, ["INS"] = 0x2D,
        ["HOME"] = 0x24, ["END"] = 0x23, ["PGUP"] = 0x21, ["PGDN"] = 0x22,
        ["LEFT"] = 0x25, ["UP"] = 0x26, ["RIGHT"] = 0x27, ["DOWN"] = 0x28,
    };

    private const ushort VK_SHIFT = 0x10, VK_CONTROL = 0x11, VK_MENU = 0x12;

    public static void Send(string keys)
    {
        var inputs = new List<INPUT>();
        Parse(keys, inputs);
        if (inputs.Count > 0)
            SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf<INPUT>());
    }

    private static void Parse(string s, List<INPUT> inputs)
    {
        var modifiers = new List<ushort>();
        for (int i = 0; i < s.Length; i++)
        {
            char ch = s[i];
            switch (ch)
            {
                case '^': modifiers.Add(VK_CONTROL); continue;
                case '+': modifiers.Add(VK_SHIFT); continue;
                case '%': modifiers.Add(VK_MENU); continue;
            }

            foreach (var m in modifiers)
                inputs.Add(Key(m, false));

            if (ch == '(')
            {
                int end = s.IndexOf(')', i + 1);
                if (end < 0) end = s.Length;
                var group = s.Substring(i + 1, end - i - 1);
                foreach (var g in group)
                    AddChar(g, inputs, modifiers.Count > 0);
                i = end;
            }
            else if (ch == '{')
            {
                // {x} where x may itself be a brace or other special character
                int end = s.IndexOf('}', i + 2);
                if (end < 0) end = s.Length;
                var name = s.Substring(i + 1, end - i - 1);
                if (Named.TryGetValue(name, out var vk))
                {
                    inputs.Add(Key(vk, false));
                    inputs.Add(Key(vk, true));
                }
                else
                {
                    foreach (var g in name)
                        AddChar(g, inputs, modifiers.Count > 0);
                }
                i = end;
            }
            else
            {
                AddChar(ch, inputs, modifiers.Count > 0);
            }

            for (int m = modifiers.Count - 1; m >= 0; m--)
                inputs.Add(Key(modifiers[m], true));
            modifiers.Clear();
        }
    }

    private static void AddChar(char ch, List<INPUT> inputs, bool asVirtualKey)
    {
        if (asVirtualKey && char.IsLetterOrDigit(ch))
        {
            // With modifiers (e.g. ^(c)), send the key itself so shortcuts work.
            ushort vk = char.ToUpperInvariant(ch);
            inputs.Add(Key(vk, false));
            inputs.Add(Key(vk, true));
            return;
        }
        if (ch == '\n' || ch == '\r')
        {
            inputs.Add(Key(0x0D, false));
            inputs.Add(Key(0x0D, true));
            return;
        }
        inputs.Add(Unicode(ch, false));
        inputs.Add(Unicode(ch, true));
    }

    private static INPUT Key(ushort vk, bool up) => new()
    {
        type = 1,
        U = new InputUnion { ki = new KEYBDINPUT { wVk = vk, dwFlags = up ? KEYEVENTF_KEYUP : 0 } },
    };

    private static INPUT Unicode(char ch, bool up) => new()
    {
        type = 1,
        U = new InputUnion { ki = new KEYBDINPUT { wScan = ch, dwFlags = KEYEVENTF_UNICODE | (up ? KEYEVENTF_KEYUP : 0) } },
    };

    private const uint KEYEVENTF_KEYUP = 0x0002;
    private const uint KEYEVENTF_UNICODE = 0x0004;

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint type;
        public InputUnion U;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int dx, dy;
        public uint mouseData, dwFlags, time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);
}
