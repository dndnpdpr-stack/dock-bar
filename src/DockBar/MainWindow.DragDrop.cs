using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace DockBar;

/// <summary>
/// 탐색기·바탕화면에서 파일/바로가기/폴더를 독에 끌어다 놓으면 추가한다.
/// 놓은 위치(아이콘 사이)에 끼워 넣는다.
/// </summary>
public partial class MainWindow
{
    private bool _isDragOver;
    private static readonly Brush DropHighlight = new SolidColorBrush(Color.FromArgb(0xC0, 0x4C, 0x9A, 0xFF));

    private void InitDragDrop()
    {
        AllowDrop = true;
        DragEnter += OnDragOver;
        DragOver += OnDragOver;
        DragLeave += (_, _) => SetDropHighlight(false);
        Drop += OnDrop;
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        bool isFile = e.Data.GetDataPresent(DataFormats.FileDrop);
        // 원본 파일을 옮기거나 복사하지 않고 "경로만 등록"하므로 바로가기(Link) 커서를 보여준다.
        e.Effects = !isFile ? DragDropEffects.None
            : e.AllowedEffects.HasFlag(DragDropEffects.Link) ? DragDropEffects.Link
            : DragDropEffects.Copy;
        e.Handled = true;
        SetDropHighlight(isFile);
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        SetDropHighlight(false);
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] paths || paths.Length == 0) return;

        int index = GetInsertIndex(e.GetPosition(ItemsPanel));
        App.Current.AddItems(paths, index);
        e.Handled = true;
    }

    /// <summary>놓은 지점보다 중심이 뒤에 있는 첫 항목(아이콘·구분선) 앞에 넣는다.</summary>
    private int GetInsertIndex(Point drop)
    {
        // 구분선도 설정의 Items 안에 같이 들어 있으므로 같이 세야 위치가 맞는다.
        var buttons = ItemsPanel.Children.OfType<FrameworkElement>().Where(c => c.Tag is Models.DockItem).ToList();
        for (int i = 0; i < buttons.Count; i++)
        {
            var b = buttons[i];
            var center = b.TranslatePoint(new Point(b.ActualWidth / 2, b.ActualHeight / 2), ItemsPanel);
            if (IsVertical ? drop.Y < center.Y : drop.X < center.X) return i;
        }
        return buttons.Count;
    }

    private void SetDropHighlight(bool on)
    {
        _isDragOver = on;
        // 두께는 XAML에서 고정(2px)하고 색만 바꾼다. 두께를 바꾸면 창 크기가 변해 독이 흔들린다.
        DockBorder.BorderBrush = on ? DropHighlight : Brushes.Transparent;
    }
}
