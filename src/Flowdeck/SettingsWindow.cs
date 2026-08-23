using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using Forms = System.Windows.Forms;

namespace Flowdeck;

public sealed class SettingsWindow : Window
{
	private static readonly SolidColorBrush WindowBrush = Brush("#111419");
	private static readonly SolidColorBrush SidebarBrush = Brush("#15191F");
	private static readonly SolidColorBrush CardBrush = Brush("#1B2027");
	private static readonly SolidColorBrush CardBorderBrush = Brush("#2C333D");
	private static readonly SolidColorBrush InputBrush = Brush("#12161C");
	private static readonly SolidColorBrush TextBrush = Brush("#F4F7FB");
	private static readonly SolidColorBrush MutedBrush = Brush("#AAB3BF");
	private static readonly SolidColorBrush SubtleBrush = Brush("#77818E");
	private static readonly SolidColorBrush AccentBrush = Brush("#6692FF");
	private static readonly SolidColorBrush AccentSoftBrush = Brush("#263A63");
	private static readonly FontFamily UiFont = new("Segoe UI Variable Text, Segoe UI");

	private readonly MainWindow _main;
	private readonly List<Button> _navigationButtons = new();
	private readonly List<UIElement> _pages = new();

	private bool _isInitializing = true;
	private int _selectedPage;
	private ComboBox _language = null!;
	private Slider _iconSize = null!;
	private Slider _iconSpacing = null!;
	private Slider _hoverScale = null!;
	private Slider _backgroundOpacity = null!;
	private TextBox _backgroundColor = null!;
	private TextBox _labelColor = null!;
	private TextBox _separatorColor = null!;
	private CheckBox _showLabels = null!;
	private CheckBox _iconTwoLines = null!;
	private CheckBox _listTwoLines = null!;
	private CheckBox _startMinimized = null!;
	private CheckBox _hideCompactInFullscreen = null!;
	private CheckBox _topmost = null!;
	private CheckBox _startup = null!;
	private CheckBox _runAsAdmin = null!;
	private CheckBox _snapToEdges = null!;
	private CheckBox _adaptiveGridSnap = null!;
	private TextBox _hotkey = null!;
	private TextBlock _hotkeyStatus = null!;

	public SettingsWindow(MainWindow main)
	{
		_main = main;
		Title = T("Настройки лаунчера", "Launcher settings");
		Width = 860;
		Height = 680;
		MinWidth = 730;
		MinHeight = 560;
		WindowStyle = WindowStyle.None;
		ResizeMode = ResizeMode.CanResize;
		WindowChrome.SetWindowChrome(this, new WindowChrome
		{
			CaptionHeight = 0,
			ResizeBorderThickness = new Thickness(6),
			GlassFrameThickness = new Thickness(0),
			CornerRadius = new CornerRadius(0),
			UseAeroCaptionButtons = false
		});
		WindowStartupLocation = main.IsLoaded ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen;
		if (main.IsLoaded)
		{
			Owner = main;
		}

		Background = WindowBrush;
		Foreground = TextBrush;
		FontFamily = UiFont;
		FontSize = 14;
		TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
		TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);
		Content = BuildContent();
		LoadValues();
		ShowPage(0);
		_isInitializing = false;
	}

	private UIElement BuildContent()
	{
		Border frame = new()
		{
			Background = WindowBrush,
			BorderBrush = Brush("#343B46"),
			BorderThickness = new Thickness(1)
		};

		Grid root = new();
		root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(72) });
		root.RowDefinitions.Add(new RowDefinition());
		root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(42) });

		UIElement header = BuildHeader();
		Grid.SetRow(header, 0);
		root.Children.Add(header);

		Grid body = new();
		body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(204) });
		body.ColumnDefinitions.Add(new ColumnDefinition());
		body.Children.Add(BuildSidebar());

		Grid pageHost = new() { Background = WindowBrush };
		Grid.SetColumn(pageHost, 1);
		_pages.Add(CreatePage(BuildAppearancePage()));
		_pages.Add(CreatePage(BuildBehaviorPage()));
		_pages.Add(CreatePage(BuildShortcutsPage()));
		_pages.Add(CreatePage(BuildDataPage()));
		foreach (UIElement page in _pages)
		{
			pageHost.Children.Add(page);
		}
		body.Children.Add(pageHost);
		Grid.SetRow(body, 1);
		root.Children.Add(body);

		UIElement footer = BuildFooter();
		Grid.SetRow(footer, 2);
		root.Children.Add(footer);

		frame.Child = root;
		return frame;
	}

	private UIElement BuildHeader()
	{
		Border header = new()
		{
			Background = Brush("#171B21"),
			BorderBrush = CardBorderBrush,
			BorderThickness = new Thickness(0, 0, 0, 1),
			Padding = new Thickness(24, 0, 14, 0)
		};
		header.MouseLeftButtonDown += (_, e) =>
		{
			if (e.ChangedButton == MouseButton.Left && !IsInsideButton(e.OriginalSource as DependencyObject))
			{
				DragMove();
			}
		};

		Grid grid = new();
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		StackPanel titles = new() { VerticalAlignment = VerticalAlignment.Center };
		titles.Children.Add(new TextBlock
		{
			Text = T("Настройки лаунчера", "Launcher settings"),
			Foreground = TextBrush,
			FontFamily = UiFont,
			FontSize = 20,
			FontWeight = FontWeights.SemiBold
		});
		titles.Children.Add(new TextBlock
		{
			Text = T("Внешний вид, управление и сохранение данных", "Appearance, controls and data management"),
			Foreground = MutedBrush,
			FontSize = 12.5,
			Margin = new Thickness(0, 3, 0, 0)
		});

		Button close = new()
		{
			Content = "×",
			Width = 38,
			Height = 38,
			FontFamily = UiFont,
			FontSize = 22,
			FontWeight = FontWeights.Light,
			Background = Brushes.Transparent,
			Foreground = MutedBrush,
			BorderThickness = new Thickness(0),
			Cursor = Cursors.Hand,
			ToolTip = T("Закрыть", "Close"),
			VerticalAlignment = VerticalAlignment.Center
		};
		close.MouseEnter += (_, _) => { close.Background = Brush("#46252B"); close.Foreground = TextBrush; };
		close.MouseLeave += (_, _) => { close.Background = Brushes.Transparent; close.Foreground = MutedBrush; };
		close.Click += (_, _) => Close();
		Grid.SetColumn(close, 1);
		grid.Children.Add(titles);
		grid.Children.Add(close);
		header.Child = grid;
		return header;
	}

	private UIElement BuildSidebar()
	{
		Border sidebar = new()
		{
			Background = SidebarBrush,
			BorderBrush = CardBorderBrush,
			BorderThickness = new Thickness(0, 0, 1, 0),
			Padding = new Thickness(12, 22, 12, 12)
		};

		StackPanel stack = new();
		stack.Children.Add(new TextBlock
		{
			Text = T("РАЗДЕЛЫ", "SECTIONS"),
			Foreground = SubtleBrush,
			FontSize = 10.5,
			FontWeight = FontWeights.SemiBold,
			Margin = new Thickness(12, 0, 0, 10)
		});
		stack.Children.Add(CreateNavigationButton(T("Внешний вид", "Appearance"), T("Размеры, сетка и цвета", "Sizing, grid and colors"), 0));
		stack.Children.Add(CreateNavigationButton(T("Поведение", "Behavior"), T("Окно и запуск", "Window and startup"), 1));
		stack.Children.Add(CreateNavigationButton(T("Клавиши", "Shortcuts"), T("Горячая клавиша и навигация", "Global hotkey and navigation"), 2));
		stack.Children.Add(CreateNavigationButton(T("Данные", "Data"), T("Импорт и резервные копии", "Import and restore points"), 3));
		sidebar.Child = stack;
		return sidebar;
	}

	private Button CreateNavigationButton(string title, string description, int index)
	{
		StackPanel content = new();
		content.Children.Add(new TextBlock
		{
			Text = title,
			Foreground = TextBrush,
			FontSize = 14,
			FontWeight = FontWeights.SemiBold
		});
		content.Children.Add(new TextBlock
		{
			Text = description,
			Foreground = MutedBrush,
			FontSize = 11.5,
			TextWrapping = TextWrapping.Wrap,
			Margin = new Thickness(0, 3, 0, 0)
		});

		Button button = new()
		{
			Content = content,
			Tag = index,
			Background = Brushes.Transparent,
			BorderBrush = Brushes.Transparent,
			BorderThickness = new Thickness(1),
			Padding = new Thickness(13, 11, 10, 11),
			Margin = new Thickness(0, 0, 0, 6),
			HorizontalContentAlignment = HorizontalAlignment.Left,
			Cursor = Cursors.Hand
		};
		button.Click += (_, _) => ShowPage(index);
		System.Windows.Automation.AutomationProperties.SetName(button, title);
		button.MouseEnter += (_, _) =>
		{
			if (_selectedPage != index) button.Background = Brush("#1E242C");
		};
		button.MouseLeave += (_, _) =>
		{
			if (_selectedPage != index) button.Background = Brushes.Transparent;
		};
		_navigationButtons.Add(button);
		return button;
	}

	private UIElement BuildFooter()
	{
		Border footer = new()
		{
			Background = Brush("#15191F"),
			BorderBrush = CardBorderBrush,
			BorderThickness = new Thickness(0, 1, 0, 0),
			Padding = new Thickness(224, 0, 20, 0)
		};
		StackPanel status = new()
		{
			Orientation = Orientation.Horizontal,
			VerticalAlignment = VerticalAlignment.Center
		};
		status.Children.Add(new Border
		{
			Width = 7,
			Height = 7,
			CornerRadius = new CornerRadius(4),
			Background = Brush("#62C98D"),
			Margin = new Thickness(0, 0, 8, 0)
		});
		status.Children.Add(new TextBlock
		{
			Text = T("Изменения сохраняются автоматически", "Changes are saved automatically"),
			Foreground = MutedBrush,
			FontSize = 11.5,
			VerticalAlignment = VerticalAlignment.Center
		});
		footer.Child = status;
		return footer;
	}

	private UIElement BuildAppearancePage()
	{
		StackPanel page = CreatePageStack(
			T("Внешний вид", "Appearance"),
			T("Настройте плотность, подписи и цветовую схему лаунчера.", "Adjust density, labels and the launcher color scheme."));
		((TextBlock)page.Children[1]).Margin = new Thickness(0, 5, 0, 12);

		_language = CreateComboBox();
		_language.Width = double.NaN;
		_language.HorizontalAlignment = HorizontalAlignment.Stretch;
		StackPanel layout = new();
		layout.Children.Add(CreateField(T("Язык приложения", "Application language"), _language));
		layout.Children.Add(CreateCompactDivider());
		_iconSize = AddCompactSlider(layout, T("Размер иконок", "Icon size"), 32, 112, 1, "px");
		_iconSpacing = AddCompactSlider(layout, T("Расстояние между элементами", "Item spacing"), 2, 32, 1, "px");
		_hoverScale = AddCompactSlider(layout, T("Увеличение при наведении", "Hover enlargement"), 0, 30, 1, "%");
		layout.Children.Add(CreateCompactDivider());
		_showLabels = AddCompactCheck(layout, T("Показывать подписи иконок", "Show icon labels"));
		_iconTwoLines = AddCompactCheck(layout, T("Подписи значков в две строки", "Two-line icon labels"));
		_listTwoLines = AddCompactCheck(layout, T("Подписи списка в две строки", "Two-line list labels"));

		StackPanel colors = new();
		_backgroundColor = AddCompactColorRow(colors, T("Фон приложения", "Application background"), SelectBackgroundColor);
		_backgroundOpacity = AddCompactSlider(colors, T("Прозрачность фона", "Background opacity"), 20, 100, 1, "%");
		_labelColor = AddCompactColorRow(colors, T("Цвет подписей", "Label color"), SelectLabelColor);
		_separatorColor = AddCompactColorRow(colors, T("Цвет разделителей", "Divider color"), SelectSeparatorColor);

		Button reset = CreateButton(T("Сбросить оформление", "Reset appearance"), false);
		reset.Margin = new Thickness(0, 8, 0, 0);
		reset.HorizontalAlignment = HorizontalAlignment.Left;
		reset.Click += ResetAppearance_Click;
		colors.Children.Add(reset);

		Grid columns = new();
		columns.ColumnDefinitions.Add(new ColumnDefinition());
		columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
		columns.ColumnDefinitions.Add(new ColumnDefinition());
		Border layoutCard = CreateCard(
			T("Интерфейс и сетка", "Interface and grid"),
			T("Язык, размеры и подписи.", "Language, sizes and labels."),
			layout);
		Border colorsCard = CreateCard(
			T("Цвета", "Colors"),
			T("HEX-коды и выбор из палитры.", "HEX values and color picker."),
			colors);
		layoutCard.Padding = new Thickness(20, 16, 20, 14);
		colorsCard.Padding = new Thickness(20, 16, 20, 14);
		Grid.SetColumn(colorsCard, 2);
		columns.Children.Add(layoutCard);
		columns.Children.Add(colorsCard);
		page.Children.Add(columns);
		return page;
	}

	private UIElement BuildBehaviorPage()
	{
		StackPanel page = CreatePageStack(
			T("Поведение", "Behavior"),
			T("Управляйте запуском, позиционированием окна и быстрым доступом.", "Manage startup, window positioning and quick access."));
		((TextBlock)page.Children[1]).Margin = new Thickness(0, 5, 0, 12);

		StackPanel window = new();
		_startMinimized = AddCheck(window, T("Запускать в компактном состоянии", "Start in compact mode"), T("После запуска показывается минималистичная капсула.", "Show the minimal capsule after startup."));
		_hideCompactInFullscreen = AddCheck(window, T("Скрывать капсулу в полноэкранных приложениях", "Hide capsule in fullscreen apps"), T("Капсула автоматически возвращается после выхода из полноэкранного режима.", "The capsule returns automatically after leaving fullscreen mode."));
		_topmost = AddCheck(window, T("Показывать поверх остальных окон", "Always on top"), T("Лаунчер остаётся доступным во время работы.", "Keep the launcher available while working."));
		_snapToEdges = AddCheck(window, T("Прилипание к краям экрана", "Snap to screen edges"), T("Окно и компактная капсула привязываются к краям и панели задач.", "Snap the window and capsule to edges and the taskbar."));
		_adaptiveGridSnap = AddCheck(window, T("Магнит ширины сетки", "Grid width magnet"), T("Слегка удерживает ширину перед переносом иконок на новую строку.", "Briefly holds widths before icons wrap to a new row."));
		Border windowCard = CreateCard(T("Окно", "Window"), T("Поведение лаунчера на рабочем столе.", "Launcher behavior on the desktop."), window);
		MakeCompactCard(windowCard);
		windowCard.Margin = new Thickness(0);

		StackPanel startup = new();
		_startup = AddCheck(startup, T("Запускать вместе с Windows", "Run at Windows startup"), T("Лаунчер будет готов сразу после входа в систему.", "The launcher is ready immediately after sign-in."));
		_runAsAdmin = AddCheck(startup, T("Запускать с правами администратора", "Run launcher as administrator"), T("Нужно только для приложений, требующих повышенных прав.", "Only needed for applications requiring elevation."));
		Border startupCard = CreateCard(T("Запуск", "Startup"), T("Параметры автоматического старта приложения.", "Automatic launcher startup options."), startup);
		MakeCompactCard(startupCard);

		StackPanel rightColumn = new();
		rightColumn.Children.Add(startupCard);

		Grid columns = new();
		columns.ColumnDefinitions.Add(new ColumnDefinition());
		columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
		columns.ColumnDefinitions.Add(new ColumnDefinition());
		Grid.SetColumn(rightColumn, 2);
		columns.Children.Add(windowCard);
		columns.Children.Add(rightColumn);
		page.Children.Add(columns);
		return page;
	}

	private UIElement BuildShortcutsPage()
	{
		StackPanel page = CreatePageStack(T("Клавиши", "Shortcuts"), T("Настройте глобальный вызов и посмотрите все команды клавиатуры.", "Configure the global hotkey and review keyboard commands."));
		_hotkey = CreateTextBox();
		_hotkey.IsReadOnly = true;
		_hotkey.PreviewKeyDown += Hotkey_PreviewKeyDown;
		_hotkeyStatus = new TextBlock { Foreground = MutedBrush, FontSize = 12.5, Margin = new Thickness(0, 10, 0, 0), TextWrapping = TextWrapping.Wrap };
		StackPanel global = new();
		global.Children.Add(CreateField(T("Комбинация показа / капсулы", "Show / capsule combination"), _hotkey));
		global.Children.Add(_hotkeyStatus);
		page.Children.Add(CreateCard(T("Глобальная комбинация", "Global combination"), T("Нажмите новую комбинацию. При конфликте останется предыдущая рабочая.", "Press a new combination. If it conflicts, the previous working one remains active."), global));

		Grid commands = new();
		commands.ColumnDefinitions.Add(new ColumnDefinition());
		commands.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
		commands.ColumnDefinitions.Add(new ColumnDefinition());
		StackPanel left = new();
		StackPanel right = new();
		AddShortcutRow(left, "Ctrl + F", T("Фокус на поиске", "Focus search"));
		AddShortcutRow(left, "← ↑ → ↓", T("Навигация по сетке и результатам", "Navigate grid and results"));
		AddShortcutRow(left, "Enter", T("Запуск выбранного ярлыка", "Launch focused shortcut"));
		AddShortcutRow(left, "Esc", T("Очистить поиск или выделение", "Clear search or selection"));
		AddShortcutRow(right, "Ctrl + Tab", T("Следующая вкладка", "Next tab"));
		AddShortcutRow(right, "Ctrl + Shift + Tab", T("Предыдущая вкладка", "Previous tab"));
		AddShortcutRow(right, "Alt + 1…9", T("Вкладка по номеру", "Open tab by number"));
		AddShortcutRow(right, "Ctrl / Shift + click", T("Мультивыбор и диапазон", "Multi-select and range"));
		Grid.SetColumn(right, 2); commands.Children.Add(left); commands.Children.Add(right);
		page.Children.Add(CreateCard(T("Фиксированные команды", "Fixed commands"), T("Эти сочетания не требуют настройки.", "These shortcuts do not require configuration."), commands));
		return page;
	}

	private static void AddShortcutRow(Panel panel, string keys, string action)
	{
		Grid row = new() { Margin = new Thickness(0, 5, 0, 8) };
		row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
		row.ColumnDefinitions.Add(new ColumnDefinition());
		TextBlock key = new() { Text = keys, Foreground = TextBrush, FontWeight = FontWeights.SemiBold };
		TextBlock description = new() { Text = action, Foreground = MutedBrush, TextWrapping = TextWrapping.Wrap };
		Grid.SetColumn(description, 1); row.Children.Add(key); row.Children.Add(description); panel.Children.Add(row);
	}

	private UIElement BuildDataPage()
	{
		StackPanel page = CreatePageStack(
			T("Данные", "Data"),
			T("Переносите конфигурацию и управляйте резервными копиями.", "Transfer configuration and manage restore points."));

		StackPanel transfer = new();
		transfer.Children.Add(new TextBlock
		{
			Text = T("Перед импортом автоматически создаётся резервная копия текущих приложений и настроек.", "A restore point is created automatically before import."),
			Foreground = MutedBrush,
			FontSize = 13,
			TextWrapping = TextWrapping.Wrap,
			LineHeight = 20,
			Margin = new Thickness(0, 0, 0, 18)
		});
		WrapPanel buttons = new();
		Button import = CreateButton(T("Импортировать JSON", "Import JSON"), true);
		import.Click += (_, _) => _main.ImportApps();
		Button export = CreateButton(T("Экспортировать JSON", "Export JSON"), false);
		export.Click += (_, _) => _main.ExportApps();
		buttons.Children.Add(import);
		buttons.Children.Add(export);
		transfer.Children.Add(buttons);
		StackPanel profileOptions = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 5) };
		CheckBox profileApps = new() { Content = T("Приложения и вкладки", "Applications and tabs"), IsChecked = true, Foreground = TextBrush, Margin = new Thickness(0, 0, 18, 0) };
		CheckBox profileSettings = new() { Content = T("Настройки", "Settings"), IsChecked = true, Foreground = TextBrush };
		profileOptions.Children.Add(profileApps); profileOptions.Children.Add(profileSettings); transfer.Children.Add(profileOptions);
		WrapPanel profileButtons = new() { Margin = new Thickness(0, 10, 0, 0) };
		Button importProfile = CreateButton(T("Импортировать .flowdeckprofile", "Import .flowdeckprofile"), true);
		importProfile.Click += (_, _) => _main.ImportProfile(profileApps.IsChecked == true, profileSettings.IsChecked == true);
		Button exportProfile = CreateButton(T("Экспортировать .flowdeckprofile", "Export .flowdeckprofile"), false);
		exportProfile.Click += (_, _) => _main.ExportProfile();
		profileButtons.Children.Add(importProfile);
		profileButtons.Children.Add(exportProfile);
		transfer.Children.Add(profileButtons);
		page.Children.Add(CreateCard(T("Конфигурация", "Configuration"), T("Сохранение и перенос списка приложений.", "Save and transfer applications and settings."), transfer));

		StackPanel backupsPanel = new();
		backupsPanel.Children.Add(new TextBlock
		{
			Text = T("Здесь хранятся автоматические копии, созданные перед важными изменениями.", "Automatic restore points created before important changes are stored here."),
			Foreground = MutedBrush,
			FontSize = 13,
			TextWrapping = TextWrapping.Wrap,
			LineHeight = 20,
			Margin = new Thickness(0, 0, 0, 18)
		});
		ListBox restorePoints = new() { Height = 128, Background = InputBrush, Foreground = TextBrush, BorderBrush = CardBorderBrush, DisplayMemberPath = nameof(RestorePointInfo.DisplayName), ItemsSource = _main.GetRestorePoints(), Margin = new Thickness(0, 0, 0, 10) };
		backupsPanel.Children.Add(restorePoints);
		TextBlock composition = new() { Foreground = MutedBrush, FontSize = 12, Margin = new Thickness(0, 0, 0, 9) };
		restorePoints.SelectionChanged += (_, _) =>
		{
			composition.Text = restorePoints.SelectedItem is RestorePointInfo point
				? T("Состав: ", "Contents: ") + string.Join(", ", new[] { point.HasApps ? T("приложения и вкладки", "applications and tabs") : null, point.HasSettings ? T("настройки", "settings") : null }.Where(value => value != null))
				: T("Выберите точку для просмотра состава.", "Select a point to view its contents.");
		};
		composition.Text = T("Выберите точку для просмотра состава.", "Select a point to view its contents.");
		backupsPanel.Children.Add(composition);
		StackPanel restoreOptions = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
		CheckBox restoreApps = new() { Content = T("Приложения и вкладки", "Applications and tabs"), IsChecked = true, Foreground = TextBrush, Margin = new Thickness(0, 0, 18, 0) };
		CheckBox restoreSettings = new() { Content = T("Настройки", "Settings"), IsChecked = true, Foreground = TextBrush };
		restoreOptions.Children.Add(restoreApps); restoreOptions.Children.Add(restoreSettings); backupsPanel.Children.Add(restoreOptions);
		WrapPanel backupButtons = new();
		Button createPoint = CreateButton(T("Создать точку", "Create point"), true);
		createPoint.Click += (_, _) => { _main.CreateConfigurationBackup("manual"); restorePoints.ItemsSource = _main.GetRestorePoints(); };
		Button restore = CreateButton(T("Восстановить", "Restore"), false);
		restore.Click += (_, _) =>
		{
			if (restorePoints.SelectedItem is RestorePointInfo point)
			{
				try { _main.RestorePoint(point, restoreApps.IsChecked == true, restoreSettings.IsChecked == true); restorePoints.ItemsSource = _main.GetRestorePoints(); }
				catch (Exception ex) { MessageBox.Show(ex.Message, T("Ошибка", "Error"), MessageBoxButton.OK, MessageBoxImage.Error); }
			}
		};
		Button backups = CreateButton(T("Открыть папку", "Open folder"), false);
		backups.HorizontalAlignment = HorizontalAlignment.Left;
		backups.Click += (_, _) =>
		{
			string folder = _main.GetBackupsDirectory();
			Directory.CreateDirectory(folder);
			Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
		};
		backupButtons.Children.Add(createPoint); backupButtons.Children.Add(restore); backupButtons.Children.Add(backups); backupsPanel.Children.Add(backupButtons);
		page.Children.Add(CreateCard(T("Резервные точки", "Restore points"), T("Хранятся последние 20 полных точек. Перед восстановлением создаётся новая.", "The latest 20 complete points are retained. A new point is made before restore."), backupsPanel));
		return page;
	}

	private ScrollViewer CreatePage(UIElement content)
	{
		return new ScrollViewer
		{
			Content = content,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
			PanningMode = PanningMode.VerticalOnly,
			Padding = new Thickness(24, 22, 18, 26)
		};
	}

	private StackPanel CreatePageStack(string title, string subtitle)
	{
		StackPanel panel = new();
		panel.Children.Add(new TextBlock
		{
			Text = title,
			Foreground = TextBrush,
			FontSize = 25,
			FontWeight = FontWeights.SemiBold
		});
		panel.Children.Add(new TextBlock
		{
			Text = subtitle,
			Foreground = MutedBrush,
			FontSize = 13,
			TextWrapping = TextWrapping.Wrap,
			LineHeight = 20,
			Margin = new Thickness(0, 5, 0, 22)
		});
		return panel;
	}

	private Border CreateCard(string title, string description, UIElement content)
	{
		StackPanel stack = new();
		stack.Children.Add(new TextBlock
		{
			Text = title,
			Foreground = TextBrush,
			FontSize = 16,
			FontWeight = FontWeights.SemiBold
		});
		stack.Children.Add(new TextBlock
		{
			Text = description,
			Foreground = MutedBrush,
			FontSize = 12.5,
			TextWrapping = TextWrapping.Wrap,
			LineHeight = 19,
			Margin = new Thickness(0, 4, 0, 18)
		});
		stack.Children.Add(content);
		return new Border
		{
			Background = CardBrush,
			BorderBrush = CardBorderBrush,
			BorderThickness = new Thickness(1),
			CornerRadius = new CornerRadius(10),
			Padding = new Thickness(20, 18, 20, 20),
			Margin = new Thickness(0, 0, 0, 14),
			Child = stack
		};
	}

	private void MakeCompactCard(Border card)
	{
		card.Padding = new Thickness(20, 16, 20, 14);
		if (card.Child is StackPanel stack && stack.Children.Count > 1 && stack.Children[1] is TextBlock description)
		{
			description.Margin = new Thickness(0, 4, 0, 10);
		}
	}

	private UIElement CreateField(string label, Control control)
	{
		StackPanel field = new();
		field.Children.Add(new TextBlock
		{
			Text = label,
			Foreground = MutedBrush,
			FontSize = 12,
			FontWeight = FontWeights.SemiBold,
			Margin = new Thickness(0, 0, 0, 7)
		});
		field.Children.Add(control);
		return field;
	}

	private Slider AddSlider(Panel panel, string title, string description, double minimum, double maximum, double tick, string suffix)
	{
		Grid row = new() { Margin = new Thickness(0, 0, 0, 18) };
		row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		row.ColumnDefinitions.Add(new ColumnDefinition());
		row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		StackPanel labels = new();
		labels.Children.Add(new TextBlock
		{
			Text = title,
			Foreground = TextBrush,
			FontSize = 13.5,
			FontWeight = FontWeights.Medium
		});
		labels.Children.Add(new TextBlock
		{
			Text = description,
			Foreground = MutedBrush,
			FontSize = 11.5,
			TextWrapping = TextWrapping.Wrap,
			Margin = new Thickness(0, 3, 16, 0)
		});

		TextBlock valueText = new()
		{
			Foreground = Brush("#DCE6FF"),
			FontSize = 12,
			FontWeight = FontWeights.SemiBold,
			VerticalAlignment = VerticalAlignment.Top
		};
		Border valuePill = new()
		{
			Background = AccentSoftBrush,
			CornerRadius = new CornerRadius(6),
			Padding = new Thickness(9, 4, 9, 4),
			MinWidth = 58,
			HorizontalAlignment = HorizontalAlignment.Right,
			Child = valueText
		};
		Grid.SetColumn(valuePill, 1);

		Slider slider = new()
		{
			Minimum = minimum,
			Maximum = maximum,
			TickFrequency = tick,
			IsSnapToTickEnabled = true,
			Height = 28,
			Margin = new Thickness(0, 8, 0, 0),
			Foreground = AccentBrush
		};
		slider.ValueChanged += (_, _) =>
		{
			valueText.Text = $"{Math.Round(slider.Value)} {suffix}";
			UpdateSettings();
		};
		Grid.SetRow(slider, 1);
		Grid.SetColumnSpan(slider, 2);
		row.Children.Add(labels);
		row.Children.Add(valuePill);
		row.Children.Add(slider);
		panel.Children.Add(row);
		return slider;
	}

	private Slider AddCompactSlider(Panel panel, string title, double minimum, double maximum, double tick, string suffix)
	{
		Grid row = new() { Margin = new Thickness(0, 0, 0, 7) };
		row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		row.ColumnDefinitions.Add(new ColumnDefinition());
		row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		TextBlock label = new()
		{
			Text = title,
			Foreground = TextBrush,
			FontSize = 12.5,
			FontWeight = FontWeights.Medium,
			VerticalAlignment = VerticalAlignment.Center
		};
		TextBlock valueText = new()
		{
			Foreground = Brush("#DCE6FF"),
			FontSize = 11.5,
			FontWeight = FontWeights.SemiBold
		};
		Border valuePill = new()
		{
			Background = AccentSoftBrush,
			CornerRadius = new CornerRadius(5),
			Padding = new Thickness(8, 3, 8, 3),
			MinWidth = 52,
			HorizontalAlignment = HorizontalAlignment.Right,
			Child = valueText
		};
		Grid.SetColumn(valuePill, 1);

		Slider slider = new()
		{
			Minimum = minimum,
			Maximum = maximum,
			TickFrequency = tick,
			IsSnapToTickEnabled = true,
			Height = 22,
			Margin = new Thickness(0, 3, 0, 0),
			Foreground = AccentBrush
		};
		slider.ValueChanged += (_, _) =>
		{
			valueText.Text = $"{Math.Round(slider.Value)} {suffix}";
			UpdateSettings();
		};
		Grid.SetRow(slider, 1);
		Grid.SetColumnSpan(slider, 2);
		row.Children.Add(label);
		row.Children.Add(valuePill);
		row.Children.Add(slider);
		panel.Children.Add(row);
		return slider;
	}

	private CheckBox AddCheck(Panel panel, string title, string description)
	{
		StackPanel copy = new();
		copy.Children.Add(new TextBlock
		{
			Text = title,
			Foreground = TextBrush,
			FontSize = 13.5,
			FontWeight = FontWeights.Medium,
			TextWrapping = TextWrapping.Wrap
		});
		copy.Children.Add(new TextBlock
		{
			Text = description,
			Foreground = MutedBrush,
			FontSize = 11.5,
			TextWrapping = TextWrapping.Wrap,
			Margin = new Thickness(0, 3, 0, 0)
		});
		CheckBox check = new()
		{
			Content = copy,
			Foreground = TextBrush,
			Margin = new Thickness(0, 0, 0, 14),
			VerticalContentAlignment = VerticalAlignment.Top,
			Cursor = Cursors.Hand
		};
		check.Click += (_, _) => UpdateSettings();
		panel.Children.Add(check);
		return check;
	}

	private CheckBox AddCompactCheck(Panel panel, string title)
	{
		CheckBox check = new()
		{
			Content = new TextBlock
			{
				Text = title,
				Foreground = TextBrush,
				FontSize = 12.5,
				FontWeight = FontWeights.Medium,
				TextWrapping = TextWrapping.Wrap
			},
			Foreground = TextBrush,
			Margin = new Thickness(0, 0, 0, 5),
			VerticalContentAlignment = VerticalAlignment.Center,
			Cursor = Cursors.Hand
		};
		check.Click += (_, _) => UpdateSettings();
		panel.Children.Add(check);
		return check;
	}

	private TextBox AddColorRow(Panel panel, string title, string description, RoutedEventHandler chooseHandler)
	{
		Grid row = new() { Margin = new Thickness(0, 0, 0, 16) };
		row.ColumnDefinitions.Add(new ColumnDefinition());
		row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(146) });
		row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		StackPanel labels = new();
		labels.Children.Add(new TextBlock
		{
			Text = title,
			Foreground = TextBrush,
			FontSize = 13.5,
			FontWeight = FontWeights.Medium
		});
		labels.Children.Add(new TextBlock
		{
			Text = description,
			Foreground = MutedBrush,
			FontSize = 11.5,
			TextWrapping = TextWrapping.Wrap,
			Margin = new Thickness(0, 3, 12, 0)
		});
		TextBox text = CreateTextBox();
		text.Margin = new Thickness(8, 0, 0, 0);
		text.TextChanged += (_, _) => UpdateSettings();
		Button choose = CreateButton(T("Выбрать", "Choose"), false);
		choose.Margin = new Thickness(8, 0, 0, 0);
		choose.Click += chooseHandler;
		Grid.SetColumn(text, 1);
		Grid.SetColumn(choose, 2);
		row.Children.Add(labels);
		row.Children.Add(text);
		row.Children.Add(choose);
		panel.Children.Add(row);
		return text;
	}

	private TextBox AddCompactColorRow(Panel panel, string title, RoutedEventHandler chooseHandler)
	{
		StackPanel row = new() { Margin = new Thickness(0, 0, 0, 12) };
		row.Children.Add(new TextBlock
		{
			Text = title,
			Foreground = TextBrush,
			FontSize = 12.5,
			FontWeight = FontWeights.Medium,
			Margin = new Thickness(0, 0, 0, 5)
		});

		Grid controls = new();
		controls.ColumnDefinitions.Add(new ColumnDefinition());
		controls.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		TextBox text = CreateTextBox();
		text.TextChanged += (_, _) => UpdateSettings();
		Button choose = CreateButton(T("Выбрать", "Choose"), false);
		choose.Margin = new Thickness(8, 0, 0, 0);
		choose.Click += chooseHandler;
		Grid.SetColumn(choose, 1);
		controls.Children.Add(text);
		controls.Children.Add(choose);
		row.Children.Add(controls);
		panel.Children.Add(row);
		return text;
	}

	private UIElement CreateDivider()
	{
		return new Border
		{
			Height = 1,
			Background = CardBorderBrush,
			Margin = new Thickness(0, 2, 0, 18)
		};
	}

	private UIElement CreateCompactDivider()
	{
		return new Border
		{
			Height = 1,
			Background = CardBorderBrush,
			Margin = new Thickness(0, 2, 0, 10)
		};
	}

	private ComboBox CreateComboBox()
	{
		return new ComboBox
		{
			Height = 38,
			Width = 280,
			HorizontalAlignment = HorizontalAlignment.Left,
			VerticalContentAlignment = VerticalAlignment.Center,
			Padding = new Thickness(10, 0, 10, 0),
			Background = Brush("#F1F4F8"),
			Foreground = Brush("#161A20"),
			BorderBrush = Brush("#586270"),
			BorderThickness = new Thickness(1),
			FontFamily = UiFont,
			FontSize = 13
		};
	}

	private TextBox CreateTextBox()
	{
		return new TextBox
		{
			Height = 38,
			VerticalContentAlignment = VerticalAlignment.Center,
			Padding = new Thickness(11, 0, 11, 0),
			Background = InputBrush,
			Foreground = TextBrush,
			CaretBrush = TextBrush,
			BorderBrush = Brush("#49525E"),
			BorderThickness = new Thickness(1),
			FontFamily = UiFont,
			FontSize = 13
		};
	}

	private Button CreateButton(string text, bool primary)
	{
		Button button = new()
		{
			Content = new TextBlock
			{
				Text = text,
				Foreground = primary ? Brushes.White : TextBrush,
				FontFamily = UiFont,
				FontSize = 12.5,
				FontWeight = FontWeights.SemiBold
			},
			Padding = new Thickness(14, 8, 14, 8),
			Margin = new Thickness(0, 0, 8, 8),
			Background = primary ? AccentBrush : Brush("#252B34"),
			Foreground = TextBrush,
			BorderBrush = primary ? AccentBrush : Brush("#48515D"),
			BorderThickness = new Thickness(1),
			Cursor = Cursors.Hand
		};
		Color normal = primary ? Color.FromRgb(102, 146, 255) : Color.FromRgb(37, 43, 52);
		Color hover = primary ? Color.FromRgb(120, 158, 255) : Color.FromRgb(49, 57, 68);
		button.MouseEnter += (_, _) => button.Background = new SolidColorBrush(hover);
		button.MouseLeave += (_, _) => button.Background = new SolidColorBrush(normal);
		return button;
	}

	private void ShowPage(int index)
	{
		_selectedPage = index;
		for (int i = 0; i < _pages.Count; i++)
		{
			_pages[i].Visibility = i == index ? Visibility.Visible : Visibility.Collapsed;
		}
		for (int i = 0; i < _navigationButtons.Count; i++)
		{
			bool selected = i == index;
			_navigationButtons[i].Background = selected ? AccentSoftBrush : Brushes.Transparent;
			_navigationButtons[i].BorderBrush = selected ? Brush("#3C5F9D") : Brushes.Transparent;
		}
	}

	private bool IsInsideButton(DependencyObject? element)
	{
		while (element != null)
		{
			if (element is Button)
			{
				return true;
			}
			try
			{
				element = VisualTreeHelper.GetParent(element);
			}
			catch
			{
				element = LogicalTreeHelper.GetParent(element);
			}
		}
		return false;
	}

	private void LoadValues()
	{
		_language.ItemsSource = LocManager.AvailableLanguages;
		_language.DisplayMemberPath = "Value";
		_language.SelectedValuePath = "Key";
		_language.SelectedValue = _main.Settings.Language;
		_iconSize.Value = _main.Settings.IconSize;
		_iconSpacing.Value = _main.Settings.IconSpacing;
		_hoverScale.Value = _main.Settings.HoverScale;
		_backgroundOpacity.Value = _main.Settings.BackgroundOpacity * 100;
		_backgroundColor.Text = _main.Settings.BackgroundColorHex;
		_labelColor.Text = _main.Settings.LabelColorHex;
		_separatorColor.Text = _main.Settings.SeparatorColorHex;
		_showLabels.IsChecked = _main.Settings.ShowLabels;
		_iconTwoLines.IsChecked = _main.Settings.IconTwoLines;
		_listTwoLines.IsChecked = _main.Settings.ListTwoLines;
		_startMinimized.IsChecked = _main.Settings.StartMinimized;
		_hideCompactInFullscreen.IsChecked = _main.Settings.HideCompactInFullscreen;
		_topmost.IsChecked = _main.Settings.IsAlwaysOnTop;
		_startup.IsChecked = _main.Settings.RunAtStartup;
		_runAsAdmin.IsChecked = _main.Settings.RunAsAdmin;
		_snapToEdges.IsChecked = _main.Settings.SnapToEdges;
		_adaptiveGridSnap.IsChecked = _main.Settings.AdaptiveGridSnap;
		_hotkey.Text = GetHotkeyString(_main.Settings.HotkeyModifier, _main.Settings.HotkeyKey);
		_hotkeyStatus.Text = _main.HotkeyStatus;
		_language.SelectionChanged += Language_SelectionChanged;
	}

	private void Language_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (_isInitializing || !IsLoaded) return;
		UpdateSettings();
		int page = _selectedPage;
		_isInitializing = true;
		_navigationButtons.Clear();
		_pages.Clear();
		Title = T("Настройки лаунчера", "Launcher settings");
		Content = BuildContent();
		LoadValues();
		ShowPage(page);
		_isInitializing = false;
	}

	private void UpdateSettings()
	{
		if (_isInitializing || !IsLoaded)
		{
			return;
		}
		if (_language.SelectedValue is string language)
		{
			_main.Settings.Language = language;
		}
		_main.Settings.IconSize = _iconSize.Value;
		_main.Settings.IconSpacing = _iconSpacing.Value;
		_main.Settings.HoverScale = (int)_hoverScale.Value;
		_main.Settings.BackgroundOpacity = _backgroundOpacity.Value / 100;
		_main.Settings.BackgroundColorHex = NormalizeColor(_backgroundColor.Text, "#222222");
		_main.Settings.LabelColorHex = NormalizeColor(_labelColor.Text, "#FFFFFF");
		_main.Settings.SeparatorColorHex = NormalizeColor(_separatorColor.Text, "#FFFFFF");
		_main.Settings.ShowLabels = _showLabels.IsChecked == true;
		_main.Settings.IconTwoLines = _iconTwoLines.IsChecked == true;
		_main.Settings.ListTwoLines = _listTwoLines.IsChecked == true;
		_main.Settings.StartMinimized = _startMinimized.IsChecked == true;
		_main.Settings.HideCompactInFullscreen = _hideCompactInFullscreen.IsChecked == true;
		_main.Settings.IsAlwaysOnTop = _topmost.IsChecked == true;
		_main.Settings.RunAtStartup = _startup.IsChecked == true;
		_main.Settings.RunAsAdmin = _runAsAdmin.IsChecked == true;
		_main.Settings.SnapToEdges = _snapToEdges.IsChecked == true;
		_main.Settings.AdaptiveGridSnap = _adaptiveGridSnap.IsChecked == true;
		_main.ApplyLiveSettings();
	}

	private string NormalizeColor(string value, string fallback)
	{
		try
		{
			_ = ColorConverter.ConvertFromString(value);
			return value;
		}
		catch
		{
			return fallback;
		}
	}

	private void ResetAppearance_Click(object sender, RoutedEventArgs e)
	{
		_iconSize.Value = 64;
		_iconSpacing.Value = 10;
		_hoverScale.Value = 8;
		_backgroundOpacity.Value = 82;
		_backgroundColor.Text = "#222222";
		_labelColor.Text = "#FFFFFF";
		_separatorColor.Text = "#FFFFFF";
		_showLabels.IsChecked = true;
		_iconTwoLines.IsChecked = true;
		_listTwoLines.IsChecked = false;
		UpdateSettings();
	}

	private void SelectBackgroundColor(object sender, RoutedEventArgs e) => ChooseColor(_backgroundColor);
	private void SelectLabelColor(object sender, RoutedEventArgs e) => ChooseColor(_labelColor);
	private void SelectSeparatorColor(object sender, RoutedEventArgs e) => ChooseColor(_separatorColor);

	private void ChooseColor(TextBox target)
	{
		using Forms.ColorDialog dialog = new();
		try
		{
			Color color = (Color)ColorConverter.ConvertFromString(target.Text);
			dialog.Color = System.Drawing.Color.FromArgb(color.A, color.R, color.G, color.B);
		}
		catch
		{
		}
		if (dialog.ShowDialog() == Forms.DialogResult.OK)
		{
			target.Text = $"#{dialog.Color.R:X2}{dialog.Color.G:X2}{dialog.Color.B:X2}";
		}
	}

	private string GetHotkeyString(uint modifiers, uint key)
	{
		List<string> parts = new();
		if ((modifiers & 2) != 0) parts.Add("Ctrl");
		if ((modifiers & 4) != 0) parts.Add("Shift");
		if ((modifiers & 1) != 0) parts.Add("Alt");
		if ((modifiers & 8) != 0) parts.Add("Win");
		parts.Add(KeyInterop.KeyFromVirtualKey((int)key).ToString());
		return string.Join(" + ", parts);
	}

	private void Hotkey_PreviewKeyDown(object sender, KeyEventArgs e)
	{
		e.Handled = true;
		Key key = e.Key == Key.System ? e.SystemKey : e.Key;
		if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
		{
			return;
		}
		uint modifiers = 0;
		if ((Keyboard.Modifiers & ModifierKeys.Control) != 0) modifiers |= 2;
		if ((Keyboard.Modifiers & ModifierKeys.Alt) != 0) modifiers |= 1;
		if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0) modifiers |= 4;
		if ((Keyboard.Modifiers & ModifierKeys.Windows) != 0) modifiers |= 8;
		uint virtualKey = (uint)KeyInterop.VirtualKeyFromKey(key);
		if (_main.TrySetGlobalHotkey(modifiers, virtualKey, out string status))
		{
			_hotkey.Text = GetHotkeyString(modifiers, virtualKey);
		}
		else
		{
			_hotkey.Text = GetHotkeyString(_main.Settings.HotkeyModifier, _main.Settings.HotkeyKey);
		}
		_hotkeyStatus.Text = status;
	}

	private static SolidColorBrush Brush(string hex)
	{
		return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
	}

	private string T(string russian, string english) => _main.Settings.Language == "ru" ? russian : english;
}
