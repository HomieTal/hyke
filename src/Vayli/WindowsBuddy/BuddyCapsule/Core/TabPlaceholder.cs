using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WindowsBuddy.BuddyCapsule.UI;

namespace WindowsBuddy.BuddyCapsule.Core;

internal sealed class TabPlaceholder : Border
{
	public TabPlaceholder()
	{
		Width = 728.0;
		Height = 242.0;
		Background = Brushes.Transparent;
		Tag = "NoOuterScroll";
		IsHitTestVisible = false;
		TextBlock textBlock = BuddyTheme.SecondaryText("Loading…");
		textBlock.HorizontalAlignment = HorizontalAlignment.Center;
		textBlock.VerticalAlignment = VerticalAlignment.Center;
		Child = textBlock;
	}
}
