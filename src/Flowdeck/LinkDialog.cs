using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Flowdeck;

public class LinkDialog : Window
{
	private TextBox nameBox;

	private TextBox urlBox;

	public string LinkName { get; private set; } = string.Empty;

	public string LinkUrl { get; private set; } = string.Empty;

	public LinkDialog(string defaultName = "", string defaultUrl = "")
	{
		base.Title = LocManager.CurrentLanguage == "ru" ? "Ссылка" : "Link";
		base.Width = 350.0;
		base.Height = 220.0;
		base.WindowStartupLocation = WindowStartupLocation.CenterScreen;
		base.ResizeMode = ResizeMode.NoResize;
		base.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FF222222"));
		base.Foreground = Brushes.White;
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(15.0)
		};
		stackPanel.Children.Add(new TextBlock
		{
			Text = LocManager.CurrentLanguage == "ru" ? "Название:" : "Name:",
			Foreground = Brushes.White,
			Margin = new Thickness(0.0, 0.0, 0.0, 5.0)
		});
		nameBox = new TextBox
		{
			Text = defaultName,
			Padding = new Thickness(5.0),
			Margin = new Thickness(0.0, 0.0, 0.0, 15.0)
		};
		stackPanel.Children.Add(nameBox);
		stackPanel.Children.Add(new TextBlock
		{
			Text = LocManager.CurrentLanguage == "ru" ? "Интернет-адрес (URL):" : "Internet address (URL):",
			Foreground = Brushes.White,
			Margin = new Thickness(0.0, 0.0, 0.0, 5.0)
		});
		urlBox = new TextBox
		{
			Text = defaultUrl,
			Padding = new Thickness(5.0),
			Margin = new Thickness(0.0, 0.0, 0.0, 15.0)
		};
		stackPanel.Children.Add(urlBox);
		Button button = new Button
		{
			Content = "OK",
			Width = 80.0,
			Height = 30.0,
			HorizontalAlignment = HorizontalAlignment.Right,
			Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FF444444")),
			Foreground = Brushes.White,
			Cursor = Cursors.Hand
		};
		button.Click += delegate
		{
			LinkName = nameBox.Text;
			LinkUrl = urlBox.Text;
			base.DialogResult = true;
		};
		stackPanel.Children.Add(button);
		base.Content = stackPanel;
	}
}
