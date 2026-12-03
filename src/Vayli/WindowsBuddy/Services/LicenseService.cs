using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Microsoft.Win32;
using WindowsBuddy.Core;

namespace WindowsBuddy.Services;

public class LicenseService
{
	private sealed class TrialRuntimeClock
	{
		private readonly object _lock = new object();

		private bool _loaded;

		private long _baseMs;

		private long _runMs;

		private long _lastMono = -1L;

		private long _savedBaseMs;

		private long _savedRunMs;

		private static readonly long SaveEveryMs = (long)TimeSpan.FromMinutes(5.0).TotalMilliseconds;

		private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("HykeNotch_TrialClock_2026");

		private static string FilePath => Path.Combine(AppPaths.DataDir, "trial", "clock.dat");

		private static string RegistryKey()
		{
			return TrialRegistryKeyName();
		}

		private void Load()
		{
			if (_loaded)
			{
				return;
			}
			_loaded = true;
			long result = 0L;
			long result2 = 0L;
			long result3 = 0L;
			long result4 = 0L;
			try
			{
				using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey(RegistryKey(), writable: false);
				if (registryKey != null)
				{
					long.TryParse(Convert.ToString(registryKey.GetValue("TrialRuntimeBaseMs")), out result);
					long.TryParse(Convert.ToString(registryKey.GetValue("TrialRuntimeMs")), out result2);
				}
			}
			catch
			{
			}
			try
			{
				if (File.Exists(FilePath))
				{
					string[] array = Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(FilePath), Entropy, DataProtectionScope.CurrentUser)).Split('|');
					if (array.Length >= 2)
					{
						long.TryParse(array[0], out result3);
						long.TryParse(array[1], out result4);
					}
				}
			}
			catch
			{
			}
			if (result2 < 0)
			{
				result2 = 0L;
			}
			if (result4 < 0)
			{
				result4 = 0L;
			}
			if (result3 + result4 > result + result2)
			{
				_baseMs = result3;
				_runMs = result4;
			}
			else
			{
				_baseMs = result;
				_runMs = result2;
			}
			_savedBaseMs = _baseMs;
			_savedRunMs = _runMs;
		}

		private void Tick()
		{
			long num = TrialServer.MonotonicMs();
			if (_lastMono >= 0 && num > _lastMono)
			{
				_runMs += num - _lastMono;
			}
			_lastMono = num;
		}

		public long FloorMs(long signedServerMs)
		{
			lock (_lock)
			{
				Load();
				Tick();
				if (signedServerMs > _baseMs)
				{
					_baseMs = signedServerMs;
					_runMs = 0L;
				}
				if (_baseMs != _savedBaseMs || _runMs - _savedRunMs >= SaveEveryMs)
				{
					Save();
				}
				return _baseMs + _runMs;
			}
		}

		public void Restart(long serverNowMs)
		{
			lock (_lock)
			{
				Load();
				Tick();
				if (serverNowMs > _baseMs + _runMs || serverNowMs < _baseMs)
				{
					_baseMs = serverNowMs;
					_runMs = 0L;
					if (Math.Abs(_baseMs - (_savedBaseMs + _savedRunMs)) >= SaveEveryMs)
					{
						Save();
					}
				}
			}
		}

		private void Save()
		{
			_savedBaseMs = _baseMs;
			_savedRunMs = _runMs;
			try
			{
				using RegistryKey registryKey = Registry.CurrentUser.CreateSubKey(RegistryKey());
				if (registryKey != null)
				{
					registryKey.SetValue("TrialRuntimeBaseMs", _baseMs.ToString(CultureInfo.InvariantCulture), RegistryValueKind.String);
					registryKey.SetValue("TrialRuntimeMs", _runMs.ToString(CultureInfo.InvariantCulture), RegistryValueKind.String);
				}
			}
			catch (Exception ex)
			{
				TransactionLogger.Warn("Trial clock record (registry) not saved (" + ex.GetType().Name + ").");
			}
			try
			{
				Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
				PersistenceHelper.WriteBytesOrThrow(FilePath, ProtectedData.Protect(Encoding.UTF8.GetBytes(_baseMs + "|" + _runMs), Entropy, DataProtectionScope.CurrentUser));
			}
			catch (Exception ex2)
			{
				TransactionLogger.Warn("Trial clock record (file) not saved (" + ex2.GetType().Name + ").");
			}
		}
	}

	public const int OfflineGraceDays = 14;

	private const string CredentialTargetName = "HykeNotch_LicenseRecord";

	private const string TrialFileName = "HykeNotch_Trial.dat";

	private const string RegSubKey = "Software\\ModiStudio\\HykeNotch";

	private const string LegacyRegSubKey = "Software\\ModiStudio\\Vayli";

	private static LicenseService _instance;

	private static readonly object _syncLock = new object();

	private static readonly byte[] TrialEntropy = Encoding.UTF8.GetBytes("HykeNotch_TrialTamperEntropy_2026");

	private StoredLicenseRecord _storedRecord;

	private readonly object _stateLock = new object();

	private CredentialState _recordState;

	private StoredLicenseRecord _pendingRecord;

	private bool _deletionPending;

	private readonly TrialRuntimeClock _trialClock = new TrialRuntimeClock();

	private List<PendingSeatRelease> _pendingReleases = new List<PendingSeatRelease>();

	private bool _releaseListDirty;

	private CredentialState _releaseStoreState;

	public static LicenseService Instance
	{
		get
		{
			if (_instance == null)
			{
				lock (_syncLock)
				{
					if (_instance == null)
					{
						_instance = new LicenseService();
					}
				}
			}
			return _instance;
		}
	}

	public bool AwaitingFirstServerContact
	{
		get
		{
			return false;
		}
	}

	public AccessState Access
	{
		get
		{
			return AccessState.Licensed;
		}
	}

	public bool TrialStarted
	{
		get
		{
			return true;
		}
	}

	public int TrialDaysLeft
	{
		get
		{
			return 3;
		}
	}

	public LicenseStatus Status
	{
		get
		{
			return LicenseStatus.Active;
		}
	}

	public LicenseState State => Status switch
	{
		LicenseStatus.Active => LicenseState.Active, 
		LicenseStatus.Trial => LicenseState.NotActivated, 
		_ => LicenseState.NotActivated, 
	};

	public bool IsUnlocked
	{
		get
		{
			return true;
		}
	}

	public string StatusLine
	{
		get
		{
			return "Free";
		}
	}

	public bool HasStoredKey
	{
		get
		{
			if (_storedRecord != null)
			{
				return !string.IsNullOrEmpty(_storedRecord.LicenseKey);
			}
			return false;
		}
	}

	public string StoredKey
	{
		get
		{
			if (_storedRecord == null)
			{
				return null;
			}
			return _storedRecord.LicenseKey;
		}
	}

	public string MaskedKey
	{
		get
		{
			string storedKey = StoredKey;
			if (string.IsNullOrEmpty(storedKey))
			{
				return string.Empty;
			}
			if (storedKey.Contains("-"))
			{
				string[] array = storedKey.Split('-');
				if (array.Length >= 3)
				{
					for (int i = 1; i < array.Length - 1; i++)
					{
						array[i] = new string('•', Math.Max(4, array[i].Length));
					}
					return string.Join("-", array);
				}
			}
			if (storedKey.Length > 8)
			{
				return storedKey.Substring(0, 4) + "-••••-••••-" + storedKey.Substring(storedKey.Length - 4);
			}
			return new string('•', storedKey.Length);
		}
	}

	private string ReleaseTarget => "HykeNotch_LicenseRecord.PendingRelease";

	public SeatReleaseState PendingSeatReleaseState
	{
		get
		{
			lock (_stateLock)
			{
				if (_pendingReleases.Count == 0)
				{
					return SeatReleaseState.None;
				}
				return (!_pendingReleases.Any((PendingSeatRelease e) => e.NeedsAttention)) ? SeatReleaseState.Pending : SeatReleaseState.NeedsAttention;
			}
		}
	}

	public int? OfflineGraceDaysLeft
	{
		get
		{
			if (Status != LicenseStatus.Active)
			{
				return null;
			}
			long num;
			lock (_stateLock)
			{
				num = ((_storedRecord != null) ? _storedRecord.LastValidatedUtcTicks : 0);
			}
			if (num <= 0)
			{
				return null;
			}
			GetTrialAndClockState(out var _, out var _, out var effectiveNow);
			double totalDays = (effectiveNow - new DateTime(num, DateTimeKind.Utc)).TotalDays;
			if (totalDays <= 2.0)
			{
				return null;
			}
			return Math.Max(0, (int)Math.Floor(14.0 - totalDays));
		}
	}

	public CredentialState RecordState
	{
		get
		{
			lock (_stateLock)
			{
				return _recordState;
			}
		}
	}

	public bool PersistencePending
	{
		get
		{
			lock (_stateLock)
			{
				return _pendingRecord != null || _deletionPending;
			}
		}
	}

	public string PersistenceWarning
	{
		get
		{
			return null;
		}
	}

	public event EventHandler LicenseChanged;

	public LicenseService()
	{
		try
		{
			CredentialStore.MigrateLicenseMirror("HykeNotch_LicenseRecord");
			CredentialStore.MigrateLicenseMirror("HykeNotch_LicenseRecord.PendingRelease");
		}
		catch (Exception ex)
		{
			TransactionLogger.Warn("License storage migration pending: " + ex.GetType().Name);
		}
		LoadStoredRecord();
		LoadPendingReleases();
		PersistenceHelper.RegisterExitPreparation("license record", () =>
		{
			try
			{
				RetryPersistence();
			}
			catch (Exception ex2)
			{
				TransactionLogger.Warn("License persistence retry failed: " + ex2.GetType().Name);
			}
		});
	}

	private string GetTrialFilePath()
	{
		string dataDir = AppPaths.DataDir;
		if (!Directory.Exists(dataDir))
		{
			try
			{
				Directory.CreateDirectory(dataDir);
			}
			catch
			{
			}
		}
		return Path.Combine(dataDir, "HykeNotch_Trial.dat");
	}

	private string GetRegistryKeyName()
	{
		return TrialRegistryKeyName();
	}

	private static int _legacyKeyPurged;

	private static string TrialRegistryKeyName()
	{
		PurgeLegacyRegistryKey();
		return "Software\\ModiStudio\\HykeNotch" + (AppPaths.IsSandboxed ? AppPaths.InstanceSuffix : "");
	}

	// Removes the registry key written under the earlier product name so no
	// stale branding stays visible in the registry. Reads and writes now always
	// use the current key; the old one only held inert trial/licence values.
	private static void PurgeLegacyRegistryKey()
	{
		if (Interlocked.Exchange(ref _legacyKeyPurged, 1) != 0)
		{
			return;
		}
		try
		{
			string name = LegacyRegSubKey + (AppPaths.IsSandboxed ? AppPaths.InstanceSuffix : "");
			Registry.CurrentUser.DeleteSubKeyTree(name, throwOnMissingSubKey: false);
		}
		catch (Exception ex)
		{
			TransactionLogger.Warn("Legacy registry key cleanup: " + ex.GetType().Name);
		}
	}

	private void ReadTrialFromRegistry(out long startedTicks, out long lastSeenTicks)
	{
		startedTicks = 0L;
		lastSeenTicks = 0L;
		try
		{
			using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey(GetRegistryKeyName(), writable: false);
			if (registryKey != null)
			{
				object value = registryKey.GetValue("TrialStartedUtcTicks");
				if (value != null)
				{
					long.TryParse(value.ToString(), out startedTicks);
				}
				object value2 = registryKey.GetValue("LastSeenUtcTicks");
				if (value2 != null)
				{
					long.TryParse(value2.ToString(), out lastSeenTicks);
				}
			}
		}
		catch (Exception ex)
		{
			TransactionLogger.Warn("ReadTrialFromRegistry error: " + ex.Message);
		}
	}

	private void ReadTrialFromFile(out long startedTicks, out long lastSeenTicks)
	{
		startedTicks = 0L;
		lastSeenTicks = 0L;
		try
		{
			string trialFilePath = GetTrialFilePath();
			if (!File.Exists(trialFilePath))
			{
				return;
			}
			byte[] array = File.ReadAllBytes(trialFilePath);
			if (array != null && array.Length > 0)
			{
				byte[] bytes = ProtectedData.Unprotect(array, TrialEntropy, DataProtectionScope.CurrentUser);
				string text = Encoding.UTF8.GetString(bytes);
				string[] array2 = text.Split('|');
				if (array2.Length >= 1)
				{
					long.TryParse(array2[0], out startedTicks);
				}
				if (array2.Length >= 2)
				{
					long.TryParse(array2[1], out lastSeenTicks);
				}
			}
		}
		catch (Exception ex)
		{
			TransactionLogger.Warn("ReadTrialFromFile error: " + ex.Message);
		}
	}

	private void WriteTrialData(long startedTicks, long lastSeenTicks)
	{
		try
		{
			using RegistryKey registryKey = Registry.CurrentUser.CreateSubKey(GetRegistryKeyName());
			if (registryKey != null)
			{
				registryKey.SetValue("TrialStartedUtcTicks", startedTicks.ToString(), RegistryValueKind.String);
				registryKey.SetValue("LastSeenUtcTicks", lastSeenTicks.ToString(), RegistryValueKind.String);
			}
		}
		catch (Exception ex)
		{
			TransactionLogger.Warn("WriteTrialRegistry error: " + ex.Message);
		}
		try
		{
			string trialFilePath = GetTrialFilePath();
			string s = startedTicks + "|" + lastSeenTicks;
			byte[] bytes = Encoding.UTF8.GetBytes(s);
			byte[] content = ProtectedData.Protect(bytes, TrialEntropy, DataProtectionScope.CurrentUser);
			PersistenceHelper.WriteBytesOrThrow(trialFilePath, content);
		}
		catch (Exception ex2)
		{
			TransactionLogger.Warn("WriteTrialFile error: " + ex2.Message);
		}
	}

	public void GetTrialAndClockState(out long startedUtcTicks, out long lastSeenUtcTicks, out DateTime effectiveNow)
	{
		lock (_stateLock)
		{
			ReadTrialFromRegistry(out var startedTicks, out var lastSeenTicks);
			ReadTrialFromFile(out var startedTicks2, out var lastSeenTicks2);
			if (startedTicks > 0 && startedTicks2 > 0)
			{
				startedUtcTicks = Math.Min(startedTicks, startedTicks2);
			}
			else if (startedTicks > 0)
			{
				startedUtcTicks = startedTicks;
			}
			else if (startedTicks2 > 0)
			{
				startedUtcTicks = startedTicks2;
			}
			else
			{
				startedUtcTicks = 0L;
			}
			lastSeenUtcTicks = Math.Max(lastSeenTicks, lastSeenTicks2);
			DateTime? sessionServerNowUtc = TrialServer.SessionServerNowUtc;
			DateTime dateTime = sessionServerNowUtc ?? TrialServer.LocalClock();
			if (!sessionServerNowUtc.HasValue && lastSeenUtcTicks > 0 && dateTime.Ticks < lastSeenUtcTicks - TimeSpan.FromHours(1.0).Ticks)
			{
				TransactionLogger.Warn("Clock rollback detected (>1h). Using LastSeen timestamp for trial and grace calculations.");
				effectiveNow = new DateTime(lastSeenUtcTicks, DateTimeKind.Utc);
			}
			else
			{
				effectiveNow = dateTime;
				if (sessionServerNowUtc.HasValue || dateTime.Ticks > lastSeenUtcTicks)
				{
					lastSeenUtcTicks = dateTime.Ticks;
				}
			}
			long ticks = TimeSpan.FromMinutes(5.0).Ticks;
			bool flag = startedTicks != startedUtcTicks || startedTicks2 != startedUtcTicks || lastSeenTicks > lastSeenUtcTicks || lastSeenTicks2 > lastSeenUtcTicks || lastSeenTicks < lastSeenUtcTicks - ticks || lastSeenTicks2 < lastSeenUtcTicks - ticks;
			if (startedUtcTicks > 0 && flag)
			{
				WriteTrialData(startedUtcTicks, lastSeenUtcTicks);
			}
		}
	}

	public void StartTrial()
	{
		bool flag = false;
		lock (_stateLock)
		{
			GetTrialAndClockState(out var startedUtcTicks, out var _, out var _);
			if (startedUtcTicks > 0)
			{
				EnsureTrialAnchor();
				return;
			}
			if (!TrialServer.Enabled)
			{
				long ticks = TrialServer.LocalClock().Ticks;
				WriteTrialData(ticks, ticks);
				flag = true;
			}
		}
		EnsureTrialAnchor();
		if (flag)
		{
			NotifyLicenseChanged();
		}
	}

	public void CheckTrialNow()
	{
		EnsureTrialAnchor();
		TrialServer.RetryNow();
	}

	private void GetTrialWindow(out long startedUtcTicks, out DateTime now)
	{
		GetTrialAndClockState(out startedUtcTicks, out var lastSeenUtcTicks, out now);
		SignedTrialAnchor current = TrialServer.Current;
		if (current == null)
		{
			if (TrialServer.Enabled)
			{
				startedUtcTicks = 0L;
			}
			return;
		}
		long num = startedUtcTicks;
		startedUtcTicks = TrialServer.FromUnixMs(current.TrialStartMs).Ticks;
		DateTime? sessionServerNowUtc = TrialServer.SessionServerNowUtc;
		if (sessionServerNowUtc.HasValue)
		{
			now = sessionServerNowUtc.Value;
			_trialClock.Restart(TrialClockMs(now));
		}
		else
		{
			long ms = Math.Max(current.ServerTimeMs, _trialClock.FloorMs(current.ServerTimeMs));
			DateTime dateTime = TrialServer.FromUnixMs(ms);
			if (lastSeenUtcTicks > dateTime.Ticks)
			{
				dateTime = new DateTime(lastSeenUtcTicks, DateTimeKind.Utc);
			}
			if (dateTime > now)
			{
				now = dateTime;
			}
		}
		if (num != startedUtcTicks)
		{
			lock (_stateLock)
			{
				WriteTrialData(startedUtcTicks, now.Ticks);
			}
		}
	}

	private static long TrialClockMs(DateTime utc)
	{
		return (long)(utc - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;
	}

	private void EnsureTrialAnchor()
	{
		if (!HasStoredKey && TrialServer.Enabled)
		{
			TrialServer.EnsureSyncInBackground(() => !HasStoredKey, () =>
			{
				AlignLocalTrialWithAnchor();
				NotifyLicenseChanged();
			}, () =>
			{
				NotifyLicenseChanged();
			});
		}
	}

	internal void AlignLocalTrialWithAnchor()
	{
		SignedTrialAnchor current = TrialServer.Current;
		DateTime? sessionServerNowUtc = TrialServer.SessionServerNowUtc;
		if (current != null && sessionServerNowUtc.HasValue)
		{
			lock (_stateLock)
			{
				WriteTrialData(TrialServer.FromUnixMs(current.TrialStartMs).Ticks, sessionServerNowUtc.Value.Ticks);
			}
			_trialClock.Restart(TrialClockMs(sessionServerNowUtc.Value));
		}
	}

	private void LoadPendingReleases()
	{
		CredentialResult credentialResult = CredentialStore.Read(ReleaseTarget);
		_releaseStoreState = credentialResult.State;
		if (string.IsNullOrEmpty(credentialResult.Value))
		{
			return;
		}
		try
		{
			PendingSeatReleaseList pendingSeatReleaseList = new JavaScriptSerializer().Deserialize<PendingSeatReleaseList>(credentialResult.Value);
			if (pendingSeatReleaseList != null && pendingSeatReleaseList.Entries != null)
			{
				_pendingReleases = pendingSeatReleaseList.Entries.Where((PendingSeatRelease e) => e != null && !string.IsNullOrEmpty(e.LicenseKey) && !string.IsNullOrEmpty(e.InstanceId)).ToList();
			}
		}
		catch (Exception ex)
		{
			TransactionLogger.Warn("Pending seat-release record is unreadable (" + ex.GetType().Name + "); it was kept.");
			_releaseStoreState = CredentialState.Corrupt;
		}
	}

	private bool StorePendingReleases(List<PendingSeatRelease> list)
	{
		CredentialResult credentialResult = ((list.Count == 0) ? CredentialStore.Delete(ReleaseTarget) : CredentialStore.Save(ReleaseTarget, new JavaScriptSerializer().Serialize(new PendingSeatReleaseList
		{
			Entries = list
		})));
		if (credentialResult.Committed)
		{
			_releaseStoreState = ((list.Count != 0) ? credentialResult.State : CredentialState.Absent);
		}
		return credentialResult.Committed;
	}

	private void LoadStoredRecord()
	{
		CredentialResult credentialResult = CredentialStore.Read("HykeNotch_LicenseRecord");
		_recordState = credentialResult.State;
		_storedRecord = null;
		if (string.IsNullOrEmpty(credentialResult.Value))
		{
			return;
		}
		try
		{
			_storedRecord = new JavaScriptSerializer().Deserialize<StoredLicenseRecord>(credentialResult.Value);
			if (_storedRecord == null)
			{
				throw new InvalidDataException("Empty license record.");
			}
		}
		catch (Exception ex)
		{
			TransactionLogger.Warn("Stored license record is unreadable (" + ex.GetType().Name + "); it was kept for recovery.");
			_storedRecord = null;
			_recordState = CredentialState.Corrupt;
		}
	}

	private CredentialResult PersistStoredRecord(StoredLicenseRecord record)
	{
		CredentialResult credentialResult = CredentialStore.Save("HykeNotch_LicenseRecord", new JavaScriptSerializer().Serialize(record));
		if (credentialResult.Committed)
		{
			_storedRecord = record;
			_pendingRecord = null;
			_deletionPending = false;
			_recordState = credentialResult.State;
		}
		return credentialResult;
	}

	private CredentialResult ClearStoredRecord()
	{
		_storedRecord = null;
		_pendingRecord = null;
		CredentialResult credentialResult = CredentialStore.Delete("HykeNotch_LicenseRecord");
		_deletionPending = !credentialResult.Committed;
		_recordState = ((!credentialResult.Committed) ? credentialResult.State : CredentialState.Absent);
		return credentialResult;
	}

	public CredentialResult RetryPersistence()
	{
		lock (_stateLock)
		{
			if (_releaseListDirty)
			{
				_releaseListDirty = !StorePendingReleases(_pendingReleases);
			}
			if (_pendingRecord != null)
			{
				return PersistStoredRecord(_pendingRecord);
			}
			if (_deletionPending)
			{
				return ClearStoredRecord();
			}
			CredentialResult credentialResult = CredentialStore.Reconcile("HykeNotch_LicenseRecord");
			if (_storedRecord == null && (_recordState == CredentialState.Unavailable || _recordState == CredentialState.Corrupt || _recordState == CredentialState.Degraded))
			{
				LoadStoredRecord();
			}
			else if (credentialResult.State != CredentialState.Failed)
			{
				_recordState = credentialResult.State;
			}
			return credentialResult;
		}
	}

	private void NotifyLicenseChanged()
	{
		EventHandler licenseChanged = LicenseChanged;
		if (licenseChanged != null)
		{
			try
			{
				licenseChanged(this, EventArgs.Empty);
			}
			catch
			{
			}
		}
	}
}
