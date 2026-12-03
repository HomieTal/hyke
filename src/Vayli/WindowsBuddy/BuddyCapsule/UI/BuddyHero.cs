using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

namespace WindowsBuddy.BuddyCapsule.UI;

public class BuddyHero : TextBlock
{
	public BuddyHero()
		: this(string.Empty)
	{
	}

	public BuddyHero(string text)
	{
		Text = text;
		FontFamily = BuddyTokens.FontDisplay;
		FontSize = 28.0;
		FontWeight = VayliType.Semibold;
		Foreground = BuddyTokens.Text100Brush;
		SnapsToDevicePixels = true;
		UseLayoutRounding = true;
		Typography.SetNumeralAlignment(this, FontNumeralAlignment.Tabular);
	}
}
