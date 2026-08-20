using Unity.Netcode;
using UnityEngine;

namespace XRMultiplayer
{
    /// <summary>
    /// Central authority for classroom sessions. Manages instructor role, session lifecycle,
    /// and global interaction freeze. The first player to connect (the host) becomes instructor.
    /// </summary>
    public class ClassroomManager : NetworkBehaviour
    {
        public enum SessionState { Lobby, Active, Break, Ended }

        public static ClassroomManager Instance { get; private set; }

        // Exposed so other systems can read without a local copy
        public static ulong InstructorClientId => s_InstructorClientId.Value;
        public static bool LocalPlayerIsInstructor =>
            XRINetworkGameManager.LocalId == s_InstructorClientId.Value;

        static readonly NetworkVariable<ulong> s_InstructorClientId = new(
            ulong.MaxValue,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        readonly NetworkVariable<SessionState> m_SessionState = new(
            SessionState.Lobby,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        readonly NetworkVariable<bool> m_InteractionsFrozen = new(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public static event System.Action<SessionState> OnSessionStateChanged;
        public static event System.Action<bool> OnInteractionsFrozenChanged;
        public static event System.Action<ulong> OnInstructorChanged;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();

            m_SessionState.OnValueChanged += (_, next) => OnSessionStateChanged?.Invoke(next);
            m_InteractionsFrozen.OnValueChanged += (_, next) => OnInteractionsFrozenChanged?.Invoke(next);
            s_InstructorClientId.OnValueChanged += (_, next) => OnInstructorChanged?.Invoke(next);

            if (IsServer)
            {
                // Host is the instructor; clients who join later are students
                s_InstructorClientId.Value = NetworkManager.Singleton.LocalClientId;
                m_SessionState.Value = SessionState.Lobby;
            }
        }

        public override void OnDestroy()
        {
            base.OnDestroy();
            if (Instance == this) Instance = null;
        }

        // ── Session control (instructor only) ────────────────────────────────────

        [ServerRpc(RequireOwnership = false)]
        public void StartSessionServerRpc(ServerRpcParams rpc = default)
        {
            if (!IsInstructor(rpc)) return;
            m_SessionState.Value = SessionState.Active;
        }

        [ServerRpc(RequireOwnership = false)]
        public void SetBreakServerRpc(bool onBreak, ServerRpcParams rpc = default)
        {
            if (!IsInstructor(rpc)) return;
            m_SessionState.Value = onBreak ? SessionState.Break : SessionState.Active;
        }

        [ServerRpc(RequireOwnership = false)]
        public void EndSessionServerRpc(ServerRpcParams rpc = default)
        {
            if (!IsInstructor(rpc)) return;
            m_SessionState.Value = SessionState.Ended;
        }

        // ── Interaction freeze ────────────────────────────────────────────

        [ServerRpc(RequireOwnership = false)]
        public void SetInteractionsFrozenServerRpc(bool frozen, ServerRpcParams rpc = default)
        {
            if (!IsInstructor(rpc)) return;
            m_InteractionsFrozen.Value = frozen;
        }

        // ── Role management ─────────────────────────────────────────────

        /// <summary>
        /// Instructor can hand off the role to another connected player.
        /// </summary>
        [ServerRpc(RequireOwnership = false)]
        public void TransferInstructorRoleServerRpc(ulong newInstructorId, ServerRpcParams rpc = default)
        {
            if (!IsInstructor(rpc)) return;
            s_InstructorClientId.Value = newInstructorId;
        }

        // ── Helpers ───────────────────────────────────────────────────

        public SessionState GetSessionState() => m_SessionState.Value;
        public bool AreInteractionsFrozen() => m_InteractionsFrozen.Value;

        bool IsInstructor(ServerRpcParams rpc) =>
            rpc.Receive.SenderClientId == s_InstructorClientId.Value;
    }
}
