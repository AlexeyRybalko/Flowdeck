using System;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Flowdeck;

internal sealed class DropInsertionAdorner : Adorner
{
	private static readonly Brush AccentBrush = new SolidColorBrush(Color.FromRgb(112, 119, 128));
	private readonly Rect _lineBounds;
	private readonly bool _horizontalLine;

	public DropInsertionAdorner(UIElement adornedElement, Rect lineBounds, bool horizontalLine)
		: base(adornedElement)
	{
		_lineBounds = lineBounds;
		_horizontalLine = horizontalLine;
		IsHitTestVisible = false;
		BeginAnimation(OpacityProperty, new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(100))
		{
			EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
		});
	}

	protected override void OnRender(DrawingContext drawingContext)
	{
		if (_lineBounds.Width <= 0 || _lineBounds.Height <= 0)
		{
			return;
		}

		drawingContext.DrawRoundedRectangle(AccentBrush, null, _lineBounds, 1.5, 1.5);
		Point marker = _horizontalLine
			? new Point(_lineBounds.Left, _lineBounds.Top + _lineBounds.Height / 2.0)
			: new Point(_lineBounds.Left + _lineBounds.Width / 2.0, _lineBounds.Top);
		drawingContext.DrawEllipse(AccentBrush, null, marker, 3.0, 3.0);
	}
}

internal sealed class TabHoverAdorner : Adorner
{
	private static readonly Brush FillBrush = new SolidColorBrush(Color.FromArgb(42, 112, 119, 128));
	private static readonly Pen BorderPen = new Pen(new SolidColorBrush(Color.FromArgb(185, 112, 119, 128)), 1.0);

	public TabHoverAdorner(UIElement adornedElement)
		: base(adornedElement)
	{
		IsHitTestVisible = false;
		BeginAnimation(OpacityProperty, new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(120))
		{
			EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
		});
	}

	protected override void OnRender(DrawingContext drawingContext)
	{
		Rect bounds = new Rect(new Point(0, 0), AdornedElement.RenderSize);
		if (bounds.Width > 2 && bounds.Height > 2)
		{
			bounds.Inflate(-1, -1);
			drawingContext.DrawRoundedRectangle(FillBrush, BorderPen, bounds, 5, 5);
		}
	}
}
