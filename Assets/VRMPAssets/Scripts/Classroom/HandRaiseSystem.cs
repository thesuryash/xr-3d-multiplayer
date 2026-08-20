using Unity.Netcode;
using UnityEngine;

namespace XRMultiplayer
{
    /// <summary>
    /// Networked hand-raise queue. Students raise/lower their hands; the instructor
    /// sees an ordered list and can call on a specific student to dismiss them from the queue.
    /// </summary>
    public class HandRaiseSystem : NetworkBehaviour
    {
        public static HandRaiseSystem Instance { get; private set; }

        NetworkList<ulong> m_Queue; // ordered: first raised = first in list

        public static event System.Action<ulong, bool> OnHandRaiseChanged; // (clientId, isRaised)
        public static event System.Action<ulong> OnStudentCalled;           // instructor picked someone

        void Awake()
        {
            Instance = this;
            m_Queue = new NetworkList<ulong>();
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            m_Queue.OnListChanged += HandleQueueChanged;
        }

        public override void OnNetworkDespawn()
        {
            base.OnNetworkDespawn();
            m_Queue.OnListChanged -= HandleQueueChanged;
        }

        void HandleQueueChanged(NetworkListEvent<ulong> change)
        {
            bool raised = change.Type == NetworkListEvent<ulong>.EventType.Add;
            OnHandRaiseChanged?.Invoke(change.Value, raised);
        }

        // ── Queries ───────────────────────────────────────────────────

        public bool LocalHandIsRaised => m_Queue.Contains(XRINetworkGameManager.LocalId);

        /// <returns>1-based position in queue, or -1 if not in queue.</returns>
        public int QueuePosition(ulong clientId)
        {
            for (int i = 0; i < m_Queue.Count; i++)
                if (m_Queue[i] == clientId) return i + 1;
            return -1;
        }

        public int Count => m_Queue.Count;

        /// <summary>Fills <paramref name="results"/> with clientIds in queue order (oldest first).</summary>
        public void GetQueue(System.Collections.Generic.List<ulong> results)
        {
            results.Clear();
            foreach (var id in m_Queue) results.Add(id);
        }

        // ── Student actions ───────────────────────────────────────────────

        [ServerRpc(RequireOwnership = false)]
        public void RaiseHandServerRpc(ServerRpcParams rpc = default)
        {
            ulong id = rpc.Receive.SenderClientId;
            if (!m_Queue.Contains(id))
                m_Queue.Add(id);
        }

        [ServerRpc(RequireOwnership = false)]
        public void LowerHandServerRpc(ServerRpcParams rpc = default)
        {
            ulong id = rpc.Receive.SenderClientId;
            if (m_Queue.Contains(id))
                m_Queue.Remove(id);
        }

        // ── Instructor actions ────────────────────────────────────────────

        /// <summary>
        /// Instructor calls on a student: removes them from queue and notifies all clients.
        /// </summary>
        [ServerRpc(RequireOwnership = false)]
        public void CallOnStudentServerRpc(ulong studentClientId, ServerRpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != ClassroomManager.InstructorClientId) return;
            if (m_Queue.Contains(studentClientId))
                m_Queue.Remove(studentClientId);
            CallOnStudentClientRpc(studentClientId);
        }

        [ServerRpc(RequireOwnership = false)]
        public void ClearAllHandsServerRpc(ServerRpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != ClassroomManager.InstructorClientId) return;
            m_Queue.Clear();
        }

        [ClientRpc]
        void CallOnStudentClientRpc(ulong studentClientId)
        {
            OnStudentCalled?.Invoke(studentClientId);
            if (studentClientId == XRINetworkGameManager.LocalId)
                PlayerHudNotification.Instance.ShowText("You've been called on!");
        }
    }
}
