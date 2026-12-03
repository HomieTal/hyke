namespace WindowsBuddy.Services;

public static class EyeSkins
{
	public const string Bubble = "bubble";

	// Bubble is the only eye style offered; every other (or unknown) id normalizes to it,
	// so existing preferences saved as hyke/honey/jade migrate to Bubble on load.
	public static readonly string[] All = new string[1] { "bubble" };

	public static string Normalize(string id)
	{
		id = (id ?? "").Trim().ToLowerInvariant();
		string[] all = All;
		foreach (string text in all)
		{
			if (text == id)
			{
				return text;
			}
		}
		return "bubble";
	}

	public static string Title(string id)
	{
		return "Bubble";
	}

	public static string Tagline(string id)
	{
		return "Big glossy toy eyes";
	}
}
