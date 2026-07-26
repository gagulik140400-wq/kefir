using UnityEngine;

namespace ImpactLab
{
    [AddComponentMenu("Impact Lab/Scene Identity")]
    [DisallowMultipleComponent]
    public sealed class SceneIdentity : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("Stable role of this scene in the Impact Lab project.")]
        private ImpactLabSceneKind sceneKind;

        public ImpactLabSceneKind SceneKind => sceneKind;
    }
}
