using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ImpactLab
{
    [AddComponentMenu("Impact Lab/Bootstrap Scene Loader")]
    [DefaultExecutionOrder(-9000)]
    [DisallowMultipleComponent]
    public sealed class BootstrapSceneLoader : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("Load Polygon17 after persistent Bootstrap services initialize.")]
        private bool loadMainSceneOnStart = true;

        private bool loadRequested;

        public bool LoadRequested => loadRequested;

        private IEnumerator Start()
        {
            if (!loadMainSceneOnStart || loadRequested)
            {
                yield break;
            }

            Scene activeScene = SceneManager.GetActiveScene();
            if (!string.Equals(activeScene.path, ImpactLabProjectPaths.BootstrapScene))
            {
                yield break;
            }

            int buildIndex = SceneUtility.GetBuildIndexByScenePath(
                ImpactLabProjectPaths.Polygon17Scene);
            if (buildIndex < 0)
            {
                Debug.LogError(
                    $"[ImpactLab] Main scene is not in Build Settings: {ImpactLabProjectPaths.Polygon17Scene}",
                    this);
                yield break;
            }

            loadRequested = true;
            yield return SceneManager.LoadSceneAsync(buildIndex, LoadSceneMode.Single);
        }
    }
}
