using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace WindowsBuddy.BuddyCapsule.Renderer;

public static class BrandAssets
{
	private const string MarkResource = "Vayli.Brand.mark-128.png";

	private const string TrayDarkResource = "Vayli.Brand.tray-dark.ico";

	private const string TrayLightResource = "Vayli.Brand.tray-light.ico";

	private static BitmapSource _mark;

	public static FrameworkElement CreateLogo(double size)
	{
		if (_mark == null)
		{
			try
			{
				using Stream stream = typeof(BrandAssets).Assembly.GetManifestResourceStream("Vayli.Brand.mark-128.png");
				if (stream != null)
				{
					BitmapImage bitmapImage = new BitmapImage();
					bitmapImage.BeginInit();
					bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
					bitmapImage.StreamSource = stream;
					bitmapImage.EndInit();
					bitmapImage.Freeze();
					_mark = bitmapImage;
				}
			}
			catch
			{
			}
		}
		if (_mark == null)
		{
			return VectorIcons.CreateLogoMark(size, System.Windows.Media.Brushes.White);
		}
		System.Windows.Controls.Image image = new System.Windows.Controls.Image();
		image.Source = _mark;
		image.Width = size;
		image.Height = size;
		image.Stretch = Stretch.Uniform;
		System.Windows.Controls.Image image2 = image;
		RenderOptions.SetBitmapScalingMode(image2, BitmapScalingMode.HighQuality);
		return image2;
	}

	public static bool IsTaskbarLight()
	{
		try
		{
			using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize", writable: false);
			object obj = registryKey?.GetValue("SystemUsesLightTheme");
			return obj is int && (int)obj == 1;
		}
		catch
		{
			return false;
		}
	}

	public static Icon LoadTrayIcon()
	{
		try
		{
			using Stream stream = typeof(BrandAssets).Assembly.GetManifestResourceStream(IsTaskbarLight() ? "Vayli.Brand.tray-light.ico" : "Vayli.Brand.tray-dark.ico");
			if (stream != null)
			{
				return new Icon(stream, SystemInformation.SmallIconSize);
			}
		}
		catch
		{
		}
		try
		{
			return Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
		}
		catch
		{
			return SystemIcons.Application;
		}
	}
}
