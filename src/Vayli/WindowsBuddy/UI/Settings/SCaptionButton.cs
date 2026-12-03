using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace WindowsBuddy.UI.Settings;

internal sealed class SCaptionButton : SClickable
{
	private string _glyph;

	private Brush _ink;

	internal SCaptionButton(string glyph, string name, bool close)
		: base(0.0, name)
	{
		_glyph = glyph;
		Width = 46.0;
		Height = 32.0;
		ToolTip = name;
		VisualRole = (close ? SVisualRole.CloseCaption : SVisualRole.Caption);
		RefreshVisual();
	}

	internal void SetMaximized(bool maximized)
	{
		_glyph = (maximized ? "restore" : "max");
		ToolTip = (maximized ? "Restore" : "Maximize");
		AutomationProperties.SetName(this, (string)ToolTip);
		_ink = null;
		RefreshVisual();
	}

	protected override void OnVisual()
	{
		base.OnVisual();
		if (_glyph != null)
		{
			Brush brush = ((VisualRole == SVisualRole.CloseCaption && IsEnabled && (IsMouseOver || IsPressed)) ? Brushes.White : SettingsTheme.TextPrimary);
			if (_ink != brush)
			{
				_ink = brush;
				Child = new Border
				{
					Child = Glyphs.Create(_glyph, 12.0, brush),
					HorizontalAlignment = HorizontalAlignment.Center,
					VerticalAlignment = VerticalAlignment.Center
				};
				base.OnVisual();
			}
		}
	}
}
