using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace Flowdeck;

public sealed class CompactLauncherWindow : Window
{
	private readonly MainWindow _mainWindow;

	private readonly Border _surface;

	private Point _mouseDownPosition;

	private bool _wasDragged;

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
