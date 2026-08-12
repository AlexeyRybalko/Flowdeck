using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Flowdeck;

public sealed class LaunchOptionsDialog : Window
{
	private readonly TextBox _arguments;
	private readonly TextBox _workingDirectory;
	private readonly CheckBox _runAsAdmin;
	private readonly CheckBox _launchMinimized;
	private readonly ComboBox _clickMode;

	public LaunchOptionsDialog(AppItem app)
	{
		Title = LocManager.GetString("LaunchOptions_Title");
		Width = 520;
		Height = 430;
		MinWidth = 460;
		MinHeight = 390;
		WindowStartupLocation = WindowStartupLocation.CenterOwner;
		ResizeMode = ResizeMode.NoResize;
		Background = new SolidColorBrush(Color.FromRgb(31, 34, 39));
		Foreground = Brushes.White;
		FontFamily = new FontFamily("Segoe UI");

		Grid root = new Grid { Margin = new Thickness(24) };
		root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
		root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

		StackPanel heading = new StackPanel { Margin = new Thickness(0, 0, 0, 18) };
		heading.Children.Add(new TextBlock
		{
			Text = LocManager.GetString("LaunchOptions_Title"),
			FontSize = 22,
			FontWeight = FontWeights.SemiBold
		});
		heading.Children.Add(new TextBlock
		{
			Text = app.Name,
			FontSize = 13,
			Foreground = new SolidColorBrush(Color.FromRgb(175, 182, 194)),
			Margin = new Thickness(0, 4, 0, 0)
		});
		root.Children.Add(heading);

		StackPanel fields = new StackPanel();
		Grid.SetRow(fields, 1);
		root.Children.Add(fields);
		_arguments = AddTextField(fields, LocManager.GetString("LaunchOptions_Arguments"), app.Arguments);
		_workingDirectory = AddTextField(fields, LocManager.GetString("LaunchOptions_WorkingDirectory"), app.WorkingDirectory);
		_runAsAdmin = AddCheck(fields, LocManager.GetString("LaunchOptions_RunAsAdmin"), app.RunAsAdministrator);
		_launchMinimized = AddCheck(fields, LocManager.GetString("LaunchOptions_Minimized"), app.LaunchMinimized);
		fields.Children.Add(new TextBlock
		{
			Text = LocManager.GetString("LaunchOptions_ClickMode"),
			FontSize = 12,
			Foreground = new SolidColorBrush(Color.FromRgb(184, 190, 202)),
			Margin = new Thickness(0, 12, 0, 6)
		});
		_clickMode = new ComboBox
		{
			Height = 34,
			ItemsSource = new[]
			{
				LocManager.GetString("LaunchOptions_SingleClick"),
				LocManager.GetString("LaunchOptions_DoubleClick")
			},
			SelectedIndex = app.ClickMode == AppLaunchClickMode.Double ? 1 : 0
		};
		fields.Children.Add(_clickMode);

		bool supportsProcessOptions = !app.IsLink && File.Exists(Environment.ExpandEnvironmentVariables(app.FilePath));
		_arguments.IsEnabled = supportsProcessOptions;
		_workingDirectory.IsEnabled = supportsProcessOptions;
		_runAsAdmin.IsEnabled = supportsProcessOptions;
		_launchMinimized.IsEnabled = supportsProcessOptions;

		StackPanel buttons = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Right,
			Margin = new Thickness(0, 18, 0, 0)
		};
		Grid.SetRow(buttons, 2);
		Button cancel = CreateButton(LocManager.GetString("Common_Cancel"), false);
		cancel.Click += (_, _) => Close();
		Button save = CreateButton(LocManager.GetString("Common_Save"), true);
		save.Click += (_, _) =>
		{
			app.Arguments = _arguments.Text.Trim();
			app.WorkingDirectory = _workingDirectory.Text.Trim();
			app.RunAsAdministrator = _runAsAdmin.IsChecked == true;
			app.LaunchMinimized = _launchMinimized.IsChecked == true;
			app.ClickMode = _clickMode.SelectedIndex == 1 ? AppLaunchClickMode.Double : AppLaunchClickMode.Single;
			DialogResult = true;
		};
		buttons.Children.Add(cancel);
		buttons.Children.Add(save);
		root.Children.Add(buttons);
		Content = root;
	}

	private static TextBox AddTextField(Panel parent, string label, string value)
	{
		parent.Children.Add(new TextBlock
		{
			Text = label,
			FontSize = 12,
			Foreground = new SolidColorBrush(Color.FromRgb(184, 190, 202)),
			Margin = new Thickness(0, 0, 0, 6)
		});
		TextBox box = new TextBox
		{
			Text = value ?? string.Empty,
			Height = 34,
			Padding = new Thickness(9, 5, 9, 5),
			Margin = new Thickness(0, 0, 0, 12)
		};
		parent.Children.Add(box);
		return box;
	}

	private static CheckBox AddCheck(Panel parent, string text, bool value)
	{
		CheckBox check = new CheckBox
		{
			Content = text,
			IsChecked = value,
			Foreground = Brushes.White,
			Margin = new Thickness(0, 5, 0, 5)
		};
		parent.Children.Add(check);
		return check;
	}

	private static Button CreateButton(string text, bool primary)
	{
		return new Button
		{
			Content = text,
			MinWidth = 92,
			Height = 34,
			Margin = new Thickness(8, 0, 0, 0),
			Padding = new Thickness(14, 4, 14, 4),
			Background = new SolidColorBrush(primary ? Color.FromRgb(68, 78, 94) : Color.FromRgb(45, 49, 57)),
			Foreground = Brushes.White,
			BorderBrush = new SolidColorBrush(Color.FromRgb(83, 89, 100))
		};
	}
}
