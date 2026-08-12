using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

namespace Flowdeck;

public static class RichTextBoxHelper
{
	private static readonly HashSet<RichTextBox> Updating = new();

	public static readonly DependencyProperty DocumentTextProperty = DependencyProperty.RegisterAttached("DocumentText", typeof(string), typeof(RichTextBoxHelper), new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnDocumentTextChanged));
	public static readonly DependencyProperty DocumentDataProperty = DependencyProperty.RegisterAttached("DocumentData", typeof(string), typeof(RichTextBoxHelper), new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnDocumentDataChanged));

	public static string GetDocumentText(DependencyObject obj)
	{
		return (string)obj.GetValue(DocumentTextProperty);
	}

	public static void SetDocumentText(DependencyObject obj, string value)
	{
		obj.SetValue(DocumentTextProperty, value);
	}

	public static string GetDocumentData(DependencyObject obj) => (string)obj.GetValue(DocumentDataProperty);

	public static void SetDocumentData(DependencyObject obj, string value) => obj.SetValue(DocumentDataProperty, value);

	private static void OnDocumentTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
	{
		if (d is RichTextBox richTextBox)
		{
			Attach(richTextBox);
			if (Updating.Contains(richTextBox) || !string.IsNullOrEmpty(GetDocumentData(richTextBox))) return;
			Updating.Add(richTextBox);
			try
			{
				string text = ((string)e.NewValue) ?? string.Empty;
				if (GetPlainText(richTextBox) != text)
				{
					richTextBox.Document.Blocks.Clear();
					richTextBox.Document.Blocks.Add(new Paragraph(new Run(text)));
				}
			}
			finally { Updating.Remove(richTextBox); }
		}
	}

	private static void OnDocumentDataChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
	{
		if (d is not RichTextBox richTextBox || Updating.Contains(richTextBox)) return;
		Attach(richTextBox);
		Updating.Add(richTextBox);
		try
		{
			string data = e.NewValue as string ?? string.Empty;
			if (string.IsNullOrEmpty(data))
			{
				string text = GetDocumentText(richTextBox) ?? string.Empty;
				richTextBox.Document.Blocks.Clear();
				richTextBox.Document.Blocks.Add(new Paragraph(new Run(text)));
			}
			else
			{
				byte[] bytes = Convert.FromBase64String(data);
				using MemoryStream stream = new(bytes);
				new TextRange(richTextBox.Document.ContentStart, richTextBox.Document.ContentEnd).Load(stream, DataFormats.XamlPackage);
			}
		}
		catch
		{
			richTextBox.Document.Blocks.Clear();
			richTextBox.Document.Blocks.Add(new Paragraph(new Run(GetDocumentText(richTextBox) ?? string.Empty)));
		}
		finally { Updating.Remove(richTextBox); }
	}

	private static void Attach(RichTextBox richTextBox)
	{
		richTextBox.TextChanged -= Rtb_TextChanged;
		richTextBox.TextChanged += Rtb_TextChanged;
	}

	private static void Rtb_TextChanged(object sender, TextChangedEventArgs e)
	{
		if (sender is RichTextBox richTextBox && !Updating.Contains(richTextBox))
		{
			Capture(richTextBox);
		}
	}

	public static void Capture(RichTextBox richTextBox)
	{
		if (Updating.Contains(richTextBox)) return;
		Updating.Add(richTextBox);
		try
		{
			SetDocumentText(richTextBox, GetPlainText(richTextBox));
			using MemoryStream stream = new();
			new TextRange(richTextBox.Document.ContentStart, richTextBox.Document.ContentEnd).Save(stream, DataFormats.XamlPackage);
			SetDocumentData(richTextBox, Convert.ToBase64String(stream.ToArray()));
		}
		finally { Updating.Remove(richTextBox); }
	}

	private static string GetPlainText(RichTextBox richTextBox) => new TextRange(richTextBox.Document.ContentStart, richTextBox.Document.ContentEnd).Text.TrimEnd('\r', '\n');
}
