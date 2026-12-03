namespace WindowsBuddy.Services;

public sealed class SignedTrialAnchor
{
	public int Version { get; set; }

	public string DeviceHash { get; set; }

	public string Mg { get; set; }

	public string Nonce { get; set; }

	public long TrialStartMs { get; set; }

	public long ServerTimeMs { get; set; }

	public string Signature { get; set; }
}
