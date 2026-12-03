using System;
using System.Diagnostics;
using WindowsBuddy.Core;

namespace WindowsBuddy.Services;

public static class AppLinks
{
	public const string Website = "https://vayli.in";

	public const string Privacy = "https://vayli.in/privacy/";

	public const string Refund = "https://vayli.in/refund/";

	public const string Contact = "https://vayli.in/contact/";

	public const string SupportEmail = "contact@modistudio.online";

	public const string StoreProductId = "9PJ5B1HXNSKV";

	public static void Open(string url)
	{
		try
		{
			ProcessStartInfo processStartInfo = new ProcessStartInfo(url);
			processStartInfo.UseShellExecute = true;
			Process.Start(processStartInfo);
		}
		catch (Exception ex)
		{
			TransactionLogger.Warn("Could not open " + url + ": " + ex.Message);
		}
	}
}
