using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using WindowsBuddy.BuddyCapsule.Animation;
using WindowsBuddy.BuddyCapsule.Theme;

namespace WindowsBuddy.BuddyCapsule.UI;

public class BuddyThemeCard : Border
{
	private readonly SolidColorBrush _fill = new SolidColorBrush(BuddyTheme.ColorOf(BuddyTheme.CardFill));

	private bool _pressed;

	public event EventHandler Click;

	public BuddyThemeCard()
	{
		BuddyTheme.Crisp(this);
		RenderOptions.SetClearTypeHint(this, ClearTypeHint.Enabled);
		Background = _fill;
		BorderBrush = ThemeTokens.CardBorder;
		BorderThickness = new Thickness(1.0);
		CornerRadius = new CornerRadius(16.0);
		Padding = new Thickness(13.0, 13.0, 13.0, 11.0);
		ThemeTokens.Subscribe(this, (BuddyThemeCard c) =>
		{
			c.SetHover();
		});
		ThemeTokens.Card(this);
		BuddyTheme.Pressable(this);
		Cursor = Cursors.Hand;
		Focusable = true;
		FocusVisualStyle = null;
		KeyboardNavigation.SetIsTabStop(this, isTabStop: true);
		MouseEnter += (object s, MouseEventArgs e) =>
		{
			SetHover();
		};
		MouseLeave += (object s, MouseEventArgs e) =>
		{
			_pressed = false;
			SetHover();
		};
		GotKeyboardFocus += (object s, KeyboardFocusChangedEventArgs e) =>
		{
			SetHover();
		};
		LostKeyboardFocus += (object s, KeyboardFocusChangedEventArgs e) =>
		{
			SetHover();
		};
		MouseLeftButtonDown += (object s, MouseButtonEventArgs e) =>
		{
			_pressed = true;
		};
		MouseLeftButtonUp += (object s, MouseButtonEventArgs e) =>
		{
			if (_pressed)
			{
				_pressed = false;
				RaiseClick();
			}
		};
		KeyDown += (object s, KeyEventArgs e) =>
		{
			if (e.Key == Key.Return || e.Key == Key.Space)
			{
				e.Handled = true;
				RaiseClick();
			}
		};
	}

	private void SetHover()
	{
		Color color = BuddyTheme.ColorOf((IsMouseOver || IsKeyboardFocused) ? BuddyTheme.CardFillHover : BuddyTheme.CardFill);
		if (!CapsuleMotion.AnimationsEnabled)
		{
			_fill.BeginAnimation(SolidColorBrush.ColorProperty, null);
			_fill.Color = color;
		}
		else
		{
			_fill.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(color, BuddyTheme.Hover));
		}
	}

	private void RaiseClick()
	{
		Click?.Invoke(this, EventArgs.Empty);
	}
}
