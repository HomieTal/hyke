using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace WindowsBuddy.UI.Settings;

internal abstract class SettingsColorSurface : Border
{
	private ScaleTransform _indicatorMotion;

	private bool _pressed;

	protected SettingsColorSurface()
	{
		MinHeight = 32.0;
		MouseEventHandler value = (object s, MouseEventArgs e) =>
		{
			RefreshIndicator();
		};
		MouseEnter += value;
		MouseLeave += (object s, MouseEventArgs e) =>
		{
			RefreshIndicator();
		};
		PreviewMouseLeftButtonDown += (object s, MouseButtonEventArgs e) =>
		{
			_pressed = IsEnabled;
			RefreshIndicator();
		};
		PreviewMouseLeftButtonUp += (object s, MouseButtonEventArgs e) =>
		{
			_pressed = false;
			RefreshIndicator();
		};
		LostMouseCapture += (object s, MouseEventArgs e) =>
		{
			_pressed = false;
			RefreshIndicator();
		};
		PreviewKeyDown += (object s, KeyEventArgs e) =>
		{
			if (e.Key == Key.Left || e.Key == Key.Right || e.Key == Key.Up || e.Key == Key.Down)
			{
				_pressed = IsEnabled;
				RefreshIndicator();
			}
		};
		PreviewKeyUp += (object s, KeyEventArgs e) =>
		{
			_pressed = false;
			RefreshIndicator();
		};
		LostKeyboardFocus += (object s, KeyboardFocusChangedEventArgs e) =>
		{
			_pressed = false;
			RefreshIndicator();
		};
		IsEnabledChanged += (object s, DependencyPropertyChangedEventArgs e) =>
		{
			if (!IsEnabled)
			{
				_pressed = false;
				ReleaseMouseCapture();
			}
			RefreshIndicator();
		};
		IsVisibleChanged += (object s, DependencyPropertyChangedEventArgs e) =>
		{
			if (!IsVisible)
			{
				_pressed = false;
				ReleaseMouseCapture();
				SMotion.Finish(_indicatorMotion);
			}
		};
		Unloaded += (object s, RoutedEventArgs e) =>
		{
			_pressed = false;
			ReleaseMouseCapture();
			SMotion.Finish(_indicatorMotion);
		};
	}

	internal void BindIndicator(FrameworkElement indicator)
	{
		_indicatorMotion = SMotion.AddScale(indicator);
		RefreshIndicator();
	}

	private void RefreshIndicator()
	{
		Opacity = (IsEnabled ? 1.0 : 0.4);
		if (_indicatorMotion != null)
		{
			ScaleTransform indicatorMotion = _indicatorMotion;
			double value;
			if (IsEnabled)
			{
				if (_pressed)
				{
					value = 1.16;
				}
				else
				{
					value = (IsMouseOver ? 1.08 : 1.0);
				}
			}
			else
			{
				value = 1.0;
			}
			SMotion.Scale(indicatorMotion, value, IsVisible && IsEnabled);
		}
	}
}
