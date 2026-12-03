using System;

namespace WindowsBuddy.Services;

public static class LicenseStub
{
	public const int TrialDays = 3;

	public static LicenseStatus Status => LicenseService.Instance.Status;

	public static int TrialDaysLeft => LicenseService.Instance.TrialDaysLeft;

	public static string StatusLine => LicenseService.Instance.StatusLine;

	public static bool TrialStarted => LicenseService.Instance.TrialStarted;

	public static bool AwaitingFirstServerContact => LicenseService.Instance.AwaitingFirstServerContact;

	public static AccessState Access => LicenseService.Instance.Access;

	public static bool HasStoredKey => LicenseService.Instance.HasStoredKey;

	public static string MaskedKey => LicenseService.Instance.MaskedKey;

	public static int? OfflineGraceDaysLeft => LicenseService.Instance.OfflineGraceDaysLeft;

	public static string PersistenceWarning => LicenseService.Instance.PersistenceWarning;

	public static SeatReleaseState PendingSeatRelease => LicenseService.Instance.PendingSeatReleaseState;

	public static event EventHandler Changed
	{
		add
		{
			LicenseService.Instance.LicenseChanged += value;
		}
		remove
		{
			LicenseService.Instance.LicenseChanged -= value;
		}
	}

	public static void CheckTrialNow()
	{
		LicenseService.Instance.CheckTrialNow();
	}

	public static void StartTrial()
	{
		LicenseService.Instance.StartTrial();
	}

}
