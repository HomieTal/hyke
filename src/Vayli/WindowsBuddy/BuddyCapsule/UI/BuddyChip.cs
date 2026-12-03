using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using WindowsBuddy.BuddyCapsule.Theme;

namespace WindowsBuddy.BuddyCapsule.UI;

public class BuddyChip : Button
{
	public static readonly DependencyProperty IsActiveProperty = DependencyProperty.Register("IsActive", typeof(bool), typeof(BuddyChip), new FrameworkPropertyMetadata(false, OnIsActiveChanged));

	private Border _chipBorder;

	public bool Borderless { get; set; }

	public bool IsActive
	{
		get
		{
			return (bool)GetValue(IsActiveProperty);
		}
		set
		{
			SetValue(IsActiveProperty, value);
		}
	}

	public string Text
	{
		get
		{
			return (Content as string) ?? "";
		}
		set
		{
			Content = value;
		}
	}

	public BuddyChip()
	{
		Cursor = Cursors.Hand;
		Focusable = true;
		FocusVisualStyle = null;
		Height = 24.0;
		Padding = new Thickness(10.0, 2.0, 10.0, 2.0);
		Margin = new Thickness(0.0, 0.0, 6.0, 0.0);
		FontFamily = BuddyTypography.FontText;
		FontSize = 11.0;
		FontWeight = FontWeights.Medium;
		BuildTemplate();
		UpdateVisual();
	}

	public BuddyChip(string label, bool isActive = false)
		: this()
	{
		Content = label;
		IsActive = isActive;
	}

	private void BuildTemplate()
	{
		ControlTemplate controlTemplate = new ControlTemplate(typeof(BuddyChip));
		FrameworkElementFactory frameworkElementFactory = new FrameworkElementFactory(typeof(Border));
		frameworkElementFactory.Name = "ChipBorder";
		frameworkElementFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(12.0));
		frameworkElementFactory.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
		FrameworkElementFactory frameworkElementFactory2 = new FrameworkElementFactory(typeof(ContentPresenter));
		frameworkElementFactory2.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
		frameworkElementFactory2.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
		frameworkElementFactory.AppendChild(frameworkElementFactory2);
		controlTemplate.VisualTree = frameworkElementFactory;
		Template = controlTemplate;
		Loaded += (object s, RoutedEventArgs e) =>
		{
			_chipBorder = Template.FindName("ChipBorder", this) as Border;
			UpdateVisual();
		};
		MouseEnter += (object s, MouseEventArgs e) =>
		{
			if (!IsActive && _chipBorder != null)
			{
				_chipBorder.Background = BuddyTokens.HairlineLightBrush;
			}
		};
		MouseLeave += (object s, MouseEventArgs e) =>
		{
			if (!IsActive && _chipBorder != null)
			{
				_chipBorder.Background = BuddyTokens.SurfaceSecondaryBrush;
			}
		};
	}

	private static void OnIsActiveChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
	{
		if (d is BuddyChip buddyChip)
		{
			buddyChip.UpdateVisual();
		}
	}

	public void UpdateVisual()
	{
		if (_chipBorder == null && Template != null)
		{
			ApplyTemplate();
			_chipBorder = Template.FindName("ChipBorder", this) as Border;
		}
		if (_chipBorder != null)
		{
			if (IsActive)
			{
				_chipBorder.Background = (Borderless ? ThemeTokens.AccentSoft : BuddyTokens.SurfaceActiveBrush);
				_chipBorder.BorderBrush = ThemeTokens.BorderStrong;
				_chipBorder.BorderThickness = new Thickness((!Borderless) ? 1 : 0);
				Foreground = (Borderless ? ThemeTokens.AccentStrong : BuddyTokens.TextPrimaryBrush);
				FontWeight = VayliType.Medium;
			}
			else
			{
				_chipBorder.Background = (Borderless ? ThemeTokens.Selection : BuddyTokens.SurfaceSecondaryBrush);
				_chipBorder.BorderBrush = BuddyTokens.HairlineBrush;
				_chipBorder.BorderThickness = new Thickness((!Borderless) ? 1 : 0);
				Foreground = BuddyTokens.TextMutedBrush;
				FontWeight = FontWeights.Medium;
			}
		}
	}
}
