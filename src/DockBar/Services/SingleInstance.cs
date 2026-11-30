namespace DockBar.Services;

/// <summary>
/// 중복 실행 방지. 이름 있는 Mutex는 OS 전체에서 하나만 존재하므로
/// "처음 만든 프로세스"만 독을 띄우고 나머지는 바로 종료하게 할 수 있다.
/// </summary>
internal sealed class SingleInstance : IDisposable
{
    // Local\ = 현재 로그인 세션 안에서만 유일. (다른 사용자 세션의 독과는 충돌하지 않게)
    private const string MutexName = @"Local\DockBar.SingleInstance";

    private readonly Mutex _mutex;

    /// <summary>이 프로세스가 첫 번째 인스턴스이면 true.</summary>
    public bool IsFirst { get; }

    public SingleInstance()
    {
        // 이 객체(필드)가 살아있는 동안 Mutex가 유지된다. 지역 변수로 두면 GC가 수거해 버릴 수 있어서 필드로 보관.
        _mutex = new Mutex(initiallyOwned: true, MutexName, out bool createdNew);
        IsFirst = createdNew;
    }

    public void Dispose()
    {
        if (IsFirst)
        {
            try { _mutex.ReleaseMutex(); } catch (ApplicationException) { /* 다른 스레드에서 해제 시도한 경우 무시 */ }
        }
        _mutex.Dispose();
    }
}
