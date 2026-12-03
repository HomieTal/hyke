using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace WindowsBuddy.UI.Settings;

internal sealed class SCard : Border
{
	public readonly StackPanel Stack = new StackPanel();

	public SCard()
	{
		MaxWidth = 616.0;
		HorizontalAlignment = HorizontalAlignment.Stretch;
		Background = Brushes.Transparent;
		BorderThickness = new Thickness(0.0);
		CornerRadius = new CornerRadius(0.0);
		SnapsToDevicePixels = true;
		Child = Stack;
	}
}
