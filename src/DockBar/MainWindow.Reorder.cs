using System.Windows;
using System.Windows.Input;
using DockBar.Models;
using DockBar.Native;

namespace DockBar;

/// <summary>
/// 독 안에서 아이콘(구분선 포함)을 끌어 순서 바꾸기.
///
/// Windows 표준 드래그(DoDragDrop)를 쓰지 않고 마우스를 직접 추적하는 이유:
/// 독은 포커스를 갖지 않는 창(NOACTIVATE)이라, 커서가 독 바깥에 있을 때의 마우스 입력은 받지 못한다.
/// (우클릭 메뉴가 안 닫히던 것과 같은 원인) 그래서 독 밖에서 버튼을 놓는 경우는
/// 자동 숨김 타이머(0.1초)가 마우스 버튼 상태를 직접 확인해서 마무리한다.
///
/// 끄는 동안 다른 아이콘이 실시간으로 자리를 비켜 주고, 놓으면 그 순서로 설정에 저장된다.
/// </summary>
public partial class MainWindow
{
    private FrameworkElement? _pressElement;   // 눌렀지만 아직 끌기 시작 전
    private Point _pressPoint;
    private FrameworkElement? _reorderElement; // 끌고 있는 항목
    private int _reorderStartIndex;

    private bool IsReordering => _reorderElement != null;

    private void InitReorder()
    {
        ItemsPanel.PreviewMouseLeftButtonDown += OnReorderPress;
        PreviewMouseMove += OnReorderMove;
        PreviewMouseLeftButtonUp += OnReorderRelease;
        // 창이 캡처를 뺏기면(예: 다른 창이 팝업) 그 자리에서 마무리.
        // 주의: LostMouseCapture는 자식에서 올라오는(버블링) 이벤트다. 끌기를 시작할 때 버튼이 갖고 있던
        // 캡처를 창이 가져오면 "버튼이 캡처를 잃음"이 여기까지 올라오므로, 창 자신의 것만 처리해야 한다.
        // (이걸 안 거르면 아이콘은 끌기 시작하자마자 끝나 버리고, 캡처가 없는 구분선만 끌렸다)
        LostMouseCapture += (_, e) => { if (IsReordering && e.OriginalSource == this) FinishReorder(); };
    }

    private void OnReorderPress(object sender, MouseButtonEventArgs e)
    {
        // 누른 지점에서 위로 올라가며 항목(Tag가 DockItem인 요소)을 찾는다.
        // Handled로 막지 않는다 → 그냥 클릭이면 버튼 클릭(실행)이 그대로 동작.
        _pressElement = null;
        for (var d = e.OriginalSource as DependencyObject; d != null; d = System.Windows.Media.VisualTreeHelper.GetParent(d))
        {
            if (d is FrameworkElement { Tag: DockItem } el && ItemsPanel.Children.Contains(el))
            {
                _pressElement = el;
                _pressPoint = e.GetPosition(ItemsPanel);
                break;
            }
        }
    }

    private void OnReorderMove(object sender, MouseEventArgs e)
    {
        if (IsReordering)
        {
            UpdateReorder(e.GetPosition(ItemsPanel));
            return;
        }
        if (_pressElement == null || e.LeftButton != MouseButtonState.Pressed) return;

        // 손 떨림 정도의 움직임은 클릭으로 취급 (Windows 표준 끌기 시작 거리)
        var p = e.GetPosition(ItemsPanel);
        if (Math.Abs(p.X - _pressPoint.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(p.Y - _pressPoint.Y) < SystemParameters.MinimumVerticalDragDistance) return;

        StartReorder();
    }

    private void OnReorderRelease(object sender, MouseButtonEventArgs e)
    {
        _pressElement = null;
        if (!IsReordering) return;
        FinishReorder();
        e.Handled = true; // 놓은 자리의 버튼이 클릭으로 처리되지 않게
    }

    private void StartReorder()
    {
        _reorderElement = _pressElement;
        _pressElement = null;
        _reorderStartIndex = ItemsPanel.Children.IndexOf(_reorderElement);

        _reorderElement!.Opacity = 0.45;
        System.Windows.Controls.ToolTipService.SetIsEnabled(_reorderElement, false);
        // 버튼이 갖고 있던 마우스 캡처를 창으로 가져온다 → 버튼의 "눌림" 상태가 풀려서 놓아도 실행되지 않는다.
        CaptureMouse();
    }

    /// <summary>커서 위치에 맞춰 끌고 있는 항목을 그 자리로 옮긴다 (나머지 항목들이 비켜 줌).</summary>
    private void UpdateReorder(Point p)
    {
        var dragged = _reorderElement!;
        var others = ItemsPanel.Children.OfType<FrameworkElement>()
            .Where(c => c != dragged && c.Tag is DockItem).ToList();

        int target = others.Count;
        for (int i = 0; i < others.Count; i++)
        {
            var o = others[i];
            var center = o.TranslatePoint(new Point(o.ActualWidth / 2, o.ActualHeight / 2), ItemsPanel);
            if (IsVertical ? p.Y < center.Y : p.X < center.X) { target = i; break; }
        }

        int current = ItemsPanel.Children.IndexOf(dragged);
        if (target == current) return;
        ItemsPanel.Children.RemoveAt(current);
        ItemsPanel.Children.Insert(target, dragged);
        // 다음 이동 계산이 바뀐 위치를 기준으로 하도록 바로 배치를 갱신
        ItemsPanel.UpdateLayout();
    }

    private void FinishReorder()
    {
        var el = _reorderElement!;
        _reorderElement = null; // 먼저 비워야 아래 ReleaseMouseCapture → LostMouseCapture에서 다시 들어오지 않는다
        if (IsMouseCaptured) ReleaseMouseCapture();

        int newIndex = ItemsPanel.Children.IndexOf(el);
        if (newIndex != _reorderStartIndex && el.Tag is DockItem item)
            App.Current.MoveItem(item, newIndex);   // 저장 + 다시 그리기
        else
            RenderItems();                          // 제자리면 흐려진 모양만 원래대로
    }

    /// <summary>자동 숨김 타이머에서 호출: 독 밖에서 버튼을 놓은 경우 마무리.</summary>
    private void CheckReorderReleasedOutside()
    {
        if (!IsReordering) return;
        // 왼손잡이 설정(버튼 바꿈)이면 물리적 오른쪽 버튼이 "왼쪽 버튼" 역할
        int vk = SystemParameters.SwapButtons ? Win32.VK_RBUTTON : Win32.VK_LBUTTON;
        if ((Win32.GetAsyncKeyState(vk) & 0x8000) == 0) FinishReorder();
    }
}
