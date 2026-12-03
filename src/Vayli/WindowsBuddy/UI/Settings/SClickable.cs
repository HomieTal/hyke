using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using WindowsBuddy.BuddyCapsule.Theme;

namespace WindowsBuddy.UI.Settings;

internal class SClickable : Border
{
	private bool _pressed;

	private bool _armed;

	private bool _selected;

	private bool _active;

	private Key _pressedKey;

	private SVisualRole _role;

	private FrameworkElement _motionChild;

	private ScaleTransform _motion;

	private TranslateTransform _motionOffset;

	internal bool IsPressed
	{
		get
		{
			if (IsEnabled && _pressed)
			{
				return _armed;
			}
			return false;
		}
	}

	internal SVisualRole VisualRole
	{
		get
		{
			return _role;
		}
		set
		{
			_role = value;
			RefreshVisual();
		}
	}

	public bool IsSelected
	{
		get
		{
			return _selected;
		}
		set
		{
			if (_selected != value)
			{
				_selected = value;
				AutomationProperties.SetItemStatus(this, value ? "Selected" : "");
				RefreshVisual();
			}
		}
	}

	internal bool IsActive
	{
		get
		{
			return _active;
		}
		set
		{
			_active = value;
			RefreshVisual();
		}
	}

	public event EventHandler Click;

	protected override AutomationPeer OnCreateAutomationPeer()
	{
		return new SettingsInvokePeer(this);
	}

	public SClickable(double radius, string name)
	{
		CornerRadius = new CornerRadius(radius);
		Cursor = Cursors.Hand;
		SnapsToDevicePixels = true;
		MinHeight = 32.0;
		MinWidth = 32.0;
		SettingsTheme.MakeFocusable(this, radius, name);
		MouseButtonEventHandler value = (object s, MouseButtonEventArgs e) =>
		{
			if (IsEnabled && !e.Handled)
			{
				Focus();
				_pressed = (_armed = true);
				CaptureMouse();
				RefreshVisual();
				e.Handled = true;
			}
		};
		MouseLeftButtonDown += value;
		MouseMove += (object s, MouseEventArgs e) =>
		{
			if (_pressed && _pressedKey == Key.None)
			{
				_armed = Contains(e.GetPosition(this));
				RefreshVisual();
			}
		};
		MouseLeftButtonUp += (object s, MouseButtonEventArgs e) =>
		{
			if (_pressed && _pressedKey == Key.None)
			{
				bool flag = IsEnabled && Contains(e.GetPosition(this));
				CancelPress();
				if (flag)
				{
					RaiseClick();
				}
				e.Handled = true;
			}
		};
		LostMouseCapture += (object s, MouseEventArgs e) =>
		{
			if (_pressedKey == Key.None)
			{
				CancelPress();
			}
		};
		MouseEnter += (object s, MouseEventArgs e) =>
		{
			RefreshVisual();
		};
		MouseLeave += (object s, MouseEventArgs e) =>
		{
			if (_pressedKey == Key.None)
			{
				_armed = false;
			}
			RefreshVisual();
		};
		GotKeyboardFocus += (object s, KeyboardFocusChangedEventArgs e) =>
		{
			RefreshVisual();
		};
		LostKeyboardFocus += (object s, KeyboardFocusChangedEventArgs e) =>
		{
			CancelPress();
		};
		IsEnabledChanged += (object s, DependencyPropertyChangedEventArgs e) =>
		{
			if (!IsEnabled)
			{
				CancelPress();
			}
			RefreshVisual();
		};
		KeyDown += (object s, KeyEventArgs e) =>
		{
			if (IsEnabled && e.OriginalSource == this && (e.Key == Key.Return || e.Key == Key.Space))
			{
				if (!e.IsRepeat)
				{
					_pressedKey = e.Key;
					_pressed = (_armed = true);
					RefreshVisual();
				}
				e.Handled = true;
			}
		};
		KeyUp += (object s, KeyEventArgs e) =>
		{
			if (_pressedKey != Key.None && e.Key == _pressedKey)
			{
				bool flag = IsEnabled && IsKeyboardFocused;
				CancelPress();
				if (flag)
				{
					RaiseClick();
				}
				e.Handled = true;
			}
		};
		Loaded += (object s, RoutedEventArgs e) =>
		{
			RefreshVisual();
		};
		IsVisibleChanged += (object s, DependencyPropertyChangedEventArgs e) =>
		{
			if (!IsVisible)
			{
				CancelPress();
				SMotion.Finish(_motion);
				SMotion.Finish(_motionOffset);
			}
		};
		Unloaded += (object s, RoutedEventArgs e) =>
		{
			CancelPress();
			SMotion.Finish(_motion);
			SMotion.Finish(_motionOffset);
		};
		ThemeTokens.Subscribe(this, (SClickable c) =>
		{
			c.RefreshVisual();
		});
	}

	private bool Contains(Point p)
	{
		if (p.X >= 0.0 && p.Y >= 0.0 && p.X <= ActualWidth)
		{
			return p.Y <= ActualHeight;
		}
		return false;
	}

	private void CancelPress()
	{
		_pressed = (_armed = false);
		_pressedKey = Key.None;
		if (IsMouseCaptured)
		{
			ReleaseMouseCapture();
		}
		RefreshVisual();
	}

	internal void RefreshVisual()
	{
		OnVisual();
	}

	protected virtual void OnVisual()
	{
		bool flag = IsEnabled && (IsMouseOver || _active);
		bool isPressed = IsPressed;
		Opacity = (IsEnabled ? 1.0 : 0.4);
		Cursor = (IsEnabled ? Cursors.Hand : Cursors.Arrow);
		Brush brush = SettingsTheme.ControlBg;
		Brush brush2 = SettingsTheme.ControlPressed;
		Brush brush3 = SettingsTheme.ControlHover;
		Brush brush4 = SettingsTheme.ControlPressed;
		switch (_role)
		{
		case SVisualRole.Ghost:
		case SVisualRole.Segment:
		case SVisualRole.Swatch:
			brush = Brushes.Transparent;
			brush2 = ((_role == SVisualRole.Segment) ? Brushes.Transparent : SettingsTheme.ControlBg);
			brush3 = ThemeTokens.Surface2;
			brush4 = ThemeTokens.Surface3;
			break;
		case SVisualRole.Navigation:
			brush = Brushes.Transparent;
			brush2 = ThemeTokens.NavSelectedFill;
			brush3 = (_selected ? ThemeTokens.NavSelectedFill : ThemeTokens.NavHoverFill);
			brush4 = ThemeTokens.NavSelectedFill;
			break;
		case SVisualRole.Primary:
			brush = (brush2 = (brush3 = (brush4 = SettingsTheme.PrimaryButtonBg)));
			break;
		case SVisualRole.Danger:
			brush = (brush2 = ThemeTokens.DangerSoft);
			brush3 = (brush4 = ThemeTokens.DangerSoft);
			break;
		case SVisualRole.Caption:
		case SVisualRole.CloseCaption:
			brush = (brush2 = Brushes.Transparent);
			brush3 = (brush4 = ((_role == SVisualRole.CloseCaption) ? SettingsTheme.Solid(196, 43, 28) : SettingsTheme.ControlHover));
			break;
		case SVisualRole.Bare:
			brush = (brush2 = (brush3 = (brush4 = Brushes.Transparent)));
			break;
		case SVisualRole.Card:
			brush = (brush2 = (ThemeTokens.IsLight ? ThemeTokens.Surface : ThemeTokens.Surface2));
			brush3 = (_selected ? brush : ThemeTokens.CardHoverFill);
			brush4 = (_selected ? brush : ThemeTokens.CardPressedFill);
			break;
		}
		SClickable sClickable = this;
		Brush background;
		if (IsEnabled)
		{
			if (isPressed)
			{
				background = brush4;
			}
			else if (flag)
			{
				background = brush3;
			}
			else
			{
				background = (_selected ? brush2 : brush);
			}
		}
		else
		{
			background = brush;
		}
		sClickable.Background = background;
		if (_role == SVisualRole.Segment && _selected)
		{
			Background = Brushes.Transparent;
		}
		if (_role == SVisualRole.Card || _role == SVisualRole.Surface || _role == SVisualRole.Ghost)
		{
			SClickable sClickable2 = this;
			Brush borderBrush;
			if (_selected && _role != SVisualRole.Card)
			{
				borderBrush = SettingsTheme.SelectedOutline;
			}
			else
			{
				borderBrush = ((IsEnabled && IsKeyboardFocusWithin && _role != SVisualRole.Card) ? SettingsTheme.FocusRing : Brushes.Transparent);
			}
			sClickable2.BorderBrush = borderBrush;
		}
		if (_role == SVisualRole.Primary)
		{
			BorderBrush = ((IsEnabled && (flag || isPressed || IsKeyboardFocusWithin)) ? SettingsTheme.PrimaryButtonText : Brushes.Transparent);
		}
		if (Child is FrameworkElement frameworkElement)
		{
			if (_motionChild != frameworkElement)
			{
				SMotion.Finish(_motion);
				SMotion.Finish(_motionOffset);
				_motionChild = frameworkElement;
				_motion = SMotion.AddScale(frameworkElement);
				_motionOffset = new TranslateTransform();
				((TransformGroup)frameworkElement.RenderTransform).Children.Add(_motionOffset);
			}
			double value;
			if (IsEnabled)
			{
				if (isPressed)
				{
					value = ((_role == SVisualRole.Swatch) ? 0.9 : 0.97);
				}
				else if (flag)
				{
					value = ((_role == SVisualRole.Swatch) ? 1.12 : 1.015);
				}
				else
				{
					value = 1.0;
				}
			}
			else
			{
				value = 1.0;
			}
			if (_role == SVisualRole.Navigation)
			{
				value = 1.0;
			}
			SMotion.Scale(_motion, value, IsVisible && IsEnabled);
			SMotion.To(_motionOffset, TranslateTransform.YProperty, (_role == SVisualRole.Navigation && isPressed) ? 1 : 0, IsVisible && IsEnabled);
		}
	}

	public void RaiseClick()
	{
		if (IsEnabled)
		{
			Click?.Invoke(this, EventArgs.Empty);
		}
	}
}
