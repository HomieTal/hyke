using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using WindowsBuddy.BuddyCapsule.Theme;
using WindowsBuddy.Services;
using WindowsBuddy.UI.Settings;

namespace WindowsBuddy.UI.Onboarding;

internal static class AgreementPanel
{
	internal static Action<string> OpenUrl = AppLinks.Open;

	internal static Action<Window> OpenEula = (Window owner) =>
	{
		EulaReaderWindow.ShowFor(owner);
	};

	internal static Func<Rect> WorkArea = () => SystemParameters.WorkArea;

	public static double FitScale(double width, double height, Rect workArea, double margin = 16.0)
	{
		if (workArea.Width <= 0.0 || workArea.Height <= 0.0)
		{
			return 1.0;
		}
		double num = Math.Min((workArea.Width - margin) / width, (workArea.Height - margin) / height);
		if (!(num >= 1.0))
		{
			return Math.Max(0.6, num);
		}
		return 1.0;
	}

	public static double FitWindow(Window w, FrameworkElement shell, double width, double height)
	{
		double num = FitScale(width, height, WorkArea());
		w.Width = Math.Round(width * num);
		w.Height = Math.Round(height * num);
		shell.Width = width;
		shell.Height = height;
		shell.LayoutTransform = ((num < 1.0) ? new ScaleTransform(num, num) : null);
		return num;
	}
}
