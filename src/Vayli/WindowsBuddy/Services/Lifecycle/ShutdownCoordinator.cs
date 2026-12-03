using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace WindowsBuddy.Services.Lifecycle;

public sealed class ShutdownCoordinator
{
	private readonly ParticipantRegistry registry;

	private int busy;

	private int state;

	private readonly HashSet<OperationGate> observed = new HashSet<OperationGate>();

	public ShutdownState State => (ShutdownState)Volatile.Read(ref state);

	public Exception Failure { get; private set; }

	public ShutdownCoordinator(ParticipantRegistry registry)
	{
		this.registry = registry;
	}

	private void SetState(ShutdownState value)
	{
		Volatile.Write(ref state, (int)value);
	}

	public async Task<bool> ShutdownAsync(CancellationToken cancellation)
	{
		if (Interlocked.CompareExchange(ref busy, 1, 0) != 0)
		{
			return false;
		}
		List<IShutdownParticipant> attempted = new List<IShutdownParticipant>();
		IShutdownParticipant[] owners = null;
		bool committed = false;
		try
		{
			try
			{
				if (State != ShutdownState.Running)
				{
					return false;
				}
				Failure = null;
				owners = registry.Freeze();
				IShutdownParticipant[] array = owners;
				foreach (IShutdownParticipant shutdownParticipant in array)
				{
					if (!observed.Add(shutdownParticipant.Operations))
					{
						continue;
					}
					shutdownParticipant.Operations.WriteViolation += () =>
					{
						if (State == ShutdownState.Committed || State == ShutdownState.Terminated)
						{
							Failure = new InvalidOperationException("Postcommit persistence invariant violated.");
							SetState(ShutdownState.RecoveryRequired);
						}
					};
				}
				SetState(ShutdownState.Preparing);
				foreach (IShutdownParticipant owner in owners)
				{
					attempted.Add(owner);
					cancellation.ThrowIfCancellationRequested();
					await owner.PrepareAsync(cancellation);
				}
				SetState(ShutdownState.Quiescing);
				foreach (IShutdownParticipant shutdownParticipant2 in owners)
				{
					shutdownParticipant2.Operations.CloseAdmission();
				}
				foreach (IShutdownParticipant owner2 in owners)
				{
					cancellation.ThrowIfCancellationRequested();
					await owner2.QuiesceAsync(cancellation);
				}
				SetState(ShutdownState.Verifying);
				foreach (IShutdownParticipant owner3 in owners.OrderBy((IShutdownParticipant p) => (p.Classification == PersistenceClass.RegenerableCache) ? 1 : 0))
				{
					cancellation.ThrowIfCancellationRequested();
					if (owner3.Classification != PersistenceClass.RegenerableCache)
					{
						await owner3.VerifyAsync(cancellation);
					}
				}
				cancellation.ThrowIfCancellationRequested();
				IShutdownParticipant[] array5 = owners;
				foreach (IShutdownParticipant shutdownParticipant3 in array5)
				{
					shutdownParticipant3.Operations.Seal(shutdownParticipant3.Classification != PersistenceClass.RegenerableCache && shutdownParticipant3.Classification != PersistenceClass.Diagnostics);
				}
				IShutdownParticipant[] array6 = owners;
				foreach (IShutdownParticipant shutdownParticipant4 in array6)
				{
					shutdownParticipant4.Operations.CommitSeal();
				}
				committed = true;
				SetState(ShutdownState.Committed);
				foreach (IShutdownParticipant owner4 in owners)
				{
					await owner4.DisposeAsync();
				}
				if (owners.Any((IShutdownParticipant p) => p.Operations.Snapshot().Violations != 0))
				{
					throw new InvalidOperationException("Post-barrier write violation.");
				}
				if (Interlocked.CompareExchange(ref state, 5, 4) != 4)
				{
					throw new InvalidOperationException("Shutdown entered recovery during disposal.");
				}
				return true;
			}
			catch (Exception failure)
			{
				Failure = failure;
				if (committed)
				{
					SetState(ShutdownState.RecoveryRequired);
					return false;
				}
			}
			if (owners != null)
			{
				IShutdownParticipant[] array8 = owners;
				foreach (IShutdownParticipant shutdownParticipant5 in array8)
				{
					shutdownParticipant5.Operations.CloseAdmission();
				}
			}
			bool restored = true;
			for (int i2 = attempted.Count - 1; i2 >= 0; i2--)
			{
				try
				{
					await attempted[i2].ResumeAsync();
				}
				catch (Exception ex)
				{
					Failure = new AggregateException(Failure, ex);
					restored = false;
				}
			}
			if (owners != null && owners.Any((IShutdownParticipant p) => p.Operations.Snapshot().Pending != 0))
			{
				restored = false;
			}
			if (restored && owners != null)
			{
				IShutdownParticipant[] array9 = owners;
				foreach (IShutdownParticipant shutdownParticipant6 in array9)
				{
					try
					{
						shutdownParticipant6.Operations.Reopen();
					}
					catch (Exception ex2)
					{
						Failure = new AggregateException(Failure, ex2);
						restored = false;
					}
				}
			}
			if (restored)
			{
				registry.Reopen();
				SetState(ShutdownState.Running);
			}
			else
			{
				SetState(ShutdownState.RecoveryRequired);
			}
			return false;
		}
		finally
		{
			Interlocked.Exchange(ref busy, 0);
		}
	}
}
