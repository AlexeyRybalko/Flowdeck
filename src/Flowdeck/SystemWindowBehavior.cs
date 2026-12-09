using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;

namespace Flowdeck;

internal static class SystemWindowBehavior
{
	private const int WmSysCommand = 0x0112;
	private const int ScMinimize = 0xF020;
	private const int SystemCommandMask = 0xFFF0;
	private const int SwShowNoActivate = 4;

	[DllImport("user32.dll")]
	private static extern bool ShowWindow(nint window, int command);

	[DllImport("user32.dll")]
	private static extern nint GetForegroundWindow();

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern int GetClassName(nint window, StringBuilder className, int maximumCount);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern int GetWindowText(nint window, StringBuilder title, int maximumCount);

	[DllImport("user32.dll")]
	private static extern uint GetWindowThreadProcessId(nint window, out uint processId);

	public static bool IsSystemMinimizeCommand(int message, nint parameter) =>
		message == WmSysCommand && (parameter.ToInt64() & SystemCommandMask) == ScMinimize;

	public static bool IsDesktopWindowClass(string className) =>
		className.Equals("Progman", StringComparison.Ordinal) || className.Equals("WorkerW", StringComparison.Ordinal);

	public static bool IsDesktopWindow(nint window)
	{
		StringBuilder className = new(64);
		return GetClassName(window, className, className.Capacity) > 0 && IsDesktopWindowClass(className.ToString());
	}

	public static string DescribeForegroundWindow()
	{
		nint foreground = GetForegroundWindow();
		if (foreground == IntPtr.Zero) return "none";
		StringBuilder className = new(128);
		StringBuilder title = new(256);
		GetClassName(foreground, className, className.Capacity);
		GetWindowText(foreground, title, title.Capacity);
		GetWindowThreadProcessId(foreground, out uint processId);
		return $"hwnd=0x{foreground.ToInt64():X}; pid={processId}; class={className}; title={title}";
	}

	public static void RestoreWithoutActivation(Window window)
	{
		nint handle = new WindowInteropHelper(window).Handle;
		if (handle != IntPtr.Zero) ShowWindow(handle, SwShowNoActivate);
	}
}
