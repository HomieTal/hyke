using System.Windows;
using System.Windows.Controls;

namespace WindowsBuddy.BuddyCapsule.UI;

public class BuddyDivider : Border
{
	public BuddyDivider(double topBottomMargin = 8.0)
	{
		Height = 1.0;
		Background = BuddyTokens.HairlineBrush;
		Margin = new Thickness(0.0, topBottomMargin, 0.0, topBottomMargin);
		HorizontalAlignment = HorizontalAlignment.Stretch;
	}
}
