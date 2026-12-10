using System;
using System.Diagnostics;

namespace CodeEditPlus
{
    /// <summary>
    /// 타이머 Tick, WPF 이벤트, 에디터 이벤트처럼 VS가 예외를 대신 잡아 주지 않는 곳에서 쓰는 방어막.
    /// 여기서 예외가 새면 devenv.exe 전체가 종료되므로, 실패한 동작 하나만 건너뛰고 계속 감.
    /// </summary>
    internal static class Guard
    {
        public static void Run(Action action, string where)
        {
            try { action(); }
            catch (Exception ex) { Debug.WriteLine($"[CodeEditPlus] {where} 실패: {ex}"); }
        }
    }
}
