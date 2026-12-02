using UnityEngine;
using UnityEngine.SceneManagement;

namespace Soso.Net.Extensions
{
	public static class SceneExtensions
	{
		public const ushort DONT_DESTROY_ON_LOAD_ID = ushort.MaxValue - 1;
		
		private static readonly string DONT_DESTROY_ON_LOAD_NAME = "DontDestroyOnLoad";
		private static Scene? _dontDestroyOnLoadScene = null;
		
		public static ushort GetNetworkId(this Scene scene)
		{
			if (scene.IsDontDestroyOnLoad())
			{
				return DONT_DESTROY_ON_LOAD_ID;
			}
			return (ushort)scene.buildIndex;
		}

		public static Scene GetSceneFromNetworkId(ushort sceneId)
		{
			if (sceneId == DONT_DESTROY_ON_LOAD_ID)
			{
				// This is gross but Unity has no way to get this scene
				if (_dontDestroyOnLoadScene.HasValue == false
					|| _dontDestroyOnLoadScene.Value.IsValid() == false)
				{
					var tempObj = new GameObject("TempDontDestroyOnLoad");
					Object.DontDestroyOnLoad(tempObj);
					_dontDestroyOnLoadScene = tempObj.scene;
					Object.Destroy(tempObj);
				}
				return _dontDestroyOnLoadScene.Value;
			}
			if (sceneId < SceneManager.sceneCountInBuildSettings)
			{
				return SceneManager.GetSceneByBuildIndex(sceneId);
			}
			return default;
		}
		
		public static bool IsDontDestroyOnLoad(this Scene scene)
		{
			return scene.name == DONT_DESTROY_ON_LOAD_NAME;
		}
	}
}
