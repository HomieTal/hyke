using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using WindowsBuddy.BuddyCapsule.Animation;

namespace WindowsBuddy.BuddyCapsule.UI;

public class BuddyCard : Border
{
	private readonly TranslateTransform _translate;

	private BuddyCardHeader _header;

	private UIElement _content;

	private StackPanel _layout;

	public BuddyCardHeader Header
	{
		get
		{
			return _header;
		}
		set
		{
			_header = value;
			RebuildLayout();
		}
	}

	public UIElement ContentSlot
	{
		get
		{
			return _content;
		}
		set
		{
			_content = value;
			RebuildLayout();
		}
	}

	public event EventHandler Click;

	public BuddyCard()
		: this(null, null)
	{
	}

	public BuddyCard(UIElement content)
		: this(null, content)
	{
	}

	public BuddyCard(BuddyCardHeader header, UIElement content)
	{
		SnapsToDevicePixels = true;
		UseLayoutRounding = true;
		Background = BuddyTokens.CardBrush;
		BorderBrush = BuddyTokens.CardBorderBrush;
		BorderThickness = new Thickness(1.0);
		CornerRadius = new CornerRadius(16.0);
		Padding = new Thickness(16.0);
		Focusable = true;
		KeyboardNavigation.SetIsTabStop(this, isTabStop: true);
		FocusVisualStyle = null;
		Cursor = Cursors.Hand;
		_translate = new TranslateTransform(0.0, 0.0);
		RenderTransform = _translate;
		_layout = new StackPanel
		{
			Orientation = Orientation.Vertical
		};
		Child = _layout;
		_header = header;
		_content = content;
		RebuildLayout();
		MouseEventHandler value = (object s, MouseEventArgs e) =>
		{
			Background = BuddyTokens.CardHoverBrush;
			if (!IsFocused)
			{
				BorderBrush = BuddyTokens.CardBorderHoverBrush;
			}
			if (CapsuleMotion.AnimationsEnabled)
			{
				DoubleAnimation animation = new DoubleAnimation(-1.0, TimeSpan.FromMilliseconds(180.0))
				{
					EasingFunction = new CubicEase
					{
						EasingMode = EasingMode.EaseOut
					}
				};
				_translate.BeginAnimation(TranslateTransform.YProperty, animation);
			}
			else
			{
				_translate.Y = -1.0;
			}
		};
		MouseEnter += value;
		MouseLeave += (object s, MouseEventArgs e) =>
		{
			Background = BuddyTokens.CardBrush;
			if (!IsFocused)
			{
				BorderBrush = BuddyTokens.CardBorderBrush;
			}
			if (CapsuleMotion.AnimationsEnabled)
			{
				DoubleAnimation animation = new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(180.0))
				{
					EasingFunction = new CubicEase
					{
						EasingMode = EasingMode.EaseOut
					}
				};
				_translate.BeginAnimation(TranslateTransform.YProperty, animation);
			}
			else
			{
				_translate.Y = 0.0;
			}
		};
		GotFocus += (object s, RoutedEventArgs e) =>
		{
			BorderBrush = BuddyTokens.FocusRingBrush;
		};
		LostFocus += (object s, RoutedEventArgs e) =>
		{
			BorderBrush = (IsMouseOver ? BuddyTokens.CardBorderHoverBrush : BuddyTokens.CardBorderBrush);
		};
		KeyDown += (object s, KeyEventArgs e) =>
		{
			if (e.Key == Key.Return || e.Key == Key.Space)
			{
				e.Handled = true;
				if (Click != null)
				{
					Click(this, EventArgs.Empty);
				}
			}
		};
		MouseLeftButtonUp += (object s, MouseButtonEventArgs e) =>
		{
			if (Click != null)
			{
				Click(this, EventArgs.Empty);
			}
		};
	}

	private void RebuildLayout()
	{
		_layout.Children.Clear();
		if (_header != null)
		{
			_layout.Children.Add(_header);
		}
		if (_content != null)
		{
			_layout.Children.Add(_content);
		}
	}
}
