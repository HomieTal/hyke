using System.Windows;
using System.Windows.Controls;

namespace WindowsBuddy.BuddyCapsule.UI;

public class BuddyScrollViewer : ScrollViewer
{
	public BuddyScrollViewer()
	{
		OverlayScroll.Install();
		RoutedEventHandler value = (object s, RoutedEventArgs e) =>
		{
			OverlayScroll.Attach(this);
		};
		Loaded += value;
		VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
		HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
		Focusable = false;
		PanningMode = PanningMode.VerticalOnly;
		ClipToBounds = true;
	}
}
