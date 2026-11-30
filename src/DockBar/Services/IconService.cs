using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DockBar.Native;

namespace DockBar.Services;

/// <summary>
/// 경로에서 아이콘 이미지를 얻는다.
/// IShellItemImageFactory를 쓰면 exe/lnk/Store 앱을 한 가지 방법으로, 원하는 크기로 받을 수 있다.
/// </summary>
internal static class IconService
{
    /// <param name="path">환경 변수가 펼쳐진 경로</param>
    /// <param name="pixelSize">실제 픽셀 크기 (DPI 반영)</param>
    /// <returns>실패하면 null</returns>
    public static ImageSource? GetIcon(string path, int pixelSize)
    {
        IntPtr hBitmap = IntPtr.Zero;
        try
        {
            // 셸 파싱 이름은 "\" 구분자를 기대한다. "shell:AppsFolder/..." 로 써도 되도록 정리.
            Win32.SHCreateItemFromParsingName(path.Replace('/', '\\'), IntPtr.Zero,
                typeof(Win32.IShellItemImageFactory).GUID, out var factory);

            var size = new Win32.SIZE { cx = pixelSize, cy = pixelSize };
            int hr = factory.GetImage(size, Win32.SIIGBF.IconOnly | Win32.SIIGBF.BiggerSizeOk, out hBitmap);
            if (hr != 0 || hBitmap == IntPtr.Zero) return null;

            var source = Imaging.CreateBitmapSourceFromHBitmap(
                hBitmap, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            source.Freeze();
            return source;
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or FileNotFoundException or ArgumentException)
        {
            // 경로가 없거나 잘못되면 여기로 온다. 호출 쪽에서 기본 아이콘을 쓴다.
            return null;
        }
        finally
        {
            // HBITMAP은 GDI 핸들이라 직접 해제하지 않으면 누수된다.
            if (hBitmap != IntPtr.Zero) Win32.DeleteObject(hBitmap);
        }
    }
}
