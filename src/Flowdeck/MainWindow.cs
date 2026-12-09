using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Emoji.Wpf;
using Microsoft.Win32;

namespace Flowdeck;

public partial class MainWindow : Window, INotifyPropertyChanged
{
	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	public struct SHFILEINFO
	{
		public nint hIcon;

		public int iIcon;

		public uint dwAttributes;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
		public string szDisplayName;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
		public string szTypeName;
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct NativeRect
	{
		public int Left;
		public int Top;
		public int Right;
		public int Bottom;
	}

	private const uint SHOP_FILEPATH = 2u;

	private const int HOTKEY_ID = 9000;

	private NotifyIcon? trayIcon;

	private CompactLauncherWindow? compactWindow;

	private bool isInternalDrag;

	private bool _firstLoad = true;

	private string settingsFilePath;

	private string appsFilePath;

	private string savedDirectoryPath;

	private TabItemData? _selectedTab;

	private System.Windows.Point _dragStartPoint;

	private System.Windows.Point _tabDragStartPoint;

	private FrameworkElement? _dragSourceElement;

	private double _dragSourceOpacity = 1.0;

	private TabItemData? _dragSourceTab;

	private DropInsertionAdorner? _dropInsertionAdorner;

	private AdornerLayer? _dropAdornerLayer;

	private int _dropInsertionIndex = -1;

	private int _tabDropInsertionIndex = -1;

	private DropInsertionAdorner? _tabDropInsertionAdorner;

	private AdornerLayer? _tabDropAdornerLayer;

	private DispatcherTimer? _tabHoverTimer;

	private TabItemData? _tabHoverTarget;

	private TabHoverAdorner? _tabHoverAdorner;

	private AdornerLayer? _tabHoverAdornerLayer;

	private bool _dragCancelled;

	private const uint SHGFI_ICON = 256u;

	private const uint SHGFI_LARGEICON = 0u;

	private System.Windows.Controls.TextBox? searchBox;

	private System.Windows.Controls.TextBlock? _searchResultCount;

	private System.Windows.Controls.TextBlock? _searchEmptyState;

	private ScrollViewer? _tabsScroller;

	private System.Windows.Controls.Button? _layoutLockButton;

	private System.Windows.Controls.ContextMenu? _layoutLockMenu;

	private readonly Dictionary<TabItemData, FrameworkElement> _tabElements = new Dictionary<TabItemData, FrameworkElement>();

	private Border? _selectionBar;

	private System.Windows.Controls.Button? _selectionMoveButton;

	private System.Windows.Controls.Button? _selectionDeleteButton;

	private System.Windows.Controls.TextBlock? _selectionCountText;

	private readonly HashSet<AppItem> _selectedApps = new HashSet<AppItem>();

	private readonly Dictionary<AppItem, StackPanel> _appElements = new Dictionary<AppItem, StackPanel>();

	private AppItem? _selectionAnchor;

	private int _keyboardAppIndex = -1;

	private uint _registeredHotkeyModifier;

	private uint _registeredHotkeyKey;

	private string _hotkeyStatus = string.Empty;

	private bool _hotkeyRegistered;

	private bool _isApplyingWindowBounds;

	private readonly object _settingsSaveGate = new();

	private readonly DispatcherTimer _windowBoundsSaveTimer;

	private bool _isClosing;

	private int _lastGridColumnCount = -1;

	private int _snappedGridWidthPx = -1;

	private int _snappedGridHeightPx = -1;

	private TabItemData? _globalSearchTab;

	private TabItemData? _tabBeforeGlobalSearch;

	private bool _isUpdatingGlobalSearch;

	private TextPointer? _savedNoteSelectionStart;

	private TextPointer? _savedNoteSelectionEnd;

	private bool _restoringNoteSelection;

	private bool _normalizingNoteDocument;

	private IReadOnlyList<AppItem> _windowsApps = Array.Empty<AppItem>();

	private DateTime _windowsAppsRefreshAfter;

	private bool _windowsAppsRefreshing;

	private readonly Dictionary<AppItem, TabItemData> _globalSearchSources = new Dictionary<AppItem, TabItemData>();

	public ObservableCollection<TabItemData> Tabs { get; set; }

	public AppSettings Settings { get; set; }

	public string HotkeyStatus => _hotkeyStatus;

	private bool IsWindowSizeLocked => Settings.LayoutLockEnabled && Settings.LockWindowSize;

	private bool IsWindowPositionLocked => Settings.LayoutLockEnabled && Settings.LockWindowPosition;

	private bool IsItemOrderLocked => Settings.LayoutLockEnabled && Settings.LockItemOrder;

	private bool IsStructureLocked => Settings.LayoutLockEnabled && Settings.LockStructure;

	public bool IsCompactPositionLocked => IsWindowPositionLocked;

	public TabItemData? SelectedTab
	{
		get
		{
			return _selectedTab;
		}
		set
		{
			if (!ReferenceEquals(_selectedTab, value) && !_isUpdatingGlobalSearch)
			{
				ClearSelection();
				SetKeyboardFocusedApp(-1);
			}
			_selectedTab = value;
			if (_selectedTab != null && _selectedTab.TabType == TabType.Shortcuts && !_selectedTab.IsListView)
			{
				_selectedTab.IsGridView = true;
			}
			this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("SelectedTab"));
			RefreshTabVisuals();
			if (!_isUpdatingGlobalSearch)
			{
				Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(ApplySearchFilter));
			}
		}
	}

	public event PropertyChangedEventHandler? PropertyChanged;

	[DllImport("user32.dll")]
	private static extern bool RegisterHotKey(nint hWnd, int id, uint fsModifiers, uint vk);

	[DllImport("user32.dll")]
	private static extern bool UnregisterHotKey(nint hWnd, int id);

	[DllImport("shell32.dll", CharSet = CharSet.Unicode)]
	private static extern int PickIconDlg(nint hwndOwner, StringBuilder pszIconPath, uint cchIconPath, ref int piIconIndex);

	[DllImport("shell32.dll", CharSet = CharSet.Auto)]
	private static extern uint ExtractIconEx(string szFileName, int nIconIndex, out nint phiconLarge, out nint phiconSmall, uint nIcons);

	[DllImport("User32.dll", CharSet = CharSet.Auto)]
	private static extern uint PrivateExtractIcons(string lpszFile, int nIconIndex, int cxIcon, int cyIcon, nint[] phicon, nint[] piconid, uint nIcons, uint flags);

	[DllImport("shell32.dll", CharSet = CharSet.Unicode)]
	private static extern bool SHObjectProperties(nint hwnd, uint shopObjectType, string pszObjectName, string? pszPropertyPage);

	private string GetAppDirectory()
	{
		try
		{
			string text = Process.GetCurrentProcess().MainModule?.FileName;
			if (!string.IsNullOrEmpty(text))
			{
				string directoryName = Path.GetDirectoryName(text);
				if (!string.IsNullOrEmpty(directoryName))
				{
					return directoryName;
				}
			}
		}
		catch
		{
		}
		return AppDomain.CurrentDomain.BaseDirectory;
	}

	private static void PrepareSavedDirectory(string appDirectory, string savedDirectory)
	{
		Directory.CreateDirectory(savedDirectory);
		foreach (string fileName in new[] { "apps_config.json", "launcher_settings.json" })
		{
			string oldPath = Path.Combine(appDirectory, fileName);
			string newPath = Path.Combine(savedDirectory, fileName);
			if (File.Exists(oldPath) && !File.Exists(newPath))
			{
				File.Copy(oldPath, newPath, overwrite: false);
			}
		}
		foreach (string directoryName in new[] { "Backups", "ProfileIcons" })
		{
			string oldDirectory = Path.Combine(appDirectory, directoryName);
			string newDirectory = Path.Combine(savedDirectory, directoryName);
			if (!Directory.Exists(oldDirectory) || Directory.Exists(newDirectory)) continue;
			try { Directory.Move(oldDirectory, newDirectory); }
			catch
			{
				Directory.CreateDirectory(newDirectory);
				foreach (string file in Directory.GetFiles(oldDirectory, "*", SearchOption.AllDirectories))
				{
					string relative = Path.GetRelativePath(oldDirectory, file);
					string destination = Path.Combine(newDirectory, relative);
					Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
					if (!File.Exists(destination)) File.Copy(file, destination);
				}
			}
		}
	}

	public MainWindow()
	{
		string appDirectory = GetAppDirectory();
		savedDirectoryPath = Path.Combine(appDirectory, "saved");
		PrepareSavedDirectory(appDirectory, savedDirectoryPath);
		settingsFilePath = Path.Combine(savedDirectoryPath, "launcher_settings.json");
		appsFilePath = Path.Combine(savedDirectoryPath, "apps_config.json");
		Tabs = new ObservableCollection<TabItemData>();
		Settings = new AppSettings();
		LoadSettings();
		LocManager.SetLanguage(Settings.Language);
		InitializeComponent();
		NotesEditor.AddHandler(System.Windows.Controls.Primitives.ToggleButton.CheckedEvent, new RoutedEventHandler(NotesTaskCheckChanged));
		NotesEditor.AddHandler(System.Windows.Controls.Primitives.ToggleButton.UncheckedEvent, new RoutedEventHandler(NotesTaskCheckChanged));
		InstallWindowOverlay();
		AddHeaderControls();
		ConfigureItemsPresentation();
		base.DataContext = this;
		ApplyLayoutLockState(save: false);
		base.Topmost = Settings.IsAlwaysOnTop;
		ApplyWindowBounds();
		_windowBoundsSaveTimer = new DispatcherTimer(DispatcherPriority.Background)
		{
			Interval = TimeSpan.FromMilliseconds(450)
		};
		_windowBoundsSaveTimer.Tick += (_, _) =>
		{
			_windowBoundsSaveTimer.Stop();
			if (!_isClosing) SaveWindowBounds();
		};
		base.SizeChanged += delegate
		{
			UpdateAdaptiveLayout();
			ScheduleWindowBoundsSave();
		};
		base.LocationChanged += (_, _) => ScheduleWindowBoundsSave();
		base.StateChanged += (_, _) =>
		{
			RestoreIfSystemMinimized();
			ScheduleWindowBoundsSave();
		};
		if (Settings.RunAsAdmin && !IsAdministrator())
		{
			RestartAsAdmin();
		}
		if (IsAdministrator())
		{
			RestartAdminMenuItem.SetResourceReference(HeaderedItemsControl.HeaderProperty, "Loc_MenuRestartNormal");
		}
		else
		{
			RestartAdminMenuItem.SetResourceReference(HeaderedItemsControl.HeaderProperty, "Loc_MenuRestartAdmin");
		}
		LoadApps();
		if (Tabs.Count == 0)
		{
			TabItemData tabItemData = new TabItemData
			{
				Name = "Main",
				TabType = TabType.Shortcuts
			};
			Tabs.Add(tabItemData);
			SelectedTab = tabItemData;
		}
		else if (SelectedTab == null)
		{
			SelectedTab = Tabs[0];
		}
		SetupTrayIcon();
		UpdateAdaptiveLayout();
	}

	private void Window_Loaded(object sender, RoutedEventArgs e)
	{
		UpdateAdaptiveLayout();
		SnapWindowToEdges(this);
		if (Settings.StartMinimized && _firstLoad)
		{
			Hide();
		}
		_firstLoad = false;
	}

	private void AddTabBtn_Click(object sender, RoutedEventArgs e)
	{
		if (IsStructureLocked) return;
		AddTabDialog addTabDialog = new AddTabDialog();
		if (addTabDialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(addTabDialog.InputValue))
		{
			TabItemData tabItemData = new TabItemData
			{
				Name = addTabDialog.InputValue,
				TabType = addTabDialog.SelectedTabType
			};
			Tabs.Add(tabItemData);
			SelectedTab = tabItemData;
			SaveApps();
		}
	}

	private void Tab_MouseDown(object sender, MouseButtonEventArgs e)
	{
		if (IsStructureLocked) return;
		if (e.ClickCount == 2 && sender is FrameworkElement { DataContext: TabItemData dataContext })
		{
			InputDialog inputDialog = new InputDialog(LocManager.GetString("Loc_RenameTab"), "", dataContext.Name);
			if (inputDialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(inputDialog.InputValue))
			{
				dataContext.Name = inputDialog.InputValue;
				SaveApps();
			}
		}
	}

	private void RenameTab_Click(object sender, RoutedEventArgs e)
	{
		if (IsStructureLocked) return;
		if (sender is MenuItem { DataContext: TabItemData dataContext })
		{
			InputDialog inputDialog = new InputDialog(LocManager.GetString("Loc_RenameTab"), "", dataContext.Name);
			if (inputDialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(inputDialog.InputValue))
			{
				dataContext.Name = inputDialog.InputValue;
				SaveApps();
			}
		}
	}

	private void DeleteTab_Click(object sender, RoutedEventArgs e)
	{
		if (IsStructureLocked) return;
		if (!(sender is MenuItem { DataContext: TabItemData dataContext }))
		{
			return;
		}
		if (Tabs.Count <= 1)
		{
			System.Windows.MessageBox.Show(LocManager.GetString("Loc_MsgCantDeleteTab"), "Error", MessageBoxButton.OK, MessageBoxImage.Exclamation);
		}
		else if (System.Windows.MessageBox.Show(LocManager.GetString("Loc_MsgConfirmDeleteTab") + " '" + dataContext.Name + "'?", "Confirm", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
		{
			CreateConfigurationBackup("before-tab-delete");
			Tabs.Remove(dataContext);
			if (SelectedTab == dataContext)
			{
				SelectedTab = Tabs[0];
			}
			SaveApps();
		}
	}

	private void ViewIcons_Click(object sender, RoutedEventArgs e)
	{
		if (sender is MenuItem { DataContext: TabItemData dataContext })
		{
			dataContext.IsListView = false;
			dataContext.IsGridView = false;
			SaveApps();
		}
	}

	private void ViewGrid_Click(object sender, RoutedEventArgs e)
	{
		if (sender is MenuItem { DataContext: TabItemData dataContext })
		{
			dataContext.IsListView = false;
			dataContext.IsGridView = true;
			SaveApps();
		}
	}

	private void ViewList_Click(object sender, RoutedEventArgs e)
	{
		if (sender is MenuItem { DataContext: TabItemData dataContext })
		{
			dataContext.IsListView = true;
			dataContext.IsGridView = false;
			SaveApps();
		}
	}

	private void Tab_PreviewMouseDown(object sender, MouseButtonEventArgs e)
	{
		_tabDragStartPoint = e.GetPosition(null);
	}

	private void Tab_PreviewMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
	{
		if (e.LeftButton == MouseButtonState.Pressed && !IsItemOrderLocked)
		{
			System.Windows.Point position = e.GetPosition(null);
			Vector vector = _tabDragStartPoint - position;
			if ((Math.Abs(vector.X) > SystemParameters.MinimumHorizontalDragDistance || Math.Abs(vector.Y) > SystemParameters.MinimumVerticalDragDistance) && sender is FrameworkElement { DataContext: TabItemData dataContext } frameworkElement)
			{
				System.Windows.DataObject dataObject = new System.Windows.DataObject();
				dataObject.SetData("LauncherTabItem", dataContext);
				isInternalDrag = true;
				_dragCancelled = false;
				System.Windows.QueryContinueDragEventHandler cancelHandler = (_, args) => _dragCancelled |= args.EscapePressed;
				frameworkElement.QueryContinueDrag += cancelHandler;
				try
				{
					DragDrop.DoDragDrop(frameworkElement, dataObject, System.Windows.DragDropEffects.Move);
				}
				finally
				{
					frameworkElement.QueryContinueDrag -= cancelHandler;
					if (!_dragCancelled && _tabDropInsertionIndex >= 0 && IsPointerInsideWindow())
					{
						CompleteTabMove(dataContext, _tabDropInsertionIndex);
					}
					ClearTabOrderCue();
					CancelTabHover();
					isInternalDrag = false;
				}
			}
		}
	}

	private void AppIcon_PreviewMouseDown(object sender, MouseButtonEventArgs e)
	{
		_dragStartPoint = e.GetPosition(null);
	}

	private void AppIcon_MouseDown(object sender, MouseButtonEventArgs e)
	{
		if (IsStructureLocked) return;
		if (e.ClickCount == 2 && sender is FrameworkElement { DataContext: AppItem { IsSeparator: not false } dataContext })
		{
			InputDialog inputDialog = new InputDialog(LocManager.CurrentLanguage == "ru" ? "Переименовать разделитель" : "Rename divider", "", dataContext.Name);
			if (inputDialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(inputDialog.InputValue))
			{
				dataContext.Name = inputDialog.InputValue;
				SaveApps();
			}
			e.Handled = true;
		}
	}

	private void AppIcon_PreviewMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
	{
		if (e.LeftButton != MouseButtonState.Pressed || IsItemOrderLocked || IsGlobalSearchActive)
		{
			return;
		}
		System.Windows.Point position = e.GetPosition(null);
		Vector vector = _dragStartPoint - position;
		if ((!(Math.Abs(vector.X) > SystemParameters.MinimumHorizontalDragDistance) && !(Math.Abs(vector.Y) > SystemParameters.MinimumVerticalDragDistance)) || !(sender is FrameworkElement { DataContext: AppItem dataContext } frameworkElement))
		{
			return;
		}
		System.Windows.DataObject dataObject = new System.Windows.DataObject();
		if (!dataContext.IsSeparator && !dataContext.IsLink)
		{
			string text = CreateShortcutFile(dataContext, Path.GetTempPath());
			if (!string.IsNullOrEmpty(text))
			{
				dataObject.SetData(System.Windows.DataFormats.FileDrop, new string[1] { text });
			}
		}
		dataObject.SetData("LauncherAppItem", dataContext);
		isInternalDrag = true;
		_dragCancelled = false;
		_dragSourceTab = SelectedTab;
		_dragSourceElement = frameworkElement;
		_dragSourceOpacity = frameworkElement.Opacity;
		if (frameworkElement is StackPanel dragPanel) AnimateIconScale(dragPanel, isHovered: false);
		frameworkElement.BeginAnimation(OpacityProperty, new DoubleAnimation(0.45, TimeSpan.FromMilliseconds(110)));
		System.Windows.QueryContinueDragEventHandler cancelHandler = (_, args) => _dragCancelled |= args.EscapePressed;
		frameworkElement.QueryContinueDrag += cancelHandler;
		try
		{
			DragDrop.DoDragDrop(frameworkElement, dataObject, System.Windows.DragDropEffects.Copy | System.Windows.DragDropEffects.Move | System.Windows.DragDropEffects.Link);
		}
		finally
		{
			frameworkElement.QueryContinueDrag -= cancelHandler;
			if (!_dragCancelled && _dropInsertionIndex >= 0 && IsPointerInsideWindow())
			{
				CompleteAppMove(dataContext, _dropInsertionIndex);
			}
			ClearDropCue();
			frameworkElement.BeginAnimation(OpacityProperty, null);
			frameworkElement.Opacity = _dragSourceOpacity;
			_dragSourceElement = null;
			_dragSourceTab = null;
			ClearTabOrderCue();
			CancelTabHover();
			isInternalDrag = false;
		}
	}

	private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
	{
		ModifierKeys modifiers = Keyboard.Modifiers;
		if ((modifiers & ModifierKeys.Control) != 0 && e.Key == Key.F)
		{
			searchBox?.Focus();
			searchBox?.SelectAll();
			e.Handled = true;
			return;
		}
		if ((modifiers & ModifierKeys.Control) != 0 && e.Key == Key.Tab)
		{
			SwitchTab((modifiers & ModifierKeys.Shift) != 0 ? -1 : 1);
			e.Handled = true;
			return;
		}
		if ((modifiers & ModifierKeys.Alt) != 0)
		{
			int tabIndex = e.SystemKey >= Key.D1 && e.SystemKey <= Key.D9 ? (int)e.SystemKey - (int)Key.D1 :
				e.SystemKey >= Key.NumPad1 && e.SystemKey <= Key.NumPad9 ? (int)e.SystemKey - (int)Key.NumPad1 : -1;
			if (tabIndex >= 0 && tabIndex < Tabs.Count)
			{
				if (!string.IsNullOrEmpty(searchBox?.Text))
				{
					searchBox.Clear();
				}
				SelectedTab = Tabs[tabIndex];
				e.Handled = true;
				return;
			}
		}
		bool isSearchInput = ReferenceEquals(e.OriginalSource, searchBox);
		if (e.OriginalSource is System.Windows.Controls.Primitives.TextBoxBase && !isSearchInput)
		{
			return;
		}
		if (e.Key == Key.Escape)
		{
			if (!string.IsNullOrEmpty(searchBox?.Text))
			{
				searchBox.Clear();
			}
			else if (_selectedApps.Count > 0)
			{
				ClearSelection();
			}
			else
			{
				SetKeyboardFocusedApp(-1);
			}
			e.Handled = true;
			return;
		}
		List<AppItem> visible = GetVisibleSelectableApps();
		if (visible.Count == 0)
		{
			return;
		}
		if (e.Key == Key.Enter)
		{
			int index = _keyboardAppIndex >= 0 ? _keyboardAppIndex : 0;
			LaunchApp(visible[Math.Clamp(index, 0, visible.Count - 1)]);
			e.Handled = true;
			return;
		}
		int columns = SelectedTab?.IsListView == true ? 1 : Math.Max(1, (int)Math.Floor(Math.Max(1.0, IconsList.ActualWidth) / Math.Max(1.0, Settings.GridColumnWidth)));
		int delta = e.Key switch
		{
			Key.Left => -1,
			Key.Right => 1,
			Key.Up => -columns,
			Key.Down => columns,
			_ => 0
		};
		if (delta != 0)
		{
			int current = _keyboardAppIndex < 0 ? (delta > 0 ? -1 : 0) : _keyboardAppIndex;
			SetKeyboardFocusedApp(Math.Clamp(current + delta, 0, visible.Count - 1));
			e.Handled = true;
		}
	}

	private void SwitchTab(int direction)
	{
		if (Tabs.Count == 0)
		{
			return;
		}
		if (!string.IsNullOrEmpty(searchBox?.Text))
		{
			searchBox.Clear();
		}
		int current = Math.Max(0, Tabs.IndexOf(SelectedTab));
		SelectedTab = Tabs[(current + direction + Tabs.Count) % Tabs.Count];
	}

	private void InstallWindowOverlay()
	{
		if (Content is not UIElement originalContent)
		{
			return;
		}
		Content = null;
		Grid shell = new Grid();
		shell.Children.Add(originalContent);
		_searchEmptyState = new System.Windows.Controls.TextBlock
		{
			Text = LocManager.GetString("Search_NoResults"),
			Foreground = new SolidColorBrush(System.Windows.Media.Color.FromArgb(185, 225, 228, 233)),
			FontFamily = new System.Windows.Media.FontFamily("Segoe UI Variable Text, Segoe UI"),
			FontSize = 15,
			HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(20, 46, 20, 20),
			Visibility = Visibility.Collapsed,
			IsHitTestVisible = false
		};
		System.Windows.Controls.Panel.SetZIndex(_searchEmptyState, 800);
		shell.Children.Add(_searchEmptyState);

		_selectionCountText = new System.Windows.Controls.TextBlock
		{
			Foreground = System.Windows.Media.Brushes.White,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(4, 0, 18, 0),
			FontWeight = FontWeights.SemiBold
		};
		StackPanel actions = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
		actions.Children.Add(_selectionCountText);
		_selectionMoveButton = CreateOverlayButton(LocManager.GetString("Selection_Move"));
		_selectionMoveButton.Click += MoveSelection_Click;
		_selectionDeleteButton = CreateOverlayButton(LocManager.GetString("Selection_Delete"));
		_selectionDeleteButton.Click += DeleteSelection_Click;
		System.Windows.Controls.Button clear = CreateOverlayButton(LocManager.GetString("Selection_Clear"));
		clear.Click += (_, _) => ClearSelection();
		actions.Children.Add(_selectionMoveButton);
		actions.Children.Add(_selectionDeleteButton);
		actions.Children.Add(clear);
		_selectionBar = new Border
		{
			Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(245, 37, 41, 48)),
			BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(150, 103, 109, 119)),
			BorderThickness = new Thickness(1),
			CornerRadius = new CornerRadius(11),
			Padding = new Thickness(10, 7, 10, 7),
			Margin = new Thickness(14),
			HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Bottom,
			Child = actions,
			Visibility = Visibility.Collapsed
		};
		System.Windows.Controls.Panel.SetZIndex(_selectionBar, 900);
		shell.Children.Add(_selectionBar);
		Content = shell;
	}

	private static System.Windows.Controls.Button CreateOverlayButton(string text)
	{
		return new System.Windows.Controls.Button
		{
			Content = text,
			MinWidth = 82,
			Height = 30,
			Margin = new Thickness(4, 0, 0, 0),
			Padding = new Thickness(11, 3, 11, 3),
			Foreground = System.Windows.Media.Brushes.White,
			Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(57, 62, 71)),
			BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(89, 95, 105))
		};
	}

	private void UpdateSelectionUi()
	{
		RefreshAppVisualStates();
		if (_selectionBar == null || _selectionCountText == null)
		{
			return;
		}
		_selectionCountText.Text = string.Format(LocManager.GetString("Selection_Count"), _selectedApps.Count);
		if (_selectionMoveButton != null) _selectionMoveButton.Visibility = IsItemOrderLocked ? Visibility.Collapsed : Visibility.Visible;
		if (_selectionDeleteButton != null) _selectionDeleteButton.Visibility = IsStructureLocked ? Visibility.Collapsed : Visibility.Visible;
		_selectionBar.Visibility = _selectedApps.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
	}

	private void MoveSelection_Click(object sender, RoutedEventArgs e)
	{
		if (IsItemOrderLocked) return;
		if (sender is not System.Windows.Controls.Button button)
		{
			return;
		}
		System.Windows.Controls.ContextMenu menu = new System.Windows.Controls.ContextMenu
		{
			Style = TryFindResource("NoteFormatContextMenu") as Style
		};
		foreach (TabItemData tab in Tabs.Where(tab => tab.TabType == TabType.Shortcuts))
		{
			MenuItem item = new MenuItem { Header = tab.Name, DataContext = tab };
			item.Click += (_, _) => MoveSelectedApps(tab);
			menu.Items.Add(item);
		}
		button.ContextMenu = menu;
		menu.PlacementTarget = button;
		menu.IsOpen = true;
	}

	private void MoveSelectedApps(TabItemData targetTab)
	{
		List<AppItem> ordered = Tabs.SelectMany(tab => tab.Apps).Where(app => _selectedApps.Contains(app)).ToList();
		foreach (AppItem app in ordered)
		{
			TabItemData? source = Tabs.FirstOrDefault(tab => tab.Apps.Contains(app));
			if (source == null || ReferenceEquals(source, targetTab))
			{
				continue;
			}
			source.Apps.Remove(app);
			targetTab.Apps.Add(app);
		}
		SaveApps();
		ClearSelection();
		if (IsGlobalSearchActive)
		{
			ApplySearchFilter();
		}
	}

	private void DeleteSelection_Click(object sender, RoutedEventArgs e)
	{
		if (IsStructureLocked) return;
		if (_selectedApps.Count == 0)
		{
			return;
		}
		MessageBoxResult result = System.Windows.MessageBox.Show(
			string.Format(LocManager.GetString("Selection_DeleteConfirm"), _selectedApps.Count),
			LocManager.GetString("Selection_Delete"),
			MessageBoxButton.YesNo,
			MessageBoxImage.Question);
		if (result != MessageBoxResult.Yes)
		{
			return;
		}
		CreateConfigurationBackup("before-bulk-delete");
		foreach (TabItemData tab in Tabs)
		{
			foreach (AppItem app in tab.Apps.Where(app => _selectedApps.Contains(app)).ToArray())
			{
				tab.Apps.Remove(app);
			}
		}
		SaveApps();
		ClearSelection();
		if (IsGlobalSearchActive)
		{
			ApplySearchFilter();
		}
	}

	private bool IsPointerInsideWindow()
	{
		System.Windows.Point point = Mouse.GetPosition(this);
		return point.X >= 0 && point.Y >= 0 && point.X <= ActualWidth && point.Y <= ActualHeight;
	}

	private void AppIcon_Drop(object sender, System.Windows.DragEventArgs e)
	{
		if ((isInternalDrag && IsItemOrderLocked) || (!isInternalDrag && IsStructureLocked))
		{
			ClearDropCue(); e.Effects = System.Windows.DragDropEffects.None; e.Handled = true; return;
		}
		if (IsGlobalSearchActive)
		{
			e.Effects = System.Windows.DragDropEffects.None;
			e.Handled = true;
			return;
		}
		int insertionIndex = _dropInsertionIndex;
		ClearDropCue();
		if (SelectedTab == null)
		{
			return;
		}
		if (e.Data.GetDataPresent("LauncherAppItem") && e.Data.GetData("LauncherAppItem") is AppItem appItem)
		{
			CompleteAppMove(appItem, insertionIndex);
		}
		else if (!isInternalDrag && e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop) && e.Data.GetData(System.Windows.DataFormats.FileDrop) is string[] files && SelectedTab.TabType != TabType.Notes)
		{
			int nextIndex = insertionIndex >= 0 ? insertionIndex : SelectedTab.Apps.Count;
			foreach (string filePath in files)
			{
				if (AddApp(filePath, nextIndex))
				{
					nextIndex++;
				}
			}
		}
		e.Handled = true;
	}

	private void Tab_Drop(object sender, System.Windows.DragEventArgs e)
	{
		TabItemData? targetTab = (sender as FrameworkElement)?.DataContext as TabItemData;
		bool externalNotesDrop = !isInternalDrag && targetTab?.TabType == TabType.Notes;
		if ((isInternalDrag && IsItemOrderLocked) || (!isInternalDrag && IsStructureLocked && !externalNotesDrop))
		{
			ClearDropCue(); ClearTabOrderCue(); CancelTabHover(); e.Effects = System.Windows.DragDropEffects.None; e.Handled = true; return;
		}
		CancelTabHover();
		if (!isInternalDrag && targetTab != null && e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop) && e.Data.GetData(System.Windows.DataFormats.FileDrop) is string[] droppedFiles)
		{
			ClearDropCue();
			ClearTabOrderCue();
			if (targetTab.TabType == TabType.Notes)
			{
				string text = string.Join(Environment.NewLine, droppedFiles.Select(GetActualPath));
				if (!string.IsNullOrEmpty(targetTab.NoteContent) && !targetTab.NoteContent.EndsWith(Environment.NewLine))
				{
					targetTab.NoteContent += Environment.NewLine;
				}
				targetTab.NoteContent += text + Environment.NewLine;
				SaveApps();
			}
			else
			{
				foreach (string file in droppedFiles)
				{
					AddApp(file, targetTab);
				}
			}
			e.Effects = System.Windows.DragDropEffects.Copy;
			e.Handled = true;
			return;
		}
		if (e.Data.GetDataPresent("LauncherTabItem"))
		{
			int insertionIndex = _tabDropInsertionIndex;
			ClearTabOrderCue();
			TabItemData tabItemData = e.Data.GetData("LauncherTabItem") as TabItemData;
			if (tabItemData != null && insertionIndex >= 0)
			{
				CompleteTabMove(tabItemData, insertionIndex);
			}
			e.Handled = true;
		}
		else
		{
			if (!e.Data.GetDataPresent("LauncherAppItem"))
			{
				return;
			}
			AppItem appItem = e.Data.GetData("LauncherAppItem") as AppItem;
			TabItemData tabItemData3 = targetTab;
			TabItemData? sourceTab = _dragSourceTab ?? Tabs.FirstOrDefault(tab => appItem != null && tab.Apps.Contains(appItem));
			if (appItem != null && tabItemData3 != null && sourceTab != null && tabItemData3 != sourceTab)
			{
				if (tabItemData3.TabType == TabType.Notes)
				{
					string filePath = appItem.FilePath;
					if (!string.IsNullOrEmpty(tabItemData3.NoteContent) && !tabItemData3.NoteContent.EndsWith(Environment.NewLine) && tabItemData3.NoteContent.Length > 0)
					{
						tabItemData3.NoteContent += Environment.NewLine;
					}
					tabItemData3.NoteContent = tabItemData3.NoteContent + filePath + Environment.NewLine;
					SaveApps();
				}
				else if (sourceTab.Apps.Contains(appItem))
				{
					sourceTab.Apps.Remove(appItem);
					tabItemData3.Apps.Add(appItem);
					SelectedTab = tabItemData3;
					SaveApps();
				}
			}
			e.Handled = true;
		}
	}

	private string CreateShortcutFile(AppItem app, string outputDirectory)
	{
		if (app.IsSeparator || app.IsLink)
		{
			return string.Empty;
		}
		try
		{
			string text = app.Name;
			if (string.IsNullOrWhiteSpace(text))
			{
				text = Path.GetFileNameWithoutExtension(app.FilePath);
			}
			if (string.IsNullOrWhiteSpace(text))
			{
				text = "Shortcut";
			}
			char[] invalidFileNameChars = Path.GetInvalidFileNameChars();
			foreach (char c in invalidFileNameChars)
			{
				text = text.Replace(c.ToString(), "");
			}
			string text2 = Path.Combine(outputDirectory, text + ".lnk");
			Type typeFromProgID = Type.GetTypeFromProgID("WScript.Shell");
			if (typeFromProgID == null)
			{
				return string.Empty;
			}
			dynamic val = Activator.CreateInstance(typeFromProgID);
			dynamic val2 = val.CreateShortcut(text2);
			val2.TargetPath = app.FilePath;
			new ShortcutLaunchOptions(app.Arguments, app.WorkingDirectory, app.LaunchMinimized)
				.Write((object)val2, Path.GetDirectoryName(app.FilePath) ?? string.Empty);
			string text3 = app.CustomIconPath;
			int value = app.CustomIconIndex;
			if (!string.IsNullOrWhiteSpace(text3) && text3.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) && File.Exists(text3))
			{
				try
				{
					dynamic val3 = val.CreateShortcut(text3);
					string text4 = val3.IconLocation;
					if (!string.IsNullOrWhiteSpace(text4) && text4.Contains(","))
					{
						string[] array = text4.Split(',');
						text3 = array[0].Trim();
						if (array.Length > 1 && int.TryParse(array[1].Trim(), out var result))
						{
							value = result;
						}
					}
					else
					{
						text3 = val3.TargetPath;
						value = 0;
					}
				}
				catch
				{
				}
			}
			if (!string.IsNullOrWhiteSpace(text3))
			{
				text3 = Environment.ExpandEnvironmentVariables(text3);
			}
			if (!string.IsNullOrWhiteSpace(text3) && (text3.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || text3.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) || text3.EndsWith(".ico", StringComparison.OrdinalIgnoreCase)))
			{
				val2.IconLocation = $"{text3}, {value}";
			}
			else if (app.FilePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
			{
				val2.IconLocation = app.FilePath + ", 0";
			}
			val2.Save();
			Marshal.FinalReleaseComObject(val);
			return text2;
		}
		catch
		{
			return string.Empty;
		}
	}

	private string GetActualPath(string path)
	{
		if (string.IsNullOrWhiteSpace(path))
		{
			return path;
		}
		if (path.EndsWith(".url", StringComparison.OrdinalIgnoreCase))
		{
			try
			{
				string[] array = File.ReadAllLines(path);
				foreach (string text in array)
				{
					if (text.StartsWith("URL=", StringComparison.OrdinalIgnoreCase))
					{
						return text.Substring(4).Trim();
					}
				}
			}
			catch
			{
			}
		}
		else if (path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
		{
			return ResolveShortcut(path);
		}
		return path;
	}

	private string ResolveShortcut(string lnkPath)
	{
		try
		{
			Type typeFromProgID = Type.GetTypeFromProgID("WScript.Shell");
			if (typeFromProgID != null)
			{
				dynamic val = Activator.CreateInstance(typeFromProgID);
				dynamic val2 = val.CreateShortcut(lnkPath);
				string text = val2.TargetPath;
				Marshal.FinalReleaseComObject(val);
				if (!string.IsNullOrWhiteSpace(text))
				{
					return text;
				}
			}
		}
		catch
		{
		}
		return lnkPath;
	}

	private void MenuRenameApp_Click(object sender, RoutedEventArgs e)
	{
		if (IsStructureLocked) return;
		if (!(sender is MenuItem { DataContext: AppItem dataContext }))
		{
			return;
		}
		if (dataContext.IsLink)
		{
			LinkDialog linkDialog = new LinkDialog(dataContext.Name, dataContext.FilePath);
			if (linkDialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(linkDialog.LinkUrl))
			{
				dataContext.Name = linkDialog.LinkName;
				dataContext.FilePath = linkDialog.LinkUrl;
				SaveApps();
			}
		}
		else
		{
			InputDialog inputDialog = new InputDialog(LocManager.GetString("Loc_AppRename"), "", dataContext.Name);
			if (inputDialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(inputDialog.InputValue))
			{
				dataContext.Name = inputDialog.InputValue;
				SaveApps();
			}
		}
	}

	private void MenuAddSeparator_Click(object sender, RoutedEventArgs e)
	{
		if (IsStructureLocked) return;
		TabItemData? destinationTab = IsGlobalSearchActive ? _tabBeforeGlobalSearch : SelectedTab;
		if (destinationTab != null && destinationTab.TabType != TabType.Notes)
		{
			InputDialog inputDialog = new InputDialog(LocManager.CurrentLanguage == "ru" ? "Название разделителя" : "Divider name", LocManager.CurrentLanguage == "ru" ? "Введите имя разделителя:" : "Enter divider name:", LocManager.CurrentLanguage == "ru" ? "Разделитель" : "Divider");
			if (inputDialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(inputDialog.InputValue))
			{
				AppItem item = new AppItem
				{
					Name = inputDialog.InputValue,
					IsSeparator = true
				};
				destinationTab.Apps.Add(item);
				SaveApps();
				if (IsGlobalSearchActive)
				{
					ApplySearchFilter();
				}
			}
		}
	}

	private void MenuAddLink_Click(object sender, RoutedEventArgs e)
	{
		if (IsStructureLocked) return;
		TabItemData? destinationTab = IsGlobalSearchActive ? _tabBeforeGlobalSearch : SelectedTab;
		if (destinationTab != null && destinationTab.TabType != TabType.Notes)
		{
			LinkDialog linkDialog = new LinkDialog("", "https://");
			if (linkDialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(linkDialog.LinkUrl))
			{
				AppItem appItem = new AppItem
				{
					FilePath = linkDialog.LinkUrl,
					Name = (string.IsNullOrWhiteSpace(linkDialog.LinkName) ? (LocManager.CurrentLanguage == "ru" ? "Ссылка" : "Link") : linkDialog.LinkName),
					CustomIconPath = Path.Combine(Environment.SystemDirectory, "url.dll"),
					CustomIconIndex = 0,
					MaxLabelLength = Settings.MaxLabelLength,
					MaxLabelLengthList = Settings.MaxLabelLengthList,
					IconTwoLines = Settings.IconTwoLines,
					ListTwoLines = Settings.ListTwoLines,
					IsLink = true
				};
				appItem.IconSource = GetIconFromPath(appItem.CustomIconPath, appItem.CustomIconIndex);
				destinationTab.Apps.Add(appItem);
				SaveApps();
				if (IsGlobalSearchActive)
				{
					ApplySearchFilter();
				}
			}
		}
	}

	private void MenuChangeIcon_Click(object sender, RoutedEventArgs e)
	{
		if (IsStructureLocked) return;
		if (!(sender is MenuItem { DataContext: AppItem { IsSeparator: false } dataContext }))
		{
			return;
		}
		StringBuilder stringBuilder = new StringBuilder(string.IsNullOrWhiteSpace(dataContext.CustomIconPath) ? Path.Combine(Environment.SystemDirectory, "shell32.dll") : Environment.ExpandEnvironmentVariables(dataContext.CustomIconPath), 260);
		int piIconIndex = dataContext.CustomIconIndex;
		if (PickIconDlg(new WindowInteropHelper(this).Handle, stringBuilder, (uint)stringBuilder.Capacity, ref piIconIndex) != 0)
		{
			string text = stringBuilder.ToString();
			BitmapSource iconFromPath = GetIconFromPath(text, piIconIndex);
			if (iconFromPath != null)
			{
				dataContext.CustomIconPath = text;
				dataContext.CustomIconIndex = piIconIndex;
				dataContext.IconSource = iconFromPath;
				SaveApps();
			}
			else
			{
				System.Windows.MessageBox.Show(LocManager.GetString("Loc_MsgIconError"), "Error", MessageBoxButton.OK, MessageBoxImage.Hand);
			}
		}
	}

	private void MenuOpenLocation_Click(object sender, RoutedEventArgs e)
	{
		if (sender is not MenuItem { DataContext: AppItem { IsSeparator: false, IsLink: false } dataContext })
		{
			return;
		}
		if (dataContext.IsMissing)
		{
			LocateMissingApp(dataContext);
		}
		else if (File.Exists(dataContext.FilePath) || Directory.Exists(dataContext.FilePath))
		{
			Process.Start(new ProcessStartInfo
			{
				FileName = "explorer.exe",
				Arguments = "/select,\"" + dataContext.FilePath + "\"",
				UseShellExecute = true
			});
		}
	}

	private void MenuProperties_Click(object sender, RoutedEventArgs e)
	{
		if (!(sender is MenuItem { DataContext: AppItem { IsSeparator: false } dataContext }))
		{
			return;
		}
		if (dataContext.IsLink)
		{
			if (IsStructureLocked) return;
			LinkDialog linkDialog = new LinkDialog(dataContext.Name, dataContext.FilePath);
			if (linkDialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(linkDialog.LinkUrl))
			{
				dataContext.Name = linkDialog.LinkName;
				dataContext.FilePath = linkDialog.LinkUrl;
				SaveApps();
			}
		}
		else
		{
			SHObjectProperties(new WindowInteropHelper(this).Handle, 2u, dataContext.FilePath, null);
		}
	}

	private void MenuCopyPath_Click(object sender, RoutedEventArgs e)
	{
		if (sender is MenuItem { DataContext: AppItem { IsSeparator: false } dataContext } && !string.IsNullOrEmpty(dataContext.FilePath))
		{
			try
			{
				System.Windows.Clipboard.SetText(dataContext.FilePath);
			}
			catch (Exception ex)
			{
				System.Windows.MessageBox.Show(LocManager.GetString("Loc_MsgError") + ": " + ex.Message);
			}
		}
	}

	private void MenuRestartAsAdmin_Click(object sender, RoutedEventArgs e)
	{
		if (IsAdministrator())
		{
			Settings.RunAsAdmin = false;
			SaveSettings();
			RestartAsNormal();
		}
		else
		{
			RestartAsAdmin();
		}
	}

	private void MenuRemoveApp_Click(object sender, RoutedEventArgs e)
	{
		if (IsStructureLocked) return;
		if (sender is MenuItem { DataContext: AppItem dataContext } && SelectedTab != null)
		{
			CreateConfigurationBackup("before-app-delete");
			TabItemData? sourceTab = IsGlobalSearchActive && _globalSearchSources.TryGetValue(dataContext, out TabItemData? searchSource)
				? searchSource
				: SelectedTab;
			sourceTab?.Apps.Remove(dataContext);
			SaveApps();
			if (IsGlobalSearchActive)
			{
				ApplySearchFilter();
			}
		}
	}

	private void MenuLaunchOptions_Click(object sender, RoutedEventArgs e)
	{
		if (IsStructureLocked) return;
		if (sender is not MenuItem { DataContext: AppItem { IsSeparator: false } app })
		{
			return;
		}
		LaunchOptionsDialog dialog = new LaunchOptionsDialog(app) { Owner = this };
		if (dialog.ShowDialog() == true)
		{
			SaveApps();
		}
	}

	private bool IsAdministrator()
	{
		using WindowsIdentity ntIdentity = WindowsIdentity.GetCurrent();
		return new WindowsPrincipal(ntIdentity).IsInRole(WindowsBuiltInRole.Administrator);
	}

	private void RestartAsAdmin()
	{
		try
		{
			string text = Process.GetCurrentProcess().MainModule?.FileName;
			if (text != null)
			{
				Process.Start(new ProcessStartInfo(text)
				{
					UseShellExecute = true,
					Verb = "runas"
				});
				SaveWindowBounds();
				System.Windows.Application.Current.Shutdown();
			}
		}
		catch (Exception ex)
		{
			System.Windows.MessageBox.Show(LocManager.GetString("Loc_MsgError") + ": " + ex.Message);
		}
	}

	private void RestartAsNormal()
	{
		try
		{
			string text = Process.GetCurrentProcess().MainModule?.FileName;
			if (text != null)
			{
				Process.Start(new ProcessStartInfo
				{
					FileName = "explorer.exe",
					Arguments = "\"" + text + "\"",
					UseShellExecute = true
				});
				SaveWindowBounds();
				System.Windows.Application.Current.Shutdown();
			}
		}
		catch (Exception ex)
		{
			System.Windows.MessageBox.Show(LocManager.GetString("Loc_MsgError") + ": " + ex.Message);
		}
	}

	private void MenuSymlinkApp_Click(object sender, RoutedEventArgs e)
	{
		if (!(sender is MenuItem { DataContext: AppItem { IsSeparator: false, IsLink: false } dataContext }))
		{
			return;
		}
		if (Settings.SymlinkHistory == null)
		{
			Settings.SymlinkHistory = new List<string>();
		}
		string defaultValue = ((Settings.SymlinkHistory.Count > 0) ? Settings.SymlinkHistory[0] : "");
		InputDialog inputDialog = new InputDialog(LocManager.GetString("Loc_AppSymlink"), "", defaultValue, Settings.SymlinkHistory);
		if (inputDialog.ShowDialog() != true || string.IsNullOrWhiteSpace(inputDialog.InputValue))
		{
			return;
		}
		string text = inputDialog.InputValue.Trim('"', ' ');
		try
		{
			string text2 = (Directory.Exists(text) ? text : (Path.GetDirectoryName(text) ?? text));
			if (!string.IsNullOrWhiteSpace(text2))
			{
				Settings.SymlinkHistory.Remove(text2);
				Settings.SymlinkHistory.Insert(0, text2);
				while (Settings.SymlinkHistory.Count > 10)
				{
					Settings.SymlinkHistory.RemoveAt(Settings.SymlinkHistory.Count - 1);
				}
				SaveSettings();
			}
		}
		catch
		{
		}
		try
		{
			string filePath = dataContext.FilePath;
			string text3 = text;
			if (Directory.Exists(text))
			{
				string text4 = (Directory.Exists(filePath) ? "" : Path.GetExtension(filePath));
				text3 = Path.Combine(text, dataContext.Name + text4);
			}
			if (File.Exists(text3) || Directory.Exists(text3))
			{
				System.Windows.MessageBox.Show(LocManager.GetString("Loc_MsgSymlinkExists"), "Warning", MessageBoxButton.OK, MessageBoxImage.Exclamation);
				return;
			}
			string directoryName = Path.GetDirectoryName(text3);
			if (!string.IsNullOrEmpty(directoryName) && !Directory.Exists(directoryName))
			{
				Directory.CreateDirectory(directoryName);
			}
			if (Directory.Exists(filePath))
			{
				Directory.CreateSymbolicLink(text3, filePath);
			}
			else
			{
				File.CreateSymbolicLink(text3, filePath);
			}
			System.Windows.MessageBox.Show(LocManager.GetString("Loc_MsgSymlinkSuccess") + "\n" + text3, "Success", MessageBoxButton.OK, MessageBoxImage.Asterisk);
		}
		catch (Exception ex)
		{
			System.Windows.MessageBox.Show(LocManager.GetString("Loc_MsgError") + ": " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Hand);
		}
	}

	private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
	{
		if (!IsWindowPositionLocked && e.ChangedButton == MouseButton.Left)
		{
			DragMove();
			SnapWindowToEdges(this);
			SaveWindowBounds();
		}
	}

	private void MinimizeBtn_Click(object sender, MouseButtonEventArgs e)
	{
		EnterCompactMode();
		e.Handled = true;
	}

	private bool CompleteAppMove(AppItem appItem, int insertionIndex)
	{
		if (IsItemOrderLocked || SelectedTab == null || insertionIndex < 0 || IsGlobalSearchActive)
		{
			return false;
		}
		TabItemData sourceTab = _dragSourceTab ?? Tabs.FirstOrDefault(tab => tab.Apps.Contains(appItem)) ?? SelectedTab;
		if (sourceTab == SelectedTab)
		{
			int sourceIndex = sourceTab.Apps.IndexOf(appItem);
			if (sourceIndex < 0)
			{
				return false;
			}
			if (sourceIndex < insertionIndex)
			{
				insertionIndex--;
			}
			insertionIndex = Math.Clamp(insertionIndex, 0, sourceTab.Apps.Count - 1);
			if (sourceIndex != insertionIndex)
			{
				sourceTab.Apps.Move(sourceIndex, insertionIndex);
				SaveApps();
			}
			return true;
		}
		if (SelectedTab.TabType != TabType.Notes && sourceTab.Apps.Contains(appItem))
		{
			sourceTab.Apps.Remove(appItem);
			SelectedTab.Apps.Insert(Math.Clamp(insertionIndex, 0, SelectedTab.Apps.Count), appItem);
			SaveApps();
			return true;
		}
		return false;
	}

	private void IconsList_DragOver(object sender, System.Windows.DragEventArgs e)
	{
		if ((isInternalDrag && IsItemOrderLocked) || (!isInternalDrag && IsStructureLocked))
		{
			ClearDropCue(); e.Effects = System.Windows.DragDropEffects.None; e.Handled = true; return;
		}
		if (IsGlobalSearchActive)
		{
			ClearDropCue();
			e.Effects = System.Windows.DragDropEffects.None;
			e.Handled = true;
			return;
		}
		if (e.Data.GetDataPresent("LauncherAppItem") || (!isInternalDrag && e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop)))
		{
			UpdateDropCue(e);
			e.Effects = e.Data.GetDataPresent("LauncherAppItem") ? System.Windows.DragDropEffects.Move : System.Windows.DragDropEffects.Copy;
			e.Handled = true;
		}
	}

	private bool CompleteTabMove(TabItemData tab, int insertionIndex)
	{
		if (IsItemOrderLocked) return false;
		int sourceIndex = Tabs.IndexOf(tab);
		if (sourceIndex < 0 || insertionIndex < 0)
		{
			return false;
		}
		if (sourceIndex < insertionIndex)
		{
			insertionIndex--;
		}
		insertionIndex = Math.Clamp(insertionIndex, 0, Tabs.Count - 1);
		if (sourceIndex != insertionIndex)
		{
			Tabs.Move(sourceIndex, insertionIndex);
			SelectedTab = tab;
			SaveApps();
		}
		return true;
	}

	private void Tab_DragOver(object sender, System.Windows.DragEventArgs e)
	{
		TabItemData? candidateTab = (sender as FrameworkElement)?.DataContext as TabItemData;
		bool externalNotesDrop = !isInternalDrag && candidateTab?.TabType == TabType.Notes;
		if ((isInternalDrag && IsItemOrderLocked) || (!isInternalDrag && IsStructureLocked && !externalNotesDrop))
		{
			ClearDropCue(); ClearTabOrderCue(); CancelTabHover(); e.Effects = System.Windows.DragDropEffects.None; e.Handled = true; return;
		}
		if (sender is not FrameworkElement element || element.DataContext is not TabItemData targetTab)
		{
			return;
		}
		if (e.Data.GetDataPresent("LauncherTabItem"))
		{
			CancelTabHover();
			UpdateTabOrderCue(element, e);
			e.Effects = System.Windows.DragDropEffects.Move;
			e.Handled = true;
		}
		else if (e.Data.GetDataPresent("LauncherAppItem"))
		{
			ClearDropCue();
			ClearTabOrderCue();
			BeginTabHover(targetTab, element);
			e.Effects = targetTab.TabType == TabType.Notes ? System.Windows.DragDropEffects.Copy : System.Windows.DragDropEffects.Move;
			e.Handled = true;
		}
		else if (!isInternalDrag && e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop))
		{
			ClearDropCue();
			ClearTabOrderCue();
			BeginTabHover(targetTab, element);
			e.Effects = System.Windows.DragDropEffects.Copy;
			e.Handled = true;
		}
	}

	private void Tab_DragLeave(object sender, System.Windows.DragEventArgs e)
	{
		if (sender is FrameworkElement { DataContext: TabItemData tab } && _tabHoverTarget == tab)
		{
			CancelTabHover();
		}
	}

	private void UpdateDropCue(System.Windows.DragEventArgs e)
	{
		if (SelectedTab == null || IconsList == null || (!e.Data.GetDataPresent("LauncherAppItem") && !e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop)))
		{
			ClearDropCue();
			return;
		}

		List<(AppItem Item, FrameworkElement Element, Rect Bounds, int CollectionIndex)> items = new();
		for (int i = 0; i < IconsList.Items.Count; i++)
		{
			if (IconsList.Items[i] is not AppItem item || IconsList.ItemContainerGenerator.ContainerFromIndex(i) is not FrameworkElement container || !container.IsVisible || container.ActualWidth <= 0 || container.ActualHeight <= 0)
			{
				continue;
			}
			System.Windows.Point topLeft = container.TranslatePoint(new System.Windows.Point(0, 0), IconsList);
			items.Add((item, container, new Rect(topLeft, new System.Windows.Size(container.ActualWidth, container.ActualHeight)), SelectedTab.Apps.IndexOf(item)));
		}
		if (items.Count == 0)
		{
			ClearDropCue();
			return;
		}

		bool isList = SelectedTab?.IsListView == true;
		items = items.OrderBy(item => item.Bounds.Top).ThenBy(item => item.Bounds.Left).ToList();
		System.Windows.Point pointer = e.GetPosition(IconsList);
		int visualSlot;
		if (isList)
		{
			visualSlot = items.Count(item => pointer.Y >= item.Bounds.Top + item.Bounds.Height / 2.0);
		}
		else
		{
			double typicalHeight = items.Average(item => item.Bounds.Height);
			List<List<(AppItem Item, FrameworkElement Element, Rect Bounds, int CollectionIndex)>> rows = new();
			foreach (var item in items)
			{
				List<(AppItem Item, FrameworkElement Element, Rect Bounds, int CollectionIndex)>? row = rows.FirstOrDefault(candidate => Math.Abs(candidate.Average(entry => entry.Bounds.Top + entry.Bounds.Height / 2.0) - (item.Bounds.Top + item.Bounds.Height / 2.0)) < Math.Max(8.0, typicalHeight * 0.45));
				if (row == null)
				{
					row = new List<(AppItem Item, FrameworkElement Element, Rect Bounds, int CollectionIndex)>();
					rows.Add(row);
				}
				row.Add(item);
			}
			List<(AppItem Item, FrameworkElement Element, Rect Bounds, int CollectionIndex)> selectedRow = rows.OrderBy(row => Math.Abs(row.Average(item => item.Bounds.Top + item.Bounds.Height / 2.0) - pointer.Y)).First();
			selectedRow.Sort((left, right) => left.Bounds.Left.CompareTo(right.Bounds.Left));
			int itemsBeforeRow = rows.TakeWhile(row => row != selectedRow).Sum(row => row.Count);
			int slotInRow = selectedRow.Count(item => pointer.X >= item.Bounds.Left + item.Bounds.Width / 2.0);
			visualSlot = itemsBeforeRow + slotInRow;
		}

		visualSlot = Math.Clamp(visualSlot, 0, items.Count);
		int insertionIndex = visualSlot < items.Count ? items[visualSlot].CollectionIndex : items[^1].CollectionIndex + 1;
		if (_dropInsertionIndex == insertionIndex)
		{
			return;
		}

		ClearDropCue();
		_dropInsertionIndex = insertionIndex;
		Rect lineBounds;
		if (isList)
		{
			Rect reference = visualSlot < items.Count ? items[visualSlot].Bounds : items[^1].Bounds;
			double y = visualSlot < items.Count
				? (visualSlot > 0 ? (items[visualSlot - 1].Bounds.Bottom + reference.Top) / 2.0 : Math.Max(1.5, reference.Top - 3.0))
				: Math.Min(IconsList.ActualHeight - 1.5, reference.Bottom + 3.0);
			lineBounds = new Rect(reference.Left + 5.0, y - 1.5, Math.Max(12.0, reference.Width - 10.0), 3.0);
		}
		else
		{
			Rect reference = visualSlot < items.Count ? items[visualSlot].Bounds : items[^1].Bounds;
			double x;
			if (visualSlot < items.Count && visualSlot > 0 && Math.Abs(items[visualSlot - 1].Bounds.Top - reference.Top) < Math.Max(8.0, reference.Height * 0.45))
			{
				x = (items[visualSlot - 1].Bounds.Right + reference.Left) / 2.0;
			}
			else if (visualSlot < items.Count)
			{
				x = Math.Max(1.5, reference.Left - 4.0);
			}
			else
			{
				x = Math.Min(IconsList.ActualWidth - 1.5, reference.Right + 4.0);
			}
			lineBounds = new Rect(x - 1.5, reference.Top + 5.0, 3.0, Math.Max(12.0, reference.Height - 10.0));
		}

		_dropAdornerLayer = AdornerLayer.GetAdornerLayer(IconsList);
		if (_dropAdornerLayer != null)
		{
			_dropInsertionAdorner = new DropInsertionAdorner(IconsList, lineBounds, isList);
			_dropAdornerLayer.Add(_dropInsertionAdorner);
		}
	}

	private void ClearDropCue()
	{
		if (_dropInsertionAdorner != null && _dropAdornerLayer != null)
		{
			_dropAdornerLayer.Remove(_dropInsertionAdorner);
		}
		_dropInsertionAdorner = null;
		_dropAdornerLayer = null;
		_dropInsertionIndex = -1;
	}

	private void UpdateTabOrderCue(FrameworkElement target, System.Windows.DragEventArgs e)
	{
		ItemsControl? host = FindTabItemsControl(target);
		if (host == null)
		{
			ClearTabOrderCue();
			return;
		}

		List<(TabItemData Tab, FrameworkElement Element, Rect Bounds, int CollectionIndex)> items = new();
		foreach (TabItemData tab in Tabs)
		{
			if (host.ItemContainerGenerator.ContainerFromItem(tab) is not FrameworkElement container || !container.IsVisible || container.ActualWidth <= 0 || container.ActualHeight <= 0)
			{
				continue;
			}
			System.Windows.Point topLeft = container.TranslatePoint(new System.Windows.Point(0, 0), host);
			items.Add((tab, container, new Rect(topLeft, new System.Windows.Size(container.ActualWidth, container.ActualHeight)), Tabs.IndexOf(tab)));
		}
		if (items.Count == 0)
		{
			ClearTabOrderCue();
			return;
		}

		items = items.OrderBy(item => item.Bounds.Left).ToList();
		System.Windows.Point pointer = e.GetPosition(host);
		int visualSlot = Math.Clamp(items.Count(item => pointer.X >= item.Bounds.Left + item.Bounds.Width / 2.0), 0, items.Count);
		int insertionIndex = visualSlot < items.Count ? items[visualSlot].CollectionIndex : Tabs.Count;
		if (_tabDropInsertionIndex == insertionIndex)
		{
			return;
		}

		ClearTabOrderCue();
		_tabDropInsertionIndex = insertionIndex;
		Rect reference = visualSlot < items.Count ? items[visualSlot].Bounds : items[^1].Bounds;
		double x;
		if (visualSlot < items.Count && visualSlot > 0)
		{
			x = (items[visualSlot - 1].Bounds.Right + reference.Left) / 2.0;
		}
		else if (visualSlot < items.Count)
		{
			x = Math.Max(1.5, reference.Left - 3.0);
		}
		else
		{
			x = Math.Min(host.ActualWidth - 1.5, reference.Right + 3.0);
		}
		Rect lineBounds = new Rect(x - 1.5, reference.Top + 4.0, 3.0, Math.Max(12.0, reference.Height - 8.0));
		_tabDropAdornerLayer = AdornerLayer.GetAdornerLayer(host);
		if (_tabDropAdornerLayer != null)
		{
			_tabDropInsertionAdorner = new DropInsertionAdorner(host, lineBounds, false);
			_tabDropAdornerLayer.Add(_tabDropInsertionAdorner);
		}
	}

	private void ClearTabOrderCue()
	{
		if (_tabDropInsertionAdorner != null && _tabDropAdornerLayer != null)
		{
			_tabDropAdornerLayer.Remove(_tabDropInsertionAdorner);
		}
		_tabDropInsertionAdorner = null;
		_tabDropAdornerLayer = null;
		_tabDropInsertionIndex = -1;
	}

	private ItemsControl? FindTabItemsControl(DependencyObject start)
	{
		DependencyObject? current = start;
		while (current != null)
		{
			if (current is ItemsControl itemsControl && Tabs.Any(tab => itemsControl.Items.Contains(tab)))
			{
				return itemsControl;
			}
			current = VisualTreeHelper.GetParent(current);
		}
		return null;
	}

	private void BeginTabHover(TabItemData targetTab, FrameworkElement element)
	{
		if (targetTab == SelectedTab)
		{
			CancelTabHover();
			return;
		}
		if (_tabHoverTarget == targetTab)
		{
			return;
		}

		CancelTabHover();
		_tabHoverTarget = targetTab;
		_tabHoverAdornerLayer = AdornerLayer.GetAdornerLayer(element);
		if (_tabHoverAdornerLayer != null)
		{
			_tabHoverAdorner = new TabHoverAdorner(element);
			_tabHoverAdornerLayer.Add(_tabHoverAdorner);
		}

		_tabHoverTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(520) };
		_tabHoverTimer.Tick += (_, _) =>
		{
			TabItemData? tabToOpen = _tabHoverTarget;
			CancelTabHover();
			if (tabToOpen != null)
			{
				SelectedTab = tabToOpen;
			}
		};
		_tabHoverTimer.Start();
	}

	private void CancelTabHover()
	{
		if (_tabHoverTimer != null)
		{
			_tabHoverTimer.Stop();
		}
		_tabHoverTimer = null;
		_tabHoverTarget = null;
		if (_tabHoverAdorner != null && _tabHoverAdornerLayer != null)
		{
			_tabHoverAdornerLayer.Remove(_tabHoverAdorner);
		}
		_tabHoverAdorner = null;
		_tabHoverAdornerLayer = null;
	}

	private void AddHeaderControlsLegacy()
	{
		if (HeaderBorder == null)
		{
			return;
		}

		UIElement? headerContent = HeaderBorder.Child;
		Grid overlay = new Grid();
		if (headerContent != null)
		{
			HeaderBorder.Child = null;
			overlay.Children.Add(headerContent);
		}

		Grid searchHost = new Grid
		{
			Width = 150.0,
			Height = 25.0,
			Margin = new Thickness(8.0, 0.0, 0.0, 0.0),
			HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
			VerticalAlignment = VerticalAlignment.Center
		};
		searchBox = new System.Windows.Controls.TextBox
		{
			Padding = new Thickness(8.0, 2.0, 8.0, 2.0),
			Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(105, 0, 0, 0)),
			Foreground = System.Windows.Media.Brushes.White,
			BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(75, 255, 255, 255)),
			BorderThickness = new Thickness(1.0),
			VerticalContentAlignment = VerticalAlignment.Center,
			ToolTip = "Поиск по названию и пути"
		};
		System.Windows.Controls.TextBlock placeholder = new System.Windows.Controls.TextBlock
		{
			Text = "Поиск…",
			Margin = new Thickness(9.0, 0.0, 0.0, 0.0),
			Foreground = new SolidColorBrush(System.Windows.Media.Color.FromArgb(125, 255, 255, 255)),
			VerticalAlignment = VerticalAlignment.Center,
			IsHitTestVisible = false
		};
		searchBox.TextChanged += delegate
		{
			placeholder.Visibility = string.IsNullOrEmpty(searchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
			ApplySearchFilter();
		};
		searchBox.PreviewKeyDown += delegate(object sender, System.Windows.Input.KeyEventArgs e)
		{
			if (e.Key == Key.Escape)
			{
				searchBox.Clear();
				Keyboard.ClearFocus();
				e.Handled = true;
			}
		};
		System.Windows.Automation.AutomationProperties.SetName(searchBox, "LauncherSearch");
		searchHost.Children.Add(searchBox);
		searchHost.Children.Add(placeholder);
		System.Windows.Controls.Panel.SetZIndex(searchHost, 100);
		overlay.Children.Add(searchHost);

		Border settingsButton = new Border
		{
			Width = 28.0,
			Height = 28.0,
			Margin = new Thickness(0.0, 0.0, 31.0, 0.0),
			HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Center,
			CornerRadius = new CornerRadius(7.0),
			Background = System.Windows.Media.Brushes.Transparent,
			Cursor = System.Windows.Input.Cursors.Hand,
			ToolTip = "Настройки",
			Child = new System.Windows.Controls.TextBlock
			{
				Text = "⚙",
				FontFamily = new System.Windows.Media.FontFamily("Segoe UI Symbol"),
				FontSize = 16.0,
				Foreground = System.Windows.Media.Brushes.White,
				HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center
			}
		};
		System.Windows.Controls.Panel.SetZIndex(settingsButton, 100);
		settingsButton.MouseEnter += delegate
		{
			settingsButton.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(45, 255, 255, 255));
		};
		settingsButton.MouseLeave += delegate
		{
			settingsButton.Background = System.Windows.Media.Brushes.Transparent;
		};
		settingsButton.MouseLeftButtonDown += SettingsBtn_Click;
		System.Windows.Automation.AutomationProperties.SetName(settingsButton, "Settings");
		overlay.Children.Add(settingsButton);
		HeaderBorder.Child = overlay;
	}

	private void AddHeaderControls()
	{
		if (HeaderBorder == null) return;
		UIElement? original = HeaderBorder.Child;
		HeaderBorder.Child = null;
		HeaderBorder.Height = 40;
		HeaderBorder.MinHeight = 40;
		HeaderBorder.MouseLeftButtonDown -= Header_MouseLeftButtonDown;
		Grid header = new Grid { Margin = new Thickness(6, 0, 6, 0), Background = System.Windows.Media.Brushes.Transparent, VerticalAlignment = VerticalAlignment.Stretch };
		header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 90 });
		for (int i = 0; i < 5; i++) header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		header.PreviewMouseLeftButtonDown += Header_PreviewMouseLeftButtonDown;

		if (original is FrameworkElement originalElement)
		{
			originalElement.VerticalAlignment = VerticalAlignment.Center;
		}
		_tabsScroller = new ScrollViewer { Content = original, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, CanContentScroll = false, VerticalContentAlignment = VerticalAlignment.Center, VerticalAlignment = VerticalAlignment.Stretch };
		_tabsScroller.PreviewMouseWheel += (_, e) => { _tabsScroller.ScrollToHorizontalOffset(_tabsScroller.HorizontalOffset - e.Delta); e.Handled = true; };
		header.Children.Add(_tabsScroller);

		Grid searchHost = new Grid { Width = 230, Height = 30, Margin = new Thickness(7, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center };
		searchBox = new System.Windows.Controls.TextBox
		{
			Padding = new Thickness(10, 2, 31, 2), Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(145, 21, 23, 27)), Foreground = System.Windows.Media.Brushes.White,
			BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(90, 190, 194, 200)), BorderThickness = new Thickness(1), VerticalContentAlignment = VerticalAlignment.Center,
			ToolTip = LocManager.GetString("Search_ToolTip")
		};
		System.Windows.Controls.TextBlock placeholder = new System.Windows.Controls.TextBlock { Text = LocManager.GetString("Search_Placeholder"), Margin = new Thickness(11, 0, 32, 0), Foreground = new SolidColorBrush(System.Windows.Media.Color.FromArgb(125, 255, 255, 255)), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
		System.Windows.Controls.Button clear = CreateHeaderButton("×", LocManager.GetString("Search_Clear"));
		clear.Width = 28; clear.Height = 26; clear.Margin = new Thickness(0, 2, 2, 2); clear.HorizontalAlignment = System.Windows.HorizontalAlignment.Right; clear.Visibility = Visibility.Collapsed; clear.Click += (_, _) => searchBox.Clear();
		searchBox.TextChanged += (_, _) => { bool empty = string.IsNullOrEmpty(searchBox.Text); placeholder.Visibility = empty ? Visibility.Visible : Visibility.Collapsed; clear.Visibility = empty ? Visibility.Collapsed : Visibility.Visible; ApplySearchFilter(); };
		System.Windows.Automation.AutomationProperties.SetName(searchBox, "LauncherSearch");
		searchHost.Children.Add(searchBox); searchHost.Children.Add(placeholder); searchHost.Children.Add(clear); Grid.SetColumn(searchHost, 1); header.Children.Add(searchHost);

		_searchResultCount = new System.Windows.Controls.TextBlock { Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(180, 184, 190)), FontSize = 11, Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
		Grid.SetColumn(_searchResultCount, 2); header.Children.Add(_searchResultCount);
		_layoutLockButton = CreateHeaderButton(string.Empty, string.Empty);
		_layoutLockButton.Content = CreateLockGlyph(Settings.LayoutLockEnabled);
		_layoutLockButton.VerticalAlignment = VerticalAlignment.Center;
		_layoutLockButton.Margin = new Thickness(2, 0, 0, 0);
		_layoutLockButton.Click += (_, _) => ToggleLayoutLock();
		_layoutLockMenu = BuildLayoutLockMenu();
		_layoutLockButton.ContextMenu = _layoutLockMenu;
		Grid.SetColumn(_layoutLockButton, 3); header.Children.Add(_layoutLockButton);
		System.Windows.Controls.Button settings = CreateHeaderButton("⚙", LocManager.GetString("Loc_Settings")); settings.VerticalAlignment = VerticalAlignment.Center; settings.Margin = new Thickness(2, 0, 0, 0); settings.FontFamily = new System.Windows.Media.FontFamily("Segoe UI Symbol"); settings.Click += (_, _) => OpenSettings(); Grid.SetColumn(settings, 4); header.Children.Add(settings);
		System.Windows.Controls.Button compact = CreateHeaderButton("—", LocManager.GetString("Loc_CompactMode")); compact.VerticalAlignment = VerticalAlignment.Center; compact.Margin = new Thickness(4, 0, 0, 0); compact.Click += (_, _) => EnterCompactMode(); Grid.SetColumn(compact, 5); header.Children.Add(compact);
		System.Windows.Automation.AutomationProperties.SetName(_layoutLockButton, "LayoutLock"); System.Windows.Automation.AutomationProperties.SetName(settings, "Settings"); System.Windows.Automation.AutomationProperties.SetName(compact, "CompactMode");
		UpdateLayoutLockVisual();
		HeaderBorder.Child = header;
		EnsureHeaderHostHeight();
		header.Loaded += (_, _) => { EnsureHeaderHostHeight(); HideLegacyMenuGlyph(original); };
		HeaderBorder.SizeChanged += (_, _) => searchHost.Width = HeaderBorder.ActualWidth < 620 ? 140 : HeaderBorder.ActualWidth < 820 ? 185 : 230;
		LocManager.LanguageChanged += (_, _) => Dispatcher.BeginInvoke(() =>
		{
			placeholder.Text = LocManager.GetString("Search_Placeholder"); searchBox.ToolTip = LocManager.GetString("Search_ToolTip"); clear.ToolTip = LocManager.GetString("Search_Clear");
			settings.ToolTip = LocManager.GetString("Loc_Settings"); compact.ToolTip = LocManager.GetString("Loc_CompactMode");
			RebuildLayoutLockMenu(); UpdateLayoutLockVisual();
			if (_searchEmptyState != null) _searchEmptyState.Text = LocManager.GetString("Search_NoResults");
			UpdateSelectionUi();
			if (searchBox != null && !string.IsNullOrWhiteSpace(searchBox.Text)) UpdateSearchState(searchBox.Text, _globalSearchTab?.Apps.Count ?? 0);
		});
	}

	private void EnsureHeaderHostHeight()
	{
		const double headerHeight = 40.0;
		if (VisualTreeHelper.GetParent(HeaderBorder) is not Grid headerHost) return;
		headerHost.MinHeight = headerHeight;
		if (VisualTreeHelper.GetParent(headerHost) is not Grid rootGrid) return;
		int row = Grid.GetRow(headerHost);
		if (row >= 0 && row < rootGrid.RowDefinitions.Count)
		{
			rootGrid.RowDefinitions[row].Height = new GridLength(headerHeight);
			rootGrid.RowDefinitions[row].MinHeight = headerHeight;
		}
	}

	private static void HideLegacyMenuGlyph(DependencyObject? root)
	{
		if (root == null) return;
		int count = VisualTreeHelper.GetChildrenCount(root);
		for (int i = 0; i < count; i++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(root, i);
			string? text = child switch
			{
				System.Windows.Controls.TextBlock standard => standard.Text,
				_ => null
			};
			if (text?.Trim() is "≡" or "☰")
			{
				FrameworkElement target = child as FrameworkElement;
				DependencyObject? parent = VisualTreeHelper.GetParent(child);
				if (parent is System.Windows.Controls.Primitives.ButtonBase or Border) target = (FrameworkElement)parent;
				if (target != null) target.Visibility = Visibility.Collapsed;
				continue;
			}
			HideLegacyMenuGlyph(child);
		}
	}

	private void Header_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
	{
		if (IsWindowPositionLocked || e.ChangedButton != MouseButton.Left || IsInteractiveHeaderElement(e.OriginalSource as DependencyObject, sender as DependencyObject)) return;
		e.Handled = true;
		DragMove();
		SnapWindowToEdges(this);
		SaveWindowBounds();
	}

	private static bool IsInteractiveHeaderElement(DependencyObject? source, DependencyObject? header)
	{
		DependencyObject? current = source;
		while (current != null && current != header)
		{
			if (current is System.Windows.Controls.Primitives.ButtonBase or System.Windows.Controls.Primitives.TextBoxBase or System.Windows.Controls.Primitives.ScrollBar) return true;
			if (current is FrameworkElement { DataContext: TabItemData }) return true;
			current = VisualTreeHelper.GetParent(current);
		}
		return false;
	}

	private static System.Windows.Controls.Button CreateHeaderButton(string glyph, string toolTip)
	{
		return new System.Windows.Controls.Button { Content = glyph, Width = 32, Height = 32, Margin = new Thickness(2, 0, 0, 0), Padding = new Thickness(0), FontSize = 16, Foreground = System.Windows.Media.Brushes.White, Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(80, 65, 68, 74)), BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(65, 205, 208, 214)), BorderThickness = new Thickness(1), ToolTip = toolTip, Cursor = System.Windows.Input.Cursors.Hand };
	}

	private static UIElement CreateLockGlyph(bool locked)
	{
		Grid canvas = new Grid { Width = 20, Height = 20, IsHitTestVisible = false };
		System.Windows.Media.Brush stroke = new SolidColorBrush(locked ? System.Windows.Media.Color.FromRgb(244, 245, 247) : System.Windows.Media.Color.FromRgb(174, 178, 184));
		System.Windows.Shapes.Path shackle = new System.Windows.Shapes.Path
		{
			Data = Geometry.Parse(locked
				? "M6.5,9 V6.7 C6.5,2.8 13.5,2.8 13.5,6.7 V9"
				: "M13.5,9 V6.7 C13.5,3.5 11,2.6 8.8,3.6 C7.6,4.1 6.8,5.1 6.5,6.2"),
			Stroke = stroke, StrokeThickness = 1.9, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
		};
		System.Windows.Shapes.Path body = new System.Windows.Shapes.Path
		{
			Data = Geometry.Parse("M4,9 H16 V17 H4 Z"), Stroke = stroke, StrokeThickness = 1.6,
			Fill = locked ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(224, 226, 230)) : new SolidColorBrush(System.Windows.Media.Color.FromArgb(28, 255, 255, 255)),
			StrokeLineJoin = PenLineJoin.Round
		};
		System.Windows.Shapes.Ellipse keyhole = new System.Windows.Shapes.Ellipse
		{
			Width = 2.6, Height = 2.6, HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 12, 0, 0),
			Fill = locked ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(67, 70, 76)) : stroke
		};
		canvas.Children.Add(shackle); canvas.Children.Add(body); canvas.Children.Add(keyhole);
		return canvas;
	}

	private System.Windows.Controls.ContextMenu BuildLayoutLockMenu()
	{
		System.Windows.Controls.ContextMenu menu = new System.Windows.Controls.ContextMenu
		{
			Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(32, 34, 38)),
			Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(243, 244, 246)),
			BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(70, 74, 80)),
			BorderThickness = new Thickness(1), Padding = new Thickness(4), HasDropShadow = true,
			FontFamily = new System.Windows.Media.FontFamily("Segoe UI Variable Text, Segoe UI"),
			SnapsToDevicePixels = true
		};
		ControlTemplate menuTemplate = new ControlTemplate(typeof(System.Windows.Controls.ContextMenu));
		FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border));
		border.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });
		border.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });
		border.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness") { RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });
		border.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });
		border.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
		FrameworkElementFactory items = new FrameworkElementFactory(typeof(StackPanel));
		items.SetValue(StackPanel.IsItemsHostProperty, true);
		border.AppendChild(items); menuTemplate.VisualTree = border; menu.Template = menuTemplate;
		AddLockOption(menu, "Lock_Size", () => Settings.LockWindowSize, value => Settings.LockWindowSize = value);
		AddLockOption(menu, "Lock_Position", () => Settings.LockWindowPosition, value => Settings.LockWindowPosition = value);
		AddLockOption(menu, "Lock_Order", () => Settings.LockItemOrder, value => Settings.LockItemOrder = value);
		AddLockOption(menu, "Lock_Structure", () => Settings.LockStructure, value => Settings.LockStructure = value);
		return menu;
	}

	private void AddLockOption(System.Windows.Controls.ContextMenu menu, string resourceKey, Func<bool> getter, Action<bool> setter)
	{
		Grid header = new Grid();
		header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		Border marker = new Border { Width = 15, Height = 15, CornerRadius = new CornerRadius(3), Margin = new Thickness(0, 0, 9, 0), BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(142, 147, 154)), Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(55, 255, 255, 255)) };
		System.Windows.Shapes.Path check = new System.Windows.Shapes.Path { Data = Geometry.Parse("M3,7 L6,10 L12,3"), Stroke = new SolidColorBrush(System.Windows.Media.Color.FromRgb(235, 237, 240)), StrokeThickness = 1.7, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Visibility = getter() ? Visibility.Visible : Visibility.Collapsed };
		marker.Child = check;
		System.Windows.Controls.TextBlock label = new System.Windows.Controls.TextBlock { Text = LocManager.GetString(resourceKey), Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(243, 244, 246)), VerticalAlignment = VerticalAlignment.Center };
		header.Children.Add(marker); Grid.SetColumn(label, 1); header.Children.Add(label);
		MenuItem item = new MenuItem { Header = header, IsCheckable = true, IsChecked = getter(), StaysOpenOnClick = true, Style = TryFindResource("NoteFormatMenuItem") as Style };
		item.Click += (_, _) => { setter(item.IsChecked); check.Visibility = item.IsChecked ? Visibility.Visible : Visibility.Collapsed; ApplyLayoutLockState(save: true); };
		menu.Items.Add(item);
	}

	private void RebuildLayoutLockMenu()
	{
		if (_layoutLockButton == null) return;
		_layoutLockMenu = BuildLayoutLockMenu();
		_layoutLockButton.ContextMenu = _layoutLockMenu;
	}

	private void ToggleLayoutLock()
	{
		Settings.LayoutLockEnabled = !Settings.LayoutLockEnabled;
		ApplyLayoutLockState(save: true);
	}

	private void ApplyLayoutLockState(bool save)
	{
		ResizeMode = IsWindowSizeLocked ? ResizeMode.NoResize : ResizeMode.CanResizeWithGrip;
		if (AddTabButton != null) AddTabButton.Visibility = IsStructureLocked ? Visibility.Collapsed : Visibility.Visible;
		if (LayoutLockMenuItem != null) LayoutLockMenuItem.IsChecked = Settings.LayoutLockEnabled;
		if (IsItemOrderLocked || IsStructureLocked) ClearSelection(); else UpdateSelectionUi();
		ClearDropCue(); ClearTabOrderCue(); CancelTabHover();
		UpdateLayoutLockVisual();
		if (save) SaveSettings();
	}

	private void UpdateLayoutLockVisual()
	{
		if (_layoutLockButton == null) return;
		if (_layoutLockMenu != null)
		{
			bool[] values = { Settings.LockWindowSize, Settings.LockWindowPosition, Settings.LockItemOrder, Settings.LockStructure };
			MenuItem[] items = _layoutLockMenu.Items.OfType<MenuItem>().ToArray();
			for (int index = 0; index < Math.Min(values.Length, items.Length); index++) items[index].IsChecked = values[index];
		}
		_layoutLockButton.Content = CreateLockGlyph(Settings.LayoutLockEnabled);
		_layoutLockButton.Background = new SolidColorBrush(Settings.LayoutLockEnabled ? System.Windows.Media.Color.FromArgb(105, 74, 77, 83) : System.Windows.Media.Color.FromArgb(55, 65, 68, 74));
		List<string> active = new List<string>();
		if (Settings.LayoutLockEnabled)
		{
			if (Settings.LockWindowSize) active.Add(LocManager.GetString("Lock_Size"));
			if (Settings.LockWindowPosition) active.Add(LocManager.GetString("Lock_Position"));
			if (Settings.LockItemOrder) active.Add(LocManager.GetString("Lock_Order"));
			if (Settings.LockStructure) active.Add(LocManager.GetString("Lock_Structure"));
		}
		string state = LocManager.GetString(Settings.LayoutLockEnabled ? "Lock_Closed" : "Lock_Open");
		_layoutLockButton.ToolTip = active.Count > 0 ? state + Environment.NewLine + string.Format(LocManager.GetString("Lock_Active"), string.Join(", ", active)) : state + Environment.NewLine + LocManager.GetString("Lock_None");
		System.Windows.Automation.AutomationProperties.SetHelpText(_layoutLockButton, _layoutLockButton.ToolTip?.ToString() ?? state);
	}

	private void EditContextMenu_Opened(object sender, RoutedEventArgs e)
	{
		if (sender is not System.Windows.Controls.ContextMenu menu) return;
		foreach (object entry in menu.Items)
		{
			if (entry is MenuItem item && (Equals(item.Tag, "StructureEdit") || Equals(item.Tag, "LaunchOptions")))
			{
				if (IsStructureLocked) item.Visibility = Visibility.Collapsed;
				else item.ClearValue(UIElement.VisibilityProperty);
			}
		}
	}

	private void TabVisual_Loaded(object sender, RoutedEventArgs e)
	{
		if (sender is FrameworkElement { DataContext: TabItemData tab } element)
		{
			_tabElements[tab] = element;
			RefreshTabVisuals();
		}
	}

	private void RefreshTabVisuals()
	{
		foreach (var pair in _tabElements.ToArray())
		{
			if (!pair.Value.IsLoaded) { _tabElements.Remove(pair.Key); continue; }
			FrameworkElement surface = pair.Value.Parent as Border ?? pair.Value;
			bool active = ReferenceEquals(pair.Key, SelectedTab);
			if (surface is Border border)
			{
				border.CornerRadius = new CornerRadius(8, 8, 4, 4);
				border.Background = active ? new SolidColorBrush(System.Windows.Media.Color.FromArgb(235, 57, 60, 66)) : System.Windows.Media.Brushes.Transparent;
				border.BorderBrush = new SolidColorBrush(active ? System.Windows.Media.Color.FromRgb(188, 191, 197) : System.Windows.Media.Color.FromArgb(0, 0, 0, 0));
				border.BorderThickness = new Thickness(0, 0, 0, active ? 2 : 0);
			}
			pair.Value.Opacity = active ? 1.0 : 0.78;
		}
	}

	private void ConfigureItemsPresentation()
	{
		if (IconsList == null)
		{
			return;
		}
		Style style = new Style();
		style.Setters.Add(new Setter(UIElement.SnapsToDevicePixelsProperty, true));
		style.Setters.Add(new Setter(FrameworkElement.ToolTipProperty, new System.Windows.Data.Binding("Name")));
		DataTrigger missingTrigger = new DataTrigger
		{
			Binding = new System.Windows.Data.Binding("IsMissing"),
			Value = true
		};
		missingTrigger.Setters.Add(new Setter(UIElement.OpacityProperty, 0.42));
		missingTrigger.Setters.Add(new Setter(FrameworkElement.ToolTipProperty, new System.Windows.Data.Binding("MissingMessage")));
		style.Triggers.Add(missingTrigger);
		IconsList.ItemContainerStyle = style;
	}

	private void ApplySearchFilter()
	{
		if (IconsList == null)
		{
			return;
		}
		string query = searchBox?.Text.Trim() ?? string.Empty;
		ClearSelection();
		SetKeyboardFocusedApp(-1);
		if (string.IsNullOrEmpty(query))
		{
			ExitGlobalSearch();
			return;
		}

		RefreshWindowsApps();
		try
		{
			if (_globalSearchTab == null)
			{
				_tabBeforeGlobalSearch = Tabs.Contains(SelectedTab) ? SelectedTab : Tabs.FirstOrDefault();
				_globalSearchTab = new TabItemData
				{
					Name = LocManager.CurrentLanguage == "ru" ? "Результаты поиска" : "Search results",
					TabType = TabType.Shortcuts,
					IsListView = _tabBeforeGlobalSearch?.TabType == TabType.Shortcuts && _tabBeforeGlobalSearch.IsListView,
					IsGridView = _tabBeforeGlobalSearch?.TabType != TabType.Shortcuts || _tabBeforeGlobalSearch.IsGridView
				};
			}

			ClearGlobalSearchMetadata();
			_globalSearchSources.Clear();
			_globalSearchTab.Apps.Clear();
			List<(AppItem App, TabItemData? Tab, int Score, int TabOrder, int AppOrder)> matches = new();
			HashSet<(string Name, string Path, string Arguments)> matchingShortcuts = new();
			for (int tabIndex = 0; tabIndex < Tabs.Count; tabIndex++)
			{
				TabItemData tab = Tabs[tabIndex];
				if (tab.TabType != TabType.Shortcuts)
				{
					continue;
				}
				for (int appIndex = 0; appIndex < tab.Apps.Count; appIndex++)
				{
					AppItem app = tab.Apps[appIndex];
					if (app.IsSeparator)
					{
						continue;
					}
					int score = GetSearchScore(app, query);
					if (score == int.MaxValue)
					{
						continue;
					}
					matches.Add((app, tab, score, tabIndex, appIndex));
					if (!app.IsMissing && !app.IsLink && !string.IsNullOrEmpty(app.FilePath))
					{
						matchingShortcuts.Add(GetShortcutIdentity(app));
					}
				}
			}
			for (int appIndex = 0; appIndex < _windowsApps.Count; appIndex++)
			{
				AppItem app = _windowsApps[appIndex];
				int score = GetSearchScore(app, query);
				if (score != int.MaxValue && !matchingShortcuts.Contains(GetShortcutIdentity(app)))
				{
					app.IconTwoLines = Settings.IconTwoLines;
					app.ListTwoLines = Settings.ListTwoLines;
					app.MaxLabelLength = Settings.MaxLabelLength;
					app.MaxLabelLengthList = Settings.MaxLabelLengthList;
					matches.Add((app, null, score, Tabs.Count, appIndex));
				}
			}
			foreach (var match in matches.GroupBy(match => match.App).Select(group => group.OrderBy(match => match.Score).ThenBy(match => match.TabOrder).First())
				.OrderBy(match => match.Score).ThenBy(match => match.TabOrder).ThenBy(match => match.Tab == null ? match.App.Name : string.Empty, StringComparer.CurrentCultureIgnoreCase).ThenBy(match => match.AppOrder))
			{
				match.App.SearchSourceTab = match.Tab?.Name ?? "Windows";
				if (match.Tab != null)
				{
					_globalSearchSources[match.App] = match.Tab;
				}
				_globalSearchTab.Apps.Add(match.App);
			}

			if (!ReferenceEquals(SelectedTab, _globalSearchTab))
			{
				_isUpdatingGlobalSearch = true;
				SelectedTab = _globalSearchTab;
				_isUpdatingGlobalSearch = false;
			}
			IconsList.Items.Filter = null;
			IconsList.Items.Refresh();
			UpdateSearchState(query, _globalSearchTab.Apps.Count);
			SetKeyboardFocusedApp(_globalSearchTab.Apps.Count > 0 ? 0 : -1);
		}
		catch
		{
			_isUpdatingGlobalSearch = false;
		}
	}

	private static (string Name, string Path, string Arguments) GetShortcutIdentity(AppItem app)
	{
		return (app.Name.ToUpperInvariant(), Environment.ExpandEnvironmentVariables(app.FilePath).ToUpperInvariant(), app.Arguments);
	}

	private async void RefreshWindowsApps()
	{
		if (_windowsAppsRefreshing || DateTime.UtcNow < _windowsAppsRefreshAfter)
		{
			return;
		}
		_windowsAppsRefreshing = true;
		try
		{
			_windowsApps = await WindowsAppCatalog.ReadAsync();
		}
		catch (Exception exception)
		{
			Debug.WriteLine(exception);
		}
		finally
		{
			_windowsAppsRefreshAfter = DateTime.UtcNow.AddSeconds(30);
			_windowsAppsRefreshing = false;
		}
		if (IsGlobalSearchActive)
		{
			ApplySearchFilter();
		}
	}

	private static int GetSearchScore(AppItem app, string query)
	{
		int score = ScoreSearchText(app.Name, query);
		string converted = ConvertKeyboardLayout(query);
		if (!converted.Equals(query, StringComparison.OrdinalIgnoreCase))
		{
			int convertedScore = ScoreSearchText(app.Name, converted);
			if (convertedScore != int.MaxValue)
			{
				score = Math.Min(score, convertedScore + 100);
			}
		}
		try
		{
			string path = app.FilePath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
			string fileName = Path.GetFileNameWithoutExtension(path);
			int fileScore = ScoreSearchText(fileName, query);
			if (fileScore != int.MaxValue)
			{
				score = Math.Min(score, fileScore + 40);
			}
			if (!converted.Equals(query, StringComparison.OrdinalIgnoreCase))
			{
				int convertedFileScore = ScoreSearchText(fileName, converted);
				if (convertedFileScore != int.MaxValue)
				{
					score = Math.Min(score, convertedFileScore + 140);
				}
			}
		}
		catch
		{
		}
		return score;
	}

	private static int ScoreSearchText(string value, string query)
	{
		if (string.IsNullOrWhiteSpace(value))
		{
			return int.MaxValue;
		}
		if (value.Equals(query, StringComparison.CurrentCultureIgnoreCase)) return 0;
		if (value.StartsWith(query, StringComparison.CurrentCultureIgnoreCase))
		{
			return 10;
		}
		char[] separators = new char[] { ' ', '\t', '-', '_', '.', '(', ')', '[', ']' };
		if (value.Split(separators, StringSplitOptions.RemoveEmptyEntries).Any(part => part.StartsWith(query, StringComparison.CurrentCultureIgnoreCase)))
		{
			return 20;
		}
		return value.Contains(query, StringComparison.CurrentCultureIgnoreCase) ? 30 : int.MaxValue;
	}

	private static string ConvertKeyboardLayout(string query)
	{
		const string en = "qwertyuiop[]asdfghjkl;'zxcvbnm,.";
		const string ru = "йцукенгшщзхъфывапролджэячсмитьбю";
		StringBuilder converted = new StringBuilder(query.Length);
		foreach (char character in query)
		{
			char lower = char.ToLowerInvariant(character);
			int index = en.IndexOf(lower);
			char replacement = index >= 0 ? ru[index] : (index = ru.IndexOf(lower)) >= 0 ? en[index] : character;
			converted.Append(char.IsUpper(character) ? char.ToUpperInvariant(replacement) : replacement);
		}
		return converted.ToString();
	}

	private void UpdateSearchState(string query, int count)
	{
		if (_searchResultCount != null)
		{
			_searchResultCount.Text = string.IsNullOrEmpty(query) ? string.Empty : string.Format(LocManager.GetString("Search_ResultCount"), count);
			_searchResultCount.Visibility = string.IsNullOrEmpty(query) ? Visibility.Collapsed : Visibility.Visible;
		}
		if (_searchEmptyState != null)
		{
			_searchEmptyState.Text = LocManager.GetString(_windowsAppsRefreshing ? "Search_WindowsAppsLoading" : "Search_NoResults");
			_searchEmptyState.Visibility = !string.IsNullOrEmpty(query) && count == 0 ? Visibility.Visible : Visibility.Collapsed;
		}
	}

	private bool IsGlobalSearchActive => _globalSearchTab != null && ReferenceEquals(SelectedTab, _globalSearchTab);

	private void ClearGlobalSearchMetadata()
	{
		foreach (AppItem app in Tabs.SelectMany(tab => tab.Apps))
		{
			app.SearchSourceTab = string.Empty;
		}
	}

	private void ExitGlobalSearch()
	{
		UpdateSearchState(string.Empty, 0);
		if (_globalSearchTab == null)
		{
			try
			{
				IconsList.Items.Filter = null;
				IconsList.Items.Refresh();
			}
			catch
			{
			}
			return;
		}

		ClearGlobalSearchMetadata();
		TabItemData? tabToRestore = _tabBeforeGlobalSearch != null && Tabs.Contains(_tabBeforeGlobalSearch)
			? _tabBeforeGlobalSearch
			: Tabs.FirstOrDefault();
		_globalSearchSources.Clear();
		_globalSearchTab.Apps.Clear();
		_globalSearchTab = null;
		_tabBeforeGlobalSearch = null;
		_isUpdatingGlobalSearch = true;
		SelectedTab = tabToRestore;
		_isUpdatingGlobalSearch = false;
		try
		{
			IconsList.Items.Filter = null;
			IconsList.Items.Refresh();
		}
		catch
		{
		}
	}

	private void LocateMissingApp(AppItem app)
	{
		if (IsStructureLocked) return;
		string? newPath = null;
		if (Path.HasExtension(app.FilePath))
		{
			Microsoft.Win32.OpenFileDialog dialog = new Microsoft.Win32.OpenFileDialog
			{
				Title = LocManager.CurrentLanguage == "ru" ? $"Укажите новое расположение для «{app.Name}»" : $"Locate “{app.Name}”",
				Filter = LocManager.CurrentLanguage == "ru" ? "Приложения и ярлыки|*.exe;*.lnk;*.bat;*.cmd;*.ps1|Все файлы|*.*" : "Applications and shortcuts|*.exe;*.lnk;*.bat;*.cmd;*.ps1|All files|*.*",
				CheckFileExists = true
			};
			if (dialog.ShowDialog() == true)
			{
				newPath = dialog.FileName;
			}
		}
		else
		{
			using FolderBrowserDialog dialog = new FolderBrowserDialog
			{
				Description = LocManager.CurrentLanguage == "ru" ? $"Укажите новое расположение для «{app.Name}»" : $"Locate “{app.Name}”",
				UseDescriptionForTitle = true
			};
			if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
			{
				newPath = dialog.SelectedPath;
			}
		}
		if (string.IsNullOrWhiteSpace(newPath))
		{
			return;
		}
		app.FilePath = newPath;
		app.CustomIconPath = string.Empty;
		app.CustomIconIndex = 0;
		app.IconSource = GetIconFromPath(newPath);
		app.IsMissing = false;
		app.RefreshDisplayNames();
		SaveApps();
	}

	private void UpdateAdaptiveLayout()
	{
		double spacing = Math.Max(2.0, Settings.IconSpacing);
		Settings.GridColumnWidth = Math.Max(Settings.IconSize + spacing * 2.0, 72.0);
		Settings.ListColumnWidth = Math.Max(180.0, base.ActualWidth - 26.0);
		Settings.MaxLabelLength = Math.Max(7, (int)Math.Round(Settings.GridColumnWidth / 7.2));
		Settings.MaxLabelLengthList = Math.Max(18, (int)Math.Round(Settings.ListColumnWidth / 7.2));
		this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Settings"));
		IconsList?.InvalidateMeasure();
		IconsList?.InvalidateArrange();
		if (IconsList != null && SelectedTab?.TabType == TabType.Shortcuts && !SelectedTab.IsListView && IconsList.ActualWidth > 0)
		{
			int columns = Math.Max(1, (int)Math.Floor(IconsList.ActualWidth / Math.Max(1, Settings.GridColumnWidth)));
			if (_lastGridColumnCount > 0 && columns != _lastGridColumnCount && !isInternalDrag)
			{
				TranslateTransform transform = new TranslateTransform(0, 6);
				IconsList.RenderTransform = transform;
				transform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(6, 0, TimeSpan.FromMilliseconds(140)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
				IconsList.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.88, 1, TimeSpan.FromMilliseconds(140)));
			}
			_lastGridColumnCount = columns;
		}
	}

	private void SettingsBtn_Click(object sender, MouseButtonEventArgs e)
	{
		OpenSettings();
		e.Handled = true;
	}

	private void EnterCompactMode()
	{
		if (compactWindow != null && compactWindow.IsVisible)
		{
			return;
		}

		SaveWindowBounds();
		double left = Settings.CompactLeft;
		double top = Settings.CompactTop;
		Rect workArea = GetWorkingAreaInDips(this);
		if (double.IsNaN(left) || double.IsInfinity(left))
		{
			left = base.Left + base.ActualWidth - 50.0;
		}
		if (double.IsNaN(top) || double.IsInfinity(top))
		{
			top = base.Top;
		}
		left = Math.Max(workArea.Left, Math.Min(left, workArea.Right - 46.0));
		top = Math.Max(workArea.Top, Math.Min(top, workArea.Bottom - 34.0));

		compactWindow = new CompactLauncherWindow(this, left, top);
		compactWindow.Closed += delegate
		{
			compactWindow = null;
		};
		compactWindow.Show();
		SnapWindowToEdges(compactWindow);
		Hide();
		LogWindowEvent($"compact-enter; source=manual; left={left:F1}; top={top:F1}");
	}

	public void SnapWindowToEdges(Window window)
	{
		if (IsWindowPositionLocked) return;
		if (!Settings.SnapToEdges || window.WindowState != WindowState.Normal)
		{
			return;
		}
		Rect workArea = GetWorkingAreaInDips(window);
		double threshold = Math.Max(6.0, Settings.SnapDistance);
		double left = window.Left;
		double top = window.Top;
		if (Math.Abs(left - workArea.Left) <= threshold) left = workArea.Left;
		if (Math.Abs(left + window.ActualWidth - workArea.Right) <= threshold) left = workArea.Right - window.ActualWidth;
		if (Math.Abs(top - workArea.Top) <= threshold) top = workArea.Top;
		if (Math.Abs(top + window.ActualHeight - workArea.Bottom) <= threshold) top = workArea.Bottom - window.ActualHeight;
		left = Math.Max(workArea.Left, Math.Min(left, workArea.Right - window.ActualWidth));
		top = Math.Max(workArea.Top, Math.Min(top, workArea.Bottom - window.ActualHeight));
		window.Left = left;
		window.Top = top;
	}

	private Rect GetWorkingAreaInDips(Window window)
	{
		try
		{
			nint handle = new WindowInteropHelper(window).Handle;
			System.Windows.Forms.Screen screen;
			if (handle != IntPtr.Zero)
			{
				screen = System.Windows.Forms.Screen.FromHandle(handle);
			}
			else
			{
				screen = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)window.Left, (int)window.Top));
			}
			System.Drawing.Rectangle area = screen.WorkingArea;
			PresentationSource? source = PresentationSource.FromVisual(window);
			if (source?.CompositionTarget != null)
			{
				System.Windows.Point topLeft = source.CompositionTarget.TransformFromDevice.Transform(new System.Windows.Point(area.Left, area.Top));
				System.Windows.Point bottomRight = source.CompositionTarget.TransformFromDevice.Transform(new System.Windows.Point(area.Right, area.Bottom));
				return new Rect(topLeft, bottomRight);
			}
			return new Rect(area.Left, area.Top, area.Width, area.Height);
		}
		catch
		{
			return SystemParameters.WorkArea;
		}
	}

	public void SaveCompactPosition(double left, double top)
	{
		Settings.CompactLeft = left;
		Settings.CompactTop = top;
		SaveSettings();
	}

	public void RestoreFromCompactMode()
	{
		if (compactWindow != null)
		{
			CompactLauncherWindow windowToClose = compactWindow;
			Settings.CompactLeft = windowToClose.Left;
			Settings.CompactTop = windowToClose.Top;
			compactWindow = null;
			windowToClose.Close();
		}
		Show();
		if (base.WindowState == WindowState.Minimized)
		{
			base.WindowState = WindowState.Normal;
		}
		Activate();
		if (!Settings.IsAlwaysOnTop)
		{
			base.Topmost = true;
			base.Topmost = false;
		}
		else
		{
			base.Topmost = true;
		}
		Focus();
		SaveSettings();
	}

	private void MenuLock_Click(object sender, RoutedEventArgs e)
	{
		ToggleLayoutLock();
	}

	public void RegisterGlobalHotkey()
	{
		nint handle = new WindowInteropHelper(this).Handle;
		if (handle == IntPtr.Zero || (_hotkeyRegistered && _registeredHotkeyModifier == Settings.HotkeyModifier && _registeredHotkeyKey == Settings.HotkeyKey))
		{
			return;
		}
		uint previousModifier = _registeredHotkeyModifier;
		uint previousKey = _registeredHotkeyKey;
		bool hadPrevious = _hotkeyRegistered;
		if (hadPrevious) UnregisterHotKey(handle, HOTKEY_ID);
		if (RegisterHotKey(handle, HOTKEY_ID, Settings.HotkeyModifier, Settings.HotkeyKey))
		{
			_registeredHotkeyModifier = Settings.HotkeyModifier;
			_registeredHotkeyKey = Settings.HotkeyKey;
			_hotkeyRegistered = true;
			_hotkeyStatus = LocManager.GetString("Hotkeys_Active");
		}
		else
		{
			_hotkeyRegistered = hadPrevious && RegisterHotKey(handle, HOTKEY_ID, previousModifier, previousKey);
			_registeredHotkeyModifier = previousModifier;
			_registeredHotkeyKey = previousKey;
			if (hadPrevious)
			{
				Settings.HotkeyModifier = previousModifier;
				Settings.HotkeyKey = previousKey;
			}
			_hotkeyStatus = LocManager.GetString("Hotkeys_Conflict");
		}
		PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HotkeyStatus)));
	}

	public bool TrySetGlobalHotkey(uint modifiers, uint key, out string status)
	{
		uint oldModifier = Settings.HotkeyModifier;
		uint oldKey = Settings.HotkeyKey;
		Settings.HotkeyModifier = modifiers;
		Settings.HotkeyKey = key;
		RegisterGlobalHotkey();
		bool success = _hotkeyRegistered && _registeredHotkeyModifier == modifiers && _registeredHotkeyKey == key;
		if (!success)
		{
			Settings.HotkeyModifier = oldModifier;
			Settings.HotkeyKey = oldKey;
		}
		else
		{
			SaveSettings();
		}
		status = _hotkeyStatus;
		return success;
	}

	protected override void OnSourceInitialized(EventArgs e)
	{
		base.OnSourceInitialized(e);
		HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)?.AddHook(HwndHook);
		RegisterGlobalHotkey();
		System.Windows.Application.Current.SessionEnding += (_, _) => PersistForShutdown();
	}

	private nint HwndHook(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
	{
		const int WM_SIZING = 0x0214;
		if (SystemWindowBehavior.IsSystemMinimizeCommand(msg, wParam))
		{
			handled = true;
			return IntPtr.Zero;
		}
		if (msg == WM_SIZING && !IsWindowSizeLocked && Settings.AdaptiveGridSnap && !_isApplyingWindowBounds && WindowState == WindowState.Normal && SelectedTab?.TabType == TabType.Shortcuts && !SelectedTab.IsListView && IconsList != null && lParam != IntPtr.Zero)
		{
			NativeRect rect = Marshal.PtrToStructure<NativeRect>(lParam);
			int edge = wParam.ToInt32();
			bool horizontalEdge = edge is 1 or 2 or 4 or 5 or 7 or 8;
			bool verticalEdge = edge is 3 or 4 or 5 or 6 or 7 or 8;
			bool changed = false;
			if (TryGetAdaptiveGridMetrics(out double horizontalChromeDip, out double verticalChromeDip, out double cellWidthDip, out double cellHeightDip))
			{
				DpiScale dpi = VisualTreeHelper.GetDpi(this);
				if (horizontalEdge)
				{
					int proposedWidth = rect.Right - rect.Left;
					int nearestColumns = Math.Max(1, (int)Math.Round((proposedWidth / dpi.DpiScaleX - horizontalChromeDip) / cellWidthDip));
					int targetWidth = (int)Math.Round((horizontalChromeDip + nearestColumns * cellWidthDip) * dpi.DpiScaleX);
					int distance = Math.Abs(proposedWidth - targetWidth);
					bool keepSnap = _snappedGridWidthPx == targetWidth && distance <= (int)Math.Round(14 * dpi.DpiScaleX);
					if (distance <= (int)Math.Round(10 * dpi.DpiScaleX) || keepSnap)
					{
						if (edge is 1 or 4 or 7) rect.Left = rect.Right - targetWidth;
						else rect.Right = rect.Left + targetWidth;
						_snappedGridWidthPx = targetWidth;
						changed = true;
					}
					else _snappedGridWidthPx = -1;
				}
				if (verticalEdge)
				{
					int proposedHeight = rect.Bottom - rect.Top;
					double proposedHeightDip = proposedHeight / dpi.DpiScaleY;
					List<double> rowSnapHeights = GetAdaptiveGridRowSnapHeights();
					double targetHeightDip;
					if (rowSnapHeights.Count > 0)
					{
						targetHeightDip = rowSnapHeights.OrderBy(value => Math.Abs(value - proposedHeightDip)).First();
					}
					else
					{
						int nearestRows = Math.Max(1, (int)Math.Round((proposedHeightDip - verticalChromeDip) / cellHeightDip));
						targetHeightDip = verticalChromeDip + nearestRows * cellHeightDip;
					}
					int targetHeight = (int)Math.Round(targetHeightDip * dpi.DpiScaleY);
					int distance = Math.Abs(proposedHeight - targetHeight);
					bool keepSnap = _snappedGridHeightPx == targetHeight && distance <= (int)Math.Round(14 * dpi.DpiScaleY);
					if (distance <= (int)Math.Round(10 * dpi.DpiScaleY) || keepSnap)
					{
						if (edge is 3 or 4 or 5) rect.Top = rect.Bottom - targetHeight;
						else rect.Bottom = rect.Top + targetHeight;
						_snappedGridHeightPx = targetHeight;
						changed = true;
					}
					else _snappedGridHeightPx = -1;
				}
			}
			if (changed)
			{
				Marshal.StructureToPtr(rect, lParam, false);
				handled = true;
				return IntPtr.Zero;
			}
		}
		if (msg == 786 && ((IntPtr)wParam).ToInt32() == 9000)
		{
			ToggleWindowVisibility(isHotkey: true);
			handled = true;
		}
		return IntPtr.Zero;
	}

	private void RestoreIfSystemMinimized()
	{
		if (_isClosing || WindowState != WindowState.Minimized) return;
		Dispatcher.BeginInvoke(DispatcherPriority.Send, () =>
		{
			if (_isClosing || WindowState != WindowState.Minimized) return;
			SystemWindowBehavior.RestoreWithoutActivation(this);
		});
	}

	private bool TryGetAdaptiveGridMetrics(out double horizontalChromeDip, out double verticalChromeDip, out double cellWidthDip, out double cellHeightDip)
	{
		horizontalChromeDip = verticalChromeDip = 0;
		cellWidthDip = cellHeightDip = 0;
		if (IconsList == null || FindVisualDescendant<System.Windows.Controls.WrapPanel>(IconsList) is not System.Windows.Controls.WrapPanel panel || panel.ActualWidth <= 0 || panel.ActualHeight <= 0)
		{
			return false;
		}
		System.Windows.Point panelOrigin;
		try
		{
			panelOrigin = panel.TranslatePoint(new System.Windows.Point(0, 0), this);
		}
		catch
		{
			return false;
		}
		// Derive the fixed grid origin instead of subtracting the panel's current
		// arranged size. When the window is shorter than one row, WrapPanel keeps
		// its desired height and is clipped; subtraction would then lose part of
		// the header and create false snap points through the middle of a row.
		horizontalChromeDip = Math.Max(0, panelOrigin.X + panel.Margin.Right);
		verticalChromeDip = Math.Max(0, panelOrigin.Y + panel.Margin.Bottom);
		FrameworkElement? cell = panel.Children.OfType<FrameworkElement>()
			.FirstOrDefault(element => element.Visibility == Visibility.Visible && element.DataContext is AppItem { IsSeparator: false });
		if (cell != null && cell.ActualWidth > 0 && cell.ActualHeight > 0)
		{
			cellWidthDip = cell.ActualWidth + cell.Margin.Left + cell.Margin.Right;
			cellHeightDip = cell.ActualHeight + cell.Margin.Top + cell.Margin.Bottom;
		}
		else
		{
			cellWidthDip = Math.Max(1, Settings.GridColumnWidth + Settings.IconSpacing);
			cellHeightDip = Math.Max(1, Settings.GridColumnWidth + Settings.IconSpacing);
		}
		return cellWidthDip > 0 && cellHeightDip > 0;
	}

	private List<double> GetAdaptiveGridRowSnapHeights()
	{
		List<double> targets = new List<double>();
		if (IconsList == null || FindVisualDescendant<System.Windows.Controls.WrapPanel>(IconsList) is not System.Windows.Controls.WrapPanel panel)
		{
			return targets;
		}
		System.Windows.Point panelOrigin;
		try
		{
			panelOrigin = panel.TranslatePoint(new System.Windows.Point(0, 0), this);
		}
		catch
		{
			return targets;
		}
		List<(double Top, double Bottom)> rows = new List<(double Top, double Bottom)>();
		foreach (FrameworkElement element in panel.Children.OfType<FrameworkElement>().Where(element => element.Visibility == Visibility.Visible))
		{
			System.Windows.Point position;
			try
			{
				position = element.TranslatePoint(new System.Windows.Point(0, 0), panel);
			}
			catch
			{
				continue;
			}
			double rowTop = position.Y - element.Margin.Top;
			double elementBottom = position.Y + element.ActualHeight + element.Margin.Bottom;
			int rowIndex = rows.FindIndex(row => Math.Abs(row.Top - rowTop) <= 1.0);
			if (rowIndex < 0)
			{
				rows.Add((rowTop, elementBottom));
			}
			else if (elementBottom > rows[rowIndex].Bottom)
			{
				rows[rowIndex] = (rows[rowIndex].Top, elementBottom);
			}
		}
		foreach ((double Top, double Bottom) row in rows.OrderBy(row => row.Top))
		{
			double height = panelOrigin.Y + row.Bottom + panel.Margin.Bottom;
			if (height > 0 && (targets.Count == 0 || Math.Abs(targets[^1] - height) > 1.0))
			{
				targets.Add(height);
			}
		}
		return targets;
	}

	private static T? FindVisualDescendant<T>(DependencyObject root) where T : DependencyObject
	{
		int count = VisualTreeHelper.GetChildrenCount(root);
		for (int index = 0; index < count; index++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(root, index);
			if (child is T result) return result;
			T? nested = FindVisualDescendant<T>(child);
			if (nested != null) return nested;
		}
		return null;
	}

	protected override void OnClosed(EventArgs e)
	{
		_isClosing = true;
		_windowBoundsSaveTimer.Stop();
		SaveWindowBounds();
		SaveApps();
		compactWindow?.Close();
		UnregisterHotKey(new WindowInteropHelper(this).Handle, HOTKEY_ID);
		trayIcon?.Dispose();
		base.OnClosed(e);
	}

	private void SetupTrayIcon()
	{
		trayIcon = new NotifyIcon();
		try
		{
			Stream stream = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/icon.ico"))?.Stream;
			if (stream != null)
			{
				trayIcon.Icon = new Icon(stream);
			}
			else
			{
				trayIcon.Icon = SystemIcons.Application;
			}
		}
		catch
		{
			trayIcon.Icon = SystemIcons.Application;
		}
		trayIcon.Visible = true;
		trayIcon.Text = "Flowdeck";
		trayIcon.MouseClick += delegate(object? s, System.Windows.Forms.MouseEventArgs args)
		{
			if (args.Button == MouseButtons.Left)
			{
				ToggleWindowVisibility();
			}
		};
		RefreshTrayLocalization();
	}

	private void RefreshTrayLocalization()
	{
		if (trayIcon == null) return;
		ContextMenuStrip? old = trayIcon.ContextMenuStrip;
		ContextMenuStrip menu = new ContextMenuStrip();
		menu.Items.Add(LocManager.CurrentLanguage == "ru" ? "Настройки" : "Settings", null, delegate { OpenSettings(); });
		menu.Items.Add(LocManager.CurrentLanguage == "ru" ? "Закрыть" : "Close", null, delegate { MenuExit_Click(this, new RoutedEventArgs()); });
		trayIcon.ContextMenuStrip = menu;
		old?.Dispose();
	}

	private void ToggleWindowVisibility(bool isHotkey = false)
	{
		if (compactWindow != null && compactWindow.IsVisible)
		{
			RestoreFromCompactMode();
			return;
		}
		if (base.Visibility != Visibility.Visible || base.WindowState == WindowState.Minimized)
		{
			Show();
			if (base.WindowState == WindowState.Minimized)
			{
				base.WindowState = WindowState.Normal;
			}
			Activate();
			if (!Settings.IsAlwaysOnTop)
			{
				base.Topmost = true;
				base.Topmost = false;
			}
			else
			{
				base.Topmost = true;
			}
			Focus();
		}
		else
		{
			EnterCompactMode();
		}
	}

	private void Window_Drop(object sender, System.Windows.DragEventArgs e)
	{
		try
		{
			if (IsGlobalSearchActive || isInternalDrag || !e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop) || !(e.Data.GetData(System.Windows.DataFormats.FileDrop) is string[] array))
			{
				return;
			}
			if (SelectedTab != null && SelectedTab.TabType == TabType.Notes)
			{
				IEnumerable<string> values = array.Select(GetActualPath);
				string text = string.Join(Environment.NewLine, values) + Environment.NewLine;
				if (!string.IsNullOrEmpty(SelectedTab.NoteContent) && !SelectedTab.NoteContent.EndsWith(Environment.NewLine))
				{
					SelectedTab.NoteContent += Environment.NewLine;
				}
				SelectedTab.NoteContent += text;
				SaveApps();
			}
			else if (!IsStructureLocked)
			{
				string[] array2 = array;
				foreach (string filePath in array2)
				{
					AddApp(filePath);
				}
			}
			e.Handled = true;
		}
		finally
		{
			ClearDropCue();
			ClearTabOrderCue();
			CancelTabHover();
		}
	}

	private void Window_DragLeave(object sender, System.Windows.DragEventArgs e)
	{
		System.Windows.Point position = e.GetPosition(this);
		if (position.X <= 0.0 || position.Y <= 0.0 || position.X >= ActualWidth || position.Y >= ActualHeight)
		{
			ClearDropCue();
			ClearTabOrderCue();
			CancelTabHover();
		}
	}

	private void NotesTextBox_PreviewDragOver(object sender, System.Windows.DragEventArgs e)
	{
		if (e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop) || e.Data.GetDataPresent("LauncherAppItem"))
		{
			e.Effects = System.Windows.DragDropEffects.Copy;
			e.Handled = true;
		}
	}

	private void NotesTextBox_PreviewDrop(object sender, System.Windows.DragEventArgs e)
	{
		if (SelectedTab == null || SelectedTab.TabType != TabType.Notes)
		{
			return;
		}
		bool flag = false;
		string text = "";
		if (e.Data.GetDataPresent("LauncherAppItem"))
		{
			if (e.Data.GetData("LauncherAppItem") is AppItem { IsSeparator: false } appItem)
			{
				text = appItem.FilePath;
				flag = true;
			}
		}
		else if (e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop) && e.Data.GetData(System.Windows.DataFormats.FileDrop) is string[] source)
		{
			IEnumerable<string> values = source.Select(GetActualPath);
			text = string.Join(Environment.NewLine, values);
			flag = true;
		}
		if (flag && !string.IsNullOrEmpty(text))
		{
			if (!string.IsNullOrEmpty(SelectedTab.NoteContent) && !SelectedTab.NoteContent.EndsWith(Environment.NewLine) && SelectedTab.NoteContent.Length > 0)
			{
				SelectedTab.NoteContent += Environment.NewLine;
			}
			TabItemData? selectedTab = SelectedTab;
			selectedTab.NoteContent = selectedTab.NoteContent + text + Environment.NewLine;
			SaveApps();
			e.Handled = true;
		}
	}

	private void NotesTextBox_LostFocus(object sender, RoutedEventArgs e)
	{
		if (sender is System.Windows.Controls.RichTextBox editor) RichTextBoxHelper.Capture(editor);
		SaveApps();
	}

	private void NotesTextBox_TextChanged(object sender, TextChangedEventArgs e)
	{
		if (sender is System.Windows.Controls.RichTextBox editor)
		{
			ApplyNoteDocumentStandards();
			RichTextBoxHelper.Capture(editor);
		}
	}

	private void ApplyNoteDocumentStandards()
	{
		if (_normalizingNoteDocument || NotesEditor?.Document == null) return;
		_normalizingNoteDocument = true;
		try
		{
			NotesEditor.Document.PagePadding = new Thickness(0);
			NotesEditor.Document.ColumnWidth = double.PositiveInfinity;
			Style? taskStyle = TryFindResource("NoteTaskCheckBox") as Style;
			foreach (System.Windows.Documents.List list in NotesEditor.Document.Blocks.OfType<System.Windows.Documents.List>()) ApplyNoteListGeometry(list);
			foreach (Paragraph paragraph in EnumerateNoteParagraphs().ToArray())
			{
				bool isTask = paragraph.Inlines.OfType<InlineUIContainer>().Any(container => container.Child is System.Windows.Controls.CheckBox);
				paragraph.Margin = isTask ? new Thickness(0, 4, 0, 4) : new Thickness(0);
				foreach (Hyperlink hyperlink in EnumerateNoteInlines(paragraph.Inlines).OfType<Hyperlink>().ToArray())
				{
					ReplaceHyperlinkWithPlainText(hyperlink);
				}
				foreach (InlineUIContainer container in EnumerateNoteInlines(paragraph.Inlines).OfType<InlineUIContainer>().ToArray())
				{
					if (container.Child is System.Windows.Controls.CheckBox checkBox && taskStyle != null && checkBox.Style != taskStyle)
					{
						checkBox.Style = taskStyle;
					}
				}
			}
		}
		finally { _normalizingNoteDocument = false; }
	}

	private static void ReplaceHyperlinkWithPlainText(Hyperlink hyperlink)
	{
		string text = new TextRange(hyperlink.ContentStart, hyperlink.ContentEnd).Text;
		Run replacement = new(text) { Foreground = System.Windows.Media.Brushes.WhiteSmoke };
		if (hyperlink.Parent is Paragraph paragraph)
		{
			paragraph.Inlines.InsertBefore(hyperlink, replacement);
			paragraph.Inlines.Remove(hyperlink);
		}
		else if (hyperlink.Parent is Span span)
		{
			span.Inlines.InsertBefore(hyperlink, replacement);
			span.Inlines.Remove(hyperlink);
		}
	}

	private static IEnumerable<Inline> EnumerateNoteInlines(InlineCollection inlines)
	{
		foreach (Inline inline in inlines)
		{
			yield return inline;
			if (inline is Span span)
			{
				foreach (Inline child in EnumerateNoteInlines(span.Inlines)) yield return child;
			}
		}
	}

	private void NotesEditor_SelectionChanged(object sender, RoutedEventArgs e)
	{
		if (_restoringNoteSelection || NotesEditor.Selection.IsEmpty) return;
		_savedNoteSelectionStart = NotesEditor.Selection.Start;
		_savedNoteSelectionEnd = NotesEditor.Selection.End;
	}

	private void NotesEditor_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
	{
		_savedNoteSelectionStart = null;
		_savedNoteSelectionEnd = null;
	}

	private void NotesEditor_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e) => SaveCurrentNoteSelection();

	private void NotesEditor_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
	{
		if (e.Key != Key.Enter || Keyboard.Modifiers != ModifierKeys.None) return;
		Dispatcher.BeginInvoke(new Action(() =>
		{
			foreach (Paragraph paragraph in EnumerateNoteParagraphs()) paragraph.Margin = new Thickness(0);
			Paragraph? current = NotesEditor.CaretPosition.Paragraph;
			if (current?.Parent is FlowDocument && string.IsNullOrWhiteSpace(new TextRange(current.ContentStart, current.ContentEnd).Text))
			{
				current.FontSize = 14;
				current.FontWeight = FontWeights.Normal;
				current.FontStyle = FontStyles.Normal;
				current.TextDecorations = null;
			}
		}), DispatcherPriority.Background);
	}

	private IEnumerable<Paragraph> EnumerateNoteParagraphs()
	{
		foreach (Block block in NotesEditor.Document.Blocks)
		{
			if (block is Paragraph paragraph) yield return paragraph;
			else if (block is System.Windows.Documents.List list)
			{
				foreach (Paragraph itemParagraph in list.ListItems.SelectMany(item => item.Blocks.OfType<Paragraph>())) yield return itemParagraph;
			}
		}
	}

	private void NoteToolbar_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e) => SaveCurrentNoteSelection();

	private void NoteMenuButton_Click(object sender, RoutedEventArgs e)
	{
		SaveCurrentNoteSelection();
		if (sender is System.Windows.Controls.Button { ContextMenu: not null } button)
		{
			button.ContextMenu.PlacementTarget = button;
			button.ContextMenu.IsOpen = true;
			e.Handled = true;
		}
	}

	private void SaveCurrentNoteSelection()
	{
		if (NotesEditor == null || NotesEditor.Selection.IsEmpty) return;
		_savedNoteSelectionStart = NotesEditor.Selection.Start;
		_savedNoteSelectionEnd = NotesEditor.Selection.End;
	}

	private TextRange RestoreNoteSelection()
	{
		_restoringNoteSelection = true;
		try
		{
			if (_savedNoteSelectionStart != null && _savedNoteSelectionEnd != null)
			{
				NotesEditor.Selection.Select(_savedNoteSelectionStart, _savedNoteSelectionEnd);
			}
			return new TextRange(NotesEditor.Selection.Start, NotesEditor.Selection.End);
		}
		finally { _restoringNoteSelection = false; }
	}

	private void FinishNoteFormatting(bool preserveSelection = true)
	{
		RichTextBoxHelper.Capture(NotesEditor);
		if (preserveSelection && _savedNoteSelectionStart != null && _savedNoteSelectionEnd != null)
		{
			_restoringNoteSelection = true;
			try { NotesEditor.Selection.Select(_savedNoteSelectionStart, _savedNoteSelectionEnd); }
			finally { _restoringNoteSelection = false; }
		}
		NotesEditor.Focus();
	}

	private void NoteStyleMenu_Click(object sender, RoutedEventArgs e)
	{
		if (sender is not MenuItem item) return;
		(double size, FontWeight weight) = (item.Tag as string) switch
		{
			"Title" => (28, FontWeights.SemiBold),
			"Subtitle" => (21, FontWeights.SemiBold),
			"Heading" => (17, FontWeights.SemiBold),
			_ => (14, FontWeights.Normal)
		};
		TextRange selection = RestoreNoteSelection();
		selection.ApplyPropertyValue(TextElement.FontSizeProperty, size);
		selection.ApplyPropertyValue(TextElement.FontWeightProperty, weight);
		FinishNoteFormatting();
	}

	private void NoteBold_Click(object sender, RoutedEventArgs e) => ToggleNoteProperty(TextElement.FontWeightProperty, FontWeights.Bold, FontWeights.Normal);

	private void NoteItalic_Click(object sender, RoutedEventArgs e) => ToggleNoteProperty(TextElement.FontStyleProperty, FontStyles.Italic, FontStyles.Normal);

	private void ToggleNoteProperty(DependencyProperty property, object enabled, object disabled)
	{
		TextRange selection = RestoreNoteSelection();
		object current = selection.GetPropertyValue(property);
		selection.ApplyPropertyValue(property, Equals(current, enabled) ? disabled : enabled);
		FinishNoteFormatting();
	}

	private void NoteStrike_Click(object sender, RoutedEventArgs e)
	{
		TextRange selection = RestoreNoteSelection();
		object current = selection.GetPropertyValue(Inline.TextDecorationsProperty);
		bool struck = current is TextDecorationCollection decorations && decorations.Contains(TextDecorations.Strikethrough[0]);
		selection.ApplyPropertyValue(Inline.TextDecorationsProperty, struck ? null : TextDecorations.Strikethrough);
		FinishNoteFormatting();
	}

	private void NoteAlignment_Click(object sender, RoutedEventArgs e)
	{
		if (sender is not System.Windows.Controls.Button button) return;
		TextRange selection = RestoreNoteSelection();
		TextAlignment alignment = (button.Tag as string) switch
		{
			"Center" => TextAlignment.Center,
			"Right" => TextAlignment.Right,
			_ => TextAlignment.Left
		};
		List<Paragraph> paragraphs = EnumerateNoteParagraphs()
			.Where(paragraph => paragraph.ContentEnd.CompareTo(selection.Start) >= 0 && paragraph.ContentStart.CompareTo(selection.End) <= 0)
			.ToList();
		if (paragraphs.Count == 0 && NotesEditor.CaretPosition.Paragraph is Paragraph current) paragraphs.Add(current);
		foreach (Paragraph paragraph in paragraphs) paragraph.TextAlignment = alignment;
		FinishNoteFormatting();
	}

	private void NoteClearFormatting_Click(object sender, RoutedEventArgs e)
	{
		TextRange selection = RestoreNoteSelection();
		List<Paragraph> paragraphs = ConvertSelectedNoteStructuresToParagraphs(selection);
		if (paragraphs.Count > 0)
		{
			selection = new TextRange(paragraphs[0].ContentStart, paragraphs[^1].ContentEnd);
			_savedNoteSelectionStart = selection.Start;
			_savedNoteSelectionEnd = selection.End;
		}
		selection.ClearAllProperties();
		selection.ApplyPropertyValue(TextElement.FontSizeProperty, 14d);
		selection.ApplyPropertyValue(TextElement.ForegroundProperty, System.Windows.Media.Brushes.WhiteSmoke);
		foreach (Paragraph paragraph in paragraphs) paragraph.Margin = new Thickness(0);
		FinishNoteFormatting();
	}

	private void NotesTaskCheckChanged(object sender, RoutedEventArgs e) => RichTextBoxHelper.Capture(NotesEditor);

	private void NoteListMenu_Click(object sender, RoutedEventArgs e)
	{
		if (sender is not MenuItem item) return;
		TextRange selection = RestoreNoteSelection();
		string listKind = item.Tag as string ?? "Bullets";
		List<Paragraph> paragraphs = ConvertSelectedNoteStructuresToParagraphs(selection)
			.Where(paragraph => !string.IsNullOrWhiteSpace(new TextRange(paragraph.ContentStart, paragraph.ContentEnd).Text))
			.ToList();
		if (paragraphs.Count == 0) return;
		_savedNoteSelectionStart = paragraphs[0].ContentStart;
		_savedNoteSelectionEnd = paragraphs[^1].ContentEnd;
		if (listKind == "Tasks")
		{
			foreach (Paragraph block in paragraphs)
			{
				string text = new TextRange(block.ContentStart, block.ContentEnd).Text.Trim();
				if (string.IsNullOrWhiteSpace(text)) continue;
				block.Inlines.Clear();
				System.Windows.Controls.CheckBox checkBox = new();
				if (TryFindResource("NoteTaskCheckBox") is Style taskStyle) checkBox.Style = taskStyle;
				checkBox.Checked += (_, _) => RichTextBoxHelper.Capture(NotesEditor);
				checkBox.Unchecked += (_, _) => RichTextBoxHelper.Capture(NotesEditor);
				block.Inlines.Add(new InlineUIContainer(checkBox) { BaselineAlignment = BaselineAlignment.Center });
				block.Inlines.Add(new Run(text));
				block.Margin = new Thickness(0, 4, 0, 4);
			}
			FinishNoteFormatting();
			return;
		}

		TextMarkerStyle marker = listKind == "Numbering" ? TextMarkerStyle.Decimal : TextMarkerStyle.Disc;
		WrapParagraphsInList(paragraphs, marker);
		FinishNoteFormatting();
	}

	private List<Paragraph> ConvertSelectedNoteStructuresToParagraphs(TextRange selection)
	{
		List<Paragraph> result = new();
		List<Block> selectedBlocks = NotesEditor.Document.Blocks.Cast<Block>()
			.Where(block => block.ContentEnd.CompareTo(selection.Start) >= 0 && block.ContentStart.CompareTo(selection.End) <= 0)
			.ToList();
		foreach (Block block in selectedBlocks)
		{
			if (block is Paragraph paragraph)
			{
				RemoveTaskCheckboxes(paragraph);
				result.Add(paragraph);
				continue;
			}
			if (block is not System.Windows.Documents.List list) continue;
			foreach (ListItem item in list.ListItems.ToArray())
			{
				foreach (Paragraph itemParagraph in item.Blocks.OfType<Paragraph>().ToArray())
				{
					item.Blocks.Remove(itemParagraph);
					itemParagraph.Margin = new Thickness(0);
					RemoveTaskCheckboxes(itemParagraph);
					NotesEditor.Document.Blocks.InsertBefore(list, itemParagraph);
					result.Add(itemParagraph);
				}
			}
			NotesEditor.Document.Blocks.Remove(list);
		}
		return result.OrderBy(paragraph => NotesEditor.Document.ContentStart.GetOffsetToPosition(paragraph.ContentStart)).ToList();
	}

	private static void RemoveTaskCheckboxes(Paragraph paragraph)
	{
		foreach (InlineUIContainer container in paragraph.Inlines.OfType<InlineUIContainer>().Where(container => container.Child is System.Windows.Controls.CheckBox).ToArray())
		{
			paragraph.Inlines.Remove(container);
		}
	}

	private List<TextElement> GetSelectedNoteBlocks(bool requireContent)
	{
		TextRange selection = RestoreNoteSelection();
		List<TextElement> blocks = new();
		foreach (Block block in NotesEditor.Document.Blocks)
		{
			if (block.ContentEnd.CompareTo(selection.Start) < 0 || block.ContentStart.CompareTo(selection.End) > 0) continue;
			if (block is Paragraph paragraph)
			{
				if (!requireContent || !string.IsNullOrWhiteSpace(new TextRange(paragraph.ContentStart, paragraph.ContentEnd).Text)) blocks.Add(paragraph);
			}
		}
		return blocks;
	}

	private void WrapParagraphsInList(List<Paragraph> paragraphs, TextMarkerStyle marker)
	{
		HashSet<Paragraph> selected = paragraphs.ToHashSet();
		List<List<Paragraph>> sequences = new();
		List<Paragraph>? current = null;
		foreach (Block block in NotesEditor.Document.Blocks.ToArray())
		{
			if (block is Paragraph paragraph && selected.Contains(paragraph))
			{
				current ??= new List<Paragraph>();
				current.Add(paragraph);
			}
			else if (current != null)
			{
				sequences.Add(current);
				current = null;
			}
		}
		if (current != null) sequences.Add(current);
		foreach (List<Paragraph> sequence in sequences)
		{
			System.Windows.Documents.List list = new() { MarkerStyle = marker, StartIndex = 1 };
			ApplyNoteListGeometry(list);
			NotesEditor.Document.Blocks.InsertBefore(sequence[0], list);
			foreach (Paragraph paragraph in sequence)
			{
				double textSize = paragraph.FontSize;
				NotesEditor.Document.Blocks.Remove(paragraph);
				paragraph.Margin = new Thickness(0);
				paragraph.FontSize = textSize;
				list.ListItems.Add(new ListItem(paragraph) { Margin = new Thickness(0, 1, 0, 1) });
			}
		}
	}

	private static void ApplyNoteListGeometry(System.Windows.Documents.List list)
	{
		list.StartIndex = Math.Max(1, list.StartIndex);
		list.MarkerOffset = 14;
		list.Margin = new Thickness(30, 2, 0, 3);
		list.Padding = new Thickness(7, 0, 0, 0);
		list.FontSize = 18;
		foreach (Paragraph paragraph in list.ListItems.SelectMany(item => item.Blocks.OfType<Paragraph>()))
		{
			if (double.IsNaN(paragraph.FontSize) || paragraph.FontSize > 17) paragraph.FontSize = 14;
			paragraph.Margin = new Thickness(0);
		}
	}

	private void MenuAdd_Click(object sender, RoutedEventArgs e)
	{
		if (IsStructureLocked) return;
		Microsoft.Win32.OpenFileDialog openFileDialog = new Microsoft.Win32.OpenFileDialog();
		openFileDialog.Filter = "Exe & Lnk|*.exe;*.lnk|All files|*.*";
		if (openFileDialog.ShowDialog() == true)
		{
			AddApp(openFileDialog.FileName);
		}
	}

	private bool AddApp(string filePath, int? insertionIndex = null)
	{
		return SelectedTab != null && AddApp(filePath, SelectedTab, insertionIndex);
	}

	private bool AddApp(string filePath, TabItemData targetTab, int? insertionIndex = null)
	{
		if (IsStructureLocked) return false;
		try
		{
			if (targetTab.TabType == TabType.Notes)
			{
				return false;
			}
			string targetPath = filePath;
			ShortcutLaunchOptions launchOptions = new(string.Empty, string.Empty, false);
			string text = string.Empty;
			int num = 0;
			if (filePath.EndsWith(".url", StringComparison.OrdinalIgnoreCase))
			{
				bool flag = false;
				try
				{
					string[] array = File.ReadAllLines(filePath);
					foreach (string text2 in array)
					{
						int result;
						if (text2.StartsWith("URL=", StringComparison.OrdinalIgnoreCase))
						{
							targetPath = text2.Substring(4).Trim();
						}
						else if (text2.StartsWith("IconFile=", StringComparison.OrdinalIgnoreCase))
						{
							text = Environment.ExpandEnvironmentVariables(text2.Substring(9).Trim());
							flag = true;
						}
						else if (text2.StartsWith("IconIndex=", StringComparison.OrdinalIgnoreCase) && int.TryParse(text2.Substring(10).Trim(), out result))
						{
							num = result;
						}
					}
				}
				catch
				{
				}
				if (!flag)
				{
					text = Path.Combine(Environment.SystemDirectory, "url.dll");
					num = 0;
				}
			}
			else if (Path.GetExtension(filePath).Equals(".lnk", StringComparison.OrdinalIgnoreCase))
			{
				targetPath = ResolveShortcut(filePath);
				try
				{
					Type typeFromProgID = Type.GetTypeFromProgID("WScript.Shell");
					if (typeFromProgID != null)
					{
						dynamic val = Activator.CreateInstance(typeFromProgID);
						dynamic val2 = val.CreateShortcut(filePath);
						string text3 = val2.IconLocation;
						launchOptions = ShortcutLaunchOptions.Read((object)val2);
						Marshal.FinalReleaseComObject(val);
						if (!string.IsNullOrWhiteSpace(text3))
						{
							string[] array2 = text3.Split(',');
							string text4 = array2[0].Trim();
							if (!string.IsNullOrWhiteSpace(text4))
							{
								text = Environment.ExpandEnvironmentVariables(text4);
								if (array2.Length > 1 && int.TryParse(array2[1].Trim(), out var result2))
								{
									num = result2;
								}
							}
						}
					}
				}
				catch
				{
				}
			}
			if (!targetTab.Apps.Any((AppItem a) => !a.IsSeparator && launchOptions.Matches(a, targetPath)))
			{
				string text5 = Path.GetFileNameWithoutExtension(filePath);
				if (string.IsNullOrWhiteSpace(text5))
				{
					text5 = Path.GetFileName(filePath);
				}
				if (string.IsNullOrWhiteSpace(text5))
				{
					text5 = filePath;
				}
				string text6 = ((!string.IsNullOrWhiteSpace(text)) ? text : targetPath);
				if (!File.Exists(text6) && !Directory.Exists(text6) && !text6.StartsWith("http", StringComparison.OrdinalIgnoreCase))
				{
					text6 = filePath;
				}
				AppItem appItem = new AppItem
				{
					FilePath = targetPath,
					CustomIconPath = text,
					CustomIconIndex = num,
					Name = text5,
					MaxLabelLength = Settings.MaxLabelLength,
					MaxLabelLengthList = Settings.MaxLabelLengthList,
					IconTwoLines = Settings.IconTwoLines,
					ListTwoLines = Settings.ListTwoLines,
					IsLink = (filePath.EndsWith(".url", StringComparison.OrdinalIgnoreCase) || targetPath.StartsWith("http", StringComparison.OrdinalIgnoreCase) || targetPath.StartsWith("steam:", StringComparison.OrdinalIgnoreCase)),
					IconSource = GetIconFromPath(text6, num)
				};
				launchOptions.ApplyTo(appItem);
				if (appItem.IconSource != null)
				{
					int targetIndex = insertionIndex.HasValue ? Math.Clamp(insertionIndex.Value, 0, targetTab.Apps.Count) : targetTab.Apps.Count;
					targetTab.Apps.Insert(targetIndex, appItem);
					SaveApps();
					return true;
				}
			}
			return false;
		}
		catch
		{
			return false;
		}
	}

	private void Window_InternalPreviewDrop(object sender, System.Windows.DragEventArgs e)
	{
		if (!isInternalDrag || IsItemOrderLocked)
		{
			return;
		}
		if (e.Data.GetDataPresent("LauncherTabItem") && e.Data.GetData("LauncherTabItem") is TabItemData tab && _tabDropInsertionIndex >= 0)
		{
			int insertionIndex = _tabDropInsertionIndex;
			ClearTabOrderCue();
			CancelTabHover();
			CompleteTabMove(tab, insertionIndex);
			e.Effects = System.Windows.DragDropEffects.Move;
			e.Handled = true;
		}
		else if (e.Data.GetDataPresent("LauncherAppItem") && e.Data.GetData("LauncherAppItem") is AppItem app && _dropInsertionIndex >= 0)
		{
			int insertionIndex = _dropInsertionIndex;
			ClearDropCue();
			CancelTabHover();
			CompleteAppMove(app, insertionIndex);
			e.Effects = System.Windows.DragDropEffects.Move;
			e.Handled = true;
		}
	}

	private void AppIcon_Loaded(object sender, RoutedEventArgs e)
	{
		if (sender is not StackPanel { DataContext: AppItem app } panel)
		{
			return;
		}
		_appElements[app] = panel;
		panel.RenderTransformOrigin = new System.Windows.Point(0.5, 0.72);
		panel.RenderTransform = new ScaleTransform(1.0, 1.0);
		panel.MouseEnter -= AppIcon_MouseEnter;
		panel.MouseLeave -= AppIcon_MouseLeave;
		panel.MouseEnter += AppIcon_MouseEnter;
		panel.MouseLeave += AppIcon_MouseLeave;
		panel.Unloaded -= AppIcon_Unloaded;
		panel.Unloaded += AppIcon_Unloaded;
		panel.ContextMenuOpening -= AppIcon_ContextMenuOpening;
		panel.ContextMenuOpening += AppIcon_ContextMenuOpening;
		if (app.WindowsAppId is string windowsAppId && app.IconSource == null)
		{
			app.IconSource = GetShellIcon(WindowsAppCatalog.AppsFolder + "\\" + windowsAppId, 96)
				?? GetIconFromPath(app.FilePath)
				?? Imaging.CreateBitmapSourceFromHIcon(SystemIcons.Application.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
		}
		if (!panel.Children.OfType<System.Windows.Controls.TextBlock>().Any(child => Equals(child.Tag, "SearchSource")))
		{
			System.Windows.Controls.TextBlock source = new System.Windows.Controls.TextBlock
			{
				Tag = "SearchSource",
				FontSize = 10,
				Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(174, 178, 184)),
				HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
				TextTrimming = TextTrimming.CharacterEllipsis,
				MaxWidth = Math.Max(60, Settings.GridColumnWidth - 8),
				Margin = new Thickness(3, 2, 3, 0)
			};
			source.SetBinding(System.Windows.Controls.TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(AppItem.SearchSourceTab)));
			Style sourceStyle = new Style(typeof(System.Windows.Controls.TextBlock));
			sourceStyle.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible));
			DataTrigger emptySource = new DataTrigger { Binding = new System.Windows.Data.Binding(nameof(AppItem.SearchSourceTab)), Value = string.Empty };
			emptySource.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Collapsed));
			sourceStyle.Triggers.Add(emptySource);
			source.Style = sourceStyle;
			panel.Children.Add(source);
		}
		if (!app.IsSeparator && app.WindowsAppId == null && panel.ContextMenu != null && !panel.ContextMenu.Items.OfType<MenuItem>().Any(item => Equals(item.Tag, "LaunchOptions")))
		{
			panel.ContextMenu.Items.Add(new Separator());
			MenuItem options = new MenuItem
			{
				Header = LocManager.GetString("Loc_AppLaunchOptions"),
				DataContext = app,
				Tag = "LaunchOptions"
			};
			options.Click += MenuLaunchOptions_Click;
			panel.ContextMenu.Items.Add(options);
		}
		ApplyAppVisualState(app, panel);
	}

	private void AppIcon_ContextMenuOpening(object sender, ContextMenuEventArgs e)
	{
		if (sender is FrameworkElement { DataContext: AppItem { WindowsAppId: not null } })
		{
			e.Handled = true;
		}
	}

	private void AppIcon_Unloaded(object sender, RoutedEventArgs e)
	{
		if (sender is StackPanel { DataContext: AppItem app } panel && _appElements.TryGetValue(app, out StackPanel? existing) && ReferenceEquals(existing, panel))
		{
			_appElements.Remove(app);
		}
	}

	private void AppIcon_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
	{
		if (!isInternalDrag && sender is StackPanel panel)
		{
			AnimateIconScale(panel, isHovered: true);
		}
	}

	private void AppIcon_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
	{
		if (sender is StackPanel panel) AnimateIconScale(panel, isHovered: false);
	}

	private void AnimateIconScale(StackPanel panel, bool isHovered)
	{
		if (panel.DataContext is AppItem { IsSeparator: true }) return;
		double target = isHovered && !isInternalDrag ? 1.0 + Math.Max(0.0, Settings.HoverScale) / 100.0 : 1.0;
		ScaleTransform scale = panel.RenderTransform as ScaleTransform ?? new ScaleTransform(1.0, 1.0);
		panel.RenderTransform = scale;
		TimeSpan duration = TimeSpan.FromMilliseconds(isHovered ? 190 : 230);
		IEasingFunction easing = isHovered
			? new CubicEase { EasingMode = EasingMode.EaseOut }
			: new SineEase { EasingMode = EasingMode.EaseOut };
		DoubleAnimation animationX = new DoubleAnimation { To = target, Duration = duration, EasingFunction = easing };
		DoubleAnimation animationY = new DoubleAnimation { To = target, Duration = duration, EasingFunction = easing };
		scale.BeginAnimation(ScaleTransform.ScaleXProperty, animationX, HandoffBehavior.SnapshotAndReplace);
		scale.BeginAnimation(ScaleTransform.ScaleYProperty, animationY, HandoffBehavior.SnapshotAndReplace);
		System.Windows.Controls.Panel.SetZIndex(panel, isHovered ? 30 : 0);
	}

	private void RefreshAppVisualStates()
	{
		foreach ((AppItem app, StackPanel panel) in _appElements.ToArray())
		{
			ApplyAppVisualState(app, panel);
		}
	}

	private void ApplyAppVisualState(AppItem app, StackPanel panel)
	{
		if (app.IsSelected)
		{
			panel.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(120, 79, 84, 92));
		}
		else if (app.IsKeyboardFocused)
		{
			panel.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(90, 150, 154, 162));
		}
		else
		{
			panel.Background = System.Windows.Media.Brushes.Transparent;
		}
	}

	private void AppIcon_Click(object sender, MouseButtonEventArgs e)
	{
		if (!(sender is FrameworkElement { DataContext: AppItem { IsSeparator: false } dataContext }))
		{
			return;
		}
		ModifierKeys modifiers = Keyboard.Modifiers;
		if ((modifiers & ModifierKeys.Control) != 0 || (modifiers & ModifierKeys.Shift) != 0)
		{
			HandleAppSelection(dataContext, modifiers);
			e.Handled = true;
			return;
		}
		ClearSelection();
		SetKeyboardFocusedApp(-1);
		if (dataContext.ClickMode == AppLaunchClickMode.Double && e.ClickCount < 2)
		{
			e.Handled = true;
			return;
		}
		LaunchApp(dataContext);
		e.Handled = true;
	}

	private void LaunchApp(AppItem app)
	{
		if (app.IsSeparator)
		{
			return;
		}
		if (app.IsMissing)
		{
			LocateMissingApp(app);
			return;
		}
		try
		{
			if (app.WindowsAppId is string windowsAppId)
			{
				WindowsAppCatalog.Launch(windowsAppId);
				SetKeyboardFocusedApp(-1);
				return;
			}
			if (string.IsNullOrEmpty(app.FilePath))
			{
				return;
			}
			bool isUrl = app.FilePath.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
				app.FilePath.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
				app.FilePath.StartsWith("steam:", StringComparison.OrdinalIgnoreCase);
			bool isDirectory = Directory.Exists(Environment.ExpandEnvironmentVariables(app.FilePath));
			string workingDirectory = app.WorkingDirectory;
			if (string.IsNullOrWhiteSpace(workingDirectory) && !isUrl && !isDirectory)
			{
				try
				{
					workingDirectory = Path.GetDirectoryName(Environment.ExpandEnvironmentVariables(app.FilePath)) ?? string.Empty;
				}
				catch
				{
				}
			}
			ProcessStartInfo startInfo = new ProcessStartInfo(app.FilePath)
			{
				UseShellExecute = true,
				WorkingDirectory = isUrl || isDirectory ? string.Empty : workingDirectory
			};
			if (!isUrl && !isDirectory)
			{
				startInfo.Arguments = app.Arguments ?? string.Empty;
				if (app.RunAsAdministrator)
				{
					startInfo.Verb = "runas";
				}
				if (app.LaunchMinimized)
				{
					startInfo.WindowStyle = ProcessWindowStyle.Minimized;
				}
			}
			Process.Start(startInfo);
			SetKeyboardFocusedApp(-1);
		}
		catch (Exception ex)
		{
			System.Windows.MessageBox.Show(LocManager.GetString("Loc_MsgError") + ": " + ex.Message);
		}
	}

	private List<AppItem> GetVisibleSelectableApps()
	{
		return SelectedTab?.Apps.Where(app => !app.IsSeparator).ToList() ?? new List<AppItem>();
	}

	private void HandleAppSelection(AppItem app, ModifierKeys modifiers)
	{
		List<AppItem> visible = GetVisibleSelectableApps();
		if ((modifiers & ModifierKeys.Shift) != 0 && _selectionAnchor != null)
		{
			int anchorIndex = visible.IndexOf(_selectionAnchor);
			int targetIndex = visible.IndexOf(app);
			if (anchorIndex >= 0 && targetIndex >= 0)
			{
				if ((modifiers & ModifierKeys.Control) == 0)
				{
					ClearSelection(updateUi: false);
				}
				for (int i = Math.Min(anchorIndex, targetIndex); i <= Math.Max(anchorIndex, targetIndex); i++)
				{
					SetAppSelected(visible[i], true);
				}
			}
		}
		else
		{
			SetAppSelected(app, !_selectedApps.Contains(app));
			_selectionAnchor = app;
		}
		UpdateSelectionUi();
	}

	private void SetAppSelected(AppItem app, bool selected)
	{
		if (app.WindowsAppId != null)
		{
			return;
		}
		if (selected)
		{
			_selectedApps.Add(app);
		}
		else
		{
			_selectedApps.Remove(app);
		}
		app.IsSelected = selected;
	}

	private void ClearSelection(bool updateUi = true)
	{
		foreach (AppItem app in _selectedApps.ToArray())
		{
			app.IsSelected = false;
		}
		_selectedApps.Clear();
		_selectionAnchor = null;
		if (updateUi)
		{
			UpdateSelectionUi();
		}
	}

	private void SetKeyboardFocusedApp(int index)
	{
		List<AppItem> visible = GetVisibleSelectableApps();
		foreach (AppItem app in visible)
		{
			app.IsKeyboardFocused = false;
		}
		_keyboardAppIndex = visible.Count == 0 ? -1 : Math.Clamp(index, -1, visible.Count - 1);
		if (_keyboardAppIndex >= 0)
		{
			AppItem app = visible[_keyboardAppIndex];
			app.IsKeyboardFocused = true;
			if (IconsList.ItemContainerGenerator.ContainerFromItem(app) is FrameworkElement container)
			{
				container.BringIntoView();
			}
		}
		RefreshAppVisualStates();
	}

	private BitmapSource? GetIconFromPath(string path, int index = 0)
	{
		if (string.IsNullOrWhiteSpace(path))
		{
			return null;
		}
		path = Environment.ExpandEnvironmentVariables(path);
		if (path.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".ico", StringComparison.OrdinalIgnoreCase))
		{
			try
			{
				nint[] array = new nint[1];
				nint[] piconid = new nint[1];
				if (PrivateExtractIcons(path, (index >= 0) ? index : 0, 256, 256, array, piconid, 1u, 0u) != 0 && array[0] != IntPtr.Zero)
				{
					BitmapSource bitmapSource = Imaging.CreateBitmapSourceFromHIcon(array[0], Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
					bitmapSource.Freeze();
					DestroyIcon(array[0]);
					return bitmapSource;
				}
			}
			catch
			{
			}
		}
		try
		{
			if ((File.Exists(path) || Directory.Exists(path)) && GetShellIcon(path, 256) is BitmapSource shellIcon)
			{
				return shellIcon;
			}
		}
		catch
		{
		}
		if (index >= 0 && (path.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".ico", StringComparison.OrdinalIgnoreCase)))
		{
			try
			{
				ExtractIconEx(path, index, out var phiconLarge, out var phiconSmall, 1u);
				nint num = ((phiconLarge != IntPtr.Zero) ? phiconLarge : phiconSmall);
				if (num != IntPtr.Zero)
				{
					BitmapSource bitmapSource3 = Imaging.CreateBitmapSourceFromHIcon(num, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
					bitmapSource3.Freeze();
					if (phiconLarge != IntPtr.Zero)
					{
						DestroyIcon(phiconLarge);
					}
					if (phiconSmall != IntPtr.Zero)
					{
						DestroyIcon(phiconSmall);
					}
					return bitmapSource3;
				}
			}
			catch
			{
			}
		}
		try
		{
			SHFILEINFO psfi = default(SHFILEINFO);
			uint num2 = 256u;
			uint dwFileAttributes = 0u;
			if (!File.Exists(path) && !Directory.Exists(path))
			{
				num2 |= 0x10;
				dwFileAttributes = 128u;
			}
			if (SHGetFileInfo(path, dwFileAttributes, out psfi, (uint)Marshal.SizeOf(psfi), num2) != IntPtr.Zero && psfi.hIcon != IntPtr.Zero)
			{
				BitmapSource bitmapSource4 = Imaging.CreateBitmapSourceFromHIcon(psfi.hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
				bitmapSource4.Freeze();
				DestroyIcon(psfi.hIcon);
				return bitmapSource4;
			}
		}
		catch
		{
		}
		return null;
	}

	private static BitmapSource? GetShellIcon(string path, int pixels)
	{
		IShellItemImageFactory? factory = null;
		nint factoryPointer = IntPtr.Zero;
		nint bitmap = IntPtr.Zero;
		try
		{
			Guid riid = typeof(IShellItemImageFactory).GUID;
			if (SHCreateItemFromParsingName(path, IntPtr.Zero, ref riid, out factoryPointer) < 0 || factoryPointer == IntPtr.Zero)
			{
				return null;
			}
			factory = (IShellItemImageFactory)Marshal.GetObjectForIUnknown(factoryPointer);
			SIZE size = new SIZE { cx = pixels, cy = pixels };
			factory.GetImage(ref size, SIIGBF.SIIGBF_ICONONLY, out bitmap);
			if (bitmap == IntPtr.Zero)
			{
				return null;
			}
			BitmapSource icon = Imaging.CreateBitmapSourceFromHBitmap(bitmap, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
			icon.Freeze();
			return icon;
		}
		catch (Exception exception) when (exception is COMException or InvalidCastException)
		{
			return null;
		}
		finally
		{
			if (bitmap != IntPtr.Zero)
			{
				DeleteObject(bitmap);
			}
			if (factory != null)
			{
				Marshal.ReleaseComObject(factory);
			}
			if (factoryPointer != IntPtr.Zero)
			{
				Marshal.Release(factoryPointer);
			}
		}
	}

	[DllImport("gdi32.dll")]
	private static extern bool DeleteObject(nint hObject);

	[DllImport("user32.dll", SetLastError = true)]
	private static extern bool DestroyIcon(nint hIcon);

	[DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
	private static extern int SHCreateItemFromParsingName(string pszPath, nint pbc, ref Guid riid, out nint ppv);

	[DllImport("shell32.dll", CharSet = CharSet.Unicode)]
	private static extern nint SHGetFileInfo(string pszPath, uint dwFileAttributes, out SHFILEINFO psfi, uint cbFileInfo, uint uFlags);

	private void MenuSettings_Click(object sender, RoutedEventArgs e)
	{
		OpenSettings();
	}

	private void OpenSettings()
	{
		new SettingsWindow(this).Show();
	}

	public void ApplyLiveSettings()
	{
		compactWindow?.RefreshFullscreenBehavior();
		RebuildLayoutLockMenu();
		ApplyLayoutLockState(save: false);
		UpdateAdaptiveLayout();
		base.Topmost = Settings.IsAlwaysOnTop;
		ManageAutoStart();
		RegisterGlobalHotkey();
		LocManager.SetLanguage(Settings.Language);
		RefreshTrayLocalization();
		foreach (TabItemData tab in Tabs)
		{
			foreach (AppItem app in tab.Apps)
			{
				app.IconTwoLines = Settings.IconTwoLines;
				app.ListTwoLines = Settings.ListTwoLines;
				app.MaxLabelLength = Settings.MaxLabelLength;
				app.MaxLabelLengthList = Settings.MaxLabelLengthList;
				app.RefreshDisplayNames();
			}
		}
		if (IsAdministrator())
		{
			RestartAdminMenuItem.SetResourceReference(HeaderedItemsControl.HeaderProperty, "Loc_MenuRestartNormal");
		}
		else
		{
			RestartAdminMenuItem.SetResourceReference(HeaderedItemsControl.HeaderProperty, "Loc_MenuRestartAdmin");
		}
		this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Settings"));
		SaveSettings();
	}

	public void ImportApps()
	{
		Microsoft.Win32.OpenFileDialog openFileDialog = new Microsoft.Win32.OpenFileDialog();
		openFileDialog.Filter = "JSON (*.json)|*.json|All files|*.*";
		if (openFileDialog.ShowDialog() == true)
		{
			try
			{
				string importJson = File.ReadAllText(openFileDialog.FileName);
				List<TabConfigItem>? imported = JsonSerializer.Deserialize<List<TabConfigItem>>(importJson);
				if (imported == null)
				{
					throw new InvalidDataException(LocManager.CurrentLanguage == "ru" ? "Файл не содержит корректную конфигурацию лаунчера." : "The file does not contain a valid launcher configuration.");
				}
				CreateConfigurationBackup("before-import");
				ReliableFileStore.WriteText(appsFilePath, importJson);
				LoadApps();
				System.Windows.MessageBox.Show(LocManager.GetString("Loc_MsgImportSuccess"), "Success", MessageBoxButton.OK, MessageBoxImage.Asterisk);
			}
			catch (Exception ex)
			{
				System.Windows.MessageBox.Show(LocManager.GetString("Loc_MsgError") + ": " + ex.Message);
			}
		}
	}

	public string GetBackupsDirectory()
	{
		return Path.Combine(savedDirectoryPath, "Backups");
	}

	public void CreateConfigurationBackup(string reason)
	{
		try
		{
			SaveApps();
			SaveSettings();
			new RestorePointService(GetBackupsDirectory(), appsFilePath, settingsFilePath).Create(reason);
		}
		catch
		{
		}
	}

	public IReadOnlyList<RestorePointInfo> GetRestorePoints() => new RestorePointService(GetBackupsDirectory(), appsFilePath, settingsFilePath).List();

	public void RestorePoint(RestorePointInfo point, bool apps, bool settings)
	{
		new RestorePointService(GetBackupsDirectory(), appsFilePath, settingsFilePath).Restore(point, apps, settings);
		if (settings) LoadSettings();
		if (apps) LoadApps();
		if (Tabs.Count > 0) SelectedTab = Tabs[0];
		ApplyLiveSettings();
	}

	public void ExportProfile()
	{
		Microsoft.Win32.SaveFileDialog dialog = new() { Filter = "Flowdeck profile (*.flowdeckprofile)|*.flowdeckprofile", FileName = "Flowdeck.flowdeckprofile" };
		if (dialog.ShowDialog() != true) return;
		try
		{
			List<TabConfigItem> apps = CreateConfigSnapshot();
			Dictionary<string, string> iconSources = new(StringComparer.OrdinalIgnoreCase);
			foreach (AppConfigItem app in apps.SelectMany(tab => tab.Apps))
			{
				string icon = Environment.ExpandEnvironmentVariables(app.CustomIconPath ?? string.Empty);
				if (!File.Exists(icon) || !Path.GetExtension(icon).Equals(".ico", StringComparison.OrdinalIgnoreCase)) continue;
				string name = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(icon))) + ".ico";
				iconSources[name] = icon;
				app.CustomIconPath = "icons/" + name;
			}
			byte[] appsBytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(apps));
			AppSettings portable = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(Settings)) ?? new AppSettings();
			portable.WindowTop = portable.WindowLeft = portable.CompactTop = portable.CompactLeft = 0;
			portable.WindowWidth = portable.WindowHeight = 0;
			portable.RunAtStartup = false;
			portable.RunAsAdmin = false;
			byte[] settingsBytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(portable));
			FlowdeckProfileManifest manifest = new();
			manifest.Sha256["apps.json"] = HashBytes(appsBytes);
			manifest.Sha256["settings.json"] = HashBytes(settingsBytes);
			foreach (var icon in iconSources) manifest.Sha256["icons/" + icon.Key] = HashBytes(File.ReadAllBytes(icon.Value));
			using FileStream stream = File.Create(dialog.FileName);
			using ZipArchive archive = new(stream, ZipArchiveMode.Create);
			WriteZipEntry(archive, "apps.json", appsBytes);
			WriteZipEntry(archive, "settings.json", settingsBytes);
			foreach (var icon in iconSources) WriteZipEntry(archive, "icons/" + icon.Key, File.ReadAllBytes(icon.Value));
			WriteZipEntry(archive, "manifest.json", Encoding.UTF8.GetBytes(JsonSerializer.Serialize(manifest)));
			System.Windows.MessageBox.Show(LocManager.GetString("Loc_MsgExportSuccess"));
		}
		catch (Exception ex) { System.Windows.MessageBox.Show(LocManager.GetString("Loc_MsgError") + ": " + ex.Message); }
	}

	public void ImportProfile(bool importApps = true, bool importSettings = true)
	{
		if (!importApps && !importSettings) { System.Windows.MessageBox.Show(LocManager.CurrentLanguage == "ru" ? "Выберите хотя бы один компонент." : "Select at least one component."); return; }
		Microsoft.Win32.OpenFileDialog dialog = new() { Filter = "Flowdeck profile (*.flowdeckprofile)|*.flowdeckprofile" };
		if (dialog.ShowDialog() != true) return;
		RestorePointService restoreService = new(GetBackupsDirectory(), appsFilePath, settingsFilePath);
		RestorePointInfo? rollbackPoint = null;
		try
		{
			using ZipArchive archive = ZipFile.OpenRead(dialog.FileName);
			Dictionary<string, ZipArchiveEntry> entries = new(StringComparer.OrdinalIgnoreCase);
			foreach (ZipArchiveEntry entry in archive.Entries)
			{
				string name = entry.FullName.Replace('\\', '/');
				if (string.IsNullOrEmpty(name) || name.StartsWith('/') || name.Contains("../", StringComparison.Ordinal) || Path.IsPathRooted(name) || (!name.Equals("manifest.json", StringComparison.OrdinalIgnoreCase) && !name.Equals("apps.json", StringComparison.OrdinalIgnoreCase) && !name.Equals("settings.json", StringComparison.OrdinalIgnoreCase) && !(name.StartsWith("icons/", StringComparison.OrdinalIgnoreCase) && name.EndsWith(".ico", StringComparison.OrdinalIgnoreCase))))
					throw new InvalidDataException("Unsafe or unsupported archive path: " + name);
				if (!entries.TryAdd(name, entry)) throw new InvalidDataException("Duplicate archive path: " + name);
			}
			FlowdeckProfileManifest manifest = JsonSerializer.Deserialize<FlowdeckProfileManifest>(ReadZipEntry(entries, "manifest.json")) ?? throw new InvalidDataException("Missing manifest.");
			if (manifest.SchemaVersion != 1 || manifest.Product != "Flowdeck") throw new InvalidDataException("Unsupported profile schema.");
			foreach (var expected in manifest.Sha256)
			{
				byte[] payload = ReadZipEntry(entries, expected.Key);
				if (!HashBytes(payload).Equals(expected.Value, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Integrity check failed: " + expected.Key);
			}
			SaveApps(); SaveSettings();
			rollbackPoint = restoreService.Create("before-profile-import");
			if (importApps)
			{
				List<TabConfigItem> apps = JsonSerializer.Deserialize<List<TabConfigItem>>(ReadZipEntry(entries, "apps.json")) ?? throw new InvalidDataException("Invalid apps.json");
				string iconsDirectory = Path.Combine(savedDirectoryPath, "ProfileIcons");
				Directory.CreateDirectory(iconsDirectory);
				foreach (AppConfigItem app in apps.SelectMany(tab => tab.Apps))
				{
					string iconPath = (app.CustomIconPath ?? string.Empty).Replace('\\', '/');
					if (!iconPath.StartsWith("icons/", StringComparison.OrdinalIgnoreCase)) continue;
					string fileName = Path.GetFileName(iconPath);
					if (fileName != iconPath.Substring("icons/".Length) || !fileName.EndsWith(".ico", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Invalid icon path.");
					string destination = Path.Combine(iconsDirectory, fileName);
					File.WriteAllBytes(destination, ReadZipEntry(entries, iconPath));
					app.CustomIconPath = destination;
				}
				ReliableFileStore.WriteJson(appsFilePath, apps);
			}
			if (importSettings)
			{
				AppSettings imported = JsonSerializer.Deserialize<AppSettings>(ReadZipEntry(entries, "settings.json")) ?? throw new InvalidDataException("Invalid settings.json");
				imported.WindowTop = Settings.WindowTop; imported.WindowLeft = Settings.WindowLeft; imported.WindowWidth = Settings.WindowWidth; imported.WindowHeight = Settings.WindowHeight;
				imported.CompactTop = Settings.CompactTop; imported.CompactLeft = Settings.CompactLeft; imported.RunAtStartup = Settings.RunAtStartup; imported.RunAsAdmin = Settings.RunAsAdmin;
				NormalizeLoadedSettings(imported);
				ReliableFileStore.WriteJson(settingsFilePath, imported);
			}
			if (importSettings) LoadSettings();
			if (importApps) LoadApps();
			if (Tabs.Count > 0) SelectedTab = Tabs[0];
			ApplyLiveSettings();
			System.Windows.MessageBox.Show(LocManager.GetString("Loc_MsgImportSuccess"));
		}
		catch (Exception ex)
		{
			if (rollbackPoint != null)
			{
				try { restoreService.Restore(rollbackPoint, importApps, importSettings); if (importSettings) LoadSettings(); if (importApps) LoadApps(); ApplyLiveSettings(); } catch { }
			}
			System.Windows.MessageBox.Show(LocManager.GetString("Loc_MsgError") + ": " + ex.Message);
		}
	}

	private List<TabConfigItem> CreateConfigSnapshot()
	{
		return Tabs.Select(tab => new TabConfigItem
		{
			Name = tab.Name, IsListView = tab.IsListView, IsGridView = tab.IsGridView, TabType = tab.TabType, NoteContent = tab.NoteContent, NoteDocument = tab.NoteDocument,
			Apps = tab.Apps.Select(app => new AppConfigItem { FilePath = app.FilePath, Name = app.Name, CustomIconPath = app.CustomIconPath, CustomIconIndex = app.CustomIconIndex, Arguments = app.Arguments, WorkingDirectory = app.WorkingDirectory, RunAsAdministrator = app.RunAsAdministrator, LaunchMinimized = app.LaunchMinimized, ClickMode = app.ClickMode, IsSeparator = app.IsSeparator, IsLink = app.IsLink }).ToList()
		}).ToList();
	}

	private static string HashBytes(byte[] value) => Convert.ToHexString(SHA256.HashData(value));
	private static void WriteZipEntry(ZipArchive archive, string name, byte[] value) { using Stream stream = archive.CreateEntry(name, CompressionLevel.Optimal).Open(); stream.Write(value); }
	private static byte[] ReadZipEntry(Dictionary<string, ZipArchiveEntry> entries, string name)
	{
		if (!entries.TryGetValue(name, out ZipArchiveEntry? entry)) throw new InvalidDataException("Missing archive entry: " + name);
		using Stream stream = entry.Open(); using MemoryStream output = new(); stream.CopyTo(output); return output.ToArray();
	}

	public void ExportApps()
	{
		Microsoft.Win32.SaveFileDialog saveFileDialog = new Microsoft.Win32.SaveFileDialog();
		saveFileDialog.Filter = "JSON (*.json)|*.json|All files|*.*";
		saveFileDialog.FileName = "Flowdeck_Apps.json";
		if (saveFileDialog.ShowDialog() == true)
		{
			try
			{
				SaveApps(saveFileDialog.FileName);
				System.Windows.MessageBox.Show(LocManager.GetString("Loc_MsgExportSuccess"), "Success", MessageBoxButton.OK, MessageBoxImage.Asterisk);
			}
			catch (Exception ex)
			{
				System.Windows.MessageBox.Show(LocManager.GetString("Loc_MsgError") + ": " + ex.Message);
			}
		}
	}

	private void ManageAutoStart()
	{
		try
		{
			string name = "Flowdeck";
			string text = Process.GetCurrentProcess().MainModule?.FileName;
			if (text == null)
			{
				return;
			}
			using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Run", writable: true);
			if (registryKey != null)
			{
				if (Settings.RunAtStartup)
				{
					registryKey.SetValue(name, "\"" + text + "\"");
				}
				else
				{
					registryKey.DeleteValue(name, throwOnMissingValue: false);
				}
			}
		}
		catch
		{
		}
	}

	private void ScheduleWindowBoundsSave()
	{
		if (_isApplyingWindowBounds || _isClosing || !IsLoaded) return;
		_windowBoundsSaveTimer.Stop();
		_windowBoundsSaveTimer.Start();
	}

	private void PersistForShutdown()
	{
		_windowBoundsSaveTimer.Stop();
		SaveWindowBounds();
		SaveApps();
	}

	private void SaveWindowBounds()
	{
		if (TryGetWindowBoundsToSave(out Rect bounds))
		{
			Settings.WindowTop = bounds.Top;
			Settings.WindowLeft = bounds.Left;
			Settings.WindowWidth = bounds.Width;
			Settings.WindowHeight = bounds.Height;
		}
		SaveSettings();
	}

	private bool TryGetWindowBoundsToSave(out Rect bounds)
	{
		bounds = base.WindowState == WindowState.Normal
			? new Rect(base.Left, base.Top, base.ActualWidth, base.ActualHeight)
			: base.RestoreBounds;
		return IsFinite(bounds.Left) && IsFinite(bounds.Top) && IsFinite(bounds.Width) && IsFinite(bounds.Height) &&
			bounds.Width >= 160 && bounds.Height >= 100;
	}

	private void ApplyWindowBounds()
	{
		_isApplyingWindowBounds = true;
		try
		{
			double virtualScreenWidth = SystemParameters.VirtualScreenWidth;
			double virtualScreenHeight = SystemParameters.VirtualScreenHeight;
			double virtualScreenLeft = SystemParameters.VirtualScreenLeft;
			double virtualScreenTop = SystemParameters.VirtualScreenTop;
			double width = IsFinite(Settings.WindowWidth) && Settings.WindowWidth > 0
				? Math.Clamp(Settings.WindowWidth, 280, Math.Max(280, virtualScreenWidth))
				: 400;
			double height = IsFinite(Settings.WindowHeight) && Settings.WindowHeight > 0
				? Math.Clamp(Settings.WindowHeight, 140, Math.Max(140, virtualScreenHeight))
				: 450;
			base.Width = width;
			base.Height = height;
			if (IsFinite(Settings.WindowTop) && IsFinite(Settings.WindowLeft))
			{
				double minimumVisibleWidth = Math.Min(80, width);
				double minimumVisibleHeight = Math.Min(40, height);
				base.Left = Math.Clamp(Settings.WindowLeft, virtualScreenLeft - width + minimumVisibleWidth, virtualScreenLeft + virtualScreenWidth - minimumVisibleWidth);
				base.Top = Math.Clamp(Settings.WindowTop, virtualScreenTop - height + minimumVisibleHeight, virtualScreenTop + virtualScreenHeight - minimumVisibleHeight);
			}
		}
		finally
		{
			_isApplyingWindowBounds = false;
		}
	}

	private void SaveSettings()
	{
		try
		{
			lock (_settingsSaveGate)
			{
				NormalizeSettingsForPersistence();
				ReliableFileStore.WriteJson(settingsFilePath, Settings);
			}
		}
		catch (Exception ex)
		{
			LogPersistenceError("save-settings", ex);
		}
	}

	private void LoadSettings()
	{
		try
		{
			if (ReliableFileStore.TryReadJson(settingsFilePath, static settings => settings != null, out AppSettings? appSettings, out bool recovered) && appSettings != null)
			{
				Settings = appSettings;
				NormalizeLoadedSettings(Settings);
				if (recovered) LogPersistenceEvent("Восстановлен launcher_settings.json из резервной копии.");
			}
			else if (File.Exists(settingsFilePath) || File.Exists(ReliableFileStore.GetBackupPath(settingsFilePath)))
			{
				LogPersistenceEvent("Не удалось прочитать launcher_settings.json и его резервную копию; использованы безопасные настройки текущего запуска.");
			}
		}
		catch (Exception ex)
		{
			LogPersistenceError("load-settings", ex);
		}
	}

	private void NormalizeSettingsForPersistence()
	{
		NormalizeLoadedSettings(Settings);
		if (!IsFinite(Settings.WindowTop) || !IsFinite(Settings.WindowLeft))
		{
			Rect workArea = SystemParameters.WorkArea;
			Settings.WindowLeft = workArea.Left + Math.Max(0, (workArea.Width - Settings.WindowWidth) / 2);
			Settings.WindowTop = workArea.Top + Math.Max(0, (workArea.Height - Settings.WindowHeight) / 2);
		}
		if (!IsFinite(Settings.CompactLeft) || !IsFinite(Settings.CompactTop))
		{
			Rect workArea = SystemParameters.WorkArea;
			Settings.CompactLeft = Math.Clamp(Settings.WindowLeft + Settings.WindowWidth - 50, workArea.Left, Math.Max(workArea.Left, workArea.Right - 46));
			Settings.CompactTop = Math.Clamp(Settings.WindowTop, workArea.Top, Math.Max(workArea.Top, workArea.Bottom - 34));
		}
	}

	private static void NormalizeLoadedSettings(AppSettings settings)
	{
		settings.Language = settings.Language == "ru" ? "ru" : "en";
		settings.IconSize = IsFinite(settings.IconSize) ? Math.Clamp(settings.IconSize, 32, 112) : 64;
		settings.IconSpacing = IsFinite(settings.IconSpacing) ? Math.Clamp(settings.IconSpacing, 2, 32) : 10;
		settings.HoverScale = Math.Clamp(settings.HoverScale, 0, 30);
		settings.BackgroundOpacity = IsFinite(settings.BackgroundOpacity) ? Math.Clamp(settings.BackgroundOpacity, 0.2, 1.0) : 1.0;
		settings.WindowWidth = IsFinite(settings.WindowWidth) && settings.WindowWidth >= 160 ? settings.WindowWidth : 400;
		settings.WindowHeight = IsFinite(settings.WindowHeight) && settings.WindowHeight >= 100 ? settings.WindowHeight : 450;
		if (!IsFinite(settings.WindowTop)) settings.WindowTop = double.NaN;
		if (!IsFinite(settings.WindowLeft)) settings.WindowLeft = double.NaN;
		if (!IsFinite(settings.CompactTop)) settings.CompactTop = double.NaN;
		if (!IsFinite(settings.CompactLeft)) settings.CompactLeft = double.NaN;
		settings.SymlinkHistory ??= new List<string>();
	}

	private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

	private void LogPersistenceEvent(string message)
	{
		try
		{
			File.AppendAllText(Path.Combine(savedDirectoryPath, "flowdeck-storage.log"), $"{DateTime.Now:O} {message}{Environment.NewLine}");
		}
		catch
		{
		}
	}

	private void LogPersistenceError(string operation, Exception exception) =>
		LogPersistenceEvent($"{operation}: {exception.GetType().Name}: {exception.Message}");

	internal void LogWindowEvent(string message) => LogPersistenceEvent("window: " + message);

	private void SaveApps(string? customPath = null)
	{
		try
		{
			string path = customPath ?? appsFilePath;
			List<TabConfigItem> list = new List<TabConfigItem>();
			foreach (TabItemData tab in Tabs)
			{
				TabConfigItem tabConfigItem = new TabConfigItem
				{
					Name = tab.Name,
					IsListView = tab.IsListView,
					IsGridView = tab.IsGridView,
					TabType = tab.TabType,
					NoteContent = tab.NoteContent,
					NoteDocument = tab.NoteDocument
				};
				foreach (AppItem app in tab.Apps)
				{
					tabConfigItem.Apps.Add(new AppConfigItem
					{
						FilePath = app.FilePath,
						Name = app.Name,
						CustomIconPath = app.CustomIconPath,
						CustomIconIndex = app.CustomIconIndex,
						Arguments = app.Arguments,
						WorkingDirectory = app.WorkingDirectory,
						RunAsAdministrator = app.RunAsAdministrator,
						LaunchMinimized = app.LaunchMinimized,
						ClickMode = app.ClickMode,
						IsSeparator = app.IsSeparator,
						IsLink = app.IsLink
					});
				}
				list.Add(tabConfigItem);
			}
			ReliableFileStore.WriteJson(path, list, keepBackup: customPath == null);
		}
		catch (Exception ex)
		{
			LogPersistenceError("save-apps", ex);
		}
	}

	private void LoadApps()
	{
		try
		{
			if (!ReliableFileStore.TryReadJson(
				appsFilePath,
				static list => list.Count > 0 && list.All(tab => tab.Apps != null),
				out List<TabConfigItem>? list,
				out bool recovered) || list == null)
			{
				if (File.Exists(appsFilePath) || File.Exists(ReliableFileStore.GetBackupPath(appsFilePath)))
					LogPersistenceEvent("Не удалось прочитать apps_config.json и его резервную копию; текущая раскладка не заменена.");
				return;
			}
			if (recovered) LogPersistenceEvent("Восстановлен apps_config.json из резервной копии.");
			Tabs.Clear();
			foreach (TabConfigItem item in list)
			{
				TabItemData tabItemData = new TabItemData
			{
					Name = item.Name,
					IsListView = item.IsListView,
					IsGridView = item.TabType == TabType.Shortcuts && !item.IsListView,
					TabType = item.TabType,
					NoteContent = (item.NoteContent ?? string.Empty),
					NoteDocument = (item.NoteDocument ?? string.Empty)
				};
				foreach (AppConfigItem app in item.Apps)
				{
					AppItem appItem = new AppItem
					{
						FilePath = (app.FilePath ?? string.Empty),
						CustomIconPath = (app.CustomIconPath ?? string.Empty),
						CustomIconIndex = app.CustomIconIndex,
						Name = app.Name,
						Arguments = app.Arguments ?? string.Empty,
						WorkingDirectory = app.WorkingDirectory ?? string.Empty,
						RunAsAdministrator = app.RunAsAdministrator,
						LaunchMinimized = app.LaunchMinimized,
						ClickMode = app.ClickMode,
						MaxLabelLength = Settings.MaxLabelLength,
						MaxLabelLengthList = Settings.MaxLabelLengthList,
						IconTwoLines = Settings.IconTwoLines,
						ListTwoLines = Settings.ListTwoLines,
						IsSeparator = app.IsSeparator,
						IsLink = app.IsLink,
						IsMissing = !app.IsSeparator && !app.IsLink &&
							!File.Exists(Environment.ExpandEnvironmentVariables(app.FilePath ?? string.Empty)) &&
							!Directory.Exists(Environment.ExpandEnvironmentVariables(app.FilePath ?? string.Empty))
					};
					if (!app.IsSeparator)
					{
						string text = Environment.ExpandEnvironmentVariables(app.CustomIconPath ?? string.Empty);
						string path = ((!string.IsNullOrWhiteSpace(text) && (File.Exists(text) || Directory.Exists(text))) ? text : app.FilePath);
						appItem.IconSource = GetIconFromPath(path, appItem.CustomIconIndex);
						if (string.IsNullOrWhiteSpace(appItem.Name))
						{
							appItem.Name = Path.GetFileNameWithoutExtension(app.FilePath);
						}
					}
					tabItemData.Apps.Add(appItem);
				}
				Tabs.Add(tabItemData);
			}
		}
		catch (Exception ex)
		{
			LogPersistenceError("load-apps", ex);
		}
	}

	private void MenuExit_Click(object sender, RoutedEventArgs e)
	{
		SaveWindowBounds();
		System.Windows.Application.Current.Shutdown();
	}

}
