using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace Flowdeck;

public sealed class CompactLauncherWindow : Window
{
	[StructLayout(LayoutKind.Sequential)]
	private struct NativeRect
	{
		public int Left;
		public int Top;
		public int Right;
		public int Bottom;
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct MonitorInfo
	{
		public int Size;
		public NativeRect Monitor;
		public NativeRect WorkArea;
		public uint Flags;
	}

	private const int DwmExtendedFrameBounds = 9;
	private const uint MonitorDefaultToNearest = 2;
	private const int SwHide = 0;
	private const int SwShowNoActivate = 4;

	private readonly MainWindow _mainWindow;

	private readonly Border _surface;

	private readonly DispatcherTimer _fullscreenTimer;

	private Point _mouseDownPosition;

	private bool _wasDragged;

	private int _fullscreenSamples;

	private int _windowedSamples;

	private bool _shouldBeAutoHidden;

	private bool _isNativeHidden;

	[DllImport("user32.dll")]
	private static extern nint GetForegroundWindow();

	[DllImport("user32.dll")]
	private static extern bool GetWindowRect(nint window, out NativeRect rect);

	[DllImport("user32.dll")]
	private static extern bool IsIconic(nint window);

	[DllImport("user32.dll")]
	private static extern bool IsWindowVisible(nint window);

	[DllImport("user32.dll")]
	private static extern nint MonitorFromWindow(nint window, uint flags);

	[DllImport("user32.dll", CharSet = CharSet.Auto)]
	private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);

	[DllImport("user32.dll")]
	private static extern uint GetWindowThreadProcessId(nint window, out uint processId);

	[DllImport("user32.dll")]
	private static extern bool ShowWindow(nint window, int command);

	[DllImport("dwmapi.dll")]
	private static extern int DwmGetWindowAttribute(nint window, int attribute, out NativeRect value, int valueSize);

	public CompactLauncherWindow(MainWindow mainWindow, double left, double top)
	{
		_mainWindow = mainWindow;
		Title = "Flowdeck";
		Width = 46.0;
		Height = 34.0;
		Left = left;
		Top = top;
		WindowStartupLocation = WindowStartupLocation.Manual;
		WindowStyle = WindowStyle.None;
		ResizeMode = ResizeMode.NoResize;
		AllowsTransparency = true;
		Background = Brushes.Transparent;
		ShowInTaskbar = false;
		ShowActivated = false;
		Topmost = true;
		ToolTip = LocManager.CurrentLanguage == "ru" ? "Нажмите, чтобы развернуть. Перетащите к краю экрана, чтобы закрепить." : "Click to expand. Drag to a screen edge to snap.";

		_surface = new Border
		{
			Margin = new Thickness(2.0),
			CornerRadius = new CornerRadius(16.0),
			Background = new SolidColorBrush(Color.FromArgb(238, 31, 31, 31)),
			BorderBrush = new SolidColorBrush(Color.FromArgb(80, 255, 255, 255)),
			BorderThickness = new Thickness(1.0),
			Effect = new DropShadowEffect
			{
				BlurRadius = 10.0,
				ShadowDepth = 1.0,
				Opacity = 0.38
			},
			Child = BuildGrip()
		};
		Content = _surface;

		ContextMenu contextMenu = new ContextMenu();
		MenuItem restoreItem = new MenuItem { Header = LocManager.CurrentLanguage == "ru" ? "Развернуть" : "Expand" };
		restoreItem.Click += delegate { _mainWindow.RestoreFromCompactMode(); };
		MenuItem closeItem = new MenuItem { Header = LocManager.CurrentLanguage == "ru" ? "Закрыть лаунчер" : "Close launcher" };
		closeItem.Click += delegate { Application.Current.Shutdown(); };
		contextMenu.Items.Add(restoreItem);
		contextMenu.Items.Add(new Separator());
		contextMenu.Items.Add(closeItem);
		_surface.ContextMenu = contextMenu;

		MouseEnter += delegate
		{
			_surface.Background = new SolidColorBrush(Color.FromArgb(248, 44, 44, 44));
			_surface.BorderBrush = new SolidColorBrush(Color.FromArgb(125, 255, 255, 255));
		};
		MouseLeave += delegate
		{
			_surface.Background = new SolidColorBrush(Color.FromArgb(238, 31, 31, 31));
			_surface.BorderBrush = new SolidColorBrush(Color.FromArgb(80, 255, 255, 255));
		};
		MouseLeftButtonDown += CompactWindow_MouseLeftButtonDown;
		MouseMove += CompactWindow_MouseMove;
		MouseLeftButtonUp += CompactWindow_MouseLeftButtonUp;

		_fullscreenTimer = new DispatcherTimer(DispatcherPriority.Background)
		{
			Interval = TimeSpan.FromMilliseconds(250)
		};
		_fullscreenTimer.Tick += (_, _) => EvaluateFullscreenVisibility();
		Loaded += (_, _) =>
		{
			_fullscreenTimer.Start();
			EvaluateFullscreenVisibility();
		};
		StateChanged += (_, _) => RestoreIfSystemMinimized();
		Closed += (_, _) =>
		{
			_fullscreenTimer.Stop();
			BeginAnimation(OpacityProperty, null);
		};
	}

	protected override void OnSourceInitialized(EventArgs e)
	{
		base.OnSourceInitialized(e);
		HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)?.AddHook(HwndHook);
	}

	private nint HwndHook(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
	{
		if (SystemWindowBehavior.IsSystemMinimizeCommand(message, wParam))
		{
			handled = true;
		}
		return IntPtr.Zero;
	}

	private void RestoreIfSystemMinimized()
	{
		if (WindowState != WindowState.Minimized) return;
		Dispatcher.BeginInvoke(DispatcherPriority.Send, () =>
		{
			if (WindowState == WindowState.Minimized) SystemWindowBehavior.RestoreWithoutActivation(this);
		});
	}

	public void RefreshFullscreenBehavior()
	{
		_fullscreenSamples = 0;
		_windowedSamples = 0;
		if (!_mainWindow.Settings.HideCompactInFullscreen)
		{
			SetAutoHidden(false);
			return;
		}
		EvaluateFullscreenVisibility();
	}

	private void EvaluateFullscreenVisibility()
	{
		if (!_mainWindow.Settings.HideCompactInFullscreen)
		{
			_fullscreenSamples = 0;
			_windowedSamples = 0;
			SetAutoHidden(false);
			return;
		}

		bool fullscreen = IsFullscreenApplicationOnCapsuleMonitor();
		if (fullscreen)
		{
			_windowedSamples = 0;
			_fullscreenSamples++;
			if (_fullscreenSamples >= 2)
			{
				SetAutoHidden(true);
			}
		}
		else
		{
			_fullscreenSamples = 0;
			_windowedSamples++;
			if (_windowedSamples >= 2)
			{
				SetAutoHidden(false);
			}
		}
	}

	private bool IsFullscreenApplicationOnCapsuleMonitor()
	{
		try
		{
			nint foreground = GetForegroundWindow();
			nint capsule = new WindowInteropHelper(this).Handle;
			if (foreground == IntPtr.Zero || capsule == IntPtr.Zero || foreground == capsule || !IsWindowVisible(foreground) || IsIconic(foreground))
			{
				return false;
			}
			if (SystemWindowBehavior.IsDesktopWindow(foreground))
			{
				return false;
			}

			GetWindowThreadProcessId(foreground, out uint processId);
			if (processId == (uint)Environment.ProcessId)
			{
				return false;
			}

			nint foregroundMonitor = MonitorFromWindow(foreground, MonitorDefaultToNearest);
			nint capsuleMonitor = MonitorFromWindow(capsule, MonitorDefaultToNearest);
			if (foregroundMonitor == IntPtr.Zero || foregroundMonitor != capsuleMonitor)
			{
				return false;
			}

			MonitorInfo monitorInfo = new() { Size = Marshal.SizeOf<MonitorInfo>() };
			if (!GetMonitorInfo(foregroundMonitor, ref monitorInfo) || !TryGetVisibleWindowBounds(foreground, out NativeRect windowBounds))
			{
				return false;
			}

			Rect windowRect = new(windowBounds.Left, windowBounds.Top, windowBounds.Right - windowBounds.Left, windowBounds.Bottom - windowBounds.Top);
			Rect monitorRect = new(monitorInfo.Monitor.Left, monitorInfo.Monitor.Top, monitorInfo.Monitor.Right - monitorInfo.Monitor.Left, monitorInfo.Monitor.Bottom - monitorInfo.Monitor.Top);
			return CoversMonitorBounds(windowRect, monitorRect);
		}
		catch
		{
			return false;
		}
	}

	private static bool TryGetVisibleWindowBounds(nint window, out NativeRect bounds)
	{
		if (DwmGetWindowAttribute(window, DwmExtendedFrameBounds, out bounds, Marshal.SizeOf<NativeRect>()) == 0 && bounds.Right > bounds.Left && bounds.Bottom > bounds.Top)
		{
			return true;
		}
		return GetWindowRect(window, out bounds) && bounds.Right > bounds.Left && bounds.Bottom > bounds.Top;
	}

	private static bool CoversMonitorBounds(Rect windowBounds, Rect monitorBounds)
	{
		const double tolerance = 4.0;
		return Math.Abs(windowBounds.Left - monitorBounds.Left) <= tolerance &&
			Math.Abs(windowBounds.Top - monitorBounds.Top) <= tolerance &&
			Math.Abs(windowBounds.Right - monitorBounds.Right) <= tolerance &&
			Math.Abs(windowBounds.Bottom - monitorBounds.Bottom) <= tolerance;
	}

	private void SetAutoHidden(bool hidden)
	{
		if (_shouldBeAutoHidden == hidden)
		{
			return;
		}
		_shouldBeAutoHidden = hidden;
		_mainWindow.LogWindowEvent($"capsule-auto-hidden={hidden}; foreground={SystemWindowBehavior.DescribeForegroundWindow()}");
		IsHitTestVisible = !hidden;
		BeginAnimation(OpacityProperty, null);

		if (hidden)
		{
			DoubleAnimation fadeOut = new(Opacity, 0, TimeSpan.FromMilliseconds(120))
			{
				EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
			};
			fadeOut.Completed += (_, _) =>
			{
				if (!_shouldBeAutoHidden)
				{
					return;
				}
				SetNativeVisibility(false);
				BeginAnimation(OpacityProperty, null);
				Opacity = 1;
			};
			BeginAnimation(OpacityProperty, fadeOut);
			return;
		}

		if (_isNativeHidden)
		{
			Opacity = 0;
			SetNativeVisibility(true);
			DoubleAnimation fadeIn = new(0, 1, TimeSpan.FromMilliseconds(150))
			{
				EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
			};
			BeginAnimation(OpacityProperty, fadeIn);
		}
		else
		{
			Opacity = 1;
		}
	}

	private void SetNativeVisibility(bool visible)
	{
		nint handle = new WindowInteropHelper(this).Handle;
		if (handle == IntPtr.Zero)
		{
			return;
		}
		ShowWindow(handle, visible ? SwShowNoActivate : SwHide);
		_isNativeHidden = !visible;
	}

	private UIElement BuildGrip()
	{
		StackPanel lines = new StackPanel
		{
			Width = 17.0,
			VerticalAlignment = VerticalAlignment.Center,
			HorizontalAlignment = HorizontalAlignment.Center
		};
		for (int i = 0; i < 3; i++)
		{
			lines.Children.Add(new Border
			{
				Height = 1.5,
				Margin = new Thickness(0.0, 1.5, 0.0, 1.5),
				CornerRadius = new CornerRadius(1.0),
				Background = new SolidColorBrush(Color.FromArgb((byte)(205 - i * 25), 235, 235, 235))
			});
		}
		return lines;
	}

	private void CompactWindow_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
	{
		_mouseDownPosition = e.GetPosition(this);
		_wasDragged = false;
		CaptureMouse();
		e.Handled = true;
	}

	private void CompactWindow_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
	{
		if (e.LeftButton != MouseButtonState.Pressed || _wasDragged || _mainWindow.IsCompactPositionLocked)
		{
			return;
		}
		Point currentPosition = e.GetPosition(this);
		if (Math.Abs(currentPosition.X - _mouseDownPosition.X) < 4.0 &&
			Math.Abs(currentPosition.Y - _mouseDownPosition.Y) < 4.0)
		{
			return;
		}
		_wasDragged = true;
		ReleaseMouseCapture();
		DragMove();
		_mainWindow.SnapWindowToEdges(this);
		_mainWindow.SaveCompactPosition(Left, Top);
		e.Handled = true;
	}

	private void CompactWindow_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
	{
		if (IsMouseCaptured)
		{
			ReleaseMouseCapture();
		}
		if (!_wasDragged)
		{
			_mainWindow.RestoreFromCompactMode();
		}
		e.Handled = true;
	}
}
