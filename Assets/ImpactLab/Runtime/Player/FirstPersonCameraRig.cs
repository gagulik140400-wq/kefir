using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace ImpactLab.Player
{
    [AddComponentMenu("Impact Lab/Player/First Person Camera Rig")]
    [DefaultExecutionOrder(-300)]
    [DisallowMultipleComponent]
    public sealed class FirstPersonCameraRig : MonoBehaviour
    {
        public const string PlayerWeaponLayerName = "PlayerWeapon";

        [SerializeField]
        [Tooltip("URP Base camera for the world. It owns the rig's single AudioListener.")]
        private Camera worldCamera;

        [SerializeField]
        [Tooltip("URP Overlay camera that renders only the PlayerWeapon layer.")]
        private Camera weaponCamera;

        [SerializeField]
        [Tooltip("Layer index reserved for render-only first-person weapon geometry.")]
        [Range(8, 31)]
        private int playerWeaponLayer = 8;

        public Camera WorldCamera => worldCamera;

        public Camera WeaponCamera => weaponCamera;

        public int PlayerWeaponLayer => playerWeaponLayer;

        private void Awake()
        {
            if (!ConfigureAndValidate())
            {
                enabled = false;
            }
        }

        public bool ConfigureAndValidate()
        {
            if (worldCamera == null || weaponCamera == null || worldCamera == weaponCamera)
            {
                Debug.LogError(
                    "[ImpactLab] FirstPersonCameraRig requires distinct world and weapon cameras.",
                    this);
                return false;
            }

            if (playerWeaponLayer < 8 ||
                playerWeaponLayer > 31 ||
                LayerMask.LayerToName(playerWeaponLayer) != PlayerWeaponLayerName)
            {
                Debug.LogError(
                    "[ImpactLab] PlayerWeapon layer is missing or does not match the configured index.",
                    this);
                return false;
            }

            AudioListener[] listeners = GetComponentsInChildren<AudioListener>(includeInactive: true);
            if (listeners.Length != 1 || listeners[0].gameObject != worldCamera.gameObject)
            {
                Debug.LogError(
                    "[ImpactLab] First-person camera rig must contain exactly one AudioListener on the world camera.",
                    this);
                return false;
            }

            int weaponMask = 1 << playerWeaponLayer;
            worldCamera.cullingMask &= ~weaponMask;
            weaponCamera.cullingMask = weaponMask;

            UniversalAdditionalCameraData worldData =
                worldCamera.GetUniversalAdditionalCameraData();
            UniversalAdditionalCameraData weaponData =
                weaponCamera.GetUniversalAdditionalCameraData();
            worldData.renderType = CameraRenderType.Base;
            weaponData.renderType = CameraRenderType.Overlay;
            worldData.cameraStack.Clear();
            worldData.cameraStack.Add(weaponCamera);

            // Render-only viewmodels must never enter physics/projectile queries. The project
            // settings persist the same matrix; this runtime pass protects instantiated prefabs.
            for (int layer = 0; layer < 32; layer++)
            {
                Physics.IgnoreLayerCollision(playerWeaponLayer, layer, true);
            }

            return true;
        }
    }
}
