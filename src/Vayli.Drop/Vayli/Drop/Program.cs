using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using WindowsBuddy.Tools.Drop;

namespace Vayli.Drop;

public static class Program
{
	private static readonly object OutputLock = new object();

	public static async Task Main()
	{
		_ = 3;
		try
		{
			Console.InputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
			DropConfig config = JsonSerializer.Deserialize<DropConfig>((await Console.In.ReadLineAsync()) ?? "") ?? throw new InvalidDataException();
			if (!DropNetwork.GetAdapters().Any((DropAdapter a) => a.Private && a.Address == config.Address))
			{
				throw new InvalidOperationException("Your network is set to Public; switch to Private to use Hyke Notch Drop");
			}
			DropSession session = new DropSession(config);
			try
			{
				await session.StartAsync();
				Task.Run(async () =>
				{
					await Console.In.ReadLineAsync();
					session.Stop();
				});
				await session.Completion;
			}
			finally
			{
				if (session != null)
				{
					await session.DisposeAsync();
				}
			}
		}
		catch (Exception ex)
		{
			Emit(new
			{
				kind = "error",
				message = (ex is InvalidOperationException) ? ex.Message : "Could not start Hyke Notch Drop. Check your private network and try again."
			});
		}
	}

	public static void Emit(object value)
	{
		lock (OutputLock)
		{
			Console.WriteLine(JsonSerializer.Serialize(value));
		}
	}
}
