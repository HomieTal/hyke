using System;
using System.IO;
using System.Reflection;
using System.Text.Json;

namespace Vayli.Drop;

public static class PhonePage
{
	private static readonly Lazy<string> Template = new Lazy<string>(() =>
	{
		Assembly assembly = typeof(PhonePage).Assembly;
		using StreamReader streamReader = new StreamReader(assembly.GetManifestResourceStream("Vayli.Drop.phone.html"));
		using Stream stream = assembly.GetManifestResourceStream("Vayli.Drop.Geist.woff2");
		using MemoryStream memoryStream = new MemoryStream();
		stream.CopyTo(memoryStream);
		return streamReader.ReadToEnd().Replace("/*GEIST*/", "data:font/woff2;base64," + Convert.ToBase64String(memoryStream.ToArray()));
	});

	public static string Render(DropConfig config, object files)
	{
		return Render(config, files, Environment.MachineName, 600);
	}

	public static string Render(DropConfig config, object files, string pcName, int secondsLeft, bool active = false)
	{
		return Template.Value.Replace("/*CONFIG*/null", JsonSerializer.Serialize(new
		{
			receive = config.Receive,
			pin = config.UsePin,
			text = config.Text,
			files = files,
			pc = pcName,
			left = secondsLeft,
			active = active,
			chunk = 8388608,
			max = 68719476736L
		}));
	}
}
