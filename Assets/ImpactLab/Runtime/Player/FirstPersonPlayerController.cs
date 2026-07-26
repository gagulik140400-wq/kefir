using UnityEngine;

namespace ImpactLab.Player
{
    [AddComponentMenu("Impact Lab/Player/First Person Player Controller")]
    [DefaultExecutionOrder(-200)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    public sealed class FirstPersonPlayerController : MonoBehaviour
    {
        private const int SpawnHitCapacity = 16;

        [Header("References")]
        [SerializeField]
        [Tooltip("Eye-height pivot that receives vertical look and the optional head-bob offset.")]
        private Transform pitchPivot;

        [Header("Movement")]
        [SerializeField]
        [Tooltip("Walking speed in metres per second.")]
        [Range(0.5f, 12f)]
        private float walkSpeedMetersPerSecond = 4.5f;

        [SerializeField]
        [Tooltip("Sprint speed in metres per second.")]
        [Range(1f, 20f)]
        private float sprintSpeedMetersPerSecond = 7f;

        [SerializeField]
        [Tooltip("Upward jump height in metres.")]
        [Range(0.1f, 3f)]
        private float jumpHeightMeters = 1.15f;

        [SerializeField]
        [Tooltip("Downward acceleration in metres per second squared.")]
        [Range(-60f, -1f)]
        private float gravityMetersPerSecondSquared = -24f;

        [SerializeField]
        [Tooltip("Small downward velocity retained while grounded, in metres per second.")]
        [Range(0.1f, 8f)]
        private float groundedStickSpeedMetersPerSecond = 2f;

        [SerializeField]
        [Tooltip("Ground probe distance below the capsule in metres.")]
        [Range(0.01f, 0.3f)]
        private float groundProbeDistanceMeters = 0.12f;

        [SerializeField]
        [Tooltip("Physics layers accepted as walkable ground.")]
        private LayerMask groundLayers = ~0;

        [Header("Look")]
        [SerializeField]
        [Tooltip("Mouse look sensitivity in degrees per pointer-delta unit.")]
        [Range(0.005f, 1f)]
        private float mouseSensitivityDegreesPerUnit = 0.08f;

        [SerializeField]
        [Tooltip("Gamepad look speed in degrees per second at full stick deflection.")]
        [Range(15f, 720f)]
        private float gamepadLookDegreesPerSecond = 180f;

        [SerializeField]
        [Tooltip("Minimum vertical view angle in degrees.")]
        [Range(-89f, 0f)]
        private float minimumPitchDegrees = -85f;

        [SerializeField]
        [Tooltip("Maximum vertical view angle in degrees.")]
        [Range(0f, 89f)]
        private float maximumPitchDegrees = 85f;

        [Header("Safe Spawn")]
        [SerializeField]
        [Tooltip("Height above the authored spawn used to begin the downward ground probe, in metres.")]
        [Range(0.1f, 10f)]
        private float spawnProbeHeightMeters = 2f;

        [SerializeField]
        [Tooltip("Maximum downward ground-probe distance in metres.")]
        [Range(0.5f, 30f)]
        private float spawnProbeDistanceMeters = 12f;

        [SerializeField]
        [Tooltip("Clearance retained between the capsule bottom and the spawn surface, in metres.")]
        [Range(0.001f, 0.25f)]
        private float spawnClearanceMeters = 0.035f;

        [SerializeField]
        [Tooltip("Maximum vertical correction accepted from the authored spawn, in metres.")]
        [Range(0.25f, 20f)]
        private float maximumSpawnSnapMeters = 5f;

        [SerializeField]
        [Tooltip("Falling this far below the last safe spawn teleports the controller back, in metres.")]
        [Range(2f, 100f)]
        private float fallRecoveryDepthMeters = 20f;

        [Header("Head Bob")]
        [SerializeField]
        [Tooltip("Enable a deliberately subtle first-person head bob.")]
        private bool headBobEnabled = true;

        [SerializeField]
        [Tooltip("Maximum vertical head-bob displacement in metres.")]
        [Range(0f, 0.04f)]
        private float headBobAmplitudeMeters = 0.012f;

        [SerializeField]
        [Tooltip("Head-bob cycles per second while walking.")]
        [Range(0.5f, 15f)]
        private float headBobFrequencyHertz = 7.5f;

        private readonly RaycastHit[] spawnHits = new RaycastHit[SpawnHitCapacity];
        private CharacterController characterController;
        private Vector3 pitchPivotRestPosition;
        private Vector3 safeSpawnPosition;
        private float verticalVelocityMetersPerSecond;
        private float pitchDegrees;
        private float cameraRecoilPitchOffsetDegrees;
        private float cameraRecoilRecoveryDegreesPerSecond = 12f;
        private float headBobPhaseRadians;
        private float presentationShakePitchAmplitudeDegrees;
        private float presentationShakeYawAmplitudeDegrees;
        private float presentationShakeDurationSeconds;
        private float presentationShakeRemainingSeconds;
        private float presentationShakeElapsedSeconds;
        private uint presentationShakeSeed;
        private bool hasSafeSpawn;
        private bool grounded;
        private bool initialized;
        private bool presentationShakeApplied;

        public CharacterController CharacterController => characterController;

        public Transform PitchPivot => pitchPivot;

        public float PitchDegrees => pitchDegrees;

        public float DisplayedPitchDegrees =>
            Mathf.Clamp(
                pitchDegrees - cameraRecoilPitchOffsetDegrees,
                minimumPitchDegrees,
                maximumPitchDegrees);

        public float CameraRecoilPitchOffsetDegrees =>
            cameraRecoilPitchOffsetDegrees;

        public float VerticalVelocityMetersPerSecond => verticalVelocityMetersPerSecond;

        public bool IsGrounded => grounded;

        public bool HasSafeSpawn => hasSafeSpawn;

        public Vector3 SafeSpawnPosition => safeSpawnPosition;

        /// <summary>
        /// True while a render-only camera oscillation is active. The effect never changes the
        /// authoritative look angles or the camera-recoil values used by gameplay.
        /// </summary>
        public bool PresentationCameraShakeActive =>
            presentationShakeRemainingSeconds > 0f;

        private void Awake()
        {
            initialized = TryInitialize();
            if (!initialized)
            {
                enabled = false;
            }
        }

        private void Start()
        {
            if (!initialized)
            {
                return;
            }

            TryEnsureSafeSpawn();
            grounded = ProbeGround();
        }

        private void LateUpdate()
        {
            TickPresentationCameraShake(Time.unscaledDeltaTime);
        }

        private void OnDisable()
        {
            ResetPresentationCameraShake();
        }

        public bool TryEnsureSafeSpawn()
        {
            if (!TryInitialize())
            {
                return false;
            }

            Vector3 origin = transform.position + Vector3.up * spawnProbeHeightMeters;
            float distance = spawnProbeHeightMeters + spawnProbeDistanceMeters;
            int hitCount = Physics.RaycastNonAlloc(
                origin,
                Vector3.down,
                spawnHits,
                distance,
                groundLayers,
                QueryTriggerInteraction.Ignore);

            int selectedIndex = -1;
            float selectedDistance = float.PositiveInfinity;
            for (int index = 0; index < hitCount; index++)
            {
                RaycastHit hit = spawnHits[index];
                if (hit.collider == null ||
                    hit.collider == characterController ||
                    hit.distance >= selectedDistance)
                {
                    continue;
                }

                selectedIndex = index;
                selectedDistance = hit.distance;
            }

            if (selectedIndex < 0)
            {
                return false;
            }

            float capsuleBottomOffset =
                characterController.center.y - characterController.height * 0.5f;
            float desiredRootY =
                spawnHits[selectedIndex].point.y - capsuleBottomOffset + spawnClearanceMeters;
            if (Mathf.Abs(desiredRootY - transform.position.y) > maximumSpawnSnapMeters)
            {
                return false;
            }

            Vector3 correctedPosition = transform.position;
            correctedPosition.y = desiredRootY;
            Teleport(correctedPosition);
            safeSpawnPosition = correctedPosition;
            hasSafeSpawn = true;
            verticalVelocityMetersPerSecond = 0f;
            grounded = ProbeGround();
            return true;
        }

        internal void ProcessFrame(
            Vector2 moveInput,
            Vector2 lookInput,
            bool jumpPressed,
            bool sprintHeld,
            bool lookInputIsPointerDelta,
            bool gameplayInputAllowed,
            float deltaTimeSeconds)
        {
            if (!TryInitialize() ||
                !IsFinite(deltaTimeSeconds) ||
                deltaTimeSeconds <= 0f)
            {
                return;
            }

            if (!hasSafeSpawn)
            {
                TryEnsureSafeSpawn();
            }

            if (!gameplayInputAllowed)
            {
                moveInput = Vector2.zero;
                lookInput = Vector2.zero;
                jumpPressed = false;
                sprintHeld = false;
            }

            TickCameraRecoil(deltaTimeSeconds);
            ApplyLook(lookInput, lookInputIsPointerDelta, deltaTimeSeconds);
            if (gameplayInputAllowed)
            {
                // CharacterController.Move performs collision queries even while automatic
                // PhysX simulation is frozen. Replay/scrubbing therefore skips the call entirely.
                ApplyMovement(
                    moveInput,
                    jumpPressed,
                    sprintHeld,
                    deltaTimeSeconds);
            }
            ApplyHeadBob(moveInput, gameplayInputAllowed, deltaTimeSeconds);

            if (gameplayInputAllowed &&
                hasSafeSpawn &&
                transform.position.y < safeSpawnPosition.y - fallRecoveryDepthMeters)
            {
                Teleport(safeSpawnPosition);
                verticalVelocityMetersPerSecond = 0f;
                grounded = ProbeGround();
            }
        }

        internal void TeleportToSafeSpawnForTests()
        {
            if (hasSafeSpawn)
            {
                Teleport(safeSpawnPosition);
                verticalVelocityMetersPerSecond = 0f;
                grounded = ProbeGround();
            }
        }

        public void ApplyCameraRecoil(
            float upwardPitchDegrees,
            float recoveryDegreesPerSecond)
        {
            if (!IsFinite(upwardPitchDegrees) ||
                !IsFinite(recoveryDegreesPerSecond) ||
                upwardPitchDegrees <= 0f ||
                recoveryDegreesPerSecond <= 0f ||
                !TryInitialize())
            {
                return;
            }

            cameraRecoilPitchOffsetDegrees = Mathf.Min(
                30f,
                cameraRecoilPitchOffsetDegrees + upwardPitchDegrees);
            cameraRecoilRecoveryDegreesPerSecond =
                recoveryDegreesPerSecond;
            ApplyPitchRotation();
        }

        /// <summary>
        /// Adds a bounded presentation-only oscillation after gameplay aim has been resolved for
        /// the frame. The pitch pivot is restored from authoritative look/recoil state before the
        /// next gameplay update, so this cannot steer a projectile or alter replay data.
        /// </summary>
        public void ApplyPresentationCameraShake(
            float pitchAmplitudeDegrees,
            float yawAmplitudeDegrees,
            float durationSeconds,
            uint deterministicSeed)
        {
            if (!IsFinite(pitchAmplitudeDegrees) ||
                !IsFinite(yawAmplitudeDegrees) ||
                !IsFinite(durationSeconds) ||
                pitchAmplitudeDegrees <= 0f ||
                yawAmplitudeDegrees < 0f ||
                durationSeconds <= 0f ||
                !TryInitialize())
            {
                return;
            }

            presentationShakePitchAmplitudeDegrees = Mathf.Max(
                presentationShakePitchAmplitudeDegrees,
                Mathf.Clamp(pitchAmplitudeDegrees, 0f, 2.5f));
            presentationShakeYawAmplitudeDegrees = Mathf.Max(
                presentationShakeYawAmplitudeDegrees,
                Mathf.Clamp(yawAmplitudeDegrees, 0f, 1.5f));
            presentationShakeDurationSeconds = Mathf.Max(
                presentationShakeDurationSeconds,
                Mathf.Clamp(durationSeconds, 0.02f, 0.6f));
            presentationShakeRemainingSeconds = Mathf.Max(
                presentationShakeRemainingSeconds,
                Mathf.Clamp(durationSeconds, 0.02f, 0.6f));
            presentationShakeElapsedSeconds = 0f;
            presentationShakeSeed = deterministicSeed != 0u
                ? deterministicSeed
                : 1u;
        }

        public void ResetPresentationCameraShake()
        {
            presentationShakePitchAmplitudeDegrees = 0f;
            presentationShakeYawAmplitudeDegrees = 0f;
            presentationShakeDurationSeconds = 0f;
            presentationShakeRemainingSeconds = 0f;
            presentationShakeElapsedSeconds = 0f;
            presentationShakeSeed = 0u;
            if (presentationShakeApplied && pitchPivot != null)
            {
                ApplyPitchRotation();
            }

            presentationShakeApplied = false;
        }

        private bool TryInitialize()
        {
            if (initialized &&
                characterController != null &&
                pitchPivot != null)
            {
                return true;
            }

            characterController = GetComponent<CharacterController>();
            if (characterController == null || pitchPivot == null)
            {
                Debug.LogError(
                    "[ImpactLab] FirstPersonPlayerController requires a CharacterController and pitch pivot.",
                    this);
                return false;
            }

            pitchPivotRestPosition = pitchPivot.localPosition;
            initialized = true;
            return true;
        }

        private void ApplyLook(
            Vector2 lookInput,
            bool inputIsPointerDelta,
            float deltaTimeSeconds)
        {
            float scale = inputIsPointerDelta
                ? mouseSensitivityDegreesPerUnit
                : gamepadLookDegreesPerSecond * deltaTimeSeconds;
            float yawDelta = lookInput.x * scale;
            float pitchDelta = lookInput.y * scale;

            transform.Rotate(0f, yawDelta, 0f, Space.Self);
            pitchDegrees = Mathf.Clamp(
                pitchDegrees - pitchDelta,
                minimumPitchDegrees,
                maximumPitchDegrees);
            ApplyPitchRotation();
        }

        private void TickCameraRecoil(float deltaTimeSeconds)
        {
            cameraRecoilPitchOffsetDegrees = Mathf.MoveTowards(
                cameraRecoilPitchOffsetDegrees,
                0f,
                cameraRecoilRecoveryDegreesPerSecond * deltaTimeSeconds);
        }

        private void TickPresentationCameraShake(float unscaledDeltaTimeSeconds)
        {
            if (!initialized || pitchPivot == null)
            {
                return;
            }

            if (!IsFinite(unscaledDeltaTimeSeconds) ||
                unscaledDeltaTimeSeconds <= 0f ||
                presentationShakeRemainingSeconds <= 0f ||
                presentationShakeDurationSeconds <= 0f)
            {
                if (presentationShakeApplied)
                {
                    ApplyPitchRotation();
                    presentationShakeApplied = false;
                }

                return;
            }

            presentationShakeElapsedSeconds += unscaledDeltaTimeSeconds;
            presentationShakeRemainingSeconds = Mathf.Max(
                0f,
                presentationShakeRemainingSeconds - unscaledDeltaTimeSeconds);
            float envelope = Mathf.Clamp01(
                presentationShakeRemainingSeconds /
                presentationShakeDurationSeconds);
            envelope *= envelope;

            // Two incommensurate deterministic phases avoid Random state and allocations while
            // keeping the shake visually irregular. This is applied only after gameplay Update.
            float seedPhase =
                (presentationShakeSeed & 1023u) * (Mathf.PI * 2f / 1024f);
            float pitchOffset = Mathf.Sin(
                seedPhase + presentationShakeElapsedSeconds * 61.7f) *
                presentationShakePitchAmplitudeDegrees * envelope;
            float yawOffset = Mathf.Sin(
                seedPhase * 1.6180339f +
                presentationShakeElapsedSeconds * 47.3f) *
                presentationShakeYawAmplitudeDegrees * envelope;

            ApplyPitchRotation();
            pitchPivot.localRotation =
                pitchPivot.localRotation *
                Quaternion.Euler(pitchOffset, yawOffset, 0f);
            presentationShakeApplied = true;

            if (presentationShakeRemainingSeconds <= 0f)
            {
                ApplyPitchRotation();
                presentationShakeApplied = false;
                presentationShakePitchAmplitudeDegrees = 0f;
                presentationShakeYawAmplitudeDegrees = 0f;
                presentationShakeDurationSeconds = 0f;
            }
        }

        private void ApplyPitchRotation()
        {
            pitchPivot.localRotation =
                Quaternion.Euler(DisplayedPitchDegrees, 0f, 0f);
        }

        private void ApplyMovement(
            Vector2 moveInput,
            bool jumpPressed,
            bool sprintHeld,
            float deltaTimeSeconds)
        {
            grounded = characterController.isGrounded || ProbeGround();
            if (grounded && verticalVelocityMetersPerSecond < 0f)
            {
                verticalVelocityMetersPerSecond = -groundedStickSpeedMetersPerSecond;
            }

            if (jumpPressed && grounded)
            {
                verticalVelocityMetersPerSecond = Mathf.Sqrt(
                    jumpHeightMeters * -2f * gravityMetersPerSecondSquared);
                grounded = false;
            }

            float inputMagnitude = Mathf.Clamp01(moveInput.magnitude);
            Vector2 normalizedInput =
                inputMagnitude > 0.0001f ? moveInput / inputMagnitude : Vector2.zero;
            Vector3 horizontalDirection =
                transform.right * normalizedInput.x + transform.forward * normalizedInput.y;
            float speed = sprintHeld
                ? sprintSpeedMetersPerSecond
                : walkSpeedMetersPerSecond;

            verticalVelocityMetersPerSecond +=
                gravityMetersPerSecondSquared * deltaTimeSeconds;
            Vector3 displacement =
                horizontalDirection * (speed * inputMagnitude * deltaTimeSeconds) +
                Vector3.up * (verticalVelocityMetersPerSecond * deltaTimeSeconds);
            CollisionFlags collisionFlags = characterController.Move(displacement);
            if ((collisionFlags & CollisionFlags.Below) != 0)
            {
                grounded = true;
                if (verticalVelocityMetersPerSecond < 0f)
                {
                    verticalVelocityMetersPerSecond = -groundedStickSpeedMetersPerSecond;
                }
            }

            if ((collisionFlags & CollisionFlags.Above) != 0 &&
                verticalVelocityMetersPerSecond > 0f)
            {
                verticalVelocityMetersPerSecond = 0f;
            }
        }

        private bool ProbeGround()
        {
            Vector3 capsuleBottom =
                transform.TransformPoint(
                    characterController.center +
                    Vector3.down * (characterController.height * 0.5f));
            Vector3 origin = capsuleBottom + Vector3.up * 0.05f;
            int hitCount = Physics.RaycastNonAlloc(
                origin,
                Vector3.down,
                spawnHits,
                groundProbeDistanceMeters + 0.05f,
                groundLayers,
                QueryTriggerInteraction.Ignore);
            for (int index = 0; index < hitCount; index++)
            {
                Collider collider = spawnHits[index].collider;
                if (collider != null && collider != characterController)
                {
                    return true;
                }
            }

            return false;
        }

        private void ApplyHeadBob(
            Vector2 moveInput,
            bool gameplayInputAllowed,
            float deltaTimeSeconds)
        {
            Vector3 targetPosition = pitchPivotRestPosition;
            bool shouldBob =
                headBobEnabled &&
                gameplayInputAllowed &&
                grounded &&
                moveInput.sqrMagnitude > 0.01f;
            if (shouldBob)
            {
                headBobPhaseRadians +=
                    deltaTimeSeconds * headBobFrequencyHertz * Mathf.PI * 2f;
                if (headBobPhaseRadians > Mathf.PI * 2f)
                {
                    headBobPhaseRadians -= Mathf.PI * 2f;
                }

                targetPosition.x +=
                    Mathf.Cos(headBobPhaseRadians * 0.5f) *
                    headBobAmplitudeMeters *
                    0.5f;
                targetPosition.y +=
                    Mathf.Sin(headBobPhaseRadians) *
                    headBobAmplitudeMeters;
            }

            float returnSpeed = Mathf.Max(0.01f, headBobAmplitudeMeters * 20f);
            pitchPivot.localPosition = Vector3.MoveTowards(
                pitchPivot.localPosition,
                targetPosition,
                returnSpeed * deltaTimeSeconds);
        }

        private void Teleport(Vector3 worldPosition)
        {
            bool wasEnabled = characterController.enabled;
            if (wasEnabled)
            {
                characterController.enabled = false;
            }

            transform.position = worldPosition;
            if (wasEnabled)
            {
                characterController.enabled = true;
            }
        }

        private void OnValidate()
        {
            walkSpeedMetersPerSecond = Mathf.Clamp(walkSpeedMetersPerSecond, 0.5f, 12f);
            sprintSpeedMetersPerSecond = Mathf.Max(
                walkSpeedMetersPerSecond,
                Mathf.Clamp(sprintSpeedMetersPerSecond, 1f, 20f));
            jumpHeightMeters = Mathf.Clamp(jumpHeightMeters, 0.1f, 3f);
            gravityMetersPerSecondSquared = Mathf.Clamp(
                gravityMetersPerSecondSquared,
                -60f,
                -1f);
            groundedStickSpeedMetersPerSecond = Mathf.Clamp(
                groundedStickSpeedMetersPerSecond,
                0.1f,
                8f);
            groundProbeDistanceMeters = Mathf.Clamp(
                groundProbeDistanceMeters,
                0.01f,
                0.3f);
            mouseSensitivityDegreesPerUnit = Mathf.Clamp(
                mouseSensitivityDegreesPerUnit,
                0.005f,
                1f);
            gamepadLookDegreesPerSecond = Mathf.Clamp(
                gamepadLookDegreesPerSecond,
                15f,
                720f);
            minimumPitchDegrees = Mathf.Clamp(minimumPitchDegrees, -89f, 0f);
            maximumPitchDegrees = Mathf.Clamp(maximumPitchDegrees, 0f, 89f);
            spawnProbeHeightMeters = Mathf.Clamp(spawnProbeHeightMeters, 0.1f, 10f);
            spawnProbeDistanceMeters = Mathf.Clamp(spawnProbeDistanceMeters, 0.5f, 30f);
            spawnClearanceMeters = Mathf.Clamp(spawnClearanceMeters, 0.001f, 0.25f);
            maximumSpawnSnapMeters = Mathf.Clamp(maximumSpawnSnapMeters, 0.25f, 20f);
            fallRecoveryDepthMeters = Mathf.Clamp(fallRecoveryDepthMeters, 2f, 100f);
            headBobAmplitudeMeters = Mathf.Clamp(headBobAmplitudeMeters, 0f, 0.04f);
            headBobFrequencyHertz = Mathf.Clamp(headBobFrequencyHertz, 0.5f, 15f);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
