using Soso.Net.Logging;
using Soso.Net.Utils;
using System;
using UnityEngine;
using UnityEngine.LowLevel;
using UnityEngine.PlayerLoop;

namespace Soso.Net.Core.Engine
{
	public static class SosoNetEngine
	{
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void Init()
		{
			AddLoop(PreUpdateTick, typeof(PreUpdate));
			AddLoop(PreLateUpdateTick, typeof(PreLateUpdate));
			
			Application.quitting -= Shutdown;
			Application.quitting += Shutdown;
		}

		private static void Shutdown()
		{
			Application.quitting -= Shutdown;

			PlayerLoopSystem playerLoop = PlayerLoop.GetCurrentPlayerLoop();
			UnityEngineHelpers.RemoveLoopSystems(ref playerLoop, typeof(SosoNetEngine));
			PlayerLoop.SetPlayerLoop(playerLoop);
		}

		private static void AddLoop(PlayerLoopSystem.UpdateFunction update, Type updateType)
		{
			PlayerLoopSystem playerLoop = PlayerLoop.GetCurrentPlayerLoop();
			PlayerLoopSystem loopSystem = new PlayerLoopSystem()
			{
				type = typeof(SosoNetEngine),
				updateDelegate = update
			};
			
			if (UnityEngineHelpers.InsertLoopSystem(ref playerLoop, updateType, loopSystem))
			{
				PlayerLoop.SetPlayerLoop(playerLoop);
			}
			else
			{
				NetworkLogger.Error("[{1}] - Failed to insert {2} loop", updateType, nameof(SosoNetEngine));
			}
		}

		private static void PreUpdateTick()
		{
			if (INetworkManager.TryGetInstance(out _) == false) return;
			
			NetworkTime.Update();
		}
		
		private static void PreLateUpdateTick()
		{
			if (INetworkManager.TryGetInstance(out _) == false) return;
			
			SosoNetwork.Flush();
		}
	}
}
