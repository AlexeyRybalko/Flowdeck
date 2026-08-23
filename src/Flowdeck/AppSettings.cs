using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Media;

namespace Flowdeck;

public class AppSettings
{
	public string Language { get; set; } = "en";

	public double IconSize { get; set; } = 64.0;

	public int HoverScale { get; set; } = 5;

	public double IconSpacing { get; set; } = 10.0;

	public double GridColumnWidth { get; set; } = 90.0;

	public double ListColumnWidth { get; set; } = 175.0;

	public int MaxLabelLength { get; set; } = 9;

	public int MaxLabelLengthList { get; set; } = 15;

	public bool IsAlwaysOnTop { get; set; } = true;

	public bool RunAtStartup { get; set; } = true;

	public bool StartMinimized { get; set; }

	public bool HideCompactInFullscreen { get; set; } = true;

	public bool ShowLabels { get; set; } = true;

	public bool IconTwoLines { get; set; } = true;

	public bool ListTwoLines { get; set; }

	public bool RunAsAdmin { get; set; }

	public string BackgroundColorHex { get; set; } = "#222222";

	public double BackgroundOpacity { get; set; } = 1.0;

	public string LabelColorHex { get; set; } = "#FFFFFF";

	public string SeparatorColorHex { get; set; } = "#FFFFFF";

	public uint HotkeyModifier { get; set; } = 6u;

	public uint HotkeyKey { get; set; } = 32u;

	public List<string> SymlinkHistory { get; set; } = new List<string>();

	public double WindowTop { get; set; } = double.NaN;

	public double WindowLeft { get; set; } = double.NaN;

	public double WindowWidth { get; set; } = 400.0;

	public double WindowHeight { get; set; } = 450.0;

	public double CompactTop { get; set; } = double.NaN;

	public double CompactLeft { get; set; } = double.NaN;

	public bool SnapToEdges { get; set; } = true;

	public double SnapDistance { get; set; } = 18.0;

	public bool AdaptiveGridSnap { get; set; } = true;

	public bool LayoutLockEnabled { get; set; }

	public bool LockWindowSize { get; set; } = true;

	public bool LockWindowPosition { get; set; } = true;

	public bool LockItemOrder { get; set; } = true;

	public bool LockStructure { get; set; } = true;

	[JsonIgnore]
	public double HoverScaleRaw => 1.0 + (double)HoverScale / 100.0;

	[JsonIgnore]
	public double SafeRowGap
	{
		get
		{
			double labelHeight = ShowLabels ? (IconTwoLines ? 32.0 : 18.0) : 0.0;
			double upwardHoverOverflow = (IconSize + labelHeight) * Math.Max(0, HoverScale) / 100.0 * 0.72;
			return Math.Max(6.0, Math.Ceiling(upwardHoverOverflow - Math.Max(0, IconSpacing) + 2.0));
		}
	}

	[JsonIgnore]
	public Thickness IconMargin => new Thickness(IconSpacing / 2.0, IconSpacing / 2.0 + SafeRowGap, IconSpacing / 2.0, IconSpacing / 2.0);

	[JsonIgnore]
	public Thickness ListMargin => new Thickness(2.0, 3.0, 2.0, 3.0);

	[JsonIgnore]
	public Brush BackgroundBrush
	{
		get
		{
			try
			{
				Color color = (Color)ColorConverter.ConvertFromString(BackgroundColorHex);
				color.A = (byte)(BackgroundOpacity * 255.0);
				return new SolidColorBrush(color);
			}
			catch
			{
				return new SolidColorBrush(Color.FromArgb(byte.MaxValue, 34, 34, 34));
			}
		}
	}

	[JsonIgnore]
	public Brush LabelBrush
	{
		get
		{
			try
			{
				return new SolidColorBrush((Color)ColorConverter.ConvertFromString(LabelColorHex));
			}
			catch
			{
				return Brushes.White;
			}
		}
	}

	[JsonIgnore]
	public Brush SeparatorBrush
	{
		get
		{
			try
			{
				return new SolidColorBrush((Color)ColorConverter.ConvertFromString(SeparatorColorHex));
			}
			catch
			{
				return new SolidColorBrush(Color.FromRgb(byte.MaxValue, byte.MaxValue, byte.MaxValue));
			}
		}
	}
}
