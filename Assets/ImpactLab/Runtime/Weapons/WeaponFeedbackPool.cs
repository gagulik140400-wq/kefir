using ImpactLab.Explosions;
using ImpactLab.Player;
using ImpactLab.Simulation;
using Unity.Profiling;
using UnityEngine;
using SimulationMode = ImpactLab.Simulation.SimulationMode;

namespace ImpactLab.Weapons
{
    /// <summary>
    /// Fixed-capacity presentation pools for every configured weapon feedback family. All visual
    /// and audio instances are created during warm-up; accepted fire, reload and explosion events
    /// only reset and reuse cached state.
    /// </summary>
    [AddComponentMenu("Impact Lab/Weapons/Weapon Feedback Pool")]
    [DefaultExecutionOrder(-80)]
    [DisallowMultipleComponent]
    public sealed class WeaponFeedbackPool : MonoBehaviour
    {
        private const int MaximumVisualFamilyCount =
            WeaponInventory.RequiredWeaponCount + 1;

        private static readonly ProfilerMarker EmitMarker =
            new ProfilerMarker("ImpactLab.WeaponFeedbackPool.Emit");
        private static readonly ProfilerMarker TickMarker =
            new ProfilerMarker("ImpactLab.WeaponFeedbackPool.Tick");

        [SerializeField]
        [Tooltip("Weapon controller whose accepted fire events drive this presentation pool.")]
        private WeaponController weaponController;

        [SerializeField]
        [Tooltip("Inventory supplying the four data-driven effect families and active sockets.")]
        private WeaponInventory inventory;

        [SerializeField]
        [Tooltip("Existing AudioSource used as the settings template and first pooled voice.")]
        private AudioSource audioSource;

        [SerializeField]
        [Tooltip("Legacy fallback muzzle template retained for existing scenes and tests. Configured WeaponDefinition prefabs take precedence.")]
        private GameObject muzzleFlashPrefab;

        [SerializeField]
        [Tooltip("Legacy fallback shell template retained for existing scenes and tests. Configured WeaponDefinition prefabs take precedence.")]
        private GameObject shellPrefab;

        [SerializeField]
        [Range(1, 16)]
        [Tooltip("Prewarmed muzzle instances per unique WeaponDefinition muzzle prefab.")]
        private int muzzleFlashCapacity = 4;

        [SerializeField]
        [Range(1, 64)]
        [Tooltip("Prewarmed shell instances per unique WeaponDefinition shell prefab.")]
        private int shellCapacity = 12;

        [SerializeField]
        [Range(0.01f, 0.25f)]
        [Tooltip("Visible muzzle flash lifetime in simulation seconds.")]
        private float muzzleFlashLifetimeSeconds = 0.055f;

        [Header("Pooled Audio")]
        [SerializeField]
        [Range(1, 16)]
        [Tooltip("Fixed resettable voice count shared by fire and reload presentation.")]
        private int audioVoiceCapacity = 8;

        [Header("Presentation Camera Shake")]
        [SerializeField]
        [Tooltip("Optional first-person presentation owner. Resolved on this GameObject when empty.")]
        private FirstPersonPlayerController playerController;

        [SerializeField]
        [Tooltip("Optional input gate used to suppress presentation during UI focus, playback and scrubbing.")]
        private PlayerInputRouter inputRouter;

        [SerializeField]
        [Range(0f, 0.2f)]
        [Tooltip("Fraction of weapon camera-recoil tuning used as a small, render-only oscillation.")]
        private float fireShakeScale = 0.08f;

        [SerializeField]
        [Range(0f, 3f)]
        [Tooltip("Maximum render-only pitch shake produced by a nearby explosion, in degrees.")]
        private float explosionShakePitchDegrees = 1.35f;

        [SerializeField]
        [Range(0f, 2f)]
        [Tooltip("Maximum render-only yaw shake produced by a nearby explosion, in degrees.")]
        private float explosionShakeYawDegrees = 0.7f;

        [SerializeField]
        [Range(0.05f, 0.75f)]
        [Tooltip("Maximum nearby explosion shake duration in unscaled presentation seconds.")]
        private float explosionShakeDurationSeconds = 0.32f;

        [SerializeField]
        [Range(1f, 4f)]
        [Tooltip("Explosion shake fades to zero at blast radius multiplied by this value.")]
        private float explosionShakeRangeMultiplier = 2.25f;

        private VisualFamilyPool[] muzzleFamilies;
        private VisualFamilyPool[] shellFamilies;
        private int muzzleFamilyCount;
        private int shellFamilyCount;
        private AudioSource[] audioVoices;
        private bool[] ownedAudioVoices;
        private float[] audioVoiceBaseVolumes;
        private float[] audioVoiceBasePitches;
        private double[] audioVoiceExpiryTimes;
        private ISimulationClock clock;
        private ExplosionService explosionService;
        private int nextAudioVoiceIndex;
        private long emittedMuzzleCount;
        private long emittedShellCount;
        private long emittedAudioCount;
        private long emittedCameraShakeCount;
        private bool initialized;
        private bool subscribed;
        private bool explosionSubscribed;
        private bool presentationWasAllowed;

        public bool IsInitialized => initialized;

        /// <summary>Capacity per unique muzzle family; retained for compatibility.</summary>
        public int MuzzleFlashCapacity => initialized ? muzzleFlashCapacity : 0;

        /// <summary>Capacity per unique shell family; retained for compatibility.</summary>
        public int ShellCapacity => initialized ? shellCapacity : 0;

        public int MuzzleFamilyCount => muzzleFamilyCount;
        public int ShellFamilyCount => shellFamilyCount;
        public int TotalMuzzleInstanceCount => muzzleFamilyCount * MuzzleFlashCapacity;
        public int TotalShellInstanceCount => shellFamilyCount * ShellCapacity;
        public int AudioVoiceCapacity => audioVoices != null ? audioVoices.Length : 0;
        public long EmittedMuzzleCount => emittedMuzzleCount;
        public long EmittedShellCount => emittedShellCount;
        public long EmittedAudioCount => emittedAudioCount;
        public long EmittedCameraShakeCount => emittedCameraShakeCount;

        private void Awake()
        {
            Initialize();
        }

        private void OnEnable()
        {
            Subscribe();
        }

        private void OnDisable()
        {
            Unsubscribe();
            ResetTransientPresentation();
        }

        private void Update()
        {
            if (!initialized)
            {
                return;
            }

            TrySubscribeExplosion();
            bool presentationAllowed = IsPresentationAllowed();
            if (!presentationAllowed)
            {
                if (presentationWasAllowed)
                {
                    ResetTransientPresentation();
                }

                presentationWasAllowed = false;
                return;
            }

            presentationWasAllowed = true;
            TickVisuals(ResolveNowSeconds());
        }

        private void OnDestroy()
        {
            Unsubscribe();
            ResetTransientPresentation();
            DestroyVisualFamilies(muzzleFamilies, muzzleFamilyCount);
            DestroyVisualFamilies(shellFamilies, shellFamilyCount);
            DestroyOwnedAudioVoices();
            muzzleFamilies = null;
            shellFamilies = null;
            audioVoices = null;
            initialized = false;
        }

        public bool Initialize()
        {
            if (initialized)
            {
                return true;
            }

            if (weaponController == null)
            {
                weaponController = GetComponent<WeaponController>();
            }

            if (inventory == null)
            {
                inventory = GetComponent<WeaponInventory>();
            }

            if (playerController == null)
            {
                playerController = GetComponent<FirstPersonPlayerController>();
            }

            if (inputRouter == null)
            {
                inputRouter = GetComponent<PlayerInputRouter>();
            }

            if (weaponController == null || inventory == null)
            {
                Debug.LogError(
                    "[ImpactLab] WeaponFeedbackPool requires WeaponController and WeaponInventory.",
                    this);
                return false;
            }

            muzzleFlashCapacity = Mathf.Clamp(muzzleFlashCapacity, 1, 16);
            shellCapacity = Mathf.Clamp(shellCapacity, 1, 64);
            audioVoiceCapacity = Mathf.Clamp(audioVoiceCapacity, 1, 16);
            muzzleFlashLifetimeSeconds = Mathf.Clamp(
                muzzleFlashLifetimeSeconds,
                0.01f,
                0.25f);

            muzzleFamilies = new VisualFamilyPool[MaximumVisualFamilyCount];
            shellFamilies = new VisualFamilyPool[MaximumVisualFamilyCount];
            for (int slotIndex = 0;
                 slotIndex < WeaponInventory.RequiredWeaponCount;
                 slotIndex++)
            {
                WeaponDefinition definition =
                    inventory.GetConfiguredDefinition(slotIndex);
                if (definition == null)
                {
                    continue;
                }

                AddVisualFamily(
                    muzzleFamilies,
                    ref muzzleFamilyCount,
                    definition.MuzzleVfxPrefab,
                    muzzleFlashCapacity,
                    false);
                AddVisualFamily(
                    shellFamilies,
                    ref shellFamilyCount,
                    definition.ShellEjectionPrefab,
                    shellCapacity,
                    true);
            }

            // Existing authored scenes serialize these two fields. They remain safe fallbacks and
            // are deduplicated by prefab reference when definitions already use them.
            AddVisualFamily(
                muzzleFamilies,
                ref muzzleFamilyCount,
                muzzleFlashPrefab,
                muzzleFlashCapacity,
                false);
            AddVisualFamily(
                shellFamilies,
                ref shellFamilyCount,
                shellPrefab,
                shellCapacity,
                true);

            WarmVisualFamilies(muzzleFamilies, muzzleFamilyCount, "Muzzle");
            WarmVisualFamilies(shellFamilies, shellFamilyCount, "Shell");
            WarmAudioVoices();

            initialized = true;
            presentationWasAllowed = IsPresentationAllowed();
            Subscribe();
            return true;
        }

        internal void ConfigureForTests(
            WeaponController configuredController,
            WeaponInventory configuredInventory,
            AudioSource configuredAudioSource,
            GameObject configuredMuzzlePrefab,
            GameObject configuredShellPrefab,
            ISimulationClock configuredClock,
            int configuredMuzzleCapacity = 2,
            int configuredShellCapacity = 2)
        {
            Unsubscribe();
            weaponController = configuredController;
            inventory = configuredInventory;
            audioSource = configuredAudioSource;
            muzzleFlashPrefab = configuredMuzzlePrefab;
            shellPrefab = configuredShellPrefab;
            clock = configuredClock;
            muzzleFlashCapacity = configuredMuzzleCapacity;
            shellCapacity = configuredShellCapacity;
            initialized = false;
        }

        internal void EmitForTests(in WeaponFireResult result)
        {
            HandleFireCompleted(result);
        }

        internal void TickForTests(double nowSeconds)
        {
            TickVisuals(nowSeconds);
        }

        private void Subscribe()
        {
            if (!subscribed && weaponController != null && inventory != null)
            {
                weaponController.FireCompleted += HandleFireCompleted;
                inventory.StateChanged += HandleStateChanged;
                subscribed = true;
            }

            TrySubscribeExplosion();
        }

        private void TrySubscribeExplosion()
        {
            if (explosionSubscribed && explosionService == null)
            {
                explosionSubscribed = false;
            }

            if (explosionSubscribed)
            {
                return;
            }

            ServiceBootstrap bootstrap = ServiceBootstrap.Instance;
            explosionService = bootstrap != null ? bootstrap.ExplosionService : null;
            if (explosionService == null)
            {
                return;
            }

            explosionService.ExplosionOccurred += HandleExplosionOccurred;
            explosionSubscribed = true;
        }

        private void Unsubscribe()
        {
            if (subscribed)
            {
                if (weaponController != null)
                {
                    weaponController.FireCompleted -= HandleFireCompleted;
                }

                if (inventory != null)
                {
                    inventory.StateChanged -= HandleStateChanged;
                }

                subscribed = false;
            }

            if (explosionSubscribed && explosionService != null)
            {
                explosionService.ExplosionOccurred -= HandleExplosionOccurred;
            }

            explosionSubscribed = false;
            explosionService = null;
        }

        private void HandleFireCompleted(WeaponFireResult result)
        {
            if (!initialized || !result.Accepted || inventory == null)
            {
                return;
            }

            if (!IsPresentationAllowed())
            {
                ResetTransientPresentation();
                return;
            }

            WeaponDefinition definition = inventory.CurrentDefinition;
            if (definition == null || definition.StableId != result.Request.WeaponId)
            {
                return;
            }

            using (EmitMarker.Auto())
            {
                double nowSeconds = ResolveNowSeconds();
                VisualFamilyPool muzzleFamily = FindVisualFamily(
                    muzzleFamilies,
                    muzzleFamilyCount,
                    definition.MuzzleVfxPrefab);
                Transform muzzleAnchor = inventory.CurrentMuzzleFlashAnchor;
                if (muzzleFamily != null && muzzleAnchor != null)
                {
                    EmitMuzzle(muzzleFamily, muzzleAnchor, nowSeconds);
                }

                VisualFamilyPool shellFamily = FindVisualFamily(
                    shellFamilies,
                    shellFamilyCount,
                    definition.ShellEjectionPrefab);
                Transform shellEject = inventory.CurrentShellEject;
                if (shellFamily != null && shellEject != null)
                {
                    EmitShell(
                        shellFamily,
                        shellEject,
                        definition,
                        result.Request.SpreadSeed,
                        nowSeconds);
                }

                PlayPooledAudio(definition.FireAudioClip, nowSeconds);
                EmitFireCameraShake(definition, result.Request.SpreadSeed);
            }
        }

        private void HandleStateChanged(WeaponStateEvent stateEvent)
        {
            if (!initialized ||
                stateEvent.Transition.Cause != WeaponTransitionCause.ReloadStarted ||
                inventory == null ||
                inventory.CurrentDefinition == null ||
                inventory.CurrentDefinition.StableId != stateEvent.WeaponId)
            {
                return;
            }

            if (!IsPresentationAllowed())
            {
                ResetTransientPresentation();
                return;
            }

            PlayPooledAudio(
                inventory.CurrentDefinition.ReloadAudioClip,
                ResolveNowSeconds());
        }

        private void HandleExplosionOccurred(ExplosionEvent explosionEvent)
        {
            if (!initialized ||
                playerController == null ||
                !IsPresentationAllowed())
            {
                return;
            }

            float radius = Mathf.Max(0.01f, explosionEvent.RadiusMeters);
            float maximumDistance = radius * explosionShakeRangeMultiplier;
            float distance = Vector3.Distance(
                playerController.transform.position,
                explosionEvent.CenterMeters);
            if (distance >= maximumDistance)
            {
                return;
            }

            float normalized = 1f - Mathf.Clamp01(distance / maximumDistance);
            float intensity = normalized * normalized;
            playerController.ApplyPresentationCameraShake(
                explosionShakePitchDegrees * intensity,
                explosionShakeYawDegrees * intensity,
                explosionShakeDurationSeconds * Mathf.Lerp(0.45f, 1f, intensity),
                explosionEvent.DeterministicSeed);
            emittedCameraShakeCount++;
        }

        private void EmitMuzzle(
            VisualFamilyPool family,
            Transform anchor,
            double nowSeconds)
        {
            int index = family.NextIndex;
            family.NextIndex = (family.NextIndex + 1) % family.Visuals.Length;
            PooledVisualState visual = family.Visuals[index];
            PrepareVisualForEmit(visual, anchor.position, anchor.rotation);
            family.ExpiryTimes[index] = nowSeconds + muzzleFlashLifetimeSeconds;
            emittedMuzzleCount++;
        }

        private void EmitShell(
            VisualFamilyPool family,
            Transform socket,
            WeaponDefinition definition,
            uint seed,
            double nowSeconds)
        {
            int index = family.NextIndex;
            family.NextIndex = (family.NextIndex + 1) % family.Visuals.Length;
            PooledVisualState visual = family.Visuals[index];
            PrepareVisualForEmit(visual, socket.position, socket.rotation);
            family.StartPositions[index] = socket.position;
            family.StartRotations[index] = socket.rotation;
            float jitter = ((seed & 255u) / 255f - 0.5f) * 0.22f;
            family.Velocities[index] =
                socket.right *
                (definition.ShellEjectionSpeedMetersPerSecond + jitter) +
                Vector3.up * definition.ShellEjectionUpSpeedMetersPerSecond;
            family.AngularAxes[index] =
                (socket.forward + socket.up * (0.45f + jitter)).normalized;
            family.StartTimes[index] = nowSeconds;
            family.ExpiryTimes[index] =
                nowSeconds + definition.ShellLifetimeSeconds;
            emittedShellCount++;
        }

        private void EmitFireCameraShake(WeaponDefinition definition, uint seed)
        {
            if (playerController == null || fireShakeScale <= 0f)
            {
                return;
            }

            float pitch = Mathf.Clamp(
                definition.CameraRecoilPitchDegrees * fireShakeScale,
                0.06f,
                0.55f);
            float duration = Mathf.Clamp(
                0.075f + definition.CameraRecoilPitchDegrees * 0.012f,
                0.08f,
                0.2f);
            playerController.ApplyPresentationCameraShake(
                pitch,
                pitch * 0.52f,
                duration,
                seed);
            emittedCameraShakeCount++;
        }

        private void PlayPooledAudio(AudioClip clip, double nowSeconds)
        {
            if (clip == null || audioVoices == null || audioVoices.Length == 0)
            {
                return;
            }

            int index = nextAudioVoiceIndex;
            nextAudioVoiceIndex = (nextAudioVoiceIndex + 1) % audioVoices.Length;
            AudioSource voice = audioVoices[index];
            ResetAudioVoice(index);
            voice.clip = clip;
            voice.loop = false;
            voice.time = 0f;
            voice.volume = audioVoiceBaseVolumes[index];
            voice.Play();
            float speed = Mathf.Max(0.01f, Mathf.Abs(voice.pitch));
            audioVoiceExpiryTimes[index] = nowSeconds + clip.length / speed;
            emittedAudioCount++;
        }

        private void TickVisuals(double nowSeconds)
        {
            using (TickMarker.Auto())
            {
                for (int familyIndex = 0;
                     familyIndex < muzzleFamilyCount;
                     familyIndex++)
                {
                    VisualFamilyPool family = muzzleFamilies[familyIndex];
                    for (int index = 0; index < family.Visuals.Length; index++)
                    {
                        PooledVisualState visual = family.Visuals[index];
                        if (visual.Instance.activeSelf &&
                            nowSeconds >= family.ExpiryTimes[index])
                        {
                            ReturnVisual(visual);
                        }
                    }
                }

                for (int familyIndex = 0;
                     familyIndex < shellFamilyCount;
                     familyIndex++)
                {
                    VisualFamilyPool family = shellFamilies[familyIndex];
                    for (int index = 0; index < family.Visuals.Length; index++)
                    {
                        PooledVisualState visual = family.Visuals[index];
                        if (!visual.Instance.activeSelf)
                        {
                            continue;
                        }

                        if (nowSeconds >= family.ExpiryTimes[index])
                        {
                            ReturnVisual(visual);
                            continue;
                        }

                        float elapsed = (float)(nowSeconds - family.StartTimes[index]);
                        visual.Instance.transform.SetPositionAndRotation(
                            family.StartPositions[index] +
                            family.Velocities[index] * elapsed +
                            Physics.gravity * (0.5f * elapsed * elapsed),
                            Quaternion.AngleAxis(
                                elapsed * 720f,
                                family.AngularAxes[index]) *
                            family.StartRotations[index]);
                    }
                }

                if (audioVoices != null)
                {
                    for (int index = 0; index < audioVoices.Length; index++)
                    {
                        if (audioVoices[index].clip != null &&
                            nowSeconds >= audioVoiceExpiryTimes[index])
                        {
                            ResetAudioVoice(index);
                        }
                    }
                }
            }
        }

        private double ResolveNowSeconds()
        {
            if (clock == null || clock.IsDisposed)
            {
                ServiceBootstrap bootstrap = ServiceBootstrap.Instance;
                clock = bootstrap != null ? bootstrap.SimulationClock : null;
            }

            return clock != null && !clock.IsDisposed
                ? clock.SimulationTimeSeconds
                : Time.unscaledTimeAsDouble;
        }

        private bool IsPresentationAllowed()
        {
            if (clock == null || clock.IsDisposed)
            {
                ResolveNowSeconds();
            }

            if (clock != null &&
                !clock.IsDisposed &&
                clock.Mode != SimulationMode.LiveRecording)
            {
                return false;
            }

            if (inputRouter == null)
            {
                return true;
            }

            PlayerInputBlockReason reasons = inputRouter.BlockReasons;
            const PlayerInputBlockReason directPresentationBlocks =
                PlayerInputBlockReason.UiFocus |
                PlayerInputBlockReason.SliderDrag;
            if ((reasons & directPresentationBlocks) != 0)
            {
                return false;
            }

            // A disabled router cannot originate player input. Still allow feedback for an
            // authoritative fire accepted by another caller (tests, replay handoff, AI), even
            // though the router may retain a stale ApplicationUnfocused bit from batchmode.
            return !inputRouter.isActiveAndEnabled ||
                   (reasons & PlayerInputBlockReason.ApplicationUnfocused) == 0;
        }

        private void ResetTransientPresentation()
        {
            ResetVisualFamilies(muzzleFamilies, muzzleFamilyCount);
            ResetVisualFamilies(shellFamilies, shellFamilyCount);
            ResetAudioVoices();
            if (playerController != null)
            {
                playerController.ResetPresentationCameraShake();
            }
        }

        private void WarmAudioVoices()
        {
            if (audioSource == null)
            {
                return;
            }

            audioVoices = new AudioSource[audioVoiceCapacity];
            ownedAudioVoices = new bool[audioVoiceCapacity];
            audioVoiceBaseVolumes = new float[audioVoiceCapacity];
            audioVoiceBasePitches = new float[audioVoiceCapacity];
            audioVoiceExpiryTimes = new double[audioVoiceCapacity];
            audioVoices[0] = audioSource;
            audioVoiceBaseVolumes[0] = audioSource.volume;
            audioVoiceBasePitches[0] = audioSource.pitch;
            ResetAudioVoice(0);

            for (int index = 1; index < audioVoiceCapacity; index++)
            {
                var voiceObject = new GameObject("WeaponAudioVoice_Pooled_" + index);
                voiceObject.transform.SetParent(transform, false);
                AudioSource voice = voiceObject.AddComponent<AudioSource>();
                CopyAudioSourceSettings(audioSource, voice);
                audioVoices[index] = voice;
                ownedAudioVoices[index] = true;
                audioVoiceBaseVolumes[index] = voice.volume;
                audioVoiceBasePitches[index] = voice.pitch;
                ResetAudioVoice(index);
            }
        }

        private void ResetAudioVoices()
        {
            if (audioVoices == null)
            {
                return;
            }

            for (int index = 0; index < audioVoices.Length; index++)
            {
                ResetAudioVoice(index);
            }
        }

        private void ResetAudioVoice(int index)
        {
            if (audioVoices == null ||
                index < 0 ||
                index >= audioVoices.Length ||
                audioVoices[index] == null)
            {
                return;
            }

            AudioSource voice = audioVoices[index];
            voice.Stop();
            if (voice.clip != null)
            {
                voice.time = 0f;
            }

            voice.clip = null;
            voice.loop = false;
            voice.playOnAwake = false;
            if (audioVoiceBasePitches != null &&
                index < audioVoiceBasePitches.Length)
            {
                voice.pitch = audioVoiceBasePitches[index];
            }

            if (audioVoiceBaseVolumes != null &&
                index < audioVoiceBaseVolumes.Length)
            {
                voice.volume = audioVoiceBaseVolumes[index];
            }

            audioVoiceExpiryTimes[index] = 0d;
        }

        private void DestroyOwnedAudioVoices()
        {
            if (audioVoices == null || ownedAudioVoices == null)
            {
                return;
            }

            for (int index = 0; index < audioVoices.Length; index++)
            {
                AudioSource voice = audioVoices[index];
                if (!ownedAudioVoices[index] || voice == null)
                {
                    continue;
                }

                DestroyWarmObject(voice.gameObject);
            }
        }

        private void AddVisualFamily(
            VisualFamilyPool[] families,
            ref int familyCount,
            GameObject prefab,
            int capacity,
            bool shellMotion)
        {
            if (prefab == null ||
                FindVisualFamily(families, familyCount, prefab) != null)
            {
                return;
            }

            if (familyCount >= families.Length)
            {
                Debug.LogError(
                    "[ImpactLab] WeaponFeedbackPool visual family capacity is exhausted.",
                    this);
                return;
            }

            families[familyCount++] =
                new VisualFamilyPool(prefab, capacity, shellMotion);
        }

        private void WarmVisualFamilies(
            VisualFamilyPool[] families,
            int familyCount,
            string familyLabel)
        {
            for (int familyIndex = 0; familyIndex < familyCount; familyIndex++)
            {
                VisualFamilyPool family = families[familyIndex];
                for (int index = 0; index < family.Visuals.Length; index++)
                {
                    GameObject instance = Instantiate(family.Prefab, transform);
                    instance.name =
                        family.Prefab.name + "_" + familyLabel + "_Pooled_" + index;
                    var state = new PooledVisualState(instance);
                    family.Visuals[index] = state;
                    ReturnVisual(state);
                }
            }
        }

        private static VisualFamilyPool FindVisualFamily(
            VisualFamilyPool[] families,
            int familyCount,
            GameObject prefab)
        {
            if (families == null || prefab == null)
            {
                return null;
            }

            for (int index = 0; index < familyCount; index++)
            {
                VisualFamilyPool family = families[index];
                if (family != null && family.Prefab == prefab)
                {
                    return family;
                }
            }

            return null;
        }

        private static void PrepareVisualForEmit(
            PooledVisualState visual,
            Vector3 position,
            Quaternion rotation)
        {
            ReturnVisual(visual);
            visual.Instance.transform.SetPositionAndRotation(position, rotation);
            visual.Instance.SetActive(true);

            for (int index = 0; index < visual.Trails.Length; index++)
            {
                TrailRenderer trail = visual.Trails[index];
                if (trail != null)
                {
                    trail.Clear();
                    trail.emitting = true;
                }
            }

            for (int index = 0; index < visual.Particles.Length; index++)
            {
                ParticleSystem particles = visual.Particles[index];
                if (particles != null)
                {
                    particles.Play(false);
                }
            }
        }

        private static void ReturnVisual(PooledVisualState visual)
        {
            if (visual == null || visual.Instance == null)
            {
                return;
            }

            for (int index = 0; index < visual.Particles.Length; index++)
            {
                ParticleSystem particles = visual.Particles[index];
                if (particles != null)
                {
                    particles.Stop(
                        false,
                        ParticleSystemStopBehavior.StopEmittingAndClear);
                    particles.Clear(false);
                }
            }

            for (int index = 0; index < visual.Trails.Length; index++)
            {
                TrailRenderer trail = visual.Trails[index];
                if (trail != null)
                {
                    trail.emitting = false;
                    trail.Clear();
                }
            }

            for (int index = 0; index < visual.AudioSources.Length; index++)
            {
                AudioSource source = visual.AudioSources[index];
                if (source == null)
                {
                    continue;
                }

                source.Stop();
                if (source.clip != null)
                {
                    source.time = 0f;
                }

                source.clip = null;
                source.loop = false;
                source.playOnAwake = false;
                source.pitch = visual.AudioRestPitches[index];
                source.volume = visual.AudioRestVolumes[index];
            }

            visual.Instance.SetActive(false);
        }

        private static void ResetVisualFamilies(
            VisualFamilyPool[] families,
            int familyCount)
        {
            if (families == null)
            {
                return;
            }

            for (int familyIndex = 0; familyIndex < familyCount; familyIndex++)
            {
                VisualFamilyPool family = families[familyIndex];
                if (family == null)
                {
                    continue;
                }

                for (int index = 0; index < family.Visuals.Length; index++)
                {
                    ReturnVisual(family.Visuals[index]);
                    family.ExpiryTimes[index] = 0d;
                }
            }
        }

        private static void DestroyVisualFamilies(
            VisualFamilyPool[] families,
            int familyCount)
        {
            if (families == null)
            {
                return;
            }

            for (int familyIndex = 0; familyIndex < familyCount; familyIndex++)
            {
                VisualFamilyPool family = families[familyIndex];
                if (family == null)
                {
                    continue;
                }

                for (int index = 0; index < family.Visuals.Length; index++)
                {
                    PooledVisualState visual = family.Visuals[index];
                    if (visual != null && visual.Instance != null)
                    {
                        DestroyWarmObject(visual.Instance);
                    }
                }
            }
        }

        private static void CopyAudioSourceSettings(
            AudioSource source,
            AudioSource destination)
        {
            destination.outputAudioMixerGroup = source.outputAudioMixerGroup;
            destination.mute = source.mute;
            destination.bypassEffects = source.bypassEffects;
            destination.bypassListenerEffects = source.bypassListenerEffects;
            destination.bypassReverbZones = source.bypassReverbZones;
            destination.playOnAwake = false;
            destination.loop = false;
            destination.priority = source.priority;
            destination.volume = source.volume;
            destination.pitch = source.pitch;
            destination.panStereo = source.panStereo;
            destination.spatialBlend = source.spatialBlend;
            destination.reverbZoneMix = source.reverbZoneMix;
            destination.dopplerLevel = source.dopplerLevel;
            destination.spread = source.spread;
            destination.rolloffMode = source.rolloffMode;
            destination.minDistance = source.minDistance;
            destination.maxDistance = source.maxDistance;
        }

        private static void DestroyWarmObject(GameObject instance)
        {
            if (Application.isPlaying)
            {
                Destroy(instance);
            }
            else
            {
                DestroyImmediate(instance);
            }
        }

        private sealed class PooledVisualState
        {
            public PooledVisualState(GameObject instance)
            {
                Instance = instance;
                Particles = instance.GetComponentsInChildren<ParticleSystem>(true);
                Trails = instance.GetComponentsInChildren<TrailRenderer>(true);
                AudioSources = instance.GetComponentsInChildren<AudioSource>(true);
                AudioRestPitches = new float[AudioSources.Length];
                AudioRestVolumes = new float[AudioSources.Length];
                for (int index = 0; index < AudioSources.Length; index++)
                {
                    AudioSource source = AudioSources[index];
                    AudioRestPitches[index] = source != null ? source.pitch : 1f;
                    AudioRestVolumes[index] = source != null ? source.volume : 1f;
                }
            }

            public GameObject Instance { get; }
            public ParticleSystem[] Particles { get; }
            public TrailRenderer[] Trails { get; }
            public AudioSource[] AudioSources { get; }
            public float[] AudioRestPitches { get; }
            public float[] AudioRestVolumes { get; }
        }

        private sealed class VisualFamilyPool
        {
            public VisualFamilyPool(
                GameObject prefab,
                int capacity,
                bool shellMotion)
            {
                Prefab = prefab;
                Visuals = new PooledVisualState[capacity];
                ExpiryTimes = new double[capacity];
                if (shellMotion)
                {
                    StartPositions = new Vector3[capacity];
                    StartRotations = new Quaternion[capacity];
                    Velocities = new Vector3[capacity];
                    AngularAxes = new Vector3[capacity];
                    StartTimes = new double[capacity];
                }
            }

            public GameObject Prefab { get; }
            public PooledVisualState[] Visuals { get; }
            public double[] ExpiryTimes { get; }
            public Vector3[] StartPositions { get; }
            public Quaternion[] StartRotations { get; }
            public Vector3[] Velocities { get; }
            public Vector3[] AngularAxes { get; }
            public double[] StartTimes { get; }
            public int NextIndex { get; set; }
        }
    }
}
