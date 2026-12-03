using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using WindowsBuddy.BuddyCapsule.Theme;
using WindowsBuddy.BuddyCapsule.UI;

namespace WindowsBuddy.Tools.Calendar;

internal sealed class Toggle : Border
{
	private readonly Ellipse _knob;

	private readonly TranslateTransform _x = new TranslateTransform();

	private readonly Action<bool> _changed;

	private bool _on;

	public bool IsOn
	{
		get
		{
			return _on;
		}
		set
		{
			if (_on != value)
			{
				_on = value;
				Paint(this);
				double num = (value ? 14 : 0);
				if (CalendarTool.CapsuleMotionOn && IsLoaded)
				{
					_x.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(num, TimeSpan.FromMilliseconds(140.0))
					{
						EasingFunction = BuddyTheme.EaseOut
					});
				}
				else
				{
					_x.BeginAnimation(TranslateTransform.XProperty, null);
					_x.X = num;
				}
			}
		}
	}

	public Toggle(bool on, Action<bool> changed)
	{
		_changed = changed;
		Width = 34.0;
		Height = 20.0;
		CornerRadius = new CornerRadius(10.0);
		Cursor = Cursors.Hand;
		Focusable = true;
		FocusVisualStyle = null;
		_knob = new Ellipse
		{
			Width = 16.0,
			Height = 16.0,
			HorizontalAlignment = HorizontalAlignment.Left,
			Margin = new Thickness(2.0, 0.0, 0.0, 0.0),
			RenderTransform = _x
		};
		Child = _knob;
		CalendarTool.AttachClick(this, Flip, null);
		KeyEventHandler value = (object s, KeyEventArgs e) =>
		{
			if (e.Key == Key.Space || e.Key == Key.Return)
			{
				e.Handled = true;
				Flip();
			}
		};
		KeyDown += value;
		GotKeyboardFocus += (object s, KeyboardFocusChangedEventArgs e) =>
		{
			Opacity = 0.85;
		};
		LostKeyboardFocus += (object s, KeyboardFocusChangedEventArgs e) =>
		{
			Opacity = 1.0;
		};
		_on = !on;
		IsOn = on;
		ThemeTokens.Subscribe(this, Paint);
	}

	private static void Paint(Toggle t)
	{
		t.Background = (t._on ? ThemeTokens.Accent : BuddyTint.Ink(38));
		Ellipse knob = t._knob;
		SolidColorBrush fill;
		if (t._on)
		{
			fill = ThemeTokens.AccentFg;
		}
		else
		{
			fill = (ThemeTokens.IsLight ? ThemeTokens.Surface : ThemeTokens.Text2);
		}
		knob.Fill = fill;
	}

	private void Flip()
	{
		IsOn = !_on;
		if (_changed != null)
		{
			_changed(_on);
		}
	}
}
