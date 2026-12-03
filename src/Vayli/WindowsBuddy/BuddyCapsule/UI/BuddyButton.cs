using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using WindowsBuddy.BuddyCapsule.Theme;

namespace WindowsBuddy.BuddyCapsule.UI;

public class BuddyButton : Button
{
	private Border _border;

	private ScaleTransform _scale;

	private BuddyButtonVariant _variant;

	public bool IsPrimary
	{
		get
		{
			return _variant == BuddyButtonVariant.Primary;
		}
		set
		{
			_variant = ((!value) ? BuddyButtonVariant.Secondary : BuddyButtonVariant.Primary);
			UpdateVariantVisuals();
		}
	}

	public BuddyButtonVariant Variant
	{
		get
		{
			return _variant;
		}
		set
		{
			_variant = value;
			UpdateVariantVisuals();
		}
	}

	public BuddyButton()
		: this("", BuddyButtonVariant.Secondary, 32.0)
	{
	}

	public BuddyButton(string text, bool isPrimary = false)
		: this(text, (!isPrimary) ? BuddyButtonVariant.Secondary : BuddyButtonVariant.Primary, 32.0)
	{
	}

	public BuddyButton(string text, BuddyButtonVariant variant, double height = 30.0)
	{
		Content = text;
		_variant = variant;
		Height = height;
		Cursor = Cursors.Hand;
		Focusable = true;
		FocusVisualStyle = null;
		FontFamily = BuddyTypography.FontText;
		FontSize = 13.0;
		FontWeight = VayliType.Medium;
		Padding = new Thickness(14.0, 0.0, 14.0, 0.0);
		VerticalContentAlignment = VerticalAlignment.Center;
		HorizontalContentAlignment = HorizontalAlignment.Center;
		_scale = new ScaleTransform(1.0, 1.0);
		RenderTransformOrigin = new Point(0.5, 0.5);
		RenderTransform = _scale;
		ApplyCustomTemplate();
		UpdateVariantVisuals();
		SizeChangedEventHandler value = (object s, SizeChangedEventArgs e) =>
		{
			if (_border != null && e.NewSize.Height > 0.0)
			{
				_border.CornerRadius = new CornerRadius(e.NewSize.Height / 2.0);
			}
		};
		SizeChanged += value;
		KeyDown += (object s, KeyEventArgs e) =>
		{
			if (e.Key == Key.Return || e.Key == Key.Space)
			{
				AnimatePress();
				OnClick();
				e.Handled = true;
			}
		};
		KeyUp += (object s, KeyEventArgs e) =>
		{
			if (e.Key == Key.Return || e.Key == Key.Space)
			{
				AnimateRelease();
				e.Handled = true;
			}
		};
		PreviewMouseLeftButtonDown += (object s, MouseButtonEventArgs e) =>
		{
			AnimatePress();
		};
		PreviewMouseLeftButtonUp += (object s, MouseButtonEventArgs e) =>
		{
			AnimateRelease();
		};
		IsEnabledChanged += (object s, DependencyPropertyChangedEventArgs e) =>
		{
			UpdateEnabledState();
		};
	}

	public static BuddyButton Create(string text, BuddyButtonVariant variant = BuddyButtonVariant.Secondary)
	{
		return new BuddyButton(text, variant);
	}

	private void ApplyCustomTemplate()
	{
		double num = ((Height > 0.0 && !double.IsNaN(Height)) ? Height : 32.0);
		ControlTemplate controlTemplate = new ControlTemplate(typeof(Button));
		FrameworkElementFactory frameworkElementFactory = new FrameworkElementFactory(typeof(Border));
		frameworkElementFactory.Name = "BtnBorder";
		frameworkElementFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(num / 2.0));
		frameworkElementFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
		frameworkElementFactory.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
		frameworkElementFactory.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
		frameworkElementFactory.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
		FrameworkElementFactory frameworkElementFactory2 = new FrameworkElementFactory(typeof(ContentPresenter));
		frameworkElementFactory2.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
		frameworkElementFactory2.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
		frameworkElementFactory.AppendChild(frameworkElementFactory2);
		controlTemplate.VisualTree = frameworkElementFactory;
		Template = controlTemplate;
		Loaded += (object s, RoutedEventArgs e) =>
		{
			_border = Template.FindName("BtnBorder", this) as Border;
			if (_border != null)
			{
				double num2 = ((ActualHeight > 0.0) ? ActualHeight : ((Height > 0.0) ? Height : 30.0));
				_border.CornerRadius = new CornerRadius(num2 / 2.0);
			}
			UpdateVariantVisuals();
		};
		MouseEnter += (object s, MouseEventArgs e) =>
		{
			if (IsEnabled)
			{
				ApplyHoverVisuals(isHover: true);
			}
		};
		MouseLeave += (object s, MouseEventArgs e) =>
		{
			AnimateRelease();
			if (IsEnabled)
			{
				ApplyHoverVisuals(isHover: false);
			}
		};
		GotFocus += (object s, RoutedEventArgs e) =>
		{
			if (IsEnabled)
			{
				BorderBrush = BuddyTokens.FocusRingBrush;
				BorderThickness = new Thickness(1.0);
			}
		};
		LostFocus += (object s, RoutedEventArgs e) =>
		{
			if (IsEnabled)
			{
				BorderThickness = new Thickness(0.0);
				ApplyHoverVisuals(IsMouseOver);
			}
		};
	}

	private void UpdateVariantVisuals()
	{
		BorderThickness = new Thickness(0.0);
		if (_variant == BuddyButtonVariant.Primary)
		{
			Background = ThemeTokens.AccentStrong;
			BorderBrush = Brushes.Transparent;
			Foreground = ThemeTokens.AccentFg;
			FontWeight = VayliType.Medium;
		}
		else if (_variant == BuddyButtonVariant.Secondary)
		{
			Background = BuddyTokens.ButtonSecondarySurfaceBrush;
			BorderBrush = Brushes.Transparent;
			Foreground = BuddyTokens.TextPrimaryBrush;
			FontWeight = FontWeights.Medium;
		}
		else if (_variant == BuddyButtonVariant.Ghost)
		{
			Background = Brushes.Transparent;
			BorderBrush = Brushes.Transparent;
			Foreground = BuddyTokens.TextSecondaryBrush;
			FontWeight = FontWeights.Medium;
		}
		else if (_variant == BuddyButtonVariant.Danger)
		{
			Background = ThemeTokens.DangerSoft;
			BorderBrush = Brushes.Transparent;
			Foreground = BuddyTokens.DangerRedBrush;
			FontWeight = VayliType.Medium;
		}
	}

	private void ApplyHoverVisuals(bool isHover)
	{
		if (IsFocused)
		{
			BorderBrush = BuddyTokens.FocusRingBrush;
			BorderThickness = new Thickness(1.0);
		}
		else
		{
			BorderThickness = new Thickness(0.0);
		}
		if (_variant == BuddyButtonVariant.Primary)
		{
			Background = ThemeTokens.AccentStrong;
			Opacity = (isHover ? 0.9 : 1.0);
		}
		else if (_variant == BuddyButtonVariant.Secondary)
		{
			Background = (isHover ? ThemeTokens.Surface3 : BuddyTokens.ButtonSecondarySurfaceBrush);
		}
		else if (_variant == BuddyButtonVariant.Ghost)
		{
			Background = (isHover ? BuddyTokens.HoverSurfaceBrush : Brushes.Transparent);
			Foreground = (isHover ? BuddyTokens.TextPrimaryBrush : BuddyTokens.TextSecondaryBrush);
		}
		else if (_variant == BuddyButtonVariant.Danger)
		{
			Background = ThemeTokens.DangerSoft;
			Opacity = (isHover ? 0.85 : 1.0);
		}
	}

	private void AnimatePress()
	{
		if (IsEnabled)
		{
			DoubleAnimation doubleAnimation = new DoubleAnimation(0.96, TimeSpan.FromMilliseconds(70.0));
			doubleAnimation.EasingFunction = new CubicEase
			{
				EasingMode = EasingMode.EaseOut
			};
			DoubleAnimation animation = doubleAnimation;
			_scale.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
			_scale.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
		}
	}

	private void AnimateRelease()
	{
		DoubleAnimation doubleAnimation = new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(100.0));
		doubleAnimation.EasingFunction = new CubicEase
		{
			EasingMode = EasingMode.EaseOut
		};
		DoubleAnimation animation = doubleAnimation;
		_scale.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
		_scale.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
	}

	private void UpdateEnabledState()
	{
		Opacity = (IsEnabled ? 1.0 : 0.38);
		Cursor = (IsEnabled ? Cursors.Hand : Cursors.Arrow);
		if (!IsEnabled)
		{
			_scale.ScaleX = 1.0;
			_scale.ScaleY = 1.0;
		}
	}
}
