using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Documents;
using System.Windows.Threading;
using Flowdeck;

internal static class Program
{
	[STAThread]
	private static void Main(string[] args)
	{
		Application application = new Application();
		AppSettings rowSpacingSettings = new AppSettings { IconSize = 64, IconSpacing = 10, HoverScale = 19, ShowLabels = true, IconTwoLines = true };
		if (rowSpacingSettings.SafeRowGap < 6 || rowSpacingSettings.IconMargin.Top - rowSpacingSettings.IconMargin.Bottom < 6)
		{
			throw new InvalidOperationException("The adaptive grid does not reserve a safe gap between rows.");
		}
		AppSettings maximumHoverSettings = new AppSettings { IconSize = 112, IconSpacing = 2, HoverScale = 30, ShowLabels = true, IconTwoLines = true };
		double requiredOverflowGap = (maximumHoverSettings.IconSize + 32) * 0.30 * 0.72 - maximumHoverSettings.IconSpacing + 2;
		if (maximumHoverSettings.SafeRowGap + 0.01 < requiredOverflowGap)
		{
			throw new InvalidOperationException("The safe row gap does not grow with hover enlargement.");
		}
		AppSettings lockDefaults = new AppSettings();
		if (lockDefaults.LayoutLockEnabled || !lockDefaults.LockWindowSize || !lockDefaults.LockWindowPosition || !lockDefaults.LockItemOrder || !lockDefaults.LockStructure)
		{
			throw new InvalidOperationException("Layout-lock defaults are not migration-safe.");
		}
		if (!lockDefaults.HideCompactInFullscreen)
		{
			throw new InvalidOperationException("Fullscreen capsule hiding must be enabled by default.");
		}
		Type systemWindowBehavior = typeof(MainWindow).Assembly.GetType("Flowdeck.SystemWindowBehavior")
			?? throw new InvalidOperationException("System-window behavior helper was not found.");
		if (typeof(MainWindow).Assembly.GetType("Flowdeck.DesktopForegroundWatcher") != null)
		{
			throw new InvalidOperationException("Desktop foreground watching must not trigger compact mode.");
		}
		MethodInfo isSystemMinimizeCommand = systemWindowBehavior.GetMethod("IsSystemMinimizeCommand", BindingFlags.Static | BindingFlags.Public)
			?? throw new InvalidOperationException("System minimize detector was not found.");
		if (isSystemMinimizeCommand.Invoke(null, new object[] { 0x0112, (nint)0xF020 }) is not true ||
			isSystemMinimizeCommand.Invoke(null, new object[] { 0x0112, (nint)0xF030 }) is not false)
		{
			throw new InvalidOperationException("System minimize commands are not filtered correctly.");
		}
		MethodInfo isDesktopWindowClass = systemWindowBehavior.GetMethod("IsDesktopWindowClass", BindingFlags.Static | BindingFlags.Public)
			?? throw new InvalidOperationException("Desktop foreground detector was not found.");
		if (isDesktopWindowClass.Invoke(null, new object[] { "Progman" }) is not true ||
			isDesktopWindowClass.Invoke(null, new object[] { "WorkerW" }) is not true ||
			isDesktopWindowClass.Invoke(null, new object[] { "Chrome_WidgetWin_1" }) is not false)
		{
			throw new InvalidOperationException("Desktop foreground window classes are not detected correctly.");
		}
		MethodInfo coversMonitorBounds = typeof(CompactLauncherWindow).GetMethod("CoversMonitorBounds", BindingFlags.Static | BindingFlags.NonPublic)
			?? throw new InvalidOperationException("Fullscreen bounds detector was not found.");
		bool exactFullscreen = (bool)(coversMonitorBounds.Invoke(null, new object[] { new Rect(0, 0, 1920, 1080), new Rect(0, 0, 1920, 1080) }) ?? false);
		bool maximizedWorkArea = (bool)(coversMonitorBounds.Invoke(null, new object[] { new Rect(0, 0, 1920, 1040), new Rect(0, 0, 1920, 1080) }) ?? false);
		if (!exactFullscreen || maximizedWorkArea)
		{
			throw new InvalidOperationException("Fullscreen bounds detection confuses fullscreen and maximized windows.");
		}
		MainWindow mainWindow = new MainWindow();
		TabItemData firstTab = new TabItemData { Name = "First", TabType = TabType.Shortcuts, IsGridView = true };
		TabItemData secondTab = new TabItemData { Name = "Second", TabType = TabType.Shortcuts, IsGridView = true };
		AppItem alpha = new AppItem { Name = "Alpha", FilePath = @"C:\Tests\Alpha.exe" };
		AppItem beta = new AppItem { Name = "Beta Tool", FilePath = @"C:\Tests\Beta.exe" };
		AppItem images = new AppItem { Name = "Images", FilePath = @"C:\Tests\Images" };
		AppItem internet = new AppItem { Name = "Internet", FilePath = @"C:\Tests\Internet.exe" };
		AppItem irfanView = new AppItem { Name = "IrfanView", FilePath = @"C:\Tests\IrfanView.exe" };
		AppItem unrelatedPath = new AppItem { Name = "Other", FilePath = @"C:\Images\Other.exe" };
		firstTab.Apps.Add(alpha);
		firstTab.Apps.Add(images);
		firstTab.Apps.Add(internet);
		secondTab.Apps.Add(beta);
		secondTab.Apps.Add(irfanView);
		secondTab.Apps.Add(unrelatedPath);
		mainWindow.Tabs.Clear();
		mainWindow.Tabs.Add(firstTab);
		mainWindow.Tabs.Add(secondTab);
		mainWindow.SelectedTab = firstTab;
		TextBox searchBox = (TextBox)(typeof(MainWindow).GetField("searchBox", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(mainWindow)
			?? throw new InvalidOperationException("Search box was not created."));
		searchBox.Text = "Beta";
		if (mainWindow.SelectedTab == firstTab || mainWindow.SelectedTab?.Apps.Count != 1 || mainWindow.SelectedTab.Apps[0] != beta || beta.SearchSourceTab != "Second")
		{
			throw new InvalidOperationException("Global search did not return the application from another tab.");
		}
		if (firstTab.Apps.Count != 3 || secondTab.Apps.Count != 3)
		{
			throw new InvalidOperationException("Global search changed a saved tab.");
		}
		searchBox.Text = "I";
		if (mainWindow.SelectedTab?.Apps.Count != 3 || mainWindow.SelectedTab.Apps.Contains(unrelatedPath))
		{
			throw new InvalidOperationException("One-letter incremental search returned an unexpected set.");
		}
		searchBox.Text = "Im";
		if (mainWindow.SelectedTab?.Apps.Count != 1 || mainWindow.SelectedTab.Apps[0] != images)
		{
			throw new InvalidOperationException("Incremental search did not narrow the results while typing.");
		}
		searchBox.Text = "шьфпуы";
		if (mainWindow.SelectedTab?.Apps.Count != 1 || mainWindow.SelectedTab.Apps[0] != images)
		{
			throw new InvalidOperationException("Keyboard-layout correction did not find Images.");
		}
		searchBox.Clear();
		if (mainWindow.SelectedTab != firstTab || !string.IsNullOrEmpty(beta.SearchSourceTab))
		{
			throw new InvalidOperationException("Clearing global search did not restore the original tab.");
		}
		for (int index = 0; index < 12; index++)
		{
			firstTab.Apps.Add(new AppItem { Name = index % 3 == 0 ? $"Long two-line application {index}" : $"App {index}", FilePath = $@"C:\Tests\App{index}.exe", IconTwoLines = true });
		}
		Border header = (Border)(typeof(MainWindow).GetField("HeaderBorder", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(mainWindow)
			?? throw new InvalidOperationException("Header was not created."));
		mainWindow.Width = 835;
		mainWindow.Height = 570;
		mainWindow.Show();
		mainWindow.UpdateLayout();
		Point headerPoint = header.TranslatePoint(new Point(0, 0), mainWindow);
		if (Math.Abs(headerPoint.Y) > 0.5 || header.ActualHeight < 39.5)
		{
			throw new InvalidOperationException($"Header is displaced or clipped: top={headerPoint.Y}, height={header.ActualHeight}.");
		}
		if (System.Windows.Media.VisualTreeHelper.GetParent(header) is FrameworkElement headerHost && headerHost.ActualHeight < 39.5)
		{
			throw new InvalidOperationException($"Header host still clips the toolbar: height={headerHost.ActualHeight}.");
		}
		MethodInfo gridMetrics = typeof(MainWindow).GetMethod("TryGetAdaptiveGridMetrics", BindingFlags.Instance | BindingFlags.NonPublic)
			?? throw new InvalidOperationException("Adaptive-grid metric calculation was not found.");
		object[] metricArguments = { 0d, 0d, 0d, 0d };
		if (gridMetrics.Invoke(mainWindow, metricArguments) is not true || (double)metricArguments[2] <= mainWindow.Settings.GridColumnWidth)
		{
			throw new InvalidOperationException("Adaptive-grid snapping does not include the real item margin.");
		}
		if ((double)metricArguments[1] <= 0 || (double)metricArguments[3] <= 0)
		{
			throw new InvalidOperationException("Vertical adaptive-grid snapping metrics are invalid.");
		}
		double stableVerticalChrome = (double)metricArguments[1];
		double stableCellHeight = (double)metricArguments[3];
		MethodInfo rowSnapMethod = typeof(MainWindow).GetMethod("GetAdaptiveGridRowSnapHeights", BindingFlags.Instance | BindingFlags.NonPublic)
			?? throw new InvalidOperationException("Adaptive row snap calculation was not found.");
		var stableRowTargets = ((System.Collections.IEnumerable)(rowSnapMethod.Invoke(mainWindow, null)
			?? throw new InvalidOperationException("Adaptive row snap calculation failed."))).Cast<double>().ToArray();
		if (stableRowTargets.Length < 2 || stableRowTargets.Zip(stableRowTargets.Skip(1), (first, second) => second > first).Any(valid => !valid))
		{
			throw new InvalidOperationException("Adaptive row snap points do not represent complete rendered rows.");
		}
		foreach (double diagnosticHeight in new[] { 155d, 275d, 390d })
		{
			mainWindow.Height = diagnosticHeight;
			mainWindow.UpdateLayout();
			object[] resizedMetrics = { 0d, 0d, 0d, 0d };
			if (gridMetrics.Invoke(mainWindow, resizedMetrics) is not true ||
				Math.Abs((double)resizedMetrics[1] - stableVerticalChrome) > 0.5 ||
				Math.Abs((double)resizedMetrics[3] - stableCellHeight) > 0.5)
			{
				throw new InvalidOperationException("Row snap points shift when the window clips the last row.");
			}
			var resizedRowTargets = ((System.Collections.IEnumerable)(rowSnapMethod.Invoke(mainWindow, null)
				?? throw new InvalidOperationException("Adaptive row snap calculation failed after resizing."))).Cast<double>().ToArray();
			if (!stableRowTargets.SequenceEqual(resizedRowTargets))
			{
				throw new InvalidOperationException("Rendered row boundaries shift when the last row is clipped.");
			}
		}
		mainWindow.Height = 570;
		mainWindow.UpdateLayout();
		MethodInfo setKeyboardFocusedApp = typeof(MainWindow).GetMethod("SetKeyboardFocusedApp", BindingFlags.Instance | BindingFlags.NonPublic)
			?? throw new InvalidOperationException("Keyboard app focus handler was not found.");
		setKeyboardFocusedApp.Invoke(mainWindow, new object[] { 0 });
		if (!firstTab.Apps.Where(app => !app.IsSeparator).First().IsKeyboardFocused)
		{
			throw new InvalidOperationException("Keyboard navigation did not highlight the focused application.");
		}
		setKeyboardFocusedApp.Invoke(mainWindow, new object[] { -1 });
		if (firstTab.Apps.Any(app => app.IsKeyboardFocused))
		{
			throw new InvalidOperationException("Clearing launch focus left an application highlighted.");
		}
		Grid overlay = header.Child as Grid ?? throw new InvalidOperationException("Adaptive header was not created.");
		Button settingsButton = overlay.Children.OfType<Button>()
			.FirstOrDefault(button => AutomationProperties.GetName(button) == "Settings")
			?? throw new InvalidOperationException("Settings button was not created.");
		Button lockButton = overlay.Children.OfType<Button>()
			.FirstOrDefault(button => AutomationProperties.GetName(button) == "LayoutLock")
			?? throw new InvalidOperationException("Layout-lock button was not created.");
		if (lockButton.Content is not UIElement || lockButton.Content is TextBlock)
		{
			throw new InvalidOperationException("Layout-lock button is not rendered as a WPF vector glyph.");
		}
		if (lockButton.ContextMenu?.Items.OfType<MenuItem>().Count(item => item.IsCheckable) != 4)
		{
			throw new InvalidOperationException("Layout-lock context menu does not expose four independent restrictions.");
		}
		mainWindow.Settings.LayoutLockEnabled = true;
		MethodInfo applyLayoutLock = typeof(MainWindow).GetMethod("ApplyLayoutLockState", BindingFlags.Instance | BindingFlags.NonPublic)
			?? throw new InvalidOperationException("Layout-lock state applicator was not found.");
		applyLayoutLock.Invoke(mainWindow, new object[] { false });
		if (mainWindow.ResizeMode != ResizeMode.NoResize)
		{
			throw new InvalidOperationException("Window resizing was not disabled by the layout lock.");
		}
		Button addTabButton = (Button)(mainWindow.FindName("AddTabButton") ?? throw new InvalidOperationException("Add-tab button was not found."));
		if (addTabButton.Visibility != Visibility.Collapsed || !mainWindow.IsCompactPositionLocked)
		{
			throw new InvalidOperationException("Structure or compact-position protection was not applied.");
		}
		MethodInfo completeTabMove = typeof(MainWindow).GetMethod("CompleteTabMove", BindingFlags.Instance | BindingFlags.NonPublic)
			?? throw new InvalidOperationException("Tab move guard was not found.");
		if (completeTabMove.Invoke(mainWindow, new object[] { firstTab, 2 }) is not false || mainWindow.Tabs[0] != firstTab)
		{
			throw new InvalidOperationException("Locked tab order could still be changed.");
		}
		if (args.Contains("--launch-calculator"))
		{
			CheckWindowsSearch(mainWindow, searchBox, firstTab, launchCalculator: true);
		}
		mainWindow.Settings.LayoutLockEnabled = false;
		applyLayoutLock.Invoke(mainWindow, new object[] { false });
		if (mainWindow.ResizeMode != ResizeMode.CanResizeWithGrip || addTabButton.Visibility != Visibility.Visible)
		{
			throw new InvalidOperationException("Unlocking did not restore window and structure editing.");
		}
		Button[] compactButtons = overlay.Children.OfType<Button>()
			.Where(button => AutomationProperties.GetName(button) == "CompactMode").ToArray();
		if (compactButtons.Length != 1)
		{
			throw new InvalidOperationException($"Expected one compact-mode button, found {compactButtons.Length}.");
		}
		string savedDirectory = (string)(typeof(MainWindow).GetField("savedDirectoryPath", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(mainWindow)
			?? throw new InvalidOperationException("Saved directory was not configured."));
		if (!string.Equals(Path.GetFileName(savedDirectory), "saved", StringComparison.OrdinalIgnoreCase) || !Directory.Exists(savedDirectory))
		{
			throw new InvalidOperationException("Working configuration is not stored in the visible saved directory.");
		}
		TabItemData notesTab = new() { Name = "Formatted note", TabType = TabType.Notes };
		mainWindow.Tabs.Add(notesTab);
		mainWindow.SelectedTab = notesTab;
		mainWindow.UpdateLayout();
		System.Windows.Controls.RichTextBox notesEditor = (System.Windows.Controls.RichTextBox)(mainWindow.FindName("NotesEditor")
			?? throw new InvalidOperationException("Formatted notes editor was not created."));
		if (notesEditor.CaretBrush == null || !notesEditor.Focusable)
		{
			throw new InvalidOperationException("Notes editor does not expose a visible text caret.");
		}
		notesEditor.AppendText("Formatted note");
		notesEditor.Selection.Select(notesEditor.Document.ContentStart, notesEditor.Document.ContentEnd);
		EditingCommands.ToggleBold.Execute(null, notesEditor);
		TextPointer savedStart = notesEditor.Selection.Start;
		TextPointer savedEnd = notesEditor.Selection.End;
		MethodInfo saveSelection = typeof(MainWindow).GetMethod("SaveCurrentNoteSelection", BindingFlags.Instance | BindingFlags.NonPublic)
			?? throw new InvalidOperationException("Notes selection preservation was not found.");
		saveSelection.Invoke(mainWindow, null);
		MethodInfo strike = typeof(MainWindow).GetMethod("NoteStrike_Click", BindingFlags.Instance | BindingFlags.NonPublic)
			?? throw new InvalidOperationException("Strike-through formatter was not found.");
		strike.Invoke(mainWindow, new object[] { notesEditor, new RoutedEventArgs() });
		if (notesEditor.Selection.Start.CompareTo(savedStart) != 0 || notesEditor.Selection.End.CompareTo(savedEnd) != 0)
		{
			throw new InvalidOperationException("Text selection was lost after formatting.");
		}
		notesEditor.AppendText(" ");
		mainWindow.UpdateLayout();
		if (string.IsNullOrWhiteSpace(notesTab.NoteDocument))
		{
			throw new InvalidOperationException("Formatted note document was not persisted.");
		}
		MethodInfo listFormatter = typeof(MainWindow).GetMethod("NoteListMenu_Click", BindingFlags.Instance | BindingFlags.NonPublic)
			?? throw new InvalidOperationException("List formatter was not found.");
		notesEditor.Document = new FlowDocument();
		notesEditor.Document.Blocks.Add(new Paragraph(new Run("First")));
		notesEditor.Document.Blocks.Add(new Paragraph(new Run("   ")));
		notesEditor.Document.Blocks.Add(new Paragraph(new Run("Second")));
		notesEditor.Selection.Select(notesEditor.Document.ContentStart, notesEditor.Document.ContentEnd);
		saveSelection.Invoke(mainWindow, null);
		listFormatter.Invoke(mainWindow, new object[] { new MenuItem { Tag = "Bullets" }, new RoutedEventArgs() });
		List[] createdLists = notesEditor.Document.Blocks.OfType<List>().ToArray();
		if (createdLists.Length == 0) throw new InvalidOperationException("Bulleted list was not created.");
		if (createdLists.Sum(list => list.ListItems.Count) != 2 || !notesEditor.Document.Blocks.OfType<Paragraph>().Any(p => string.IsNullOrWhiteSpace(new TextRange(p.ContentStart, p.ContentEnd).Text)))
		{
			throw new InvalidOperationException("Blank note lines were incorrectly absorbed by the list.");
		}
		notesEditor.Selection.Select(createdLists[0].ContentStart, createdLists[0].ContentEnd);
		saveSelection.Invoke(mainWindow, null);
		listFormatter.Invoke(mainWindow, new object[] { new MenuItem { Tag = "Numbering" }, new RoutedEventArgs() });
		List numberedList = notesEditor.Document.Blocks.OfType<List>().FirstOrDefault()
			?? throw new InvalidOperationException("Numbered list was not created from bullets.");
		if (numberedList.MarkerStyle != TextMarkerStyle.Decimal || numberedList.StartIndex != 1 || numberedList.ListItems.Count != 1)
		{
			throw new InvalidOperationException("Existing note list did not switch from bullets to numbering.");
		}
		notesEditor.Document = new FlowDocument();
		notesEditor.Document.Blocks.Add(new Paragraph(new Run("Task one")));
		notesEditor.Document.Blocks.Add(new Paragraph(new Run("Task two")));
		notesEditor.Selection.Select(notesEditor.Document.ContentStart, notesEditor.Document.ContentEnd);
		saveSelection.Invoke(mainWindow, null);
		listFormatter.Invoke(mainWindow, new object[] { new MenuItem { Tag = "Tasks" }, new RoutedEventArgs() });
		if (notesEditor.Document.Blocks.OfType<Paragraph>().SelectMany(p => p.Inlines).OfType<InlineUIContainer>().Count(container => container.Child is CheckBox) != 2)
		{
			throw new InvalidOperationException("Task list did not create an interactive checkbox.");
		}
		notesEditor.Selection.Select(notesEditor.Document.ContentStart, notesEditor.Document.ContentEnd);
		saveSelection.Invoke(mainWindow, null);
		listFormatter.Invoke(mainWindow, new object[] { new MenuItem { Tag = "Numbering" }, new RoutedEventArgs() });
		List convertedTasks = notesEditor.Document.Blocks.OfType<List>().SingleOrDefault()
			?? throw new InvalidOperationException("Task list did not convert to a numbered list.");
		if (convertedTasks.ListItems.Count != 2 || convertedTasks.MarkerStyle != TextMarkerStyle.Decimal || convertedTasks.ListItems.SelectMany(item => item.Blocks.OfType<Paragraph>()).SelectMany(p => p.Inlines).OfType<InlineUIContainer>().Any())
		{
			throw new InvalidOperationException("Task checkboxes were not cleanly converted to sequential numbering.");
		}
		if (convertedTasks.Margin.Left < 28 || convertedTasks.MarkerOffset > 16 || convertedTasks.FontSize < 17)
		{
			throw new InvalidOperationException("Note list markers are clipped or too small.");
		}
		MethodInfo clearFormatter = typeof(MainWindow).GetMethod("NoteClearFormatting_Click", BindingFlags.Instance | BindingFlags.NonPublic)
			?? throw new InvalidOperationException("Clear formatting handler was not found.");
		notesEditor.Selection.Select(notesEditor.Document.ContentStart, notesEditor.Document.ContentEnd);
		saveSelection.Invoke(mainWindow, null);
		clearFormatter.Invoke(mainWindow, new object[] { notesEditor, new RoutedEventArgs() });
		if (notesEditor.Document.Blocks.OfType<List>().Any() || notesEditor.Document.Blocks.OfType<Paragraph>().Count() != 2)
		{
			throw new InvalidOperationException("Clear formatting did not convert the list back to plain paragraphs.");
		}
		MethodInfo alignmentFormatter = typeof(MainWindow).GetMethod("NoteAlignment_Click", BindingFlags.Instance | BindingFlags.NonPublic)
			?? throw new InvalidOperationException("Note alignment handler was not found.");
		notesEditor.Selection.Select(notesEditor.Document.ContentStart, notesEditor.Document.ContentEnd);
		saveSelection.Invoke(mainWindow, null);
		alignmentFormatter.Invoke(mainWindow, new object[] { new Button { Tag = "Center" }, new RoutedEventArgs() });
		if (notesEditor.Document.Blocks.OfType<Paragraph>().Any(paragraph => paragraph.TextAlignment != TextAlignment.Center))
		{
			throw new InvalidOperationException("Center alignment was not applied to all selected paragraphs.");
		}
		Paragraph legacyLinkParagraph = new();
		legacyLinkParagraph.Inlines.Add(new Hyperlink(new Run("https://example.com")) { NavigateUri = new Uri("https://example.com") });
		notesEditor.Document = new FlowDocument(legacyLinkParagraph);
		MethodInfo normalizeNotes = typeof(MainWindow).GetMethod("ApplyNoteDocumentStandards", BindingFlags.Instance | BindingFlags.NonPublic)
			?? throw new InvalidOperationException("Note document normalizer was not found.");
		normalizeNotes.Invoke(mainWindow, null);
		if (legacyLinkParagraph.Inlines.OfType<Hyperlink>().Any() || !new TextRange(legacyLinkParagraph.ContentStart, legacyLinkParagraph.ContentEnd).Text.Contains("https://example.com"))
		{
			throw new InvalidOperationException("Legacy active hyperlink was not converted to plain text.");
		}
		mainWindow.SelectedTab = firstTab;
		if (overlay.Children.OfType<Button>().Any(button => Equals(button.Content, "‹") || Equals(button.Content, "›")))
		{
			throw new InvalidOperationException("Obsolete tab-scroll arrow buttons are still visible.");
		}
		if (!Equals(settingsButton.Content, "⚙"))
		{
			throw new InvalidOperationException("Settings button does not use the gear icon.");
		}
		settingsButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
		SettingsWindow settingsWindow = Application.Current.Windows.OfType<SettingsWindow>().FirstOrDefault()
			?? throw new InvalidOperationException("Settings button did not open the settings window.");
		CheckBox fullscreenCapsuleSetting = (CheckBox)(typeof(SettingsWindow).GetField("_hideCompactInFullscreen", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(settingsWindow)
			?? throw new InvalidOperationException("Fullscreen capsule setting was not created."));
		if (fullscreenCapsuleSetting.IsChecked != true)
		{
			throw new InvalidOperationException("Fullscreen capsule setting does not reflect its enabled default.");
		}
		MethodInfo minimizeClick = typeof(MainWindow).GetMethod("MinimizeBtn_Click", BindingFlags.Instance | BindingFlags.NonPublic)
			?? throw new InvalidOperationException("Compact-mode handler was not found.");
		MethodInfo windowHook = typeof(MainWindow).GetMethod("HwndHook", BindingFlags.Instance | BindingFlags.NonPublic)
			?? throw new InvalidOperationException("Main window message hook was not found.");
		object[] minimizeMessageArguments = { IntPtr.Zero, 0x0112, (nint)0xF020, IntPtr.Zero, false };
		windowHook.Invoke(mainWindow, minimizeMessageArguments);
		application.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(() => { }));
		if (minimizeMessageArguments[4] is not true ||
			typeof(MainWindow).GetField("compactWindow", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(mainWindow) != null ||
			!mainWindow.IsVisible)
		{
			throw new InvalidOperationException("A system minimize command unexpectedly entered compact mode.");
		}
		minimizeClick.Invoke(mainWindow, new object[]
		{
			mainWindow,
			new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
			{
				RoutedEvent = UIElement.MouseLeftButtonDownEvent,
				Source = mainWindow
			}
		});
		Window compactWindow = (Window)(typeof(MainWindow).GetField("compactWindow", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(mainWindow)
			?? throw new InvalidOperationException("Minimize button did not create the compact capsule."));
		if (!compactWindow.IsVisible || mainWindow.WindowState == WindowState.Minimized)
		{
			throw new InvalidOperationException("Minimize button did not switch to capsule mode.");
		}
		compactWindow.WindowState = WindowState.Minimized;
		application.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(() => { }));
		if (compactWindow.WindowState == WindowState.Minimized)
		{
			throw new InvalidOperationException("A direct shell minimize left the compact capsule hidden.");
		}
		MethodInfo setAutoHidden = typeof(CompactLauncherWindow).GetMethod("SetAutoHidden", BindingFlags.Instance | BindingFlags.NonPublic)
			?? throw new InvalidOperationException("Capsule fullscreen visibility state was not found.");
		setAutoHidden.Invoke(compactWindow, new object[] { true });
		if (compactWindow.IsHitTestVisible)
		{
			throw new InvalidOperationException("Auto-hidden capsule still intercepts pointer input.");
		}
		mainWindow.Settings.HideCompactInFullscreen = false;
		((CompactLauncherWindow)compactWindow).RefreshFullscreenBehavior();
		if (!compactWindow.IsHitTestVisible)
		{
			throw new InvalidOperationException("Disabling fullscreen hiding did not restore capsule input.");
		}
		mainWindow.Settings.HideCompactInFullscreen = true;
		FieldInfo dropInsertionIndex = typeof(MainWindow).GetField("_dropInsertionIndex", BindingFlags.Instance | BindingFlags.NonPublic)
			?? throw new InvalidOperationException("Drop insertion state was not found.");
		dropInsertionIndex.SetValue(mainWindow, 3);
		MethodInfo windowDrop = typeof(MainWindow).GetMethod("Window_Drop", BindingFlags.Instance | BindingFlags.NonPublic)
			?? throw new InvalidOperationException("External drop handler was not found.");
		try
		{
			windowDrop.Invoke(mainWindow, new object[] { mainWindow, null });
		}
		catch (TargetInvocationException)
		{
			// A synthetic null event exercises the cleanup path without adding a real file.
		}
		if ((int)(dropInsertionIndex.GetValue(mainWindow) ?? 0) != -1)
		{
			throw new InvalidOperationException("External drop left the insertion marker visible.");
		}
		string restoreRoot = Path.Combine(Path.GetTempPath(), "flowdeck-smoke-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(restoreRoot);
		string appsPath = Path.Combine(restoreRoot, "apps.json");
		string settingsPath = Path.Combine(restoreRoot, "settings.json");
		File.WriteAllText(appsPath, "[]");
		File.WriteAllText(settingsPath, "{}");
		RestorePointService restoreService = new(Path.Combine(restoreRoot, "Backups"), appsPath, settingsPath);
		for (int i = 0; i < 22; i++) restoreService.Create("smoke-" + i);
		if (restoreService.List().Count != 20) throw new InvalidOperationException("Restore-point retention is not limited to 20 points.");
		RestorePointInfo newest = restoreService.List()[0];
		File.WriteAllText(appsPath, "[{\"changed\":true}]");
		restoreService.Restore(newest, true, false);
		if (File.ReadAllText(appsPath) != "[]") throw new InvalidOperationException("Selective restore did not restore applications.");
		Directory.Delete(restoreRoot, true);
		string reliableRoot = Path.Combine(Path.GetTempPath(), "flowdeck-reliable-store-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(reliableRoot);
		string reliableSettingsPath = Path.Combine(reliableRoot, "launcher_settings.json");
		ReliableFileStore.WriteJson(reliableSettingsPath, new AppSettings { BackgroundOpacity = 0.73, WindowTop = 101, WindowLeft = 202, CompactTop = 303, CompactLeft = 404 });
		ReliableFileStore.WriteJson(reliableSettingsPath, new AppSettings { BackgroundOpacity = 0.58, WindowTop = 111, WindowLeft = 222, CompactTop = 333, CompactLeft = 444 });
		File.WriteAllText(reliableSettingsPath, "{ interrupted write");
		if (!ReliableFileStore.TryReadJson(reliableSettingsPath, static settings => settings.BackgroundOpacity > 0, out AppSettings? recoveredSettings, out bool recoveredFromBackup) ||
			!recoveredFromBackup || recoveredSettings == null || Math.Abs(recoveredSettings.BackgroundOpacity - 0.73) > 0.001)
		{
			throw new InvalidOperationException("Settings were not recovered from the last valid backup after a truncated write.");
		}
		_ = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(reliableSettingsPath))
			?? throw new InvalidOperationException("Recovered settings were not written back as valid JSON.");
		if (!File.Exists(reliableSettingsPath + ".corrupt")) throw new InvalidOperationException("Corrupt settings were not preserved for diagnostics.");
		Directory.Delete(reliableRoot, true);
		DispatcherTimer timer = new DispatcherTimer
		{
			Interval = TimeSpan.FromSeconds(2)
		};
		timer.Tick += delegate
		{
			timer.Stop();
			settingsWindow.Close();
			mainWindow.Close();
			application.Shutdown();
		};
		timer.Start();
		application.Run();
		Console.WriteLine("SEARCH_LAYOUT_HEADER_DROP_BACKUP_SETTINGS_SMOKE_PASS");
	}
	private static void CheckWindowsSearch(MainWindow mainWindow, TextBox searchBox, TabItemData homeTab, bool launchCalculator)
	{
		const BindingFlags privateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
		FieldInfo refreshing = typeof(MainWindow).GetField("_windowsAppsRefreshing", privateInstance)!;
		DispatcherFrame frame = new();
		DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(25) };
		DateTime deadline = DateTime.UtcNow.AddSeconds(8);
		timer.Tick += (_, _) => frame.Continue = (bool)refreshing.GetValue(mainWindow)! && DateTime.UtcNow < deadline;
		timer.Start();
		Dispatcher.PushFrame(frame);
		timer.Stop();

		IReadOnlyList<AppItem> catalog = (IReadOnlyList<AppItem>)typeof(MainWindow).GetField("_windowsApps", privateInstance)!.GetValue(mainWindow)!;
		PropertyInfo appId = typeof(AppItem).GetProperty("WindowsAppId", privateInstance)!;
		AppItem calculator = catalog.FirstOrDefault(app => (appId.GetValue(app) as string)?.StartsWith("Microsoft.WindowsCalculator_", StringComparison.OrdinalIgnoreCase) == true);
		AppItem installedApp = calculator ?? catalog.FirstOrDefault()
			?? throw new InvalidOperationException("No Windows apps were loaded into the search catalog.");
		int homeCount = homeTab.Apps.Count;
		int tabCount = mainWindow.Tabs.Count;
		searchBox.Text = installedApp.Name;
		mainWindow.UpdateLayout();
		mainWindow.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
		if (mainWindow.SelectedTab?.Apps.Contains(installedApp) != true || installedApp.SearchSourceTab != "Windows")
		{
			throw new InvalidOperationException("An installed Windows app did not appear in the results.");
		}
		if (installedApp.IconSource == null)
		{
			throw new InvalidOperationException("The Windows search result did not load an icon.");
		}
		if (launchCalculator)
		{
			if (installedApp != calculator || mainWindow.SelectedTab.Apps[0] != calculator)
			{
				throw new InvalidOperationException("Calculator was not the focused result.");
			}
			KeyEventArgs enter = new(Keyboard.PrimaryDevice, PresentationSource.FromVisual(searchBox), Environment.TickCount, Key.Enter)
			{
				RoutedEvent = Keyboard.PreviewKeyDownEvent
			};
			searchBox.RaiseEvent(enter);
			if (!enter.Handled)
			{
				throw new InvalidOperationException("Enter did not trigger the search result.");
			}
		}
		searchBox.Clear();
		if (mainWindow.SelectedTab != homeTab || mainWindow.Tabs.Count != tabCount || homeTab.Apps.Count != homeCount || homeTab.Apps.Contains(installedApp))
		{
			throw new InvalidOperationException("A Windows search result was added to the saved tabs.");
		}
	}
}
