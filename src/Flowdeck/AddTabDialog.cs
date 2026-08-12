using System;
using System.Windows;
using System.Windows.Controls;

namespace Flowdeck;

public partial class AddTabDialog : Window
{

	public string InputValue { get; private set; } = string.Empty;

	public TabType SelectedTabType
	{
		get
		{
			if (TabTypeComboBox.SelectedIndex != 1)
			{
				return TabType.Shortcuts;
			}
			return TabType.Notes;
		}
	}

	public AddTabDialog()
	{
		InitializeComponent();
		Title = LocManager.CurrentLanguage == "ru" ? "Новая вкладка" : "New tab";
		TabTypeComboBox.Items.Clear();
		TabTypeComboBox.Items.Add(LocManager.CurrentLanguage == "ru" ? "Ярлыки" : "Shortcuts");
		TabTypeComboBox.Items.Add(LocManager.CurrentLanguage == "ru" ? "Заметки" : "Notes");
		TabTypeComboBox.SelectedIndex = 0;
		InputTextBox.Loaded += delegate
		{
			InputTextBox.Focus();
		};
	}

	private void OkButton_Click(object sender, RoutedEventArgs e)
	{
		InputValue = InputTextBox.Text;
		base.DialogResult = true;
		Close();
	}

	private void CancelButton_Click(object sender, RoutedEventArgs e)
	{
		base.DialogResult = false;
		Close();
	}

}
