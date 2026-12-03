using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using WindowsBuddy.BuddyCapsule.Theme;
using WindowsBuddy.BuddyCapsule.UI;

namespace WindowsBuddy.UI.Settings;

internal class STextBox : Border
{
	public readonly TextBox Box;

	private readonly TextBlock _placeholder;

	private bool _press;

	public string Text
	{
		get
		{
			return Box.Text;
		}
		set
		{
			Box.Text = value ?? "";
		}
	}

	public STextBox(string text, string placeholder, double width, string name = null, string leadingGlyph = null, string trailingHint = null)
	{
		Height = 36.0;
		if (width > 0.0)
		{
			Width = width;
		}
		Background = SettingsTheme.InputBg;
		BorderBrush = SettingsTheme.InputBorder;
		BorderThickness = new Thickness(1.0);
		CornerRadius = new CornerRadius(8.0);
		VerticalAlignment = VerticalAlignment.Center;
		HorizontalAlignment = HorizontalAlignment.Left;
		Grid grid = new Grid
		{
			ColumnDefinitions = 
			{
				new ColumnDefinition
				{
					Width = GridLength.Auto
				},
				new ColumnDefinition
				{
					Width = new GridLength(1.0, GridUnitType.Star)
				},
				new ColumnDefinition
				{
					Width = GridLength.Auto
				}
			}
		};
		if (leadingGlyph != null)
		{
			FrameworkElement frameworkElement = Glyphs.Create(leadingGlyph, 14.0, SettingsTheme.TextSecondary);
			frameworkElement.Margin = new Thickness(12.0, 0.0, 0.0, 0.0);
			frameworkElement.VerticalAlignment = VerticalAlignment.Center;
			grid.Children.Add(frameworkElement);
		}
		Box = new TextBox
		{
			Text = (text ?? ""),
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0.0),
			Foreground = SettingsTheme.TextPrimary,
			CaretBrush = SettingsTheme.TextPrimary,
			SelectionBrush = SettingsTheme.PrimaryButtonBg,
			SelectionOpacity = 1.0,
			SelectionTextBrush = SettingsTheme.PrimaryButtonText,
			FontFamily = SettingsTheme.Font,
			FontSize = 13.5,
			VerticalContentAlignment = VerticalAlignment.Center,
			Padding = new Thickness((leadingGlyph != null) ? 8 : 12, 0.0, 8.0, 0.0),
			FocusVisualStyle = SettingsTheme.FocusStyle(8.0)
		};
		if (!string.IsNullOrEmpty(name))
		{
			AutomationProperties.SetName(Box, name);
		}
		Grid.SetColumn(Box, 1);
		grid.Children.Add(Box);
		_placeholder = SettingsTheme.Text(placeholder ?? "", 13.5, SettingsTheme.TextSecondary, FontWeights.Normal);
		_placeholder.TextWrapping = TextWrapping.NoWrap;
		_placeholder.IsHitTestVisible = false;
		_placeholder.Margin = new Thickness((leadingGlyph != null) ? 8 : 12, 0.0, 0.0, 0.0);
		Grid.SetColumn(_placeholder, 1);
		grid.Children.Add(_placeholder);
		if (!string.IsNullOrEmpty(trailingHint))
		{
			TextBlock textBlock = SettingsTheme.Text(trailingHint, 12.0, SettingsTheme.TextSecondary, FontWeights.Normal);
			textBlock.TextWrapping = TextWrapping.Wrap;
			Border element = new Border
			{
				Background = ThemeTokens.Surface3,
				CornerRadius = new CornerRadius(4.0),
				Padding = new Thickness(8.0, 4.0, 8.0, 4.0),
				Margin = new Thickness(0.0, 0.0, 8.0, 0.0),
				Child = textBlock,
				VerticalAlignment = VerticalAlignment.Center,
				IsHitTestVisible = false
			};
			Grid.SetColumn(element, 2);
			grid.Children.Add(element);
		}
		Child = grid;
		Box.TextChanged += (object s, TextChangedEventArgs e) =>
		{
			UpdatePlaceholder();
		};
		VayliType.ApplyTextMode(Box, 13.5);
		VayliType.Tabular(Box);
		Box.GotKeyboardFocus += (object s, KeyboardFocusChangedEventArgs e) =>
		{
			RefreshState();
		};
		Box.LostKeyboardFocus += (object s, KeyboardFocusChangedEventArgs e) =>
		{
			_press = false;
			RefreshState();
		};
		MouseEnter += (object s, MouseEventArgs e) =>
		{
			RefreshState();
		};
		MouseLeave += (object s, MouseEventArgs e) =>
		{
			RefreshState();
		};
		PreviewMouseLeftButtonDown += (object s, MouseButtonEventArgs e) =>
		{
			_press = IsEnabled;
			RefreshState();
		};
		PreviewMouseLeftButtonUp += (object s, MouseButtonEventArgs e) =>
		{
			_press = false;
			RefreshState();
		};
		LostMouseCapture += (object s, MouseEventArgs e) =>
		{
			_press = false;
			RefreshState();
		};
		IsEnabledChanged += (object s, DependencyPropertyChangedEventArgs e) =>
		{
			_press = false;
			RefreshState();
		};
		ThemeTokens.Subscribe(this, (STextBox input) =>
		{
			input.RefreshState();
		});
		MouseLeftButtonDown += (object s, MouseButtonEventArgs e) =>
		{
			if (!Box.IsKeyboardFocusWithin)
			{
				Box.Focus();
				e.Handled = true;
			}
		};
		UpdatePlaceholder();
	}

	private void RefreshState()
	{
		Opacity = (IsEnabled ? 1.0 : 0.4);
		STextBox sTextBox = this;
		Brush background;
		if (IsEnabled)
		{
			if (_press)
			{
				background = SettingsTheme.ControlPressed;
			}
			else
			{
				background = (IsMouseOver ? SettingsTheme.ControlHover : SettingsTheme.InputBg);
			}
		}
		else
		{
			background = SettingsTheme.InputBg;
		}
		sTextBox.Background = background;
		BorderBrush = ((IsEnabled && Box.IsKeyboardFocusWithin) ? SettingsTheme.InputBorderFocus : SettingsTheme.InputBorder);
	}

	private void UpdatePlaceholder()
	{
		_placeholder.Visibility = ((!string.IsNullOrEmpty(Box.Text)) ? Visibility.Collapsed : Visibility.Visible);
	}
}
