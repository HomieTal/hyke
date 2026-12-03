using System;

namespace Vayli.Drop;

public sealed class DropConfig
{
	public string Address { get; set; } = "";

	public string[] Files { get; set; } = Array.Empty<string>();

	public string? Text { get; set; }

	public string SaveFolder { get; set; } = "";

	public bool Receive { get; set; }

	public bool UsePin { get; set; }

	public int StartSeconds { get; set; }

	public int IdleSeconds { get; set; }
}
