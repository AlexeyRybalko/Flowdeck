using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace Flowdeck;

public partial class InputDialog : Window
{

	public string InputValue { get; private set; } = string.Empty;

	public InputDialog(string title, string message, string defaultValue = "", List<string>? history = null)
	{
		InitializeComponent();
		base.Title = title;
		MessageText.Text = message;
		if (history != null)
		{
			foreach (string item in history)
			{
				InputComboBox.Items.Add(item);
			}
		}
		InputComboBox.Text = defaultValue;
		InputComboBox.Loaded += delegate
		{
			if (InputComboBox.Template.FindName("PART_EditableTextBox", InputComboBox) is TextBox textBox)
			{
				textBox.SelectAll();
				textBox.Focus();
			}
			else
			{
				InputComboBox.Focus();
			}
		};
	}

	private void OkButton_Click(object sender, RoutedEventArgs e)
	{
		InputValue = InputComboBox.Text;
		base.DialogResult = true;
		Close();
	}

	private void CancelButton_Click(object sender, RoutedEventArgs e)
	{
		base.DialogResult = false;
		Close();
	}

}
