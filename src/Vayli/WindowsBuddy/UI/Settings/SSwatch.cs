using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WindowsBuddy.BuddyCapsule.Theme;

namespace WindowsBuddy.UI.Settings;

internal sealed class SSwatch : SClickable
{
	private readonly Border _dot;

	internal SSwatch(string name, Brush color)
		: base(8.0, name)
	{
		Width = (Height = 32.0);
		Margin = new Thickness(0.0, 0.0, 4.0, 4.0);
		_dot = new Border
		{
			Width = 16.0,
			Height = 16.0,
			CornerRadius = new CornerRadius(8.0),
			Background = color,
			BorderThickness = new Thickness(2.0),
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		};
		Child = _dot;
		VisualRole = SVisualRole.Swatch;
	}

	protected override void OnVisual()
	{
		base.OnVisual();
		if (_dot != null)
		{
			Border dot = _dot;
			Brush borderBrush;
			if (IsSelected)
			{
				borderBrush = SettingsTheme.SelectedOutline;
			}
			else if (IsEnabled && IsKeyboardFocusWithin)
			{
				borderBrush = SettingsTheme.FocusRing;
			}
			else
			{
				borderBrush = ((IsEnabled && IsMouseOver) ? ThemeTokens.BorderStrong : SettingsTheme.ControlBorder);
			}
			dot.BorderBrush = borderBrush;
		}
	}
}
