using System.Windows;
using System.Windows.Controls;

namespace WindowsBuddy.BuddyCapsule.UI;

public class BuddyStatus : Border
{
	public BuddyStatus(BuddyStatusState state = BuddyStatusState.Normal, double size = 6.0)
	{
		Width = size;
		Height = size;
		CornerRadius = new CornerRadius(size / 2.0);
		UpdateState(state);
	}

	public void UpdateState(BuddyStatusState state)
	{
		switch (state)
		{
		case BuddyStatusState.Charging:
			Background = BuddyTokens.SuccessGreenBrush;
			break;
		case BuddyStatusState.Warning:
			Background = BuddyTokens.WarningAmberBrush;
			break;
		case BuddyStatusState.Error:
			Background = BuddyTokens.DangerRedBrush;
			break;
		case BuddyStatusState.ActiveTimer:
			Background = BuddyTokens.AccentCoralBrush;
			break;
		default:
			Background = BuddyTokens.TextMutedBrush;
			break;
		}
	}
}
