using System.Collections;
using BepInEx.Logging;
using Il2CppInterop.Runtime.Injection;
using SearchBarExtended.Patch;
using UnityEngine;

namespace SearchBarExtended
{
	public sealed partial class SearchBarExtendedPlugin
	{
		private CoroutineHost _runtimeHost;

		private ManualLogSource Logger => Log;

		public override void Load()
		{
			_runtimeHost = AddComponent<CoroutineHost>();
			Il2CppConfigConverters.Register();
			ClassInjector.RegisterTypeInIl2Cpp<QuestSearchBarBuilder.SearchSpinner>();
			ClassInjector.RegisterTypeInIl2Cpp<QuestSearchBarBuilder.SearchCursor>();
			Initialize();
		}

		public override bool Unload()
		{
			Shutdown();
			if (_runtimeHost != null)
			{
				Object.Destroy(_runtimeHost);
				_runtimeHost = null;
			}
			return true;
		}

		private void StartIl2CppCoroutine(IEnumerator routine)
		{
			if (_runtimeHost == null)
			{
				throw new System.InvalidOperationException("SearchBarExtended IL2CPP runtime host is not available.");
			}
			_runtimeHost.StartCoroutine(routine);
		}

		private void ShutdownIl2Cpp()
		{
			if (_runtimeHost != null)
			{
				_runtimeHost.StopAllCoroutines();
			}
		}

		private sealed class CoroutineHost : MonoBehaviour
		{
		}
	}
}
