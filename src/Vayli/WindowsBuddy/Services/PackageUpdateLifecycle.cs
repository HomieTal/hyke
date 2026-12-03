using System;
using System.Runtime.InteropServices;
using System.Threading;
using WindowsBuddy.Core;

namespace WindowsBuddy.Services;

public static class PackageUpdateLifecycle
{
	public const int ExitDeadlineMs = 5000;

	private static object _catalog;

	private static int _prepared;

	private static int _deadlineArmed;

	internal static string LastSignal = "";

	internal static Action<uint> Terminate = (uint code) =>
	{
		TerminateProcess(GetCurrentProcess(), code);
	};

	[DllImport("kernel32.dll")]
	private static extern IntPtr GetCurrentProcess();

	[DllImport("kernel32.dll")]
	private static extern bool TerminateProcess(IntPtr process, uint exitCode);

	public static void Start()
	{
		if (!AppPaths.IsPackaged || _catalog != null)
		{
			return;
		}
		try
		{
			Subscribe();
		}
		catch (Exception ex)
		{
			TransactionLogger.Warn("Package update signals unavailable (" + ex.GetType().Name + ").");
		}
	}

	private static void Subscribe()
	{
		// ILSpy could not decompile this member: Error decompiling @060002C1 WindowsBuddy.Services.PackageUpdateLifecycle.Subscribe: Value cannot be null. (Parameter 'source')
		// Please report the exception below,
		// along with the assembly it came from, at https://github.com/icsharpcode/ILSpy/issues/new
		// Error decompiling @060002C1 WindowsBuddy.Services.PackageUpdateLifecycle.Subscribe
		// in assembly "C:\Users\VLAD\.gemini\antigravity\brain\01c691b3-ae04-4b50-ae5e-0ae51a1b6be8\scratch\msix_extracted\HykeNotch.exe"
		//  ---> System.ArgumentNullException: Value cannot be null. (Parameter 'source')
		//    at System.Linq.ThrowHelper.ThrowArgumentNullException(ExceptionArgument) + 0x31
		//    at System.Linq.Enumerable.Take[TSource](IEnumerable`1, Int32) + 0x48
		//    at ICSharpCode.Decompiler.CSharp.ArgumentList.GetArgumentResolveResultsDirect(Int32) + 0x24
		//    at ICSharpCode.Decompiler.CSharp.Disambiguator.Probe() + 0xc8
		//    at ICSharpCode.Decompiler.CSharp.Disambiguator.Run() + 0x10
		//    at ICSharpCode.Decompiler.CSharp.Disambiguator.ForMethodReference(ExpressionBuilder, IMethod, IType, TranslatedExpression, Boolean, ExpectedTargetDetails, Boolean, Boolean) + 0x103
		//    at ICSharpCode.Decompiler.CSharp.CallBuilder.DisambiguateDelegateReference(IMethod, IMethod, ExpectedTargetDetails, ILInstruction) + 0x25f
		//    at ICSharpCode.Decompiler.CSharp.CallBuilder.BuildDelegateReference(IMethod, IMethod, ExpectedTargetDetails, ILInstruction) + 0x53
		//    at ICSharpCode.Decompiler.CSharp.ExpressionBuilder.VisitLdFtn(LdFtn, TranslationContext) + 0x98
		//    at ICSharpCode.Decompiler.CSharp.ExpressionBuilder.Translate(ILInstruction, IType) + 0xa7
		//    at ICSharpCode.Decompiler.CSharp.CallBuilder.BuildArgumentList(ExpectedTargetDetails, ResolveResult, IMethod, Int32, IReadOnlyList`1, IReadOnlyList`1, Boolean) + 0x38f
		//    at ICSharpCode.Decompiler.CSharp.CallBuilder.HandleDelegateConstruction(CallInstruction) + 0x139
		//    at ICSharpCode.Decompiler.CSharp.CallBuilder.Build(CallInstruction, IType) + 0x9f
		//    at ICSharpCode.Decompiler.CSharp.ExpressionBuilder.VisitNewObj(NewObj, TranslationContext) + 0x150
		//    at ICSharpCode.Decompiler.CSharp.ExpressionBuilder.Translate(ILInstruction, IType) + 0xa7
		//    at ICSharpCode.Decompiler.CSharp.CallBuilder.BuildArgumentList(ExpectedTargetDetails, ResolveResult, IMethod, Int32, IReadOnlyList`1, IReadOnlyList`1, Boolean) + 0x38f
		//    at ICSharpCode.Decompiler.CSharp.CallBuilder.Build(OpCode, IMethod, IReadOnlyList`1, IReadOnlyList`1, IType) + 0x4e7
		//    at ICSharpCode.Decompiler.CSharp.CallBuilder.Build(CallInstruction, IType) + 0x12f
		//    at ICSharpCode.Decompiler.CSharp.ExpressionBuilder.VisitCall(Call, TranslationContext) + 0x57
		//    at ICSharpCode.Decompiler.CSharp.StatementBuilder.Default(ILInstruction) + 0xa7
		//    at ICSharpCode.Decompiler.CSharp.StatementBuilder.ConvertBlockContainer(BlockStatement, BlockContainer, IEnumerable`1, Boolean) + 0x26b
		//    at ICSharpCode.Decompiler.CSharp.StatementBuilder.ConvertBlockContainer(BlockContainer, Boolean) + 0x47
		//    at ICSharpCode.Decompiler.CSharp.StatementBuilder.VisitBlockContainer(BlockContainer) + 0x94
		//    at ICSharpCode.Decompiler.CSharp.StatementBuilder.Convert(ILInstruction) + 0x5d
		//    at ICSharpCode.Decompiler.CSharp.StatementBuilder.ConvertAsBlock(ILInstruction) + 0x11
		//    at ICSharpCode.Decompiler.CSharp.CSharpDecompiler.DecompileBody(IMethod, EntityDeclaration, DecompileRun, ITypeResolveContext, ExtensionInfo) + 0x426
		// -- continuing with outer exception (ICSharpCode.Decompiler.DecompilerException) --
		// 
	}

	internal static void OnUpdating(string targetVersion, double progress, bool complete)
	{
		LastSignal = "updating " + targetVersion + " " + Math.Round(progress) + "%" + (complete ? " complete" : "");
		if (Interlocked.Exchange(ref _prepared, 1) != 0)
		{
			return;
		}
		TransactionLogger.Info("Package update to " + targetVersion + " started: ending helpers and saving so Windows can replace Hyke Notch.");
		HelperProcessJob.EndAll("package update");
		CrashGuard.PrepareForUpdate();
		ThreadPool.QueueUserWorkItem((object _) =>
		{
			try
			{
				PersistenceHelper.FlushForExit();
				LogWriter.Flush(200);
			}
			catch
			{
			}
		});
	}

	public static void ArmExitDeadline(string reason)
	{
		if (Interlocked.Exchange(ref _deadlineArmed, 1) != 0)
		{
			return;
		}
		Thread thread = new Thread(() =>
		{
			Thread.Sleep(5000);
			Terminate(0u);
		});
		thread.IsBackground = true;
		thread.Name = "Hyke Notch exit deadline";
		Thread thread2 = thread;
		thread2.Start();
		Thread thread3 = new Thread(() =>
		{
			try
			{
				HelperProcessJob.EndAll("session ending");
			}
			catch
			{
			}
			try
			{
				PersistenceHelper.FlushForExit();
			}
			catch
			{
			}
			try
			{
				LogWriter.Flush(300);
			}
			catch
			{
			}
		});
		thread3.IsBackground = true;
		thread3.Name = "Hyke Notch session-end save";
		thread3.Start();
	}
}
