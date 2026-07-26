using UnityEngine;

namespace ImpactLab.Impacts
{
    public enum CollisionReceiverInitializationFailure
    {
        None = 0,
        MissingReceiver = 1,
        ReceiverDoesNotImplementInterface = 2,
        SelfReference = 3
    }

    /// <summary>
    /// Explicit hierarchy relay used when primitive collision proxies and the deformable shell
    /// are sibling branches. It forwards without inspecting object names or material types.
    /// </summary>
    [AddComponentMenu("Impact Lab/Impacts/Deformation Collision Receiver")]
    [DisallowMultipleComponent]
    public sealed class DeformationCollisionReceiver : MonoBehaviour, IImpactReceiver
    {
        [SerializeField]
        [Tooltip("Explicit target component implementing IImpactReceiver, normally the sibling DeformableMesh shell.")]
        private MonoBehaviour receiverBehaviour;

        private IImpactReceiver receiver;
        private CollisionReceiverInitializationFailure initializationFailure;
        private long forwardedImpactCount;
        private bool hasLastImpact;
        private ImpactData lastImpact;

        public MonoBehaviour ReceiverBehaviour => receiverBehaviour;
        public bool IsInitialized => receiver != null && receiverBehaviour != null;
        public CollisionReceiverInitializationFailure InitializationFailure => initializationFailure;
        public long ForwardedImpactCount => forwardedImpactCount;
        public bool HasLastImpact => hasLastImpact;
        public ImpactData LastImpact => lastImpact;

        private void Awake()
        {
            TryInitialize();
        }

        private void OnValidate()
        {
            receiver = null;
            initializationFailure = CollisionReceiverInitializationFailure.None;
        }

        public bool TryInitialize()
        {
            receiver = null;
            if (receiverBehaviour == null)
            {
                initializationFailure = CollisionReceiverInitializationFailure.MissingReceiver;
                return false;
            }

            if (ReferenceEquals(receiverBehaviour, this))
            {
                initializationFailure = CollisionReceiverInitializationFailure.SelfReference;
                return false;
            }

            if (!(receiverBehaviour is IImpactReceiver candidate))
            {
                initializationFailure =
                    CollisionReceiverInitializationFailure.ReceiverDoesNotImplementInterface;
                return false;
            }

            receiver = candidate;
            initializationFailure = CollisionReceiverInitializationFailure.None;
            return true;
        }

        public void ReceiveImpact(in ImpactData impact)
        {
            if (!IsInitialized && !TryInitialize())
            {
                return;
            }

            receiver.ReceiveImpact(in impact);
            lastImpact = impact;
            hasLastImpact = true;
            forwardedImpactCount++;
        }

        internal void ConfigureForTests(MonoBehaviour targetReceiver)
        {
            receiverBehaviour = targetReceiver;
            TryInitialize();
        }
    }
}
