namespace DockBar.Services;

/// <summary>
/// 중복 실행 방지 + 기존 독 불러내기.
///  - 이름 있는 Mutex는 OS 전체에서 하나만 존재하므로 "처음 만든 프로세스"만 독을 띄운다.
///  - 나중에 실행된 쪽은 이름 있는 이벤트로 기존 독에게 "앞으로 나와" 신호만 보내고 종료한다.
///    (주고받을 데이터가 없고 신호 하나면 되므로 Named Pipe보다 이벤트가 단순하다)
/// </summary>
internal sealed class SingleInstance : IDisposable
{
    // Local\ = 현재 로그인 세션 안에서만 유일. (다른 사용자 세션의 독과는 충돌하지 않게)
    private const string MutexName = @"Local\DockBar.SingleInstance";
    private const string ActivateEventName = @"Local\DockBar.Activate";

    private readonly Mutex _mutex;
    private EventWaitHandle? _activateEvent;
    private RegisteredWaitHandle? _activateWait;

    /// <summary>이 프로세스가 첫 번째 인스턴스이면 true.</summary>
    public bool IsFirst { get; }

    public SingleInstance()
    {
        // 이 객체(필드)가 살아있는 동안 Mutex가 유지된다. 지역 변수로 두면 GC가 수거해 버릴 수 있어서 필드로 보관.
        _mutex = new Mutex(initiallyOwned: true, MutexName, out bool createdNew);
        IsFirst = createdNew;
    }

    /// <summary>두 번째 실행 쪽에서 호출: 이미 떠 있는 독에게 앞으로 나오라고 알린다.</summary>
    public static void NotifyFirstInstance()
    {
        using var ev = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEventName);
        ev.Set();
    }

    /// <summary>
    /// 첫 번째 인스턴스에서 호출: 신호가 올 때마다 onActivate를 부른다.
    /// 스레드풀에서 불리므로 UI를 건드리려면 호출 쪽에서 Dispatcher로 넘겨야 한다.
    /// </summary>
    public void ListenForActivation(Action onActivate)
    {
        _activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEventName);
        // 전용 스레드를 만들어 기다리는 대신 OS 대기 기능을 쓴다 (스레드 낭비 없음)
        _activateWait = ThreadPool.RegisterWaitForSingleObject(
            _activateEvent, (_, _) => onActivate(), null, Timeout.Infinite, executeOnlyOnce: false);
    }

    public void Dispose()
    {
        _activateWait?.Unregister(null);
        _activateEvent?.Dispose();
        if (IsFirst)
        {
            try { _mutex.ReleaseMutex(); } catch (ApplicationException) { /* 다른 스레드에서 해제 시도한 경우 무시 */ }
        }
        _mutex.Dispose();
    }
}
