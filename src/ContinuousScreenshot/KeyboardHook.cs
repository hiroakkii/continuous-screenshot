using System.ComponentModel;
using System.Runtime.InteropServices;
using static ContinuousScreenshot.NativeMethods;

namespace ContinuousScreenshot;

/// <summary>
/// 低レベルキーボードフックで PrtSc キーを検知する。
/// RegisterHotKey より確実に PrtSc を拾え、Windows 標準の動作（クリップボードへのコピーや
/// 「切り取り &amp; スケッチ」の起動）を抑止できる。
/// </summary>
internal sealed class KeyboardHook : IDisposable
{
    private readonly LowLevelKeyboardProc _proc; // GC に回収されないよう保持する
    private readonly SynchronizationContext _context;
    private IntPtr _hook;
    private bool _keyDown;

    /// <summary>PrtSc が押されたとき、UI スレッド上で発生する。</summary>
    public event EventHandler? PrintScreenPressed;

    public KeyboardHook()
    {
        _context = SynchronizationContext.Current
                   ?? throw new InvalidOperationException("UI スレッドで作成してください。");
        _proc = HookCallback;
        _hook = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(null), 0);
        if (_hook == IntPtr.Zero)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "キーボードフックを登録できませんでした。");
        }
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            var info = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
            if (info.vkCode == VK_SNAPSHOT)
            {
                int msg = wParam.ToInt32();
                if (msg is WM_KEYDOWN or WM_SYSKEYDOWN)
                {
                    // 押しっぱなしの連打（オートリピート）は 1 回として扱う
                    if (!_keyDown)
                    {
                        _keyDown = true;
                        Raise();
                    }
                }
                else if (msg is WM_KEYUP or WM_SYSKEYUP)
                {
                    // 環境によってはキーアップしか届かないため、その場合はここで発火する
                    if (!_keyDown) Raise();
                    _keyDown = false;
                }

                // 標準の PrtSc 動作は止める（フックはすぐ返す必要があるので処理は Post する）
                return (IntPtr)1;
            }
        }
        return CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    private void Raise() => _context.Post(_ => PrintScreenPressed?.Invoke(this, EventArgs.Empty), null);

    public void Dispose()
    {
        if (_hook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
        }
    }
}
