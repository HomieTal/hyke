using System;
using System.Buffers;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.Server.Kestrel.Core.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using QRCoder;
using WindowsBuddy.Tools.Drop;

namespace Vayli.Drop;

public sealed class DropSession : IAsyncDisposable
{
	private sealed class Upload
	{
		public required string Id;

		public required string Name;

		public required string Temp;

		public long Size;

		public long Committed;

		public long BatchDone;

		public long BatchTotal;

		public int Index;

		public int Count;

		public bool Finished;

		public readonly SemaphoreSlim Gate = new SemaphoreSlim(1);
	}

	private sealed class Meter
	{
		private readonly Stopwatch watch = Stopwatch.StartNew();

		private readonly Queue<(double At, long Bytes)> samples = new Queue<(double, long)>();

		private double lastEmit = -1.0;

		private long lastBytes = -1L;

		public double Rate { get; private set; }

		public bool Sample(long bytes, bool force)
		{
			lock (samples)
			{
				double totalSeconds = watch.Elapsed.TotalSeconds;
				if (lastBytes >= 0 && bytes < lastBytes)
				{
					samples.Clear();
				}
				lastBytes = bytes;
				samples.Enqueue((totalSeconds, bytes));
				while (samples.Count > 2 && totalSeconds - samples.Peek().At > 4.0)
				{
					samples.Dequeue();
				}
				(double, long) tuple = samples.Peek();
				if (totalSeconds - tuple.Item1 > 0.05)
				{
					Rate = Math.Max(0.0, (double)(bytes - tuple.Item2) / (totalSeconds - tuple.Item1));
				}
				if (!force && totalSeconds - lastEmit < 0.25)
				{
					return false;
				}
				lastEmit = totalSeconds;
				return true;
			}
		}
	}

	private sealed class Coverage
	{
		private readonly List<(long Start, long End)> spans = new List<(long, long)>();

		private long covered;

		public long Covered => Interlocked.Read(in covered);

		public void Add(long start, long end)
		{
			if (end <= start)
			{
				return;
			}
			lock (spans)
			{
				int i;
				for (i = 0; i < spans.Count && spans[i].End < start; i++)
				{
				}
				while (i < spans.Count && spans[i].Start <= end)
				{
					start = Math.Min(start, spans[i].Start);
					end = Math.Max(end, spans[i].End);
					spans.RemoveAt(i);
				}
				spans.Insert(i, (start, end));
				long num = 0L;
				foreach (var span in spans)
				{
					num += span.End - span.Start;
				}
				Interlocked.Exchange(ref covered, num);
			}
		}
	}

	private sealed record SharedFile(string Path, string Name, long Size, bool Directory = false);

	public const long MaxFileSize = 68719476736L;

	public const int ChunkSize = 8388608;

	public const int MaxChunk = 16777216;

	public const int PortMin = 51380;

	public const int PortMax = 51389;

	public static readonly TimeSpan StallLimit = TimeSpan.FromMinutes(5L);

	private readonly TaskCompletionSource finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

	private readonly DropConfig config;

	private readonly Func<DateTimeOffset> clock;

	private readonly bool testMode;

	private readonly List<SharedFile> files = new List<SharedFile>();

	private readonly Coverage[] delivered;

	private readonly long sendTotal;

	private readonly ConcurrentDictionary<string, Upload> uploads = new ConcurrentDictionary<string, Upload>();

	private readonly SemaphoreSlim legacyUpload = new SemaphoreSlim(1);

	private readonly CancellationTokenSource lifetime = new CancellationTokenSource();

	private readonly Meter meter = new Meter();

	private WebApplication? app;

	private Timer? watchdog;

	private int stopped;

	private int started;

	private int sent;

	private int inFlight;

	private int pinFailures;

	private int uploadCount;

	private int expired;

	private long lastActivity;

	private long zipBytes;

	private string? origin;

	public const long MaxThumbSize = 31457280L;

	private static readonly Dictionary<string, string> Types = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
	{
		[".jpg"] = "image/jpeg",
		[".jpeg"] = "image/jpeg",
		[".png"] = "image/png",
		[".gif"] = "image/gif",
		[".webp"] = "image/webp",
		[".bmp"] = "image/bmp",
		[".avif"] = "image/avif",
		[".heic"] = "image/heic",
		[".heif"] = "image/heif",
		[".svg"] = "image/svg+xml",
		[".pdf"] = "application/pdf",
		[".mp4"] = "video/mp4",
		[".m4v"] = "video/mp4",
		[".mov"] = "video/quicktime",
		[".webm"] = "video/webm",
		[".mkv"] = "video/x-matroska",
		[".mp3"] = "audio/mpeg",
		[".m4a"] = "audio/mp4",
		[".wav"] = "audio/wav",
		[".zip"] = "application/zip",
		[".7z"] = "application/x-7z-compressed",
		[".rar"] = "application/vnd.rar",
		[".txt"] = "text/plain; charset=utf-8",
		[".csv"] = "text/csv; charset=utf-8",
		[".doc"] = "application/msword",
		[".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
		[".xls"] = "application/vnd.ms-excel",
		[".xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
		[".ppt"] = "application/vnd.ms-powerpoint",
		[".pptx"] = "application/vnd.openxmlformats-officedocument.presentationml.presentation",
		[".apk"] = "application/vnd.android.package-archive"
	};

	public string Token { get; } = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();

	public string Pin { get; }

	public string Url { get; private set; } = "";

	public DateTimeOffset Expires { get; }

	public TimeSpan IdleGrace { get; }

	public bool TransferStarted => Volatile.Read(in started) != 0;

	public Task Completion => finished.Task;

	private bool Open
	{
		get
		{
			if (Volatile.Read(in stopped) == 0)
			{
				if (!TransferStarted)
				{
					return clock() < Expires;
				}
				return true;
			}
			return false;
		}
	}

	public DropSession(DropConfig config, Func<DateTimeOffset>? clock = null, bool testMode = false)
	{
		this.config = config;
		this.clock = clock ?? ((Func<DateTimeOffset>)(() => DateTimeOffset.UtcNow));
		this.testMode = testMode;
		Expires = this.clock().AddSeconds((config.StartSeconds > 0) ? config.StartSeconds : 600);
		IdleGrace = TimeSpan.FromSeconds((config.IdleSeconds > 0) ? config.IdleSeconds : 60);
		Pin = (config.UsePin ? RandomNumberGenerator.GetInt32(0, 10000).ToString("D4") : "");
		string[] array = config.Files;
		foreach (string path in array)
		{
			AddShare(Path.GetFullPath(path), Path.GetFileName(Path.TrimEndingDirectorySeparator(path)));
		}
		if (files.Count > 10000)
		{
			throw new IOException("Too many files.");
		}
		delivered = files.Select((SharedFile _) => new Coverage()).ToArray();
		sendTotal = files.Where((SharedFile f) => !f.Directory).Sum((SharedFile f) => f.Size);
	}

	private void AddShare(string path, string name)
	{
		if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
		{
			throw new IOException("Linked files cannot be shared.");
		}
		if (Directory.Exists(path))
		{
			files.Add(new SharedFile(path, name + "/", 0L, Directory: true));
			foreach (string item in Directory.EnumerateFileSystemEntries(path))
			{
				AddShare(item, name + "/" + Path.GetFileName(item));
			}
		}
		else
		{
			files.Add(new SharedFile(path, name, new FileInfo(path).Length));
		}
		if (files.Count > 10000)
		{
			throw new IOException("Too many files.");
		}
	}

	public async Task StartAsync()
	{
		IPAddress ip = IPAddress.Parse(config.Address);
		if (!DropNetwork.IsPrivate(ip) && (!testMode || !IPAddress.IsLoopback(ip)))
		{
			throw new InvalidOperationException();
		}
		int port = ((!testMode) ? 51380 : 0);
		while (true)
		{
			WebApplicationBuilder webApplicationBuilder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
			{
				Args = Array.Empty<string>(),
				ContentRootPath = AppContext.BaseDirectory
			});
			webApplicationBuilder.Logging.ClearProviders();
			int listen = port;
			webApplicationBuilder.WebHost.ConfigureKestrel((KestrelServerOptions k) =>
			{
				k.AddServerHeader = false;
				k.Listen(ip, listen);
				k.Limits.MaxRequestBodySize = 68719476736L;
				k.Limits.MaxConcurrentConnections = 32L;
				k.Limits.MaxRequestHeadersTotalSize = 8192;
				k.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(30L);
				k.Limits.KeepAliveTimeout = TimeSpan.FromMinutes(2L);
			});
			app = webApplicationBuilder.Build();
			app.Run(Handle);
			try
			{
				await app.StartAsync();
			}
			catch (IOException) when (!testMode && port < 51389)
			{
				await app.DisposeAsync();
				app = null;
				goto IL_0234;
			}
			break;
			IL_0234:
			port++;
		}
		origin = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>().Addresses.Single();
		Url = origin + "/" + Token;
		using QRCodeData data = QRCodeGenerator.GenerateQrCode(Url, QRCodeGenerator.ECCLevel.M);
		using PngByteQRCode pngByteQRCode = new PngByteQRCode(data);
		Program.Emit(new
		{
			kind = "ready",
			url = Url,
			pin = Pin,
			qr = Convert.ToBase64String(pngByteQRCode.GetGraphic(8)),
			message = "Waiting for phone…"
		});
		watchdog = new Timer((object? _) =>
		{
			Watch();
		}, null, TimeSpan.FromSeconds(1L), TimeSpan.FromSeconds(1L));
		NetworkChange.NetworkAddressChanged += NetworkChanged;
	}

	private void NetworkChanged(object? sender, EventArgs e)
	{
		if (!testMode)
		{
			Stop();
		}
	}

	public bool Authorize(string path)
	{
		if (Open)
		{
			if (!(path == "/" + Token))
			{
				return path.StartsWith("/" + Token + "/", StringComparison.Ordinal);
			}
			return true;
		}
		return false;
	}

	private void Touch()
	{
		Interlocked.Exchange(ref lastActivity, clock().UtcTicks);
	}

	private void MarkStarted()
	{
		Touch();
		Interlocked.Exchange(ref started, 1);
	}

	internal void Watch()
	{
		if (Volatile.Read(in stopped) != 0)
		{
			return;
		}
		DateTimeOffset dateTimeOffset = clock();
		if (!TransferStarted)
		{
			if (dateTimeOffset >= Expires)
			{
				Expire();
			}
		}
		else if (!(dateTimeOffset - new DateTimeOffset(Interlocked.Read(in lastActivity), TimeSpan.Zero) < ((Volatile.Read(in inFlight) > 0) ? StallLimit : IdleGrace)))
		{
			if (config.Receive && Volatile.Read(in uploadCount) > 0)
			{
				Sent(TimeSpan.Zero);
			}
			else
			{
				Expire();
			}
		}
	}

	private void Expire()
	{
		if (Volatile.Read(in stopped) == 0 && Interlocked.Exchange(ref expired, 1) == 0)
		{
			Program.Emit(new
			{
				kind = "expired",
				message = (TransferStarted ? "Session ended" : "Session expired")
			});
			Stop();
		}
	}

	private async Task Handle(HttpContext c)
	{
		c.Response.Headers.CacheControl = "no-store";
		c.Response.Headers["Referrer-Policy"] = "no-referrer";
		c.Response.Headers["X-Content-Type-Options"] = "nosniff";
		c.Response.Headers["Content-Security-Policy"] = "default-src 'none'; style-src 'unsafe-inline'; script-src 'unsafe-inline'; connect-src 'self'; img-src 'self' data: blob:; font-src data:; base-uri 'none'; form-action 'self'; frame-ancestors 'none'";
		string text = c.Request.Path.Value ?? "";
		if (!Open)
		{
			c.Response.StatusCode = 404;
			Expire();
			return;
		}
		if (!testMode && !DropNetwork.GetAdapters().Any((DropAdapter a) => a.Private && a.Address == config.Address))
		{
			c.Response.StatusCode = 404;
			Stop();
			return;
		}
		if (!Authorize(text) || (!DropNetwork.IsPrivate(c.Connection.RemoteIpAddress) && (!testMode || !IPAddress.IsLoopback(c.Connection.RemoteIpAddress))) || c.Request.Host.Value != new Uri(origin).Authority)
		{
			c.Response.StatusCode = 404;
			return;
		}
		string text2 = text.Substring(Token.Length + 1);
		string method = c.Request.Method;
		bool flag = HttpMethods.IsGet(method) || HttpMethods.IsHead(method);
		if ((text2 == "/status") & flag)
		{
			await WriteJson(c, Status());
			return;
		}
		if (TransferStarted)
		{
			Touch();
		}
		if (text2 == "" && HttpMethods.IsGet(method))
		{
			Program.Emit(new
			{
				kind = "status",
				message = "Connected"
			});
			c.Response.ContentType = "text/html; charset=utf-8";
			await c.Response.WriteAsync(PhonePage.Render(config, files.Select((SharedFile f) => new
			{
				name = f.Name,
				size = f.Size,
				directory = f.Directory,
				kind = FileKind(f)
			}).ToArray(), Environment.MachineName, (int)Math.Max(0.0, (Expires - clock()).TotalSeconds), TransferStarted));
			return;
		}
		if ((HttpMethods.IsPost(method) || HttpMethods.IsPut(method)) && (c.Request.Headers.Origin != origin || c.Request.Headers["X-Vayli-Drop"] != "1"))
		{
			c.Response.StatusCode = 403;
			return;
		}
		try
		{
			if (config.Receive && text2.StartsWith("/upload", StringComparison.Ordinal))
			{
				await HandleUpload(c, text2, method);
				return;
			}
			if (text2 == "/finish" && HttpMethods.IsPost(method) && ((config.Receive && uploadCount > 0) || config.Text != null))
			{
				await c.Response.WriteAsync("Done");
				await c.Response.CompleteAsync();
				Sent(TimeSpan.Zero);
				return;
			}
			if ((!config.Receive && config.Text == null) & flag)
			{
				if (text2 == "/all" && files.Count > 0)
				{
					await ServeZip(c);
					return;
				}
				bool flag2 = text2.StartsWith("/thumb/", StringComparison.Ordinal);
				bool flag3 = text2.StartsWith("/view/", StringComparison.Ordinal);
				if ((flag2 | flag3) && int.TryParse(text2.Substring(flag2 ? 7 : 6), NumberStyles.None, CultureInfo.InvariantCulture, out var result) && result < files.Count)
				{
					SharedFile sharedFile = files[result];
					string text3 = FileKind(sharedFile);
					if (sharedFile.Directory || ((!flag2) ? (text3 != "image" && text3 != "pdf" && text3 != "video") : (text3 != "image" || sharedFile.Size > 31457280)))
					{
						c.Response.StatusCode = 404;
						return;
					}
					c.Response.Headers["Content-Security-Policy"] = "default-src 'none'; img-src 'self'; media-src 'self'; object-src 'self'; style-src 'unsafe-inline'; frame-ancestors 'none'";
					await ServeFile(c, result, "inline", deliver: false, flag3);
					return;
				}
				if (text2.StartsWith("/file/", StringComparison.Ordinal) && int.TryParse(text2.Substring(6), NumberStyles.None, CultureInfo.InvariantCulture, out var result2) && result2 < files.Count && !files[result2].Directory)
				{
					await ServeFile(c, result2, "attachment", deliver: true, activity: true);
					return;
				}
			}
			c.Response.StatusCode = 404;
		}
		catch (Exception ex) when (ex is IOException || ex is OperationCanceledException || ex is UnauthorizedAccessException || ex is Microsoft.AspNetCore.Http.BadHttpRequestException)
		{
			if (!c.Response.HasStarted)
			{
				c.Response.StatusCode = 400;
			}
			else
			{
				c.Abort();
			}
			if (Volatile.Read(in stopped) == 0)
			{
				Program.Emit(new
				{
					kind = "status",
					message = "Connection interrupted · resuming…"
				});
			}
		}
	}

	private static void Relax(HttpContext c)
	{
		IHttpMinRequestBodyDataRateFeature httpMinRequestBodyDataRateFeature = c.Features.Get<IHttpMinRequestBodyDataRateFeature>();
		if (httpMinRequestBodyDataRateFeature != null)
		{
			httpMinRequestBodyDataRateFeature.MinDataRate = null;
		}
		IHttpMinResponseDataRateFeature httpMinResponseDataRateFeature = c.Features.Get<IHttpMinResponseDataRateFeature>();
		if (httpMinResponseDataRateFeature != null)
		{
			httpMinResponseDataRateFeature.MinDataRate = null;
		}
	}

	private async Task ServeFile(HttpContext c, int index, string disposition, bool deliver, bool activity)
	{
		SharedFile f = files[index];
		await using FileStream input = OpenShared(f);
		DateTime lastWriteTimeUtc = File.GetLastWriteTimeUtc(f.Path);
		string text = "\"" + f.Size.ToString("x", CultureInfo.InvariantCulture) + "-" + lastWriteTimeUtc.Ticks.ToString("x", CultureInfo.InvariantCulture) + "\"";
		string text2 = lastWriteTimeUtc.ToString("R", CultureInfo.InvariantCulture);
		c.Response.ContentType = ContentType(f.Name);
		c.Response.Headers.ContentDisposition = Disposition(disposition, Path.GetFileName(f.Name));
		c.Response.Headers.AcceptRanges = "bytes";
		c.Response.Headers.ETag = text;
		c.Response.Headers.LastModified = text2;
		(long, long)? tuple = ParseRange(c.Request.Headers.Range.ToString(), c.Request.Headers.IfRange.ToString(), f.Size, text, text2, out var unsatisfiable);
		if (unsatisfiable)
		{
			c.Response.StatusCode = 416;
			c.Response.Headers.ContentRange = "bytes */" + f.Size;
			return;
		}
		long num = tuple?.Item1 ?? 0;
		long num2 = ((!tuple.HasValue) ? f.Size : (tuple.Value.Item2 - tuple.Value.Item1 + 1));
		if (tuple.HasValue)
		{
			c.Response.StatusCode = 206;
			c.Response.Headers.ContentRange = "bytes " + tuple.Value.Item1 + "-" + tuple.Value.Item2 + "/" + f.Size;
		}
		c.Response.ContentLength = num2;
		if (HttpMethods.IsHead(c.Request.Method))
		{
			return;
		}
		Relax(c);
		if (activity)
		{
			MarkStarted();
		}
		input.Seek(num, SeekOrigin.Begin);
		long at = num;
		Interlocked.Increment(ref inFlight);
		try
		{
			await Copy(input, c.Response.Body, num2, c.RequestAborted, (long n) =>
			{
				if (deliver)
				{
					delivered[index].Add(at, at + n);
					ReportSend(f.Name);
				}
				at += n;
			});
			await c.Response.CompleteAsync();
		}
		finally
		{
			Interlocked.Decrement(ref inFlight);
			Touch();
		}
		if (deliver && AllDelivered())
		{
			ReportSend(f.Name, force: true);
			Sent(TimeSpan.FromSeconds(1.5));
		}
	}

	private bool AllDelivered()
	{
		for (int i = 0; i < files.Count; i++)
		{
			if (!files[i].Directory && delivered[i].Covered < files[i].Size)
			{
				return false;
			}
		}
		return true;
	}

	public static (long Start, long End)? ParseRange(string? header, string? ifRange, long size, string etag, string lastModified, out bool unsatisfiable)
	{
		unsatisfiable = false;
		if (string.IsNullOrEmpty(header) || size == 0L || !header.StartsWith("bytes=", StringComparison.OrdinalIgnoreCase))
		{
			return null;
		}
		if (!string.IsNullOrEmpty(ifRange) && ifRange != etag && ifRange != lastModified)
		{
			return null;
		}
		string text = header.Substring(6).Trim();
		int num = text.IndexOf('-');
		if (text.Contains(',') || num < 0)
		{
			return null;
		}
		string text2 = text.Substring(0, num).Trim();
		string text3 = text.Substring(num + 1).Trim();
		long result2;
		long num2;
		if (text2.Length == 0)
		{
			if (!long.TryParse(text3, NumberStyles.None, CultureInfo.InvariantCulture, out var result))
			{
				return null;
			}
			if (result == 0L)
			{
				unsatisfiable = true;
				return null;
			}
			result2 = Math.Max(0L, size - result);
			num2 = size - 1;
		}
		else
		{
			if (!long.TryParse(text2, NumberStyles.None, CultureInfo.InvariantCulture, out result2))
			{
				return null;
			}
			if (text3.Length == 0)
			{
				num2 = size - 1;
			}
			else
			{
				if (!long.TryParse(text3, NumberStyles.None, CultureInfo.InvariantCulture, out num2))
				{
					return null;
				}
				num2 = Math.Min(num2, size - 1);
			}
			if (result2 >= size || num2 < result2)
			{
				unsatisfiable = true;
				return null;
			}
		}
		return (result2, num2);
	}

	private async Task ServeZip(HttpContext c)
	{
		c.Response.ContentType = "application/zip";
		c.Response.Headers.ContentDisposition = Disposition("attachment", "Hyke Notch Drop.zip");
		c.Features.Get<IHttpBodyControlFeature>().AllowSynchronousIO = true;
		Relax(c);
		MarkStarted();
		Interlocked.Increment(ref inFlight);
		try
		{
			Interlocked.Exchange(ref zipBytes, 0L);
			HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			using (ZipArchive zip = new ZipArchive(c.Response.Body, ZipArchiveMode.Create, leaveOpen: true))
			{
				foreach (SharedFile f in files)
				{
					if (f.Directory)
					{
						zip.CreateEntry(f.Name);
						continue;
					}
					string text = f.Name;
					int num = 2;
					while (!names.Add(text))
					{
						text = Path.GetFileNameWithoutExtension(f.Name) + " (" + num++ + ")" + Path.GetExtension(f.Name);
					}
					await using FileStream input = OpenShared(f);
					using Stream output = zip.CreateEntry(text, CompressionLevel.NoCompression).Open();
					await Copy(input, output, f.Size, c.RequestAborted, (long n) =>
					{
						Interlocked.Add(ref zipBytes, n);
						ReportZip(f.Name);
					});
				}
			}
			await c.Response.CompleteAsync();
		}
		finally
		{
			Interlocked.Decrement(ref inFlight);
			Touch();
		}
		ReportZip("Hyke Notch Drop.zip", force: true);
		Sent(TimeSpan.FromSeconds(1.5));
	}

	private bool PinOk(HttpContext c)
	{
		if (Pin.Length == 0 || c.Request.Headers["X-Drop-Pin"] == Pin)
		{
			return true;
		}
		c.Response.StatusCode = 403;
		if (Interlocked.Increment(ref pinFailures) >= 5)
		{
			Stop();
		}
		return false;
	}

	private static long Header(HttpContext c, string name, long fallback = -1L)
	{
		if (!long.TryParse(c.Request.Headers[name].ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out var result))
		{
			return fallback;
		}
		return result;
	}

	private async Task HandleUpload(HttpContext c, string route, string method)
	{
		if (route == "/upload" && HttpMethods.IsPut(method))
		{
			await LegacyUpload(c);
			return;
		}
		if (route == "/upload/start" && HttpMethods.IsPost(method))
		{
			if (!PinOk(c))
			{
				return;
			}
			long num = Header(c, "X-File-Size", -1L);
			if (Volatile.Read(in uploadCount) >= 1000 || Enumerable.Count(uploads, (KeyValuePair<string, Upload> keyValuePair) => !keyValuePair.Value.Finished) >= 4 || num < 0 || num > 68719476736L)
			{
				c.Response.StatusCode = 413;
				return;
			}
			Directory.CreateDirectory(config.SaveFolder);
			if ((File.GetAttributes(config.SaveFolder) & FileAttributes.ReparsePoint) != 0)
			{
				throw new IOException();
			}
			if (new DriveInfo(Path.GetPathRoot(Path.GetFullPath(config.SaveFolder))).AvailableFreeSpace < num + 67108864)
			{
				c.Response.StatusCode = 507;
				return;
			}
			string text = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
			Upload upload = new Upload
			{
				Id = text,
				Name = SanitizeName(Uri.UnescapeDataString(c.Request.Headers["X-File-Name"].ToString())),
				Temp = Path.Combine(config.SaveFolder, ".vayli-" + text + ".part"),
				Size = num,
				Index = (int)Header(c, "X-Batch-Index", 0L),
				Count = (int)Math.Max(1L, Header(c, "X-Batch-Count", 1L)),
				BatchDone = Math.Max(0L, Header(c, "X-Batch-Done", 0L)),
				BatchTotal = Math.Max(num, Header(c, "X-Batch-Total", num))
			};
			using (new FileStream(upload.Temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
			{
			}
			uploads[text] = upload;
			MarkStarted();
			ReportReceive(upload);
			await WriteJson(c, new
			{
				id = text,
				offset = 0L,
				chunk = 8388608
			});
			return;
		}
		string text2 = (route.StartsWith("/upload/", StringComparison.Ordinal) ? route.Substring(8) : "");
		bool finish = text2.EndsWith("/finish", StringComparison.Ordinal);
		if (finish)
		{
			string text3 = text2;
			text2 = text3.Substring(0, text3.Length - 7);
		}
		if (!uploads.TryGetValue(text2, out Upload u) || u.Finished)
		{
			c.Response.StatusCode = 404;
		}
		else if (HttpMethods.IsGet(method))
		{
			await WriteJson(c, new
			{
				offset = Interlocked.Read(in u.Committed),
				size = u.Size
			});
		}
		else
		{
			if (!PinOk(c))
			{
				return;
			}
			if (await u.Gate.WaitAsync(0))
			{
				try
				{
					if (finish && HttpMethods.IsPost(method))
					{
						await FinishUpload(c, u);
					}
					else if (!HttpMethods.IsPut(method))
					{
						c.Response.StatusCode = 404;
					}
					else
					{
						long num2 = Header(c, "X-Offset", -1L);
						long num3 = c.Request.ContentLength ?? (-1);
						if (num3 < 0 || num3 > 16777216 || num2 + num3 > u.Size)
						{
							c.Response.StatusCode = 413;
						}
						else if (num2 != u.Committed)
						{
							c.Response.StatusCode = 409;
							await WriteJson(c, new
							{
								offset = u.Committed
							});
						}
						else
						{
							Relax(c);
							Interlocked.Increment(ref inFlight);
							try
							{
								await using FileStream output = new FileStream(u.Temp, FileMode.Open, FileAccess.Write, FileShare.None, 1, FileOptions.Asynchronous);
								output.Seek(u.Committed, SeekOrigin.Begin);
								try
								{
									await Copy(c.Request.Body, output, num3, c.RequestAborted, (long n) =>
									{
										Interlocked.Add(ref u.Committed, n);
										ReportReceive(u);
									});
								}
								finally
								{
									await output.FlushAsync(CancellationToken.None);
								}
							}
							finally
							{
								Interlocked.Decrement(ref inFlight);
								Touch();
							}
							await WriteJson(c, new
							{
								offset = u.Committed
							});
						}
					}
					return;
				}
				finally
				{
					u.Gate.Release();
				}
			}
			c.Response.StatusCode = 409;
			await WriteJson(c, new
			{
				offset = Interlocked.Read(in u.Committed)
			});
		}
	}

	private async Task FinishUpload(HttpContext c, Upload u)
	{
		string expected = c.Request.Headers["X-Sha256"].ToString().Trim().ToLowerInvariant();
		if (u.Committed != u.Size || new FileInfo(u.Temp).Length != u.Size)
		{
			c.Response.StatusCode = 409;
			await WriteJson(c, new
			{
				offset = u.Committed
			});
			return;
		}
		Program.Emit(new
		{
			kind = "status",
			message = "Verifying " + u.Name + "…"
		});
		Interlocked.Increment(ref inFlight);
		string text;
		try
		{
			text = await Sha256Of(u.Temp, c.RequestAborted);
		}
		finally
		{
			Interlocked.Decrement(ref inFlight);
			Touch();
		}
		Upload value;
		if (expected.Length != 64 || text != expected)
		{
			u.Finished = true;
			uploads.TryRemove(u.Id, out value);
			TryDelete(u.Temp);
			c.Response.StatusCode = 422;
			await WriteJson(c, new
			{
				error = "checksum"
			});
		}
		else
		{
			string path = MoveUnique(u.Temp, config.SaveFolder, u.Name);
			u.Finished = true;
			uploads.TryRemove(u.Id, out value);
			Interlocked.Increment(ref uploadCount);
			Program.Emit(new
			{
				kind = "received",
				path = path,
				size = u.Size,
				sha256 = text,
				verified = true
			});
			await WriteJson(c, new
			{
				name = Path.GetFileName(path),
				size = u.Size,
				sha256 = text
			});
		}
	}

	public static async Task<string> Sha256Of(string path, CancellationToken cancel)
	{
		using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
		string result;
		await using (FileStream input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1, FileOptions.Asynchronous | FileOptions.SequentialScan))
		{
			byte[] buffer = ArrayPool<byte>.Shared.Rent(1048576);
			try
			{
				int count;
				while ((count = await input.ReadAsync(buffer.AsMemory(0, 1048576), cancel)) > 0)
				{
					hash.AppendData(buffer, 0, count);
				}
			}
			finally
			{
				ArrayPool<byte>.Shared.Return(buffer);
			}
			result = Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
		}
		return result;
	}

	private async Task LegacyUpload(HttpContext c)
	{
		if (!PinOk(c))
		{
			return;
		}
		if (uploadCount >= 1000 || !c.Request.ContentLength.HasValue || c.Request.ContentLength < 0 || c.Request.ContentLength > 68719476736L)
		{
			c.Response.StatusCode = 413;
			return;
		}
		if (!(await legacyUpload.WaitAsync(0)))
		{
			c.Response.StatusCode = 409;
			return;
		}
		try
		{
			Directory.CreateDirectory(config.SaveFolder);
			if ((File.GetAttributes(config.SaveFolder) & FileAttributes.ReparsePoint) != 0)
			{
				throw new IOException();
			}
			string name = SanitizeName(Uri.UnescapeDataString(c.Request.Headers["X-File-Name"].ToString()));
			string temp = Path.Combine(config.SaveFolder, ".vayli-" + Guid.NewGuid().ToString("N") + ".part");
			Upload u = new Upload
			{
				Id = "",
				Name = name,
				Temp = temp,
				Size = c.Request.ContentLength.Value,
				BatchTotal = c.Request.ContentLength.Value,
				Count = 1
			};
			Relax(c);
			MarkStarted();
			Interlocked.Increment(ref inFlight);
			try
			{
				await using (FileStream output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.Asynchronous))
				{
					await Copy(c.Request.Body, output, u.Size, c.RequestAborted, (long n) =>
					{
						u.Committed += n;
						ReportReceive(u);
					});
				}
				string path = MoveUnique(temp, config.SaveFolder, name);
				Interlocked.Increment(ref uploadCount);
				Program.Emit(new
				{
					kind = "received",
					path = path,
					size = u.Size,
					verified = true
				});
				await c.Response.WriteAsync("Saved");
			}
			finally
			{
				Interlocked.Decrement(ref inFlight);
				Touch();
				TryDelete(temp);
			}
		}
		finally
		{
			legacyUpload.Release();
		}
	}

	private object Status()
	{
		Dictionary<string, long> dictionary = new Dictionary<string, long>();
		for (int i = 0; i < files.Count; i++)
		{
			long covered = delivered[i].Covered;
			if (covered > 0)
			{
				dictionary[i.ToString(CultureInfo.InvariantCulture)] = covered;
			}
		}
		return new
		{
			delivered = dictionary,
			zip = Interlocked.Read(in zipBytes),
			done = (Volatile.Read(in sent) != 0),
			started = TransferStarted,
			rate = meter.Rate
		};
	}

	private void ReportSend(string name, bool force = false)
	{
		long num = 0L;
		for (int i = 0; i < delivered.Length; i++)
		{
			num += delivered[i].Covered;
		}
		Report(num, sendTotal, name, 0, 0, force);
	}

	private void ReportZip(string name, bool force = false)
	{
		Report(Interlocked.Read(in zipBytes), sendTotal, name, 0, 0, force);
	}

	private void ReportReceive(Upload u)
	{
		Report(u.BatchDone + Interlocked.Read(in u.Committed), u.BatchTotal, u.Name, u.Index, u.Count, force: false);
	}

	private void Report(long bytes, long total, string name, int index, int count, bool force)
	{
		Touch();
		if (meter.Sample(bytes, force))
		{
			double rate = meter.Rate;
			int percent = (int)((total <= 0) ? 100 : Math.Min(100L, bytes * 100 / total));
			long eta = ((rate > 1.0 && total > bytes) ? ((long)Math.Ceiling((double)(total - bytes) / rate)) : 0);
			Program.Emit(new
			{
				kind = "progress",
				percent = percent,
				bytes = bytes,
				total = total,
				rate = (long)rate,
				eta = eta,
				name = Path.GetFileName(name.TrimEnd('/')),
				file = index + 1,
				files = count
			});
		}
	}

	private static async Task WriteJson(HttpContext c, object value)
	{
		c.Response.ContentType = "application/json";
		await c.Response.WriteAsync(JsonSerializer.Serialize(value));
	}

	private static FileStream OpenShared(SharedFile file)
	{
		for (string text = file.Path; text != null; text = Path.GetDirectoryName(text))
		{
			if ((File.GetAttributes(text) & FileAttributes.ReparsePoint) != 0)
			{
				throw new IOException();
			}
		}
		FileStream fileStream = new FileStream(file.Path, FileMode.Open, FileAccess.Read, FileShare.Read, 1, FileOptions.Asynchronous | FileOptions.SequentialScan);
		if (fileStream.Length != file.Size)
		{
			fileStream.Dispose();
			throw new IOException();
		}
		return fileStream;
	}

	private async Task Copy(Stream input, Stream output, long size, CancellationToken request, Action<long>? moved = null)
	{
		using CancellationTokenSource cancel = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token, request);
		byte[] buffer = ArrayPool<byte>.Shared.Rent(131072);
		try
		{
			long total = 0L;
			while (total < size)
			{
				int count = await input.ReadAsync(buffer.AsMemory(0, (int)Math.Min(131072L, size - total)), cancel.Token);
				if (count == 0)
				{
					throw new IOException("Incomplete transfer");
				}
				await output.WriteAsync(buffer.AsMemory(0, count), cancel.Token);
				total += count;
				moved?.Invoke(count);
			}
		}
		finally
		{
			ArrayPool<byte>.Shared.Return(buffer);
		}
	}

	public static string ContentType(string name)
	{
		if (!Types.TryGetValue(Path.GetExtension(name), out string value))
		{
			return "application/octet-stream";
		}
		return value;
	}

	private static string FileKind(SharedFile f)
	{
		if (!f.Directory)
		{
			return KindOf(f.Name);
		}
		return "folder";
	}

	public static string KindOf(string name)
	{
		string text = ContentType(name);
		string text2 = Path.GetExtension(name).ToLowerInvariant();
		switch (text2)
		{
		case ".svg":
		case ".heic":
		case ".heif":
			return "imagefile";
		default:
		{
			if (text.StartsWith("image/"))
			{
				return "image";
			}
			if (text == "application/pdf")
			{
				return "pdf";
			}
			if (text.StartsWith("video/"))
			{
				if (!(text2 == ".mkv"))
				{
					return "video";
				}
				return "videofile";
			}
			if (text.StartsWith("audio/"))
			{
				return "audio";
			}
			bool flag;
			switch (text2)
			{
			case ".zip":
			case ".7z":
			case ".rar":
				flag = true;
				break;
			default:
				flag = false;
				break;
			}
			if (flag)
			{
				return "zip";
			}
			switch (text2)
			{
			case ".doc":
			case ".txt":
			case ".rtf":
			case ".odt":
			case ".xls":
			case ".csv":
			case ".ppt":
			case ".docx":
			case ".pptx":
			case ".xlsx":
			case ".md":
				flag = true;
				break;
			default:
				flag = false;
				break;
			}
			if (flag)
			{
				return "doc";
			}
			return "file";
		}
		}
	}

	public static string Disposition(string type, string name)
	{
		string text = new string(name.Select((char ch) => (ch >= ' ' && ch <= '~' && ch != '"' && ch != '\\') ? ch : '_').ToArray());
		return type + "; filename=\"" + text + "\"; filename*=UTF-8''" + Uri.EscapeDataString(name);
	}

	public static string SanitizeName(string name)
	{
		name = name.Replace('\\', '/').Split('/').Last();
		name = new string(name.Select((char c) => (c >= ' ' && !"<>:\"/\\|?*".Contains(c)) ? c : '_').ToArray()).Trim().TrimEnd(new char[2] { '.', ' ' });
		if (name.Length > 180)
		{
			name = name.Substring(0, 180).TrimEnd(new char[2] { '.', ' ' });
		}
		string text = name.Split('.')[0].ToUpperInvariant();
		bool flag = string.IsNullOrWhiteSpace(name);
		if (!flag)
		{
			bool flag2;
			switch (text)
			{
			case "CON":
			case "PRN":
			case "AUX":
			case "NUL":
				flag2 = true;
				break;
			default:
				flag2 = false;
				break;
			}
			flag = flag2;
		}
		if (flag || Regex.IsMatch(text, "^(COM|LPT)[0-9¹²³]$"))
		{
			name = "_" + name;
		}
		if (!(name == "_"))
		{
			return name;
		}
		return "file";
	}

	public static string MoveUnique(string temp, string folder, string name)
	{
		for (int i = 1; i <= 10000; i++)
		{
			string text = Path.Combine(folder, (i == 1) ? name : (Path.GetFileNameWithoutExtension(name) + " (" + i + ")" + Path.GetExtension(name)));
			try
			{
				File.Move(temp, text, overwrite: false);
				return text;
			}
			catch (IOException) when (File.Exists(text) || Directory.Exists(text))
			{
			}
		}
		throw new IOException("Too many duplicate names");
	}

	private static void TryDelete(string path)
	{
		try
		{
			if (File.Exists(path))
			{
				File.Delete(path);
			}
		}
		catch (IOException)
		{
		}
		catch (UnauthorizedAccessException)
		{
		}
	}

	private void Sent(TimeSpan linger)
	{
		if (Interlocked.Exchange(ref sent, 1) != 0)
		{
			return;
		}
		Program.Emit(new
		{
			kind = "sent",
			message = "Sent ✓"
		});
		if (linger <= TimeSpan.Zero)
		{
			Stop();
			return;
		}
		Task.Delay(linger).ContinueWith((Task _) =>
		{
			Stop();
		}, TaskScheduler.Default);
	}

	public void Stop()
	{
		if (Interlocked.Exchange(ref stopped, 1) == 0)
		{
			watchdog?.Dispose();
			lifetime.Cancel();
			NetworkChange.NetworkAddressChanged -= NetworkChanged;
			StopAsync();
		}
	}

	private async Task StopAsync()
	{
		try
		{
			if (app != null)
			{
				await app.StopAsync(new CancellationTokenSource(TimeSpan.FromSeconds(2L)).Token);
			}
		}
		finally
		{
			foreach (Upload value in uploads.Values)
			{
				if (!value.Finished)
				{
					TryDelete(value.Temp);
				}
			}
			finished.TrySetResult();
		}
	}

	public async ValueTask DisposeAsync()
	{
		Stop();
		await Completion;
		if (app != null)
		{
			await app.DisposeAsync();
		}
		lifetime.Dispose();
	}
}
