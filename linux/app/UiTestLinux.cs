#if NOWUITEST
namespace EditNow
{
    /// <summary>Windows 에서만 되는 시험(녹화 · 깜빡임)은 건너뛴다</summary>
    static partial class UiTest { static void Recs(string[] f) { } static void Modes(string[] f) { } static bool Until(System.Func<bool> f, int ms) { var sw = System.Diagnostics.Stopwatch.StartNew(); while (!f()) { if (sw.ElapsedMilliseconds > ms) return false; Shot.Pump(20); } return true; } }
}
#endif
